using System.Linq;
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
    }
}
