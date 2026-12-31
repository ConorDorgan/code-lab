using System.Numerics;

namespace FootRace
{
    public static partial class ArenaMaps
    {
        /// <summary>
        /// The unfinished top of a skyscraper at dusk, with nothing round the edges but air. A lift core on the left, scaffolding up to a lookout
        /// on the right, a hole through the middle under the pouring deck, and hoardings to run along where the floor stops.
        /// </summary>
        private static ArenaMap ToppingOut()
        {
            var map = new ArenaMap
            {
                Id = "topping_out", Name = "Topping Out", Blurb = "Sixty floors up and no handrails. Mind the gap.",
                LavaLevel = -24, HalfWidth = 40, HalfLength = 40, Hill = new Vector3(0, 3, 0.5f), HillRadius = 4,
            };
            var b = new ArenaBuilder(map);
            b.Span("floor", -20, -14, -6, 15, 0, -1);
            b.Span("floor", 6, -15, 20, 14, 0, -1);
            b.Span("floor", -6, 5, 6, 10, 0, -1);
            b.Span("floor", -6, -12, 6, -5, 0, -1);
            b.Slab("beam", -6, -0.4f, 6, 1.4f, 0, 0.6f); // across the hole, under the deck

            b.Slab("pour", -4, -3.5f, 4, 4.5f, 3, 0.5f);
            b.Slab("scaffold", -11, -0.75f, -4, 1.75f, 3, 0.3f);
            b.Slab("scaffold", 4, 0.75f, 9, 3.25f, 3, 0.3f);
            b.Solid("crate", 2.4f, 6.8f, 2, 2, 1.5f);
            b.Solid("crate", -2.4f, -6.2f, 2, 2, 1.5f);
            b.Rail("barrier", -2, -2.8f, 2.6f, -2.8f, 3);
            b.Rail("barrier", -2.6f, 3.8f, 0.8f, 3.8f, 3);

            // The lift core, with a walkway round it.
            b.Span("core", -17, -3.5f, -13, 4, 6.4f);
            b.Slab("scaffold", -20, -6, -11, -3.5f, 3, 0.3f);
            b.Slab("scaffold", -13, -3.5f, -11, 6.5f, 3, 0.3f);
            b.Slab("scaffold", -20, 4, -13, 6.5f, 3, 0.3f);
            b.Stairs("stairs", -18.6f, 6.5f, 0, -1, 2.6f, 0, 3);
            b.Solid("bricks", -12, -7.4f, 2, 2, 1.5f);
            b.Solid("bricks", -10, 9.4f, 3, 1.2f, 1.1f);
            b.Solid("mixer", -8.2f, -9.6f, 1.4f, 3, 2.2f);
            b.Solid("barrier", -8.4f, 4.2f, 0.6f, 3, 1.1f);
            b.Solid("mixer", -15, -11, 3, 2.4f, 2.4f);
            b.Solid("mixer", -13.4f, 12.4f, 2.6f, 2.6f, 2.2f);

            // Scaffolding on the right: two floors, and the only high place.
            b.Slab("scaffold", 9, -6.5f, 19, 3.25f, 3, 0.3f);
            b.Slab("scaffold", 13, -6.5f, 19, -1.5f, 6, 0.3f);
            b.Solid("crate", 17.2f, 0.2f, 2, 2, 4.5f, 3);
            b.Solid("crate", 11.4f, -4.8f, 1.8f, 1.8f, 4.5f, 3);
            foreach (var (x, z) in new[] { (9.4f, -6.1f), (9.4f, 2.8f), (18.6f, 2.8f) }) b.Post("post", x, z, 0.5f, 0.5f, 3);
            b.Post("post", 18.6f, -6.1f, 0.5f, 0.5f, 3);
            b.Post("post", 13.4f, -1.9f, 0.5f, 0.5f, 6, 3);
            b.Rail("barrier", 14.4f, -5.8f, 17, -5.8f, 6);
            b.Rail("barrier", 13.7f, -4.6f, 13.7f, -3, 6);
            b.Stairs("stairs", 14.5f, -6.5f, 0, 1, 2.6f, 0, 3);
            b.Solid("bricks", 14, 0.2f, 2.6f, 1.2f, 1.1f);
            b.Solid("mixer", 13.4f, 8.2f, 3, 3, 2.6f);
            b.Solid("mixer", 8.4f, 7.2f, 1.4f, 3, 2.2f);
            b.Solid("bricks", 17.6f, 10.4f, 3, 1.2f, 1.1f);
            b.Solid("mixer", 10.4f, -9.2f, 2.4f, 2, 2.2f);
            b.Solid("core", 18, -11.6f, 2.4f, 3, 2.6f);

            // Hoardings to run along, past the middle floors and over the drop.
            b.Run(-7, 13.6f, 7, 14.4f, 4.6f, -1.5f);
            b.Run(-7, -14.8f, 7, -14, 4.6f, -1.5f);

            b.Spawn(-18.6f, 0, -11.5f, -18, -5, 1);
            b.Spawn(-18.6f, 0, -1, -18, 8, 1);
            b.Spawn(-15, 0, -7.6f, -20, -8.6f, 1);
            b.Spawn(-18.8f, 0, 13.8f, -10, 14.4f, 1);
            b.Spawn(18.6f, 0, 12.6f, 8, 8, 2);
            b.Spawn(17.4f, 0, 4.4f, 8, 5, 2);
            b.Spawn(18.4f, 0, -3.6f, 10, -3, 2);
            b.Spawn(19, 0, -8, 19.2f, 0, 2);
            b.Spawn(-8, 0, 12.8f, 0, 7);
            b.Spawn(8, 0, 11.6f, 0, 7);
            b.Spawn(8, 0, -13.6f, 0, -8);
            b.Spawn(-11.6f, 0, -12.8f, 0, -8);
            b.Spawn(-9, 0, 0.5f, 0, 0.5f);
            b.Spawn(-18.5f, 3, -4.7f, -8, -4);
            b.Spawn(16.4f, 3, -4.6f, 10, 0);
            b.Spawn(16, 6, -4, 0, 0);
            b.Spawn(-16, 3, 5.2f, -4, 1);
            b.Spawn(10.8f, 3, 2, 0, 0);
            b.Health(0, 0, 0.5f);
            b.Health(15, 6, -2.4f);
            b.Health(0, 0, 8.4f);
            b.Health(-12, 3, 1.6f);
            b.Gun(1.6f, 3, 0.5f);
            b.Gun(0, 0, -9);
            b.Gun(-18.6f, 3, 5.2f);
            b.Gun(11, 0, -2);
            b.Gun(6.4f, 3, 2);
            b.Gun(-9.6f, 0, -4);
            return map;
        }
    }
}
