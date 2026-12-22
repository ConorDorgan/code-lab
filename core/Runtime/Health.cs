using System;

namespace FootRace.Core
{
    /// <summary>
    /// A runner's health, kept by the host. The lower it gets the slower they run. When it's gone they
    /// respawn at the last checkpoint. Every respawn, falls included, gives full health.
    /// </summary>
    public sealed class Health
    {
        public const float Max = 100f;
        public const float SlowestSpeed = 0.65f;    // share of normal speed with almost no health left
        public const float RegenDelay = 6f;         // seconds without being hurt before it comes back
        public const float RegenRate = 5f;          // per second, so nobody gets stuck too slow for a jump

        public float Current { get; private set; } = Max;
        public bool IsGone => Current <= 0;
        public float SpeedFactor => SlowestSpeed + (1 - SlowestSpeed) * Current / Max;

        private float _sinceHurt;

        /// <summary>Returns true if this used up the last of it.</summary>
        public bool Hurt(float amount)
        {
            if (IsGone || amount <= 0) return false;
            Current = Math.Max(0, Current - amount);
            _sinceHurt = 0;
            return IsGone;
        }

        public void Heal(float amount)
        {
            if (!IsGone) Current = Math.Min(Max, Current + amount);
        }

        public void Tick(float dt)
        {
            _sinceHurt += dt;
            if (_sinceHurt > RegenDelay) Heal(RegenRate * dt);
        }

        public void Reset()
        {
            Current = Max;
            _sinceHurt = 0;
        }
    }
}
