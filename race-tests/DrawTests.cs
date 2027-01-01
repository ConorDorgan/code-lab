using System;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>The bow and the rope spear: held back, and let go.</summary>
    public class DrawTests
    {
        private readonly Race _race;
        private readonly Dummy _dummy;

        public DrawTests()
        {
            var section = CourseBot.Library.First(s => s.Id == "meadow_mile");
            _race = new Race(CourseBuilder.Build(1, 1, 1, new[] { section }), CharacterStats.From(Array.Empty<UpgradeDef>()), new Show(), 1, new RaceRules { Dogs = false });
            _dummy = _race.Dummies[0];
            Go(150);
        }

        private void Go(int ticks, Orders orders = default) { for (int i = 0; i < ticks; i++) _race.Step(orders); }

        private void Ready(string item, float far)
        {
            _race.You.Place(_dummy.Position - Vector3.UnitZ * far, Vector3.Zero);
            _race.Aim.Follow(_race.You.Position, 0, true);
            _race.Hands.Give(ItemCatalog.All.First(i => i.Id == item));
            Go(2);
        }

        private void LookAt(Vector3 at)
        {
            for (int i = 0; i < 4; i++)
            {
                var (eye, way) = _race.Aim.View(_race.You.Position);
                var to = Vector3.Normalize(at - eye);
                _race.Aim.Turn((float)(Math.Atan2(to.X, to.Z) - Math.Atan2(way.X, way.Z)), (float)(Math.Asin(way.Y) - Math.Asin(to.Y)));
            }
        }

        private static readonly Orders Held = new Orders { UseHeld = true };

        [Theory]
        [InlineData("bow")]
        [InlineData("rope_spear")]
        public void AClickDoesNothingAndHoldingThenLettingGoShoots(string item)
        {
            Ready(item, 8);
            int had = _race.Hands.InHand.Uses;
            _race.Step(new Orders { Use = true, UseHeld = true });
            Go(20);
            Assert.Equal(had, _race.Hands.InHand.Uses);
            Go(90, Held);
            Assert.Equal(1, _race.Hands.Drawn);
            Assert.Empty(_race.Shots.Flying);
            Go(1);
            Assert.Equal((had - 1, 0f), (_race.Hands.InHand.Uses, _race.Hands.Drawn));
            Assert.Single(_race.Shots.Flying);
        }

        [Fact]
        public void FurtherBackIsFasterAndHurtsMore()
        {
            float Shoot(int ticks)
            {
                Ready("bow", 8);
                Go(ticks, Held);
                Go(2);
                float speed = _race.Shots.Flying.Last().Way.Length() * 60;
                Go(60);
                return speed;
            }
            float soft = Shoot(12), full = Shoot(60);
            Assert.InRange(soft, 15, 30);
            Assert.InRange(full, 48, 54);
            var bow = DrawRules.Find("bow");
            Assert.True(DrawRules.At(bow, 0.3f).Damage < DrawRules.At(bow, 1).Damage);
            Assert.Equal(38, WeaponCatalog.Get("bow").Speed); // the browser's is as it was
        }

        [Fact]
        public void SwingingTheChickenOrAMenuLetsItDown()
        {
            Ready("bow", 8);
            Go(30, Held);
            Go(1, new Orders { UseHeld = true, Shove = true });
            Go(1);
            Assert.Equal(0, _race.Hands.Drawn);
            Go(60, Held);
            _race.Hands.Relax();
            Go(5);
            Assert.Equal(3, _race.Hands.InHand.Uses);
        }

        [Fact]
        public void TheSpearHasToHitThemAndThenDragsThemIn()
        {
            Ready("rope_spear", 12);
            LookAt(WeaponRules.Middle(_dummy.Body));
            Go(40, Held);
            Go(1);
            var rope = Assert.Single(_race.Shots.Ropes);
            Assert.Null(rope.To);
            Assert.Equal(0, _dummy.Hits);
            for (int i = 0; i < 40 && rope.To == null; i++) Go(1);
            Assert.Equal(_dummy, rope.To);
            Go(20, Held);
            Assert.Equal(0, _race.Hands.Drawn); // not another while that one's out
            Go(100);
            Assert.Empty(_race.Shots.Ropes);
            Assert.InRange(Vector3.Distance(_dummy.Position, _race.You.Position), 0, 5);
        }

        [Fact]
        public void AMissCatchesNobody()
        {
            Ready("rope_spear", 12);
            LookAt(WeaponRules.Middle(_dummy.Body) + Vector3.UnitX * 4);
            var was = _dummy.Position;
            Go(40, Held);
            Go(120);
            Assert.Empty(_race.Shots.Ropes);
            Assert.Equal((0, was), (_dummy.Hits, _dummy.Position));
            Assert.Equal(1, _race.Hands.InHand.Uses);
        }
    }
}
