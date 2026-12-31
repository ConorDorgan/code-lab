using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace
{
    /// <summary>
    /// Where someone on another computer is, from the positions they send. They're shown a moment late, so there's nearly always a later position to
    /// head for, and messages that were held up or lost on the way don't show.
    /// </summary>
    public sealed class Track
    {
        private const double Delay = 0.1;          // drawn this far behind
        private const double Extrapolate = 0.25;
        private const float Snap = 8;              // further than this between two positions is a respawn or a swap
        private const double Drift = 0.02;         // seconds a second that the guess at their clock can slip back
        private const int Kept = 30;

        private struct Seen
        {
            public double At;
            public Vector3 Place, Velocity;
            public float Facing, Pitch;
        }

        public struct Spot
        {
            public Vector3 At, Velocity;
            public float Facing, Pitch;
        }

        public bool HasHeard { get; private set; }
        /// <summary>Seconds since anything came.</summary>
        public double Silence => _clock - _heardAt;
        /// <summary>The time on their clock that's being shown.</summary>
        public double Showing => _clock - _behind - Delay;

        private readonly List<Seen> _seen = new List<Seen>();
        private uint _last;
        private double _clock, _heardAt;
        private double _behind; // their clock to ours

        /// <summary>False if it's late or repeated.</summary>
        public bool Hear(uint tick, Vector3 place, Vector3 velocity, float facing, float pitch = 0)
        {
            if (HasHeard && tick <= _last) return false;
            double at = tick * CourseRun.Tick, behind = _clock - at;
            // The quickest message shows the difference between the clocks best. The rest were held up on the way.
            _behind = HasHeard ? Math.Min(_behind + Drift * (_clock - _heardAt), behind) : behind;
            if (Math.Abs(behind - _behind) > 2) _behind = behind; // their computer was asleep
            HasHeard = true;
            _last = tick;
            _heardAt = _clock;
            _seen.Add(new Seen { At = at, Place = place, Velocity = velocity, Facing = facing, Pitch = pitch });
            if (_seen.Count > Kept) _seen.RemoveAt(0);
            return true;
        }

        /// <summary>One tick of this computer's time.</summary>
        public void Step() => _clock += CourseRun.Tick;

        /// <summary>Forgets where they were, for when they start again somewhere else.</summary>
        public void Cut() => _seen.Clear();

        /// <summary>Where they were a moment ago, between the two positions either side of it, or null if nothing has come. ahead is how far past the last tick to look, in seconds.</summary>
        public Spot? At(double ahead = 0)
        {
            double t = Showing + ahead;
            while (_seen.Count > 1 && _seen[1].At <= t) _seen.RemoveAt(0);
            if (_seen.Count == 0) return null;
            var a = _seen[0];
            var spot = new Spot { At = a.Place, Velocity = a.Velocity, Facing = a.Facing, Pitch = a.Pitch };
            if (t < a.At) return spot;
            if (_seen.Count > 1)
            {
                var b = _seen[1];
                float k = (float)((t - a.At) / (b.At - a.At));
                if (Vector3.Distance(a.Place, b.Place) <= Snap) spot.At = Vector3.Lerp(a.Place, b.Place, k);
                spot.Facing += (float)Math.IEEERemainder(b.Facing - a.Facing, 2 * Math.PI) * k;
                spot.Pitch += (b.Pitch - a.Pitch) * k;
                return spot;
            }
            double on = Math.Min(t - a.At, Extrapolate);
            spot.At += a.Velocity * (float)on;
            if (on >= Extrapolate) spot.Velocity = Vector3.Zero;
            return spot;
        }
    }
}
