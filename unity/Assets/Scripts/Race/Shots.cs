using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>An arrow or bullet in the air, or something stuck in a platform.</summary>
    public sealed class Flight
    {
        public WeaponDef Weapon;
        public Vector3 At, Way;
        public Racer From;
        internal Shot Shot;
        internal Block Stuck;
        internal double Until;
        internal bool Over;
        internal bool Harmless; // someone else's: their computer says if it hit
    }

    /// <summary>Everything in the air, whoever fired it. The rules are from WeaponRules.</summary>
    public sealed class Shots
    {
        private const float Tick = (float)CourseRun.Tick;
        private const double StuckTime = 6;

        public readonly List<Flight> Flying = new List<Flight>();
        /// <summary>On everyone's thrown spears.</summary>
        public readonly List<SpearRope> Ropes = new List<SpearRope>();

        private readonly Race _race;

        public Shots(Race race) => _race = race;

        private double Now => _race.Run.Time;

        /// <summary>The rope on someone's spear, or null.</summary>
        public SpearRope RopeOf(Racer who)
        {
            foreach (var r in Ropes) if (r.From == who) return r;
            return null;
        }

        /// <summary>The caller looks after cooldown and shots left.</summary>
        public void Fire(Racer owner, WeaponDef weapon, Vector3 aimAt, bool aimed)
        {
            _race.SoundAt(weapon.ShootSound, owner.Position, 70);
            var shot = WeaponRules.Fire(owner.Body, weapon, aimAt, aimed, _race.Seen().Select(r => r.Body), _race.Rng, Now);
            if (aimed && weapon.AssistDegrees <= 0 && owner == _race.You && _race.Aim.FirstPerson)
            {
                // Down the sights it leaves from the eyes, so it goes over whatever they can see over. Any spread is kept.
                var eye = _race.Aim.View(owner.Position).Eye;
                float speed = shot.Velocity.Length();
                var off = shot.Velocity / speed - Vector3.Normalize(aimAt - shot.Origin);
                shot.Velocity = Vector3.Normalize(Vector3.Normalize(aimAt - eye) + off) * speed;
                shot.Origin = eye;
            }
            _race.Net?.Fired(weapon, shot.Origin, shot.Velocity);
            if (weapon.Projectile == null) _race.Show.Flash(shot.Origin);
            if (weapon.Speed > 0) Fly(owner, new Flight { Weapon = weapon, Shot = shot, At = shot.Origin, Way = shot.Velocity });
            else _race.Show.Tracer(shot.Origin, Travel(shot, shot.Origin, shot.PositionAt(Now), Now).End);
        }

        /// <summary>A shot someone else fired. It's only drawn.</summary>
        public void See(Racer owner, WeaponDef weapon, Vector3 from, Vector3 velocity)
        {
            var shot = new Shot { OwnerId = owner.Body.PlayerId, Weapon = weapon, Origin = from, Velocity = velocity, FiredAt = Now };
            if (weapon.Projectile == null) _race.Show.Flash(from, false);
            if (weapon.Speed > 0) Fly(owner, new Flight { Weapon = weapon, Shot = shot, At = from, Way = velocity, Harmless = true });
            else _race.Show.Tracer(from, from + velocity * _race.Run.Cover(from, velocity).Share, false);
        }

        private void Fly(Racer owner, Flight f)
        {
            f.From = owner;
            Flying.Add(f);
            if (!DrawRules.IsSpear(f.Weapon)) return;
            Ropes.RemoveAll(r => r.From == owner);
            Ropes.Add(new SpearRope { From = owner, Flight = f, At = f.At, Harmless = f.Harmless });
        }

        /// <summary>Moves a shot from a to b: where it stopped, what stopped it, and who it hurt.</summary>
        private (Vector3 End, bool Hit, Block Block, Racer Got) Travel(Shot shot, Vector3 a, Vector3 b, double before, bool harmless = false)
        {
            var step = b - a;
            var (reach, block) = _race.Run.Cover(a, step);
            if (!harmless && WeaponRules.FindHit(shot, _race.All.Where(r => !r.Gone).Select(r => r.Body), before, Now, reach) is ShoveHit hit)
            {
                var target = _race.Find(hit.TargetId);
                float share = WeaponRules.Touch(a, step, WeaponRules.Middle(target.Body), shot.Weapon.HitRadius);
                Land(shot.OwnerId, shot.Weapon.HitSound, target, hit);
                return (a + step * share, true, null, hit.Blocked ? null : target);
            }
            var end = a + step * reach;
            if (block != null && shot.Weapon.Projectile == null) _race.Show.Dust(end);
            return (end, false, block, null);
        }

        private void Land(string owner, string sound, Racer target, ShoveHit hit)
        {
            bool yours = owner == _race.You.Body.PlayerId;
            if (!hit.Blocked) target.Take(hit);
            _race.SoundAt(sound, yours ? _race.You.Position : target.Position);
            if (yours && !hit.Blocked) _race.Show.Marker(target is Dummy d && d.Gone);
        }

        /// <summary>The swing lands, and pushes whoever is close in front. ShoveRules has a cooldown, which the owner didn't want here.</summary>
        public void Shove(Racer owner)
        {
            owner.Body.ReadyAt = 0;
            var hits = ShoveRules.TryShove(owner.Body, _race.All.Where(r => !r.Gone).Select(r => r.Body), Now);
            if (hits == null) return;
            foreach (var hit in hits) Land(owner.Body.PlayerId, _race.Club.Hit, _race.Find(hit.TargetId), hit);
            if (hits.Count == 0) return;
            _race.Net?.Smacked(_race.Find(hits[0].TargetId).Position);
            _race.Show.Smacked();
        }

        public void Step()
        {
            foreach (var f in Flying) StepFlight(f);
            foreach (var rope in Ropes) StepRope(rope);
            Ropes.RemoveAll(r => r.Over);
            Flying.RemoveAll(f => f.Over);
        }

        private void StepFlight(Flight f)
        {
            if (f.Stuck != null)
            {
                f.At.X += (float)f.Stuck.Moved;
                f.At.Y += (float)f.Stuck.Rose;
                f.Over = f.Stuck.IsGone || Now > f.Until;
                return;
            }
            var next = f.Shot.PositionAt(Now);
            var (end, hit, block, got) = Travel(f.Shot, f.At, next, Now - Tick, f.Harmless);
            f.Way = next - f.At;
            f.At = end;
            if (hit)
            {
                f.Over = true;
                if (got != null && !(got is DogBody) && Ropes.Find(r => r.Flight == f) is SpearRope rope) Catch(rope, got); // dogs bite through it
            }
            else if (block != null && f.Weapon.Projectile != null)
            {
                Stick(f, block);
                _race.SoundAt(f.Weapon.HitSound, f.At, 40, 0.45f);
            }
            else f.Over = block != null || Now > f.Shot.EndsAt;
        }

        private void Stick(Flight f, Block block)
        {
            f.Stuck = block;
            f.Until = Now + StuckTime;
        }

        private void Catch(SpearRope rope, Racer to)
        {
            rope.To = to;
            rope.At = WeaponRules.Middle(to.Body);
            to.Body.ImmuneUntil = Now + RopeSpear.PullTime; // nobody else can hit them while they're on the rope
            _race.SoundAt("rope_pull", to.Position);
            _race.Net?.Fired(rope.Flight.Weapon, rope.At, Vector3.Zero, to);
        }

        /// <summary>A friend's spear hit someone.</summary>
        internal void SeeCaught(Racer from, Racer to)
        {
            var rope = RopeOf(from);
            if (rope == null) Ropes.Add(rope = new SpearRope { From = from, Harmless = true });
            if (rope.Flight != null) rope.Flight.Over = true;
            rope.To = to;
            rope.At = WeaponRules.Middle(to.Body);
            rope.Age = 0;
            _race.SoundAt("spear_hit", to.Position);
            _race.SoundAt("rope_pull", to.Position);
        }

        internal void SeeLetGo(Racer from) => Ropes.RemoveAll(r => r.From == from && r.To != null);

        /// <summary>Hauls them in as RopeSpear in core does: along the line the spear flew, until they're in front, it's been too long or there's a wall.</summary>
        private void StepRope(SpearRope rope)
        {
            if (rope.To == null)
            {
                rope.At = rope.Flight.At;
                rope.Over = rope.From.Gone || rope.Flight.Over || rope.Flight.Stuck != null;
                return;
            }
            rope.At = WeaponRules.Middle(rope.To.Body);
            rope.Age += Tick;
            if (rope.Harmless)
            {
                rope.Over = rope.From.Gone || rope.To.Gone || rope.Age > RopeSpear.PullTime * 2; // word may never come that it's over
                return;
            }
            var ahead = rope.From.Body.Facing;
            ahead.Y = 0;
            ahead = ahead.LengthSquared() < 1e-6f ? Vector3.UnitZ : Vector3.Normalize(ahead);
            var way = rope.From.Position + ahead * RopeSpear.InFront + Vector3.UnitY * rope.Flight.Weapon.ShootHeight - rope.At;
            float left = way.Length();
            bool there = left <= RopeSpear.PullSpeed * Tick * 1.5f;
            if (there) rope.To.Pull(Vector3.Zero);
            rope.Over = there || rope.From.Gone || rope.To.Gone || rope.Age > RopeSpear.PullTime || left > rope.Flight.Weapon.Range * 1.5f ||
                !_race.Run.Clear(rope.At, rope.At + way / left * System.Math.Min(left, RopeSpear.WallAhead));
            if (!rope.Over) { rope.To.Pull(way / left * RopeSpear.PullSpeed); return; }
            rope.To.Body.ImmuneUntil = Now + ShoveRules.ImmunityAfterHit;
            _race.Net?.RopeOver();
        }
    }
}
