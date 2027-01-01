using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    /// <summary>Power-Up Showdown: what the cards do, the vote, the two ways to win a round, and who's offered what after it.</summary>
    public class ShowdownTests
    {
        private readonly ITestOutputHelper _out;
        public ShowdownTests(ITestOutputHelper output) => _out = output;

        private static readonly GunDef Rifle = GunCatalog.Get("foreman");

        /// <summary>You and three others standing still on a flat floor, with these cards in your hand.</summary>
        private static Arena Begun(ShowdownKind kind, string[] yours = null, string[] theirs = null, int people = 4)
        {
            UpgradeDef[] Cards(string[] ids) => ids?.Select(id => ArenaPowers.All.First(u => u.Id == id)).ToArray();
            var parts = Enumerable.Range(0, people).Select(i => new Part { Id = "p" + i, Name = "P" + i, Colour = i, IsYou = i == 0, IsBot = i > 0, Powers = Cards(i == 0 ? yours : theirs) }).ToList();
            var arena = new Arena(MatchTests.Flat(), ArenaModes.Showdown(kind), parts, 1, new Show(), 5);
            foreach (var f in arena.Fighters) f.Bot = null;
            ((Showdown)arena.Mode).Choose(Rifle);
            MatchTests.Run(arena, Arena.CountIn + 0.1);
            foreach (var f in arena.Fighters) f.SafeUntil = 0;
            return arena;
        }

        private static void Hit(Arena arena, int by, int who, float damage = 500, GunDef gun = null, bool head = false) => MatchTests.Hit(arena, arena.Fighters[by], arena.Fighters[who], damage, gun, head);

        // ---------- The cards ----------

        [Fact]
        public void Every_card_has_its_own_id_and_does_something()
        {
            Assert.Equal(ArenaPowers.All.Count, ArenaPowers.All.Select(u => u.Id).Distinct().Count());
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity))) Assert.True(ArenaPowers.All.Count(u => u.Rarity == rarity) >= 3, $"{rarity} needs three to offer");
            string Say(object o) => string.Join(" ", o.GetType().GetFields().Where(f => !f.IsStatic).Select(f => f.GetValue(o)));
            string plain = Say(Boosts.None), body = System.Text.Json.JsonSerializer.Serialize(CharacterStats.From(Array.Empty<UpgradeDef>()));
            foreach (var card in ArenaPowers.All)
                Assert.True(Say(Boosts.From(new[] { card })) != plain || System.Text.Json.JsonSerializer.Serialize(CharacterStats.From(new[] { card })) != body, card.Id);
        }

        /// <summary>How many shots in ten seconds with the trigger held, reloads and all.</summary>
        private static (int Shots, int Until) Fired(GunDef gun, params string[] cards)
        {
            var held = new HeldGun(gun, Boosts.From(cards.Select(id => ArenaPowers.All.First(u => u.Id == id)).ToArray()));
            int shots = 0, until = 0;
            for (int i = 0; i < 600; i++)
            {
                shots += held.Step(new Trigger { Pressed = i % 2 == 0, Held = gun.Mode != FireMode.Charge || i % 20 != 0 }, i / 60.0);
                if (until == 0 && held.Reloading > 0) until = shots;
            }
            return (shots, until);
        }

        [Fact]
        public void Cards_change_how_a_gun_fires_and_reloads()
        {
            var plain = Fired(Rifle);
            Assert.Equal(Rifle.Magazine, plain.Until);
            Assert.True(Fired(Rifle, "hot_barrel", "hot_barrel").Shots > plain.Shots * 1.15f);
            Assert.True(Fired(Rifle, "quick_hands", "quick_hands").Shots > plain.Shots);
            Assert.Equal((int)Math.Ceiling(Rifle.Magazine * 1.35f), Fired(Rifle, "bandolier").Until);
            var steady = new HeldGun(Rifle, Boosts.From(new[] { ArenaPowers.All.First(u => u.Id == "steady_hands") }));
            Assert.Equal(Rifle.HipSpread * 0.7f, steady.Spread, 3);
            Assert.Same(Rifle, steady.Gun);
            Assert.Same(Rifle, new HeldGun(Rifle).Tuned);
        }

        [Fact]
        public void However_many_there_are_a_gun_only_gets_so_quick()
        {
            var all = Enumerable.Repeat("hot_barrel", 2).Concat(Enumerable.Repeat("itchy_finger", 3)).Append("overclocked").ToArray();
            foreach (var gun in Ballot.Pool) Assert.InRange(Fired(gun, all).Shots, 1, (int)(gun.Rate * (gun.Mode == FireMode.Burst ? gun.BurstCount : 1) * 1.8f * 10) + 4);
        }

        [Fact]
        public void A_dash_goes_about_four_metres_and_comes_back()
        {
            var arena = Begun(ShowdownKind.TwoMinutes, new[] { "dash" });
            var you = arena.You;
            you.Body.Place(new Vector3(0, 0, -10), Vector3.Zero);
            MatchTests.Run(arena, 0.2);
            Assert.Equal(1, you.Dashes);
            var from = you.Position;
            arena.Step(new Orders { Dive = true, Move = Vector2.UnitY });
            for (int i = 0; i < 12; i++) arena.Step();
            Assert.Equal(RunnerState.Normal, you.Body.Motor.State); // not a dive
            Assert.InRange(you.Position.Z - from.Z, 3.5f, 5.5f);
            Assert.Equal(0, you.Dashes);
            MatchTests.Run(arena, 0.5);
            float here = you.Position.Z;
            arena.Step(new Orders { Dive = true, Move = Vector2.UnitY });
            MatchTests.Run(arena, 0.3);
            Assert.InRange(you.Position.Z - here, 0, 0.5f); // none left
            MatchTests.Run(arena, Fighter.DashWait);
            Assert.Equal(1, you.Dashes);
        }

        [Fact]
        public void A_dash_stops_at_a_wall_and_never_goes_through()
        {
            foreach (var map in ArenaMaps.All)
            {
                var parts = new List<Part> { new Part { Id = "a", Name = "A", IsYou = true, Powers = new[] { ArenaPowers.All.First(u => u.Id == "afterburner") } }, new Part { Id = "b", Name = "B" , IsBot = true } };
                var arena = new Arena(map, ArenaModes.Showdown(ShowdownKind.TwoMinutes), parts, 1, new Show(), 3);
                arena.Fighters[1].Bot = null;
                MatchTests.Run(arena, Arena.CountIn + 0.1);
                foreach (var spot in map.Spawns)
                    for (int way = 0; way < 8; way++)
                    {
                        arena.You.Body.Place(spot.At, Vector3.Zero);
                        MatchTests.Run(arena, 0.1);
                        var turn = new Vector2(MathF.Sin(way * MathF.PI / 4), MathF.Cos(way * MathF.PI / 4));
                        arena.You.Body.Motor.Dash(turn);
                        for (int i = 0; i < 20; i++)
                        {
                            var before = arena.You.Position;
                            arena.Step();
                            if (!arena.You.IsAlive) break;
                            var middle = Vector3.UnitY * 0.9f;
                            Assert.True(arena.Run.Clear(before + middle, arena.You.Position + middle), $"{map.Id}: through a wall at {before}");
                        }
                        if (!arena.You.IsAlive) MatchTests.Run(arena, Arena.OutTime + 0.2);
                    }
            }
        }

        [Fact]
        public void Cards_change_what_hits_do()
        {
            var arena = Begun(ShowdownKind.TwoMinutes, new[] { "heavy_rounds", "headhunter", "thirsty_straw", "heavy_hitter" });
            Hit(arena, 1, 0, 50);
            Hit(arena, 0, 1, 40);
            Assert.Equal(54, arena.Fighters[1].Health, 1);
            Assert.Equal(61.5f, arena.You.Health, 1);
            Hit(arena, 0, 2, 40, head: true);
            Assert.Equal(100 - 40 * 1.15f * 1.4f, arena.Fighters[2].Health, 1);
            Hit(arena, 0, 3, GunCatalog.Smacker.Damage, GunCatalog.Smacker);
            Assert.False(arena.Fighters[3].IsAlive);
        }

        [Fact]
        public void A_knockout_can_heal_and_fill_the_gun()
        {
            var arena = Begun(ShowdownKind.TwoMinutes, new[] { "lunch_break", "fresh_mag" });
            arena.You.Held.Load(3);
            Hit(arena, 1, 0, 70);
            Hit(arena, 0, 1);
            Assert.Equal(70, arena.You.Health, 1);
            Assert.Equal(Rifle.Magazine, arena.You.Held.Rounds);
        }

        [Fact]
        public void A_hard_hat_saves_them_once_a_round()
        {
            var arena = Begun(ShowdownKind.TwoMinutes, null, new[] { "hard_hat" });
            var who = arena.Fighters[1];
            Hit(arena, 0, 1);
            Assert.True(who.IsAlive);
            Assert.Equal(1, who.Health, 1);
            Hit(arena, 0, 1);
            Assert.False(who.IsAlive);
            MatchTests.Run(arena, Arena.OutTime + 0.2);
            Hit(arena, 0, 1);
            Assert.False(who.IsAlive);
        }

        // ---------- Winning a round ----------

        [Fact]
        public void With_a_clock_the_most_knockouts_wins()
        {
            foreach (var (kind, minutes) in new[] { (ShowdownKind.OneMinute, 1), (ShowdownKind.TwoMinutes, 2) })
            {
                var arena = Begun(kind);
                Assert.All(arena.Fighters, f => Assert.Same(Rifle, f.Held.Gun));
                for (int i = 0; i < 3; i++)
                {
                    Hit(arena, 2, 1);
                    MatchTests.Run(arena, Arena.OutTime + 0.2);
                    Assert.True(arena.Fighters[1].IsAlive);
                }
                Hit(arena, 0, 3);
                MatchTests.Run(arena, minutes * 60 - 10);
                Assert.True(arena.IsOn);
                MatchTests.Run(arena, 11);
                Assert.Equal(Arena.Stage.Over, arena.Now);
                Assert.Same(arena.Fighters[2], arena.Winner);
            }
        }

        [Fact]
        public void The_last_one_standing_takes_a_bout_and_two_take_the_round()
        {
            var arena = Begun(ShowdownKind.LastStanding);
            var told = new List<string>();
            arena.Told += (title, text) => told.Add(title);
            for (int bout = 1; bout <= 2; bout++)
            {
                Assert.Equal(bout, ((Showdown)arena.Mode).Bout);
                Hit(arena, 0, 1);
                Hit(arena, 2, 3);
                MatchTests.Run(arena, 5);
                Assert.False(arena.Fighters[1].IsAlive); // out until the next one
                Assert.Equal(bout - 1, arena.You.Score);
                Assert.Equal($"Bout {bout} of 3  •  2 left", arena.Mode.Note(arena.You));
                Hit(arena, 0, 2);
                MatchTests.Run(arena, 0.1);
                Assert.Equal(bout, arena.You.Score);
                if (bout == 2) break;
                MatchTests.Run(arena, 3.1);
                Assert.Equal(Arena.Stage.CountIn, arena.Now);
                Assert.All(arena.Fighters, f => Assert.True(f.IsAlive && f.Health == f.Body.Health.Most && f.Held.Gun == Rifle));
                MatchTests.Run(arena, Arena.CountIn + 0.1);
                Assert.True(arena.IsOn);
            }
            Assert.Equal(Arena.Stage.Over, arena.Now);
            Assert.Same(arena.You, arena.Winner);
            Assert.Equal(2, told.Count(t => t == "You are the last one standing!"));
        }

        [Fact]
        public void Three_different_winners_are_split_by_knockouts()
        {
            var arena = Begun(ShowdownKind.LastStanding, people: 3);
            foreach (int winner in new[] { 0, 1, 2 })
            {
                for (int i = 0; i < 3; i++) if (i != winner) Hit(arena, winner == 1 && i == 2 ? 0 : winner, i, 500);
                MatchTests.Run(arena, 0.1);
                if (winner < 2) MatchTests.Run(arena, 3.1 + Arena.CountIn + 0.1);
            }
            Assert.Equal(Arena.Stage.Over, arena.Now);
            Assert.All(arena.Fighters, f => Assert.Equal(1, f.Score));
            Assert.Equal(arena.Fighters.Max(f => f.Kills), arena.Winner.Kills);
        }

        [Fact]
        public void A_bout_cannot_last_for_ever()
        {
            var arena = Begun(ShowdownKind.LastStanding);
            Hit(arena, 0, 3, 20);
            MatchTests.Run(arena, Showdown.BoutTime + 1);
            Assert.All(arena.Fighters, f => Assert.True(f.IsAlive));
            MatchTests.Run(arena, 22);
            Assert.Equal(1, arena.Fighters.Count(f => f.Score == 1));
        }

        // ---------- Between rounds ----------

        [Fact]
        public void The_vote_offers_three_kinds_of_gun_or_any_and_the_most_votes_wins()
        {
            var seen = new HashSet<GunDef>();
            for (ulong seed = 0; seed < 60; seed++)
            {
                var ballot = new Ballot(5, new Rng(seed), null);
                Assert.Equal(3, ballot.Guns.Select(g => g.Kind).Distinct().Count());
                Assert.DoesNotContain(ballot.Guns, g => g.Kind == GunKind.Melee);
                Assert.False(ballot.Cast(0, 4));
                for (int i = 0; i < 5; i++) Assert.True(ballot.Cast(i, i < 2 ? 1 : i < 4 ? Ballot.Random : 0));
                Assert.False(ballot.Cast(0, 2)); // no second thoughts
                ballot.Close(new Rng(seed + 1));
                Assert.Contains(ballot.Won, new[] { 1, Ballot.Random });
                if (ballot.Won == 1) Assert.Same(ballot.Guns[1], ballot.Gun);
                else Assert.DoesNotContain(ballot.Gun, ballot.Guns);
                seen.Add(ballot.Gun);
                Assert.Empty(new Ballot(5, new Rng(seed), ballot).Guns.Intersect(ballot.Guns));
            }
            Assert.True(seen.Count > 10);
        }

        private static void Finish(Arena arena, int best)
        {
            foreach (var f in arena.Fighters) f.Bot = null;
            MatchTests.Run(arena, Arena.CountIn + 0.1);
            for (int i = 0; i < arena.Fighters.Count; i++) // the best gets one from each of the others, the next from all but the best, and so on
                for (int j = i + 1; j < arena.Fighters.Count; j++) { Hit(arena, (best + i) % arena.Fighters.Count, (best + j) % arena.Fighters.Count); MatchTests.Run(arena, Arena.OutTime + 0.1); }
            MatchTests.Run(arena, 130);
            Assert.Equal(Arena.Stage.Over, arena.Now);
        }

        [Fact]
        public void A_whole_game_votes_deals_and_keeps_the_cards()
        {
            var game = new ArenaGame(new ArenaSetup { Mode = ArenaModes.ShowdownId, Rounds = 4, Bots = 3, Showdown = ShowdownKind.OneMinute }, 9);
            for (int round = 1; round <= 4; round++)
            {
                var arena = game.Next(new Show());
                Assert.True(game.IsParty && game.IsShowdown && !game.IsOver);
                Assert.Equal(round - 1, arena.You.Powers.Count);
                Assert.Equal(game.Kit.Has, arena.You.Powers);
                Assert.True(game.Vote.IsOpen); // the bots have voted, and it waits for you
                Assert.Null(arena.You.Held);
                Assert.True(game.Cast(arena.You.Index, 2));
                Assert.NotNull(game.Vote.Gun);
                Assert.All(arena.Fighters, f => Assert.Same(game.Vote.Gun, f.Held.Gun));
                Finish(arena, round % 4);
                game.Count();
                game.Count();
                Assert.Equal(round == 4, game.IsOver);
                if (round == 4) break;
                Assert.True(game.Picking && game.Kit.CanChoose);
                Assert.Equal(3, game.Kit.Offer.Count);
                Assert.All(game.Kits.Where(k => k != game.Kit), k => Assert.Equal(round, k.Has.Count));
                Assert.True(game.Kit.Take(1));
                Assert.False(game.Picking);
            }
            Assert.False(game.Picking);
        }

        /// <summary>Online, the same news comes at slightly different times, and everyone must still end up with the same cards.</summary>
        [Fact]
        public void It_does_not_matter_if_someone_leaves_or_picks_just_before_or_just_after_the_deal()
        {
            var hands = new List<string>();
            foreach (bool early in new[] { true, false })
            {
                var people = Enumerable.Range(0, 3).Select(i => new Part { Id = "p" + i, Name = "P" + i, Colour = i, IsYou = i == 0 });
                var game = new ArenaGame(new ArenaSetup { Mode = ArenaModes.ShowdownId, Map = "toy_box", Rounds = 3, Fill = 5, Showdown = ShowdownKind.OneMinute }, 4, people);
                var arena = game.Next(new Show());
                for (int i = 0; i < 3; i++) game.Cast(i, i);
                Finish(arena, 2);
                if (!early) game.Count();
                game.Take(1, 2);
                game.Left("p1");
                game.Left("p2");
                if (early) game.Count();
                game.Take(0, 0);
                game.Next(new Show());
                hands.Add(string.Join("|", game.Kits.Select(k => string.Join(",", k.Has.Select(u => u.Id)))) + game.Vote.Guns[0].Id);
                Assert.All(game.Kits, k => Assert.Single(k.Has));
            }
            Assert.Equal(hands[0], hands[1]);
        }

        [Fact]
        public void The_further_back_someone_comes_the_rarer_their_cards()
        {
            var dealt = new double[4]; // how rare on average, 0 to 3, by place
            const int games = 400;
            for (ulong seed = 0; seed < games; seed++)
            {
                var rng = new Rng(seed);
                for (int place = 1; place <= 4; place++)
                {
                    var kit = new Kit();
                    kit.Deal(rng, place, 4, ArenaPowers.All);
                    dealt[place - 1] += kit.Offer.Average(u => (int)u.Rarity) / games;
                }
            }
            _out.WriteLine(string.Join(" ", dealt.Select(d => d.ToString("0.00"))));
            for (int i = 1; i < 4; i++) Assert.True(dealt[i] > dealt[i - 1] + 0.15, $"{i + 1}: {dealt[i]} after {dealt[i - 1]}");
        }

        // ---------- Bots ----------

        public static IEnumerable<object[]> Maps() => ArenaMaps.All.Select(m => new object[] { m.Id });

        /// <summary>A bots-only game to the last round, with cards piling up.</summary>
        [Theory, MemberData(nameof(Maps))]
        public void Bots_can_play_a_whole_game_of_last_one_standing(string map)
        {
            var game = new ArenaGame(new ArenaSetup { Mode = ArenaModes.ShowdownId, Map = map, Rounds = 4, Bots = 6, Showdown = ShowdownKind.LastStanding }, 21, player: false);
            int dashes = 0;
            while (!game.IsOver)
            {
                var arena = game.Next(new Show());
                Assert.NotNull(game.Vote.Gun);
                int kills = 0, falls = 0, ticks = 0, most = (int)(3 * (Arena.CountIn + Showdown.BoutTime + 30 + 4) * 60);
                arena.Killed += k => { if (k.By == null) falls++; else kills++; };
                for (; ticks < most && arena.Now != Arena.Stage.Over; ticks++)
                {
                    arena.Step();
                    foreach (var f in arena.Fighters) if (f.Body.Motor.IsDashing) dashes++;
                }
                _out.WriteLine($"{game.Vote.Gun.Name}: {ticks / 60} s, {((Showdown)arena.Mode).Bout} bouts, {kills} knockouts, {falls} falls, won by {arena.Winner?.Name} with {string.Join(", ", arena.Winner?.Powers.Select(p => p.Name) ?? new string[0])}");
                Assert.Equal(Arena.Stage.Over, arena.Now);
                Assert.True(falls <= 3 + kills / 2, $"{falls} falls and {kills} knockouts");
                game.Count();
            }
            Assert.All(game.Kits, k => Assert.Equal(3, k.Has.Count));
            _out.WriteLine($"{dashes} ticks of dashing");
        }
    }
}
