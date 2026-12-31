using System;
using System.Collections.Generic;

namespace FootRace
{
    /// <summary>The lava under a course. It's level where the course is, and runs downhill with it. What's drawn is also what counts as fallen.</summary>
    public sealed class Lava
    {
        public const double Below = 7;            // metres under the lowest platform nearby
        public const double Shore = 46;             // the cave's walls start past here, so nobody can go further out
        private const double Sink = 0.8;            // how deep they go before they're out
        private const double Reach = 50, Blur = 20; // the level is the lowest for this far around, then smoothed
        private const double Step = 4, Beyond = 260;

        /// <summary>Nobody gets further out than this, either way.</summary>
        public readonly double HalfWidth = Shore, HalfLength = double.PositiveInfinity;

        private readonly double _from;
        private readonly double[] _levels;

        public Lava(IReadOnlyList<Block> blocks)
        {
            double to = _from = blocks[0].Z;
            foreach (var b in blocks)
            {
                _from = Math.Min(_from, b.Z - b.Length / 2);
                to = Math.Max(to, b.Z + b.Length / 2);
            }
            _from -= Beyond;
            var lowest = new double[(int)Math.Ceiling((to + Beyond - _from) / Step) + 1];
            for (int i = 0; i < lowest.Length; i++) lowest[i] = Lowest(blocks, _from + i * Step) - Below;
            _levels = new double[lowest.Length];
            int each = (int)(Blur / Step);
            for (int i = 0; i < lowest.Length; i++)
            {
                double sum = 0;
                for (int j = i - each; j <= i + each; j++) sum += lowest[Math.Clamp(j, 0, lowest.Length - 1)];
                _levels[i] = sum / (each * 2 + 1);
            }
        }

        /// <summary>Level lava, for an arena around (0, 0).</summary>
        public Lava(double level, double halfWidth, double halfLength)
        {
            _levels = new[] { level, level };
            HalfWidth = halfWidth;
            HalfLength = halfLength;
        }

        /// <summary>How high the lava is this far along the course.</summary>
        public double Height(double z)
        {
            double at = Math.Clamp((z - _from) / Step, 0, _levels.Length - 1.001); // just short of the end, so there's always a next one
            int i = (int)at;
            return _levels[i] + (_levels[i + 1] - _levels[i]) * (at - i);
        }

        public bool Takes(double y, double z) => y < Height(z) - Sink;

        /// <summary>The lowest top nearby. On the way up it stays level with the last checkpoint.</summary>
        private static double Lowest(IReadOnlyList<Block> blocks, double z)
        {
            Block last = blocks[0], end = blocks[0];
            double low = double.PositiveInfinity;
            foreach (var b in blocks)
            {
                if (b.Plan.IsCheckpoint && b.Z <= z && b.Z > last.Z) last = b;
                if (b.Z > end.Z) end = b;
                if (Math.Abs(b.Z - z) < b.Length / 2 + Reach) low = Math.Min(low, b.Y);
            }
            return double.IsInfinity(low) ? z > end.Z ? Math.Min(end.Y, last.Y) : last.Y : Math.Min(low, last.Y);
        }
    }
}
