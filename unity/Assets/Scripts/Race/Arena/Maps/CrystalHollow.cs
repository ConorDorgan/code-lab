using System.Numerics;

namespace FootRace
{
    public static partial class ArenaMaps
    {
        /// <summary>
        /// Rock islands in a dark cavern lit by its crystals. Broad ground left and right, a high shelf at the back that drops onto the middle,
        /// a low path at the front, and the glow far below for anyone who misjudges a bridge.
        /// </summary>
        private static ArenaMap CrystalHollow()
        {
            var map = new ArenaMap
            {
                Id = "crystal_hollow", Name = "Crystal Hollow", Blurb = "Bridges, long shots and a very long way down.",
                LavaLevel = -16, HalfWidth = 40, HalfLength = 40, Hill = new Vector3(0, 1.12f, 0), HillRadius = 4.5f,
            };
            var b = new ArenaBuilder(map);
            b.Span("rock", -22, -13, -10, 13, 0, -9);
            b.Span("rock", 10, -13, 22, 13, 0, -9);
            b.Span("rock", -5.5f, -5.5f, 5.5f, 5.5f, 1.12f, -11);
            b.Span("rock", -10, 11, 10, 18, 3, -8);
            b.Span("rock", -7, -18, 7, -11, 0, -8);

            // The middle: four bridges, two crystals and a view of everything.
            b.Slab("bridge", -10, -1.4f, -7.15f, 1.4f, 0);
            b.Stairs("stairs", -5.5f, 0, 1, 0, 2.8f, 0, 1.12f, 0.4f);
            b.Slab("bridge", 7.15f, -1.4f, 10, 1.4f, 0);
            b.Stairs("stairs", 5.5f, 0, -1, 0, 2.8f, 0, 1.12f, 0.4f);
            b.Slab("bridge", -1.4f, -11, 1.4f, -7.15f, 0);
            b.Stairs("stairs", 0, -5.5f, 0, 1, 2.8f, 0, 1.12f, 0.4f);
            b.Solid("crystal_violet", -3.6f, 3.4f, 1.8f, 1.8f, 4.8f, 1.12f);
            b.Solid("crystal_cyan", 3.4f, -3.6f, 1.8f, 1.8f, 4.2f, 1.12f);
            b.Solid("boulder", 3.8f, 3.2f, 2.2f, 1.2f, 2.22f, 1.12f);
            b.Solid("boulder", -3.8f, -3, 1.2f, 2.2f, 2.22f, 1.12f);

            // The high shelf, up a stair on the left and boulders on the right. A stone between it and the middle.
            b.Stairs("stairs", -10, 12, 1, 0, 2, 0, 3);
            b.Solid("boulder", 11.2f, 11.6f, 2.4f, 2.4f, 1.5f);
            b.Solid("rock", 1.6f, 8.4f, 2, 2, 2, -10);
            b.Solid("crystal_pink", 0, 14.8f, 1.6f, 3, 5.6f, 3);
            b.Solid("boulder", -5.6f, 13, 2.8f, 1.2f, 4.1f, 3);
            b.Solid("boulder", 5.4f, 13, 2.8f, 1.2f, 4.1f, 3);

            // The left: a lookout with a cave under it.
            b.Slab("rock", -22, -4.5f, -16, 4.5f, 3, 0.6f);
            b.Post("rock", -21.2f, 3.6f, 1.6f, 1.8f, 3);
            b.Post("rock", -21.2f, -3.6f, 1.6f, 1.8f, 3);
            b.Post("rock", -16.8f, 0, 1.4f, 2, 3);
            b.Solid("boulder", -17.6f, 5.8f, 2.4f, 2.4f, 1.5f);
            b.Rail("boulder", -16.7f, -4.4f, -16.7f, -2.6f, 3);
            b.Rail("boulder", -16.7f, 0.1f, -16.7f, 2.7f, 3);
            b.Solid("crystal_cyan", -12.6f, 8.4f, 1.6f, 1.6f, 4);
            b.Solid("boulder", -12.4f, -4.4f, 1.4f, 3, 2.2f);
            b.Solid("crystal_violet", -14, -10.6f, 2.2f, 1.6f, 3.4f);
            b.Solid("boulder", -18.6f, 9.4f, 1.4f, 3, 2.2f);
            b.Solid("boulder", -19.4f, -8.2f, 3, 1.2f, 1.1f);

            // The right: a maze of crystals, and a perch on top of the biggest.
            b.Solid("rock", 18.2f, 0, 4, 5, 3);
            b.Solid("boulder", 18.6f, 3.6f, 2, 2.2f, 1.5f);
            b.Rail("boulder", 16.9f, -2.4f, 16.9f, -0.4f, 3);
            b.Solid("crystal_pink", 13.4f, 3.8f, 1.8f, 1.8f, 4.4f);
            b.Solid("crystal_violet", 13.2f, -5.4f, 1.6f, 2.4f, 3.8f);
            b.Solid("crystal_cyan", 18.4f, -8.4f, 2.4f, 1.6f, 3.4f);
            b.Solid("boulder", 14.2f, -10.4f, 1.6f, 2, 2);
            b.Solid("boulder", 16.6f, 8, 3, 1.4f, 2);

            // The low path at the front, past amber walls over the drop.
            b.Slab("bridge", -11, -15.6f, -7, -13, 0);
            b.Slab("bridge", 7, -15.6f, 11, -13, 0);
            b.Span("rock", -13.6f, -15.6f, -11, -13, 0, -8);
            b.Span("rock", 11, -15.6f, 13.6f, -13, 0, -8);
            b.Solid("crystal_pink", 0, -15.4f, 3, 1.4f, 3.2f);
            b.Solid("boulder", -4.4f, -13.2f, 1.2f, 2, 1.1f);
            b.Solid("boulder", 4.4f, -13.2f, 1.2f, 2, 1.1f);
            b.Run(-10.5f, -7.6f, -1.8f, -6.9f, 4, -3);
            b.Run(1.8f, -7.6f, 10.5f, -6.9f, 4, -3);
            b.Run(5.8f, 6.8f, 11, 7.4f, 5, -3);

            b.Spawn(-20.4f, 0, -11.4f, -12, -7, 1);
            b.Spawn(-20.4f, 0, 0, -20, -8, 1);
            b.Spawn(-20.6f, 0, 9.6f, -20, 2, 1);
            b.Spawn(-20.6f, 3, 0, -8, 0, 1);
            b.Spawn(20.8f, 0, -11.4f, 12, -7, 2);
            b.Spawn(21, 0, -4.6f, 15, -4, 2);
            b.Spawn(21, 0, 5, 15, 6, 2);
            b.Spawn(20.6f, 0, 11.6f, 12, 9, 2);
            b.Spawn(-8.4f, 3, 16.4f, -2, 11);
            b.Spawn(8.4f, 3, 16.4f, 2, 11);
            b.Spawn(-5.6f, 0, -16.8f, 0, -8);
            b.Spawn(5.6f, 0, -16.8f, 0, -8);
            b.Spawn(-11, 0, 5.6f, -8, 0);
            b.Spawn(11.4f, 0, -11.4f, 11, 0);
            b.Spawn(18.8f, 3, 1, 6, 0);
            b.Spawn(-13.6f, 0, -2, -4, 0);
            b.Spawn(12, 0, 1.2f, 4, 0);
            b.Spawn(-15.4f, 0, 9.4f, -15, 2);
            b.Health(1.6f, 2, 8.4f);
            b.Health(0, 0, -12.6f);
            b.Health(-18.8f, 0, 0);
            b.Health(18.2f, 3, -1);
            b.Gun(0, 1.12f, 0);
            b.Gun(3.4f, 3, 16);
            b.Gun(-19, 3, 0);
            b.Gun(-8.6f, 0, 0);
            b.Gun(8.6f, 0, 0);
            b.Gun(14.6f, 0, -7.6f);
            return map;
        }
    }
}
