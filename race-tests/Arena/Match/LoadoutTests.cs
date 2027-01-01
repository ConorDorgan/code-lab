using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>The guns people pick for themselves, which modes let them bring them, and the numbers they choose by.</summary>
    public class LoadoutTests
    {
        private static readonly Loadout Mine = Loadout.Of(GunCatalog.Get("long_goodbye"), GunCatalog.Get("grandad"));

        private static ArenaGame Game(string mode, bool allowed = true, int rounds = 3) =>
            new ArenaGame(new ArenaSetup { Mode = mode, Map = "toy_box", Bots = 4, Rounds = rounds, Loadouts = allowed }, 7) { Yours = Mine };

        private static void Has(Loadout guns, Fighter f) => Assert.Equal(new[] { guns.Main, guns.Side }, f.Guns.Select(g => g.Gun));

        [Fact]
        public void Every_gun_fits_in_one_place_and_only_there()
        {
            Assert.Equal(GunCatalog.All.Count, Loadout.Mains.Count + Loadout.Sides.Count);
            Assert.Empty(Loadout.Mains.Intersect(Loadout.Sides));
            foreach (var gun in GunCatalog.All)
            {
                var with = Mine.With(gun);
                Assert.True(with.Has(gun));
                Assert.Equal(Loadout.IsSmall(gun) ? Mine.Main : Mine.Side, Loadout.IsSmall(gun) ? with.Main : with.Side);
            }
            Assert.Null(Loadout.Of(Mine.Side, Mine.Main));
            Assert.Null(Loadout.Of(Mine.Main, null));
            Assert.Null(Loadout.Of(Mine.Main, GunCatalog.Smacker));
            Assert.Equal(Mine, Mine.With(GunCatalog.Smacker));
        }

        [Fact]
        public void It_can_be_kept_and_rubbish_is_refused()
        {
            Assert.Equal(Loadout.Kept, Loadout.Usual.Distinct().Count());
            foreach (var one in Loadout.Usual.Append(Mine)) Assert.Equal(one, Loadout.Read(one.ToString()));
            foreach (var bad in new[] { null, "", "foreman", "foreman+gone", "peashooter+foreman", "a+b+c" }) Assert.Null(Loadout.Read(bad));
        }

        [Theory, InlineData("free_for_all"), InlineData("teams"), InlineData("hill")]
        public void Everyone_brings_their_own_if_its_allowed(string mode)
        {
            var arena = Game(mode).Next(new Show());
            Has(Mine, arena.You);
            foreach (var bot in arena.Fighters.Where(f => f != arena.You))
            {
                Assert.Equal(2, bot.Guns.Count);
                Assert.NotNull(Loadout.Of(bot.Guns[0].Gun, bot.Guns[1].Gun));
            }
            Assert.False(Game(mode, false).Next(new Show()).Rules.Brings);
        }

        [Fact]
        public void Without_it_things_are_as_they_were()
        {
            Assert.Equal(ArenaGuns.Sidearm(), Assert.Single(Game("free_for_all", false).Next(new Show()).You.Guns).Gun);
        }

        [Fact]
        public void Modes_about_their_own_guns_dont_allow_it()
        {
            foreach (var mode in ArenaModes.All.Where(m => !m.MayBring))
            {
                var arena = Game(mode.Id).Next(new Show());
                Assert.False(arena.Rules.Brings, mode.Id);
            }
            Assert.Equal(new[] { "free_for_all", "hill", "teams" }, ArenaModes.All.Where(m => m.MayBring).Select(m => m.Id).OrderBy(i => i));
        }

        [Fact]
        public void Another_one_comes_with_the_next_life()
        {
            var arena = Game("teams").Next(new Show());
            foreach (var f in arena.Fighters) f.Bot = null;
            MatchTests.Run(arena, Arena.CountIn + 0.1);
            arena.Swap(Loadout.Usual[1]);
            Has(Mine, arena.You);
            MatchTests.Hit(arena, arena.Fighters[1], arena.You);
            Assert.False(arena.You.IsAlive);
            MatchTests.Run(arena, Arena.OutTime + 0.2);
            Assert.True(arena.You.IsAlive);
            Has(Loadout.Usual[1], arena.You);
        }

        [Fact]
        public void A_party_never_has_the_same_mode_twice_running()
        {
            var game = Game(ArenaSetup.Party, true, 10);
            string last = null;
            var brought = new HashSet<string>();
            for (int i = 0; i < 40; i++)
            {
                var rules = game.Next(new Show()).Rules;
                Assert.NotEqual(last, rules.Id);
                last = rules.Id;
                if (rules.Brings) brought.Add(last);
            }
            Assert.Equal(3, brought.Count);
        }

        // ---------- The numbers ----------

        [Fact]
        public void The_time_to_beat_someone_is_right()
        {
            void Is(string id, int hits, double time)
            {
                var s = new GunStats(GunCatalog.Get(id));
                Assert.Equal(hits, s.Hits);
                Assert.Equal(time, s.Time, 2);
            }
            Is("foreman", 7, 6 / 9.5);           // 16 each
            Is("hopscotch", 6, 1 / 2.2 + 2 / 16.0); // two bursts of three
            Is("long_goodbye", 2, 1 / 0.8);
            Is("terrible_twins", 1, 0);          // both barrels' worth in one
            Is("bank_shot", 4, 3 / 3.2);
        }

        [Fact]
        public void Every_gun_has_numbers_that_can_be_shown()
        {
            foreach (var gun in GunCatalog.All)
            {
                var s = new GunStats(gun);
                foreach (float bar in new[] { s.DamageBar, s.RateBar, s.RangeBar, s.Hip, s.Control, s.SpeedBar }) Assert.InRange(bar, 0, 1);
                Assert.True(s.Hits > 0 && s.Time < 8 && float.IsFinite(s.Time), $"{gun.Id}: {s.Hits} hits in {s.Time}");
                Assert.True(s.Rate > 0 && s.Range > 0, gun.Id);
            }
        }
    }
}
