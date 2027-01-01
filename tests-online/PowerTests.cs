using System;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace FootRace.Online.Tests
{
    /// <summary>The big pick-ups between friends. a uses them, b is ahead, and c only watches.</summary>
    public class OnlinePowerTests
    {
        private readonly Party _party;
        private readonly Friend _a, _b, _c;
        private readonly Vector3 _start;

        public OnlinePowerTests()
        {
            _party = new Party(3, n => { n.Lost = 0.05; n.Jitter = 0.03; }).Begin().Racing();
            (_a, _b, _c) = (_party.Host, _party.Friends[1], _party.Friends[2]);
            _start = _a.Race.Course.Platforms[0].Top;
            Put(_a, _start + new Vector3(0, 0, -5));
            Put(_c, _start + new Vector3(7, 0, -6));
            Put(_b, _start + new Vector3(-4, 0, 3));
            _party.Run(2.5); // nobody is safe any more
        }

        private static void Put(Friend f, Vector3 at) => f.Race.You.Place(at, Vector3.Zero);

        private void Use(Friend f, string item)
        {
            f.Race.Hands.Give(Loot.Find(item));
            bool done = false;
            f.Plays = _ => { if (done) return default; done = true; return new Orders { Use = true }; };
            _party.Run(0.1);
            f.Plays = _ => default;
            Assert.Null(f.Race.Hands.InHand);
        }

        private int Strikes(Friend f) => f.Race.Powers.Strikes.Count;

        [Theory]
        [InlineData(Loot.Storm)]
        [InlineData(Loot.Meteors)]
        public void EveryoneSeesTheSameStrikesAndTheVictimDecides(string item)
        {
            Use(_a, item);
            _party.Run(0.3);
            foreach (var f in _party.Friends) Assert.Equal(item, f.Race.Powers.Barrages.Single().Item);
            Assert.Equal(_b.Race.You, _b.Race.Powers.Barrages.Single().Over);
            Assert.Equal(_c.Ghost(_b), _c.Race.Powers.Barrages.Single().Over);
            int compared = 0;
            bool hurt = false;
            for (int i = 0; i < 7 * 60; i++)
            {
                _party.Run(1 / 60.0);
                hurt |= _b.Race.You.Health.Current < 100 || _b.Race.You.IsDown;
                if (_b.Race.Powers.Strikes.FirstOrDefault() is Strike s && _c.Race.Powers.Strikes.Any(o => Vector3.Distance(o.At, s.At) < 0.05f)) compared++;
            }
            Assert.True(compared > 20);
            Assert.True(hurt);
            Assert.Equal(100, _a.Race.You.Health.Current);
            Assert.Contains(_a.Show.Heard, s => s.StartsWith("note: Got " + _b.Match.You.Name));
            Assert.DoesNotContain(_c.Show.Heard, s => s.StartsWith("note: Got "));
            Assert.Contains(_b.Show.Heard, s => s.StartsWith("note: " + _a.Match.You.Name + " cursed you!"));
            foreach (var f in _party.Friends) Assert.Empty(f.Race.Powers.Barrages);
            foreach (var f in _party.Friends) Assert.Empty(f.Race.Powers.Strikes);
        }

        [Fact]
        public void TheirMirrorSendsItBack()
        {
            Use(_b, Loot.Mirror);
            _party.Run(0.3);
            Assert.True(_a.Ghost(_b).HasMirror);
            Use(_a, Loot.Storm);
            _party.Run(0.5);
            Assert.Equal(_a.Race.You, _a.Race.Powers.Barrages.Single().Over);
            Assert.Equal(_b.Ghost(_a), _b.Race.Powers.Barrages.Single().Over);
            Assert.Equal(_c.Ghost(_a), _c.Race.Powers.Barrages.Single().Over);
            bool down = false;
            for (int i = 0; i < 300; i++) { _party.Run(1 / 60.0); down |= _a.Race.You.IsDown; }
            Assert.True(down);
            Assert.Equal(100, _b.Race.You.Health.Current);
            Assert.False(_a.Ghost(_b).HasMirror);
        }

        [Fact]
        public void TheChickenBlowsUpOnceOnEveryComputer()
        {
            Use(_a, Loot.Chicken);
            _party.Run(0.2);
            foreach (var f in _party.Friends) Assert.Single(f.Race.Powers.Hunters);
            _party.Run(6);
            foreach (var f in _party.Friends)
            {
                Assert.Empty(f.Race.Powers.Hunters);
                Assert.Equal(1, f.Show.Heard.Count(s => s == "power_boom"));
            }
            Assert.Contains("hurt", _b.Show.Heard);
            Assert.Contains(_a.Show.Heard, s => s.StartsWith("note: Got " + _b.Match.You.Name));
        }

        [Fact]
        public void ABattedChickenComesBackToWhoeverSentIt()
        {
            _b.Plays = f => new Orders { Shove = f.Race.Powers.Hunters.Any(h => h.To == f.Race.You && Vector3.Distance(h.At, f.Race.You.Position) < 5) };
            Use(_a, Loot.Chicken);
            for (int i = 0; i < 400 && !_a.Race.Powers.Hunters.Any(h => h.To == _a.Race.You); i++) _party.Run(1 / 60.0);
            Assert.Equal(_a.Race.You, _a.Race.Powers.Hunters.Single().To);
            _party.Run(6);
            Assert.Equal(100, _b.Race.You.Health.Current);
            Assert.Contains("hurt", _a.Show.Heard);
            foreach (var f in _party.Friends) Assert.Empty(f.Race.Powers.Hunters);
        }

        [Fact]
        public void ThePotatoIsPassedRound()
        {
            Use(_a, Loot.Potato);
            _party.Run(1.2);
            foreach (var f in _party.Friends) Assert.Single(f.Race.Powers.Spuds);
            Assert.Equal(_b.Race.You, _b.Race.Powers.Spuds.Single().On);
            // b walks it over to c, and then leaves.
            Put(_b, _c.Race.You.Position - Vector3.UnitX * 1.5f);
            _party.Run(0.4);
            Assert.Equal(_c.Race.You, _c.Race.Powers.Spuds.Single().On);
            Assert.Equal(_a.Ghost(_c), _a.Race.Powers.Spuds.Single().On);
            Put(_b, _start + new Vector3(-7, 0, 4));
            Put(_a, _start + new Vector3(-7, 0, -6));
            bool hurt = false;
            for (int i = 0; i < 600; i++) { _party.Run(1 / 60.0); hurt |= _c.Race.You.Health.Current < 40 || _c.Race.You.IsDown; }
            Assert.True(hurt);
            Assert.Equal(100, _b.Race.You.Health.Current);
            foreach (var f in _party.Friends)
            {
                Assert.Empty(f.Race.Powers.Spuds);
                Assert.Equal(1, f.Show.Heard.Count(s => s == "power_boom"));
            }
            Assert.Contains(_b.Show.Heard, s => s.StartsWith("note: Got " + _c.Match.You.Name)); // whoever passed it on gets the credit
        }

        [Fact]
        public void AShockwaveTripsThoseAheadAndNotThoseBehind()
        {
            Use(_a, Loot.Wave);
            bool b = false, c = false;
            for (int i = 0; i < 120; i++) { _party.Run(1 / 60.0); b |= _b.Race.You.IsLimp; c |= _c.Race.You.IsLimp; }
            Assert.True(b);
            Assert.False(c);
            Assert.Equal(100, _a.Race.You.Health.Current);
        }

        [Fact]
        public void EveryoneSeesARocketAndNobodyCanTouchTheRider()
        {
            Put(_b, _a.Race.Run.Blocks.Last(x => x.Kind == PlatformKind.Solid && !x.Finish) is Block far ? new Vector3((float)far.X, (float)far.Y, (float)far.Z) : default);
            _party.Run(0.5);
            var was = _a.Race.You.Position;
            Use(_a, Loot.Rocket);
            _party.Run(0.4);
            Assert.True(_a.Race.You.IsRiding);
            Assert.True(_b.Ghost(_a).IsRiding);
            _a.Race.You.Hurt(50, Vector3.UnitX);
            Assert.Equal(100, _a.Race.You.Health.Current);
            _party.Run(5);
            Assert.False(_b.Ghost(_a).IsRiding);
            Assert.InRange(_a.Race.You.Position.Z - was.Z, 12, 100);
            Assert.InRange(Vector3.Distance(_b.Ghost(_a).Position, _a.Race.You.Position), 0, 0.2f);
        }

        [Fact]
        public void ATrickBoxIsTheSameBoxForEveryone()
        {
            Put(_a, _start + new Vector3(0, 0, 2));
            _a.Race.You.Face(Flat.UnitY);
            Use(_a, Loot.Trick);
            _party.Run(1);
            var box = _b.Race.Pickups.Peels.Single();
            Assert.True(box.IsBox);
            Put(_b, box.Rule.Position + Vector3.UnitY * 0.1f);
            _party.Run(0.5);
            Assert.True(_b.Race.You.IsLimp);
            foreach (var f in _party.Friends)
            {
                Assert.Empty(f.Race.Pickups.Peels);
                Assert.Contains("trick_spring", f.Show.Heard);
            }
            Assert.Contains(_a.Show.Heard, s => s.StartsWith("note: Got " + _b.Match.You.Name));
        }

        [Fact]
        public void SomeoneLeavingTakesWhatWasAfterThemAway()
        {
            Use(_a, Loot.Storm);
            Use(_a, Loot.Chicken);
            Use(_a, Loot.Potato);
            _party.Run(0.3);
            _b.Room.Leave();
            _party.Run(2);
            foreach (var f in new[] { _a, _c })
            {
                Assert.Empty(f.Race.Powers.Barrages);
                Assert.Empty(f.Race.Powers.Hunters);
                Assert.Empty(f.Race.Powers.Spuds);
            }
        }

        [Fact]
        public void NonsenseIsIgnored()
        {
            foreach (string item in new[] { "", "nothing", Loot.Storm, Loot.Mirror, "banana" })
                foreach (Shown shown in new[] { Shown.Strike, Shown.Reflected, Shown.Fizzled, Shown.Blew, Shown.Passed, Shown.Got, Shown.Finished, Shown.Use })
                    foreach (ushort to in new ushort[] { 0, 1, 2, 3, 99 })
                        _b.Room.Send(new Message { Type = Say.Show, Race = 0, Shown = shown, Item = item, P = new Vector3(1e4f, -500, 3), V = new Vector3(-400, 0, 0), To = to });
            _party.Run(12);
            foreach (var f in _party.Friends) Assert.Empty(f.Race.Powers.Barrages);
            Assert.False(_a.Race.You.Done);
        }
    }
}
