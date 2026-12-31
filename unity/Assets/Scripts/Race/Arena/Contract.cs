using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;

// What the three halves of the arena agree on: guns, maps and matches. See docs/ARENA.md.
namespace FootRace
{
    /// <summary>What the player or a bot does with their gun this tick.</summary>
    public struct Trigger
    {
        public bool Pressed;  // went down this tick
        public bool Held;
        public bool Reload;   // pressed this tick
        public bool Smack;    // likewise: hit whoever is close
        public bool Aimed;    // sights up enough for an accurate shot
        public bool InAir, Low; // low is crouching
        public float Pace;      // 0 standing still, 1 at a run
    }

    /// <summary>Someone a shot can hurt.</summary>
    public interface IGunTarget
    {
        string Id { get; }
        /// <summary>At their feet.</summary>
        Vector3 Position { get; }
        /// <summary>Metres from their feet to the top of their head: less when they're down low.</summary>
        float Tall { get; }
        Vector3 Velocity { get; }
        /// <summary>Not to be hit: out, or only just back.</summary>
        bool Safe { get; }
    }

    /// <summary>One hit, before the match has decided what comes of it.</summary>
    public struct GunHit
    {
        public string Shooter, Target;
        public GunDef Gun;
        public float Damage;  // with falloff, head shots and blast distance already counted
        public Vector3 Push;  // metres per second
        public Vector3 At, From;
        public bool Head, Blast;
    }

    /// <summary>What shots need from the match they're fired in. The match has it; tests can have a small one of their own.</summary>
    public interface IGunWorld
    {
        double Time { get; }
        Rng Rng { get; }
        Show Show { get; }
        IReadOnlyList<IGunTarget> Targets { get; }
        /// <summary>How far along a step something solid is, 1 for none, and the way that surface faces.</summary>
        (float Share, Vector3 Normal) Cover(Vector3 from, Vector3 step);
        /// <summary>The match takes the health, counts the score and so on. Teams, too: it's told about every hit.</summary>
        void Hit(GunHit hit);
        /// <summary>Quieter further off, as Race.SoundAt.</summary>
        void SoundAt(string name, Vector3 where, double range, float intensity = 1);
    }
}
