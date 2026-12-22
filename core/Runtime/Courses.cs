using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FootRace.Core
{
    public enum PlatformKind { Solid, Crumbling, Sliding, Hammer, Fan }

    /// <summary>A platform in a section. Top is the centre of the walkable surface.</summary>
    public sealed class Piece
    {
        public PlatformKind Kind;
        public Vector3 Top;
        public float Width, Length;
        public bool HasItem;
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
        public List<Piece> Pieces = new List<Piece>();
        public List<Decor> Decor = new List<Decor>();
        public Vector3 Exit;
    }

    /// <summary>A platform placed in the finished course.</summary>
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

        private static readonly CharacterStats Base = CharacterStats.From(Array.Empty<UpgradeDef>());

        /// <summary>Can a runner with no upgrades comfortably get from one platform to another?</summary>
        public static bool CanReach(Piece from, Piece to)
        {
            float gapX = Math.Max(0, Math.Abs(to.Top.X - from.Top.X) - (from.Width + to.Width) / 2);
            float gapZ = Math.Max(0, Math.Abs(to.Top.Z - from.Top.Z) - (from.Length + to.Length) / 2);
            float distance = (float)Math.Sqrt(gapX * gapX + gapZ * gapZ);
            float rise = to.Top.Y - from.Top.Y;
            if (distance < 0.01f && rise <= StepUpHeight) return true;
            if (rise > Base.JumpHeight * SafetyMargin) return false;
            return distance <= JumpMath.MaxGap(Base, rise) * SafetyMargin;
        }

        /// <summary>Indexes of the pieces that can be reached from the start. Includes Pieces.Count if the exit can.</summary>
        public static HashSet<int> Reachable(SectionDef section)
        {
            var nodes = section.Pieces.Concat(new[] { CourseBuilder.CheckpointAt(section.Exit) }).ToList();
            var reached = new HashSet<int>();
            var queue = new Queue<Piece>();
            queue.Enqueue(CourseBuilder.CheckpointAt(new Vector3(0, 0, -CourseBuilder.CheckpointLength)));
            while (queue.Count > 0)
            {
                var from = queue.Dequeue();
                for (int i = 0; i < nodes.Count; i++)
                    if (!reached.Contains(i) && CanReach(from, nodes[i]))
                    {
                        reached.Add(i);
                        queue.Enqueue(nodes[i]);
                    }
            }
            return reached;
        }

        public static bool IsFinishable(SectionDef section) => Reachable(section).Contains(section.Pieces.Count);
    }

    public static class CourseBuilder
    {
        public const int SectionsPerCourse = 5;
        public const float CheckpointLength = 6f;
        public const float CheckpointWidth = 10f;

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
            AddCheckpoint(course, origin - new Vector3(0, 0, CheckpointLength), "start");
            foreach (var section in course.Sections)
            {
                foreach (var p in section.Pieces)
                    course.Platforms.Add(new PlacedPlatform
                    {
                        Top = origin + p.Top,
                        Width = p.Width,
                        Length = p.Length,
                        Kind = p.Kind,
                        HasItem = p.HasItem,
                        SectionId = section.Id
                    });
                foreach (var d in section.Decor)
                    course.Decor.Add(new Decor { Model = d.Model, Position = origin + d.Position, Turn = d.Turn, Scale = d.Scale });
                AddCheckpoint(course, origin + section.Exit, section.Id);
                origin += section.Exit + new Vector3(0, 0, CheckpointLength);
            }
        }

        private static void AddCheckpoint(Course course, Vector3 edge, string sectionId)
        {
            var c = CheckpointAt(edge);
            course.Platforms.Add(new PlacedPlatform
            {
                Top = c.Top, Width = c.Width, Length = c.Length, IsCheckpoint = true, SectionId = sectionId
            });
        }
    }
}
