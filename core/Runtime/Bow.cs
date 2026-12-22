using System.Collections.Generic;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>
    /// The bow pick-up: a few arrows that knock back whoever they hit, with help aiming. The rest of its numbers
    /// are in WeaponCatalog, and WeaponRules does the work.
    /// </summary>
    public static class BowRules
    {
        public const int Arrows = 3;
        public const float Damage = 10f;
        public const float FlightTime = 2f;
        public const float ShootHeight = 0.95f;    // above the feet
        public const float HitRadius = 0.55f;      // generous, since everyone is moving
        public const float RunnerHeight = WeaponRules.RunnerHeight;

        /// <summary>Looks along `direction`, bending towards the runner nearest the middle of the view.</summary>
        public static Shot Fire(ShoveBody shooter, Vector3 direction, IEnumerable<ShoveBody> others, double now)
        {
            var bow = WeaponCatalog.Get("bow");
            return WeaponRules.Fire(shooter, bow, shooter.Position + Vector3.UnitY * bow.ShootHeight + direction, false, others, null, now);
        }

        /// <summary>The first runner hit between two times, or null. Call once per tick for each arrow.</summary>
        public static ShoveHit? FindHit(Shot arrow, IEnumerable<ShoveBody> runners, double before, double now) =>
            WeaponRules.FindHit(arrow, runners, before, now);
    }
}
