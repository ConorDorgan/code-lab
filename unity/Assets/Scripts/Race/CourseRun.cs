using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>A platform while the course is being run: where it has slid to, or how far it has crumbled.</summary>
    public sealed class Block
    {
        public readonly PlacedPlatform Plan;
        public readonly int Phase;
        public readonly bool Finish;

        public double X;           // sliding platforms move
        public double Moved;       // how far that was this tick
        public double Stood;       // seconds since someone first stood on a crumbling one
        public double Gone;        // seconds since it fell, or 0
        public double BoxBack;     // seconds until the pick-up box is back, or 0

        public Block(PlacedPlatform plan, int phase, bool finish)
        {
            Plan = plan;
            Phase = phase;
            Finish = finish;
            X = plan.Top.X;
        }

        public PlatformKind Kind => Plan.Kind;
        public double Y => Plan.Top.Y;
        public double Z => Plan.Top.Z;
        public double Width => Plan.Width;
        public double Length => Plan.Length;
        public bool IsGone => Gone > 0;
        public bool HasBox => Plan.HasItem && BoxBack <= 0;
        public double Bottom => Y - Thickness;

        private double Thickness
        {
            get
            {
                switch (Kind)
                {
                    case PlatformKind.Wall: return Plan.Height;
                    case PlatformKind.Crumbling: return 0.6;
                    case PlatformKind.Sliding: return 0.5;
                    default: return Plan.Height > 0 ? Plan.Height : 1.4; // arenas have solid blocks of any height
                }
            }
        }
    }

    /// <summary>The course's clock and moving parts, as in editor/play.js. It has no Unity in it, so it can be checked against recordings.</summary>
    public sealed class CourseRun
    {
        public const double Tick = 1.0 / 60;

        public readonly List<Block> Blocks = new List<Block>();
        public readonly Lava Lava;
        public double Time { get; private set; }
        public event Action<Block> Crumbled;

        /// <summary>An arena has level lava of its own.</summary>
        public CourseRun(Course course, Lava lava = null)
        {
            for (int i = 0; i < course.Platforms.Count; i++) Blocks.Add(new Block(course.Platforms[i], i, i == course.Platforms.Count - 1));
            Lava = lava ?? new Lava(Blocks);
        }

        /// <summary>standing is what anyone is standing on.</summary>
        public void Step(Block standing, IReadOnlyCollection<Block> others = null)
        {
            Time += Tick;
            foreach (var block in Blocks)
            {
                if (block.Kind == PlatformKind.Sliding)
                {
                    double x = block.Plan.Top.X + Hazards.SlideOffset(Time, block.Phase, block.Plan.Width);
                    block.Moved = x - block.X;
                    block.X = x;
                }
                if (block.Kind == PlatformKind.Crumbling) Crumble(block, block == standing || others != null && others.Contains(block));
                block.BoxBack = Math.Max(0, block.BoxBack - Tick);
            }
        }

        private void Crumble(Block block, bool stoodOn)
        {
            if (block.IsGone)
            {
                block.Gone += Tick;
                if (block.Gone > Hazards.CrumbleReturn) block.Gone = block.Stood = 0;
            }
            else if (block.Stood > 0 || stoodOn)
            {
                block.Stood += Tick;
                if (block.Stood <= Hazards.CrumbleDelay(block.Plan.Length)) return;
                block.Gone = Tick;
                Crumbled?.Invoke(block);
            }
        }

        /// <summary>What someone with their feet here is standing on, or null.</summary>
        public Block Under(Vector3 feet)
        {
            Block best = null;
            foreach (var b in Blocks)
            {
                if (b.IsGone || Math.Abs(b.Y - feet.Y) > 0.3 || Math.Abs(feet.X - b.X) > b.Width / 2 + 0.2 || Math.Abs(feet.Z - b.Z) > b.Length / 2 + 0.2) continue;
                if (best == null || b.Y > best.Y) best = b;
            }
            return best;
        }

        /// <summary>The first platform or wall in the way of a step: how far along (1 for none) and which.</summary>
        public (float Share, Block Block) Cover(Vector3 from, Vector3 step)
        {
            var (share, block, _) = First(from, step);
            return (share, block);
        }

        /// <summary>The same, with the way that surface faces.</summary>
        public (float Share, Vector3 Normal) Face(Vector3 from, Vector3 step)
        {
            var (share, block, side) = First(from, step);
            if (block == null) return (1, Vector3.UnitY);
            return (share, side == 0 ? new Vector3(-Math.Sign(step.X), 0, 0) : side == 1 ? new Vector3(0, -Math.Sign(step.Y), 0) : side == 2 ? new Vector3(0, 0, -Math.Sign(step.Z)) : Vector3.UnitY);
        }

        private (float Share, Block Block, int Side) First(Vector3 from, Vector3 step)
        {
            float share = 1;
            int side = -1;
            Block first = null;
            foreach (var b in Blocks)
            {
                if (b.IsGone) continue;
                float enter = 0, leave = 1;
                int into = -1;
                if (!Between(from.X, step.X, (float)(b.X - b.Width / 2), (float)(b.X + b.Width / 2), 0, ref enter, ref leave, ref into)
                    || !Between(from.Y, step.Y, (float)b.Bottom, (float)b.Y, 1, ref enter, ref leave, ref into)
                    || !Between(from.Z, step.Z, (float)(b.Z - b.Length / 2), (float)(b.Z + b.Length / 2), 2, ref enter, ref leave, ref into)) continue;
                if (enter >= leave || enter >= share) continue;
                share = enter;
                side = into;
                first = b;
            }
            return (share, first, side);
        }

        /// <summary>WeaponRules.Cover in core, one direction at a time: it makes a list for every box, and shots look at every box in the arena.</summary>
        private static bool Between(float p, float d, float lo, float hi, int side, ref float enter, ref float leave, ref int into)
        {
            if (Math.Abs(d) < 1e-9f) return p > lo && p < hi;
            float a = (lo - p) / d, b = (hi - p) / d, near = Math.Min(a, b), far = Math.Max(a, b);
            if (near > enter) { enter = near; into = side; }
            if (far < leave) leave = far;
            return enter < leave;
        }

        public bool Clear(Vector3 from, Vector3 to) => Cover(from, to - from).Share >= 1;
    }
}
