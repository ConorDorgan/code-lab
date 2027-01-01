using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Online.Tests
{
    public partial class OnlineArenaTests
    {
        /// <summary>One player's game in the arenas, on their own computer. A bot presses the keys, unless Plays does.</summary>
        private sealed class Mate
        {
            public readonly PretendNet.Wire Wire;
            public readonly Room Room;
            public OnlineArena Match;
            public Func<Arena, (Orders, Trigger)> Plays;
            public int Rounds, Outs, Backs, Overs;
            public readonly int Number;
            /// <summary>Votes and picks cards at once, in a showdown.</summary>
            public bool Chooses = true;
            public readonly List<string> Told = new List<string>();
            public readonly List<string> Left = new List<string>(), Back = new List<string>();
            public Arena Arena => Match?.Arena;
            public Fighter You => Arena.You;

            public Mate(PretendNet net, ArenaSetup setup, int number)
            {
                Number = number;
                Wire = net.NewWire();
                Room = new Room(Wire, () => net.Now, () => new MatchSetup(), "test", new Random(number).Next, () => setup);
                Room.Started += start =>
                {
                    Match?.Dispose();
                    Match = new OnlineArena(Room, start, () => net.Now);
                    Match.PlayerLeft += who => Left.Add(who.Name);
                    Match.PlayerBack += who => Back.Add(who.Name);
                    Match.RoundOver += () => Overs++;
                    if (Chooses)
                    {
                        Match.VoteOpens += () => Match.VoteHere(number % Ballot.Choices);
                        Match.RoundOver += () => { if (Match.Game.IsShowdown && Match.Game.Kit.CanChoose) Match.PickHere(number % 3); };
                    }
                    Match.RoundStarts += () =>
                    {
                        Rounds++;
                        Outs = Backs = 0;
                        var arena = Match.Load(new Show());
                        if (Plays == null) arena.AutoPlay();
                        arena.Killed += k => Outs++;
                        arena.Returned += f => Backs++;
                        arena.Told += (title, text) => Told.Add(title);
                        Match.Loaded();
                    };
                    Match.Begin();
                };
            }

            public void Frame()
            {
                Play();
                Room.Flush();
            }

            private void Play()
            {
                Room.Step();
                if (Match == null) return;
                Match.Step();
                if (Match.Round < 0) return;
                Match.Run(() =>
                {
                    var (orders, trigger) = Plays == null ? default : Plays(Arena);
                    Arena.Step(orders, trigger);
                    Arena.Bullets.Marks.Clear();
                });
                Arena.Aim.Follow(You.Position, 1 / 60f, false);
            }

            public string Scores() => Arena.Now + " " + string.Join(" ", Arena.Table.Select(f => $"{f.Name}:{f.Score}/{f.Kills}/{f.Deaths}/{f.Assists}/{f.Rung}")) + $" {Arena.TeamScores[1]}-{Arena.TeamScores[2]}";
            public string Points() => string.Join(" ", Match.Game.Table.Select(g => g.Name + ":" + g.Points));
        }

        private sealed class Gang
        {
            public readonly PretendNet Net = new PretendNet();
            public readonly List<Mate> Mates = new List<Mate>();
            public Mate Host => Mates[0];

            public Gang(int people, ArenaSetup setup, Action<Mate> each = null)
            {
                for (int i = 0; i < people; i++) { Mates.Add(new Mate(Net, setup, i)); each?.Invoke(Mates[i]); }
                Host.Room.Host("Host");
                Run(0.5);
                foreach (var m in Mates.Skip(1)) m.Room.Join(Host.Room.Code, "Mate");
                Run(1);
                Net.Lost = 0.08;
                Net.Jitter = 0.06;
                Host.Room.Begin();
                Assert.True(Until(() => Mates.All(m => m.Match != null && m.Match.IsGoing), 30));
            }

            public void Run(double seconds) => Until(() => false, seconds);

            public bool Until(Func<bool> done, double most)
            {
                for (double end = Net.Now + most; Net.Now < end;)
                {
                    if (done()) return true;
                    Net.Now += 1 / 60.0;
                    foreach (var m in Mates) m.Frame();
                }
                return done();
            }

            public Gang Playing()
            {
                Assert.True(Until(() => Mates.All(m => m.Arena.IsOn), 6));
                return this;
            }
        }

        public static IEnumerable<object[]> Modes() => ArenaModes.All.Select(m => new object[] { m.Id });

        [Theory, MemberData(nameof(Modes))]
        public void Everyone_sees_the_same_round(string mode)
        {
            var gang = new Gang(3, new ArenaSetup { Mode = mode, Map = "toy_box", Fill = 5, Rounds = 1, Skill = 2 }).Playing();
            var shots = new HashSet<string>();
            double off = 0;
            int looked = 0;
            Assert.True(gang.Until(() =>
            {
                foreach (var viewer in gang.Mates)
                    foreach (var other in gang.Mates.Where(m => m != viewer))
                    {
                        var seen = viewer.Arena.Find(other.You.Id);
                        if (!seen.IsAlive || !other.You.IsAlive || seen.Life != other.You.Life) continue;
                        off += Vector3.Distance(seen.Position, other.You.Position);
                        looked++;
                    }
                return gang.Mates.All(m => m.Arena.Now == Arena.Stage.Over);
            }, 60 * 9), gang.Host.Scores());
            Assert.True(off / looked < 2.5, $"{off / looked} m apart on average"); // they're shown about a fifth of a second late
            Assert.Single(gang.Mates.Select(m => m.Scores()).Distinct());
            Assert.Single(gang.Mates.Select(m => m.Points()).Distinct());
            Assert.Single(gang.Mates.Select(m => m.Outs).Distinct());
            Assert.Single(gang.Mates.Select(m => m.Arena.Winner.Name).Distinct());
            Assert.True(gang.Host.Outs > 8, $"only {gang.Host.Outs} knockouts");
            Assert.All(gang.Mates, m => Assert.True(mode == "hill" || m.You.Kills + m.You.Deaths > 0));
            Assert.Equal(5, gang.Host.Arena.Fighters.Count);
            // Friends can hurt people too, not only the host's bots.
            Assert.True(gang.Mates.Skip(1).Sum(m => m.You.Kills) > 0);
        }

        [Theory, InlineData(false), InlineData(true)]
        public void Guns_health_and_lives_agree_all_the_way_through(bool loadouts)
        {
            var gang = new Gang(4, new ArenaSetup { Mode = "free_for_all", Map = "topping_out", Fill = 7, Rounds = 1, Skill = 1, Loadouts = loadouts }).Playing();
            // News takes a moment, and some of it goes missing and comes again, so what a guest has must be what the host had at most this many ticks ago.
            // A guest also knows of their own fall before the host does, so the host gets a few ticks more to hear of it.
            const int late = 26, early = 12;
            // Two hits, or a hit and a health kit, can come in one tick, and the guest is told of each.
            var told = new List<(int Tick, int Who, float Health)>();
            int at = 0;
            gang.Host.Arena.Wounded += (hit, by, to, took) => told.Add((at, to.Index, to.Health));
            var seen = new Queue<(int Tick, (byte Life, bool Alive, string Guns, float Health)[][] Here)>();
            var past = new List<(byte Life, bool Alive, string Guns, float Health)[]>();
            (byte Life, bool Alive, string Guns, float Health)[] Have(Mate m) =>
                m.Arena.Fighters.Select(f => (f.Life, f.IsAlive, string.Join(",", f.Guns.Select(g => g.Gun.Id)), f.Health)).ToArray();
            var wrong = new List<string>();
            int behind = 0, checks = 0;
            for (int i = 0; i < 80 * 60; i++)
            {
                at = i;
                gang.Run(0.5 / 60); // one tick
                past.Add(Have(gang.Host));
                if (past.Count > late + early) past.RemoveAt(0);
                if (i % 10 == 0) seen.Enqueue((i, gang.Mates.Skip(1).Select(Have).ToArray()));
                if (past.Count < late + early || seen.Peek().Tick + early > i) continue;
                var (tick, guests) = seen.Dequeue();
                if (tick + early < i) continue; // from before there was enough to go by
                foreach (var here in guests)
                {
                    for (int f = 0; f < 7; f++)
                    {
                        checks++;
                        var h = here[f];
                        var now = past[past.Count - 1 - early][f];
                        if (h.Life != now.Life || h.Alive != now.Alive || h.Guns != now.Guns || Math.Abs(h.Health - now.Health) >= 12) behind++;
                        if (!past.Any(p => p[f].Life == h.Life && p[f].Alive == h.Alive) || !past.Any(p => p[f].Guns == h.Guns) || !past.Any(p => Math.Abs(p[f].Health - h.Health) < 12) && !told.Any(t => t.Who == f && t.Tick > i - past.Count && Math.Abs(t.Health - h.Health) < 12))
                            wrong.Add($"tick {tick}, fighter {f}: {h} but the host has {now}");
                    }
                }
            }
            Assert.True(checks > 9000);
            Assert.All(gang.Mates, m => Assert.Equal(gang.Host.Arena.Items.Count, m.Arena.Items.Count));
            Assert.True(wrong.Count == 0, $"{wrong.Count} of {checks}, {behind} behind\n" + string.Join("\n", wrong.Take(12)));
            Assert.True(behind < checks * 0.2, $"{behind} of {checks} behind");
        }

        [Fact]
        public void Everyone_comes_with_their_own_guns_and_can_change_them()
        {
            var gang = new Gang(3, new ArenaSetup { Mode = "teams", Map = "toy_box", Fill = 5, Rounds = 2, Loadouts = true }, m => { m.Plays = a => default; m.Room.Loadout = LoadoutOf(m); }).Playing();
            string Guns(Mate at, Mate of) => string.Join("+", at.Arena.Find(of.You.Id).Guns.Select(g => g.Gun.Id));
            foreach (var at in gang.Mates) foreach (var of in gang.Mates) Assert.Equal(LoadoutOf(of).ToString(), Guns(at, of));
            Assert.All(gang.Mates, m => Assert.True(m.Arena.Rules.Brings));

            // A guest and the host each pick something else, and have it from their next life on, everywhere.
            var other = Loadout.Of(GunCatalog.Get("jackhammer"), GunCatalog.Get("bank_shot"));
            var some = new[] { gang.Host, gang.Mates[2] };
            foreach (var m in some) m.Arena.Swap(other);
            gang.Run(0.5);
            var host = gang.Host.Arena;
            foreach (var m in some)
            {
                Assert.NotEqual(other.ToString(), Guns(gang.Host, m));
                var f = host.Find(m.You.Id);
                f.SafeUntil = 0;
                host.Hit(new GunHit { Shooter = host.Fighters[3].Id, Target = f.Id, Gun = GunCatalog.All[0], Damage = 999 }); // a bot on the other team
                Assert.False(f.IsAlive);
            }
            gang.Run(Arena.OutTime + 1);
            foreach (var at in gang.Mates) foreach (var m in some) Assert.Equal(other.ToString(), Guns(at, m));
        }

        private static Loadout LoadoutOf(Mate m) => Loadout.Of(Loadout.Mains[m.Number * 3], Loadout.Sides[m.Number]);

        [Fact]
        public void A_bot_plays_on_for_whoever_leaves()
        {
            var gang = new Gang(4, new ArenaSetup { Mode = ArenaSetup.Party, Fill = 4, Rounds = 2 }).Playing();
            gang.Run(8);
            var gone = gang.Mates[2];
            string id = gone.You.Id;
            var before = gang.Host.Arena.Find(id).Position;
            gang.Mates.Remove(gone);
            gone.Room.Leave();
            for (int i = 0; i < 60; i++) { gang.Net.Now += 1 / 60.0; gone.Room.Step(); foreach (var m in gang.Mates) m.Frame(); }
            Assert.All(gang.Mates, m => Assert.Single(m.Left));
            Assert.NotNull(gang.Host.Arena.Find(id).Bot);
            gang.Run(6);
            foreach (var m in gang.Mates.Skip(1))
            {
                Fighter here = m.Arena.Find(id), real = gang.Host.Arena.Find(id);
                if (here.Life == real.Life && here.IsAlive) Assert.True(Vector3.Distance(here.Position, real.Position) < 5);
            }
            Assert.True(gang.Until(() => gang.Mates.All(m => m.Match.Round == 1 && m.Arena.IsOn), 60 * 10));
            Assert.All(gang.Mates, m => Assert.Equal(4, m.Arena.Fighters.Count));
            Assert.NotNull(gang.Host.Arena.Find(id).Bot);
            Assert.True(gang.Until(() => gang.Mates.All(m => m.Match.Now == OnlineArena.Phase.Over), 60 * 10));
            Assert.Single(gang.Mates.Select(m => m.Points()).Distinct());
            gang.Run(4);
            Assert.All(gang.Mates, m => Assert.Equal(LobbyStatus.Waiting, m.Room.Status)); // ready for another
        }

        private static string Hands(Mate m) => string.Join(" | ", m.Match.Game.Kits.Select(k => string.Join(",", k.Has.Select(u => u.Id))));

        [Fact]
        public void A_showdown_votes_picks_and_goes_the_same_way_for_everyone()
        {
            var setup = new ArenaSetup { Mode = ArenaModes.ShowdownId, Map = "toy_box", Fill = 5, Rounds = 3, Skill = 2, Showdown = ShowdownKind.LastStanding };
            var gang = new Gang(3, setup).Playing();
            for (int round = 0; round < 3; round++)
            {
                Assert.True(gang.Until(() => gang.Mates.All(m => m.Match.Round == round && m.Match.Now == OnlineArena.Phase.Playing), 60));
                gang.Run(0.5);
                Assert.Single(gang.Mates.Select(m => m.Match.Game.Vote.Gun).Distinct());
                Assert.Single(gang.Mates.Select(Hands).Distinct());
                foreach (var m in gang.Mates) Assert.All(m.Arena.Fighters, f => { Assert.Equal(round, f.Powers.Count); Assert.Same(m.Match.Game.Vote.Gun, f.Held.Gun); });
                Assert.True(gang.Until(() => gang.Mates.All(m => m.Arena.Now == Arena.Stage.Over), 60 * 6), gang.Host.Scores());
                gang.Run(1);
                Assert.Single(gang.Mates.Select(m => m.Scores()).Distinct());
                Assert.Single(gang.Mates.Select(m => m.Points()).Distinct());
                Assert.Single(gang.Mates.Select(m => ((Showdown)m.Arena.Mode).Bout).Distinct());
            }
            Assert.All(gang.Mates, m => Assert.Equal(OnlineArena.Phase.Over, m.Match.Now));
            Assert.Single(gang.Mates.Select(Hands).Distinct());
        }

        [Fact]
        public void A_showdown_does_not_wait_for_ever_for_someone_who_never_chooses()
        {
            var setup = new ArenaSetup { Mode = ArenaModes.ShowdownId, Map = "toy_box", Fill = 0, Rounds = 2, Showdown = ShowdownKind.OneMinute };
            var gang = new Gang(3, setup, m => m.Chooses = false);
            Assert.All(gang.Mates, m => Assert.NotNull(m.Match.Game.Vote.Gun));
            Assert.Single(gang.Mates.Select(m => m.Match.Game.Vote.Gun).Distinct());
            Assert.True(gang.Until(() => gang.Mates.All(m => m.Match.Now == OnlineArena.Phase.Results), 60 * 4));
            Assert.All(gang.Mates, m => Assert.True(m.Match.Game.Kit.CanChoose));
            // One of them goes while it's still open, and a bot makes up their mind.
            var gone = gang.Mates[2];
            gang.Mates.Remove(gone);
            gone.Room.Leave();
            for (int i = 0; i < 60; i++) { gang.Net.Now += 1 / 60.0; gone.Room.Step(); foreach (var m in gang.Mates) m.Frame(); }
            Assert.True(gang.Until(() => gang.Mates.All(m => m.Match.Round == 1 && m.Match.IsGoing), 70));
            Assert.Single(gang.Mates.Select(Hands).Distinct());
            Assert.All(gang.Host.Match.Game.Kits, k => Assert.Single(k.Has));
            Assert.Single(gang.Mates.Select(m => m.Match.Game.Vote.Gun).Distinct());
        }

        [Fact]
        public void A_guests_cards_count_on_the_hosts_computer()
        {
            var gang = Duel(ArenaModes.ShowdownId);
            var (host, guest) = (gang.Host, gang.Mates[1]);
            Assert.Same(guest.Match.Game.Vote.Gun, guest.You.Held.Gun);
            Assert.Same(guest.You.Held.Gun, host.Arena.Find(guest.You.Id).Held.Gun);
        }

        /// <summary>Two people who stand still unless told otherwise.</summary>
        private static Gang Duel(string mode = "pistols")
        {
            var gang = new Gang(2, new ArenaSetup { Mode = mode, Map = "toy_box", Fill = 0, Rounds = 1 }, m => m.Plays = a => default);
            gang.Playing();
            gang.Run(2); // nobody is safe any more
            return gang;
        }

        [Fact]
        public void A_guest_is_hurt_pushed_knocked_out_and_comes_back()
        {
            var gang = Duel();
            var (host, guest) = (gang.Host, gang.Mates[1]);
            var gun = GunCatalog.All.First(g => g.Kind == GunKind.Pistol);
            Fighter target = host.Arena.Find(guest.You.Id);
            void Shoot(float damage, float push) => host.Arena.Hit(new GunHit { Shooter = host.You.Id, Target = target.Id, Gun = gun, Damage = damage, Push = Vector3.UnitX * push });
            var at = guest.You.Position;
            Shoot(40, 3);
            gang.Run(0.4);
            Assert.Equal(60, guest.You.Health, 0);
            Assert.True(guest.You.Position.X > at.X + 0.05);
            byte life = guest.You.Life;
            Shoot(70, 3);
            Assert.False(target.IsAlive);
            gang.Run(0.4);
            Assert.False(guest.You.IsAlive);
            Assert.Equal((1, 1), (guest.Arena.Find(host.You.Id).Kills, guest.You.Deaths));
            Assert.True(gang.Until(() => guest.You.IsAlive, 3));
            gang.Run(0.5);
            Assert.NotEqual(life, guest.You.Life);
            Assert.Equal(guest.You.Life, target.Life);
            Assert.True(Vector3.Distance(guest.You.Position, target.Position) < 0.5f);
            Assert.Equal(100, guest.You.Health);
            Assert.Equal(target.Held.Gun, guest.You.Held.Gun);
        }

        [Fact]
        public void A_guest_can_smack_the_host_and_both_see_it()
        {
            var gang = Duel();
            var (host, guest) = (gang.Host, gang.Mates[1]);
            Fighter target = guest.Arena.Find(host.You.Id), there = host.Arena.Find(guest.You.Id);
            var heard = new List<GunDef>();
            host.Arena.Wounded += (hit, by, to, took) => heard.Add(hit.Gun);
            guest.You.Body.Place(host.You.Position + new Vector3(0, 0, -1.4f), Vector3.Zero);
            gang.Run(0.5);
            (guest.You.Yaw, guest.You.Pitch) = Eyes.Towards(target.Middle - guest.You.Eye);
            bool pressed = false;
            guest.Plays = a => { bool now = !pressed; pressed = true; return (default, new Trigger { Smack = now }); };
            gang.Run(0.8);
            Assert.Equal((1, 1), (guest.You.Smacks, there.Smacks));
            Assert.Equal(new[] { GunCatalog.Smacker }, heard);
            Assert.Equal(45, host.You.Health, 0);
            Assert.Equal(host.You.Health, target.Health, 0);
        }

        [Fact]
        public void A_guest_who_falls_is_out_for_everyone()
        {
            var gang = Duel();
            var (host, guest) = (gang.Host, gang.Mates[1]);
            guest.You.Body.PutOut();
            gang.Run(0.4);
            Assert.False(host.Arena.Find(guest.You.Id).IsAlive);
            Assert.Equal(1, host.Arena.Find(guest.You.Id).Deaths);
            Assert.Equal(1, guest.You.Deaths);
            Assert.True(gang.Until(() => guest.You.IsAlive && host.Arena.Find(guest.You.Id).IsAlive, 3));
        }

        [Fact]
        public void Only_a_fair_claim_counts()
        {
            var gang = Duel();
            var (host, guest) = (gang.Host, gang.Mates[1]);
            var pistol = guest.You.Held.Gun;
            byte me = (byte)guest.You.Index, other = (byte)host.You.Index;
            void Say_(Message m) { guest.Room.Send(m); gang.Run(0.3); }
            Say_(new Message { Type = Say.Claim, By = other, Who = me, Gun = pistol, Damage = 90 });       // speaking for someone else
            Say_(new Message { Type = Say.Claim, By = me, Who = 7, Gun = pistol, Damage = 90 });           // nobody there
            Say_(new Message { Type = Say.Claim, By = me, Who = other, Gun = null, Damage = 90 });
            Say_(new Message { Type = Say.Claim, Race = 3, By = me, Who = other, Gun = pistol, Damage = 90 }); // another round
            Say_(new Message { Type = Say.Hurt, By = me, Who = other, Gun = pistol, Damage = 90 });        // only the host's to say
            Say_(new Message { Type = Say.Scores, Stage = 3, Tallies = new List<Tally> { new Tally { Score = 99 }, new Tally() } });
            Assert.Equal(100, host.You.Health);
            Assert.Equal((0, Arena.Stage.Playing), (host.You.Score, host.Arena.Now));
            Say_(new Message { Type = Say.Claim, By = me, Who = other, Gun = pistol, Damage = 1500 });     // too much, so it's only as much as the gun can do
            float most = pistol.Damage * pistol.Pellets * pistol.HeadShare;
            Assert.True(most >= 100 ? !host.You.IsAlive : host.You.Health >= 100 - most - 0.1f && host.You.Health < 100);
        }

        [Fact]
        public void Pellets_go_the_same_way_on_every_computer()
        {
            var gang = Duel("teams");
            var shot = new GunShot { Gun = GunCatalog.All.First(g => g.Kind == GunKind.Shotgun), Power = 1, Spread = 6, Eye = new Vector3(0, 30, 0), Way = Vector3.UnitZ, Eyes = new Vector3(0, 30, 0), Seed = 77 };
            string Ends(Arena arena, string id)
            {
                arena.Bullets.Marks.Clear();
                arena.Bullets.Fire(id, shot, false, new Rng(shot.Seed));
                return string.Join(" ", arena.Bullets.Marks.Where(m => m.Kind == MarkKind.Trail).Select(m => m.To.ToString("0.000")));
            }
            string one = Ends(gang.Host.Arena, gang.Host.You.Id);
            Assert.Contains(" ", one);
            Assert.Equal(one, Ends(gang.Mates[1].Arena, gang.Host.You.Id));
        }

        [Fact]
        public void One_bullet_stays_one_bullet()
        {
            var gang = Duel("one_bullet");
            var (host, guest) = (gang.Host, gang.Mates[1]);
            HeldGun Mine() => guest.You.Guns[0];
            HeldGun Known() => host.Arena.Find(guest.You.Id).Guns[0];
            Assert.Equal((1, 1), (Mine().Rounds, Known().Rounds));
            bool pressed = false;
            guest.Plays = a => { var t = new Trigger { Pressed = !pressed }; pressed = true; a.You.Pitch = 1.2f; return (default, t); };
            gang.Run(0.6);
            Assert.Equal((0, 0), (Mine().Rounds, Known().Rounds));
            gang.Run(6.5);
            Assert.Equal((1, 1), (Mine().Rounds, Known().Rounds));
        }
    }
}
