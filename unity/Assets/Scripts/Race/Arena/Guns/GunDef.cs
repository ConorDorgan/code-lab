using System;
using System.Numerics;

namespace FootRace
{
    public enum GunKind { Pistol, Smg, Rifle, Shotgun, Sniper, Launcher, Heavy, Odd, Melee }
    public enum FireMode { Single, Burst, Automatic, Charge }
    /// <summary>How a reload is drawn and heard.</summary>
    public enum ReloadStyle { Magazine, Shells, Break, Cylinder, Hopper, Shake }

    /// <summary>One gun. Everything that makes it different is a number here.</summary>
    public sealed class GunDef
    {
        public string Id, Name, Blurb;
        public GunKind Kind;

        // Firing
        public FireMode Mode;
        public float Rate = 5;              // shots a second, or bursts for Burst
        public int BurstCount = 3;
        public float BurstRate = 15;        // shots a second within one burst
        public float SpinUp;                // seconds the trigger is held before the first shot
        public float ChargeTime;            // seconds to a full charge
        public float LeastCharge = 0.25f;   // let go before this much and nothing happens

        // Rounds
        public int Magazine = 12;
        public float ReloadTime = 1.5f;     // for all of it, or for each round if ReloadEach
        public bool ReloadEach;             // one at a time, and firing stops it
        public bool Endless;                // never uses rounds up
        public ReloadStyle Reload;

        // Damage
        public float Damage = 20;           // each pellet. Everyone has 100 health.
        public float HeadShare = 1.5f;      // head shots do this many times as much
        public int Pellets = 1;
        public float FallStart = 25, FallEnd = 50, FallShare = 0.6f; // full damage up to here, this share of it from there on
        public float Range = 120;           // metres
        public float Push;                  // metres per second for the whole shot. Below 0 pulls. 5 or more knocks people over.
        public float Lift;                  // the part of it that goes upwards, metres per second
        public float Kickback;              // how hard it pushes whoever fires it, backwards

        // Shots that fly
        public float Speed;                 // metres per second, or 0 to hit instantly
        public float Gravity;               // metres per second squared. Below 0 floats up.
        public float Drag;                  // share of its speed lost each second
        public float Thick;                 // added to the target's size, metres
        public float Life = 4;              // seconds in the air. One with a blast goes off then.
        public int Bounces;
        public float BounceKeep = 0.8f;     // speed kept in a bounce
        public float BounceGain;            // damage added by each bounce, as a share
        public float StickTime;             // seconds it's left stuck in a wall
        public float BlastRadius;           // metres, or 0
        public float SelfShare = 0.4f;      // how much of a blast hurts whoever fired it. The push is always whole.

        // Aim, in degrees
        public float HipSpread = 2;         // standing still
        public float AimSpread;             // with the sights up. Only for guns with many pellets
        public float MoveSpread = 1.5f, AirSpread = 2.5f;           // added at a run, and in the air
        public float Bloom = 0.3f, MostBloom = 2, BloomSettle = 6;   // added by each shot, at most, and lost each second
        /// <summary>Where each shot in a row has thrown the view to: up and to the right. After the last, it goes back and forth over the last `KickLoop`.</summary>
        public Vector2[] Pattern = { new Vector2(0.6f, 0) };
        public int KickLoop = 1;
        public float KickSettle = 9;        // how quickly it comes back: the share a second
        public float AimKick = 0.8f;        // how much of it is left with the sights up

        public float Zoom = 1.3f;
        public float MoveShare = 1;         // running speed with it in hand
        public bool Scope;

        // Drawing and sound
        public string Model;                // in Assets/models/guns
        public string Bolt;                 // the model of what it shoots, or null for a ball
        public string Colour = "#ffc93c";   // of its tracer, flash and blast
        public float BoltSize = 0.1f;       // metres across, for a ball
        public bool TwoHanded = true;
        public bool Shells = true, Flash = true; // empty cases fly out, and it flashes
        public Vector3 Carry = new Vector3(0.15f, -0.2f, 0.54f); // where its grip is in first person: right, up and forwards of the eye
        public float Shove = 1;             // how far a shot throws the gun back in the hands
        public string ShotSound, ReloadSound = "gun_reload", ReadySound; // ReadySound follows a shot: a pump or bolt

        /// <summary>The same thing looking like another model.</summary>
        internal GunDef Drawn(string model)
        {
            var copy = (GunDef)MemberwiseClone();
            copy.Model = model;
            return copy;
        }

        /// <summary>The same gun in the hands of someone with power cards. Only HeldGun has these: everything else goes by the gun in the catalogue.</summary>
        internal GunDef Tuned(Boosts by)
        {
            var copy = (GunDef)MemberwiseClone();
            copy.Rate *= by.Fire;
            copy.BurstRate *= by.Fire;
            copy.SpinUp /= by.Fire;
            copy.ChargeTime /= by.Fire;
            copy.ReloadTime /= by.Reload;
            copy.Magazine = (int)Math.Ceiling(Magazine * by.Rounds - 1e-3f);
            copy.HipSpread *= by.Spread;
            copy.MoveSpread *= by.Spread;
            copy.AirSpread *= by.Spread;
            copy.Bloom *= by.Spread;
            copy.MostBloom *= by.Spread;
            copy.Pattern = Array.ConvertAll(Pattern, p => p * by.Kick);
            return copy;
        }

        /// <summary>Each pellet's damage this far from the barrel.</summary>
        public float DamageAt(float metres)
        {
            float far = FallEnd <= FallStart ? 0 : Math.Clamp((metres - FallStart) / (FallEnd - FallStart), 0, 1);
            return Damage * (1 + (FallShare - 1) * far);
        }

        /// <summary>Seconds to raise or lower the sights. Light guns are quicker.</summary>
        public float RaiseTime => Kind switch
        {
            GunKind.Pistol => 0.15f, GunKind.Smg => 0.16f, GunKind.Shotgun => 0.17f, GunKind.Rifle => 0.2f,
            GunKind.Sniper => Scope ? 0.27f : 0.22f, GunKind.Heavy => 0.27f, GunKind.Launcher => 0.22f, _ => 0.19f
        };

        /// <summary>Bots do well to fight about this far away.</summary>
        public float BestRange => Kind == GunKind.Melee ? 1.5f : Math.Clamp(FallStart * 0.7f, 5, 35);

        /// <summary>What sort of gun it is and how it fires, to read at a glance.</summary>
        public string KindName => Kind switch { GunKind.Smg => "SMG", GunKind.Odd => "Oddity", _ => Kind.ToString() };
        public string FireName => Kind == GunKind.Melee ? "Up close" : Mode switch
        {
            FireMode.Single => "Single shot", FireMode.Burst => $"{BurstCount}-round burst", FireMode.Charge => "Hold to charge", _ => "Automatic"
        };
        public string Sort => $"{KindName}  •  {FireName}";

        /// <summary>Does holding the trigger keep it firing? Others need a press for each shot.</summary>
        public bool Holds => Mode == FireMode.Automatic || Mode == FireMode.Burst;
    }
}
