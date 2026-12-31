using System.Numerics;

namespace FootRace
{
    public static partial class ArenaMaps
    {
        /// <summary>
        /// Inside a clock, going up: a floor of cogs, a ring of balcony, half a ring above it, and a bridge across the top. Everything looks onto the
        /// round table in the middle, and under that the weights go down a shaft with no bottom.
        /// </summary>
        private static ArenaMap ClockTower()
        {
            var map = new ArenaMap
            {
                Id = "clock_tower", Name = "Clock Tower", Blurb = "Four floors of cogs. Whoever's above you has the upper hand.",
                LavaLevel = -14, HalfWidth = 13, HalfLength = 13, Hill = new Vector3(0, 3, 0), HillRadius = 3.4f,
            };
            var b = new ArenaBuilder(map);
            b.Twice(() =>
            {
                b.Span("floor", -13, 2.5f, 13, 13, 0, -4);
                b.Span("floor", -13, -2.5f, -2.5f, 2.5f, 0, -4);
                b.Span("wall", -14, 13, 14, 14, 15, -4);
                b.Span("wall", -14, -13, -13, 13, 15, -4);
            });
            b.Slab("table", -3.5f, -3.5f, 3.5f, 3.5f, 3, 0.5f);
            b.Solid("weight", 0, 0, 2, 2, 2.5f, -14);
            b.Slab("deck", -1.25f, -9, 1.25f, 9, 6.2f, 0.3f); // the bridge over it all
            b.Twice(() =>
            {
                // The first ring, all the way round, with a bridge from each side to the table.
                b.Slab("deck", -13, 9, 13, 13, 3);
                b.Slab("deck", -13, -9, -9, 9, 3);
                b.Slab("deck", -9, -1.2f, -3.5f, 1.2f, 3);
                b.Stairs("stairs", -9, 7.6f, -1, 0, 2.4f, 0, 3);
                // The second, only front and back.
                b.Slab("deck", -13, 9, 13, 13, 6.2f, 0.3f);
                b.Stairs("stairs", -11.5f, 9, 0, 1, 2, 3, 6.2f);
                b.Solid("crate", 11.4f, 7.6f, 2, 2, 4.6f, 3);
                b.Solid("crate", 7.4f, 7.8f, 2, 2, 1.5f);
                b.Run(12.5f, -9, 13, 9, 9, 3.4f); // from one half of the top ring to the other
                b.Solid("cog", -6, 4.4f, 3, 0.8f, 2.2f);
                b.Solid("cog", 6.2f, 3.6f, 3, 1, 1.1f);
                b.Post("pillar", 9.4f, 9.4f, 0.8f, 0.8f, 3);
                b.Post("pillar", -9.4f, 9.4f, 0.8f, 0.8f, 3);
                b.Post("pillar", 9.4f, 9.4f, 0.8f, 0.8f, 6.2f, 3);
                b.Post("pillar", -9.2f, 9.8f, 1.2f, 1.2f, 6.2f, 3);
                b.Solid("crate", 2.6f, 6.2f, 2, 2, 1.5f);
                b.Rail("rail", 2.6f, 9.7f, 7, 9.7f, 3);
                b.Rail("rail", -9.7f, -6.6f, -9.7f, -3, 3);
                b.Rail("rail", 3, 9.7f, 8, 9.7f, 6.2f);
                b.Rail("rail", -8, 9.7f, -4, 9.7f, 6.2f);
                b.Post("cog", 1.5f, 11.8f, 0.8f, 2.4f, 6.2f, 3);
                b.Solid("cog", 0, 12.2f, 3, 1.2f, 7.4f, 6.2f);
                b.Rail("rail", -2.6f, 2.61f, 2.6f, 2.61f, 0);

                b.Spawn(-11.8f, 0, 11.8f, -11, 4, 1);
                b.Spawn(-9.6f, 0, 12.2f, 0, 11.4f, 1);
                b.Spawn(-11.6f, 3, 11.6f, -5, 11, 1);
                b.Spawn(-12, 0, 9.4f, -11.4f, 0, 1);
                b.Spawn(-11.4f, 3, 0, -4, 0);
                b.Spawn(11.4f, 0, 11.6f, 6, 8);
                b.Spawn(5, 3, 11.6f, 0, 4);
                b.Spawn(10.8f, 6.2f, 11.4f, 0, 0);
                b.Spawn(-6, 6.2f, 11.6f, 0, 0);
                b.Health(-4.2f, 0, 0);
                b.Health(5, 6.2f, 11.2f);
                b.Gun(-6, 3, 0);
                b.Gun(0, 0, 6);
                b.Gun(0, 6.2f, 7);
            });
            b.Gun(0, 3, 0);
            return map;
        }
    }
}
