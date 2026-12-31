using System.Numerics;

namespace FootRace
{
    public static partial class ArenaMaps
    {
        /// <summary>
        /// A foundry round a pit of molten metal. A slab hangs from the crane over the middle: everyone sees it, and there are seven ways on.
        /// Balconies left and right, furnaces top and bottom, and orange walls to run along over the melt.
        /// </summary>
        private static ArenaMap Meltdown()
        {
            var map = new ArenaMap
            {
                Id = "meltdown", Name = "Meltdown", Blurb = "Fight for the crane slab over a pit of molten metal.",
                LavaLevel = -2.4f, HasLava = true, HalfWidth = 22, HalfLength = 18, Hill = new Vector3(0, 3, 0), HillRadius = 4,
            };
            var b = new ArenaBuilder(map);
            b.Twice(() =>
            {
                b.Span("floor", -22, 7, 22, 18, 0, -6);
                b.Span("floor", -22, -7, -9, 7, 0, -6);
                b.Span("wall", -23, 18, 23, 19, 9, -6);
                b.Span("wall", -23, -18, -22, 18, 9, -6);
            });
            b.Slab("hung", -4, -3.5f, 4, 3.5f, 3, 0.5f);
            b.Solid("ingot", 0, 0, 3, 3, 0, -6);
            b.Twice(() =>
            {
                // The balcony, with a corridor under it.
                b.Slab("deck", -22, -9, -17, 9, 3);
                b.Slab("deck", -17, -1.25f, -4, 1.25f, 3);
                b.Stairs("stairs", -19.5f, -9, 0, 1, 3, 0, 3);
                b.Solid("crate", -19.5f, 10.7f, 2, 2, 1.5f);
                b.Post("pillar", -17.5f, 6, 1, 1, 3);
                b.Post("pillar", -17.5f, -6, 1, 1, 3);
                b.Post("machine", -20.9f, 0, 2.2f, 5, 3);
                b.Rail("rail", -17.7f, 1.6f, -17.7f, 5, 3);
                b.Rail("rail", -17.7f, -6, -17.7f, -2.6f, 3);
                // The floor between it and the pit.
                b.Solid("machine", -12.6f, 4.6f, 1.6f, 3, 2.4f);
                b.Solid("cover", -12, -4.2f, 3, 1, 1.1f);
                // The furnace, and the lane past it.
                b.Span("furnace", -4, 13, 4, 18, 4.4f);
                b.Solid("crate", -5.2f, 16, 2.4f, 2.4f, 1.6f);
                b.Solid("crate", 3.6f, 8.2f, 2.6f, 2, 1.5f);
                b.Solid("machine", -13.6f, 10.6f, 2.4f, 3, 3.4f);
                b.Solid("machine", 12, 14, 3, 2.4f, 3.4f);
                b.Solid("cover", -9, 15.6f, 1, 3, 1.1f);
                b.Solid("machine", 8.6f, 10.4f, 3, 1.4f, 2.2f);
                b.Solid("machine", 16.4f, 12.8f, 1.6f, 4, 2.2f);
                b.Run(-9, 6.9f, 1.5f, 7.6f, 4.4f, -2);
                b.Solid("ingot", -4.9f, -2, 2.6f, 2.6f, 0, -6);

                b.Spawn(-19.4f, 0, 6.8f, -15, 12, 1);
                b.Spawn(-16.4f, 0, -16.4f, -8, -15, 1);
                b.Spawn(-15.6f, 0, 16.4f, -8, 12, 1);
                b.Spawn(-21, 0, -7.6f, -21, 0, 1);
                b.Spawn(-19.2f, 0, 4.4f, -14, 1);
                b.Spawn(-7.5f, 0, 9.6f, 6, 10);
                b.Spawn(20.8f, 0, 16, 10, 15.6f);
                b.Spawn(-15.5f, 0, 0, -10, -1);
                b.Spawn(-19.5f, 3, 7.5f, -8, 0);
                b.Spawn(7, 0, 15.5f, 0, 9);
                b.Health(0, 4.4f, 15.5f);
                b.Health(-13.5f, 0, 0);
                b.Gun(-6, 3, 0);
                b.Gun(0.5f, 0, 10.4f);
                b.Gun(-19.5f, 3, -3);
            });
            b.Gun(0, 0, 0);
            return map;
        }
    }
}
