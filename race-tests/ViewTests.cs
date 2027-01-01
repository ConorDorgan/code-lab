using System;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    public sealed class ViewTests
    {
        [Fact]
        public void TheRuleBeatsWhatSomeoneLikes()
        {
            Assert.True(ViewRule.Either.IsFirst(true) && !ViewRule.Either.IsFirst(false));
            Assert.True(ViewRule.First.IsFirst(true) && ViewRule.First.IsFirst(false));
            Assert.False(ViewRule.Third.IsFirst(true) || ViewRule.Third.IsFirst(false));
        }

        [Fact]
        public void TheHostPicksItWithTheOtherRules()
        {
            var setup = new MatchSetup();
            var dial = MatchSetup.Dials.First(d => d.Id == "view");
            Assert.Equal(ViewRule.Either, setup.View);
            Assert.False(setup.HasCustomRules || dial.IsSwitch);
            setup[dial] = 1;
            Assert.Equal(ViewRule.First, setup.View);
            Assert.Equal("View: First person", Assert.Single(setup.CustomRules()));
            Assert.True(setup.KeepsBestTimes); // it doesn't make anyone faster
            setup[dial] = 9;
            Assert.Equal(ViewRule.Third, setup.View);
            setup[dial] = 0;
            Assert.False(setup.HasCustomRules);
            Assert.Equal(ViewRule.Either, new ArenaSetup().View);
        }

        private sealed class Lines : Show
        {
            public Vector3 From, To;
            public override void Tracer(Vector3 from, Vector3 to, bool yours = true) => (From, To) = (from, to);
        }

        /// <summary>From the eyes, not the chest, which may be behind something the eyes can see over.</summary>
        [Theory, InlineData("pistol"), InlineData("sniper")]
        public void Down_the_sights_a_shot_leaves_from_the_eyes(string id)
        {
            var show = new Lines();
            var race = new Race(CourseBuilder.Build(1, 1, 1, new[] { CourseBot.Practice }), CharacterStats.From(Array.Empty<UpgradeDef>()), show, 1, new RaceRules { Dogs = false });
            for (int i = 0; i < 30; i++) race.Step(default);
            race.Aim.FirstPerson = true;
            race.Aim.Follow(race.You.Position, 1 / 60f, true);
            var (eye, way) = race.Aim.View(race.You.Position);
            race.Shots.Fire(race.You, WeaponCatalog.All.First(w => w.Id == id), race.Aim.Point(), true);
            var flies = race.Shots.Flying.SingleOrDefault(); // or it hits at once
            var (from, goes) = flies != null ? (flies.At, flies.Way) : (show.From, show.To - show.From);
            Assert.True(Vector3.Distance(eye, from) < 0.001f);
            Assert.True(Vector3.Dot(way, Vector3.Normalize(goes)) > 0.9999f);
        }
    }
}
