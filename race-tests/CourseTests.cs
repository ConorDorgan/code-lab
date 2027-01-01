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
        public static IEnumerable<object[]> Courses => Maps.Library.Select(s => new object[] { s.Id });

        /// <summary>Every course can be finished with no upgrades.</summary>
        [Theory, MemberData(nameof(Courses))]
        public void BotFinishes(string course)
        {
            // However hard it is, someone who reads it perfectly gets through with hardly a fall, so nothing in it is down to luck. Glass is, a little.
            var bot = new Scout(Maps.Find(course), Usual, Skill.Perfect);
            bool done = bot.Run(300);
            string falls = string.Join(", ", bot.Falls.Select(f => f.Where));
            _say.WriteLine($"{course} {done} {bot.Race.Clock:0.0} s, falls: {falls}");
            Assert.True(done, $"stuck at {bot.Race.You.Z:0} m, falls: {falls}");
            Assert.True(bot.Falls.Count <= 10, falls);
        }
    }
}
