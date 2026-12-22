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

        private readonly CharacterStats _stats;

        /// <summary>Upgrades can raise this above Max.</summary>
        public float Most => _stats?.MaxHealth ?? Max;
        public float Current { get; private set; }
        public bool IsGone => Current <= 0;
        public float SpeedFactor => 1 - (1 - SlowestSpeed) * (_stats?.HurtSlowdown ?? 1) * (1 - Current / Most);

        private float _sinceHurt;

        public Health(CharacterStats stats = null) { _stats = stats; Reset(); }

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
            if (!IsGone) Current = Math.Min(Most, Current + amount);
        }

        public void Tick(float dt)
        {
            _sinceHurt += dt;
            float rate = _stats?.HealRate ?? 1;
            if (_sinceHurt > RegenDelay / rate) Heal(RegenRate * rate * dt);
        }

        public void Reset()
        {
            Current = Most;
            _sinceHurt = 0;
        }
    }
}
