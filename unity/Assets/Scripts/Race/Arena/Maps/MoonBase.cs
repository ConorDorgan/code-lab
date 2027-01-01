using System.Numerics;

namespace FootRace
{
    public static partial class ArenaMaps
    {
        /// <summary>
        /// A base in a crater: a round room in the middle with the roof open over it, a corridor from there to each team's quarters, and a yard full of
        /// rocks and machines on either side. Everything that's indoors can be crossed on top as well.
        /// </summary>
        private static ArenaMap MoonBase()
        {
            var map = new ArenaMap
            {
                Id = "moon_base", Name = "Moon Base", Blurb = "Corridors inside, craters outside, and the roof over both.", Least = 5, Most = 8,
                LavaLevel = -14, HalfWidth = 26, HalfLength = 24, Hill = new Vector3(0, 0, 0), HillRadius = 4.5f,
            };
            var b = new ArenaBuilder(map);
            b.Span("dust", -26, -24, 26, 24, 0, -3);
            b.Span("rim", -27, 24, 27, 25, 11, -3);
            b.Span("rim", -27, -25, 27, -24, 11, -3);
            b.Span("rim", -27, -24, -26, 24, 11, -3);
            b.Span("rim", 26, -24, 27, 24, 11, -3);

            b.Twice(() =>
            {
                // The middle room: a door on each side, and a hole in the roof.
                b.Slab("roof", -9, -7.5f, -3, 7.5f, 3.4f);
                b.Slab("roof", -3, 3, 3, 7.5f, 3.4f);
                b.Span("hull", -9, 1.7f, -8.5f, 7.5f, 3.38f);
                b.Span("hull", -9, -7.5f, -8.5f, -1.7f, 3.38f);
                b.Span("hull", -8.5f, 7, -1.7f, 7.5f, 3.38f);
                b.Span("hull", 1.7f, 7, 8.5f, 7.5f, 3.38f);
                b.Post("strut", -3.5f, 3.5f, 0.8f, 0.8f, 3.4f);
                b.Post("strut", -3.5f, -3.5f, 0.8f, 0.8f, 3.4f);
                b.Solid("console", -6, 2.6f, 1.2f, 2.6f, 1.1f);

                // The corridor, with a way out on both sides.
                b.Slab("roof", -17, -2.2f, -9, 2.2f, 3.4f);
                b.Span("hull", -17, 1.8f, -15, 2.2f, 3.38f);
                b.Span("hull", -12.4f, 1.8f, -9, 2.2f, 3.38f);
                b.Span("hull", -17, -2.2f, -14, -1.8f, 3.38f);
                b.Span("hull", -11.6f, -2.2f, -9, -1.8f, 3.38f);

                // The quarters.
                b.Slab("roof", -26, -8, -17, 8, 3.4f);
                b.Span("hull", -17.5f, 1.8f, -17, 8, 3.38f);
                b.Span("hull", -17.5f, -8, -17, -1.8f, 3.38f);
                b.Span("hull", -26, 7.5f, -23.4f, 8, 3.38f);
                b.Span("hull", -20.4f, 7.5f, -17.5f, 8, 3.38f);
                b.Span("hull", -26, -8, -23.8f, -7.5f, 3.38f);
                b.Span("hull", -20.8f, -8, -17.5f, -7.5f, 3.38f);
                b.Span("hull", -21.9f, -3.2f, -21.4f, 3.2f, 3.38f);
                b.Solid("console", -19.4f, -4.6f, 1.2f, 2.4f, 1.1f);
                b.Solid("console", -23.8f, 4.4f, 2.4f, 1.2f, 1.1f);
                b.Solid("dome", -21.6f, 0, 4.4f, 4.4f, 7.4f, 3.4f);
                b.Solid("solar", -18.2f, 5.4f, 1, 4, 7, 3.4f);
                b.Solid("solar", -18.2f, -5.4f, 1, 4, 7, 3.4f);
                b.Solid("vent", -13.4f, 0, 1.6f, 1.4f, 5.3f, 3.4f);
                b.Solid("vent", -6.2f, 4.4f, 2, 3, 5.6f, 3.4f);

                // Up to the roof.
                b.Stairs("stairs", -6, 7.5f, 0, -1, 2.4f, 0, 3.4f);
                b.Solid("crate", -18.8f, 9.1f, 2.2f, 2.2f, 1.7f);

                // The yard: a rocket on its pad, rocks, and a wall of fuel tanks' worth of orange to run along.
                b.Solid("pad", 3.6f, 17.6f, 9, 8, 1.4f);
                b.Solid("rocket", 3.6f, 17.6f, 3.2f, 3.2f, 11, 1.4f);
                b.Solid("crate", -2, 15.4f, 2.2f, 2.2f, 0.7f);
                b.Solid("rock", -10, 19.4f, 4, 3.4f, 4.2f);
                b.Solid("rock", -11.4f, 10.2f, 2.8f, 2.8f, 3.6f);
                b.Solid("rover", -17, 15.4f, 2.6f, 4.6f, 2.3f);
                b.Solid("rock", -21.4f, 19.4f, 2.6f, 2.6f, 3.8f);
                b.Span("rim", -26, 20.4f, -22.6f, 24, 11);
                b.Span("rim", 22.6f, 20.4f, 26, 24, 11);
                b.Run(11.6f, 12.4f, 12.3f, 22.6f, 4.8f);
                b.Solid("crate", 14.8f, 11, 2.4f, 2.4f, 2.4f);
                b.Solid("solar", 18.4f, 17, 1.4f, 3.6f, 1.1f);
                b.Solid("rock", 22.4f, 13.6f, 3.4f, 3, 3.8f);

                b.Spawn(-24.6f, 0, 0, -24, 7, 1);
                b.Spawn(-24.6f, 0, -5.6f, -19, -6, 1);
                b.Spawn(-19.6f, 0, 5.4f, -19, -2, 1);
                b.Spawn(-24.6f, 0, 11, -16, 11, 1);
                b.Spawn(-24.4f, 0, 18.6f, -16, 12);
                b.Spawn(-15, 0, 21.6f, -14, 12);
                b.Spawn(9.8f, 0, 12, 0, 10);
                b.Spawn(20, 0, 21.6f, 20, 12);
                b.Spawn(-7, 3.4f, -5.6f, 0, 0);
                b.Spawn(-14.8f, 0, 4, -14.4f, 14);
                b.Health(-12.6f, 0, 0);
                b.Health(3.6f, 1.4f, 14.6f);
                b.Health(-23.6f, 0, -2.6f);
                b.Gun(-19.4f, 0, 0);
                b.Gun(-7.4f, 0, 16);
                b.Gun(16, 0, 14.6f);
                b.Gun(-4.6f, 3.4f, 0);
            });
            b.Gun(0, 0, 0);
            return map;
        }
    }
}
