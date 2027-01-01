using System.Numerics;

namespace FootRace
{
    public static partial class ArenaMaps
    {
        /// <summary>
        /// Ruins in a jungle clearing. A stepped temple in the middle with a tunnel under it, a dry canal to either side that hides whoever's down there,
        /// a gallery along the back of each, and an aqueduct from each team's hall straight to the top.
        /// </summary>
        private static ArenaMap LostTemple()
        {
            var map = new ArenaMap
            {
                Id = "lost_temple", Name = "Lost Temple", Blurb = "Take the top, or sneak along the canals.", Least = 5, Most = 8,
                LavaLevel = -14, HalfWidth = 27, HalfLength = 23, Hill = new Vector3(0, 3.1f, 0), HillRadius = 4.5f,
            };
            var b = new ArenaBuilder(map);
            b.Span("ground", -27, -12, 27, 12, 0, -5);
            b.Span("cliff", -28, 23, 28, 24, 12, -5);
            b.Span("cliff", -28, -24, 28, -23, 12, -5);
            b.Span("cliff", -28, -23, -27, 23, 12, -5);
            b.Span("cliff", 27, -23, 28, 23, 12, -5);

            b.Slab("temple", -1.4f, -4.2f, 1.4f, 4.2f, 3.1f, 0.5f);
            b.Twice(() =>
            {
                // The ground, with the canal cut out of it.
                b.Span("ground", -27, 12, -18, 23, 0, -5);
                b.Span("ground", 18, 12, 27, 23, 0, -5);
                b.Span("ground", -18, 17, 18, 23, 0, -5);
                b.Span("canal", -18, 12, 18, 17, -2.4f, -5);
                b.Stairs("stairs", -18, 14.5f, -1, 0, 2.6f, -2.4f, 0);
                b.Solid("block", 16.9f, 14.5f, 2.2f, 2.6f, -1.2f, -2.4f);
                b.Slab("bridge", -11.6f, 12, -8.6f, 17, 0, 0.3f);
                b.Slab("bridge", 7.6f, 12, 10.6f, 17, 0, 0.3f);
                b.Run(-7, 14.2f, 5, 14.9f, 3, -2.4f);
                b.Solid("block", 12.6f, 13.2f, 1.6f, 1.6f, -1.3f, -2.4f);

                // Half the temple.
                b.Span("temple", -8, -7, -1.4f, 7, 1.55f);
                b.Span("temple", -4.8f, -4.2f, -1.4f, 4.2f, 3.1f, 1.55f);
                b.Solid("block", -9, 4.6f, 2, 3, 0.78f);
                b.Solid("block", -5.8f, 2.9f, 2, 2.6f, 2.32f, 1.55f);
                b.Solid("pillar", -3.9f, 3.3f, 1.2f, 1.2f, 6, 3.1f);
                b.Solid("pillar", -3.9f, -3.3f, 1.2f, 1.2f, 6, 3.1f);

                // The hall: a terrace at the back of it, and the aqueduct out over its wall.
                b.Slab("terrace", -27, -5, -21, 5, 3.1f, 0.5f);
                b.Solid("pillar", -22.2f, 3.8f, 1.2f, 1.2f, 7);
                b.Solid("pillar", -22.2f, -3.8f, 1.2f, 1.2f, 7);
                b.Solid("block", -25.4f, -6.2f, 2.4f, 2.4f, 1.55f);
                b.Slab("aqueduct", -21, -1.2f, -4.8f, 1.2f, 3.1f, 0.5f);
                b.Solid("head", -22.9f, 0, 2.2f, 2.8f, 7, 3.1f);
                b.Span("ruin", -18.8f, 1.2f, -17.6f, 5, 6.8f);
                b.Span("ruin", -18.8f, -5, -17.6f, -1.2f, 6.8f);
                b.Post("ruin", -18.2f, 0, 1.2f, 2.4f, 3.1f);
                b.Post("pillar", -13.4f, 0, 1.6f, 2.4f, 3.1f);
                b.Span("ruin", -18.8f, 7.8f, -17.6f, 12.9f, 6.8f);
                b.Span("ruin", -18.8f, -12, -17.6f, -7.8f, 6.8f);

                // Statues and fallen stone in the yards.
                b.Solid("head", -13.2f, 6.9f, 3.2f, 3.2f, 6.8f);
                b.Solid("block", -13.4f, -6.2f, 1.3f, 3.4f, 1.1f);
                b.Solid("pillar", -10.4f, -9.6f, 1.8f, 1.8f, 6.8f);
                b.Solid("head", -1, 9.6f, 2.6f, 2.6f, 5);
                b.Solid("block", -23.4f, 9.4f, 3, 1.3f, 1.1f);
                b.Solid("head", -22.4f, 15.2f, 3, 4.2f, 6.8f);
                b.Solid("head", 22.4f, 15.2f, 3, 4.2f, 6.8f);
                b.Span("cliff", -27, 19.4f, -23, 23, 12);
                b.Span("cliff", 23, 19.4f, 27, 23, 12);

                // The gallery along the back.
                b.Slab("terrace", -13, 19.8f, 13, 23, 3.1f, 0.5f);
                b.Stairs("stairs", -13, 21.6f, 1, 0, 2.4f, 0, 3.1f);
                b.Solid("block", 14.2f, 21.6f, 2.4f, 2.4f, 1.55f);
                foreach (float x in new[] { -9.5f, 0, 9.5f }) b.Post("pillar", x, 20.6f, 1.3f, 1.2f, 3.1f);
                b.Solid("head", 0.6f, 21.9f, 2.4f, 2.2f, 7, 3.1f);
                b.Rail("rail", -10.4f, 20.5f, -5.4f, 20.5f, 3.1f);
                b.Rail("rail", 4.4f, 20.5f, 9.4f, 20.5f, 3.1f);
                b.Solid("head", -2.6f, 18.4f, 2.8f, 2.6f, 4.8f);
                b.Span("ruin", -19, 17, -17.8f, 20, 6.8f);
                b.Span("ruin", 18.7f, 15.9f, 19.9f, 20, 6.8f);
                b.Solid("block", 14.6f, 18.6f, 1.3f, 3, 1.1f);

                b.Spawn(-25.6f, 0, -10, -20, -7, 1);
                b.Spawn(-25.6f, 0, 0, -19.4f, 0, 1);
                b.Spawn(-25.6f, 3.1f, 0, -25.6f, 9, 1);
                b.Spawn(-25.6f, 0, 11.2f, -25, 3, 1);
                b.Spawn(-21, 0, 21, -12, 18.4f);
                b.Spawn(-16, 0, -10, -10, -5);
                b.Spawn(-16, 0, 4, -10, 3);
                b.Spawn(12.4f, 0, 18.4f, 5, 18.6f);
                b.Spawn(-6, 0, 21.6f, -6, 15);
                b.Spawn(10.6f, 3.1f, 22, 0, 20.4f);
                b.Health(0, 0, 0);
                b.Health(-4.6f, -2.4f, 13);
                b.Health(-23.6f, 0, 2.4f);
                b.Gun(-6.4f, 0, 9.6f);
                b.Gun(-10, 3.1f, 0);
                b.Gun(-2.6f, 3.1f, 22);
                b.Gun(14.4f, -2.4f, 16);
            });
            map.HealthSpots.RemoveAt(3); // there's only one middle
            b.Gun(0, 3.1f, 0);
            return map;
        }
    }
}
