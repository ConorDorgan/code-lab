using System;
using System.Numerics;

namespace FootRace
{
    /// <summary>
    /// How long a knock takes someone off their feet, and how they tumble. Where they are is only ever a position and a velocity,
    /// so it's cheap to send. The limbs flopping about are drawn on each computer by Ragdoll and change nothing.
    /// </summary>
    public static class LimpRules
    {
        public const float LeastKnock = 5;      // metres a second. Less than this, like a pistol shot, only makes them stagger
        public const float Shortest = 0.65f, Longest = 1.5f; // seconds, for one hit
        public const float MostAtOnce = 1.9f;   // seconds, however many hits
        public const float MostFalling = 1;     // nobody gets up in mid-air, but after this much longer they catch themselves
        public const double SteadyTime = 1.5;   // seconds after getting up in which a hit only makes them stagger
        public const float SteadyShare = 0.5f;  // and how much of the push they feel
        public const float Drag = 16;           // sliding along the ground, metres a second squared
        public const float Bounce = 0.32f, BounceKept = 0.72f, LeastBounce = 5; // off the ground
        public const float WallBounce = 0.4f;
        public const float Struggle = 0.12f, StruggleAfter = 0.5f; // each press of jump on the ground gets them up this much sooner

        public static float TimeFor(Vector3 knock, float? stun) => Math.Clamp(Math.Max(0.45f + 0.05f * knock.Length(), stun ?? 0), Shortest, Longest);

        /// <summary>The speed after hitting the ground at this one.</summary>
        public static Vector3 OffGround(Vector3 v) => v.Y > -LeastBounce ? new Vector3(v.X, 0, v.Z) : new Vector3(v.X * BounceKept, -v.Y * Bounce, v.Z * BounceKept);
    }
}
