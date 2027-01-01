using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    public class CourseTests
    {
        private readonly ITestOutputHelper _say;
        public CourseTests(ITestOutputHelper say) => _say = say;

        private static CharacterStats Usual => CharacterStats.From(Array.Empty<UpgradeDef>());
        public static IEnumerable<object[]> Courses => CourseBot.Library.Select(s => new object[] { s.Id });

        /// <summary>Every course can be finished with no upgrades.</summary>
        [Theory, MemberData(nameof(Courses))]
        public void BotFinishes(string course)
        {
            var bot = new CourseBot(course, Usual);
            bool done = bot.Run(200);
            _say.WriteLine($"{course} {done} {bot.Race.Clock:0.0} s, {bot.WallRuns} wall runs, falls: {string.Join(", ", bot.Falls)}");
            Assert.True(done, $"stuck at {bot.Race.You.Z:0} m, falls: {string.Join(", ", bot.Falls)}");
            // They're meant to knock people off, but not someone this careful again and again.
            Assert.True(bot.Falls.Count <= (CourseBot.Find(course).Rating < 1 ? 3 : 10), string.Join(", ", bot.Falls));
        }
    }
}
