using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    public class UpgradeTests
    {
        private readonly ITestOutputHelper _say;
        public UpgradeTests(ITestOutputHelper say) => _say = say;

        private static UpgradeDef Upgrade(string id) => UpgradeCatalog.All.First(u => u.Id == id);
        private static IEnumerable<UpgradeDef> Many(string id, int times) => Enumerable.Repeat(Upgrade(id), times);
        public static IEnumerable<object[]> Courses => Maps.Library.Select(s => new object[] { s.Id });

        private sealed class Loud : Show
        {
            public readonly List<string> Heard = new List<string>();
            public override void Sound(string name) => Heard.Add(name);
            public override void Note(string title, string text = "") => Heard.Add(title);
        }

        private static (Race, Loud) Race(string course, params UpgradeDef[] upgrades)
        {
            var show = new Loud();
            return (new Race(CourseBuilder.Build(1, 1, 1, new[] { Maps.Find(course) }), CharacterStats.From(upgrades), show, 1), show);
        }

        [Fact]
        public void PlainJumpsNeverBounce()
        {
            for (int springs = 0; springs <= Upgrade("spring_socks").MaxStacks; springs++)
            {
                var (race, show) = Race("practice", Many("spring_socks", springs).Append(Upgrade("trampoline_butt")).ToArray());
                for (int i = 0; i < 30; i++) race.Step(default);
                race.Step(new Orders { Jump = true, JumpHeld = true });
                for (int i = 0; i < 150; i++) race.Step(new Orders { JumpHeld = true });
                Assert.NotNull(race.You.Standing);
                Assert.DoesNotContain("balloon_up", show.Heard);

                race.You.Place(race.You.Position + Vector3.UnitY * 8, Vector3.Zero);
                for (int i = 0; i < 200; i++) race.Step(default);
                Assert.Contains("balloon_up", show.Heard);
            }
        }

        [Fact]
        public void TheHookPullsToALedgeAndNeedsAWhile()
        {
            int threw = 0, there = 0;
            foreach (var section in Maps.Library)
            {
                var (race, show) = Race(section.Id, Upgrade("grappling_hook"));
                for (int i = 0; i < 20; i++) race.Step(default);
                foreach (var block in race.Run.Blocks.Where(b => b.Kind != PlatformKind.Wall).ToList())
                {
                    race.You.Place(new Vector3((float)block.X, (float)block.Y + 0.02f, (float)block.Z), Vector3.Zero);
                    for (int i = 0; i < 60 * 11 && race.You.HookBack > 0; i++) race.Step(default);
                    race.You.Place(new Vector3((float)block.X, (float)block.Y + 0.02f, (float)block.Z), Vector3.Zero);
                    for (int i = 0; i < 8; i++) race.Step(default);
                    if (race.You.Standing != block || !race.You.ThrowHook(Vector2.UnitY)) continue;
                    threw++;
                    Assert.False(race.You.ThrowHook(Vector2.UnitY));
                    Assert.InRange(race.You.HookBack, 9.9, 10);
                    for (int i = 0; i < 240 && (race.You.Standing == null || race.You.HookedTo != null) && !race.You.Gone; i++) race.Step(new Orders { Move = Vector2.UnitY });
                    Assert.Null(race.You.HookedTo);
                    if (race.You.Standing != null && race.You.Standing != block) there++;
                    if (race.You.Done) break;
                }
            }
            _say.WriteLine($"{there} of {threw} throws ended on another platform");
            Assert.True(threw > 30);
            Assert.True(there > threw * 0.85, $"{there} of {threw}");
        }

        [Fact]
        public void ACloverMakesSomeUsesFree()
        {
            int uses = 0;
            for (ulong seed = 1; seed <= 60; seed++)
            {
                var race = new Race(CourseBuilder.Build(1, 1, 1, new[] { Maps.Library[0] }), CharacterStats.From(Many("lucky_clover", 2)), new Show(), seed);
                for (int i = 0; i < 30; i++) race.Step(default);
                race.Hands.Give(ItemCatalog.All.First(i => i.Id == "pistol"));
                int most = race.Hands.InHand.Uses;
                for (int i = 0; i < 60 * 30 && race.Hands.InHand != null; i++)
                {
                    int left = race.Hands.InHand.Uses;
                    race.Step(new Orders { Use = i % 30 == 0 });
                    Assert.InRange(race.Hands.InHand?.Uses ?? 0, 0, most);
                    if (i % 30 == 0) uses++;
                }
                uses -= most;
            }
            _say.WriteLine($"{uses} free shots");
            Assert.True(uses > 30);
        }

        [Fact]
        public void AMatchAloneDealsAnUpgradeAfterEachCourseButTheLast()
        {
            var setup = new MatchSetup { Courses = { "leap_of_faith", "clockwork", "skyscraper" } };
            var run = new MatchRun(setup, Maps.Library, new Rng(5));
            Assert.False(run.Kit.CanChoose);
            for (int i = 0; i < 2; i++)
            {
                run.Finish(30);
                Assert.Equal(3, run.Kit.Offer.Count);
                Assert.Throws<InvalidOperationException>(run.Next);
                Assert.False(run.Kit.Take(3));
                Assert.True(run.Kit.Take(1));
                Assert.False(run.Kit.Take(1));
                run.Finish(20); // a second go at the same course deals nothing
                Assert.False(run.Kit.CanChoose);
                run.Next();
            }
            run.Finish(30);
            Assert.False(run.Kit.CanChoose);
            Assert.Equal(2, run.Kit.Has.Count);
        }

        [Fact]
        public void OnlyUpgradesThatDoSomethingAreDealt()
        {
            void Set(MatchSetup s, string id, int to) => s[MatchSetup.Dials.First(d => d.Id == id)] = to;
            var bare = new MatchSetup();
            foreach (var id in new[] { "boxes", "dogs", "dummies" }) Set(bare, id, 0);
            var ids = bare.Upgrades(true).Select(u => u.Id).ToList();
            _say.WriteLine(string.Join(" ", ids));
            foreach (var id in new[] { "big_pockets", "lucky_clover" }) Assert.DoesNotContain(id, ids);
            foreach (var id in new[] { "grappling_hook", "umbrella", "trampoline_butt", "spring_socks" }) Assert.Contains(id, ids);
            var usual = new MatchSetup();
            foreach (var id in new[] { "boxes", "dogs", "dummies" }) Set(usual, id, 1);
            Assert.Equal(UpgradeCatalog.All.Where(u => u.Id != "itchy_palms"), usual.Upgrades(false)); // shoves have no cooldown to shorten
        }

        [Fact]
        public void TheHostsRulesAndUpgradesAddUp()
        {
            var setup = new MatchSetup();
            var plain = setup.Stats();
            foreach (var u in UpgradeCatalog.All)
            {
                var with = setup.Stats(new[] { u });
                if (u.Ability != Ability.None) Assert.True(with.Has(u.Ability));
                foreach (var stat in u.Effects.Keys) _say.WriteLine($"{u.Id} {stat}");
            }
            Assert.True(setup.Stats(Many("spring_socks", 1)).JumpVelocity > plain.JumpVelocity);
        }

        /// <summary>Bouncing is the one ability that can't be left unused, so it mustn't make a course impossible.</summary>
        [Theory, MemberData(nameof(Courses))]
        public void CoursesCanBeFinishedBouncing(string course)
        {
            var bot = new Scout(Maps.Find(course), CharacterStats.From(new[] { Upgrade("trampoline_butt") }), Skill.Perfect);
            bool done = bot.Run(600); // it takes a lot of tries at the small steps
            _say.WriteLine($"bouncing {course} {done} {bot.Race.Clock:0.0} s, falls: {string.Join(", ", bot.Falls.Select(f => f.Where))}");
            Assert.True(done, $"stuck at {bot.Race.You.Z:0} m");
        }
        [Theory, InlineData(2f, 0), InlineData(6f, 2), InlineData(15f, 3)]
        public void BouncesSoonDieDown(float high, int most)
        {
            var (race, show) = Race("practice", Upgrade("trampoline_butt"));
            for (int i = 0; i < 30; i++) race.Step(default);
            race.You.Place(race.You.Position + Vector3.UnitY * high, Vector3.Zero);
            for (int i = 0; i < 240; i++) race.Step(default);
            Assert.NotNull(race.You.Standing);
            Assert.InRange(show.Heard.Count(s => s == "balloon_up"), Math.Min(1, most), most);
        }
    }
}
