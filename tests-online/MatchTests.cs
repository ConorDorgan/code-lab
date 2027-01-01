using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Online.Tests
{
    public class OnlineMatchTests
    {
        /// <summary>Puts them on the finish, so they cross it on their next tick.</summary>
        private static void Finish(Friend f)
        {
            var end = f.Race.Run.Blocks.Last();
            f.Race.You.Place(new Vector3((float)end.X, (float)end.Y + 0.02f, (float)end.Z), Vector3.Zero);
        }

        [Fact]
        public void AWholeMatchStaysInStep()
        {
            var party = new Party(8, n => { n.Lost = 0.1; n.Jitter = 0.1; });
            // whichever order they were picked in, everyone plays them from the easiest up
            party.Host.Setup[MatchSetup.Dials.First(d => d.Id == "speed")] = 150;
            party.Host.Setup[MatchSetup.Dials.First(d => d.Id == "view")] = (float)ViewRule.First;
            party.Begin("skyscraper", "practice", "leap_of_faith");
            Assert.All(party.Friends, f => Assert.Equal(ViewRule.First, f.Match.Setup.View)); // everyone looks the host's way
            for (int race = 0; race < 3; race++)
            {
                Assert.True(party.Until(() => party.Friends.All(f => f.Goes == race + 1 && f.Match.Now == OnlineMatch.Phase.Racing && f.Race.StartsIn <= 0), 30));
                Assert.All(party.Friends, f => Assert.Equal(new[] { "practice", "leap_of_faith", "skyscraper" }[race], f.Match.Course.Id));
                Assert.All(party.Friends, f => Assert.True(f.Race.You.Motor.Stats.MoveSpeed > CharacterStats.From(Array.Empty<UpgradeDef>()).MoveSpeed * 1.4f));
                foreach (var f in party.Friends) { Finish(f); party.Run(0.4); }
                Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now != OnlineMatch.Phase.Racing), 5));
            }
            Assert.All(party.Friends, f => Assert.Equal(OnlineMatch.Phase.Over, f.Match.Now));
            Assert.Equal(new[] { 40, 32, 24, 20, 16, 12, 8, 8 }, party.Host.Match.Table.Select(p => p.Points)); // the last course counts double
            string Table(Friend f) => string.Join(" ", f.Match.Table.Select(p => $"{p.Id}:{p.Points}:{string.Join(",", p.Times)}"));
            Assert.Single(party.Friends.Select(Table).Distinct());
            party.Run(1);
            Assert.All(party.Friends, f => Assert.Equal(LobbyStatus.Waiting, f.Room.Status)); // ready for another

            foreach (var f in party.Friends) f.Goes = 0;
            party.Begin("practice");
            Assert.All(party.Friends, f => Assert.Equal((0, OnlineMatch.Phase.Racing), (f.Match.Race, f.Match.Now)));
        }

        [Fact]
        public void EveryFinishCountsOnABadConnection()
        {
            for (int n = 0; n < 8; n++)
            {
                var party = new Party(8, x => { x.Lost = 0.3; x.Delay = 0.1 * n; x.Jitter = 0.6; });
                party.Run(3);
                party.Begin().Racing();
                foreach (var f in party.Friends) Finish(f);
                Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Over), 20), $"match {n}"); // what's lost takes seconds to send again at worst, but it's far sooner than the 45 when stragglers are stopped
            }
        }

        [Fact]
        public void GlassBreaksForEveryone()
        {
            var party = new Party(3).Begin("crystal_cavern").Racing();
            Assert.Single(party.Friends.Select(f => f.Race.Course.Seed).Distinct()); // so the same panes hold
            var breaker = party.Friends[1].Race;
            var pane = breaker.Run.Blocks.First(b => !b.Isnt(TrapKind.Glass) && !Traps.Holds(b.Is, breaker.Course.Seed));
            breaker.You.Place(pane.Plan.Top + System.Numerics.Vector3.UnitY * 0.5f, System.Numerics.Vector3.Zero);
            party.Run(2);
            Assert.All(party.Friends, f => Assert.Equal(pane.Phase, Assert.Single(f.Race.Run.Blocks.Where(b => !b.Isnt(TrapKind.Glass) && b.IsGone)).Phase));
        }

        [Fact]
        public void EveryoneStartsTogether()
        {
            var party = new Party(4, n => { n.Delay = 0.1; n.Jitter = 0; }).Begin();
            party.Run(1);
            var times = party.Friends.Select(f => f.Race.Run.Time).ToList();
            Assert.InRange(times.Max() - times.Min(), 0, 0.04);
            // Nobody can move before the start.
            foreach (var f in party.Friends) f.Plays = _ => new Orders { Move = new System.Numerics.Vector2(0, 1), Jump = true };
            var before = party.Friends.Select(f => f.Race.You.Position.Z).ToList();
            party.Until(() => party.Host.Race.StartsIn < 0.3, 5);
            Assert.Equal(before, party.Friends.Select(f => f.Race.You.Position.Z));
            party.Run(1.5);
            Assert.All(party.Friends, f => Assert.True(f.Race.You.Position.Z > before[0] + 3));
        }

        [Fact]
        public void StragglersAreStoppedAndGetNothing()
        {
            var party = new Party(3).Begin("practice", "skyscraper").Racing();
            Finish(party.Friends[1]);
            party.Run(1);
            Assert.InRange(party.Host.Match.TimeLeft.Value, 43, 45);
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Results), 46));
            foreach (var f in party.Friends)
            {
                Assert.Equal(new[] { 0, 10, 0 }, f.Match.Players.Select(p => p.Points));
                Assert.Null(f.Match.Players[0].Times[0]);
            }
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Race == 1 && f.Match.Now == OnlineMatch.Phase.Racing), 15));
        }

        private static string Kits(Friend f) => string.Join(" ", f.Match.Players.Select(p => $"{p.Id}:{string.Join(",", p.Kit.Has.Select(u => u.Id))}"));
        private static string Offers(Friend f) => string.Join(" ", f.Match.Players.Select(p => $"{p.Id}:{string.Join(",", p.Kit.Offer?.Select(u => u.Id) ?? new string[0])}"));

        [Fact]
        public void EveryoneSeesTheSameUpgrades()
        {
            var party = new Party(6, n => { n.Lost = 0.15; n.Jitter = 0.15; });
            foreach (var f in party.Friends) f.Picks = _ => null;
            party.Begin("practice", "skyscraper", "leap_of_faith");
            for (int race = 0; race < 2; race++)
            {
                party.Racing();
                foreach (var f in party.Friends) { Finish(f); party.Run(0.3); }
                Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Results), 6));
                Assert.Single(party.Friends.Select(Offers).Distinct());
                Assert.All(party.Host.Match.Players, p => Assert.Equal(3, p.Kit.Offer.Count));
                foreach (var f in party.Friends) f.Picks = x => x.Room.Me % 3;
                Assert.True(party.Until(() => party.Friends.All(f => f.Match.Race == race + 1 && f.Match.Now == OnlineMatch.Phase.Racing), 15));
                foreach (var f in party.Friends) f.Picks = _ => null;
                Assert.Single(party.Friends.Select(Kits).Distinct());
                Assert.All(party.Host.Match.Players, p => Assert.Equal(race + 1, p.Kit.Has.Count));
            }
            // Everyone runs with their own, and is seen with them.
            foreach (var f in party.Friends)
            {
                Assert.Equal(f.Match.Setup.Stats(f.Match.You.Kit.Has).MoveSpeed, f.Race.You.Motor.Stats.MoveSpeed);
                foreach (var g in f.Race.Ghosts)
                    Assert.Equal(party.Friends.First(x => x.Room.Me == g.Id).Race.You.Health.Most, g.Health.Most);
            }
        }

        [Fact]
        public void WhoeverDoesNotPickGetsOneAtRandom()
        {
            var party = new Party(3).Begin("practice", "skyscraper").Racing();
            party.Friends[1].Picks = _ => null;
            party.Friends[2].Picks = _ => 9; // no such upgrade
            foreach (var f in party.Friends) Finish(f);
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Results), 5));
            party.Run(OnlineMatch.PickTime - 2);
            Assert.All(party.Friends, f => Assert.Equal(new[] { 1, 0, 0 }, f.Match.Players.Select(p => p.Kit.Has.Count)));
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Race == 1), 5));
            Assert.All(party.Friends, f => Assert.All(f.Match.Players, p => Assert.Single(p.Kit.Has)));
            Assert.Single(party.Friends.Select(Kits).Distinct());
        }

        [Fact]
        public void NobodyWaitsForSomeoneWhoLeftWithoutPicking()
        {
            var party = new Party(3).Begin("practice", "skyscraper").Racing();
            var gone = party.Friends[2];
            gone.Picks = _ => null;
            foreach (var f in party.Friends) Finish(f);
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Results), 5));
            party.Run(6);
            Assert.True(party.Host.Match.Picking);
            gone.Room.Leave();
            party.Friends.Remove(gone);
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Race == 1), 5));
        }

        [Fact]
        public void WithUpgradesOffThereIsNothingToPick()
        {
            var party = new Party(2);
            party.Host.Setup[MatchSetup.Dials.First(d => d.Id == "upgrades")] = 0;
            party.Begin("practice", "skyscraper").Racing();
            foreach (var f in party.Friends) Finish(f);
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Results), 5));
            Assert.All(party.Friends, f => Assert.False(f.Match.Picking));
            Assert.InRange(party.Host.Match.NextIn, 9, 10);
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Race == 1), 12));
        }

        [Fact]
        public void SomeoneWhoNeverLoadsDoesNotHoldEveryoneUp()
        {
            var party = new Party(3);
            party.Friends[2].Wire.Unplugged = true;
            party.Host.Room.Begin();
            party.Run(5);
            Assert.Equal(OnlineMatch.Phase.Loading, party.Host.Match.Now);
            Assert.True(party.Until(() => party.Friends.Take(2).All(f => f.Match.Now == OnlineMatch.Phase.Racing), 25));
        }

        [Fact]
        public void LeavingWhileLoadingRacingAndOnTheResults()
        {
            var party = new Party(6);
            party.Friends[5].Wire.Unplugged = true; // so the course is still loading
            party.Host.Room.Begin();
            party.Run(1);
            Assert.Equal(OnlineMatch.Phase.Loading, party.Host.Match.Now);
            party.Friends[5].Room.Leave();
            party.Friends[4].Room.Leave();
            party.Friends.RemoveRange(4, 2);
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Racing), 27));

            party.Racing();
            var gone = party.Friends[3];
            gone.Room.Leave();
            party.Friends.Remove(gone);
            party.Run(1);
            Assert.All(party.Friends, f => Assert.True(f.Race.Ghosts.Single(g => g.Id == 4).HasLeft));
            foreach (var f in party.Friends) Finish(f); // the race doesn't wait for whoever left
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Over), 5));
            Assert.All(party.Friends, f => Assert.Equal(3, f.Match.Present.Count()));

            party.Run(1);
            party.Host.Setup.Courses.Add("skyscraper");
            foreach (var f in party.Friends) f.Goes = 0;
            party.Begin();
            foreach (var f in party.Friends) Finish(f);
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Results), 9));
            party.Friends[2].Room.Leave();
            party.Friends.RemoveAt(2);
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Race == 1 && f.Match.Now == OnlineMatch.Phase.Racing), 15));
            Assert.All(party.Friends, f => Assert.Single(f.Race.Ghosts, g => !g.HasLeft));

            party.Host.Room.Leave();
            party.Run(1);
            Assert.Equal("The host closed the room.", party.Friends[1].Room.Problem);
        }

        [Fact]
        public void AnAnswerForTheLastCourseIsIgnored()
        {
            var party = new Party(2).Begin("practice", "skyscraper");
            var f = party.Friends[1];
            foreach (var x in party.Friends) Finish(x);
            Assert.True(party.Until(() => party.Friends.All(x => x.Match.Race == 1 && x.Match.Now == OnlineMatch.Phase.Racing), 25));
            f.Room.Send(new Message { Type = Say.Done, Race = 0, Time = 1 });
            f.Room.Send(new Message { Type = Say.Hit, Race = 0, To = Room.HostId, Damage = 50 });
            party.Racing();
            Assert.Null(party.Host.Match.TimeLeft);
            Assert.Equal(party.Host.Race.You.Health.Most, party.Host.Race.You.Health.Current);
        }
    }

    public class OnlineRaceTests
    {
        private static void Put(Friend f, Vector3 at) => f.Race.You.Place(at, Vector3.Zero);

        /// <summary>Two friends on the start, `apart` metres from each other, one facing the other.</summary>
        private static (Party, Friend, Friend) Pair(float apart, Action<PretendNet> net = null)
        {
            var party = new Party(2, net).Begin().Racing();
            var middle = party.Host.Race.Course.Platforms[0].Top;
            Put(party.Host, middle - Vector3.UnitZ * apart / 2);
            Put(party.Friends[1], middle + Vector3.UnitZ * apart / 2);
            party.Run(1);
            return (party, party.Host, party.Friends[1]);
        }

        private static void Once(Party party, Friend f, Func<Orders> orders)
        {
            bool done = false;
            f.Plays = _ => { if (done) return default; done = true; return orders(); };
            party.Run(0.1);
            f.Plays = _ => default;
        }

        private static ItemDef Item(string id) => ItemCatalog.All.First(i => i.Id == id);
        private static void LookAt(Friend f, Vector3 at)
        {
            for (int i = 0; i < 4; i++)
            {
                var (eye, way) = f.Race.Aim.View(f.Race.You.Position);
                var to = Vector3.Normalize(at - eye);
                f.Race.Aim.Turn((float)(Math.Atan2(to.X, to.Z) - Math.Atan2(way.X, way.Z)), (float)(Math.Asin(way.Y) - Math.Asin(to.Y)));
            }
        }

        [Fact]
        public void GhostsFollowTheirRunnersSmoothly()
        {
            var party = new Party(3, n => { n.Lost = 0.2; n.Jitter = 0.08; }).Begin().Racing();
            party.Host.Plays = f => new Orders { Move = new System.Numerics.Vector2((float)Math.Sin(f.Race.Run.Time * 2), 0) };
            party.Run(1);
            var past = new List<(double, Vector3)>();
            float worst = 0, jump = 0;
            Vector3? before = null;
            for (int i = 0; i < 600; i++)
            {
                party.Run(1 / 60.0);
                past.Add((party.Net.Now, party.Host.Race.You.Position));
                var shown = party.Friends[2].Ghost(party.Host).Position;
                if (i < 60) continue;
                worst = Math.Max(worst, past.Where(p => p.Item1 > party.Net.Now - 0.5).Min(p => Vector3.Distance(p.Item2, shown)));
                if (before is Vector3 b) jump = Math.Max(jump, Vector3.Distance(b, shown));
                before = shown;
            }
            Assert.InRange(worst, 0, 0.25f);  // where they really were, a moment ago
            Assert.InRange(jump, 0.01f, 0.4f); // 8 m a second is 0.13 m a tick
        }

        [Fact]
        public void AShoveIsFeltByWhoeverItHits()
        {
            var (party, a, b) = Pair(1.6f);
            var was = b.Race.You.Position;
            LookAt(a, b.Race.You.Position + Vector3.UnitY);
            Once(party, a, () => new Orders { Shove = true });
            party.Run(0.4);
            Assert.True(b.Race.You.IsLimp);
            Assert.True(a.Ghost(b).IsLimp); // so they tumble on both computers
            Assert.True(b.Race.You.Position.Z > was.Z + 1);
            Assert.InRange(b.Race.You.Health.Current, 90, 99);
            Assert.Equal(b.Race.You.Health.Current / b.Race.You.Health.Most, a.Ghost(b).Health.Current / a.Ghost(b).Health.Most, 2);
            Assert.Equal(100, a.Race.You.Health.Current);
            Assert.Contains("hurt", b.Show.Heard);
            Assert.Equal(1, b.Ghost(a).Swings); // and the chicken is seen and heard
            Assert.Contains("smack_whoosh", b.Show.Heard);
            Assert.Contains("smack_squeak", b.Show.Heard);
            Assert.Equal(1, a.Show.Heard.Count(s => s == "smack_squeak"));
        }

        [Fact]
        public void ALassoTripsAFriendAndEveryoneSeesIt()
        {
            var party = new Party(3).Begin().Racing();
            var (a, b, c) = (party.Host, party.Friends[1], party.Friends[2]);
            var middle = a.Race.Course.Platforms[0].Top;
            Put(a, middle - Vector3.UnitZ * 4);
            Put(b, middle + Vector3.UnitZ * 4);
            Put(c, middle + Vector3.UnitX * 6);
            party.Run(3);
            LookAt(a, b.Race.You.Position + Vector3.UnitY);
            Assert.Equal(a.Ghost(b), a.Race.Lassos.Target);
            bool seen = false, caught = false, limp = false;
            Once(party, a, () => new Orders { Lasso = true });
            for (int i = 0; i < 60; i++)
            {
                party.Run(1 / 60.0);
                var rope = c.Race.Lassos.Of(c.Ghost(a));
                seen |= rope != null && rope.To == c.Ghost(b) && rope.State == LassoThrow.Phase.Flying;
                caught |= rope != null && rope.State == LassoThrow.Phase.Caught;
                limp |= b.Race.You.IsLimp;
            }
            Assert.True(seen);
            Assert.True(caught);
            Assert.True(limp);
            Assert.True(b.Race.You.Position.Z < middle.Z + 3.5f); // pulled over towards a
            Assert.InRange(b.Race.You.Health.Current, 90, 99);
            Assert.False(c.Race.You.IsLimp);
            Assert.Contains("lasso_throw", c.Show.Heard);
            Assert.Contains("lasso_catch", b.Show.Heard);
            Assert.Contains(b.Show.Heard, s => s.EndsWith("lassoed you!"));
            Assert.DoesNotContain(c.Show.Heard, s => s.EndsWith("lassoed you!"));
            Assert.Empty(c.Race.Lassos.Throws); // and the rope is gone afterwards
        }

        [Fact]
        public void AFriendsShieldStopsALasso()
        {
            var (party, a, b) = Pair(6);
            party.Run(2);
            LookAt(a, b.Race.You.Position + Vector3.UnitY);
            b.Race.You.Effects.Shield(); // too late for a to have seen it
            Once(party, a, () => new Orders { Lasso = true });
            party.Run(1);
            Assert.False(b.Race.You.IsLimp);
            Assert.Equal(100, b.Race.You.Health.Current);
            Assert.DoesNotContain(b.Show.Heard, s => s.EndsWith("lassoed you!"));
        }

        [Fact]
        public void TheirOwnShieldDecides()
        {
            var (party, a, b) = Pair(1.6f);
            LookAt(a, b.Race.You.Position + Vector3.UnitY);
            var was = b.Race.You.Position;
            // The shield goes up just before the shove arrives, so the shover hasn't seen it.
            b.Race.You.Effects.Shield();
            Once(party, a, () => new Orders { Shove = true });
            party.Run(0.4);
            Assert.InRange(Vector3.Distance(was, b.Race.You.Position), 0, 0.05f);
            Assert.Equal(0, b.Race.You.Effects.Shielded);

            // This one has been seen, and pops all the same.
            party.Run(2);
            b.Race.You.Effects.Shield();
            party.Run(0.5);
            Assert.True(a.Ghost(b).Effects.Shielded > 0);
            Once(party, a, () => new Orders { Shove = true });
            party.Run(0.4);
            Assert.Equal(0, b.Race.You.Effects.Shielded);
            Assert.InRange(Vector3.Distance(was, b.Race.You.Position), 0, 0.05f);
        }

        [Fact]
        public void PistolHitsAcrossTheNetwork()
        {
            var (party, a, b) = Pair(8);
            a.Race.Hands.Give(Item("pistol"));
            LookAt(a, WeaponRules.Middle(a.Ghost(b).Body));
            for (int i = 0; i < 6; i++) { Once(party, a, () => new Orders { Use = true }); party.Run(0.4); }
            Assert.InRange(b.Race.You.Health.Current, 1, 90);
            Assert.Contains("pistol", a.Race.Hands.InHand?.Item.Id ?? "pistol");
        }

        [Fact]
        public void FreezeSwapHornFistAndBanana()
        {
            var (party, a, b) = Pair(3);
            LookAt(a, WeaponRules.Middle(a.Ghost(b).Body));
            void Use(string id) { a.Race.Hands.Give(Item(id)); Once(party, a, () => new Orders { Use = true }); party.Run(0.3); }

            Use("freeze_ray");
            Assert.InRange(b.Race.You.Effects.Frozen, 0.8f, 1.5f);
            Assert.True(a.Ghost(b).Effects.Frozen > 0);
            party.Run(4);

            b.Race.Hands.Give(Item("bow"));
            party.Run(0.3);
            Assert.Equal("bow", a.Ghost(b).Item.Id);
            Use("air_horn");
            Assert.Null(b.Race.Hands.InHand);
            Assert.Contains("air_horn", b.Show.Heard);
            party.Run(3);

            Vector3 mine = a.Race.You.Position, theirs = b.Race.You.Position;
            Use("swap");
            Assert.InRange(Vector3.Distance(a.Race.You.Position, theirs), 0, 0.3f);
            Assert.InRange(Vector3.Distance(b.Race.You.Position, mine), 0, 0.3f);
            party.Run(3);

            Put(a, b.Race.You.Position - Vector3.UnitZ * 2);
            party.Run(1);
            Use("giant_fist");
            Assert.InRange(b.Race.You.Health.Current, 60, 85);
            party.Run(4);

            // The peel is behind the thrower on both computers. Whoever steps on it slips, and it goes from both.
            a.Race.You.Face(new System.Numerics.Vector2(0, 1));
            Use("banana");
            party.Run(1);
            var peel = b.Race.Pickups.Peels.Single();
            Assert.InRange(Vector3.Distance(peel.Rule.Position, a.Race.Pickups.Peels.Single().Rule.Position), 0, 0.1f);
            Put(b, peel.Rule.Position);
            party.Run(0.5);
            Assert.Contains("banana_slip", b.Show.Heard);
            Assert.Empty(a.Race.Pickups.Peels);
            Assert.Empty(b.Race.Pickups.Peels);
        }

        [Fact]
        public void SwappingWithSomeoneLimpPutsBothInTheRightPlace()
        {
            var (party, a, b) = Pair(4);
            b.Race.You.Take(new ShoveHit { TargetId = "you", Knockback = new Vector3(0, 6, 8), Damage = 5 });
            party.Run(0.25);
            Assert.True(b.Race.You.IsLimp && a.Ghost(b).IsLimp);
            var mine = a.Race.You.Position;
            a.Race.Hands.Give(Item("swap"));
            LookAt(a, WeaponRules.Middle(a.Ghost(b).Body));
            Once(party, a, () => new Orders { Use = true });
            party.Run(0.4);
            Assert.InRange(Vector3.Distance(a.Race.You.Position, mine), 2, 12);
            Assert.True(Vector3.Distance(b.Race.You.Position, mine) < 1.5f, $"{b.Race.You.Position} should be by {mine}");
            party.Run(2);
            Assert.False(b.Race.You.IsLimp || a.Ghost(b).IsLimp);
            Assert.InRange(Vector3.Distance(a.Ghost(b).Position, b.Race.You.Position), 0, 0.1f);
        }

        [Fact]
        public void ARopeSpearDragsThemIn()
        {
            var (party, a, b) = Pair(9);
            a.Race.Hands.Give(Item("rope_spear"));
            LookAt(a, WeaponRules.Middle(a.Ghost(b).Body));
            a.Plays = _ => new Orders { UseHeld = true };
            party.Run(0.8);
            Assert.Equal(1, a.Race.Hands.Drawn);
            Assert.Equal(1, b.Ghost(a).Drawn); // and they can see it coming
            LookAt(a, WeaponRules.Middle(a.Ghost(b).Body));
            a.Plays = _ => default;
            party.Run(0.1);
            Assert.Null(Assert.Single(b.Race.Shots.Ropes).To); // still in the air
            Assert.Equal(1, b.Ghost(a).Shots);
            party.Run(0.3);
            Assert.Equal(b.Race.You, Assert.Single(b.Race.Shots.Ropes).To);
            bool limp = false, seen = false;
            for (int i = 0; i < 150; i++)
            {
                party.Run(1 / 60.0);
                limp |= b.Race.You.IsLimp;
                seen |= a.Ghost(b).IsLimp;
            }
            Assert.True(limp && seen); // dragged along on both computers
            Assert.InRange(Vector3.Distance(a.Race.You.Position, b.Race.You.Position), 0, 4.5f);
            Assert.Empty(b.Race.Shots.Ropes);
        }

        [Fact]
        public void AFriendsHookUmbrellaAndBounceAreSeen()
        {
            var party = new Party(2);
            var (a, b) = (party.Host, party.Friends[1]);
            // Give both of them the abilities, whatever the draft would have offered.
            string[] ids = { "grappling_hook", "umbrella", "trampoline_butt" };
            foreach (var f in party.Friends) f.Extra = UpgradeCatalog.All.Where(u => ids.Contains(u.Id)).ToList();
            party.Begin().Racing();
            party.Run(1);
            var start = a.Race.You.Position;

            LookAt(a, start + new Vector3(0, 1.5f, 20));
            Once(party, a, () => new Orders { Hook = true });
            bool hooked = false;
            for (int i = 0; i < 30; i++) { party.Run(1 / 60.0); hooked |= b.Ghost(a).HookedTo != null; }
            Assert.True(hooked);
            Assert.Contains("rope_pull", a.Show.Heard);
            party.Run(3);
            Assert.True(a.Race.You.Position.Z > start.Z + 3);
            Assert.Null(b.Ghost(a).HookedTo);

            // Dropped from high up next to b: the umbrella opens while jump is held, and landing without it throws b.
            Put(b, start);
            party.Run(0.5);
            Put(a, start + new Vector3(1, 6, 0));
            a.Plays = _ => new Orders { JumpHeld = true };
            bool glides = false;
            for (int i = 0; i < 40; i++) { party.Run(1 / 60.0); glides |= b.Ghost(a).IsGliding; }
            Assert.True(glides);
            Put(a, start + new Vector3(1, 6, 0));
            a.Plays = _ => default;
            bool limp = false;
            for (int i = 0; i < 120; i++) { party.Run(1 / 60.0); limp |= b.Race.You.IsLimp; }
            Assert.Contains("balloon_up", a.Show.Heard);
            Assert.True(limp);
        }

        [Fact]
        public void AFriendOnACrumblingPlatformBreaksItForEveryone()
        {
            var party = new Party(2).Begin().Racing();
            var plank = party.Host.Race.Run.Blocks.First(b => b.Kind == PlatformKind.Crumbling);
            Put(party.Host, new Vector3((float)plank.X, (float)plank.Y + 0.02f, (float)plank.Z));
            var theirs = party.Friends[1].Race.Run.Blocks[party.Host.Race.Run.Blocks.IndexOf(plank)];
            Assert.True(party.Until(() => theirs.IsGone, 3));
        }

        [Fact]
        public void AComputerThatStopsForAMomentCatchesUp()
        {
            var party = new Party(2).Begin().Racing();
            var b = party.Friends[1];
            b.Asleep = true;
            party.Run(6);
            Assert.True(party.Host.Ghost(b).Body.ImmuneUntil > party.Host.Race.Run.Time); // can't be hit while they can't answer
            b.Asleep = false;
            party.Run(0.5);
            Assert.InRange(Math.Abs(b.Race.Run.Time - party.Host.Race.Run.Time), 0, 0.05);
            Assert.Equal(LobbyStatus.Racing, b.Room.Status);
            party.Host.Plays = _ => new Orders { Move = new System.Numerics.Vector2(1, 0) };
            party.Run(0.5);
            Assert.InRange(Vector3.Distance(b.Ghost(party.Host).Position, party.Host.Race.You.Position), 0, 3);
        }

        [Fact]
        public void TrafficForEightIsSmall()
        {
            var party = new Party(8).Begin().Racing();
            long before = party.Net.Bytes;
            party.Run(10);
            Assert.InRange((party.Net.Bytes - before) / 10, 1000, 150000); // bytes a second through the host for everyone together: about a megabit for the host to send
        }
    }
}
