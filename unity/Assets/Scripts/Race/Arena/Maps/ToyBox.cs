using System.Numerics;

namespace FootRace
{
    public static partial class ArenaMaps
    {
        /// <summary>
        /// The bottom of a giant toy chest at bedtime. A castle in the middle, a ruler bridging to the bookshelf, letter blocks to hop up,
        /// a train to hide behind and a line of orange dominoes to run along. The two halves are nothing alike.
        /// </summary>
        private static ArenaMap ToyBox()
        {
            var map = new ArenaMap
            {
                Id = "toy_box", Name = "Toy Box", Blurb = "Tiny fighters, giant toys. Hold the castle.",
                LavaLevel = -12, HalfWidth = 21, HalfLength = 17, Hill = new Vector3(0, 3, 0), HillRadius = 4,
            };
            var b = new ArenaBuilder(map);
            b.Span("floor", -21, -17, 21, 17, 0, -2);
            b.Span("wall", -22, 17, 22, 18, 10, -2);
            b.Span("wall", -22, -18, 22, -17, 10, -2);
            b.Span("wall", -22, -17, -21, 17, 10, -2);
            b.Span("wall", 21, -17, 22, 17, 10, -2);

            // The castle: open underneath, with a tower at each corner.
            b.Slab("castle", -5, -5, 5, 5, 3, 0.6f);
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 }) b.Solid("tower", x * 4.6f, z * 4.6f, 1.8f, 1.8f, 4.8f);
            b.Post("block_red", 0, 0, 2, 2, 3);
            b.Rail("castle", -1.8f, -4.3f, 1.8f, -4.3f, 3);
            b.Rail("castle", -4.3f, -1.7f, -4.3f, 1.7f, 3);
            b.Solid("block_yellow", 2.4f, -6.6f, 2, 2, 1.5f);
            b.Solid("block_blue", -6.6f, -2.4f, 2, 2, 1.5f);

            // The bookshelf along the back, books for stairs, and the ruler to the castle.
            b.Slab("shelf", -7, 11.5f, 21, 17, 3);
            b.Stairs("book", -7, 14.4f, 1, 0, 3.6f, 0, 3);
            b.Slab("ruler", -1.2f, 5, 1.2f, 11.5f, 3, 0.25f);
            b.Post("shelf", 5, 13.4f, 0.6f, 3.2f, 3);
            b.Post("shelf", 13, 13.4f, 0.6f, 3.2f, 3);
            b.Solid("book_up", 7, 15.8f, 3.4f, 1.6f, 5.4f, 3);
            b.Solid("book_up", 15.2f, 13, 2.4f, 1, 4.1f, 3);
            b.Solid("book_up", -1.6f, 15.8f, 2.6f, 1.6f, 4.1f, 3);
            b.Solid("block_green", 17.8f, 10.2f, 2.2f, 2.2f, 1.5f);

            // Letter blocks on the left, up to a lookout.
            b.Solid("block_green", -17, 7.2f, 3, 3, 3);
            b.Solid("block_red", -17, 4.1f, 3, 3, 1.5f);
            b.Solid("block_yellow", -12.6f, 8.6f, 2.4f, 2.4f, 2.4f);
            b.Solid("block_blue", -13, 1.2f, 2.2f, 2.2f, 1.1f);
            b.Solid("block_purple", -17.4f, -3.6f, 2.6f, 2.6f, 3);
            b.Solid("block_yellow", -15, -5.8f, 2, 2, 1.5f);
            b.Slab("ruler", -18.2f, -2.3f, -16.2f, 2.6f, 3, 0.25f);
            b.Solid("block_blue", -17.2f, 3.1f, 2.2f, 1.2f, 3);

            // The train across the front, with gaps to slip through.
            b.Span("engine", -13, -12.4f, -8, -9.8f, 2.4f);
            b.Span("wagon", -6.4f, -12.4f, -1.4f, -9.8f, 1.5f);
            b.Span("wagon", 0.4f, -12.4f, 5.4f, -9.8f, 1.5f);
            b.Solid("block_purple", 2.9f, -11.1f, 2, 2.8f, 3);
            b.Span("wagon", 7, -12.4f, 11.6f, -9.8f, 1.5f);

            // The doll's house on the right, and the dominoes that lead up to it.
            b.Slab("house", 13.5f, -1, 21, 7, 3);
            b.Post("house", 14, 6.3f, 1, 1.2f, 3);
            b.Post("house", 14, -0.4f, 1, 1.2f, 3);
            b.Solid("house", 19.6f, 3, 2.8f, 2.4f, 5.2f);
            b.Rail("house", 14.2f, 1, 14.2f, 5, 3);
            b.Slab("ruler", 5, -1, 13.5f, 1, 3, 0.25f);
            b.Stairs("book", 17.4f, -1, 0, 1, 3, 0, 3);
            b.Run(13.4f, -14.5f, 14.2f, -3.2f, 4.6f);
            b.Solid("block_red", 18.6f, -11.6f, 2.2f, 2.2f, 1.1f);

            // Odds and ends to hide behind in the open.
            b.Solid("block_yellow", 9.4f, 4.6f, 2.2f, 2.2f, 2.2f);
            b.Solid("block_blue", 9.6f, -5.6f, 2.6f, 1.2f, 1.1f);
            b.Solid("block_green", -8.6f, 5.4f, 1.2f, 2.8f, 1.1f);
            b.Solid("block_purple", -11.4f, -5.4f, 1.2f, 2.8f, 1.1f);
            b.Solid("block_red", 5.8f, 8.8f, 1.2f, 2, 1.1f);

            foreach (float z in new[] { -14.5f, -9.5f, -0.5f, 11 }) b.Spawn(-19.5f, 0, z, -8, z / 2, 1);
            b.Spawn(16.2f, 0, -13, 15, -4, 2);
            b.Spawn(20, 0, -6.5f, 9, -7, 2);
            b.Spawn(19.4f, 0, 5.4f, 14, 3, 2);
            b.Spawn(20, 3, 13.5f, 8, 13, 2);
            b.Spawn(-14, 0, 14.6f, -8, 8);
            b.Spawn(-9, 0, -14.8f, 4, -14);
            b.Spawn(9.5f, 0, -14.8f, 0, -8);
            b.Spawn(3, 0, 14.6f, 0, 6);
            b.Spawn(9, 0, 14.2f, 10, 8);
            b.Spawn(2.8f, 3, 14.5f, 0, 6);
            b.Spawn(-17, 3, 7.2f, -5, 2);
            b.Spawn(17, 3, 2, 5, 0);
            b.Spawn(-9.5f, 0, 0, 0, -3);
            b.Spawn(9.4f, 0, 0.5f, 0, 3);
            b.Health(0, 0, 3);
            b.Health(-17.2f, 3, -1);
            b.Health(12, 3, 15);
            b.Health(-0.5f, 0, -8);
            b.Gun(3, 3, 0);
            b.Gun(0, 3, 9);
            b.Gun(9, 3, 0);
            b.Gun(-3.5f, 1.5f, -11);
            b.Gun(-10.5f, 0, 2.6f);
            b.Gun(17, 0, 3);
            return map;
        }
    }
}
