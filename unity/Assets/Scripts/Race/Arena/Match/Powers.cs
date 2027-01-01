using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// What someone's power cards do in a fight, all added up. How they run and jump, and how much health they have, comes from CharacterStats instead,
    /// as it does on the courses.
    /// </summary>
    public sealed class Boosts
    {
        public static readonly Boosts None = new Boosts();

        private const float MostFire = 1.8f, LeastSpread = 0.35f, LeastPush = 0.3f;

        // Times as much as usual.
        public float Fire = 1, Reload = 1, Rounds = 1, Spread = 1, Kick = 1; // the gun
        public float Damage = 1, Head = 1, Smack = 1;                       // what their hits do
        public float Push = 1, Heal = 1;                                    // how far they're pushed, and how soon and quickly health comes back
        public float DashBack = 1;
        /// <summary>The share of the damage they do that heals them, and health for each knockout.</summary>
        public float Leech, Meal;
        /// <summary>How many dashes they can have ready.</summary>
        public int Dashes;
        /// <summary>A knockout fills their gun, and the first hit that would finish them doesn't.</summary>
        public bool Refills, Hat;

        public static Boosts From(IReadOnlyList<UpgradeDef> cards)
        {
            if (cards == null || cards.Count == 0) return None;
            var all = new Boosts();
            foreach (var card in cards) ArenaPowers.Apply(card, all);
            all.Fire = Math.Min(MostFire, all.Fire);
            all.Spread = Math.Max(LeastSpread, all.Spread);
            all.Push = Math.Max(LeastPush, all.Push);
            return all;
        }

        /// <summary>A gun in their hands. The gun itself if nothing changes it.</summary>
        public GunDef Tune(GunDef gun) => Fire == 1 && Reload == 1 && Rounds == 1 && Spread == 1 && Kick == 1 ? gun : gun.Tuned(this);

        public float DamageOf(GunHit hit) => hit.Gun == GunCatalog.Smacker ? Smack : Damage * (hit.Head ? Head : 1);
    }

    /// <summary>The cards on offer between rounds of a Power-Up Showdown. The ones that suit both games are the courses' own.</summary>
    public static class ArenaPowers
    {
        private static readonly Dictionary<string, Action<Boosts>> Effects = new Dictionary<string, Action<Boosts>>();

        private static UpgradeDef New(string id, string name, string words, Rarity rarity, int most, Action<Boosts> does, params (Stat, float)[] stats)
        {
            Effects[id] = does;
            return new UpgradeDef(id, name, words, rarity, most, Ability.None, stats);
        }

        private static UpgradeDef Shared(string id) => UpgradeCatalog.All.First(u => u.Id == id);

        public static readonly IReadOnlyList<UpgradeDef> All = new[]
        {
            Shared("quick_feet"), Shared("spring_socks"), Shared("second_breakfast"),
            New("quick_hands", "Quick Hands", "Reload 25% faster.", Rarity.Common, 3, b => b.Reload *= 1.25f),
            New("itchy_finger", "Itchy Finger", "Your gun fires 12% faster.", Rarity.Common, 3, b => b.Fire *= 1.12f),
            New("bandolier", "Bandolier", "Your gun holds 35% more.", Rarity.Common, 3, b => b.Rounds *= 1.35f),
            New("steady_hands", "Steady Hands", "Shots from the hip land 30% closer.", Rarity.Common, 2, b => b.Spread *= 0.7f),

            Shared("racing_shoes"),
            New("dash", "Dash", "Press E to dash. Each one you have stores another.", Rarity.Uncommon, 2, b => b.Dashes++),
            New("hot_barrel", "Hot Barrel", "Your gun fires 22% faster.", Rarity.Uncommon, 2, b => b.Fire *= 1.22f),
            New("heavy_rounds", "Heavy Rounds", "Your shots hurt 15% more.", Rarity.Uncommon, 2, b => b.Damage *= 1.15f),
            New("patched_up", "Patched Up", "Health comes back sooner, and twice as fast.", Rarity.Uncommon, 2, b => b.Heal *= 2),
            New("shock_absorber", "Shock Absorber", "Half the recoil, and hits push you half as far.", Rarity.Uncommon, 1, b => { b.Kick *= 0.5f; b.Push *= 0.5f; }),
            New("lunch_break", "Lunch Break", "Every knockout gives you 40 health.", Rarity.Uncommon, 2, b => b.Meal += 40),

            Shared("double_jump"),
            New("thirsty_straw", "Thirsty Straw", "A quarter of the damage you do heals you.", Rarity.Rare, 1, b => b.Leech += 0.25f),
            New("fresh_mag", "Fresh Mag", "Every knockout fills your gun.", Rarity.Rare, 1, b => b.Refills = true),
            New("headhunter", "Headhunter", "Head shots hurt 40% more.", Rarity.Rare, 1, b => b.Head *= 1.4f),
            New("heavy_hitter", "Heavy Hitter", "One smack and they're out.", Rarity.Rare, 1, b => b.Smack *= 10),

            Shared("rocket_legs"),
            New("overclocked", "Overclocked", "Fire and reload 35% faster.", Rarity.Legendary, 1, b => { b.Fire *= 1.35f; b.Reload *= 1.35f; }),
            New("hard_hat", "Hard Hat", "Saves you from one knockout in every round.", Rarity.Legendary, 1, b => b.Hat = true),
            New("afterburner", "Afterburner", "Two more dashes, and they come back twice as fast.", Rarity.Legendary, 1, b => { b.Dashes += 2; b.DashBack *= 2; }),
        };

        internal static void Apply(UpgradeDef card, Boosts to)
        {
            if (Effects.TryGetValue(card.Id, out var does)) does(to);
        }
    }
}
