using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>A runner as seen by the host when it resolves a shove.</summary>
    public sealed class ShoveBody
    {
        public string PlayerId;
        public Vector3 Position;
        public Vector3 Facing = Vector3.UnitZ;
        public CharacterStats Stats;
        public double ReadyAt;
        public double ImmuneUntil;
        public double SteadyUntil; // quick weapons hurt but don't push until then
        public bool Grounded = true;
        public RunnerEffects Effects = new RunnerEffects();
    }

    public struct ShoveHit
    {
        public string TargetId;
        public Vector3 Knockback;
        public float Damage;
        public bool Blocked;    // their shield took it, so nothing happens to them
        public float? Stun;     // seconds without steering, or null for the usual
    }

    /// <summary>Decides who a shove hits. Run this on the host only.</summary>
    public static class ShoveRules
    {
        public const double ImmunityAfterHit = 1.5;
        public const double ImmunityAfterRespawn = 2.0;
        public const float Damage = 5f;
        public const float HalfAngleDegrees = 60f;
        public const float MaxHeightDifference = 1.5f;
        public const float UpwardShare = 0.45f;

        /// <summary>Returns null if the shove is still recharging, otherwise the list of hits (may be empty). Shields are popped, not listed.</summary>
        public static List<ShoveHit> TryShove(ShoveBody attacker, IEnumerable<ShoveBody> others, double now)
        {
            if (now < attacker.ReadyAt) return null;
            attacker.ReadyAt = now + attacker.Stats.ShoveCooldown;

            bool fullCircle = (attacker.Stats.Abilities & Ability.FullCircleShove) != 0;
            float minDot = (float)Math.Cos(HalfAngleDegrees * Math.PI / 180);
            var facing = Flat(attacker.Facing, Vector3.UnitZ);
            var hits = new List<ShoveHit>();

            foreach (var target in others)
            {
                if (target.PlayerId == attacker.PlayerId || now < target.ImmuneUntil) continue;
                var offset = target.Position - attacker.Position;
                if (Math.Abs(offset.Y) > MaxHeightDifference) continue;
                offset.Y = 0;
                if (offset.Length() > attacker.Stats.ShoveRange) continue;

                var direction = Flat(offset, facing);
                if (!fullCircle && Vector3.Dot(direction, facing) < minDot) continue;

                if (!target.Effects.TakeHit()) continue;

                float force = attacker.Stats.ShoveForce * (1 - target.Stats.ShoveResist);
                hits.Add(new ShoveHit
                {
                    TargetId = target.PlayerId,
                    Knockback = direction * force + Vector3.UnitY * (force * UpwardShare),
                    Damage = Damage
                });
                target.ImmuneUntil = now + ImmunityAfterHit;
            }
            return hits;
        }

        public static void OnRespawn(ShoveBody body, double now)
        {
            body.ImmuneUntil = Math.Max(body.ImmuneUntil, now + ImmunityAfterRespawn);
        }

        private static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.Y = 0;
            return v.LengthSquared() < 1e-6f ? fallback : Vector3.Normalize(v);
        }
    }
}
