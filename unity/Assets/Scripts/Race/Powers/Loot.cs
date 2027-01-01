using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// Every pick-up in the Unity game, and who gets which. Core's are here with new chances, and the ones after them are only in Unity: Powers has what
    /// those do. What a box gives goes by how many metres someone is behind the leader, not by their place.
    /// An item's two weights are how often it comes up in the lead and from FarBehind metres back.
    /// </summary>
    public static class Loot
    {
        public const string Storm = "storm_curse", Meteors = "meteor_shower", Chicken = "homing_chicken", Potato = "hot_potato", Wave = "earthshaker", Rocket = "rocket_ride", Trick = "trick_box", Mirror = "magic_mirror";

        /// <summary>From here on back, the chances don't get any better.</summary>
        public const float FarBehind = 60;
        /// <summary>From here on back, boxes can give the big ones.</summary>
        public const float BigFrom = 25;
        /// <summary>Alone with nobody to chase, boxes give what someone in the middle would get.</summary>
        private const float NobodyElse = 30;

        public static readonly IReadOnlyList<ItemDef> Powers = new[]
        {
            new ItemDef(Storm, "Storm Curse", "A thundercloud strikes at a runner for 6 seconds.", 0, 20),
            new ItemDef(Meteors, "Meteor Shower", "Burning rocks rain down all around the leader.", 0, 16),
            new ItemDef(Chicken, "Homing Chicken", "Flies after the leader and blows up. A good swing bats it back.", 0, 18),
            new ItemDef(Potato, "Hot Potato", "Sticks a bomb to the next runner ahead. They can pass it on.", 0, 16),
            new ItemDef(Wave, "Earthshaker", "Trips everyone ahead of you who doesn’t jump.", 0, 16),
            new ItemDef(Rocket, "Rocket Ride", "Blasts you up the course, right to the heels of the leader.", 0, 16),
            new ItemDef(Trick, "Trick Box", "Leave it behind you. It looks just like a pick-up box.", 18, 0),
            new ItemDef(Mirror, "Magic Mirror", "For 12 seconds, sends the next curse back to whoever cast it.", 14, 2),
        };

        // The little things are for the lead, where there's nothing to catch up with.
        private static readonly Dictionary<string, (float Lead, float Far)> Chances = new Dictionary<string, (float, float)>
        {
            ["banana"] = (14, 2), ["freeze_ray"] = (4, 8), ["swap"] = (0, 8), ["energy_drink"] = (6, 12), ["bow"] = (8, 6), ["pistol"] = (6, 7), ["sniper"] = (3, 6),
            ["rope_spear"] = (2, 8), ["giant_fist"] = (6, 5), ["first_aid_kit"] = (8, 6), ["shield_bubble"] = (14, 4), ["smoke_bomb"] = (10, 2), ["balloons"] = (4, 5), ["air_horn"] = (6, 3)
        };

        // Nobody gets these from closer behind than this.
        private static readonly Dictionary<string, float> Least = new Dictionary<string, float>
        {
            [Wave] = 8, [Potato] = 8, [Chicken] = 15, [Storm] = BigFrom, [Meteors] = BigFrom, [Rocket] = 40
        };

        public static readonly IReadOnlyList<ItemDef> All = ItemCatalog.All.Select(i => Chances.TryGetValue(i.Id, out var c) ? new ItemDef(i.Id, i.Name, i.Description, c.Lead, c.Far) : i).Concat(Powers).ToList();

        private static readonly Dictionary<string, ItemDef> ById = All.ToDictionary(i => i.Id);

        /// <summary>Null if there's no such thing.</summary>
        public static ItemDef Find(string id) => id != null && ById.TryGetValue(id, out var item) ? item : null;

        /// <summary>Needs someone to use it on.</summary>
        private static bool NeedsOthers(string id) => id == Storm || id == Meteors || id == Chicken || id == Potato || id == Wave || id == "swap";

        /// <summary>How often this comes up this far behind the leader. behind is null for someone racing alone.</summary>
        public static float Weight(ItemDef item, float? behind, float health)
        {
            if (behind == null && NeedsOthers(item.Id)) return 0;
            if (item.Id == "first_aid_kit" && health > ItemBox.KitBelow) return 0;
            float back = behind ?? NobodyElse, lead = (float)item.FirstPlaceWeight, far = (float)item.LastPlaceWeight;
            if (lead <= 0 && Least.TryGetValue(item.Id, out float least) && back < least) return 0;
            return lead + (far - lead) * Math.Clamp(back / FarBehind, 0, 1);
        }

        /// <summary>Null if the host has left nothing to give.</summary>
        public static ItemDef Roll(Rng rng, float? behind, float health, IReadOnlyList<ItemDef> items)
        {
            float all = items.Sum(i => Weight(i, behind, health));
            if (all <= 0) return null;
            double roll = rng.NextDouble() * all;
            ItemDef last = null;
            foreach (var item in items)
            {
                float weight = Weight(item, behind, health);
                if (weight <= 0) continue;
                last = item;
                if ((roll -= weight) < 0) break;
            }
            return last;
        }
    }
}
