using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>A match goes from the easiest course to the hardest, by ratings nobody is shown.</summary>
    public class RatingTests
    {
        private static float[] Ratings(MatchSetup setup) => setup.Courses.Select(id => Maps.Find(id).Rating).ToArray();

        [Fact]
        public void EveryCourseIsRated() => Assert.Equal(Maps.Library.Count, Maps.Library.Select(s => s.Rating).Where(r => r > 0).Distinct().Count());

        [Fact]
        public void AMatchGetsHarderWhicheverOrderTheyWerePickedIn()
        {
            var setup = new MatchSetup { Courses = Maps.Library.Select(s => s.Id).OrderByDescending(id => id, StringComparer.Ordinal).ToList() };
            var run = new MatchRun(setup, Maps.Library, new Rng(1));
            Assert.Equal(Maps.Library.Count, run.Courses.Count);
            Assert.Equal(run.Courses.Select(s => s.Rating).OrderBy(r => r), run.Courses.Select(s => s.Rating));
            setup.Tidy(Maps.Library); // what the menu lists is what gets played
            Assert.Equal(run.Courses.Select(s => s.Id), setup.Courses);
        }

        [Fact]
        public void TheUsualMatchGoesFromTheEasiestToTheHardest()
        {
            var ratings = Ratings(MatchSetup.Usual(Maps.Library));
            Assert.Equal(5, ratings.Length);
            Assert.Equal(Maps.Library.Min(s => s.Rating), ratings[0]);
            Assert.Equal(Maps.Library.Max(s => s.Rating), ratings[4]);
            Assert.Equal(ratings.OrderBy(r => r), ratings);
        }

        /// <summary>The first ones are for a practised player to get through alone at the first go, and the last is many times harder.</summary>
        [Fact]
        public void TheFirstCoursesAreFairAndTheLastIsNot()
        {
            var all = MatchSetup.InOrder(Maps.Library).ToList();
            Assert.Equal("heart_of_the_mountain", all[^1].Id);
            Assert.True(all[^1].Rating > 10 * all[0].Rating);
            foreach (var course in all.Take(3))
            {
                var bot = new Scout(course, CharacterStats.From(Array.Empty<UpgradeDef>()), Skill.Good);
                Assert.True(bot.Run(200), course.Id);
                Assert.True(bot.Falls.Count <= 5, $"{course.Id}: {bot.Falls.Count} falls");
            }
        }

        [Fact]
        public void ASurpriseStillBuildsUp()
        {
            var seen = Enumerable.Range(0, 50).Select(seed =>
            {
                var setup = new MatchSetup();
                setup.Surprise(Maps.Library, new Rng((ulong)seed));
                var ratings = Ratings(setup);
                Assert.Equal(5, setup.Courses.Distinct().Count());
                Assert.Equal(ratings.OrderBy(r => r), ratings);
                return string.Join(",", setup.Courses);
            });
            Assert.True(seen.Distinct().Count() > 20);
        }

        [Fact]
        public void ASavedMatchWithoutAnyCoursesLeftGoesBackToTheUsual()
        {
            var old = new MatchSetup { Courses = { "gone", "gone_too" } };
            old.Tidy(Maps.Library);
            Assert.Equal(MatchSetup.Usual(Maps.Library).Courses, old.Courses);
            var some = new MatchSetup { Courses = { "gone", "skyscraper" } };
            some.Tidy(Maps.Library);
            Assert.Equal(new[] { "skyscraper" }, some.Courses);
            var saved = new MatchSetup { Courses = { "skyscraper" } }; // from before the cave maps
            saved[MatchSetup.Dials[1]] = 150;
            saved.CatchUp(Maps.Library);
            Assert.Equal(MatchSetup.Usual(Maps.Library).Courses, saved.Courses);
            Assert.Equal(150, saved[MatchSetup.Dials[1]]);
            saved.Courses = new List<string> { "skyscraper" };
            saved.CatchUp(Maps.Library);
            Assert.Single(saved.Courses);
            var none = new MatchSetup();
            none.Tidy(Maps.Library);
            Assert.Empty(none.Courses);
        }
    }
}
