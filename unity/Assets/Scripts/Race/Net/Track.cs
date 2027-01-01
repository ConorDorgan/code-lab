using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace
{
    /// <summary>
    /// Where someone on another computer is, from the positions they send. They're shown a moment late, so there's nearly always a later position to
    /// head for, and messages that were held up or lost on the way don't show. How late goes by how unevenly their messages come, up to a
    /// limit: waiting out a whole freeze would put everyone far behind all the time. Through those they carry on the way they were going, then ease to where they really are.
    /// The numbers were tried on a recording of a real connection that froze for 0.2 s about every second.
    /// </summary>
    public sealed class Track
    {
        private const double First = 0.06, Least = 0.03, Most = 0.06; // seconds drawn behind, besides how long messages take
        private const double Spare = 0.005;
        private const double Share = 0.96;         // of messages that should have come by the time they're needed
        private const double Later = 0.25, Sooner = 0.06; // seconds a second that the delay can change by, so nobody seems to speed up or slow down
        private const int Watched = 240, Each = 12; // messages gone by, and how often
        private const double Extrapolate = 0.25, ExtrapolateUp = 0.1;
        private const double Ease = 0.12;          // seconds, to where they really are
        private const float Snap = 8;              // further than this between two positions is a respawn or a swap
        private const double Drift = 0.02;         // seconds a second that the guess at their clock can slip back
        private const int Kept = 90;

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
        /// <summary>Seconds they're drawn behind, besides how long messages take.</summary>
        public double Delay { get; private set; } = First;

        private readonly List<Seen> _seen = new List<Seen>();
        private readonly double[] _needs = new double[Watched], _sorted = new double[Watched];
        private int _heard;
        private uint _last;
        private double _clock, _heardAt, _wanted = First;
        private double _behind; // their clock to ours
        private Vector3 _off;   // what's shown, from where they really are

        /// <summary>False if it's late or repeated.</summary>
        public bool Hear(uint tick, Vector3 place, Vector3 velocity, float facing, float pitch = 0)
        {
            if (HasHeard && tick <= _last) return false;
            double at = tick * CourseRun.Tick, behind = _clock - at;
            var before = _seen.Count > 0 && Showing > _seen[_seen.Count - 1].At ? Raw(Showing) : null; // it was a guess
            // The quickest message shows the difference between the clocks best. The rest were held up on the way.
            double was = _behind;
            _behind = HasHeard ? Math.Min(_behind + Drift * (_clock - _heardAt), behind) : behind;
            if (Math.Abs(behind - _behind) > 2) _behind = behind; // their computer was asleep
            // To have had this one in time, they'd have to be drawn as late as it came, and by the gap since the one before.
            else if (HasHeard) Needs(behind - _behind + at - _last * CourseRun.Tick);
            if (HasHeard && Math.Abs(was - _behind) < 0.3) Delay = Math.Clamp(Delay + was - _behind, Least, Most); // the better guess doesn't make them jump
            HasHeard = true;
            _last = tick;
            _heardAt = _clock;
            _seen.Add(new Seen { At = at, Place = place, Velocity = velocity, Facing = facing, Pitch = pitch });
            if (_seen.Count > Kept) _seen.RemoveAt(0);
            if (before is Spot guess && Raw(Showing) is Spot now)
            {
                _off += guess.At - now.At;
                if (_off.Length() > Snap) _off = Vector3.Zero;
            }
            return true;
        }

        private void Needs(double delay)
        {
            _needs[_heard++ % Watched] = delay;
            if (_heard < Each * 3 || _heard % Each != 0) return;
            int count = Math.Min(_heard, Watched);
            Array.Copy(_needs, _sorted, count);
            Array.Sort(_sorted, 0, count);
            _wanted = Math.Clamp(_sorted[(int)((count - 1) * Share)] + Spare, Least, Most);
        }

        /// <summary>One tick of this computer's time.</summary>
        public void Step()
        {
            _clock += CourseRun.Tick;
            Delay = Delay < _wanted ? Math.Min(_wanted, Delay + Later * CourseRun.Tick) : Math.Max(_wanted, Delay - Sooner * CourseRun.Tick);
            _off *= (float)Math.Exp(-CourseRun.Tick / Ease);
        }

        /// <summary>Forgets where they were, for when they start again somewhere else.</summary>
        public void Cut()
        {
            _seen.Clear();
            _off = Vector3.Zero;
        }

        /// <summary>Where they were a moment ago, or null if nothing has come. ahead is how far past the last tick to look, in seconds.</summary>
        public Spot? At(double ahead = 0)
        {
            if (!(Raw(Showing + ahead) is Spot spot)) return null;
            spot.At += _off;
            return spot;
        }

        /// <summary>Between the two positions either side of that time, or on from the last one.</summary>
        private Spot? Raw(double t)
        {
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
            double on = t - a.At;
            float along = (float)Math.Min(on, Extrapolate), up = (float)Math.Min(on, ExtrapolateUp);
            spot.At += new Vector3(a.Velocity.X * along, a.Velocity.Y * up, a.Velocity.Z * along);
            if (on >= Extrapolate) spot.Velocity = Vector3.Zero;
            return spot;
        }
    }
}
