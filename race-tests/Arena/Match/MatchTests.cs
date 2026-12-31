using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>The rules of a round: hits, knockouts, coming back, the clock, and what scores in each party game.</summary>
    public class MatchTests
    {
        internal static ArenaMap Flat(Action<ArenaMap> with = null)
        {
            var map = new ArenaMap { Id = "flat", Name = "Flat", LavaLevel = -8, HalfWidth = 40, HalfLength = 40, HasLava = true };
            map.Boxes.Add(new ArenaBox { Top = Vector3.Zero, Width = 40, Length = 40, Height = 1, Look = "floor" });
            for (int i = 0; i < 8; i++)
            {
                float turn = i * MathF.PI / 4;
                map.Spawns.Add(new ArenaSpot { At = new Vector3(MathF.Sin(turn) * 16, 0, MathF.Cos(turn) * 16), Yaw = turn + MathF.PI, Team = 1 + i / 4 });
            }
            map.HealthSpots.Add(new Vector3(-6, 0, 0));
            map.GunSpots.Add(new Vector3(6, 0, 0));
            map.Hill = Vector3.Zero;
            with?.Invoke(map);
            return map;
        }

        /// <summary>A round that has begun, with everyone but the player standing still.</summary>
        internal static Arena Begun(string mode, int bots = 3, Action<ArenaMap> with = null)
        {
            var arena = new Arena(Flat(with), ArenaModes.Get(mode), bots, 1, new Show(), 5);
            foreach (var f in arena.Fighters) f.Bot = null;
            Run(arena, Arena.CountIn + 0.1);
            foreach (var f in arena.Fighters) f.SafeUntil = 0;
            return arena;
        }

        internal static void Run(Arena arena, double seconds)
        {
            for (int i = 0; i < seconds * 60; i++) arena.Step();
        }

        internal static void Hit(Arena arena, Fighter by, Fighter who, float damage = 500, GunDef gun = null, bool head = false, Vector3 push = default, bool blast = false)
        {
            who.SafeUntil = 0;
            arena.Hit(new GunHit { Shooter = by.Id, Target = who.Id, Gun = gun ?? by.Held.Gun, Damage = damage, At = who.Middle, From = by.Eye, Head = head, Push = push, Blast = blast });
        }

        private static void Back(Arena arena)
        {
            Run(arena, Arena.OutTime + 0.2);
            Assert.All(arena.Fighters, f => Assert.True(f.IsAlive));
        }

        [Fact]
        public void Nobody_moves_or_fires_until_the_count_is_over()
        {
            var arena = new Arena(Flat(), ArenaModes.Get("pistols"), 5, 2, new Show(), 3);
            var from = arena.Fighters.Select(f => f.Position).ToList();
            for (int i = 0; i < (Arena.CountIn - 0.1f) * 60; i++) arena.Step(new Orders { Move = Vector2.UnitY, Jump = true }, new Trigger { Pressed = true, Held = true });
            Assert.Equal(Arena.Stage.CountIn, arena.Now);
            for (int i = 0; i < from.Count; i++) Assert.True(Vector3.Distance(from[i], arena.Fighters[i].Position) < 0.05f);
            Assert.All(arena.Fighters, f => Assert.Equal(0, f.Held.Shots));
        }

        [Fact]
        public void A_knockout_is_counted_and_they_come_back_armed_healthy_and_safe_for_a_moment()
        {
            var arena = Begun("pistols");
            var (you, bot) = (arena.You, arena.Fighters[1]);
            var kills = new List<Kill>();
            arena.Killed += kills.Add;
            Hit(arena, you, bot, head: true);
            Assert.False(bot.IsAlive);
            Assert.Equal((1, 1, 1), (you.Kills, you.Score, bot.Deaths));
            Assert.Same(you, bot.LostTo);
            Assert.True(kills.Single().Head);
            Hit(arena, you, bot); // already out
            Assert.Equal(1, you.Kills);

            Run(arena, Arena.OutTime - 0.3);
            Assert.False(bot.IsAlive);
            Run(arena, 0.5);
            Assert.True(bot.IsAlive);
            Assert.Equal(100, bot.Health);
            Assert.NotNull(bot.Held);
            Assert.True(bot.Safe);
            arena.Hit(new GunHit { Shooter = you.Id, Target = bot.Id, Gun = you.Held.Gun, Damage = 50 });
            Assert.Equal(100, bot.Health);
            Run(arena, Arena.SafeTime);
            Assert.False(bot.Safe);
        }

        [Fact]
        public void Firing_ends_the_safe_moment()
        {
            var arena = Begun("pistols");
            arena.You.SafeUntil = arena.Time + 5;
            for (int i = 0; i < 90 && arena.You.Held.Shots == 0; i++) arena.Step(default, new Trigger { Pressed = i == 0, Held = i < 60 });
            Assert.True(arena.You.Held.Shots > 0);
            Assert.False(arena.You.Safe);
        }

        [Fact]
        public void A_shot_goes_where_the_player_looks_and_takes_health()
        {
            var arena = Begun("snipers", 1);
            var (you, bot) = (arena.You, arena.Fighters[1]);
            you.Body.Place(new Vector3(0, 0, -5), Vector3.Zero);
            bot.Body.Place(new Vector3(0, 0, 5), Vector3.Zero);
            (you.Yaw, you.Pitch) = Eyes.Towards(bot.Middle - you.Eye);
            var ready = new Orders { Aim = true };
            for (int i = 0; i < 40; i++) arena.Step(ready);
            for (int i = 0; i < 90 && you.Held.Shots == 0; i++) arena.Step(ready, new Trigger { Pressed = i == 0, Held = i < 60 });
            for (int i = 0; i < 30; i++) arena.Step(ready);
            Assert.True(bot.Health < 100 || !bot.IsAlive);
        }

        [Fact]
        public void Falling_in_is_credited_to_whoever_hurt_them_just_before()
        {
            var arena = Begun("pistols");
            var (you, one, two) = (arena.You, arena.Fighters[1], arena.Fighters[2]);
            Kill last = default;
            arena.Killed += k => last = k;
            Hit(arena, you, one, 10);
            one.Body.Place(new Vector3(30, 0, 0), Vector3.Zero);
            two.Body.Place(new Vector3(-30, 0, 0), Vector3.Zero);
            for (int i = 0; i < 200 && one.IsAlive; i++) arena.Step();
            Assert.Equal((1, 1), (you.Kills, one.Deaths));
            Run(arena, 0.1);
            Assert.Equal((1, 1), (you.Score, two.Deaths));
            Assert.True(last.Lava);
        }

        [Fact]
        public void A_fall_long_after_a_hit_is_nobody_elses_doing()
        {
            var arena = Begun("pistols");
            Hit(arena, arena.You, arena.Fighters[1], 10);
            Run(arena, Arena.FallTime + 0.1);
            arena.Fighters[1].Body.Place(new Vector3(30, 0, 0), Vector3.Zero);
            Run(arena, 1.7);
            Assert.Equal((0, 1), (arena.You.Kills, arena.Fighters[1].Deaths));
        }

        [Fact]
        public void Health_comes_back_after_a_while_without_being_hurt()
        {
            var arena = Begun("pistols");
            var bot = arena.Fighters[1];
            Hit(arena, arena.You, bot, 60);
            Run(arena, Arena.HealAfter - 0.2);
            Assert.Equal(40, bot.Health, 1);
            Run(arena, 4);
            Assert.Equal(100, bot.Health, 1);
        }

        [Fact]
        public void Helping_is_an_assist()
        {
            var arena = Begun("pistols");
            Hit(arena, arena.Fighters[2], arena.Fighters[1], 40);
            Hit(arena, arena.You, arena.Fighters[1], 70);
            Assert.Equal((1, 0, 1), (arena.You.Kills, arena.You.Assists, arena.Fighters[2].Assists));
        }

        [Fact]
        public void Bullets_only_nudge_but_blasts_throw_and_neither_knocks_anyone_over()
        {
            var arena = Begun("pistols");
            var bot = arena.Fighters[1];
            for (int i = 0; i < 12; i++) Hit(arena, arena.You, bot, 1, push: new Vector3(3, 0, 0));
            Assert.InRange(bot.Velocity.Length(), 0.5f, 4);
            Assert.False(bot.Body.IsLimp);
            Hit(arena, arena.You, bot, 1, push: new Vector3(4, 12, 0), blast: true);
            Assert.True(bot.Velocity.Y > 9);
            Assert.False(bot.Body.IsLimp);
        }

        [Fact]
        public void Nobody_comes_back_in_front_of_an_enemy_when_there_is_somewhere_else()
        {
            var arena = Begun("pistols", 1);
            var (you, bot) = (arena.You, arena.Fighters[1]);
            you.Body.Place(new Vector3(0, 0, 15), Vector3.Zero);
            for (int i = 0; i < 12; i++)
            {
                Hit(arena, you, bot);
                Back(arena);
                Assert.True(Vector3.Distance(bot.Position, you.Position) > 12, $"came back {Vector3.Distance(bot.Position, you.Position):0.0} m away");
            }
        }

        [Fact]
        public void On_every_map_they_start_apart_on_the_ground_and_come_back_away_from_enemies()
        {
            foreach (var map in ArenaMaps.All)
            {
                var arena = new Arena(map, ArenaModes.Get("pistols"), 5, 1, new Show(), 8);
                foreach (var a in arena.Fighters)
                {
                    a.Bot = null;
                    foreach (var b in arena.Fighters) Assert.True(a == b || Vector3.Distance(a.Position, b.Position) > 1.5f, $"{map.Id}: {a.Name} and {b.Name} start together");
                }
                Run(arena, Arena.CountIn + 0.2);
                Assert.All(arena.Fighters, f => Assert.True(f.Body.Standing != null, $"{map.Id}: {f.Name} starts in the air"));
                for (int i = 0; i < 20; i++)
                {
                    var who = arena.Fighters[1 + i % 5];
                    Hit(arena, arena.You, who);
                    Back(arena);
                    float nearest = arena.Fighters.Where(f => f != who).Min(f => Vector3.Distance(f.Position, who.Position));
                    Assert.True(nearest > 4, $"{map.Id}: {who.Name} came back {nearest:0.0} m from someone");
                }
            }
        }

        // ---------- Each party game ----------

        [Fact]
        public void Gun_game_goes_up_the_ladder_and_the_last_gun_wins()
        {
            var arena = Begun("gun_game");
            var (you, bot) = (arena.You, arena.Fighters[1]);
            var ladder = ArenaGuns.Ladder();
            for (int i = 0; i < ladder.Count; i++)
            {
                Assert.Same(ladder[i], you.Held.Gun);
                Assert.True(arena.IsOn);
                Hit(arena, you, bot, gun: ladder[0]);
                Assert.Equal(i + 1, you.Score);
                Back(arena);
            }
            Assert.Equal(Arena.Stage.Over, arena.Now);
            Assert.Same(you, arena.Winner);
        }

        [Fact]
        public void A_clubbing_in_gun_game_knocks_them_down_one()
        {
            var club = ArenaGuns.Club();
            if (club == null) return;
            var arena = Begun("gun_game");
            var (you, bot) = (arena.You, arena.Fighters[1]);
            Hit(arena, bot, you);
            Back(arena);
            Hit(arena, bot, you);
            Back(arena);
            Assert.Equal(2, bot.Rung);
            Hit(arena, you, bot, gun: club);
            Back(arena);
            Assert.Equal((1, 1), (bot.Rung, bot.Score));
            Assert.Same(ArenaGuns.Ladder()[1], bot.Held.Gun);
        }

        [Fact]
        public void Modes_hand_out_the_right_kinds_of_gun()
        {
            Assert.All(Begun("pistols", 7).Fighters, f => Assert.Equal(GunKind.Pistol, f.Held.Gun.Kind));
            Assert.All(Begun("snipers", 7).Fighters, f => Assert.Equal(GunKind.Sniper, f.Held.Gun.Kind));
            Assert.All(Begun("rockets", 7).Fighters, f => Assert.True(f.Held.Gun.BlastRadius > 0));
            var roulette = Begun("roulette", 7);
            var first = roulette.You.Held.Gun;
            Assert.All(roulette.Fighters, f => Assert.Same(first, f.Held.Gun));
            Run(roulette, 15);
            Assert.NotSame(first, roulette.You.Held.Gun);
            Assert.All(roulette.Fighters, f => Assert.Same(roulette.You.Held.Gun, f.Held.Gun));
        }

        [Fact]
        public void Guns_on_the_floor_can_be_picked_up_and_come_back()
        {
            var arena = Begun("free_for_all", 1);
            var gun = arena.Items.Single(i => i.Gun != null);
            var kind = gun.Gun;
            arena.You.Body.Place(gun.At, Vector3.Zero);
            arena.Step();
            Assert.Same(kind, arena.You.Held.Gun);
            Assert.False(gun.IsHere);
            arena.You.Body.Place(new Vector3(0, 0, 10), Vector3.Zero);
            Run(arena, 13);
            Assert.True(gun.IsHere);
        }

        [Fact]
        public void Teams_cannot_hurt_each_other_and_score_together()
        {
            var arena = Begun("teams", 5);
            var you = arena.You;
            var friend = arena.Fighters.First(f => f != you && f.Team == you.Team);
            var foes = arena.Fighters.Where(f => f.Team != you.Team).ToList();
            Assert.Equal(3, foes.Count);
            Hit(arena, you, friend);
            Assert.True(friend.IsAlive);
            for (int i = 0; arena.IsOn && i < 200; i++)
            {
                foreach (var foe in foes) Hit(arena, i % 2 == 0 ? you : friend, foe);
                Back(arena);
            }
            Assert.Equal(you.Team, arena.Winner.Team);
            Assert.Equal((1, 1, 2), (arena.PlaceOf(you), arena.PlaceOf(friend), arena.PlaceOf(foes[0])));
            Assert.True(arena.TeamScores[you.Team] >= arena.Mode.Limit);
        }

        [Fact]
        public void One_in_the_chamber_is_one_hit_and_a_knockout_earns_a_bullet()
        {
            var arena = Begun("one_bullet");
            var (you, bot) = (arena.You, arena.Fighters[1]);
            Assert.Equal(1, you.Guns[0].Rounds);
            Hit(arena, you, bot, 1);
            Assert.False(bot.IsAlive);
            Assert.Equal(2, you.Guns[0].Rounds);
            you.Guns[0].Load(0);
            Run(arena, 3);
            Assert.Equal(0, you.Guns[0].Rounds);
            Run(arena, 4);
            Assert.Equal(1, you.Guns[0].Rounds);
        }

        [Fact]
        public void A_sniper_head_shot_is_worth_two()
        {
            var arena = Begun("snipers");
            Hit(arena, arena.You, arena.Fighters[1], head: true);
            Hit(arena, arena.You, arena.Fighters[2]);
            Assert.Equal(3, arena.You.Score);
        }

        [Fact]
        public void Your_own_rockets_hurt_you_less_than_other_peoples()
        {
            var arena = Begun("rockets");
            var (you, bot) = (arena.You, arena.Fighters[1]);
            Hit(arena, you, you, 40, blast: true, push: Vector3.UnitY * 10);
            Hit(arena, you, bot, 40, blast: true);
            Assert.Equal((90, 60), ((int)Math.Round(you.Health), (int)Math.Round(bot.Health)));
            Assert.True(you.Velocity.Y > 10);
        }

        [Fact]
        public void The_hill_pays_whoever_is_on_it_alone()
        {
            var arena = Begun("hill");
            var (you, bot) = (arena.You, arena.Fighters[1]);
            Hit(arena, you, bot);
            Assert.Equal(0, you.Score);
            you.Body.Place(arena.Map.Hill, Vector3.Zero);
            Run(arena, 5.1);
            Assert.InRange(you.Score, 4, 6);
            int before = you.Score;
            bot.Body.Place(arena.Map.Hill + Vector3.UnitX, Vector3.Zero);
            Run(arena, 3);
            Assert.InRange(you.Score, before, before + 1);
            Assert.True(((Hill)arena.Mode).IsFought);
            bot.Body.Place(new Vector3(15, 0, 0), Vector3.Zero);
            Run(arena, arena.Mode.Limit);
            Assert.Same(you, arena.Winner);
        }

        [Fact]
        public void Bringing_down_the_juggernaut_makes_you_the_next_one()
        {
            var arena = Begun("juggernaut", 4);
            var brute = arena.Mode.Star;
            var others = arena.Fighters.Where(f => f != brute).ToList();
            Assert.Equal(GunKind.Heavy, brute.Held.Gun.Kind);
            Hit(arena, others[0], others[1]);
            Assert.True(others[1].IsAlive);
            Hit(arena, others[0], brute, 100);
            Assert.True(brute.IsAlive);
            Hit(arena, brute, others[1]);
            Assert.Equal(1, brute.Score);
            Hit(arena, others[0], brute, 1000);
            Assert.Same(others[0], arena.Mode.Star);
            Assert.Equal(3, others[0].Score);
            Assert.Equal(GunKind.Heavy, others[0].Held.Gun.Kind);
        }

        [Fact]
        public void Time_up_ends_it_unless_they_are_level_and_then_the_next_point_wins()
        {
            var ahead = Begun("pistols");
            Hit(ahead, ahead.You, ahead.Fighters[1]);
            Run(ahead, ahead.Rules.Minutes * 60 + 1);
            Assert.Same(ahead.You, ahead.Winner);

            var level = Begun("pistols");
            Run(level, level.Rules.Minutes * 60 + 1);
            Assert.Equal(Arena.Stage.Sudden, level.Now);
            Hit(level, level.Fighters[2], level.You);
            level.Step();
            Assert.Same(level.Fighters[2], level.Winner);
        }

        [Fact]
        public void A_party_plays_different_games_and_adds_up_the_points()
        {
            var game = new ArenaGame(new ArenaSetup { Rounds = 4, Bots = 3 }, 9);
            var modes = new List<string>();
            while (!game.IsOver)
            {
                var arena = game.Next(new Show());
                foreach (var f in arena.Fighters) f.Bot = null;
                modes.Add(arena.Rules.Id);
                Run(arena, Arena.CountIn + 0.1);
                var foe = arena.Mode.Star == null || arena.Mode.Star == arena.You ? arena.Fighters[1] : arena.Mode.Star;
                Hit(arena, arena.You, foe, 5000);
                Run(arena, arena.Rules.Minutes * 60 + Arena.SuddenTime + 1);
                Assert.Equal(Arena.Stage.Over, arena.Now);
                int before = game.Table.Sum(g => g.Points);
                game.Count();
                game.Count();
                Assert.Equal(before + game.Table.Sum(g => g.Last), game.Table.Sum(g => g.Points));
            }
            Assert.Equal(4, modes.Distinct().Count());
            Assert.Equal(4, game.Table.Count);
            Assert.True(game.Table[0].Points >= game.Table[1].Points);
        }

        [Fact]
        public void A_tick_makes_nothing_new_to_speak_of()
        {
            var arena = new Arena(ArenaMaps.All[0], ArenaModes.Get("teams"), 8, 1, new Show(), 4, player: false);
            Run(arena, 40);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Run(arena, 20);
            long each = (GC.GetAllocatedBytesForCurrentThread() - before) / 1200;
            Assert.True(each < 400, $"{each} bytes a tick"); // coming back with new guns makes a few
        }
    }
}
