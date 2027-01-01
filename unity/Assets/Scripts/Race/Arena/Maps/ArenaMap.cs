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

        public Vector3 Low => new Vector3(Top.X - Width / 2, Top.Y - Height, Top.Z - Length / 2);
        public Vector3 High => new Vector3(Top.X + Width / 2, Top.Y, Top.Z + Length / 2);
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
        /// <summary>How many people it's the right size for.</summary>
        public int Least = 2, Most = 4;
        public List<ArenaBox> Boxes = new List<ArenaBox>();
        public List<ArenaSpot> Spawns = new List<ArenaSpot>();
        /// <summary>Where health and guns lie about, for the modes that have them.</summary>
        public List<Vector3> HealthSpots = new List<Vector3>(), GunSpots = new List<Vector3>();
        /// <summary>The middle of the action, for King of the Hill, and how wide it is.</summary>
        public Vector3 Hill;
        public float HillRadius = 4;
        public List<Decor> Decor = new List<Decor>(); // drawn only
        public float LavaLevel = -8, HalfWidth = 40, HalfLength = 40;
        /// <summary>Is it lava down there? Otherwise it's a long drop, and falling past LavaLevel is still the end of them.</summary>
        public bool HasLava;

        /// <summary>What RunnerBody and CourseRun work with. The first block is any solid one.</summary>
        public CourseRun Build()
        {
            var course = new Course();
            foreach (var b in Boxes)
                course.Platforms.Add(new PlacedPlatform { Top = b.Top, Width = b.Width, Length = b.Length, Height = b.Height, Kind = b.WallRun ? PlatformKind.Wall : PlatformKind.Solid });
            return new CourseRun(course, new Lava(LavaLevel, HalfWidth, HalfLength));
        }
    }

    /// <summary>Every arena. Each has a file of its own.</summary>
    public static partial class ArenaMaps
    {
        public static readonly IReadOnlyList<ArenaMap> All = new[] { Meltdown(), ToyBox(), ToppingOut(), DeckCargo(), ClockTower(), CrystalHollow(), LanternRow(), LostTemple(), MoonBase() };

        /// <summary>The ones that are the right size for this many. Three or four can play on any of them.</summary>
        public static IReadOnlyList<ArenaMap> For(int people)
        {
            var fits = new List<ArenaMap>();
            foreach (var map in All) if (people > 4 ? map.Most > 4 : people > 2 || map.Most <= 4) fits.Add(map);
            return fits;
        }

        /// <summary>By id, or the first one if there's none called that.</summary>
        public static ArenaMap Get(string id)
        {
            foreach (var map in All) if (map.Id == id) return map;
            return All[0];
        }
    }
}
