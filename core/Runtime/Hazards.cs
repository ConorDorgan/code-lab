using System;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>
    /// Hazard motion as a function of race time, so every player sees the same thing without
    /// sending any positions. Phase is the platform's index in the course.
    /// </summary>
    public static class Hazards
    {
        public const float SlideDistance = 2f;    // metres either side of the middle
        public const float SlidePeriod = 4f;      // seconds
        public const float HammerPeriod = 2.6f;
        public const float HammerAngle = 55f;     // degrees either side of straight down
        public const float HammerPivotHeight = 4f;
        public const float HammerLength = 2.9f;
        public const float HammerRadius = 1f;
        public const float HammerForce = 10f;     // metres per second given to the runner
        public const float CrumbleDelay = 0.6f;   // seconds of standing before it falls
        public const float CrumbleReturn = 3f;
        public const float FanSpeed = 3f;         // sideways drift in metres per second
        public const float FanHeight = 2.5f;

        private static double Wave(double time, double period, int phase) => Math.Sin(2 * Math.PI * time / period + phase * 1.7);

        /// <summary>Sideways offset of a sliding platform.</summary>
        public static float SlideOffset(double time, int phase) => (float)(SlideDistance * Wave(time, SlidePeriod, phase));

        /// <summary>Hammer angle in radians. Positive swings towards +X.</summary>
        public static float HammerSwing(double time, int phase) => (float)(HammerAngle * Math.PI / 180 * Wave(time, HammerPeriod, phase));

        /// <summary>Centre of the hammer head, relative to the middle of the platform's top.</summary>
        public static Vector3 HammerHead(double time, int phase)
        {
            float a = HammerSwing(time, phase);
            return new Vector3((float)Math.Sin(a) * HammerLength, HammerPivotHeight - (float)Math.Cos(a) * HammerLength, 0);
        }

        /// <summary>Velocity to give a runner hit by the hammer: sideways with the swing, and up.</summary>
        public static Vector3 HammerKnockback(double time, int phase)
        {
            float direction = HammerSwing(time + 0.01, phase) >= HammerSwing(time, phase) ? 1 : -1;
            return new Vector3(direction * HammerForce, HammerForce * 0.5f, 0);
        }
    }
}
