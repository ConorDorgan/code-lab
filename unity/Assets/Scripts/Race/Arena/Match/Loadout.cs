using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>The two guns someone has picked to come back with, where the game's rules allow it: a main one, and something small for the other hand.</summary>
    public sealed class Loadout : IEquatable<Loadout>
    {
        /// <summary>How many each player keeps.</summary>
        public const int Kept = 3;

        public static readonly IReadOnlyList<GunDef> Mains = GunCatalog.All.Where(g => !IsSmall(g)).ToList(), Sides = GunCatalog.All.Where(IsSmall).ToList();
        /// <summary>What the kept ones are until they're changed.</summary>
        public static readonly IReadOnlyList<Loadout> Usual = new[] { Of("foreman", "peashooter"), Of("pipe_dream", "chatterbox"), Of("woodpecker", "grandad") };

        public readonly GunDef Main, Side;

        private Loadout(GunDef main, GunDef side) => (Main, Side) = (main, side);

        public static bool IsSmall(GunDef gun) => gun.Kind == GunKind.Pistol || gun.Kind == GunKind.Melee;

        /// <summary>Null if they don't go together.</summary>
        public static Loadout Of(GunDef main, GunDef side) => Mains.Contains(main) && Sides.Contains(side) ? new Loadout(main, side) : null;

        private static Loadout Of(string main, string side) => Of(GunCatalog.Get(main), GunCatalog.Get(side));

        public static Loadout Any(Rng rng) => new Loadout(ArenaGuns.Any(Mains, rng), ArenaGuns.Any(Sides, rng));

        /// <summary>The same with this gun in it, wherever it goes.</summary>
        public Loadout With(GunDef gun) => (IsSmall(gun) ? Of(Main, gun) : Of(gun, Side)) ?? this;

        public bool Has(GunDef gun) => Main == gun || Side == gun;

        // ---------- To keep it in a file ----------

        public override string ToString() => $"{Main.Id}+{Side.Id}";

        /// <summary>Null if it can't be read, or has a gun that's no longer in the game.</summary>
        public static Loadout Read(string kept)
        {
            var parts = (kept ?? "").Split('+');
            return parts.Length == 2 ? Of(Mains.FirstOrDefault(g => g.Id == parts[0]), Sides.FirstOrDefault(g => g.Id == parts[1])) : null;
        }

        public bool Equals(Loadout other) => other is { } && other.Main == Main && other.Side == Side;
        public override bool Equals(object other) => Equals(other as Loadout);
        public override int GetHashCode() => (Main, Side).GetHashCode();
    }
}
