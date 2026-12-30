using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>One weapon. Everything that makes it different is a number here.</summary>
    public sealed class WeaponDef
    {
        public string Id;
        public int Ammo;
        public float Cooldown;          // seconds between shots
        public float Damage;
        public float Force;             // knockback, metres per second
        public float UpwardShare = ShoveRules.UpwardShare;
        public float HipSpread;         // degrees either side of the aim
        public float AimedSpread;       // the same while aiming down sights
        public float Range;             // metres
        public float Speed;             // metres per second, or 0 to hit instantly
        public float Gravity;
        public float HitRadius = 0.45f; // generous, since everyone is moving
        public float ShootHeight = WeaponRules.ShootHeight;
        public float AssistDegrees;     // bends towards a runner this close to where you're looking
        public float AssistRange;
        public float LockDegrees;       // needs a runner locked on, this close to where you're looking
        public float Immunity = (float)ShoveRules.ImmunityAfterHit; // seconds the target can't be hit again
        public float Zoom = 1.5f;       // aiming down sights
        public float AimSpeed = 0.6f;   // share of running speed while aiming down sights
        public bool Scope;
        public string Model, Projectile, AimClip, ShootClip, ShootSound, HitSound;

        /// <summary>Quick weapons hurt with every shot but only push now and then, so nobody gets stuck in place.</summary>
        public bool Rapid => Immunity < ShoveRules.ImmunityAfterHit;
    }

    /// <summary>Every weapon. To add one, add an entry here, its copy in editor/rules-weapons.js, and an item in ItemCatalog.</summary>
    public static class WeaponCatalog
    {
        public static readonly IReadOnlyList<WeaponDef> All = new[]
        {
            new WeaponDef
            {
                Id = "bow", Ammo = BowRules.Arrows, Cooldown = 0.6f, Damage = BowRules.Damage, Force = 11, Range = 76, Speed = 38, Gravity = 9,
                HitRadius = BowRules.HitRadius, ShootHeight = BowRules.ShootHeight, AssistDegrees = 8, AssistRange = 45, Zoom = 1.4f, AimSpeed = 0.6f,
                Model = "bow", Projectile = "arrow", AimClip = "BowShoot", ShootClip = "BowShoot", ShootSound = "bow_shoot", HitSound = "arrow_hit",
            },
            new WeaponDef
            {
                Id = "pistol", Ammo = 8, Cooldown = 0.25f, Damage = 12, Force = 4, HipSpread = 3, AimedSpread = 0.4f, Range = 60, Speed = 120,
                Immunity = 0.2f, Zoom = 1.5f, AimSpeed = 0.65f,
                Model = "pistol", AimClip = "PistolAim", ShootClip = "PistolShoot", ShootSound = "pistol_shot", HitSound = "shove_hit",
            },
            new WeaponDef
            {
                Id = "sniper", Ammo = 2, Cooldown = 1.6f, Damage = 60, Force = 16, HipSpread = 9, Range = 220, HitRadius = 0.4f,
                Zoom = 5, AimSpeed = 0.3f, Scope = true,
                Model = "sniper", AimClip = "RifleAim", ShootClip = "RifleShoot", ShootSound = "sniper_shot", HitSound = "shove_hit",
            },
            new WeaponDef
            {
                Id = "rope_spear", Ammo = 2, Cooldown = 1, Damage = 8, Range = 30, Speed = 45, LockDegrees = 9, Zoom = 1.3f, AimSpeed = 0.6f,
                Model = "rope_spear", Projectile = "rope_spear", AimClip = "SpearAim", ShootClip = "SpearThrow", ShootSound = "spear_throw", HitSound = "spear_hit",
            },
        };

        public static WeaponDef Get(string id) => All.First(w => w.Id == id);
    }

    /// <summary>A weapon in someone's hands: how many shots are left, and when the next one is ready.</summary>
    public sealed class HeldWeapon
    {
        public WeaponDef Weapon { get; }
        public int Shots { get; private set; }
        public double ReadyAt { get; private set; }

        public HeldWeapon(WeaponDef weapon) { Weapon = weapon; Shots = weapon.Ammo; }

        /// <summary>Uses up a shot, or returns false if it's empty or not ready.</summary>
        public bool TryUse(double now)
        {
            if (Shots <= 0 || now < ReadyAt) return false;
            Shots--;
            ReadyAt = now + Weapon.Cooldown;
            return true;
        }

        /// <summary>Gives the last shot back, when CharacterStats.UseIsFree says it was free.</summary>
        public void Refund() => Shots++;
    }

    /// <summary>A shot in flight. Send this once and every player can draw the whole flight.</summary>
    public struct Shot
    {
        public string OwnerId;
        public WeaponDef Weapon;
        public Vector3 Origin, Velocity; // for an instant shot, Velocity is the whole path
        public double FiredAt;

        public bool Instant => Weapon.Speed <= 0;
        public double EndsAt => FiredAt + (Instant ? 0 : Weapon.Range / Weapon.Speed);

        public Vector3 PositionAt(double now)
        {
            if (Instant) return now < FiredAt ? Origin : Origin + Velocity;
            float t = (float)(now - FiredAt);
            return Origin + Velocity * t - Vector3.UnitY * (Weapon.Gravity * t * t / 2);
        }
    }

    /// <summary>
    /// Fires and resolves shots. Run this on the host only. The game layer works out how far a shot gets before
    /// a platform or wall stops it, for example with Cover, and passes that to FindHit.
    /// </summary>
    public static class WeaponRules
    {
        public const float ShootHeight = 1.1f;  // above the feet
        public const float RunnerHeight = 1.5f;

        public static Vector3 Middle(ShoveBody runner) => runner.Position + Vector3.UnitY * (RunnerHeight / 2);

        /// <summary>Fires at a point, which is whatever is under the shooter's crosshair.</summary>
        public static Shot Fire(ShoveBody shooter, WeaponDef weapon, Vector3 aimAt, bool aimed, IEnumerable<ShoveBody> others, Rng rng, double now)
        {
            var origin = shooter.Position + Vector3.UnitY * weapon.ShootHeight;
            var direction = Unit(aimAt - origin, shooter.Facing);
            if (weapon.AssistDegrees > 0) direction = Assist(weapon, shooter, origin, direction, others, now);
            float spread = aimed ? weapon.AimedSpread : weapon.HipSpread;
            if (spread > 0) direction = Spread(direction, spread, rng.NextDouble(), rng.NextDouble());
            return new Shot { OwnerId = shooter.PlayerId, Weapon = weapon, Origin = origin, Velocity = direction * (weapon.Speed > 0 ? weapon.Speed : weapon.Range), FiredAt = now };
        }

        /// <summary>Bends towards the runner nearest the middle of the view, allowing for the drop.</summary>
        private static Vector3 Assist(WeaponDef weapon, ShoveBody shooter, Vector3 origin, Vector3 direction, IEnumerable<ShoveBody> others, double now)
        {
            float best = Cos(weapon.AssistDegrees);
            var aim = direction;
            foreach (var target in others)
            {
                if (target.PlayerId == shooter.PlayerId || now < target.ImmuneUntil) continue;
                var offset = Middle(target) - origin;
                float distance = offset.Length();
                if (distance > weapon.AssistRange || distance < 0.5f) continue;
                float closeness = Vector3.Dot(offset / distance, direction);
                if (closeness < best) continue;
                best = closeness;
                float time = distance / weapon.Speed;
                aim = Vector3.Normalize(offset + Vector3.UnitY * (weapon.Gravity * time * time / 2));
            }
            return aim;
        }

        /// <summary>Turns a direction by up to `degrees`, evenly over the circle. The two rolls are from 0 to 1.</summary>
        public static Vector3 Spread(Vector3 direction, float degrees, double howFar, double whichWay)
        {
            var side = Vector3.Normalize(Vector3.Cross(Math.Abs(direction.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY, direction));
            var up = Vector3.Cross(direction, side);
            float off = (float)Math.Tan(degrees * Math.PI / 180 * Math.Sqrt(howFar));
            double around = whichWay * 2 * Math.PI;
            return Vector3.Normalize(direction + side * (off * (float)Math.Cos(around)) + up * (off * (float)Math.Sin(around)));
        }

        /// <summary>
        /// The first runner hit between two times, or null. Call once per tick for each shot, and just once for an instant one.
        /// `reach` is the share of that stretch before a platform or wall stops the shot.
        /// </summary>
        public static ShoveHit? FindHit(Shot shot, IEnumerable<ShoveBody> runners, double before, double now, float reach = 1)
        {
            var weapon = shot.Weapon;
            Vector3 a = shot.Instant ? shot.Origin : shot.PositionAt(before), step = shot.PositionAt(now) - a;
            ShoveBody hit = null;
            float first = float.MaxValue;
            foreach (var runner in runners)
            {
                if (runner.PlayerId == shot.OwnerId || now < runner.ImmuneUntil) continue;
                float t = Touch(a, step, Middle(runner), weapon.HitRadius);
                if (t < 0 || t > reach || t >= first) continue;
                first = t;
                hit = runner;
            }
            return hit == null ? (ShoveHit?)null : Hit(weapon, hit, shot.Velocity, now);
        }

        /// <summary>How far along a step, from 0 to 1, a shot gets closest to a runner it touches. -1 for a miss.</summary>
        public static float Touch(Vector3 from, Vector3 step, Vector3 middle, float radius)
        {
            float t = step.LengthSquared() < 1e-9f ? 0 : Math.Min(1, Math.Max(0, Vector3.Dot(middle - from, step) / step.LengthSquared()));
            var miss = from + step * t - middle;
            return Math.Abs(miss.Y) > RunnerHeight / 2 + 0.15f || miss.X * miss.X + miss.Z * miss.Z > radius * radius ? -1 : t;
        }

        /// <summary>Damage and knockback for a runner who has been hit, and how long they're safe afterwards.</summary>
        public static ShoveHit Hit(WeaponDef weapon, ShoveBody target, Vector3 direction, double now)
        {
            if (!target.Effects.TakeHit()) return new ShoveHit { TargetId = target.PlayerId, Blocked = true };
            bool push = !weapon.Rapid || now >= target.SteadyUntil;
            target.ImmuneUntil = now + weapon.Immunity;
            if (push) target.SteadyUntil = now + ShoveRules.ImmunityAfterHit;
            direction.Y = 0;
            float force = push ? weapon.Force * (1 - target.Stats.ShoveResist) : 0;
            return new ShoveHit
            {
                TargetId = target.PlayerId, Damage = weapon.Damage,
                Knockback = Unit(direction, Vector3.Zero) * force + Vector3.UnitY * (force * weapon.UpwardShare)
            };
        }

        /// <summary>How far along a step, from 0 to 1, it enters a box. 1 if it never does.</summary>
        public static float Cover(Vector3 from, Vector3 step, Vector3 min, Vector3 max)
        {
            float enter = 0, leave = 1;
            foreach (var (p, d, lo, hi) in new[] { (from.X, step.X, min.X, max.X), (from.Y, step.Y, min.Y, max.Y), (from.Z, step.Z, min.Z, max.Z) })
            {
                if (Math.Abs(d) < 1e-9f) { if (p <= lo || p >= hi) return 1; continue; }
                float a = (lo - p) / d, b = (hi - p) / d;
                enter = Math.Max(enter, Math.Min(a, b));
                leave = Math.Min(leave, Math.Max(a, b));
            }
            return enter < leave ? enter : 1;
        }

        /// <summary>
        /// The runner to lock on to: in range, in sight and nearest the crosshair. `eye` and `direction` are the shooter's view.
        /// `current` is kept until it's well off the crosshair. `clear` says whether nothing solid is between two points.
        /// </summary>
        public static ShoveBody FindLock(WeaponDef weapon, ShoveBody shooter, Vector3 eye, Vector3 direction, IEnumerable<ShoveBody> others,
            ShoveBody current, double now, Func<Vector3, Vector3, bool> clear)
        {
            direction = Vector3.Normalize(direction);
            ShoveBody best = null;
            float closest = 0;
            foreach (var target in others)
            {
                float closeness = Vector3.Dot(Unit(Middle(target) - eye, -direction), direction);
                if (closeness < Cos(weapon.LockDegrees * (target == current ? 1.8f : 1)) || !CanLock(weapon, shooter, target, now, clear)) continue;
                if (target == current) return target;
                if (closeness <= closest) continue;
                closest = closeness;
                best = target;
            }
            return best;
        }

        /// <summary>The host checks this again when a client asks to throw at someone.</summary>
        public static bool CanLock(WeaponDef weapon, ShoveBody shooter, ShoveBody target, double now, Func<Vector3, Vector3, bool> clear)
        {
            var from = shooter.Position + Vector3.UnitY * weapon.ShootHeight;
            return target.PlayerId != shooter.PlayerId && now >= target.ImmuneUntil && Vector3.Distance(from, Middle(target)) <= weapon.Range && clear(from, Middle(target));
        }

        private static float Cos(float degrees) => (float)Math.Cos(degrees * Math.PI / 180);
        internal static Vector3 Unit(Vector3 v, Vector3 fallback) => v.LengthSquared() < 1e-9f ? fallback : Vector3.Normalize(v);
    }

    /// <summary>
    /// A thrown rope spear. It follows the runner it was locked on to, sticks, and drags them to just in front of the
    /// thrower. The host steps it once a tick and tells the target how fast they're being pulled.
    /// </summary>
    public sealed class RopeSpear
    {
        public const float PullSpeed = 18f;     // well above running speed, so the thrower can keep running
        public const float PullTime = 2.5f;     // then the rope snaps
        public const float InFront = 1.6f;      // where they end up
        public const float WallAhead = 0.5f;    // closer to a wall than this and the rope snaps

        public enum Phase { Flying, Pulling, Arrived, Snapped }

        public readonly WeaponDef Weapon = WeaponCatalog.Get("rope_spear");
        public readonly ShoveBody Thrower, Target;
        public Phase State { get; private set; } = Phase.Flying;
        public Vector3 Position { get; private set; }
        public bool Over => State == Phase.Arrived || State == Phase.Snapped;

        /// <summary>The speed to give the target this tick, or null to leave them alone.</summary>
        public Vector3? Pull { get; private set; }

        private float _time;

        public RopeSpear(ShoveBody thrower, ShoveBody target)
        {
            Thrower = thrower; Target = target;
            Position = thrower.Position + Vector3.UnitY * Weapon.ShootHeight;
        }

        /// <summary>For when either runner falls, finishes or leaves.</summary>
        public void Snap() { State = Phase.Snapped; Pull = null; }

        /// <summary>Returns the hit on the tick the spear lands.</summary>
        public ShoveHit? Step(float dt, double now, Func<Vector3, Vector3, bool> clear)
        {
            Pull = null;
            if (Over) return null;
            _time += dt;
            var middle = WeaponRules.Middle(Target);
            if (State == Phase.Flying)
            {
                var way = middle - Position;
                float far = way.Length(), step = Weapon.Speed * dt;
                var next = far <= step ? middle : Position + way / far * step;
                if (!clear(Position, next) || now < Target.ImmuneUntil || _time > Weapon.Range * 1.5f / Weapon.Speed) { Snap(); return null; }
                Position = next;
                if (far > step) return null;
                var hit = WeaponRules.Hit(Weapon, Target, way, now);
                if (hit.Blocked) { Snap(); return hit; }
                State = Phase.Pulling;
                _time = 0;
                Target.ImmuneUntil = now + PullTime; // nobody else can hit them while they're on the rope
                return hit;
            }

            Position = middle;
            var facing = Thrower.Facing;
            facing.Y = 0;
            // Pull along the line the spear flew, which was clear.
            var pull = Thrower.Position + WeaponRules.Unit(facing, Vector3.UnitZ) * InFront + Vector3.UnitY * Weapon.ShootHeight - middle;
            float left = pull.Length();
            if (left <= PullSpeed * dt * 1.5f) { State = Phase.Arrived; Pull = Vector3.Zero; }
            else if (_time > PullTime || left > Weapon.Range * 1.5f || !clear(middle, middle + pull / left * Math.Min(left, WallAhead))) Snap();
            else Pull = pull / left * PullSpeed;
            if (Over) Target.ImmuneUntil = now + ShoveRules.ImmunityAfterHit;
            return null;
        }
    }
}
