using System.Numerics;

namespace FootRace
{
    public static partial class ArenaMaps
    {
        /// <summary>
        /// A few blocks of a night market. Three ways across: an alley behind the shops on each side and the square in the middle, with roofs and two
        /// footbridges over all of it. The shops are what keeps it from being one big open space.
        /// </summary>
        private static ArenaMap LanternRow()
        {
            var map = new ArenaMap
            {
                Id = "lantern_row", Name = "Lantern Row", Blurb = "Back alleys, rooftops and a busy square.", Least = 5, Most = 8,
                LavaLevel = -12, HalfWidth = 27, HalfLength = 24, Hill = new Vector3(0, 1.12f, 0), HillRadius = 4.5f,
            };
            var b = new ArenaBuilder(map);
            b.Span("street", -27, -24, 27, 24, 0, -2);
            b.Span("front", -28, 24, 28, 25, 11, -2);
            b.Span("front", -28, -25, 28, -24, 11, -2);
            b.Span("front", -28, -24, -27, 24, 11, -2);
            b.Span("front", 27, -24, 28, 24, 11, -2);

            // The bandstand in the square.
            b.Solid("stand", 0, 0, 9, 9, 1.12f);
            b.Slab("canopy", -4.5f, -4.5f, 4.5f, 4.5f, 4.3f);

            b.Twice(() =>
            {
                b.Stairs("stairs", -4.5f, 0, 1, 0, 3, 0, 1.12f);
                b.Post("post", -3.8f, -3.8f, 0.8f, 0.8f, 4.3f, 1.12f);
                b.Post("post", -3.8f, 3.8f, 0.8f, 0.8f, 4.3f, 1.12f);

                // The covered market: open to the square, with doors to the alley and the side street.
                b.Slab("roof", -20, 8, -8, 16, 3.2f);
                b.Span("shop", -20, 15.5f, -16, 16, 3.18f);
                b.Span("shop", -12.5f, 15.5f, -8, 16, 3.18f);
                b.Span("shop", -20, 10.5f, -19.5f, 13.5f, 3.18f);
                b.Span("shop", -8.5f, 8, -8, 11, 3.18f);
                b.Post("post", -14, 8.5f, 0.7f, 0.7f, 3.2f);
                b.Post("post", -19.6f, 8.4f, 0.7f, 0.7f, 3.2f);
                b.Solid("counter", -14.2f, 11.8f, 5, 1.3f, 1.1f);
                b.Solid("sign", -15, 12.6f, 2.4f, 1, 6.2f, 3.2f);
                b.Solid("vent", -10.6f, 14, 1.8f, 1.8f, 4.3f, 3.2f);
                b.Solid("sign", -17.8f, 8.9f, 3.2f, 0.4f, 5.6f, 3.2f);
                b.Rail("rail", -14.6f, 8.8f, -11, 8.8f, 3.2f);
                b.Solid("crate", -21.1f, 14.6f, 2, 2, 1.6f);

                // The noodle house: an arcade through it, a terrace on top and an upstairs room that's only in the way.
                b.Span("shop", -20, -17, -15.5f, -8, 3.2f);
                b.Span("shop", -12.5f, -17, -8, -8, 3.2f);
                b.Slab("roof", -15.5f, -17, -12.5f, -8, 3.2f);
                b.Stairs("stairs", -20, -10.2f, 1, 0, 2.4f, 0, 3.2f);
                b.Span("loft", -18.6f, -17, -11.6f, -13.6f, 6.4f, 3.2f);
                b.Rail("rail", -18.4f, -8.7f, -14.6f, -8.7f, 3.2f);

                // Over the street from the market's roof to the other terrace.
                b.Slab("bridge", -8, 10.7f, 8, 13.3f, 3.2f, 0.35f);
                b.Rail("rail", -4.5f, 11.4f, 4.5f, 11.4f, 3.2f);

                // The tea house keeps the square out of sight from the side street.
                b.Span("tea", -19.5f, -5.2f, -14, 5.2f, 4.8f);
                b.Solid("stall", -11.4f, 6, 2.6f, 3.2f, 2.6f);
                b.Solid("stall", -11.9f, -4.7f, 1.6f, 2.4f, 2.6f);
                b.Solid("kiosk", -23.2f, 2, 2.4f, 2.4f, 3);
                b.Solid("crate", -9.4f, -2.8f, 1.4f, 2.4f, 1.1f);
                b.Solid("cart", -6.4f, -7.2f, 2.8f, 1.4f, 1.1f);
                b.Solid("cart", -23.6f, 12.6f, 1.4f, 2.8f, 1.1f);

                // Corners built up, so nobody can see from one end of town to the other.
                b.Span("front", -27, 20.6f, -23.4f, 24, 11);
                b.Span("front", 23.4f, 20.6f, 27, 24, 11);

                // The alley at the back, and a hoarding to run along.
                b.Span("shop", -6, 19, 1.5f, 24, 5);
                b.Solid("van", 5.4f, 17.8f, 4.8f, 2.6f, 2.3f);
                b.Solid("crate", -14.4f, 21.6f, 2.4f, 2.4f, 2.4f);
                b.Solid("crate", -12.4f, 21.6f, 1.6f, 1.6f, 1.1f);
                b.Solid("crate", 16.4f, 20.2f, 1.4f, 2.6f, 1.1f);
                b.Run(-6.4f, 8, 4, 8.7f, 4.6f);

                b.Spawn(-25.6f, 0, -18.6f, -18, -20, 1);
                b.Spawn(-25.6f, 0, -5.6f, -20, -6, 1);
                b.Spawn(-25.6f, 0, 6.8f, -20, 6.4f, 1);
                b.Spawn(-25.6f, 0, 18.6f, -18, 20, 1);
                b.Spawn(-17.6f, 0, 14, -12, 9.6f);
                b.Spawn(4.4f, 0, 21.6f, 14, 21);
                b.Spawn(-14, 0, -16, -14, -4);
                b.Spawn(-9.8f, 3.2f, -10.2f, 0, -12);
                b.Spawn(-11.6f, 0, 0, -4, 0);
                b.Spawn(-9, 0, 21, -7.4f, 14);
                b.Health(-14, 0, -12.5f);
                b.Health(0, 3.2f, 12.5f);
                b.Health(-22, 0, 9);
                b.Gun(-14, 0, 13.7f);
                b.Gun(-18.4f, 3.2f, -11.8f);
                b.Gun(-3.4f, 0, 17);
                b.Gun(-9.6f, 0, -6);
            });
            b.Gun(0, 1.12f, 0);
            return map;
        }
    }
}
