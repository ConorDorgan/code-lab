using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace FootRace.Tests
{
    /// <summary>The big pick-ups: each gets whoever ignores it, and there's a way out for whoever doesn't.</summary>
    public class PowerTests
    {
        private sealed class Loud : Show
        {
            public readonly List<string> Heard = new List<string>();
            public int Booms, Bolts, Finished;
            public override void Sound(string name) => Heard.Add(name);
            public override void Note(string title, string text = "") => Heard.Add(title);
            public override void Boom(Vector3 at, float reach) => Booms++;
            public override void Struck(Strike strike) => Bolts++;
            public override void Marker(bool finished) { if (finished) Finished++; }
        }

        private readonly Loud _show = new Loud();
        private readonly Race _race;
        private RunnerBody You => _race.You;
        private Dummy Dummy => _race.Dummies[0];

        public PowerTests() => _race = Make(_show, 1);

        private static Race Make(Show show, ulong seed, string course = null, bool fight = false)
        {
            var section = course == null ? CourseBot.Practice : CourseBot.Find(course);
            var race = new Race(CourseBuilder.Build(1, 1, 1, new[] { section }), CharacterStats.From(Array.Empty<UpgradeDef>()), show, seed, new RaceRules { Dogs = false, Boxes = false, FightBack = fight });
            for (int i = 0; i < 150; i++) race.Step(default); // nobody is safe any more
            return race;
        }

        private void Go(double seconds, Func<Orders> orders = null) { for (int i = 0; i < seconds * 60; i++) _race.Step(orders?.Invoke() ?? default); }

        private static ItemDef Item(string id) => Loot.Find(id);

        private void Use(string id)
        {
            _race.Hands.Give(Item(id));
            _race.Step(new Orders { Use = true });
        }

        /// <summary>The middle of the big first island, where there's room to run.</summary>
        private static Vector3 Middle(Race race)
        {
            var b = race.Run.Blocks.Where(x => x.Kind == PlatformKind.Solid).OrderByDescending(x => x.Width * x.Length).First();
            return new Vector3((float)b.X, (float)b.Y, (float)b.Z);
        }

        // ---------- Who gets what ----------

        [Fact]
        public void TheFurtherBehindTheBiggerTheThings()
        {
            float Share(float behind, Func<ItemDef, bool> of) => Loot.All.Where(of).Sum(i => Loot.Weight(i, behind, 50)) / Loot.All.Sum(i => Loot.Weight(i, behind, 50));
            bool Big(ItemDef i) => i.Id == Loot.Storm || i.Id == Loot.Meteors || i.Id == Loot.Chicken || i.Id == Loot.Potato || i.Id == Loot.Wave || i.Id == Loot.Rocket;
            Assert.Equal(0, Share(0, Big));
            Assert.InRange(Share(30, Big), 0.15f, 0.45f);
            Assert.InRange(Share(60, Big), 0.45f, 0.65f);
            Assert.Equal(Share(60, Big), Share(500, Big), 3);
            Assert.InRange(Share(0, i => i.Id == Loot.Trick || i.Id == Loot.Mirror), 0.2f, 0.4f);
            Assert.Equal(0, Loot.Weight(Item(Loot.Storm), 20, 50));
            Assert.Equal(0, Loot.Weight(Item(Loot.Rocket), 35, 50));
            Assert.Equal(Loot.All.Count, Loot.All.Select(i => i.Id).Distinct().Count());
        }

        [Fact]
        public void NobodyGetsSomethingTheyCannotUse()
        {
            var rng = new Rng(3);
            string[] others = { Loot.Storm, Loot.Meteors, Loot.Chicken, Loot.Potato, Loot.Wave, "swap" };
            for (int i = 0; i < 500; i++) Assert.DoesNotContain(Loot.Roll(rng, null, 100, Loot.All).Id, others);
            Assert.Null(Loot.Roll(rng, 0, 100, new[] { Item(Loot.Storm) })); // the leader, when there's nothing else
            Assert.Equal(Loot.Storm, Loot.Roll(rng, 80, 100, new[] { Item(Loot.Storm) }).Id);
        }

        [Fact]
        public void DistanceIsFromTheLeader()
        {
            Assert.Equal(_race.Dummies.Max(d => d.Position.Z) - You.Position.Z, _race.Powers.Behind.Value, 2);
            You.Place(new Vector3(0, 30, _race.Dummies.Max(d => d.Position.Z) + 10), Vector3.Zero);
            _race.Step(default);
            Assert.Equal(0, _race.Powers.Behind);
        }

        // ---------- The storm ----------

        /// <summary>Runs about under a storm and says how long they lasted, or null if they came through it.</summary>
        private static double? Under(string item, ulong seed, Func<double, Orders> orders)
        {
            var race = Make(new Loud(), seed);
            race.You.Place(Middle(race) - Vector3.UnitZ * 14, Vector3.Zero);
            for (int i = 0; i < 90; i++) race.Step(default);
            race.Powers.Cast(item, race.Dummies[0], race.You);
            for (int i = 0; i < 8 * 60; i++)
            {
                race.Step(orders(i / 60.0));
                if (race.You.IsDown) return i / 60.0;
            }
            return null;
        }

        [Fact]
        public void TheStormKillsWhoeverStandsStill()
        {
            for (ulong seed = 1; seed <= 20; seed++) Assert.InRange(Under(Loot.Storm, seed, t => default) ?? 99, 1.5, 3.5);
        }

        /// <summary>Round and round in a circle, or back and forth, changing direction before each bolt lands.</summary>
        [Fact]
        public void SomeoneWhoKeepsTurningLivesThroughIt()
        {
            int lived = Enumerable.Range(1, 40).Count(seed => Under(Loot.Storm, (ulong)seed, t => new Orders { Move = (int)(t / 0.7) % 2 == 0 ? Flat.UnitX : -Flat.UnitX }) == null);
            Assert.InRange(lived, 24, 40);
        }

        [Fact]
        public void RunningStraightOnIsNoEscape()
        {
            int died = 0;
            for (ulong seed = 1; seed <= 20; seed++)
                if (Under(Loot.Storm, seed, t => new Orders { Move = t % 8 < 3.6 ? Flat.UnitY : -Flat.UnitY }) != null) died++;
            Assert.InRange(died, 16, 20);
        }

        [Fact]
        public void TheStormStrikesAgainAndAgainAndThenLeaves()
        {
            _race.Powers.Cast(Loot.Storm, Dummy, You);
            int most = 0;
            double began = _race.Run.Time;
            while (_race.Powers.Barrages.Count > 0)
            {
                You.Effects.Shield(); // so it goes on to the end
                _race.Step(default);
                most = Math.Max(most, _show.Bolts);
            }
            Assert.InRange(_race.Run.Time - began, 5, 7);
            Go(1.5);
            Assert.InRange(_show.Bolts, 5, 9);
            Assert.Empty(_race.Powers.Strikes);
        }

        [Fact]
        public void YouCanCurseSomeoneAhead()
        {
            Use(Loot.Storm);
            Assert.Null(_race.Hands.InHand);
            Assert.Equal(Dummy, _race.Powers.Barrages.Single().Over); // in the middle of the view
            _race.Powers.Barrages.Clear();
            _race.Aim.Turn(2, 0);
            Use(Loot.Storm);
            Assert.Equal(_race.Dummies.Where(d => d.Position.Z > You.Position.Z).Min(d => d.Position.Z), _race.Powers.Barrages.Single().Over.Position.Z, 2); // or else the next dummy, who can be seen
            Go(4);
            Assert.Equal(1, _show.Finished);
            Assert.Contains("Got a dummy!", _show.Heard);
            Assert.Empty(_race.Powers.Barrages); // one each
        }

        [Fact]
        public void AShieldTakesABolt()
        {
            _race.Powers.Cast(Loot.Storm, Dummy, You);
            You.Effects.Shield();
            while (_show.Bolts < 1) _race.Step(default);
            Assert.False(You.IsDown);
            Assert.Equal(0, You.Effects.Shielded);
        }

        // ---------- Meteors ----------

        [Fact]
        public void MeteorsLandAllAroundAndHurt()
        {
            You.Place(Middle(_race), Vector3.Zero);
            Go(1.5);
            _race.Powers.Cast(Loot.Meteors, Dummy, You);
            int hits = You.Hits;
            for (int i = 0; i < 420; i++)
            {
                _race.Step(default);
                if (You.Health.Current < 100) { Assert.InRange(You.Health.Current, 59, 61); You.Health.Reset(); } // one takes 40
            }
            Assert.InRange(_show.Bolts, 10, 18);
            Assert.InRange(You.Hits - hits, 1, 5);
        }

        // ---------- The chicken ----------

        /// <summary>Sends one and stops when it's over. play gets the chicken.</summary>
        private void Chased(Func<Hunter, Orders> play)
        {
            You.Place(Middle(_race), Vector3.Zero);
            Go(1.5);
            _race.Powers.Cast(Loot.Chicken, Dummy, You);
            var h = _race.Powers.Hunters.Single();
            for (int i = 0; i < 900 && _race.Powers.Hunters.Contains(h); i++) _race.Step(play(h));
            Assert.DoesNotContain(h, _race.Powers.Hunters);
        }

        [Fact]
        public void TheChickenFindsWhoeverItIsAfter()
        {
            Chased(h => default);
            Assert.InRange(You.Health.Current, 40, 60);
            Assert.True(You.IsLimp);
            Assert.Equal(1, _show.Booms);
        }

        [Fact]
        public void SteppingAsideOnceItDivesIsEnough()
        {
            Chased(h => h.Dives ? new Orders { Move = Flat.UnitX } : default);
            Assert.Equal(100, You.Health.Current);
            Assert.Contains("Dodged it!", _show.Heard);
        }

        [Fact]
        public void ASwingSendsItBack()
        {
            Chased(h => new Orders { Shove = Vector3.Distance(h.At, You.Position) < 5 });
            Assert.Equal(100, You.Health.Current);
            var back = _race.Powers.Hunters.Single();
            Assert.Equal(Dummy, back.To);
            Go(8);
            Assert.True(Dummy.Hits > 0);
            Assert.Empty(_race.Powers.Hunters);
        }

        // ---------- The potato ----------

        [Fact]
        public void ThePotatoGoesOffInYourHands()
        {
            _race.Powers.Cast(Loot.Potato, Dummy, You);
            Go(Powers.PotatoTime - 0.2);
            Assert.Equal(100, You.Health.Current);
            Go(0.4);
            Assert.InRange(You.Health.Current, 20, 30);
        }

        [Fact]
        public void ItCanBePassedOn()
        {
            You.Place(Dummy.Position + Vector3.UnitX * 9, Vector3.Zero); // at the same checkpoint
            Go(1);
            _race.Powers.Cast(Loot.Potato, null, You);
            Go(1);
            You.Place(Dummy.Position + Vector3.UnitX * 1.5f, Vector3.Zero);
            Go(0.1);
            Assert.Equal(Dummy, _race.Powers.Spuds.Single().On);
            You.Place(Dummy.Position + Vector3.UnitX * 9, Vector3.Zero);
            Go(Powers.PotatoTime);
            Assert.Equal(100, You.Health.Current);
            Assert.InRange(Dummy.Hits, 1, 2);
            Assert.Contains("Got a dummy!", _show.Heard);
        }

        [Fact]
        public void ACheckpointPutsItOut()
        {
            _race.Powers.Cast(Loot.Potato, Dummy, You);
            Go(1);
            var flag = _race.Run.Blocks.First(b => b.Plan.IsCheckpoint && b.Z > You.Position.Z + 5);
            You.Place(new Vector3((float)flag.X + 8, (float)flag.Y + 0.1f, (float)flag.Z), Vector3.Zero);
            Go(0.5);
            Assert.Empty(_race.Powers.Spuds);
            Go(Powers.PotatoTime);
            Assert.Equal(100, You.Health.Current);
        }

        // ---------- The shockwave ----------

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheShockwaveTripsWhoeverDoesNotJump(bool jumps)
        {
            You.Place(Middle(_race) - Vector3.UnitZ * 10, Vector3.Zero);
            Go(1.5);
            var behind = new Dummy("behind", _race.Run.Blocks[0]);
            behind.Body.Position = You.Position - Vector3.UnitZ * 40;
            _race.Powers.Cast(Loot.Wave, behind, null);
            var w = _race.Powers.Surges.Single();
            bool warned = false, limp = false;
            for (int i = 0; i < 180; i++)
            {
                bool now = _race.Powers.Danger is Threat t && t.Item == Loot.Wave && t.Urgent;
                warned |= now;
                _race.Step(new Orders { Jump = jumps && now, JumpHeld = true });
                limp |= You.IsLimp;
            }
            Assert.True(warned);
            Assert.Equal(!jumps, limp);
            Assert.Equal(jumps, _show.Heard.Contains("Jumped it!"));
        }

        [Fact]
        public void ItLeavesTheOneWhoSentItAlone()
        {
            Use(Loot.Wave);
            Go(6);
            Assert.Equal(100, You.Health.Current);
            Assert.True(Dummy.Hits > 0);
            Assert.Empty(_race.Powers.Surges);
        }

        // ---------- The rocket ----------

        public static IEnumerable<object[]> Courses => CourseBot.Library.Select(s => new object[] { s.Id });

        /// <summary>From every platform of every course: it lands on something solid, behind the leader, and they're still running afterwards.</summary>
        [Theory]
        [MemberData(nameof(Courses))]
        public void ARocketAlwaysLandsSomewhereSafe(string course)
        {
            int flown = 0;
            for (int n = 0; ; n++)
            {
                var race = Make(new Show(), 1, course);
                var from = race.Run.Blocks.Where(b => b.Kind != PlatformKind.Wall).ElementAtOrDefault(n * 2);
                if (from == null) break;
                race.You.Place(new Vector3((float)from.X, (float)from.Y + 0.05f, (float)from.Z), Vector3.Zero);
                float leader = race.Dummies.Max(d => d.Position.Z), start = race.You.Position.Z;
                if (!race.Powers.Use(Loot.Rocket)) continue;
                flown++;
                float top = float.MinValue;
                for (int i = 0; i < 600 && race.You.IsRiding; i++) { race.Step(default); top = Math.Max(top, race.You.Position.Y); }
                Assert.False(race.You.IsRiding);
                Assert.InRange(race.You.Position.Z - start, Powers.RideLeast, Powers.RideFurthest + 1);
                if (leader > start + Powers.RideLeast) Assert.True(race.You.Position.Z < leader);
                for (int i = 0; i < 45; i++) race.Step(new Orders { Move = Flat.Zero });
                Assert.False(race.You.IsDown, $"fell after landing from platform {n * 2}");
                Assert.NotNull(race.You.Standing);
                Assert.False(race.You.Done);
                Assert.Equal(100, race.You.Health.Current);
            }
            Assert.True(flown > 2, $"only {flown} flights");
        }

        // ---------- For the leader ----------

        [Fact]
        public void ATrickBoxPunchesWhoeverOpensIt()
        {
            You.Place(Middle(_race), Vector3.Zero);
            Go(1.5);
            Use(Loot.Trick);
            var box = _race.Pickups.Peels.Single();
            Assert.True(box.IsBox);
            Go(2);
            Assert.Single(_race.Pickups.Peels); // it's out of their own way
            var was = box.Rule.Position;
            You.Place(was + Vector3.UnitZ * -3, Vector3.Zero);
            Go(1, () => new Orders { Move = Flat.UnitY });
            Assert.Empty(_race.Pickups.Peels);
            Assert.InRange(You.Health.Current, 70, 80);
            Assert.True(You.IsLimp);
            Assert.Contains("trick_spring", _show.Heard);
        }

        [Theory]
        [InlineData(Loot.Storm)]
        [InlineData(Loot.Meteors)]
        [InlineData(Loot.Chicken)]
        [InlineData(Loot.Potato)]
        public void AMirrorSendsTheNextCurseBack(string item)
        {
            Use(Loot.Mirror);
            Assert.True(You.HasMirror);
            _race.Powers.Cast(item, Dummy, You);
            Assert.False(You.HasMirror);
            Go(10);
            Assert.Equal(100, You.Health.Current);
            Assert.True(Dummy.Hits > 0);
        }

        [Fact]
        public void AMirrorRunsOut()
        {
            Use(Loot.Mirror);
            Go(Powers.MirrorTime + 0.1);
            Assert.False(You.HasMirror);
        }

        // ---------- Dummies ----------

        [Fact]
        public void DummiesOnlyFightBackIfTheRulesSaySo()
        {
            foreach (bool fight in new[] { false, true })
            {
                var race = Make(new Show(), 5, fight: fight);
                race.You.Place(new Vector3(0, race.Dummies[0].Position.Y + 0.1f, race.Dummies[0].Position.Z + 12), Vector3.Zero);
                int seen = 0;
                for (int i = 0; i < 20 * 60; i++)
                {
                    race.Step(new Orders { Move = i % 60 < 30 ? Flat.UnitX : -Flat.UnitX });
                    if (race.Powers.Danger != null) seen++;
                }
                Assert.Equal(fight, seen > 0);
            }
            var setup = new MatchSetup();
            Assert.False(setup.Rules().FightBack);
            setup[MatchSetup.Dials.First(d => d.Id == "fight_back")] = 1;
            Assert.True(setup.Rules().FightBack);
            Assert.False(setup.KeepsBestTimes);
        }
    }
}
