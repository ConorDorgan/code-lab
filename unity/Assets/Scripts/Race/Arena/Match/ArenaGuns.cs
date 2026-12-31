using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>Which guns a mode hands out. They're chosen by what they are, never by name, so new ones join in by themselves.</summary>
    public static class ArenaGuns
    {
        private static IReadOnlyList<GunDef> All => GunCatalog.All;

        /// <summary>Gun Game's order. The only place that reads it.</summary>
        public static IReadOnlyList<GunDef> Ladder() => GunCatalog.Ladder.Select(GunCatalog.Get).ToList();

        /// <summary>Every gun of these kinds, or every gun if there are none.</summary>
        public static IReadOnlyList<GunDef> Of(params GunKind[] kinds) => Where(g => kinds.Contains(g.Kind));

        public static IReadOnlyList<GunDef> Where(Func<GunDef, bool> suits)
        {
            var some = All.Where(suits).ToList();
            return some.Count > 0 ? some : All;
        }

        /// <summary>The usual thing to have in the other hand: a pistol that fires a shot for each press.</summary>
        public static GunDef Sidearm() => Of(GunKind.Pistol).OrderBy(g => g.Mode != FireMode.Single || g.Speed > 0).ThenByDescending(g => g.Magazine).First();

        /// <summary>One big shot, for One in the Chamber: the pistol that hits hardest at once.</summary>
        public static GunDef OneShot() => Of(GunKind.Pistol).OrderBy(g => g.Mode != FireMode.Single || g.Speed > 0).ThenByDescending(g => g.Damage * g.Pellets).First();

        /// <summary>Something to hit people with, or null.</summary>
        public static GunDef Club() => All.FirstOrDefault(g => g.Kind == GunKind.Melee);

        public static GunDef Any(IReadOnlyList<GunDef> guns, Rng rng, GunDef but = null)
        {
            var gun = guns[rng.NextInt(guns.Count)];
            return gun == but && guns.Count > 1 ? guns[(IndexOf(guns, gun) + 1 + rng.NextInt(guns.Count - 1)) % guns.Count] : gun;
        }

        private static int IndexOf(IReadOnlyList<GunDef> guns, GunDef gun)
        {
            for (int i = 0; i < guns.Count; i++) if (guns[i] == gun) return i;
            return 0;
        }

    }
}
