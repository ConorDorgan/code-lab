using System;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>The sums behind seeing through someone's eyes: where the eyes are, which way they look, and how wide.</summary>
    public static class Eyes
    {
        public const float Up = 1.4f, SlideDip = 0.6f, CrouchDip = 0.45f; // metres above the feet, and how far a slide and a crouch lower them
        public const float MostPitch = 89 * Rad;
        public const float UsualView = 95, LeastView = 70, MostView = 120; // degrees across, on a 16:9 screen
        public const float Rad = (float)Math.PI / 180;
        private const float Wide = 16f / 9, Room = 0.16f, Near = 0.12f, Chest = 0.6f; // room and near are kept from ceilings and walls, so the picture never cuts into them

        /// <summary>Unity's field of view goes up and down. The setting goes across a 16:9 screen, so wider screens see more, not less.</summary>
        public static float Vertical(float across) => 2 * (float)Math.Atan(Math.Tan(across * Rad / 2) / Wide) / Rad;

        /// <summary>The view through sights that make things this many times bigger.</summary>
        public static float Zoomed(float view, float zoom) => 2 * (float)Math.Atan(Math.Tan(view * Rad / 2) / zoom) / Rad;

        /// <summary>How much slower to turn with that view, so the crosshair crosses the screen just as fast.</summary>
        public static float TurnShare(float view, float zoomed) => (float)(Math.Tan(zoomed * Rad / 2) / Math.Tan(view * Rad / 2));

        /// <summary>yaw 0 is along +z and grows to the right. pitch grows upwards.</summary>
        public static Vector3 Way(float yaw, float pitch)
        {
            float flat = (float)Math.Cos(pitch);
            return new Vector3((float)Math.Sin(yaw) * flat, (float)Math.Sin(pitch), (float)Math.Cos(yaw) * flat);
        }

        /// <summary>The same with recoil on top: degrees up, then to the right.</summary>
        public static Vector3 Way(float yaw, float pitch, Vector2 kick) => Way(yaw + kick.Y * Rad, Math.Clamp(pitch + kick.X * Rad, -MostPitch, MostPitch));

        /// <summary>The yaw and pitch that look along a way.</summary>
        public static (float Yaw, float Pitch) Towards(Vector3 way) => ((float)Math.Atan2(way.X, way.Z), (float)Math.Atan2(way.Y, Math.Sqrt(way.X * way.X + way.Z * way.Z)));

        /// <summary>The shortest way round from one angle to another.</summary>
        public static float Between(float from, float to) => (float)Math.IEEERemainder(to - from, 2 * Math.PI);

        /// <summary>The eyes this far above the feet, or lower under something. Climbing takes the body into a wall for a moment, but never the eyes.</summary>
        public static Vector3 At(CourseRun run, Vector3 feet, float up)
        {
            var from = feet + Vector3.UnitY * Chest;
            float want = up - Chest + Room, clear = run.Cover(from, Vector3.UnitY * want).Share;
            return Out(run, from + Vector3.UnitY * (want * clear - Room));
        }

        private static Vector3 Out(CourseRun run, Vector3 eye)
        {
            foreach (var b in run.Blocks)
            {
                if (b.IsGone || eye.Y >= b.Y || eye.Y <= b.Bottom) continue;
                float x = eye.X - (float)b.X, z = eye.Z - (float)b.Z;
                float inX = (float)b.Width / 2 + Near - Math.Abs(x), inZ = (float)b.Length / 2 + Near - Math.Abs(z);
                if (inX <= 0 || inZ <= 0) continue;
                if (inX < inZ) eye.X += x < 0 ? -inX : inX;
                else eye.Z += z < 0 ? -inZ : inZ;
            }
            return eye;
        }
    }

    /// <summary>
    /// What makes the player's own view feel like a head on a body: it dips in slides and heavy landings, glides over steps, bobs a little and leans.
    /// Call Follow every frame, where the runner is drawn. It changes nothing in the match but where shots start, so they still go to the crosshair.
    /// </summary>
    public sealed class Head
    {
        private const float DipRate = 13, StepRate = 13, MostStep = 0.35f, LeanRate = 9;
        private const float Bob = 0.007f, Strides = 1.25f;                  // metres, and radians for each metre run. The gun in view does most of the moving.
        private const float DipFrom = 9, DipShare = 0.075f, MostDip = 1.7f; // landings slower than this don't show
        private const float Stiff = 190, Damp = 20;
        private const float Strafe = 1.1f, Wall = 6, Slide = 1.6f;          // degrees
        private const float Step = 1 / 120f;

        /// <summary>No bob, lean or landing dip, for anyone they make ill.</summary>
        public bool Calm;
        /// <summary>Degrees the view leans to the right.</summary>
        public float Lean { get; private set; }
        /// <summary>How far above the feet the eyes are.</summary>
        public float Up { get; private set; } = Eyes.Up;

        /// <summary>Where they are in their run, in radians: two steps to a whole turn. And how much of a run it is, from 0 when still or off the ground.</summary>
        public float Stride => _stride;
        public float Running => _bob;
        /// <summary>How many steps they've taken: one each time the view is at its lowest.</summary>
        public int Steps { get; private set; }

        private float _low, _step, _dip, _dipping, _stride, _falling, _was, _bob;
        private bool _stood;

        public void Follow(RunnerBody body, Vector3 drawn, float yaw, float dt, bool cut)
        {
            bool stands = body.Standing != null;
            if (cut) { _low = _step = _dip = _dipping = _bob = Lean = _falling = 0; _was = drawn.Y; _stood = stands; }
            var v = body.Velocity;
            float speed = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z), run = Math.Min(1.3f, speed / 8);
            bool slides = body.Motor.IsSliding || body.Motor.State == RunnerState.Sliding;

            _low += ((slides ? Eyes.SlideDip : body.Motor.IsCrouching ? Eyes.CrouchDip : 0) - _low) * Ease(DipRate, dt);
            // Steps move the feet at once, so the eyes start from where they were and catch up.
            if (stands && _stood) _step = Math.Clamp(_step - (drawn.Y - _was), -MostStep, MostStep);
            _step -= _step * Ease(StepRate, dt);
            _was = drawn.Y;

            if (!stands) _falling = Math.Max(0, -v.Y);
            else
            {
                if (!_stood && _falling > DipFrom && !slides) _dipping = -Math.Min(MostDip, (_falling - DipFrom) * DipShare + 0.5f);
                _falling = 0;
            }
            _stood = stands;
            for (float left = Math.Min(dt, 0.1f); left > 0; left -= Step)
            {
                float t = Math.Min(left, Step);
                _dipping += (-Stiff * _dip - Damp * _dipping) * t;
                _dip += _dipping * t;
            }

            float on = _stride + speed * Strides * dt;
            if (stands && !slides && speed > 0.7f && Math.Floor(on / Math.PI - 0.75) > Math.Floor(_stride / Math.PI - 0.75)) Steps++;
            _stride = on % (2 * (float)Math.PI);
            _bob += ((stands && !slides ? run : 0) - _bob) * Ease(10, dt);
            float side = v.X * (float)Math.Cos(yaw) - v.Z * (float)Math.Sin(yaw), lean = side / 8 * Strafe + (slides ? Slide : 0);
            if (body.Motor.State == RunnerState.WallRunning)
            {
                var wall = body.Motor.WallNormal; // away from it
                lean = Math.Sign(wall.X * (float)Math.Cos(yaw) - wall.Y * (float)Math.Sin(yaw)) * Wall;
            }
            Lean += ((Calm ? 0 : lean) - Lean) * Ease(LeanRate, dt);
            Up = Eyes.Up - _low + _step + (Calm ? 0 : _dip + Bob * _bob * (float)Math.Sin(_stride * 2));
        }

        private static float Ease(float rate, float dt) => 1 - (float)Math.Exp(-rate * dt);
    }
}
