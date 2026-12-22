using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>Umbrella: holding jump while falling slows the fall. RunnerMotor does the rest.</summary>
    public static class GlideRules
    {
        public const float FallSpeed = 3f;
        public const float Brake = 70f;         // how fast a quick fall slows down to that
    }

    /// <summary>Trampoline Butt: landing hard bounces the runner and throws anyone close by. A dive lands flat instead.</summary>
    public static class SpringRules
    {
        public const float MinFallSpeed = 12f;  // about a 3 metre drop, so ordinary jumps don't bounce
        public const float BounceShare = 0.75f;
        public const float MaxBounce = 16f;     // about 5 metres up
        public const float LaunchRadius = 4f;
        public const float LaunchHeight = 2f;
        public const float LaunchUp = 11f;
        public const float LaunchOut = 5f;

        public static float BounceSpeed(float fallSpeed) => Math.Min(MaxBounce, fallSpeed * BounceShare);

        /// <summary>Everyone thrown by a bounce. Run this on the host only.</summary>
        public static List<ShoveHit> Launch(ShoveBody bouncer, IEnumerable<ShoveBody> others, double now)
        {
            var hits = new List<ShoveHit>();
            foreach (var target in others)
            {
                var offset = target.Position - bouncer.Position;
                if (target.PlayerId == bouncer.PlayerId || now < target.ImmuneUntil || Math.Abs(offset.Y) > LaunchHeight) continue;
                offset.Y = 0;
                float distance = offset.Length();
                if (distance > LaunchRadius || !target.Effects.TakeHit()) continue;
                var away = distance < 1e-3f ? bouncer.Facing : offset / distance;
                float share = 1 - target.Stats.ShoveResist;
                hits.Add(new ShoveHit { TargetId = target.PlayerId, Knockback = new Vector3(away.X * LaunchOut, LaunchUp, away.Z * LaunchOut) * share });
                target.ImmuneUntil = now + ShoveRules.ImmunityAfterHit;
            }
            return hits;
        }
    }

    /// <summary>Grappling Hook: reels the runner in to the edge of a platform ahead.</summary>
    public static class GrappleRules
    {
        public const float Range = 22f;
        public const float MinRange = 4f;
        public const float MaxRise = 9f;
        public const float MaxDrop = 5f;
        public const float PullSpeed = 24f;
        public const float MaxTime = 1.2f;
        public const float Hop = 4f;            // upwards, when letting go
        public const float Cooldown = 10f;
        public const float Short = 0.6f;        // stops this far before the edge, so the platform isn't in the way
        public const float Above = 0.1f;
        private static readonly int[] Degrees = { 0, 4, -4, 8, -8, 12, -12 };

        /// <summary>
        /// Where to pull to: the near edge of the furthest platform in reach, the closest to straight ahead that
        /// there is. isClear says whether nothing is in the way between two points. Null if there's nothing to hook.
        /// </summary>
        public static (int Platform, Vector3 Point)? FindLedge(Vector3 feet, Vector3 look, IReadOnlyList<PlacedPlatform> platforms,
            Func<Vector3, Vector3, bool> isClear)
        {
            double ahead = Math.Atan2(look.X, look.Z);
            var chest = new Vector3(0, 0.9f, 0);
            foreach (int turn in Degrees)
            {
                float x = (float)Math.Sin(ahead + turn * Math.PI / 180), z = (float)Math.Cos(ahead + turn * Math.PI / 180);
                (int, Vector3)? best = null;
                float furthest = 0;
                for (int i = 0; i < platforms.Count; i++)
                {
                    var p = platforms[i];
                    float rise = p.Top.Y - feet.Y;
                    if (p.Kind == PlatformKind.Wall || rise > MaxRise || rise < -MaxDrop) continue;
                    float edge = Enter(p, feet, x, z);
                    if (edge < MinRange || edge > Range || edge < furthest) continue;
                    var point = new Vector3(feet.X + x * (edge - Short), p.Top.Y + Above, feet.Z + z * (edge - Short));
                    if (!isClear(feet + chest, point + chest)) continue;
                    furthest = edge;
                    best = (i, point);
                }
                if (best != null) return best;
            }
            return null;
        }

        /// <summary>How far along a level line from `from` the platform starts, or -1 if it misses or starts inside.</summary>
        private static float Enter(PlacedPlatform p, Vector3 from, float x, float z)
        {
            float near = float.MinValue, far = float.MaxValue;
            foreach (var (way, offset, half) in new[] { (x, p.Top.X - from.X, p.Width / 2), (z, p.Top.Z - from.Z, p.Length / 2) })
            {
                if (Math.Abs(way) < 1e-6f) { if (Math.Abs(offset) > half) return -1; continue; }
                float a = (offset - half) / way, b = (offset + half) / way;
                near = Math.Max(near, Math.Min(a, b));
                far = Math.Min(far, Math.Max(a, b));
            }
            return near <= far && near > 0 ? near : -1;
        }
    }
}
