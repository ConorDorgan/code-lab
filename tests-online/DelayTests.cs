using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Online.Tests
{
    /// <summary>How old what you see of a friend is: from their own screen, through the host, to yours.</summary>
    public class DelayTests
    {
        private readonly ITestOutputHelper _out;
        public DelayTests(ITestOutputHelper output) => _out = output;

        private const float Speed = 6;

        /// <summary>One friend goes along at a steady speed while another watches. Seconds behind for each frame, and how unevenly they seem to move.</summary>
        private (double Middle, double Worst, double Uneven, float Jump) Measure(int from, int to, Action<PretendNet> net, Action<Party> line = null)
        {
            var party = new Party(3, net).Begin().Racing();
            line?.Invoke(party);
            Friend mover = party.Friends[from], watcher = party.Friends[to];
            var start = mover.Race.You.Position;
            double began = mover.Race.Run.Time;
            Vector3 Going() => start + Vector3.UnitZ * (float)((mover.Race.Run.Time - began) * Speed) + Vector3.UnitY * 30
                + Vector3.UnitX * (float)(3 * Math.Sin((mover.Race.Run.Time - began) * 2)); // weaving, so it can't just be guessed
            mover.Plays = f => { f.Race.You.Place(Going(), Vector3.UnitZ * Speed); return default; };
            party.Run(8); // long enough to settle
            var behind = new List<double>();
            var steps = new List<double>();
            var was = watcher.Ghost(mover).Position;
            float last = was.Z, jump = 0;
            for (int i = 0; i < 1200; i++)
            {
                party.Run(0.5 / 60); // one frame
                float z = watcher.Ghost(mover).Position.Z;
                behind.Add((Going().Z - z) / Speed);
                steps.Add((z - last) / Speed * 60);
                last = z;
                jump = Math.Max(jump, Vector3.Distance(was, watcher.Ghost(mover).Position));
                was = watcher.Ghost(mover).Position;
            }
            behind.Sort();
            double uneven = Math.Sqrt(steps.Average(s => (s - steps.Average()) * (s - steps.Average())));
            var result = (behind[600], behind[1188], uneven, jump);
            _out.WriteLine($"{from} to {to}: {result.Item1 * 1000:0} ms behind, at worst {result.Item2 * 1000:0}, uneven {uneven:0.00}, biggest step {jump * 100:0} cm");
            return result;
        }

        /// <summary>Seconds for something that has to arrive, like a hit, to get from one to the other: the middle one, and the slowest in twenty.</summary>
        private (double Middle, double Slow) MeasureSure(int from, int to, Action<Party> line)
        {
            var party = new Party(3).Begin().Racing();
            line(party);
            var sent = new Dictionary<int, double>();
            var took = new List<double>();
            int last = 0;
            party.Friends[to].Room.Heard += m =>
            {
                if (m.Type != Say.Show || m.Shown != Shown.Slip) return;
                Assert.Equal(++last, m.Number); // each once, in order
                took.Add(party.Net.Now - sent[m.Number]);
            };
            for (int i = 1; i <= 300; i++)
            {
                sent[i] = party.Net.Now;
                party.Friends[from].Room.Send(new Message { Type = Say.Show, Shown = Shown.Slip, Item = "", Number = (ushort)i });
                party.Run(0.1);
            }
            party.Run(5);
            Assert.Equal(300, took.Count);
            took.Sort();
            _out.WriteLine($"sure {from} to {to}: {took[150] * 1000:0} ms, slowest 5% {took[285] * 1000:0}; " + string.Join(" ", took.Skip(200).Where((_, i) => i % 5 == 0).Select(t => (t * 1000).ToString("0"))));
            return (took[150], took[285]);
        }

        private static void Rough(PretendNet.Wire wire) => (wire.FreezeEach, wire.FreezeFor, wire.Lost) = (2, 0.4, 0.08);

        private static void Usual(PretendNet n) => (n.Delay, n.Jitter, n.Lost) = (0.04, 0.02, 0.01);
        private static void OneIsRough(Party p) { (p.Net.Delay, p.Net.Jitter) = (0.04, 0.02); Rough(p.Friends[1].Wire); }

        [Theory]
        [InlineData(1, 2, 0.1)]
        [InlineData(1, 0, 0.06)]
        [InlineData(0, 1, 0.06)]
        public void OnAGoodConnectionTheyreHardlyBehind(int from, int to, double most) =>
            Assert.InRange(Measure(from, to, n => (n.Delay, n.Jitter) = (0.02, 0.005)).Worst, 0, most);

        [Fact]
        public void OnTheUsualOneToo() => Assert.InRange(Measure(1, 2, Usual).Middle, 0, 0.16);

        /// <summary>Lost messages and freezes don't make anyone jump about. 15 cm is a running step.</summary>
        [Theory]
        [InlineData(1, 2)]
        [InlineData(1, 0)]
        [InlineData(0, 1)]
        public void ABadConnectionIsStillSmooth(int from, int to)
        {
            // Waiting longer would be smoother still, but puts everyone further behind all the time.
            var bad = Measure(from, to, n => (n.Delay, n.Jitter, n.Lost) = (0.06, 0.08, 0.08));
            Assert.InRange(bad.Jump, 0, 0.45f);
            Assert.InRange(bad.Middle, 0, from + to == 3 ? 0.22 : 0.13);
            Assert.InRange(Measure(from, to, null, OneIsRough).Jump, 0, 0.45f);
        }

        [Fact]
        public void OneBadConnectionDoesntSlowTheOthersDown() => Assert.InRange(Measure(0, 2, null, OneIsRough).Worst, 0, 0.1);

        [Fact]
        public void HitsGetThroughABadConnectionQuicklyOnceEachAndInOrder()
        {
            Assert.InRange(MeasureSure(1, 2, OneIsRough).Slow, 0, 0.35);
            Assert.InRange(MeasureSure(1, 0, OneIsRough).Slow, 0, 0.3);
            Assert.InRange(MeasureSure(0, 1, p => (p.Net.Delay, p.Net.Jitter, p.Net.Lost) = (0.04, 0.02, 0.2)).Slow, 0, 0.25);
        }

        [Fact]
        public void SomeoneCutOffForTenSecondsCarriesOn()
        {
            var party = new Party(3).Begin().Racing();
            var line = party.Friends[1].Wire;
            line.Freeze(10);
            party.Run(9);
            party.Run(4);
            Assert.All(party.Friends, f => Assert.Equal((LobbyStatus.Racing, 2), (f.Room.Status, f.Race.Ghosts.Count(g => !g.HasLeft))));
            party.Friends[1].Plays = _ => new Orders { Move = new Vector2(1, 0) };
            party.Run(1);
            Assert.InRange(Vector3.Distance(party.Friends[2].Ghost(party.Friends[1]).Position, party.Friends[1].Race.You.Position), 0, 2);
        }
    }
}
