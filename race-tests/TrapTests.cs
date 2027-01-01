using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>Every kind of obstacle, on a course made for it: whom it hits, whom it misses and what it does to the floor.</summary>
    public class TrapTests
    {
        private sealed class Ears : Show
        {
            public readonly List<string> Heard = new List<string>();
            public override void Sound(string name) => Heard.Add(name);
        }

        /// <summary>A start, a platform 20 m wide and long with its middle 20 m on, and whatever's on it.</summary>
        private static Race On(string traps, out Ears ears, ulong seed = 1, string piece = "piece solid 0 0 20 20 20")
        {
            var section = SectionText.Parse($"section t 1 T\n{piece}\n{(traps == "" ? "" : Whole(traps))}\npiece solid 0 0 60 20 20\nexit 0 0 75")[0];
            return new Race(CourseBuilder.Build(seed, 1, 1, new[] { section }), CharacterStats.From(Array.Empty<UpgradeDef>()), ears = new Ears(), 1, new RaceRules { Boxes = false, Dummies = false });
        }

        /// <summary>A trap's line with what was left off the end: a period of 1 and no shift.</summary>
        private static string Whole(string trap)
        {
            var words = trap.Split(' ').ToList();
            while (words.Count < 11) words.Add(words.Count == 9 ? "1" : "0");
            return string.Join(" ", words);
        }

        private static Vector3 Middle(Race race) => race.Run.Blocks[1].Plan.Top;

        /// <summary>Puts the runner on it, this far from its middle, and keeps them there. How many times it hurt them.</summary>
        private static int Hits(string traps, Vector3 at, double seconds = 15, Orders orders = default)
        {
            var race = On(traps, out _);
            int hits = 0;
            for (int i = 0; i < seconds * 60; i++)
            {
                // Put back once it's over being hit, as that gives a moment's peace.
                if (i % 100 == 0) race.You.Place(Middle(race) + at + Vector3.UnitY * 0.01f, Vector3.Zero);
                int before = race.You.Hits;
                race.Step(orders);
                hits += race.You.Hits - before;
            }
            return hits;
        }

        [Theory]
        [InlineData("sweeper 0 .4 0 6 2 0 0 4", 4, 0, 8, 0)]
        [InlineData("stomper 0 0 0 4 4 0 0 2.5", 1, 1, 4, 0)]
        [InlineData("saw 0 .35 0 4 0 1 0 2.5", 2, 0, 0, 3)]
        [InlineData("spikes 0 0 0 4 4 .4 0 2.4", 1, 1, 4, 0)]
        [InlineData("flame -5 .7 0 8 0 .5 0 2.2", 0, 0, 0, 2)]
        [InlineData("cannon -11 .8 0 24 0 11 .7 2", 0, 0, 0, 2.5)]
        [InlineData("boulder 0 1.3 9 0 -18 8 1.35 3", 0, 0, 3, 0)]
        [InlineData("geyser 0 -6 0 1.5 11 .4 0 2.4", 0.5, 0, 3, 0)]
        [InlineData("ram -4 0 0 6 3.2 0 0 2.6", 0, 0, 0, 3)]
        [InlineData("laser 0 .4 0 8 3 0 0 4", 0, 0, 5, 0)]
        public void EachOneHitsWhereItShouldAndNowhereElse(string trap, double x, double z, double awayX, double awayZ)
        {
            Assert.InRange(Hits("trap " + trap, new Vector3((float)x, 0, (float)z)), 1, 24);
            Assert.Equal(0, Hits("trap " + trap, new Vector3((float)awayX, 0, (float)awayZ)));
        }

        [Fact]
        public void EveryKindThatHurtsIsInThoseTests()
        {
            var tested = typeof(TrapTests).GetMethod(nameof(EachOneHitsWhereItShouldAndNowhereElse)).GetCustomAttributesData()
                .Where(a => a.AttributeType == typeof(InlineDataAttribute)).Select(a => ((IEnumerable<System.Reflection.CustomAttributeTypedArgument>)a.ConstructorArguments[0].Value).First().Value.ToString().Split(' ')[0]);
            Assert.Equal(Enum.GetValues(typeof(TrapKind)).Cast<TrapKind>().Where(k => !new TrapDef { Kind = k }.IsPlatform).Select(k => k.ToString().ToLowerInvariant()).OrderBy(n => n), tested.OrderBy(n => n));
        }

        [Theory, InlineData("sweeper 0 {0} 0 6 2 0 0 4"), InlineData("laser 0 {0} 0 8 3 0 0 4")]
        public void LowOnesAreJumpedAndHighOnesSlidUnder(string trap)
        {
            var t = SectionText.Parse($"section a 1 A\npiece solid 0 0 0 20 20\n{Whole("trap " + string.Format(trap, 0.4))}\nexit 0 0 20")[0].Pieces[0].Traps[0];
            bool Ever(float high, float feet, float tall)
            {
                t.At.Y = high;
                return Enumerable.Range(0, 400).Any(i => Traps.Touches(t, new Vector3(0.5f, feet, 2), tall, i / 60.0, out _));
            }
            Assert.True(Ever(0.4f, 0, 1.5f) && Ever(1.25f, 0, 1.5f));
            Assert.False(Ever(0.4f, 1, 1.5f));   // over the low one
            Assert.False(Ever(1.25f, 0, RunnerBody.LowHeight)); // under the high one
        }

        [Fact]
        public void EverythingThatStrikesWarnsFirst()
        {
            foreach (var t in Maps.Library.SelectMany(s => s.Pieces).SelectMany(p => p.Traps).Where(t => t.Kind == TrapKind.Spikes || t.Kind == TrapKind.Flame || t.Kind == TrapKind.Geyser || t.Kind == TrapKind.Stomper || t.Kind == TrapKind.Ram))
            {
                // A tenth of a second before it strikes it's plainly warning.
                double strikes = Math.Ceiling(t.Shift / t.Period) * t.Period - t.Shift + t.Period * 3;
                Assert.True(Traps.Warns(t, strikes - 0.1) > 0.7, t.Kind + " doesn't warn");
            }
        }

        [Theory, InlineData("lift 0 0 0 4 0 0 0 4"), InlineData("wheel 0 0 0 3 0 0 0 7")]
        public void MovingPlatformsCarryWhoeverIsOnThem(string trap)
        {
            var race = On("trap " + trap, out _, piece: "piece solid 0 0 20 6 6");
            var block = race.Run.Blocks[1];
            race.You.Place(new Vector3((float)block.X, (float)block.Y + 0.01f, (float)block.Z), Vector3.Zero);
            double low = double.MaxValue, high = double.MinValue;
            for (int i = 0; i < 480; i++)
            {
                race.Step(default);
                if (i < 10) continue;
                Assert.Same(block, race.You.Standing);
                Assert.InRange(race.You.X - block.X, -0.3, 0.3);
                Assert.InRange(race.You.Y - block.Y, -0.1, 0.1);
                (low, high) = (Math.Min(low, race.You.Y), Math.Max(high, race.You.Y));
            }
            Assert.True(high - low > 3.5);
        }

        [Fact]
        public void BlinkingOnesDropYou()
        {
            var race = On("trap blink 0 0 0 0 0 .5 0 2", out _);
            race.You.Place(Middle(race) + Vector3.UnitY * 0.01f, Vector3.Zero);
            for (int i = 0; i < 50; i++) race.Step(default);
            Assert.NotNull(race.You.Standing);
            for (int i = 0; i < 40; i++) race.Step(default);
            Assert.True(race.You.Y < -0.5);
        }

        [Fact]
        public void BeltsCarryAndToadstoolsSpring()
        {
            var race = On("trap belt 0 0 0 4 0 0 0", out _);
            race.You.Place(Middle(race) + new Vector3(-5, 0.01f, 0), Vector3.Zero);
            for (int i = 0; i < 60; i++) race.Step(default);
            Assert.InRange(race.You.X, -2, 0);

            race = On("trap bounce 0 0 0 14 0 0 0", out var ears);
            race.You.Place(Middle(race) + Vector3.UnitY * 0.5f, Vector3.Zero);
            double high = 0;
            for (int i = 0; i < 60; i++) { race.Step(default); high = Math.Max(high, race.You.Y); }
            Assert.True(high > 2.5);
            Assert.Contains("boing", ears.Heard);
        }

        [Fact]
        public void IceIsSlippery()
        {
            double Slid(string traps)
            {
                var race = On(traps, out _);
                race.You.Place(Middle(race) + new Vector3(0, 0.01f, -8), Vector3.Zero);
                for (int i = 0; i < 60; i++) race.Step(new Orders { Move = Vector2.UnitY });
                double from = race.You.Z;
                for (int i = 0; i < 40; i++) race.Step(default);
                return race.You.Z - from;
            }
            Assert.True(Slid("trap ice") > Slid("") * 2);
        }

        [Fact]
        public void OnePaneInEachRowHoldsWithinReachOfTheLast()
        {
            for (ulong seed = 1; seed < 300; seed++)
            {
                int last = -1;
                for (int row = 0; row < 6; row++)
                {
                    int holds = Assert.Single(Enumerable.Range(0, 3).Where(c => Traps.Holds(new TrapDef { Kind = TrapKind.Glass, A = row, B = c, C = 3 }, seed)));
                    if (last >= 0) Assert.InRange(holds - last, -1, 1);
                    last = holds;
                }
            }
            // It isn't the same way every race.
            Assert.Equal(3, Enumerable.Range(1, 60).Select(s => Enumerable.Range(0, 3).First(c => Traps.Holds(new TrapDef { Kind = TrapKind.Glass, A = 2, B = c, C = 3 }, (ulong)s))).Distinct().Count());
        }

        [Fact]
        public void FalsePanesShatterAndStayBroken()
        {
            string pane = "trap glass 0 0 0 0 0 2 0";
            ulong breaks = Enumerable.Range(1, 50).Select(i => (ulong)i).First(s => !Traps.Holds(new TrapDef { Kind = TrapKind.Glass, C = 2 }, s)), holds = Enumerable.Range(1, 50).Select(i => (ulong)i).First(s => Traps.Holds(new TrapDef { Kind = TrapKind.Glass, C = 2 }, s));
            foreach (ulong seed in new[] { breaks, holds })
            {
                var race = On(pane, out var ears, seed);
                race.You.Place(Middle(race) + Vector3.UnitY * 0.01f, Vector3.Zero);
                for (int i = 0; i < 30; i++) race.Step(default);
                Assert.Equal(seed == breaks, race.Run.Blocks[1].IsGone);
                Assert.Equal(seed == breaks, ears.Heard.Contains("glass_break"));
                for (int i = 0; i < 600; i++) race.Step(default);
                Assert.Equal(seed == breaks, race.Run.Blocks[1].IsGone);
            }
        }

        [Fact]
        public void NobodyComesBackOnATrap()
        {
            foreach (var s in Maps.Library)
                foreach (var b in new CourseRun(CourseBuilder.Build(1, 1, 1, new[] { s })).Blocks.Where(b => b.Plan.IsCheckpoint)) Assert.True(b.IsSafe, $"{s.Id} at {b.Z}");
        }

        [Fact]
        public void TheMapsUseEveryKindAndEveryMapHasPlenty()
        {
            var used = Maps.Library.SelectMany(s => s.Pieces).SelectMany(p => p.Traps).Select(t => t.Kind).Distinct().Count();
            Assert.Equal(Enum.GetValues(typeof(TrapKind)).Length, used);
            Assert.All(Maps.Library, s => Assert.True(s.Pieces.SelectMany(p => p.Traps).Select(t => t.Kind).Distinct().Count() >= 4, s.Id));
        }
    }
}
