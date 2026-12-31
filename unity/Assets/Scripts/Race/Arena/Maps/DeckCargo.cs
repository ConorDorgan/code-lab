using System.Numerics;

namespace FootRace
{
    public static partial class ArenaMaps
    {
        /// <summary>
        /// A small, quick arena for a duel or a scrap: the deck of a container ship in bright sun, the same from both ends. Two lanes with a row of containers
        /// between them, gaps to cut through, a way along the tops, and the sea on both sides.
        /// </summary>
        private static ArenaMap DeckCargo()
        {
            var map = new ArenaMap
            {
                Id = "deck_cargo", Name = "Deck Cargo", Blurb = "Two lanes, one ship, and sharks for company.",
                LavaLevel = -9, HalfWidth = 40, HalfLength = 40, Hill = new Vector3(0, 2.6f, 0), HillRadius = 3,
            };
            var b = new ArenaBuilder(map);
            b.Span("floor", -9.5f, -21, 9.5f, 21, 0, -3);
            b.Solid("container_orange", 0, 0, 5, 6, 2.6f);
            b.Twice(() =>
            {
                b.Rail("hatch", -2.39f, 1.2f, -2.39f, 2.9f, 2.6f);
                // The middle row, higher towards the ends.
                b.Solid("container_red", 1.2f, 9.1f, 2.4f, 6, 5.2f);
                b.Solid("container_green", -1.2f, 9.1f, 2.4f, 6, 2.6f);
                b.Solid("crate", -3.6f, 10.8f, 2, 2, 1.4f);
                // Things to dodge round in the lanes, set in from the sides so nobody sees the whole way down.
                b.Solid("container_yellow", -7.2f, 6.2f, 2.4f, 5, 2.6f);
                b.Solid("crate", 7.6f, 8.4f, 2, 2, 1.4f);
                b.Solid("crate", 7.6f, 10.4f, 2, 2, 2.8f);
                b.Solid("hatch", -5.4f, 0.8f, 1.2f, 2.4f, 1.1f);
                b.Solid("hatch", 5, 13.4f, 2.4f, 1.2f, 1.1f);
                b.Solid("hatch", -6.4f, 13.2f, 3, 1.2f, 1.1f);
                // The house at the end of the deck, with steps up both sides of it.
                b.Slab("deck", -9.5f, 17, 9.5f, 21, 2.8f);
                b.Span("house", -2.5f, 19, 2.5f, 21, 2.78f);
                b.Post("pillar", 5, 17.5f, 0.8f, 0.8f, 2.8f);
                b.Post("pillar", -5, 17.5f, 0.8f, 0.8f, 2.8f);
                b.Stairs("stairs", 8.2f, 17, 0, 1, 2.2f, 0, 2.8f);
                b.Solid("crate", -8.2f, 15.8f, 2, 2, 1.4f);
                b.Rail("rail", -6.4f, 17.7f, -1.6f, 17.7f, 2.8f);
                b.Rail("rail", 2.4f, 17.7f, 6, 17.7f, 2.8f);
                b.Span("bridge", -9.5f, 21, 9.5f, 22, 6.4f, -3);
                // A lashing wall over the water: out over the side and back in further along.
                b.Run(-11.6f, -6, -11, 6, 3.4f, -2);
                b.Rail("rail", -9.39f, 9.5f, -9.39f, 14, 0);
                b.Rail("rail", 9.39f, 5, 9.39f, 12, 0);

                b.Spawn(-7.5f, 0, 19, -5, 8, 2);
                b.Spawn(-4, 0, 19.4f, -5, 8, 2);
                b.Spawn(4, 0, 19.4f, 5, 8, 2);
                b.Spawn(7, 0, 19.4f, 5, 8, 2);
                b.Spawn(-1, 2.8f, 18.4f, -1, 8);
                b.Spawn(6.8f, 2.8f, 19.4f, 4, 8);
                b.Spawn(-6, 0, 10.8f, -5, 0);
                b.Spawn(8.3f, 0, 2, 4, 6);
                b.Spawn(4, 0, 6, 5, -6);
                b.Health(-1.3f, 2.6f, 9);
                b.Health(0, 0, 4.4f);
                b.Gun(-7.2f, 2.6f, 6.2f);
                b.Gun(6.6f, 0, 0);
                b.Gun(1.3f, 5.2f, 9);
            });
            b.Gun(0, 2.6f, 0);
            return map;
        }
    }
}
