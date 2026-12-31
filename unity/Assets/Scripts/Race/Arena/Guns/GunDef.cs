using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FootRace
{
    public enum GunKind { Pistol, Smg, Rifle, Shotgun, Sniper, Launcher, Heavy, Odd, Melee }
    public enum FireMode { Single, Burst, Automatic, Charge }

    /// <summary>One gun. Everything that makes it different is a number here.</summary>
    public sealed class GunDef
    {
        public string Id, Name, Blurb;
        public GunKind Kind;
        public FireMode Mode;
        public float Rate = 5;              // shots a second
        public int Magazine = 12;
        public float ReloadTime = 1.5f;
        public float Damage = 20;           // each pellet. Everyone has 100 health.
        public float HeadShare = 1.5f;      // head shots do this many times as much
        public int Pellets = 1;
        public float Speed;                 // metres per second, or 0 to hit instantly
        public float BlastRadius;           // metres, or 0
        public float Zoom = 1.3f;
        public float MoveShare = 1;         // running speed with it in hand
        public bool Scope;
        public string Model;                // in Assets/models/guns
    }

    /// <summary>Every gun in the arena.</summary>
    public static class GunCatalog
    {
        public static readonly IReadOnlyList<GunDef> All = new[]
        {
            new GunDef { Id = "popper", Name = "Popper", Blurb = "A placeholder.", Kind = GunKind.Pistol, Model = "popper" },
        };

        public static GunDef Get(string id) => All.First(g => g.Id == id);
    }

    /// <summary>A gun in someone's hands: rounds left, reloading, how far the recoil has thrown it, and when it can fire again.</summary>
    public sealed class HeldGun
    {
        public readonly GunDef Gun;
        public int Rounds { get; private set; }
        /// <summary>0 when not reloading, then up to 1.</summary>
        public float Reloading { get; private set; }
        /// <summary>How far charged, 0 to 1.</summary>
        public float Charge { get; private set; }
        /// <summary>Goes up by one at each shot, so it can be drawn.</summary>
        public int Shots { get; private set; }
        /// <summary>Degrees the view is thrown off, up and to the right. It settles by itself, so it's added to where the player looks and never written into it.</summary>
        public Vector2 Kick { get; private set; }
        /// <summary>Degrees either side of the aim right now, for the crosshair.</summary>
        public float Spread { get; private set; }

        public HeldGun(GunDef gun) { Gun = gun; Rounds = gun.Magazine; }

        /// <summary>Once a tick. Returns how many times it fires in this one.</summary>
        public int Step(Trigger trigger, double now) => 0;

        /// <summary>Full again, for modes that hand out bullets.</summary>
        public void Refill() => Rounds = Gun.Magazine;
        /// <summary>Exactly this many rounds and no reloading: One in the Chamber.</summary>
        public void Load(int rounds) => Rounds = rounds;
        public bool NoReload;
    }

    /// <summary>A rocket, bolt, disc or other slow shot in the air.</summary>
    public sealed class Bolt
    {
        public GunDef Gun;
        public string Owner;
        public Vector3 At, Way;
        public int Id;
        public bool Over;
    }

    /// <summary>Every shot in the arena, whoever fired it: what it hits, what bounces and what blows up.</summary>
    public sealed class Bullets
    {
        public readonly List<Bolt> Flying = new List<Bolt>();
        public Bullets(IGunWorld world) { }
        /// <summary>Fires once: every pellet, with its own spread. `way` already has the recoil in it. `yours` is the player on this computer.</summary>
        public void Fire(string owner, HeldGun gun, Vector3 eye, Vector3 way, Vector3 barrel, bool yours) { }
        public void Step() { }
        public void Clear() => Flying.Clear();
    }
}
