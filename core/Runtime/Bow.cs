using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>An arrow in flight. Send this once and every player can draw the whole flight.</summary>
    public struct Arrow
    {
        public string OwnerId;
        public Vector3 Origin, Velocity;
        public double FiredAt;

        public Vector3 PositionAt(double now)
        {
            float t = (float)(now - FiredAt);
            return Origin + Velocity * t - Vector3.UnitY * (BowRules.ArrowGravity * t * t / 2);
        }
    }

    /// <summary>
    /// The bow pick-up: a few arrows that knock back whoever they hit. The host fires and resolves arrows.
    /// The game layer stops an arrow that hits a platform or wall.
    /// </summary>
    public static class BowRules
    {
        public const int Arrows = 3;
        public const double Cooldown = 0.6;
        public const float Speed = 38f;
        public const float ArrowGravity = 9f;
        public const float FlightTime = 2f;
        public const float ShootHeight = 0.95f;    // above the feet
        public const float Damage = 10f;
        public const float Force = 11f;
        public const float UpwardShare = 0.45f;
        public const float HitRadius = 0.55f;      // generous, since everyone is moving
        public const float RunnerHeight = 1.5f;
        public const float AssistDegrees = 8f;     // aims at a runner this close to where you're looking
        public const float AssistRange = 45f;

        /// <summary>Looks along `direction`, bending towards the runner nearest the middle of the view.</summary>
        public static Arrow Fire(ShoveBody shooter, Vector3 direction, IEnumerable<ShoveBody> others, double now)
        {
            var origin = shooter.Position + Vector3.UnitY * ShootHeight;
            direction = Vector3.Normalize(direction);
            float best = (float)Math.Cos(AssistDegrees * Math.PI / 180);
            var aim = direction;
            foreach (var target in others)
            {
                if (target.PlayerId == shooter.PlayerId || now < target.ImmuneUntil) continue;
                var offset = target.Position + Vector3.UnitY * (RunnerHeight / 2) - origin;
                float distance = offset.Length();
                if (distance > AssistRange || distance < 0.5f) continue;
                float closeness = Vector3.Dot(offset / distance, direction);
                if (closeness < best) continue;
                best = closeness;
                float time = distance / Speed;
                aim = Vector3.Normalize(offset + Vector3.UnitY * (ArrowGravity * time * time / 2)); // allow for the drop
            }
            return new Arrow { OwnerId = shooter.PlayerId, Origin = origin, Velocity = aim * Speed, FiredAt = now };
        }

        /// <summary>The first runner hit between two times, or null. Call once per tick for each arrow.</summary>
        public static ShoveHit? FindHit(Arrow arrow, IEnumerable<ShoveBody> runners, double before, double now)
        {
            Vector3 a = arrow.PositionAt(before), b = arrow.PositionAt(now), step = b - a;
            ShoveBody hit = null;
            float first = float.MaxValue;
            foreach (var runner in runners)
            {
                if (runner.PlayerId == arrow.OwnerId || now < runner.ImmuneUntil) continue;
                // Closest the arrow gets to the middle of the runner this tick.
                var middle = runner.Position + Vector3.UnitY * (RunnerHeight / 2);
                float t = step.LengthSquared() < 1e-9f ? 0 : Math.Min(1, Math.Max(0, Vector3.Dot(middle - a, step) / step.LengthSquared()));
                var miss = a + step * t - middle;
                if (Math.Abs(miss.Y) > RunnerHeight / 2 + 0.15f || miss.X * miss.X + miss.Z * miss.Z > HitRadius * HitRadius || t >= first) continue;
                first = t;
                hit = runner;
            }
            if (hit == null) return null;

            hit.ImmuneUntil = now + ShoveRules.ImmunityAfterHit;
            var push = new Vector3(arrow.Velocity.X, 0, arrow.Velocity.Z);
            push = push.LengthSquared() < 1e-6f ? Vector3.Zero : Vector3.Normalize(push);
            float force = Force * (1 - hit.Stats.ShoveResist);
            return new ShoveHit { TargetId = hit.PlayerId, Knockback = push * force + Vector3.UnitY * (force * UpwardShare) };
        }
    }
}
