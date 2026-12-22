using System;

namespace FootRace.Core
{
    /// <summary>
    /// Seeded random numbers (SplitMix64). Used instead of System.Random so the same
    /// seed gives the same course on every machine and runtime.
    /// </summary>
    public sealed class Rng
    {
        private ulong _state;

        public Rng(ulong seed) { _state = seed; }

        public ulong NextULong()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>A value from 0 up to, but not including, 1.</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

        /// <summary>A whole number from 0 up to, but not including, max.</summary>
        public int NextInt(int max)
        {
            if (max <= 0) throw new ArgumentOutOfRangeException(nameof(max));
            return (int)(NextDouble() * max);
        }
    }
}
