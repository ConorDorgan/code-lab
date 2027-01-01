using System.Linq;
using Xunit;

namespace FootRace.Tests
{
    public class StandingsTests
    {
        private static Standing At(ushort id, double z, float? time = null) => new Standing { Id = id, Name = "P" + id, Z = z, Time = time };
        private static string Ids(Standings s) => string.Join(" ", s.Order.Select(o => o.Id));

        [Fact]
        public void TheFurthestAlongIsFirst()
        {
            var s = new Standings();
            s.Update(new[] { At(1, 10), At(2, 40), At(3, 25) });
            Assert.Equal("2 3 1", Ids(s));
            s.Update(new[] { At(1, 60), At(2, 41), At(3, 26) });
            Assert.Equal("1 2 3", Ids(s));
            Assert.Equal(60, s.Order[0].Z);
        }

        [Fact]
        public void SideBySideTheyDontKeepSwapping()
        {
            var s = new Standings();
            s.Update(new[] { At(1, 10.1), At(2, 10) });
            for (int i = 0; i < 10; i++)
            {
                s.Update(new[] { At(1, 10), At(2, 10 + (i % 2 == 0 ? 0.3 : -0.3)) });
                Assert.Equal("1 2", Ids(s));
            }
            s.Update(new[] { At(1, 10), At(2, 10.6) });
            Assert.Equal("2 1", Ids(s));
        }

        [Fact]
        public void FinishersStayInTheOrderTheyFinished()
        {
            var s = new Standings();
            s.Update(new[] { At(1, 300), At(2, 290, 42), At(3, 305, 40) });
            Assert.Equal("3 2 1", Ids(s));
        }

        [Fact]
        public void WhoeverLeavesIsDropped()
        {
            var s = new Standings();
            s.Update(new[] { At(1, 30), At(2, 20), At(3, 10) });
            s.Update(new[] { At(3, 10), At(1, 30) });
            Assert.Equal("1 3", Ids(s));
        }

        [Theory]
        [InlineData(new float[] { 100, 200, 300 }, new float[] { 100, 200, 300 })] // nothing in the way
        [InlineData(new float[] { 200, 200, 200 }, new float[] { 180, 200, 220 })] // centred on the real place
        [InlineData(new float[] { 0, 0, 0 }, new float[] { 0, 20, 40 })]           // all on the start line
        [InlineData(new float[] { 500, 500, 500 }, new float[] { 460, 480, 500 })] // all at the finish
        [InlineData(new float[] { 100, 105, 400 }, new float[] { 92.5f, 112.5f, 400 })]
        [InlineData(new float[] { 210, 200 }, new float[] { 195, 215 })]           // just passed, but not by enough to take the place
        public void MarksMoveApartWithoutLeavingTheBar(float[] places, float[] expected)
        {
            Standings.Spread(places, places.Length, 20, 500);
            for (int i = 0; i < places.Length; i++) Assert.Equal(expected[i], places[i], 2);
        }

        [Fact]
        public void AnyBunchEndsUpApart()
        {
            var random = new System.Random(4);
            for (int n = 0; n < 500; n++)
            {
                var places = Enumerable.Range(0, 1 + n % 8).Select(_ => (float)random.NextDouble() * (n % 3 == 0 ? 40 : 500)).OrderBy(p => p).ToArray();
                Standings.Spread(places, places.Length, 20, 500);
                Assert.InRange(places[0], -0.01f, 500.01f);
                Assert.InRange(places[places.Length - 1], -0.01f, 500.01f);
                for (int i = 1; i < places.Length; i++) Assert.True(places[i] - places[i - 1] > 19.98f);
            }
        }
    }
}
