using System;
using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// Gets a RunnerBody somewhere along ArenaPaths: call Step each tick and give it the orders, with shooting or slides added on top.
    /// Head for somewhere else whenever you like. It makes nothing new once it's going.
    /// </summary>
    public sealed class ArenaWalker
    {
        private const float There = 0.45f, Slow = 0.9f;
        private const float Patience = 1.1f; // seconds of getting no closer before it thinks again

        private readonly ArenaPaths _paths;
        private readonly RunnerBody _you;
        private readonly List<ArenaPaths.Step> _way = new List<ArenaPaths.Step>(64);
        private int _at;
        private Vector3 _goal;
        private float _closest, _waited;
        private bool _jumped;

        public ArenaWalker(ArenaPaths paths, RunnerBody you)
        {
            _paths = paths;
            _you = you;
        }

        public Vector3 Goal => _goal;
        /// <summary>There, or there was no way.</summary>
        public bool Arrived => _at >= _way.Count;
        /// <summary>Lining up a jump or in the middle of one, so not the moment to dodge.</summary>
        public bool Busy => _you.Standing == null || !Arrived && (_way[_at].Jump || _at + 1 < _way.Count && Special(_at + 1));
        /// <summary>How often it had to think again, for the tests.</summary>
        public int Tries { get; private set; }

        public void Go(Vector3 goal)
        {
            _goal = goal;
            _paths.Find(_you.Position, goal, _way);
            _at = 0;
            Next();
        }

        // Not reset by a new goal: being blocked is about where they are.
        private const float HopAfter = 0.5f;
        private float _still;

        /// <summary>Forget where it was going, as after a respawn.</summary>
        public void Stop() { _way.Clear(); _at = 0; }

        private void Next()
        {
            _closest = float.MaxValue;
            _waited = 0;
            _jumped = false;
        }

        /// <summary>Whether the way to this one is through the air.</summary>
        private bool Special(int i) => _way[i].Jump || i > 0 && _way[i].At.Y < _way[i - 1].At.Y - 0.5f && !_paths.Straight(_way[i - 1].At, _way[i].At);

        private static float Flat(Vector3 a, Vector3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        /// <summary>What to press this tick.</summary>
        public Orders Step()
        {
            var here = _you.Position;
            bool stands = _you.Standing != null;
            while (!Arrived)
            {
                var to = _way[_at];
                bool last = _at == _way.Count - 1, before = !last && Special(_at + 1);
                float near = last ? 0.35f : before ? Lined(here) ? There : 0.22f : There;
                if (!stands || Flat(here, to.At) > near || MathF.Abs(here.Y - to.At.Y) > 0.35f) break;
                _at++;
                Next();
            }
            if (Arrived) return default;

            var step = _way[_at];
            float far = Flat(here, step.At), left = far + MathF.Abs(here.Y - step.At.Y);
            if (left < _closest - 0.05f) (_closest, _waited) = (left, 0);
            else _waited += (float)CourseRun.Tick;
            bool lost = stands && _jumped && here.Y < step.At.Y - 0.5f && _waited > 0.25f;
            if (lost || _waited > Patience)
            {
                Tries++;
                Go(_goal);
                if (Arrived) return default;
                step = _way[_at];
                far = Flat(here, step.At);
            }

            var way = far > 0.01f ? new Vector2(step.At.X - here.X, step.At.Z - here.Z) / far : Vector2.Zero;
            var orders = new Orders { JumpHeld = true };
            if (!stands)
            {
                if (_you.Motor.State == RunnerState.Hanging && step.At.Y < here.Y + 0.8f)
                {
                    orders.Move = -_you.Motor.Facing; // caught a ledge on the way down, so let go
                    return orders;
                }
                // Land on the spot rather than past it.
                float time = Math.Max(0.1f, Falls(here.Y - step.At.Y, _you.Velocity.Y));
                bool below = here.Y < step.At.Y - 0.3f;
                orders.Move = way * (below ? 1 : Math.Min(1, far / time / 8));
                return orders;
            }
            bool slows = _at == _way.Count - 1 || Special(_at + 1) && !Lined(here);
            orders.Move = way * (slows ? Math.Clamp(far / Slow, 0.25f, 1) : 1);
            if (step.Jump && !_jumped) orders.Jump = _jumped = true;
            // Pushing at something and going nowhere, as on the wrong side of a rail after a climb, so hop over it.
            _still = _you.Velocity.Length() < 0.3f ? _still + (float)CourseRun.Tick : 0;
            if (_still > HopAfter)
            {
                orders.Jump = true;
                _still = 0;
            }
            return orders;
        }

        /// <summary>Running the way the coming jump goes already, so there's no need to stop first.</summary>
        private bool Lined(Vector3 here)
        {
            if (_at + 1 >= _way.Count || !_way[_at + 1].Jump) return false;
            Vector3 from = _way[_at].At, to = _way[_at + 1].At;
            var jump = new Vector2(to.X - from.X, to.Z - from.Z);
            var run = new Vector2(_you.Velocity.X, _you.Velocity.Z);
            return Vector2.Dot(jump, run) > 0.94f * jump.Length() * run.Length() && run.LengthSquared() > 1;
        }

        /// <summary>Seconds until they've fallen this far.</summary>
        private static float Falls(float high, float up)
        {
            const float pull = CharacterStats.Gravity * 1.2f;
            return (up + MathF.Sqrt(Math.Max(0, up * up + 2 * pull * high))) / pull;
        }
    }
}
