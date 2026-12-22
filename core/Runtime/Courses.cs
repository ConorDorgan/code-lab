using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FootRace.Core
{
    public enum PlatformKind { Solid, Crumbling, Sliding, Hammer, Fan }

    /// <summary>One platform, described relative to the one before it. Courses run along +Z.</summary>
    public sealed class Step
    {
        public float Gap, Rise, Side, Length, Width;
        public PlatformKind Kind;
        public bool HasItem;

        public Step(float gap, float rise, float length, float width = 4f, float side = 0f,
            PlatformKind kind = PlatformKind.Solid, bool item = false)
        {
            Gap = gap; Rise = rise; Length = length; Width = width; Side = side; Kind = kind; HasItem = item;
        }
    }

    public sealed class SectionDef
    {
        public string Id { get; }
        public string Name { get; }
        public int Difficulty { get; } // 1 easy, 2 medium, 3 hard
        public IReadOnlyList<Step> Steps { get; }

        public SectionDef(string id, string name, int difficulty, params Step[] steps)
        {
            Id = id; Name = name; Difficulty = difficulty; Steps = steps;
        }
    }

    /// <summary>A platform placed in the world. Top is the centre of its upper surface.</summary>
    public struct PlacedPlatform
    {
        public Vector3 Top;
        public float Width, Length;
        public PlatformKind Kind;
        public bool HasItem;
        public bool IsCheckpoint;
        public string SectionId;
    }

    public sealed class Course
    {
        public ulong Seed;
        public List<SectionDef> Sections = new List<SectionDef>();
        public List<PlacedPlatform> Platforms = new List<PlacedPlatform>();
        public Vector3 Start => Platforms[0].Top;
        public Vector3 Finish => Platforms[Platforms.Count - 1].Top;
    }

    public static class SectionValidator
    {
        /// <summary>Designers must leave this much slack so jumps don't need to be perfect.</summary>
        public const float SafetyMargin = 0.85f;
        private const float StepUpHeight = 0.3f;

        /// <summary>Lists every jump a runner with no upgrades can't comfortably make.</summary>
        public static List<string> Problems(SectionDef section)
        {
            var problems = new List<string>();
            var stats = CharacterStats.From(Array.Empty<UpgradeDef>());
            float previousWidth = CourseBuilder.CheckpointWidth;

            for (int i = 0; i < section.Steps.Count; i++)
            {
                var s = section.Steps[i];
                float sideGap = Math.Max(0, Math.Abs(s.Side) - (previousWidth + s.Width) / 2);
                float distance = (float)Math.Sqrt(s.Gap * s.Gap + sideGap * sideGap);
                previousWidth = s.Width;
                if (distance <= 0 && s.Rise <= StepUpHeight) continue;

                float usableHeight = stats.JumpHeight * SafetyMargin;
                if (s.Rise > usableHeight)
                    problems.Add($"{section.Id} step {i}: rises {s.Rise}m, limit is {usableHeight:0.00}m");
                else if (distance > JumpMath.MaxGap(stats, s.Rise) * SafetyMargin)
                    problems.Add($"{section.Id} step {i}: gap of {distance:0.00}m, limit is {JumpMath.MaxGap(stats, s.Rise) * SafetyMargin:0.00}m");
            }
            return problems;
        }
    }

    public static class CourseBuilder
    {
        public const int SectionsPerCourse = 5;
        public const float CheckpointLength = 6f;
        public const float CheckpointWidth = 10f;

        /// <summary>Builds the same course for the same seed. Later races use harder sections.</summary>
        public static Course Build(ulong seed, int raceNumber, int raceCount, IReadOnlyList<SectionDef> library = null)
        {
            library = library ?? SectionLibrary.All;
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
            var edge = Vector3.Zero; // middle of the front edge of the last platform
            PlaceCheckpoint(course, ref edge, "start");
            foreach (var section in course.Sections)
            {
                foreach (var s in section.Steps)
                    Place(course, ref edge, s, section.Id, false);
                PlaceCheckpoint(course, ref edge, section.Id);
            }
        }

        private static void PlaceCheckpoint(Course course, ref Vector3 edge, string sectionId) =>
            Place(course, ref edge, new Step(0, 0, CheckpointLength, CheckpointWidth), sectionId, true);

        private static void Place(Course course, ref Vector3 edge, Step s, string sectionId, bool checkpoint)
        {
            var near = edge + new Vector3(s.Side, s.Rise, s.Gap);
            course.Platforms.Add(new PlacedPlatform
            {
                Top = near + new Vector3(0, 0, s.Length / 2),
                Width = s.Width,
                Length = s.Length,
                Kind = s.Kind,
                HasItem = s.HasItem,
                IsCheckpoint = checkpoint,
                SectionId = sectionId
            });
            edge = near + new Vector3(0, 0, s.Length);
        }
    }

    /// <summary>First set of sections. Greybox layouts, meant to be tuned by playing them.</summary>
    public static class SectionLibrary
    {
        private const PlatformKind Crumble = PlatformKind.Crumbling;
        private const PlatformKind Slide = PlatformKind.Sliding;
        private const PlatformKind Hammer = PlatformKind.Hammer;
        private const PlatformKind Fan = PlatformKind.Fan;

        public static readonly IReadOnlyList<SectionDef> All = new[]
        {
            new SectionDef("stepping_stones", "Stepping Stones", 1,
                new Step(2.5f, 0, 5), new Step(3, 0, 5, side: 1.5f), new Step(3, 0, 5, side: -2.5f, item: true),
                new Step(3, 0, 5, side: 1), new Step(2.5f, 0, 6)),
            new SectionDef("big_stairs", "Big Stairs", 1,
                new Step(0, 1, 4, 7), new Step(0, 1, 4, 7), new Step(0, 1.2f, 4, 7, item: true),
                new Step(0, 1.2f, 4, 7), new Step(2, -2, 8, 7)),
            new SectionDef("downhill_dash", "Downhill Dash", 1,
                new Step(3, -1.5f, 9, 6), new Step(4, -2, 9, 6, item: true), new Step(4, -2, 9, 6), new Step(4, -1.5f, 9, 6)),
            new SectionDef("open_bridge", "Open Bridge", 1,
                new Step(0, 0, 14, 3), new Step(2.5f, 0, 6, 6, item: true), new Step(2.5f, 0, 14, 3)),

            new SectionDef("hammer_hall", "Hammer Hall", 2,
                new Step(0, 0, 9, 4, kind: Hammer), new Step(2.5f, 0, 5, 5, item: true),
                new Step(2.5f, 0, 9, 4, kind: Hammer), new Step(3, 0.5f, 9, 4, kind: Hammer)),
            new SectionDef("crumble_run", "Crumble Run", 2,
                new Step(3, 0, 4, 3, kind: Crumble), new Step(3, 0, 4, 3, kind: Crumble), new Step(3.5f, 0, 4, 3, kind: Crumble),
                new Step(3, 0, 6, 5, item: true), new Step(3.5f, 0, 4, 3, kind: Crumble), new Step(3, 0, 4, 3, kind: Crumble)),
            new SectionDef("sliding_doors", "Sliding Platforms", 2,
                new Step(3, 0, 5, 4, kind: Slide), new Step(3, 0, 5, 4, kind: Slide), new Step(3, 0, 5, 6, item: true),
                new Step(3, 0, 5, 4, kind: Slide)),
            new SectionDef("zigzag", "Zigzag", 2,
                new Step(1.5f, 0, 6, 3, 4), new Step(1.5f, 0.5f, 6, 3, -6), new Step(1.5f, 0.5f, 6, 3, 6, item: true),
                new Step(1.5f, 0.5f, 6, 3, -6), new Step(1.5f, 0, 6, 4, 3)),
            new SectionDef("windy_ledge", "Windy Ledge", 2,
                new Step(0, 0, 12, 4, kind: Fan), new Step(3, 0, 5, 5, item: true), new Step(3, 0, 12, 4, kind: Fan)),

            new SectionDef("tower_climb", "Tower Climb", 3,
                new Step(1.5f, 1.4f, 3, 3), new Step(1.5f, 1.4f, 3, 3, 3), new Step(1.5f, 1.4f, 3, 3, -3, item: true),
                new Step(1.5f, 1.4f, 3, 3, 3, Crumble), new Step(1.5f, 1.4f, 3, 3, -3), new Step(4, -4, 8, 6)),
            new SectionDef("leap_of_faith", "Leap of Faith", 3,
                new Step(4.5f, 0, 4, 3), new Step(5, 0, 4, 3), new Step(6, -2, 5, 5, item: true),
                new Step(5, 0, 4, 3), new Step(6.5f, -3, 8, 6)),
            new SectionDef("everything_moves", "Everything Moves", 3,
                new Step(3.5f, 0, 4, 3, kind: Slide), new Step(3, 0, 8, 3, kind: Hammer), new Step(3.5f, 0, 4, 3, kind: Crumble),
                new Step(3.5f, 0.5f, 4, 4, kind: Slide, item: true), new Step(3, 0, 10, 3, kind: Fan)),
        };
    }
}
