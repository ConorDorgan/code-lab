using System;
using System.Collections.Generic;
using System.Linq;

namespace FootRace.Online.Tests
{
    /// <summary>A relay in memory with its own clock. Messages take time, and those that can be lost sometimes are, or arrive out of order.</summary>
    public sealed class PretendNet
    {
        public double Now, Delay = 0.05, Jitter = 0.03, Lost = 0;
        public bool IsDown;
        public long Bytes;

        private readonly Random _random = new Random(5);
        private readonly Dictionary<string, Wire> _rooms = new Dictionary<string, Wire>();

        public Wire NewWire() => new Wire(this);

        public sealed class Wire : IWire
        {
            public event Action Opened;
            public event Action<WireProblem> Failed;
            public event Action<int> Came, Went;
            public event Action<int, byte[]> Got;

            /// <summary>Cut off without a word, like a pulled cable.</summary>
            public bool Unplugged;
            /// <summary>Seconds between freezes, which hold up everything to and from them for up to FreezeFor. 0 is never. And how much more they lose than everyone.</summary>
            public double FreezeEach, FreezeFor = 0.4, Lost;
            private double _frozenUntil, _freezeAt;
            public string Room;

            private readonly PretendNet _net;
            private readonly List<(double At, long Order, Action Do)> _due = new List<(double, long, Action)>();
            private readonly Dictionary<int, (Wire Wire, int TheirNumber)> _links = new Dictionary<int, (Wire, int)>();
            private readonly List<Action> _out = new List<Action>(); // PurrNet keeps what's sent until it's next pumped
            private double _lastAt;
            private long _order;
            private int _next = 1, _life;

            public Wire(PretendNet net) => _net = net;

            public void Freeze(double seconds) => _frozenUntil = _net.Now + seconds;

            /// <summary>When something sent now gets past this end.</summary>
            private double Past(double at)
            {
                if (FreezeEach <= 0) return Math.Max(at, _frozenUntil);
                if (at >= _freezeAt)
                {
                    _frozenUntil = at + _net._random.NextDouble() * FreezeFor;
                    _freezeAt = _frozenUntil + FreezeEach * (0.5 + _net._random.NextDouble());
                }
                return Math.Max(at, _frozenUntil);
            }

            private void Later(double wait, Action act, bool inOrder = true)
            {
                double at = _net.Now + wait;
                if (inOrder) _lastAt = at = Math.Max(at, _lastAt);
                int life = _life;
                _due.Add((at, _order++, () => { if (life == _life) act(); }));
            }

            public void Host(string room)
            {
                Later(0.1, () =>
                {
                    if (_net.IsDown) { Failed?.Invoke(WireProblem.Unreachable); return; }
                    if (_net._rooms.ContainsKey(room)) { Failed?.Invoke(WireProblem.Taken); return; }
                    _net._rooms[Room = room] = this;
                    Opened?.Invoke();
                });
            }

            public void Join(string room)
            {
                Later(0.1, () =>
                {
                    if (_net.IsDown) { Failed?.Invoke(WireProblem.Unreachable); return; }
                    if (!_net._rooms.TryGetValue(room, out var host)) { Failed?.Invoke(WireProblem.NoRoom); return; }
                    int number = host._next++;
                    _links[0] = (host, number);
                    host._links[number] = (this, 0);
                    host.Later(0, () => host.Came?.Invoke(number));
                    Opened?.Invoke();
                });
            }

            public void Send(int to, byte[] bytes, bool canBeLost)
            {
                if (Unplugged || !_links.TryGetValue(to, out var link) || link.Wire.Unplugged) return;
                _net.Bytes += bytes.Length;
                double lost = Math.Max(_net.Lost, Math.Max(Lost, link.Wire.Lost)), again = 0;
                if (canBeLost && _net._random.NextDouble() < lost) return;
                while (!canBeLost && _net._random.NextDouble() < lost) again += 0.025 + 2.1 * (2 * _net.Delay + _net.Jitter); // LiteNetLib's wait before sending it again
                var copy = bytes.ToArray();
                _out.Add(() => link.Wire.Later(link.Wire.Past(Past(_net.Now)) - _net.Now + again + _net.Delay + _net._random.NextDouble() * _net.Jitter, () => link.Wire.Got?.Invoke(link.TheirNumber, copy), !canBeLost));
            }

            public void Flush()
            {
                foreach (var send in _out) send();
                _out.Clear();
            }

            public void Kick(int peer)
            {
                Flush();
                if (!_links.Remove(peer, out var link)) return;
                link.Wire._links.Remove(0);
                link.Wire.Later(_net.Delay, () => link.Wire.Failed?.Invoke(WireProblem.Lost));
            }

            public void Close()
            {
                Flush();
                _life++;
                _due.Clear();
                _lastAt = 0;
                if (Room != null) _net._rooms.Remove(Room);
                Room = null;
                foreach (var (wire, theirs) in _links.Values.ToList())
                {
                    wire._links.Remove(theirs);
                    if (Unplugged) continue;
                    if (theirs == 0) wire.Later(_net.Delay, () => wire.Failed?.Invoke(WireProblem.Lost));
                    else wire.Later(_net.Delay, () => wire.Went?.Invoke(theirs));
                }
                _links.Clear();
            }

            public void Step()
            {
                Flush();
                while (true)
                {
                    var next = _due.Where(d => d.At <= _net.Now).OrderBy(d => d.At).ThenBy(d => d.Order).FirstOrDefault();
                    if (next.Do == null) return;
                    _due.Remove(next);
                    next.Do();
                }
            }
        }
    }
}
