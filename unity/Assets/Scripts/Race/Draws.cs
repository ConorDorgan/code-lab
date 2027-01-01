using System;
using System.Linq;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// The bow and the rope spear, which are held back and let go. The longer they're held the harder they go. This is only Unity's: the browser's fire at a
    /// click, and its spear locks on to someone.
    /// </summary>
    public static class DrawRules
    {
        public const string Bow = "bow", Spear = "rope_spear";
        public const float Least = 0.2f; // let go before this much and nothing happens

        // At the least, then all the way back.
        private const float BowSlow = 18, BowFast = 52, BowSoft = 5, BowHard = 16, BowNudge = 5, BowPush = 12;
        private const float SpearSlow = 17, SpearFast = 42;

        private static readonly WeaponDef BowDef = Copy(WeaponCatalog.Get(Bow)), SpearDef = Copy(WeaponCatalog.Get(Spear));

        static DrawRules()
        {
            BowDef.Cooldown = 0.4f; // to put the next arrow on the string
            BowDef.Speed = BowFast;
            BowDef.Range = BowFast * BowRules.FlightTime;
            BowDef.Damage = BowHard;
            BowDef.Force = BowPush;
            SpearDef.Cooldown = 0.5f;
            SpearDef.LockDegrees = 0; // it has to hit them
            SpearDef.Speed = SpearFast;
            SpearDef.Range = SpearFast * 1.1f;
            SpearDef.Gravity = 9;
            SpearDef.HitRadius = 0.6f;
        }

        public static bool Draws(WeaponDef w) => w != null && (w.Id == Bow || w.Id == Spear);
        public static bool IsSpear(WeaponDef w) => w != null && w.Id == Spear;

        /// <summary>Seconds to pull it all the way back.</summary>
        public static float Time(WeaponDef w) => w.Id == Bow ? 0.75f : 0.55f;

        /// <summary>The weapon as it is in Unity, or null if there isn't one called that.</summary>
        public static WeaponDef Find(string id) => id == Bow ? BowDef : id == Spear ? SpearDef : WeaponCatalog.All.FirstOrDefault(w => w.Id == id);

        /// <summary>The same weapon, let go when it was this far back. It flies for as long, so further when it's faster.</summary>
        public static WeaponDef At(WeaponDef w, float drawn)
        {
            float k = Math.Clamp((drawn - Least) / (1 - Least), 0, 1);
            float Mix(float a, float b) => a + (b - a) * k;
            var made = Copy(w);
            made.Speed = w.Id == Bow ? Mix(BowSlow, BowFast) : Mix(SpearSlow, SpearFast);
            made.Range = w.Range * made.Speed / w.Speed;
            if (w.Id != Bow) return made;
            made.Damage = Mix(BowSoft, BowHard);
            made.Force = Mix(BowNudge, BowPush);
            return made;
        }

        /// <summary>What to tell someone who's just picked one up.</summary>
        public static string Words(ItemDef item) =>
            item.Id == Bow ? "Hold to draw it back, and let go to shoot. Three sucker arrows." :
            item.Id == Spear ? "Hold to wind up, and let go to throw. Hit someone and it drags them to you." : item.Description;

        private static WeaponDef Copy(WeaponDef w) => new WeaponDef
        {
            Id = w.Id, Ammo = w.Ammo, Cooldown = w.Cooldown, Damage = w.Damage, Force = w.Force, UpwardShare = w.UpwardShare, HipSpread = w.HipSpread, AimedSpread = w.AimedSpread,
            Range = w.Range, Speed = w.Speed, Gravity = w.Gravity, HitRadius = w.HitRadius, ShootHeight = w.ShootHeight, AssistDegrees = w.AssistDegrees, AssistRange = w.AssistRange,
            LockDegrees = w.LockDegrees, Immunity = w.Immunity, Zoom = w.Zoom, AimSpeed = w.AimSpeed, Scope = w.Scope, Model = w.Model, Projectile = w.Projectile,
            AimClip = w.AimClip, ShootClip = w.ShootClip, ShootSound = w.ShootSound, HitSound = w.HitSound
        };
    }

    /// <summary>The rope on a thrown spear: out behind it as it flies, then hauling whoever it hit to just in front of the thrower.</summary>
    public sealed class SpearRope
    {
        public Racer From;
        /// <summary>Who it's in, or null while it flies.</summary>
        public Racer To { get; internal set; }
        /// <summary>The spear's tip.</summary>
        public Vector3 At { get; internal set; }
        public bool Over { get; internal set; }

        internal Flight Flight;
        internal float Age;     // since it hit them
        internal bool Harmless; // a friend's: their computer does the pulling
    }
}
