using System;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>The lasso everyone always has.</summary>
    public class LassoTests
    {
        private sealed class Loud : Show
        {
            public int Caught, Clicks;
            public override void Lassoed() => Caught++;
            public override void Sound(string name) { if (name == "empty_click") Clicks++; }
        }

        private readonly Loud _show = new Loud();
        private readonly Race _race;
        private readonly Dummy _dummy;

        public LassoTests()
        {
            var section = CourseBot.Library.First(s => s.Id == "meadow_mile");
            _race = new Race(CourseBuilder.Build(1, 1, 1, new[] { section }), CharacterStats.From(Array.Empty<UpgradeDef>()), _show, 1, new RaceRules { Dogs = false });
            _dummy = _race.Dummies[0];
            Go(150); // nobody is safe any more
        }

        private void Go(int ticks, Orders orders = default) { for (int i = 0; i < ticks; i++) _race.Step(orders); }

        /// <summary>Puts the player this far from the dummy, looking along the course, and throws.</summary>
        private int Throw(Vector3 from, Orders? orders = null)
        {
            _race.You.Place(_dummy.Position + from, Vector3.Zero);
            Go(2);
            _race.Step(orders ?? new Orders { Lasso = true });
            for (int i = 1; i < 60; i++)
            {
                if (_dummy.Hits > 0) return i;
                _race.Step(default);
            }
            return -1;
        }

        [Theory]
        [InlineData(0, -2)]
        [InlineData(0, -8)]
        [InlineData(3, -6)]
        [InlineData(0, -11.5f)]
        public void ItTripsWhoeverIsNearAndPullsThemOver(float x, float z)
        {
            var was = _dummy.Position;
            Assert.InRange(Throw(new Vector3(x, 0, z)), 10, 40);
            Assert.True(_dummy.IsLimp);
            Assert.Equal(1, _show.Caught);
            Assert.Equal(LassoThrow.Phase.Caught, _race.Lassos.Yours.State);
            Go(40);
            Assert.True(_dummy.Position.Z < was.Z - 1, "pulled towards the thrower");
            Assert.Null(_race.Lassos.Yours);
            Assert.InRange(_dummy.Health.Current, 90, 99);
        }

        [Theory]
        [InlineData(0, 4)]    // behind
        [InlineData(0, -14)]  // too far
        [InlineData(9, -5)]   // off to the side
        public void ItMissesAnyoneElse(float x, float z)
        {
            Assert.Equal(-1, Throw(new Vector3(x, 0, z)));
            Assert.Equal(0, _show.Caught);
            Assert.Null(_race.Lassos.Yours);
            Assert.InRange(_race.Lassos.Back, 0, LassoRules.AfterMiss);
        }

        [Fact]
        public void ItNeedsARestAfterwards()
        {
            Throw(new Vector3(0, 0, -5));
            Assert.InRange(_race.Lassos.Back, 6, LassoRules.Cooldown);
            Go(60);
            Go(1, new Orders { Lasso = true });
            Assert.Null(_race.Lassos.Yours);
            Assert.Equal(1, _show.Clicks);
            Go(60 * 8);
            Go(1, new Orders { Lasso = true });
            Assert.NotNull(_race.Lassos.Yours);
        }

        [Fact]
        public void AShieldTakesIt()
        {
            _dummy.Effects.Shield();
            Assert.Equal(-1, Throw(new Vector3(0, 0, -5)));
            Assert.Equal(0, _dummy.Effects.Shielded);
            Assert.False(_dummy.IsLimp);
        }

        [Fact]
        public void TheUseButtonThrowsItWithEmptyHands()
        {
            Assert.InRange(Throw(new Vector3(0, 0, -5), new Orders { Use = true }), 10, 40);
        }

        [Fact]
        public void ButUsesWhateverIsInHandFirst()
        {
            _race.Hands.Give(ItemCatalog.All.First(i => i.Id == "energy_drink"));
            _race.You.Place(_dummy.Position - Vector3.UnitZ * 5, Vector3.Zero);
            Go(1, new Orders { Use = true });
            Assert.True(_race.You.Effects.Boosted > 0);
            Go(5, new Orders { Use = true });
            Assert.Null(_race.Lassos.Yours); // a click too many
            Go(60);
            Go(1, new Orders { Use = true });
            Assert.NotNull(_race.Lassos.Yours);
        }

        [Fact]
        public void ItNeverWorksOnTheFloor()
        {
            _race.You.Place(_dummy.Position - Vector3.UnitZ * 5, Vector3.Zero);
            _race.You.Take(new ShoveHit { Knockback = new Vector3(0, 4, -6) });
            Go(3, new Orders { Lasso = true });
            Assert.Null(_race.Lassos.Yours);
        }

        [Fact]
        public void DogsRunAwayFromIt()
        {
            var race = CourseBot.Library.Select(s => new Race(CourseBuilder.Build(1, 1, 1, new[] { s }), CharacterStats.From(Array.Empty<UpgradeDef>()), _show, 1)).First(r => r.Dogs.Bodies.Count > 0);
            var dog = race.Dogs.Bodies[0];
            for (int i = 0; i < 150; i++) race.Step(default);
            race.You.Place(dog.Position - Vector3.UnitZ * 6, Vector3.Zero);
            race.Step(default);
            race.Step(new Orders { Lasso = true });
            for (int i = 0; i < 40; i++) race.Step(default);
            Assert.Equal(1, _show.Caught);
        }
    }
}
