using System.Collections.Generic;

namespace FootRace.Core
{
    public sealed class ItemDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        /// <summary>How often a box gives it to whoever is in first and last place, compared with other items.</summary>
        public double FirstPlaceWeight { get; }
        public double LastPlaceWeight { get; }

        public ItemDef(string id, string name, string description, double firstPlaceWeight = 10, double lastPlaceWeight = 10)
        {
            Id = id; Name = name; Description = description;
            FirstPlaceWeight = firstPlaceWeight; LastPlaceWeight = lastPlaceWeight;
        }
    }

    /// <summary>Single-use pick-ups found on the course. PickupRules and WeaponRules hold the effects, and ItemBox decides who gets what.</summary>
    public static class ItemCatalog
    {
        public static readonly IReadOnlyList<ItemDef> All = new[]
        {
            new ItemDef("banana", "Banana Peel", "Drop it behind you. Whoever steps on it slips.", 22, 6),
            new ItemDef("freeze_ray", "Freeze Ray", "Freezes the runner you hit for 1.5 seconds.", 8, 12),
            new ItemDef("swap", "Swapper", "Trade places with the runner ahead of you.", 0, 12),
            new ItemDef("energy_drink", "Energy Drink", "Run much faster for 3 seconds.", 8, 16),
            new ItemDef("bow", "Bow and Arrow", "Three sucker arrows. Each one knocks a runner back.", 12, 12),
            new ItemDef("pistol", "Pistol", "Eight quick shots. They sting, and slow a runner down.", 10, 14),
            new ItemDef("sniper", "Sniper Rifle", "Two huge shots from any distance. Aim first, or you’ll miss.", 4, 10),
            new ItemDef("rope_spear", "Rope Spear", "Lock on to a runner, then reel them in to just in front of you.", 3, 16),
            new ItemDef("giant_fist", "Giant Fist", "Your next shove is enormous.", 6, 12),
            new ItemDef("first_aid_kit", "First Aid Kit", "Gives back 60 health.", 14, 12),
            new ItemDef("shield_bubble", "Shield Bubble", "Blocks the next hit. Lasts 8 seconds.", 14, 10),
            new ItemDef("smoke_bomb", "Smoke Bomb", "Leaves a cloud nobody can aim through.", 14, 5),
            new ItemDef("balloons", "Party Balloons", "Float up for 2.5 seconds, even out of a fall.", 6, 12),
            new ItemDef("air_horn", "Air Horn", "Everyone near you jumps and drops their pick-up.", 10, 8),
        };
    }
}
