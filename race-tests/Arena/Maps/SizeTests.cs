using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    /// <summary>Whether there's room for as many people as a map says it's for.</summary>
    public sealed class SizeTests
    {
        private const float Eye = 1.35f;
        private readonly ITestOutputHelper _out;
        public SizeTests(ITestOutputHelper output) { _out = output; }

        public static IEnumerable<object[]> Ids => ArenaMaps.All.Select(m => new object[] { m.Id });

        [Theory, MemberData(nameof(Ids))]
        public void HasRoomForEveryone(string id)
        {
            var map = ArenaMaps.Get(id);
            var run = map.Build();
            var places = new ArenaPaths(map, run).Places; // one a square metre
            var random = new Random(1);
            const int tries = 20000;
            int seen = 0;
            for (int i = 0; i < tries; i++)
                if (run.Clear(places[random.Next(places.Count)] + Vector3.UnitY * Eye, places[random.Next(places.Count)] + Vector3.UnitY * Eye)) seen++;
            float each = (float)places.Count / map.Most, inSight = (float)seen / tries * (map.Most - 1);
            _out.WriteLine($"{id}: {places.Count} m2. With {map.Most}: {each:0} m2 each, and {inSight:0.0} of the others could see you");
            Assert.InRange(each, 180, 400);
            Assert.True(inSight < 1.5f);
        }

        [Fact]
        public void AnyArenaIsTheRightSize()
        {
            Assert.All(ArenaMaps.For(2), m => Assert.Equal(4, m.Most));
            Assert.Equal(ArenaMaps.All.Count, ArenaMaps.For(4).Count);
            for (int people = 5; people <= Arena.Most; people++) Assert.All(ArenaMaps.For(people), m => Assert.InRange(people, m.Least, m.Most));
            Assert.True(ArenaMaps.For(8).Count >= 3);

            var eight = new ArenaGame(new ArenaSetup { Mode = ArenaSetup.Party, Bots = 7, Rounds = 6 }, 3);
            for (int i = 0; i < 6; i++) { eight.Next(new Show()); Assert.Equal(8, eight.Arena.Map.Most); }
        }
    }
}
