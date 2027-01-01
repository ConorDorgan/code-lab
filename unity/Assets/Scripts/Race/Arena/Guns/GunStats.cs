using System;

namespace FootRace
{
    /// <summary>What a gun's numbers come to for whoever is choosing one. Each bar is 0 to 1, and longer is always better.</summary>
    public sealed class GunStats
    {
        private const float MostDamage = 100, MostRate = 20, MostRange = 60, WorstSpread = 8, WorstKick = 11, Slowest = 0.7f, Quickest = 1.1f, Everyone = 100; // everyone's health

        /// <summary>A whole shot up close, every pellet of it.</summary>
        public readonly float Damage;
        /// <summary>Shots a second.</summary>
        public readonly float Rate;
        /// <summary>Metres before it starts to do less, or that it gets at all.</summary>
        public readonly float Range;
        /// <summary>Hitting what's in the middle without the sights, and how little it climbs with them.</summary>
        public readonly float Hip, Control;
        /// <summary>Running speed, as a share of the usual.</summary>
        public readonly float Speed;
        /// <summary>Seconds for all of it.</summary>
        public readonly float Reload;
        /// <summary>Hits it takes to beat someone up close, without any to the head, and the seconds from the first to the last.</summary>
        public readonly int Hits;
        public readonly float Time;

        public GunStats(GunDef gun)
        {
            bool burst = gun.Mode == FireMode.Burst, charge = gun.Mode == FireMode.Charge;
            Damage = gun.Damage * gun.Pellets;
            Rate = burst ? gun.Rate * gun.BurstCount : charge ? 1 / (gun.ChargeTime + 1 / gun.Rate) : gun.Rate;
            Range = Math.Min(gun.Range, gun.Speed > 0 ? Math.Min(gun.FallStart, gun.Speed * gun.Life) : gun.FallStart);
            Hip = Share(1 - gun.HipSpread / WorstSpread);
            float kick = 0;
            foreach (var at in gun.Pattern) kick = Math.Max(kick, at.Length());
            Control = Share(1 - kick * gun.AimKick / WorstKick);
            Speed = gun.MoveShare;
            Reload = gun.Endless ? 0 : gun.ReloadEach ? gun.ReloadTime * gun.Magazine : gun.ReloadTime;

            Hits = Damage > 0 ? (int)Math.Ceiling(Everyone / Damage - 1e-4f) : 0;
            int after = Math.Max(0, Hits - 1);
            Time = burst ? after / gun.BurstCount / gun.Rate + after % gun.BurstCount / gun.BurstRate : after / Rate;
            if (!gun.Endless) Time += after / gun.Magazine * (gun.ReloadEach ? gun.ReloadTime : Reload);
        }

        public float DamageBar => Share(Damage / MostDamage);
        public float RateBar => Share(Rate / MostRate);
        public float RangeBar => Share(Range / MostRange);
        public float SpeedBar => Share((Speed - Slowest) / (Quickest - Slowest));

        private static float Share(float n) => Math.Clamp(n, 0, 1);
    }
}
