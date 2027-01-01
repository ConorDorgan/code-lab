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
        internal Shot Shot;
        internal Block Stuck;
        internal double Until;
        internal bool Over;
        internal bool Harmless; // someone else's: their computer says if it hit
    }

    /// <summary>Everything in the air, whoever fired it. A port of editor/weapons.js, with the rules from WeaponRules.</summary>
    public sealed class Shots
    {
        private const float Tick = (float)CourseRun.Tick;
        private const double StuckTime = 6;

        public readonly List<Flight> Flying = new List<Flight>();
        public readonly List<RopeSpear> Ropes = new List<RopeSpear>();

        private readonly Race _race;

        public Shots(Race race) => _race = race;

        private double Now => _race.Run.Time;

        /// <summary>A rope spear needs a target. The caller looks after cooldown and shots left.</summary>
        public void Fire(Racer owner, WeaponDef weapon, Vector3 aimAt, bool aimed, Racer target = null)
        {
            _race.SoundAt(weapon.ShootSound, owner.Position, 70);
            if (weapon.LockDegrees > 0)
            {
                Ropes.Add(new RopeSpear(owner.Body, target.Body));
                _race.Net?.Fired(weapon, WeaponRules.Middle(owner.Body), Vector3.Zero, target);
                return;
            }
            var shot = WeaponRules.Fire(owner.Body, weapon, aimAt, aimed, _race.Seen().Select(r => r.Body), _race.Rng, Now);
            _race.Net?.Fired(weapon, shot.Origin, shot.Velocity);
            if (weapon.Projectile == null) _race.Show.Flash(shot.Origin);
            if (weapon.Speed > 0) Flying.Add(new Flight { Weapon = weapon, Shot = shot, At = shot.Origin, Way = shot.Velocity });
            else _race.Show.Tracer(shot.Origin, Travel(shot, shot.Origin, shot.PositionAt(Now), Now).End);
        }

        /// <summary>A shot someone else fired. It's only drawn.</summary>
        public void See(Racer owner, WeaponDef weapon, Vector3 from, Vector3 velocity)
        {
            var shot = new Shot { OwnerId = owner.Body.PlayerId, Weapon = weapon, Origin = from, Velocity = velocity, FiredAt = Now };
            if (weapon.Projectile == null) _race.Show.Flash(from, false);
            if (weapon.Speed > 0) Flying.Add(new Flight { Weapon = weapon, Shot = shot, At = from, Way = velocity, Harmless = true });
            else _race.Show.Tracer(from, from + velocity * _race.Run.Cover(from, velocity).Share, false);
        }

        /// <summary>Moves a shot from a to b: where it stopped, and what stopped it.</summary>
        private (Vector3 End, bool Hit, Block Block) Travel(Shot shot, Vector3 a, Vector3 b, double before, bool harmless = false)
        {
            var step = b - a;
            var (reach, block) = _race.Run.Cover(a, step);
            if (!harmless && WeaponRules.FindHit(shot, _race.All.Where(r => !r.Gone).Select(r => r.Body), before, Now, reach) is ShoveHit hit)
            {
                var target = _race.Find(hit.TargetId);
                float share = WeaponRules.Touch(a, step, WeaponRules.Middle(target.Body), shot.Weapon.HitRadius);
                Land(shot.OwnerId, shot.Weapon.HitSound, target, hit);
                return (a + step * share, true, null);
            }
            var end = a + step * reach;
            if (block != null && shot.Weapon.Projectile == null) _race.Show.Dust(end);
            return (end, false, block);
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
            foreach (var hit in hits) Land(owner.Body.PlayerId, "smack_squeak", _race.Find(hit.TargetId), hit);
            if (hits.Count == 0) return;
            _race.Net?.Smacked(_race.Find(hits[0].TargetId).Position);
            _race.Show.Smacked();
        }

        public void Step()
        {
            foreach (var rope in Ropes)
            {
                StepRope(rope);
                if (rope.Over) _race.Net?.RopeOver();
            }
            Ropes.RemoveAll(r => r.Over);
            foreach (var f in Flying) StepFlight(f);
            Flying.RemoveAll(f => f.Over);
        }

        private void StepFlight(Flight f)
        {
            if (f.Stuck != null)
            {
                f.At.X += (float)f.Stuck.Moved;
                f.Over = f.Stuck.IsGone || Now > f.Until;
                return;
            }
            var next = f.Shot.PositionAt(Now);
            var (end, hit, block) = Travel(f.Shot, f.At, next, Now - Tick, f.Harmless);
            f.Way = next - f.At;
            f.At = end;
            if (hit) f.Over = true;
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

        private void StepRope(RopeSpear rope)
        {
            Racer owner = _race.Find(rope.Thrower.PlayerId), target = _race.Find(rope.Target.PlayerId);
            var was = rope.State;
            var from = rope.Position;
            if (owner.Gone || target.Gone) rope.Snap();
            if (rope.Step(Tick, Now, _race.Run.Clear) is ShoveHit hit)
            {
                Land(rope.Thrower.PlayerId, rope.Weapon.HitSound, target, hit);
                if (!rope.Over) _race.SoundAt("rope_pull", target.Position);
            }
            if (rope.Pull is Vector3 pull) target.Pull(pull);
            if (!rope.Over || was != RopeSpear.Phase.Flying) return;
            var way = WeaponRules.Middle(rope.Target) - from;
            var (share, wall) = _race.Run.Cover(from, way);
            if (wall == null || way.Length() * share >= 2) return;
            var stuck = new Flight { Weapon = rope.Weapon, At = from + way * share, Way = way }; // it hit something on the way
            Stick(stuck, wall);
            Flying.Add(stuck);
            _race.SoundAt(rope.Weapon.HitSound, stuck.At, 40, 0.45f);
        }
    }
}
