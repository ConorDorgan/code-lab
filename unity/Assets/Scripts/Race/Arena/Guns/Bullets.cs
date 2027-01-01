using System;
using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>A rocket, bolt, disc or other slow shot in the air.</summary>
    public sealed class Bolt
    {
        public GunDef Gun;
        public string Owner;
        public Vector3 At, Way;     // Way is its speed, metres per second
        public Vector3 Barrel;      // where it's drawn coming from. It really leaves from the eyes
        public int Id;              // a new one for every shot
        public bool Over;
        public bool Yours;
        /// <summary>Left in a wall, and harmless.</summary>
        public bool Stuck;
        public float Age;
        public int Bounced;
        internal float Power;
    }

    public enum MarkKind { Shot, Trail, Wall, Body, Bounce, Blast }

    /// <summary>Something a shot did that's only worth drawing. BulletsView shows and clears them.</summary>
    public struct GunMark
    {
        public MarkKind Kind;
        public GunDef Gun;
        public string Owner;
        public bool Yours;
        public Vector3 At;
        /// <summary>Where a trail ends, which way a shot goes, or how a surface faces.</summary>
        public Vector3 To;
    }

    /// <summary>Every shot in the arena, whoever fired it: what it hits, what bounces and what blows up.</summary>
    public sealed class Bullets
    {
        /// <summary>A target is an upright cylinder this wide, and its head is this much at the top.</summary>
        public const float BodyRadius = 0.34f, HeadTall = 0.48f;

        private const float Tick = (float)CourseRun.Tick;
        private const float LeastBlast = 0.3f;     // of the damage, at the edge
        private const float Close = 1.2f;          // nearer than this, the runner is past what's being aimed at
        private const float Ahead = 0.45f, Aside = 0.18f, Below = 0.16f; // where the barrel is drawn, from the eyes
        private const float Reach = 0.5f;          // and how far past them a shot begins
        private const int MostFlying = 140, MostMarks = 256;

        public readonly List<Bolt> Flying = new List<Bolt>();
        /// <summary>What to draw since this was last cleared.</summary>
        public readonly List<GunMark> Marks = new List<GunMark>(MostMarks);

        private struct Wound
        {
            public IGunTarget Target;
            public float Damage;
            public int Pellets, Heads;
            public Vector3 At;
        }

        private readonly IGunWorld _world;
        private readonly Stack<Bolt> _spare = new Stack<Bolt>();
        private readonly List<Wound> _wounds = new List<Wound>();
        private int _ids;

        public Bullets(IGunWorld world) => _world = world;

        /// <summary>Plays what a gun sounds like this tick, apart from its shots. Call it after HeldGun.Step.</summary>
        public void Hear(HeldGun gun, Vector3 at)
        {
            if (gun.Sound != null) _world.SoundAt(gun.Sound, at, 22);
        }

        /// <summary>Fires once: every pellet, with its own spread. `way` already has the recoil in it. `eye` is where it's aimed from, which
        /// is behind the runner's own `eyes` in third person. `yours` is the player on this computer.</summary>
        public void Fire(string owner, HeldGun held, Vector3 eye, Vector3 way, Vector3 eyes, bool yours) =>
            Fire(owner, new GunShot { Gun = held.Gun, Power = held.Power, Spread = held.Spread, Eye = eye, Way = way, Eyes = eyes }, yours, _world.Rng);

        /// <summary>The same with the shot worked out already. rng says where in the spread each pellet goes.</summary>
        public void Fire(string owner, GunShot shot, bool yours, Rng rng)
        {
            var gun = shot.Gun;
            // Shots leave from the eyes, not the barrel, so they go exactly where the sights say: over anything the sights can see over.
            Vector3 eye = shot.Eye, way = Unit(shot.Way, Vector3.UnitZ), eyes = shot.Eyes;
            // Seen from behind, what's between the camera and the runner doesn't count.
            eye += way * Math.Max(0, Vector3.Dot(eyes - eye, way) - 0.55f);
            // The barrel is only where they're seen and heard to come from.
            var toBarrel = way * Ahead + Unit(new Vector3(way.Z, 0, -way.X), Vector3.Zero) * Aside - Vector3.UnitY * Below;
            float clear = _world.Cover(eyes, toBarrel).Share;
            var barrel = eyes + toBarrel * (clear < 1 ? Math.Max(0, clear - 0.05f) : 1); // it may be poking into something

            float power = 0.15f + 0.85f * shot.Power * shot.Power;
            _world.SoundAt(gun.ShotSound, barrel, gun.Kind == GunKind.Melee ? 25 : 75, gun.Mode == FireMode.Charge ? 0.45f + 0.55f * shot.Power : 1);
            Mark(MarkKind.Shot, gun, owner, yours, barrel, way);
            if (gun.Kickback > 0) _world.Hit(new GunHit { Shooter = owner, Target = owner, Gun = gun, Push = -way * gun.Kickback, At = barrel, From = barrel });

            _wounds.Clear();
            for (int i = 0; i < gun.Pellets; i++)
            {
                var aim = shot.Spread > 0 ? WeaponRules.Spread(way, shot.Spread, rng.NextDouble(), rng.NextDouble()) : way;
                if (gun.Speed > 0) Launch(owner, gun, power, eye, aim, eyes, barrel, yours);
                else Ray(owner, gun, power, eye, aim, eyes, barrel, yours);
            }
            foreach (var w in _wounds)
                _world.Hit(new GunHit
                {
                    Shooter = owner, Target = w.Target.Id, Gun = gun, Damage = w.Damage, At = w.At, From = barrel, Head = w.Heads * 2 >= w.Pellets && w.Heads > 0,
                    Push = PushOf(gun, w.At - eye) * ((float)w.Pellets / gun.Pellets * (gun.Mode == FireMode.Charge ? power : 1)),
                });
        }

        private static Vector3 PushOf(GunDef gun, Vector3 way)
        {
            way.Y = 0;
            return Unit(way, Vector3.Zero) * gun.Push + Vector3.UnitY * gun.Lift;
        }

        // ---------- Shots that hit at once ----------

        private void Ray(string owner, GunDef gun, float power, Vector3 eye, Vector3 aim, Vector3 eyes, Vector3 barrel, bool yours)
        {
            var (target, end, wall, _) = First(owner, eye, aim * gun.Range, gun.Thick);
            if (gun.Kind != GunKind.Melee && !Same(eye, eyes) && Vector3.Distance(eye, end) > Close)
            {
                // Seen from behind: from the runner's eyes to the same place, and a little on, in case something is in front of them but not the camera.
                var step = end - eyes;
                step += Unit(step, aim) * 0.02f;
                var (inFront, stop, nearWall, _) = First(owner, eyes, step, gun.Thick);
                bool blocked = nearWall != Vector3.Zero && Vector3.Distance(stop, end) > 0.1f;
                if (blocked || inFront != null) (target, end, wall) = (inFront, stop, nearWall);
            }
            if (gun.Kind != GunKind.Melee) Mark(MarkKind.Trail, gun, owner, yours, barrel, end);
            if (target == null)
            {
                if (wall != Vector3.Zero) Mark(MarkKind.Wall, gun, owner, yours, end, wall);
                return;
            }
            Mark(MarkKind.Body, gun, owner, yours, end, -aim);
            bool head = IsHead(target, end) && gun.HeadShare > 1;
            float damage = gun.DamageAt(Math.Max(0, Vector3.Distance(eyes, end) - Reach)) * power * (head ? gun.HeadShare : 1);
            int at = WoundOf(target);
            var wound = at < 0 ? new Wound { Target = target, At = end } : _wounds[at];
            wound.Damage += damage;
            wound.Pellets++;
            if (head) wound.Heads++;
            if (at < 0) _wounds.Add(wound); else _wounds[at] = wound;
        }

        private int WoundOf(IGunTarget target)
        {
            for (int i = 0; i < _wounds.Count; i++) if (_wounds[i].Target == target) return i;
            return -1;
        }

        /// <summary>What a step reaches first: someone, or something solid and the way it faces, or neither.</summary>
        private (IGunTarget Target, Vector3 At, Vector3 Wall, float Share) First(string owner, Vector3 from, Vector3 step, float thick)
        {
            var (share, wall) = _world.Cover(from, step);
            if (share >= 1) wall = Vector3.Zero;
            IGunTarget hit = null;
            for (int i = 0; i < _world.Targets.Count; i++)
            {
                var target = _world.Targets[i];
                if (target.Safe || target.Id == owner) continue;
                float at = Touch(from, step, target.Position, BodyRadius + thick, thick, target.Tall);
                if (at < 0 || at >= share) continue;
                share = at;
                hit = target;
            }
            return (hit, from + step * share, hit == null ? wall : Vector3.Zero, share);
        }

        /// <summary>How far along a step it enters someone's upright cylinder, 0 if it starts inside, or -1.</summary>
        public static float Touch(Vector3 from, Vector3 step, Vector3 feet, float radius, float over = 0, float tall = WeaponRules.RunnerHeight)
        {
            float enter = 0, leave = 1, low = feet.Y - over, high = feet.Y + tall + over;
            if (Math.Abs(step.Y) < 1e-7f) { if (from.Y < low || from.Y > high) return -1; }
            else
            {
                float a = (low - from.Y) / step.Y, b = (high - from.Y) / step.Y;
                enter = Math.Max(enter, Math.Min(a, b));
                leave = Math.Min(leave, Math.Max(a, b));
            }
            float x = from.X - feet.X, z = from.Z - feet.Z;
            float along = step.X * step.X + step.Z * step.Z, toward = x * step.X + z * step.Z, outside = x * x + z * z - radius * radius;
            if (along < 1e-9f) { if (outside > 0) return -1; }
            else
            {
                float root = toward * toward - along * outside;
                if (root < 0) return -1;
                root = (float)Math.Sqrt(root);
                enter = Math.Max(enter, (-toward - root) / along);
                leave = Math.Min(leave, (-toward + root) / along);
            }
            return enter <= leave ? enter : -1;
        }

        private static bool IsHead(IGunTarget target, Vector3 at) => at.Y - target.Position.Y >= target.Tall - HeadTall;

        // ---------- Shots that fly ----------

        private void Launch(string owner, GunDef gun, float power, Vector3 eye, Vector3 aim, Vector3 eyes, Vector3 barrel, bool yours)
        {
            var end = First(owner, eye, aim * gun.Range, gun.Thick).At;
            bool straight = Same(eye, eyes) || Vector3.Distance(eye, end) <= Close; // or it would start past what it's meant to hit
            if (Flying.Count >= MostFlying) Drop(OldestStuck());
            var bolt = _spare.Count > 0 ? _spare.Pop() : new Bolt();
            bolt.Gun = gun;
            bolt.Owner = owner;
            bolt.Yours = yours;
            var from = straight ? eye : eyes;
            var way = straight ? aim : Unit(end - eyes, aim);
            bolt.At = from + way * (First(owner, from, way * Reach, gun.Thick).Share * Reach * 0.98f); // on that line, but not past anything
            bolt.Barrel = barrel;
            bolt.Way = way * gun.Speed;
            bolt.Id = ++_ids;
            bolt.Over = bolt.Stuck = false;
            bolt.Age = 0;
            bolt.Bounced = 0;
            bolt.Power = power;
            Flying.Add(bolt);
        }

        private int OldestStuck()
        {
            for (int i = 0; i < Flying.Count; i++) if (Flying[i].Stuck) return i;
            return 0;
        }

        private void Drop(int which)
        {
            _spare.Push(Flying[which]);
            Flying.RemoveAt(which);
        }

        public void Step()
        {
            // Hits can end a round, which clears everything.
            for (int i = 0; i < Flying.Count; i++) Move(Flying[i]);
            int kept = 0;
            for (int i = 0; i < Flying.Count; i++)
            {
                if (Flying[i].Over) _spare.Push(Flying[i]);
                else Flying[kept++] = Flying[i];
            }
            Flying.RemoveRange(kept, Flying.Count - kept);
        }

        private void Move(Bolt bolt)
        {
            var gun = bolt.Gun;
            bolt.Age += Tick;
            if (bolt.Stuck) { bolt.Over = bolt.Age > gun.StickTime; return; }

            var fall = Vector3.UnitY * (gun.Gravity * Tick);
            var step = (bolt.Way - fall / 2) * Tick;
            bolt.Way -= fall;
            if (gun.Drag > 0) bolt.Way *= (float)Math.Exp(-gun.Drag * Tick);

            for (int turns = 0; turns < 4; turns++) // it can bounce more than once in a corner
            {
                var (target, at, wall, _) = First(bolt.Owner, bolt.At, step, gun.Thick);
                if (target != null) { bolt.At = at; Strike(bolt, target); return; }
                if (wall == Vector3.Zero) { bolt.At += step; break; }

                float left = 1 - Math.Clamp(Vector3.Distance(at, bolt.At) / Math.Max(step.Length(), 1e-6f), 0, 1);
                bolt.At = at + wall * 0.01f;
                if (bolt.Bounced >= gun.Bounces) { Stop(bolt, wall); return; }
                bolt.Bounced++;
                if (Math.Abs(Vector3.Dot(bolt.Way, wall)) > 2.5f)
                {
                    Mark(MarkKind.Bounce, gun, bolt.Owner, bolt.Yours, bolt.At, wall);
                    if (gun.BlastRadius <= 0 || gun.Gravity > 0) _world.SoundAt("gun_bounce", bolt.At, 30, 0.7f);
                }
                bolt.Way = Vector3.Reflect(bolt.Way, wall) * gun.BounceKeep;
                step = Vector3.Reflect(step, wall) * (left * gun.BounceKeep);
            }
            if (bolt.Age < gun.Life) return;
            if (gun.BlastRadius > 0) Blast(bolt, null);
            bolt.Over = true;
        }

        /// <summary>It hit something solid and won't bounce.</summary>
        private void Stop(Bolt bolt, Vector3 wall)
        {
            if (bolt.Gun.BlastRadius > 0) { Blast(bolt, null); bolt.Over = true; return; }
            Mark(MarkKind.Wall, bolt.Gun, bolt.Owner, bolt.Yours, bolt.At, wall);
            _world.SoundAt("gun_thunk", bolt.At, 30, 0.6f);
            if (bolt.Gun.StickTime <= 0) { bolt.Over = true; return; }
            bolt.Stuck = true;
            bolt.Age = 0;
        }

        private void Strike(Bolt bolt, IGunTarget target)
        {
            bolt.Over = true;
            if (bolt.Gun.BlastRadius > 0) { Blast(bolt, target); return; }
            var gun = bolt.Gun;
            bool head = IsHead(target, bolt.At) && gun.HeadShare > 1;
            Mark(MarkKind.Body, gun, bolt.Owner, bolt.Yours, bolt.At, -Unit(bolt.Way, Vector3.UnitZ));
            // Flying shots get weaker with time in the air, as if they'd gone that far at full speed.
            float damage = gun.DamageAt(bolt.Age * gun.Speed) * bolt.Power * (1 + gun.BounceGain * bolt.Bounced) * (head ? gun.HeadShare : 1);
            _world.Hit(new GunHit { Shooter = bolt.Owner, Target = target.Id, Gun = gun, Damage = damage, Push = PushOf(gun, bolt.Way), At = bolt.At, From = bolt.At - bolt.Way * Tick, Head = head });
        }

        /// <summary>Hurts everyone near who isn't behind something. `struck` is whoever it hit, and gets all of it.</summary>
        private void Blast(Bolt bolt, IGunTarget struck)
        {
            var gun = bolt.Gun;
            var at = bolt.At;
            Mark(MarkKind.Blast, gun, bolt.Owner, bolt.Yours, at, Vector3.UnitY * gun.BlastRadius);
            _world.SoundAt(gun.BlastRadius >= 3.5f ? "gun_blast" : gun.BlastRadius >= 2 ? "gun_blast_small" : "gun_bubble_pop", at, gun.BlastRadius >= 2 ? 90 : 35);
            for (int i = 0; i < _world.Targets.Count; i++)
            {
                var target = _world.Targets[i];
                if (target.Safe) continue;
                bool own = target.Id == bolt.Owner;
                float share = target == struck ? 1 : ShareOf(at, target.Position, target.Tall, gun.BlastRadius);
                if (share <= 0) continue;
                var middle = target.Position + Vector3.UnitY * (target.Tall / 2);
                var way = target == struck ? new Vector3(bolt.Way.X, 0, bolt.Way.Z) : middle - at;
                _world.Hit(new GunHit
                {
                    Shooter = bolt.Owner, Target = target.Id, Gun = gun, Damage = gun.Damage * share * (own ? gun.SelfShare : 1), Blast = true,
                    At = target == struck ? at : middle, From = at, Push = Unit(way, Vector3.UnitY) * (gun.Push * share) + Vector3.UnitY * (gun.Lift * share),
                });
            }
        }

        /// <summary>How much of a blast reaches someone: 1 right next to it, LeastBlast at the edge, and 0 past that or behind cover.</summary>
        private float ShareOf(Vector3 at, Vector3 feet, float tall, float radius)
        {
            float x = at.X - feet.X, z = at.Z - feet.Z, side = Math.Max(0, (float)Math.Sqrt(x * x + z * z) - BodyRadius);
            float up = at.Y - Math.Clamp(at.Y, feet.Y, feet.Y + tall), away = (float)Math.Sqrt(side * side + up * up);
            if (away > radius || !Seen(at, feet, tall)) return 0;
            return 1 - (1 - LeastBlast) * away / radius;
        }

        private bool Seen(Vector3 at, Vector3 feet, float tall)
        {
            for (int i = 0; i < 3; i++) // their middle, head and shins
                if (_world.Cover(at, feet + Vector3.UnitY * (tall * (i == 0 ? 0.5f : i == 1 ? 0.9f : 0.17f)) - at).Share >= 1) return true;
            return false;
        }

        private void Mark(MarkKind kind, GunDef gun, string owner, bool yours, Vector3 at, Vector3 to)
        {
            if (Marks.Count < MostMarks) Marks.Add(new GunMark { Kind = kind, Gun = gun, Owner = owner, Yours = yours, At = at, To = to });
        }

        /// <summary>Seen through their eyes, rather than from behind. Loosely, as what comes over the network is rounded.</summary>
        private static bool Same(Vector3 eye, Vector3 eyes) => Vector3.DistanceSquared(eye, eyes) < 0.1f * 0.1f;

        private static Vector3 Unit(Vector3 v, Vector3 fallback) => v.LengthSquared() < 1e-9f ? fallback : Vector3.Normalize(v);

        public void Clear()
        {
            foreach (var bolt in Flying) _spare.Push(bolt);
            Flying.Clear();
            Marks.Clear();
        }
    }
}
