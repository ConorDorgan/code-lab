using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>A solid box. Top is the middle of its upper side, and it hangs down from there by Height.</summary>
    public sealed class ArenaBox
    {
        public Vector3 Top;
        public float Width, Length, Height; // along x, z and y
        public string Look;                 // how the map's view dresses it
        /// <summary>Can its long sides be wall run?</summary>
        public bool WallRun;
    }

    public struct ArenaSpot
    {
        public Vector3 At;  // feet
        public float Yaw;   // radians, as Aim.Yaw: 0 looks along +z
        public int Team;    // 0 for anyone, or 1 or 2
    }

    /// <summary>An arena, around (0, 0).</summary>
    public sealed class ArenaMap
    {
        public string Id, Name, Blurb;
        public List<ArenaBox> Boxes = new List<ArenaBox>();
        public List<ArenaSpot> Spawns = new List<ArenaSpot>();
        /// <summary>Where health and guns lie about, for the modes that have them.</summary>
        public List<Vector3> HealthSpots = new List<Vector3>(), GunSpots = new List<Vector3>();
        /// <summary>The middle of the action, for King of the Hill, and how wide it is.</summary>
        public Vector3 Hill;
        public float HillRadius = 4;
        public List<Decor> Decor = new List<Decor>(); // drawn only
        public float LavaLevel = -8, HalfWidth = 40, HalfLength = 40;

        /// <summary>What RunnerBody and CourseRun work with. The first block is any solid one.</summary>
        public CourseRun Build()
        {
            var course = new Course();
            foreach (var b in Boxes)
                course.Platforms.Add(new PlacedPlatform { Top = b.Top, Width = b.Width, Length = b.Length, Height = b.Height, Kind = b.WallRun ? PlatformKind.Wall : PlatformKind.Solid });
            return new CourseRun(course, new Lava(LavaLevel, HalfWidth, HalfLength));
        }
    }

    public static class ArenaMaps
    {
        public static readonly IReadOnlyList<ArenaMap> All = new[]
        {
            new ArenaMap
            {
                Id = "test_yard", Name = "Test Yard", Blurb = "A placeholder.",
                Boxes = { new ArenaBox { Top = Vector3.Zero, Width = 50, Length = 50, Height = 2 }, new ArenaBox { Top = new Vector3(0, 3, 0), Width = 6, Length = 6, Height = 3 } },
                Spawns = { new ArenaSpot { At = new Vector3(0, 0, -20) }, new ArenaSpot { At = new Vector3(0, 0, 20), Yaw = 3.14f }, new ArenaSpot { At = new Vector3(20, 0, 0), Yaw = -1.57f }, new ArenaSpot { At = new Vector3(-20, 0, 0), Yaw = 1.57f } },
                Hill = new Vector3(0, 3, 0),
            },
        };
    }

    /// <summary>How to get about a map on foot, for the bots.</summary>
    public sealed class ArenaPaths
    {
        /// <summary>One place to head for. Jump means the way there needs one, from the place before.</summary>
        public struct Step { public Vector3 At; public bool Jump; }

        public ArenaPaths(ArenaMap map, CourseRun run) { }
        /// <summary>The way between two places, ending there. Empty if there's none. Reuses `into`, so nothing is made each time.</summary>
        public void Find(Vector3 from, Vector3 to, List<Step> into) { into.Clear(); into.Add(new Step { At = to }); }
        /// <summary>Somewhere to wander to.</summary>
        public Vector3 Anywhere(Rng rng) => Vector3.Zero;
    }
}
