using System;
using System.Collections.Generic;
using System.Linq;

namespace FootRace.Core
{
    /// <summary>
    /// The storm that follows the runners along the course (+Z). Where it is depends only on the race time, so
    /// it never needs sending. Anyone it has passed loses health, more the deeper in they are.
    ///
    /// Nobody gets stuck in it: a runner who respawns goes to the first checkpoint that's a head start in front of
    /// it, even if they never reached that one. It also stops short of the last checkpoint before the finish, so
    /// there's always one to go to. Riding along like that is only as fast as the storm, which is slower than running.
    /// editor/rules-storm.js is a copy.
    /// </summary>
    public sealed class Storm
    {
        public const double StartDelay = 14;     // seconds after the race starts
        public const double StartBehind = 50;    // metres behind the first platform when it sets off
        public const double Speed = 5.8;         // a healthy runner does 8, but loses time to jumps and hazards
        public const double HeadStart = 32;      // metres between it and anyone who respawns
        public const double EdgeDamage = 8;      // health a second at the very edge
        public const double DeepDamage = 1.5;    // more for each metre further in
        public const double MostDamage = 40;

        private readonly List<double> _checkpoints;
        private readonly double _start, _stop;

        /// <summary>Takes the middle (Z) of every checkpoint, the start and the finish included.</summary>
        public Storm(IEnumerable<double> checkpoints)
        {
            _checkpoints = checkpoints.OrderBy(z => z).ToList();
            if (_checkpoints.Count < 2) throw new ArgumentException("A race needs a start and a finish.");
            _start = _checkpoints[0] - StartBehind;
            _stop = Math.Max(_start, _checkpoints[_checkpoints.Count - 2] - HeadStart);
        }

        public Storm(Course course) : this(course.Platforms.Where(p => p.IsCheckpoint).Select(p => (double)p.Top.Z)) { }

        /// <summary>How far along the course it has got.</summary>
        public double Front(double time) => Math.Min(_stop, _start + Speed * Math.Max(0, time - StartDelay));

        /// <summary>
        /// Health lost a second at this point on the course. Nothing in front of the storm. This isn't a hit, so don't
        /// call RunnerEffects.TakeHit: a shield neither stops it nor pops.
        /// </summary>
        public double DamageRate(double z, double time)
        {
            double depth = Front(time) - z;
            return depth <= 0 ? 0 : Math.Min(MostDamage, EdgeDamage + DeepDamage * depth);
        }

        /// <summary>The Z of the checkpoint to respawn at, for someone whose furthest one is at `reached`.</summary>
        public double RespawnAt(double reached, double time)
        {
            double safe = Front(time) + HeadStart;
            if (reached >= safe) return reached;
            for (int i = 0; i < _checkpoints.Count - 1; i++)
                if (_checkpoints[i] >= safe && _checkpoints[i] >= reached) return _checkpoints[i];
            return Math.Max(reached, _checkpoints[_checkpoints.Count - 2]);
        }
    }
}
