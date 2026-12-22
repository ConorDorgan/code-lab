using System;
using System.Collections.Generic;
using System.Linq;

namespace FootRace.Core
{
    public enum Rarity { Common, Uncommon, Rare, Legendary }

    public enum Stat
    {
        MoveSpeed, JumpHeight, AirControl, AirJumps,
        ShoveForce, ShoveRange, ShoveCooldown, ShoveResist,
        RespawnTime, ItemSlots,
        MaxHealth, HealRate, HurtSlowdown, BiteDamage, FreeUse
    }

    /// <summary>Upgrades that change what a runner can do. The game layer implements each one.</summary>
    [Flags]
    public enum Ability
    {
        None = 0,
        FullCircleShove = 1,
        GrapplingHook = 2,
        Glide = 4,
        SpringLanding = 8
    }

    public sealed class UpgradeDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public Rarity Rarity { get; }
        public int MaxStacks { get; }
        public Ability Ability { get; }
        public IReadOnlyDictionary<Stat, float> Effects { get; }

        public UpgradeDef(string id, string name, string description, Rarity rarity, int maxStacks,
            Ability ability = Ability.None, params (Stat stat, float amount)[] effects)
        {
            Id = id; Name = name; Description = description; Rarity = rarity;
            MaxStacks = maxStacks; Ability = ability;
            Effects = effects.ToDictionary(e => e.stat, e => e.amount);
        }
    }

    public static class UpgradeCatalog
    {
        // Amounts are fractions of the base value (0.08 = +8%), except AirJumps and
        // ItemSlots, which are whole numbers, and ShoveResist and FreeUse, which are 0-1 fractions.
        public static readonly IReadOnlyList<UpgradeDef> All = new[]
        {
            new UpgradeDef("quick_feet", "Quick Feet", "Run 6% faster.", Rarity.Common, 5, Ability.None, (Stat.MoveSpeed, 0.06f)),
            new UpgradeDef("spring_socks", "Spring Socks", "Jump 10% higher.", Rarity.Common, 5, Ability.None, (Stat.JumpHeight, 0.10f)),
            new UpgradeDef("air_legs", "Air Legs", "Steer 30% better in the air.", Rarity.Common, 3, Ability.None, (Stat.AirControl, 0.30f)),
            new UpgradeDef("gym_membership", "Gym Membership", "Shove 20% harder.", Rarity.Common, 4, Ability.None, (Stat.ShoveForce, 0.20f)),
            new UpgradeDef("quick_recovery", "Quick Recovery", "Respawn 20% faster.", Rarity.Common, 3, Ability.None, (Stat.RespawnTime, -0.20f)),
            new UpgradeDef("second_breakfast", "Second Breakfast", "Have 25% more health.", Rarity.Common, 3, Ability.None, (Stat.MaxHealth, 0.25f)),
            new UpgradeDef("iron_pants", "Iron Pants", "Dog bites hurt 60% less.", Rarity.Common, 1, Ability.None, (Stat.BiteDamage, -0.60f)),

            new UpgradeDef("racing_shoes", "Racing Shoes", "Run 12% faster.", Rarity.Uncommon, 3, Ability.None, (Stat.MoveSpeed, 0.12f)),
            new UpgradeDef("long_arms", "Long Arms", "Shove from 40% further away.", Rarity.Uncommon, 2, Ability.None, (Stat.ShoveRange, 0.40f)),
            new UpgradeDef("itchy_palms", "Itchy Palms", "Shove recharges 25% faster.", Rarity.Uncommon, 2, Ability.None, (Stat.ShoveCooldown, -0.25f)),
            new UpgradeDef("heavy_boots", "Heavy Boots", "Shoves push you 30% less.", Rarity.Uncommon, 2, Ability.None, (Stat.ShoveResist, 0.30f)),
            new UpgradeDef("big_pockets", "Big Pockets", "Carry one more pick-up.", Rarity.Uncommon, 2, Ability.None, (Stat.ItemSlots, 1f)),

            new UpgradeDef("fast_healer", "Fast Healer", "Health comes back sooner, and twice as fast.", Rarity.Uncommon, 2, Ability.None, (Stat.HealRate, 1f)),
            new UpgradeDef("stiff_upper_lip", "Stiff Upper Lip", "Being hurt slows you half as much.", Rarity.Uncommon, 1, Ability.None, (Stat.HurtSlowdown, -0.50f)),

            new UpgradeDef("lucky_clover", "Lucky Clover", "A third of the time, using a pick-up is free.", Rarity.Rare, 2, Ability.None, (Stat.FreeUse, 0.33f)),
            new UpgradeDef("double_jump", "Double Jump", "Jump once more in mid-air.", Rarity.Rare, 2, Ability.None, (Stat.AirJumps, 1f)),
            new UpgradeDef("shockwave", "Shockwave", "Your shove hits everyone around you.", Rarity.Rare, 1, Ability.FullCircleShove),
            new UpgradeDef("umbrella", "Umbrella", "Hold jump while falling to glide.", Rarity.Rare, 1, Ability.Glide),
            new UpgradeDef("moon_boots", "Moon Boots", "Jump 35% higher.", Rarity.Rare, 1, Ability.None, (Stat.JumpHeight, 0.35f)),

            new UpgradeDef("grappling_hook", "Grappling Hook", "Press G to pull yourself to a ledge.", Rarity.Legendary, 1, Ability.GrapplingHook),
            new UpgradeDef("rocket_legs", "Rocket Legs", "Run 18% faster and jump 25% higher.", Rarity.Legendary, 1, Ability.None, (Stat.MoveSpeed, 0.18f), (Stat.JumpHeight, 0.25f)),
            new UpgradeDef("trampoline_butt", "Trampoline Butt", "Bounce after long falls and launch anyone nearby.", Rarity.Legendary, 1, Ability.SpringLanding),
        };
    }

    /// <summary>A runner's final numbers after upgrades.</summary>
    public sealed class CharacterStats
    {
        public const float Gravity = 25f;

        public float MoveSpeed { get; private set; } = 8f;          // metres per second
        public float JumpHeight { get; private set; } = 1.8f;       // metres
        public float AirAcceleration { get; private set; } = 25f;   // metres per second squared
        public int AirJumps { get; private set; }
        public float ShoveForce { get; private set; } = 11f;        // metres per second given to the target
        public float ShoveRange { get; private set; } = 2f;         // metres
        public float ShoveCooldown { get; private set; } = 2.5f;    // seconds
        public float ShoveResist { get; private set; }              // 0 = none, 1 = immovable
        public float RespawnTime { get; private set; } = 2.5f;      // seconds
        public int ItemSlots { get; private set; } = 1;
        public float MaxHealth { get; private set; } = 100f;
        public float HealRate { get; private set; } = 1f;           // times faster, and sooner after being hurt
        public float HurtSlowdown { get; private set; } = 1f;       // share of the usual slowdown when hurt
        public float BiteDamage { get; private set; } = 1f;         // multiply a dog's damage by this
        public float FreeUse { get; private set; }                  // chance that using a pick-up doesn't use it up
        public Ability Abilities { get; private set; }

        public float JumpVelocity => (float)Math.Sqrt(2 * Gravity * JumpHeight);

        public static CharacterStats From(IEnumerable<UpgradeDef> upgrades)
        {
            var list = upgrades.ToList();
            float Sum(Stat s) => list.Sum(u => u.Effects.TryGetValue(s, out var v) ? v : 0f);
            // Reductions stop at 40% of the base value so stacks can't reach zero.
            float Scale(Stat s) => Math.Max(0.4f, 1f + Sum(s));

            var r = new CharacterStats();
            r.MoveSpeed *= Scale(Stat.MoveSpeed);
            r.JumpHeight *= Scale(Stat.JumpHeight);
            r.AirAcceleration *= Scale(Stat.AirControl);
            r.AirJumps += (int)Sum(Stat.AirJumps);
            r.ShoveForce *= Scale(Stat.ShoveForce);
            r.ShoveRange *= Scale(Stat.ShoveRange);
            r.ShoveCooldown *= Scale(Stat.ShoveCooldown);
            r.ShoveResist = Math.Min(0.8f, Sum(Stat.ShoveResist));
            r.RespawnTime *= Scale(Stat.RespawnTime);
            r.ItemSlots += (int)Sum(Stat.ItemSlots);
            r.MaxHealth *= Scale(Stat.MaxHealth);
            r.HealRate *= Scale(Stat.HealRate);
            r.HurtSlowdown *= Scale(Stat.HurtSlowdown);
            r.BiteDamage *= Scale(Stat.BiteDamage);
            r.FreeUse = Math.Min(0.8f, Sum(Stat.FreeUse));
            foreach (var u in list) r.Abilities |= u.Ability;
            return r;
        }

        /// <summary>The host rolls this each time a pick-up is used. True means it isn't used up.</summary>
        public bool UseIsFree(Rng rng) => FreeUse > 0 && rng.NextDouble() < FreeUse;

        public bool Has(Ability ability) => (Abilities & ability) != 0;
    }

    /// <summary>Rolls the "pick 1 of 3" offer. Lower finishers get better rarity odds.</summary>
    public static class UpgradeDraft
    {
        public const int OfferSize = 3;

        // Order: Common, Uncommon, Rare, Legendary. Players in between are blended.
        private static readonly double[] FirstPlaceOdds = { 70, 25, 5, 0 };
        private static readonly double[] LastPlaceOdds = { 20, 35, 30, 15 };

        public static double[] OddsFor(int place, int playerCount)
        {
            double t = playerCount <= 1 ? 0 : (place - 1) / (double)(playerCount - 1);
            return FirstPlaceOdds.Select((first, i) => first + (LastPlaceOdds[i] - first) * t).ToArray();
        }

        // How much a computer rival wants each rarity.
        private static readonly double[] RivalTaste = { 1, 2, 4, 6 };

        /// <summary>Which of its offer a computer rival takes.</summary>
        public static int Choose(Rng rng, IReadOnlyList<UpgradeDef> offer)
        {
            double roll = rng.NextDouble() * offer.Sum(u => RivalTaste[(int)u.Rarity]);
            for (int i = 0; i < offer.Count; i++)
            {
                if (roll < RivalTaste[(int)offer[i].Rarity]) return i;
                roll -= RivalTaste[(int)offer[i].Rarity];
            }
            return offer.Count - 1;
        }

        public static List<UpgradeDef> Roll(Rng rng, int place, int playerCount,
            IReadOnlyCollection<UpgradeDef> owned, IReadOnlyList<UpgradeDef> catalog = null)
        {
            var available = (catalog ?? UpgradeCatalog.All)
                .Where(u => owned.Count(o => o.Id == u.Id) < u.MaxStacks).ToList();
            var odds = OddsFor(place, playerCount);
            var offer = new List<UpgradeDef>();

            while (offer.Count < OfferSize && available.Count > 0)
            {
                // Only roll rarities that still have something to offer.
                var weights = odds.Select((w, i) => available.Any(u => (int)u.Rarity == i) ? w : 0).ToArray();
                double total = weights.Sum();
                List<UpgradeDef> pool = available;
                if (total > 0)
                {
                    double roll = rng.NextDouble() * total;
                    int rarity = Array.FindLastIndex(weights, w => w > 0);
                    for (int i = 0; i < weights.Length; i++)
                    {
                        if (roll < weights[i]) { rarity = i; break; }
                        roll -= weights[i];
                    }
                    pool = available.Where(u => (int)u.Rarity == rarity).ToList();
                }
                var pick = pool[rng.NextInt(pool.Count)];
                offer.Add(pick);
                available.Remove(pick);
            }
            return offer;
        }
    }
}
