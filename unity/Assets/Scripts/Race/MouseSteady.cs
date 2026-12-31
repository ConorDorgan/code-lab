using System;
using System.Numerics;

namespace FootRace
{
    /// <summary>
    /// Evens out how a mouse's movement arrives. A Bluetooth mouse reports about 100 times a second at uneven moments, so one picture gets one report and the next
    /// gets two, and the view speeds up and slows down though the hand doesn't. This hands each movement out over the next few pictures. None of it is ever lost
    /// or added, so the view always ends up exactly as far round. A mouse that reports often enough is left alone, because waiting makes it feel slower.
    /// </summary>
    public sealed class MouseSteady
    {
        public enum How { Off, Auto, Strong }

        private const float Longest = 0.028f;             // seconds, for the most uneven mouse: the view is about this far behind the hand
        private const float Even = 0.16f, Uneven = 0.42f; // how much the speed changes from picture to picture, as a share of the speed
        private const float Memory = 0.5f;                // seconds
        private const float Finished = 0.01f;             // of a count

        /// <summary>How much it's waiting now, in seconds.</summary>
        public float Wait { get; private set; } = Longest / 2;

        private Vector2 _first, _second, _was;
        private float _changes, _speeds;

        /// <summary>What to turn by this frame, given what the mouse says it's moved since the last one.</summary>
        public Vector2 Step(Vector2 moved, float dt, How how)
        {
            if (dt <= 0) { _first += moved; return Vector2.Zero; }
            Measure(moved / dt, dt);
            Wait = how == How.Off ? 0 : how == How.Strong ? Longest : Longest * Share();
            _first += moved;
            if (Wait < 0.002f) return Rest();
            float k = 1 - (float)Math.Exp(-dt / (Wait / 2));
            var on = _first * k;
            _first -= on;
            _second += on;
            var out_ = _second * k;
            _second -= out_;
            return moved == Vector2.Zero && (_first + _second).Length() < Finished ? out_ + Rest() : out_;
        }

        public void Clear() => _first = _second = _was = Vector2.Zero;

        private Vector2 Rest()
        {
            var all = _first + _second;
            _first = _second = Vector2.Zero;
            return all;
        }

        private void Measure(Vector2 speed, float dt)
        {
            if (speed != Vector2.Zero || _was != Vector2.Zero) // a hand that's still says nothing about the mouse
            {
                float k = 1 - (float)Math.Exp(-dt / Memory);
                _changes += ((speed - _was).Length() - _changes) * k;
                _speeds += (speed.Length() - _speeds) * k;
            }
            _was = speed;
        }

        /// <summary>0 for a mouse that reports smoothly, up to 1.</summary>
        private float Share()
        {
            if (_speeds <= 0) return 0.5f; // it isn't known yet
            float t = Math.Clamp((_changes / _speeds - Even) / (Uneven - Even), 0, 1);
            return t * t * (3 - 2 * t);
        }
    }
}
