using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>
    /// What pick-ups are doing to a runner right now, kept by the host. Times are seconds left. Tick it once a tick,
    /// and call TakeHit before doing anything unpleasant to them.
    /// </summary>
    public sealed class RunnerEffects
    {
        /// <summary>Stopped dead, in mid-air too. The game layer skips the motor, so a jump carries on afterwards.</summary>
        public float Frozen { get; private set; }
        public float Boosted { get; private set; }
        /// <summary>Balloons. While above 0 the game layer calls Lift before each motor step.</summary>
        public float Floating { get; private set; }
        public float Shielded { get; private set; }
        /// <summary>After the bubble pops nothing hurts for a moment, so one bite can't pop it and the next one land.</summary>
        public float Covered { get; private set; }

        /// <summary>Multiply this with Health.SpeedFactor.</summary>
        public float SpeedFactor => Boosted > 0 ? PickupRules.BoostSpeed : 1;

        public void Tick(float dt)
        {
            Frozen = Math.Max(0, Frozen - dt);
            Boosted = Math.Max(0, Boosted - dt);
            Floating = Math.Max(0, Floating - dt);
            Shielded = Math.Max(0, Shielded - dt);
            Covered = Math.Max(0, Covered - dt);
        }

        /// <summary>False means the shield bubble took it. Otherwise it thaws them and pops their balloons.</summary>
        public bool TakeHit()
        {
            if (Covered > 0) return false;
            if (Shielded > 0) { Shielded = 0; Covered = PickupRules.ShieldCover; return false; }
            Frozen = Floating = 0;
            return true;
        }

        public void Freeze() { Frozen = PickupRules.FreezeTime; }
        public void Boost() { Boosted = PickupRules.BoostTime; }
        public void Float() { Floating = PickupRules.FloatTime; }
        public void Shield() { Shielded = PickupRules.ShieldTime; }

        /// <summary>Call on every respawn.</summary>
        public void Reset() { Frozen = Boosted = Floating = Shielded = Covered = 0; }
    }

    /// <summary>A peel on the ground. The host checks every runner against it each tick.</summary>
    public struct Banana
    {
        public string OwnerId;
        public Vector3 Position;
        public double DroppedAt;

        public bool Trips(ShoveBody runner, double now)
        {
            if (!runner.Grounded || now < runner.ImmuneUntil || now < DroppedAt + (runner.PlayerId == OwnerId ? PickupRules.BananaOwnerDelay : 0)) return false;
            var offset = runner.Position - Position;
            return Math.Abs(offset.Y) < 0.6f && offset.X * offset.X + offset.Z * offset.Z < PickupRules.BananaRadius * PickupRules.BananaRadius;
        }
    }

    public struct SmokeCloud
    {
        public Vector3 Position;    // where it burst, on the ground
        public double MadeAt;

        public bool Hides(Vector3 from, Vector3 to, double now)
        {
            if (now < MadeAt || now > MadeAt + PickupRules.SmokeTime) return false;
            Vector3 step = to - from, middle = Position + Vector3.UnitY * PickupRules.SmokeHeight;
            float t = step.LengthSquared() < 1e-9f ? 0 : Math.Min(1, Math.Max(0, Vector3.Dot(middle - from, step) / step.LengthSquared()));
            return (from + step * t - middle).Length() < PickupRules.SmokeRadius;
        }
    }

    /// <summary>What each pick-up does. The host runs these, and anyone can be on either end of them.</summary>
    public static class PickupRules
    {
        public const float BananaRadius = 0.75f;
        public const double BananaOwnerDelay = 1.5;     // time to get off your own peel
        public const double BananaTime = 60;
        public const float BananaBehind = 1.2f;         // metres behind you
        public const float SlipSpeed = 0.35f;           // share of your speed kept
        public const float SlipLift = 4f;
        public const float SlipStun = 1.1f;
        public const float SlipDamage = 5f;

        public const float FreezeTime = 1.5f;
        public const float FreezeRange = 35f;
        public const float FreezeDegrees = 8f;          // helps aim, like the bow

        public const float SwapRange = 150f;

        public const float BoostTime = 3f;
        public const float BoostSpeed = 1.5f;

        public const float FistForce = 26f;
        public const float FistRange = 4.5f;
        public const float FistHalfAngle = 70f;
        public const float FistHeight = 2.5f;
        public const float FistForwards = 5f;           // at most, so a punch from behind is an uppercut and not a free ride
        public const float FistStun = 1.2f;
        public const float FistDamage = 20f;

        public const float HealAmount = 60f;

        public const float ShieldTime = 8f;
        public const float ShieldCover = 1.5f;

        public const float SmokeTime = 6f;
        public const float SmokeRadius = 5f;
        public const float SmokeHeight = 1.5f;

        public const float FloatTime = 2.5f;
        public const float FloatRise = 4f;              // metres per second
        public const float FloatAcceleration = 60f;     // stops a long fall in about a third of a second

        public const float HornRange = 12f;
        public const float HornHeight = 5f;
        public const float HornLift = 5.5f;
        public const float HornStun = 0.6f;

        /// <summary>How a runner moves after stepping on a peel, or null if their shield took it. The peel is used up either way.</summary>
        public static ShoveHit? Slip(ShoveBody runner, Vector3 velocity, double now)
        {
            if (!Land(runner, now)) return null;
            return new ShoveHit { TargetId = runner.PlayerId, Knockback = new Vector3(velocity.X * SlipSpeed, SlipLift, velocity.Z * SlipSpeed), Damage = SlipDamage, Stun = SlipStun };
        }

        /// <summary>Freezes the runner nearest the middle of the view. `canSee` says if platforms or smoke are in the way.</summary>
        public static ShoveBody Freeze(ShoveBody user, Vector3 direction, IEnumerable<ShoveBody> others, double now, Func<Vector3, Vector3, bool> canSee = null)
        {
            var from = user.Position + Vector3.UnitY * BowRules.ShootHeight;
            direction = Vector3.Normalize(direction);
            ShoveBody best = null;
            float closest = (float)Math.Cos(FreezeDegrees * Math.PI / 180);
            foreach (var target in Open(user, others, now))
            {
                var middle = target.Position + Vector3.UnitY * (BowRules.RunnerHeight / 2);
                var offset = middle - from;
                float distance = offset.Length();
                if (distance > FreezeRange || distance < 0.01f) continue;
                // Someone right next to you is easy to hit even when they aren't quite in the middle.
                float closeness = Vector3.Dot(offset / distance, direction), miss = (offset - direction * Vector3.Dot(offset, direction)).Length();
                if (closeness > 0 && miss < BowRules.HitRadius) closeness = Math.Max(closeness, closest);
                if (closeness < closest || (canSee != null && !canSee(from, middle))) continue;
                closest = closeness;
                best = target;
            }
            if (best == null || !Land(best, now)) return best;
            best.Effects.Freeze();
            best.ImmuneUntil = now + FreezeTime + ShoveRules.ImmunityAfterHit; // from when they thaw
            return best;
        }

        /// <summary>The next runner ahead, or null if there's nobody to swap with. You must be standing on something, so nobody is handed your fall.</summary>
        public static ShoveBody SwapTarget(ShoveBody user, IEnumerable<ShoveBody> others, double now) => !user.Grounded ? null :
            Open(user, others, now).Where(o => o.Position.Z > user.Position.Z + 1 && o.Position.Z < user.Position.Z + SwapRange)
                .OrderBy(o => o.Position.Z).FirstOrDefault();

        /// <summary>
        /// Trades places. False means the target's shield took it. The game layer also trades their velocities, and gives each
        /// the last checkpoint behind their new place, or the one sent back could jump off and respawn ahead again.
        /// </summary>
        public static bool Swap(ShoveBody user, ShoveBody target, double now)
        {
            if (!Land(target, now)) return false;
            (user.Position, target.Position) = (target.Position, user.Position);
            (user.Grounded, target.Grounded) = (target.Grounded, user.Grounded);
            user.ImmuneUntil = Math.Max(user.ImmuneUntil, now + ShoveRules.ImmunityAfterHit);
            return true;
        }

        /// <summary>One enormous shove. It doesn't wait for the shove cooldown or use it up. Shields are popped, not listed.</summary>
        public static List<ShoveHit> Punch(ShoveBody user, IEnumerable<ShoveBody> others, double now)
        {
            var facing = Flat(user.Facing, Vector3.UnitZ);
            float minDot = (float)Math.Cos(FistHalfAngle * Math.PI / 180);
            var hits = new List<ShoveHit>();
            foreach (var target in Open(user, others, now).ToList())
            {
                var offset = target.Position - user.Position;
                var direction = Flat(offset, facing);
                if (Math.Abs(offset.Y) > FistHeight || new Vector2(offset.X, offset.Z).Length() > FistRange || Vector3.Dot(direction, facing) < minDot || !Land(target, now)) continue;
                float force = FistForce * (1 - target.Stats.ShoveResist);
                var push = direction * force + Vector3.UnitY * (force * ShoveRules.UpwardShare);
                push.Z = Math.Min(push.Z, FistForwards);
                hits.Add(new ShoveHit { TargetId = target.PlayerId, Knockback = push, Damage = FistDamage, Stun = FistStun });
            }
            return hits;
        }

        /// <summary>
        /// Everyone the horn frightens. They all drop what's in their hands. Only those on the ground hop, so it never
        /// ruins a jump: anyone in the air gets a hit with no knockback and no stun.
        /// </summary>
        public static List<ShoveHit> Honk(ShoveBody user, IEnumerable<ShoveBody> others, double now)
        {
            var hits = new List<ShoveHit>();
            foreach (var target in Open(user, others, now).ToList())
            {
                var offset = target.Position - user.Position;
                if (Math.Abs(offset.Y) > HornHeight || new Vector2(offset.X, offset.Z).Length() > HornRange || !Land(target, now)) continue;
                hits.Add(target.Grounded ? new ShoveHit { TargetId = target.PlayerId, Knockback = Vector3.UnitY * HornLift, Stun = HornStun } : new ShoveHit { TargetId = target.PlayerId });
            }
            return hits;
        }

        /// <summary>False, and the kit is kept, if there's nothing to heal.</summary>
        public static bool Heal(Health health)
        {
            if (health.IsGone || health.Current >= health.Most) return false;
            health.Heal(HealAmount);
            return true;
        }

        /// <summary>Upwards speed for the next step while holding balloons.</summary>
        public static float Lift(float speed, float dt) => speed < FloatRise ? Math.Min(FloatRise, speed + FloatAcceleration * dt) : speed;

        private static IEnumerable<ShoveBody> Open(ShoveBody user, IEnumerable<ShoveBody> others, double now) =>
            others.Where(o => o.PlayerId != user.PlayerId && now >= o.ImmuneUntil);

        private static bool Land(ShoveBody target, double now)
        {
            if (!target.Effects.TakeHit()) return false;
            target.ImmuneUntil = now + ShoveRules.ImmunityAfterHit;
            return true;
        }

        private static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.Y = 0;
            return v.LengthSquared() < 1e-6f ? fallback : Vector3.Normalize(v);
        }
    }

    /// <summary>Decides what a box gives. Runners further back get stronger things more often.</summary>
    public static class ItemBox
    {
        public const float KitBelow = 80f;  // no first aid kits for the healthy, who couldn't use them

        /// <summary>Blends the item's two weights by place, as the upgrade draft does.</summary>
        public static double WeightFor(ItemDef item, int place, int playerCount, float health)
        {
            if (item.Id == "first_aid_kit" && health > KitBelow) return 0;
            double t = playerCount <= 1 ? 0 : (place - 1) / (double)(playerCount - 1);
            return item.FirstPlaceWeight + (item.LastPlaceWeight - item.FirstPlaceWeight) * t;
        }

        public static ItemDef Roll(Rng rng, int place, int playerCount, float health, IReadOnlyList<ItemDef> catalog = null)
        {
            catalog ??= ItemCatalog.All;
            var weights = catalog.Select(i => WeightFor(i, place, playerCount, health)).ToArray();
            double roll = rng.NextDouble() * weights.Sum();
            for (int i = 0; i < weights.Length; i++)
            {
                if (roll < weights[i]) return catalog[i];
                roll -= weights[i];
            }
            return catalog[Array.FindLastIndex(weights, w => w > 0)];
        }
    }

    /// <summary>What a runner is carrying: one in hand, and more in their pockets with Big Pockets.</summary>
    public sealed class HeldItems
    {
        private readonly List<ItemDef> _items = new List<ItemDef>();

        /// <summary>The one in hand comes first.</summary>
        public IReadOnlyList<ItemDef> All => _items;
        public ItemDef InHand => _items.Count > 0 ? _items[0] : null;

        /// <summary>Goes in an empty hand, then an empty pocket. With no room it replaces what's in hand.</summary>
        public void Give(ItemDef item, int slots)
        {
            if (_items.Count > 0 && _items.Count >= slots) _items[0] = item;
            else _items.Add(item);
        }

        public void Switch()
        {
            if (_items.Count < 2) return;
            _items.Add(_items[0]);
            _items.RemoveAt(0);
        }

        /// <summary>Used up or dropped. The next one comes out of the pocket.</summary>
        public void Remove() { if (_items.Count > 0) _items.RemoveAt(0); }
    }
}
