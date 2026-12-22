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
        public const float HammerAngle = 55f;     // degrees either side of straight down
        public const float HammerPivotHeight = 4f; // this and the next two are multiplied by HammerScale
        public const float HammerLength = 2.9f;
        public const float HammerRadius = 1f;
        public const float HammerDamage = 30f;
        public const float CrumbleReturn = 3f;
        public const float FanSpeed = 3f;         // sideways drift in metres per second
        public const float FanHeight = 2.5f;      // multiplied by FanScale

        private static double Wave(double time, double period, int phase) => Math.Sin(2 * Math.PI * time / period + phase * 1.7);

        /// <summary>Sideways offset of a sliding platform. Wider platforms go further and take longer.</summary>
        public static float SlideOffset(double time, int phase, float width) =>
            (float)(width / 2 * Wave(time, 4 * Math.Sqrt(width / 4), phase));

        /// <summary>Seconds of standing before a crumbling platform falls. Long enough to run across it.</summary>
        public static float CrumbleDelay(float length) => 0.2f + 0.12f * length;

        /// <summary>Size of the fan model.</summary>
        public static float FanScale(float length) => Math.Min(3, Math.Max(1, length / 9));

        /// <summary>Size of the hammer and its frame, so it always sweeps the whole platform.</summary>
        public static float HammerScale(float width) => Math.Max(1, width / 5.5f);

        /// <summary>Hammer angle in radians. Positive swings towards +X. Bigger hammers swing more slowly.</summary>
        public static float HammerSwing(double time, int phase, float width) =>
            (float)(HammerAngle * Math.PI / 180 * Wave(time, 2.6 * Math.Sqrt(HammerScale(width)), phase));

        /// <summary>Centre of the hammer head, relative to the middle of the platform's top.</summary>
        public static Vector3 HammerHead(double time, int phase, float width)
        {
            float a = HammerSwing(time, phase, width), size = HammerScale(width);
            return new Vector3((float)Math.Sin(a) * HammerLength, HammerPivotHeight - (float)Math.Cos(a) * HammerLength, 0) * size;
        }

        /// <summary>Velocity to give a runner hit by the hammer: sideways with the swing, and up.</summary>
        public static Vector3 HammerKnockback(double time, int phase, float width)
        {
            float direction = HammerSwing(time + 0.01, phase, width) >= HammerSwing(time, phase, width) ? 1 : -1;
            float force = 10 * (float)Math.Sqrt(HammerScale(width));
            return new Vector3(direction * force, force * 0.5f, 0);
        }
    }
}
