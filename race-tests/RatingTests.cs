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
        private static float[] Ratings(MatchSetup setup) => setup.Courses.Select(id => CourseBot.Find(id).Rating).ToArray();

        [Fact]
        public void EveryCourseIsRated() => Assert.Equal(CourseBot.Library.Count, CourseBot.Library.Select(s => s.Rating).Where(r => r > 0).Distinct().Count());

        [Fact]
        public void AMatchGetsHarderWhicheverOrderTheyWerePickedIn()
        {
            var setup = new MatchSetup { Courses = CourseBot.Library.Select(s => s.Id).OrderByDescending(id => id, StringComparer.Ordinal).ToList() };
            var run = new MatchRun(setup, CourseBot.Library, new Rng(1));
            Assert.Equal(CourseBot.Library.Count, run.Courses.Count);
            Assert.Equal(run.Courses.Select(s => s.Rating).OrderBy(r => r), run.Courses.Select(s => s.Rating));
            setup.Tidy(CourseBot.Library); // what the menu lists is what gets played
            Assert.Equal(run.Courses.Select(s => s.Id), setup.Courses);
        }

        [Fact]
        public void TheUsualMatchGoesFromTheEasiestToTheHardest()
        {
            var ratings = Ratings(MatchSetup.Usual(CourseBot.Library));
            Assert.Equal(5, ratings.Length);
            Assert.Equal(CourseBot.Library.Min(s => s.Rating), ratings[0]);
            Assert.Equal(CourseBot.Library.Max(s => s.Rating), ratings[4]);
            Assert.Equal(ratings.OrderBy(r => r), ratings);
        }

        [Fact]
        public void ASurpriseStillBuildsUp()
        {
            var seen = Enumerable.Range(0, 50).Select(seed =>
            {
                var setup = new MatchSetup();
                setup.Surprise(CourseBot.Library, new Rng((ulong)seed));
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
            old.Tidy(CourseBot.Library);
            Assert.Equal(MatchSetup.Usual(CourseBot.Library).Courses, old.Courses);
            var some = new MatchSetup { Courses = { "gone", "skyscraper" } };
            some.Tidy(CourseBot.Library);
            Assert.Equal(new[] { "skyscraper" }, some.Courses);
            var saved = new MatchSetup { Courses = { "skyscraper" } }; // from before the cave maps
            saved[MatchSetup.Dials[1]] = 150;
            saved.CatchUp(CourseBot.Library);
            Assert.Equal(MatchSetup.Usual(CourseBot.Library).Courses, saved.Courses);
            Assert.Equal(150, saved[MatchSetup.Dials[1]]);
            saved.Courses = new List<string> { "skyscraper" };
            saved.CatchUp(CourseBot.Library);
            Assert.Single(saved.Courses);
            var none = new MatchSetup();
            none.Tidy(CourseBot.Library);
            Assert.Empty(none.Courses);
        }
    }
}
