using System.Collections.Generic;

namespace FootRace.Core
{
    public sealed class ItemDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }

        public ItemDef(string id, string name, string description)
        {
            Id = id; Name = name; Description = description;
        }
    }

    /// <summary>Single-use pick-ups found on the course. The game layer implements the effects.</summary>
    public static class ItemCatalog
    {
        public static readonly IReadOnlyList<ItemDef> All = new[]
        {
            new ItemDef("banana", "Banana Peel", "Drop it behind you. Whoever steps on it slips."),
            new ItemDef("freeze_ray", "Freeze Ray", "Freezes the runner you hit for 1.5 seconds."),
            new ItemDef("swap", "Swapper", "Trade places with the runner ahead of you."),
            new ItemDef("energy_drink", "Energy Drink", "Run much faster for 3 seconds."),
            new ItemDef("bow", "Bow and Arrow", "Three sucker arrows. Each one knocks a runner back."),
            new ItemDef("pistol", "Pistol", "Eight quick shots. Each one stings and slows a runner down."),
            new ItemDef("sniper", "Sniper Rifle", "Two huge shots from any distance. Aim first, or you'll miss."),
            new ItemDef("rope_spear", "Rope Spear", "Lock on to a runner, then reel them in to just in front of you."),
            new ItemDef("giant_fist", "Giant Fist", "Your next shove is enormous."),
        };

        public static ItemDef Roll(Rng rng) => All[rng.NextInt(All.Count)];
    }
}
