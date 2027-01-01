using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FootRace.Core
{
    public enum PlatformKind { Solid, Crumbling, Sliding, Hammer, Fan, Wall, Dogs }

    /// <summary>
    /// A platform in a section. Top is the centre of the walkable surface. Walls hang down from
    /// Top by Height, and runners can wall run along their two long faces.
    /// </summary>
    public sealed class Piece
    {
        public PlatformKind Kind;
        public Vector3 Top;
        public float Width, Length;
        public float Height; // walls only
        public bool HasItem;
        public List<TrapDef> Traps = new List<TrapDef>();
    }

    /// <summary>Scenery with no collision. Model is a file name in art/models/scenery.</summary>
    public sealed class Decor
    {
        public string Model;
        public Vector3 Position;
        public float Turn;
        public float Scale = 1;
    }

    /// <summary>
    /// A handmade stretch of course. It starts at the front edge of a checkpoint (0, 0, 0) and runs
    /// along +Z to Exit, where the near edge of the next checkpoint goes.
    /// </summary>
    public sealed class SectionDef
    {
        public string Id;
        public string Name;
        public int Difficulty = 1; // 1 easy, 2 medium, 3 hard
        public float Rating = 1;   // how often a runner is knocked off it, as measured. Matches go from the lowest up, and nobody is shown it.
        public bool Cave;          // rock and crystals rather than grass and trees
        public List<Piece> Pieces = new List<Piece>();
        public List<Decor> Decor = new List<Decor>();
        public Vector3 Exit;
    }

    /// <summary>A platform placed in the finished course.</summary>
    public struct PlacedPlatform
    {
        public Vector3 Top;
        public float Width, Length, Height;
        public PlatformKind Kind;
        public bool HasItem;
        public bool IsCheckpoint; // respawn here once touched, if it's further along than the last one
        public string SectionId;
        public bool Cave; // looks only
        public IReadOnlyList<TrapDef> Traps; // or null
    }

    public sealed class Course
    {
        public ulong Seed;
        public List<SectionDef> Sections = new List<SectionDef>();
        public List<PlacedPlatform> Platforms = new List<PlacedPlatform>();
        public List<Decor> Decor = new List<Decor>();
        public Vector3 Start => Platforms[0].Top;
        public Vector3 Finish => Platforms[Platforms.Count - 1].Top;
    }

    /// <summary>Works out where a runner with no upgrades can get to.</summary>
    public static class SectionValidator
    {
        /// <summary>Jumps must leave this much slack so they don't need to be perfect.</summary>
        public const float SafetyMargin = 0.85f;
        public const float StepUpHeight = 0.3f;

        // Wall runs are treated as level, and wall jumps as slower than they really are.
        private const double WallJumpAlong = 7, WallJumpAcross = 7, EnterAbove = 0.5, MaxEnterRise = 1.2, MaxEnterRiseFromWall = 1;
        private const double WallJumpRoom = 5, RunOffGap = 1.5;
        private const double Tiny = 1e-4;

        private static readonly CharacterStats Base = CharacterStats.From(Array.Empty<UpgradeDef>());
        private static readonly double WallRunReach = Base.MoveSpeed * RunnerMotor.WallRunSpeed * RunnerMotor.WallRunTime * SafetyMargin;

        /// <summary>Somewhere a runner can jump from: a platform's top, or a stretch of a wall's face.</summary>
        private sealed class Spot
        {
            public double X0, X1, Z0, Z1, Y;
            public int Piece;
            public bool IsWall, RunsAlongZ;
            public int Side; // +1 or -1, the way the face points
            public double Up = Base.JumpVelocity; // how fast they leave it
            public Spot From;

            public double AlongMin(bool z) => z ? Z0 : X0;
            public double AlongMax(bool z) => z ? Z1 : X1;
        }

        /// <summary>A platform to land on, or to leave. Ones that move are got onto at their lowest and off at their highest, and springy ones throw runners up.</summary>
        private static Spot Floor(Piece p, int index, bool leaving = false)
        {
            double aside = 0, up = 0, spring = Base.JumpVelocity;
            foreach (var t in p.Traps)
            {
                if (t.Kind == TrapKind.Lift) up = t.A / 2;
                if (t.Kind == TrapKind.Wheel) aside = up = t.A;
                if (t.Kind == TrapKind.Bounce && leaving) spring = t.A;
            }
            return new Spot
            {
                Piece = index, Y = p.Top.Y + (leaving ? up : -up), Up = spring,
                X0 = p.Top.X - p.Width / 2 - aside, X1 = p.Top.X + p.Width / 2 + aside, Z0 = p.Top.Z - p.Length / 2, Z1 = p.Top.Z + p.Length / 2
            };
        }

        private static double Gap(double a0, double a1, double b0, double b1) => Math.Max(0, Math.Max(b0 - a1, a0 - b1));

        private static double WallJumpAirTime(double rise)
        {
            double up = Base.JumpVelocity * RunnerMotor.WallJumpUp;
            double inside = up * up - 2 * CharacterStats.Gravity * rise;
            return inside < 0 ? -1 : (up + Math.Sqrt(inside)) / CharacterStats.Gravity;
        }

        /// <summary>Can a runner with no upgrades comfortably get onto this platform?</summary>
        private static bool CanLand(Spot from, Spot to)
        {
            double gapX = Gap(from.X0, from.X1, to.X0, to.X1), gapZ = Gap(from.Z0, from.Z1, to.Z0, to.Z1);
            double rise = to.Y - from.Y;
            if (!from.IsWall)
            {
                double distance = Math.Sqrt(gapX * gapX + gapZ * gapZ);
                if (distance < 0.01 && rise <= StepUpHeight) return true;
                if (from.Up > Base.JumpVelocity)
                {
                    double inside = from.Up * from.Up - 2 * CharacterStats.Gravity * rise / SafetyMargin;
                    return inside >= 0 && distance <= Base.MoveSpeed * (from.Up + Math.Sqrt(inside)) / CharacterStats.Gravity * SafetyMargin + Tiny;
                }
                if (rise > Base.JumpHeight * SafetyMargin + Tiny) return false;
                return distance <= JumpMath.MaxGap(Base, (float)rise) * SafetyMargin + Tiny;
            }
            double up = Base.JumpVelocity * RunnerMotor.WallJumpUp;
            if (rise > up * up / (2 * CharacterStats.Gravity) * SafetyMargin + Tiny) return false;
            double time = WallJumpAirTime(rise) * SafetyMargin;
            double along = from.RunsAlongZ ? gapZ : gapX, across = from.RunsAlongZ ? gapX : gapZ;
            bool behind = across > 0 && (from.AlongMin(!from.RunsAlongZ) < to.AlongMin(!from.RunsAlongZ) ? 1 : -1) != from.Side;
            // A wall jump throws you sideways, so there must be room to land. Otherwise you can only run off the end.
            bool side = !from.RunsAlongZ;
            double room = from.Side > 0 ? to.AlongMax(side) - from.AlongMin(side) : from.AlongMin(side) - to.AlongMin(side);
            if (room < WallJumpRoom) return !behind && across <= 0 && rise <= 0 && along <= RunOffGap + Tiny;
            return !behind && along <= WallJumpAlong * time + Tiny && across <= WallJumpAcross * time + Tiny;
        }

        /// <summary>The stretch of one side of a wall a runner could jump off after running along it, or null.</summary>
        private static Spot OntoWall(Spot from, Piece wall, int index, int side)
        {
            bool z = wall.Length >= wall.Width;
            if (from.IsWall && from.RunsAlongZ == z && from.Side == side) return null; // same facing: must land first
            double face = z ? wall.Top.X + side * wall.Width / 2 : wall.Top.Z + side * wall.Length / 2;
            double near = from.AlongMin(!z), far = from.AlongMax(!z);
            if ((side > 0 ? far - face : face - near) < 0.3) return null; // it's all behind the wall
            double across = Math.Max(0, side > 0 ? near - face : face - far);

            double bottom = wall.Top.Y - wall.Height, highest = wall.Top.Y - WallRules.BelowTop;
            if (highest < bottom) return null;
            double y = Math.Min(highest, Math.Max(bottom, from.Y + EnterAbove)), rise = y - from.Y;
            if (rise > (from.IsWall ? MaxEnterRiseFromWall : MaxEnterRise) + Tiny) return null;

            double spread;
            if (!from.IsWall)
            {
                double reach = JumpMath.MaxGap(Base, (float)rise) * SafetyMargin;
                if (across > reach + Tiny) return null;
                spread = Math.Sqrt(Math.Max(0, reach * reach - across * across));
            }
            else
            {
                double time = WallJumpAirTime(rise) * SafetyMargin;
                if (across > WallJumpAcross * time + Tiny) return null;
                spread = (from.RunsAlongZ == z ? WallJumpAlong : WallJumpAcross) * time;
            }
            double centre = z ? wall.Top.Z : wall.Top.X, half = (z ? wall.Length : wall.Width) / 2;
            double lo = Math.Max(centre - half, from.AlongMin(z) - spread), hi = Math.Min(centre + half, from.AlongMax(z) + spread);
            if (lo > hi + Tiny) return null;
            lo = Math.Max(centre - half, lo - WallRunReach);
            hi = Math.Min(centre + half, hi + WallRunReach);
            return new Spot
            {
                Piece = index, Y = y, IsWall = true, RunsAlongZ = z, Side = side,
                X0 = z ? face : lo, X1 = z ? face : hi, Z0 = z ? lo : face, Z1 = z ? hi : face
            };
        }

        /// <summary>Indexes of the pieces that can be reached from the start. Includes Pieces.Count if the exit can.</summary>
        public static HashSet<int> Reachable(SectionDef section) => Search(section, out _);

        /// <summary>One stop on the way through: a platform, or a stretch of a wall to run along.</summary>
        public struct Stop
        {
            public int Piece;
            public bool IsWall;
            public int Side;
            public double X0, X1, Z0, Z1, Y;
        }

        /// <summary>The way with the fewest jumps, from the first piece to the exit. Empty if there's none.</summary>
        public static List<Stop> Route(SectionDef section)
        {
            Search(section, out var end);
            var way = new List<Stop>();
            for (; end != null && end.Piece >= 0; end = end.From)
                way.Add(new Stop { Piece = end.Piece, IsWall = end.IsWall, Side = end.Side, X0 = end.X0, X1 = end.X1, Z0 = end.Z0, Z1 = end.Z1, Y = end.Y });
            way.Reverse();
            return way;
        }

        private static HashSet<int> Search(SectionDef section, out Spot end)
        {
            end = null;
            var pieces = section.Pieces.Concat(new[] { CourseBuilder.CheckpointAt(section.Exit) }).ToList();
            var reached = new HashSet<int>();
            var walls = new List<Spot>();
            var queue = new Queue<Spot>();
            queue.Enqueue(Floor(CourseBuilder.CheckpointAt(new Vector3(0, 0, -CourseBuilder.CheckpointLength)), -1));
            while (queue.Count > 0)
            {
                var from = queue.Dequeue();
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (pieces[i].Kind != PlatformKind.Wall)
                    {
                        var floor = Floor(pieces[i], i);
                        if (reached.Contains(i) || !CanLand(from, floor)) continue;
                        reached.Add(i);
                        floor = Floor(pieces[i], i, true);
                        floor.From = from;
                        if (i == section.Pieces.Count) end = floor;
                        queue.Enqueue(floor);
                        continue;
                    }
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // A wall can be worth reaching again if it's from somewhere further along or higher.
                        var spot = OntoWall(from, pieces[i], i, side);
                        if (spot == null || walls.Any(w => w.Piece == i && w.Side == side && w.Y >= spot.Y - 0.25
                            && w.X0 <= spot.X0 + 0.5 && w.X1 >= spot.X1 - 0.5 && w.Z0 <= spot.Z0 + 0.5 && w.Z1 >= spot.Z1 - 0.5)) continue;
                        reached.Add(i);
                        spot.From = from;
                        walls.Add(spot);
                        queue.Enqueue(spot);
                    }
                }
            }
            return reached;
        }

        public static bool IsFinishable(SectionDef section) => Reachable(section).Contains(section.Pieces.Count);
    }

    public static class CourseBuilder
    {
        public const int SectionsPerCourse = 4;
        public const float CheckpointLength = 12f;
        public const float CheckpointWidth = 24f;
        /// <summary>Grass platforms at least this big (square metres) also count as checkpoints.</summary>
        public const float IslandArea = 140f;

        /// <summary>A checkpoint whose near edge is centred on the given point.</summary>
        public static Piece CheckpointAt(Vector3 edge) => new Piece
        {
            Top = edge + new Vector3(0, 0, CheckpointLength / 2),
            Width = CheckpointWidth,
            Length = CheckpointLength
        };

        /// <summary>Builds the same course for the same seed and library. Later races use harder sections.</summary>
        public static Course Build(ulong seed, int raceNumber, int raceCount, IReadOnlyList<SectionDef> library)
        {
            if (library == null || library.Count == 0) throw new ArgumentException("The section library is empty.");
            var rng = new Rng(seed);
            var course = new Course { Seed = seed };
            var pool = library.ToList();
            double progress = raceCount <= 1 ? 0 : (raceNumber - 1) / (double)(raceCount - 1);

            while (course.Sections.Count < SectionsPerCourse && pool.Count > 0)
            {
                // Target difficulty moves from 1 to 3 over the match; near misses stay possible for variety.
                double target = 1 + 2 * progress;
                var weights = pool.Select(s => 1 / (0.25 + Math.Pow(s.Difficulty - target, 2))).ToList();
                double roll = rng.NextDouble() * weights.Sum();
                int index = 0;
                while (index < pool.Count - 1 && roll >= weights[index]) roll -= weights[index++];
                course.Sections.Add(pool[index]);
                pool.RemoveAt(index);
            }
            // Easier sections first, so the pack stays together early on.
            course.Sections = course.Sections.OrderBy(s => s.Difficulty).ToList();
            Layout(course);
            return course;
        }

        private static void Layout(Course course)
        {
            var origin = Vector3.Zero;
            AddCheckpoint(course, origin - new Vector3(0, 0, CheckpointLength), "start", course.Sections.Count > 0 && course.Sections[0].Cave);
            foreach (var section in course.Sections)
            {
                foreach (var p in section.Pieces)
                    course.Platforms.Add(new PlacedPlatform
                    {
                        Top = origin + p.Top,
                        Width = p.Width,
                        Length = p.Length,
                        Height = p.Height,
                        Kind = p.Kind,
                        HasItem = p.HasItem,
                        IsCheckpoint = p.Kind == PlatformKind.Solid && p.Width * p.Length >= IslandArea && p.Traps.Count == 0, // nobody should come back under a stomper
                        SectionId = section.Id,
                        Cave = section.Cave,
                        Traps = p.Traps
                    });
                foreach (var d in section.Decor)
                    course.Decor.Add(new Decor { Model = d.Model, Position = origin + d.Position, Turn = d.Turn, Scale = d.Scale });
                AddCheckpoint(course, origin + section.Exit, section.Id, section.Cave);
                origin += section.Exit + new Vector3(0, 0, CheckpointLength);
            }
        }

        private static void AddCheckpoint(Course course, Vector3 edge, string sectionId, bool cave)
        {
            var c = CheckpointAt(edge);
            course.Platforms.Add(new PlacedPlatform
            {
                Top = c.Top, Width = c.Width, Length = c.Length, IsCheckpoint = true, SectionId = sectionId, Cave = cave
            });
        }
    }
}
