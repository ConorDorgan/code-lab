using System;
using System.Collections.Generic;
using System.Linq;

namespace FootRace
{
    /// <summary>
    /// A room of up to eight friends. Everyone is connected to the host only, who checks each message and passes it on.
    /// Call Step every frame. Nothing in here uses Unity.
    /// </summary>
    public sealed class Room : ILobby
    {
        public const ushort HostId = 1;
        public const double PingGap = 1, Silence = 15, JoinWait = 15;
        /// <summary>Seconds someone who lost the host keeps trying to get back in.</summary>
        public const double RejoinFor = 90;
        private const double RejoinTry = 10, RejoinGap = 2, // how long each try gets, and between them
            Quiet = 2.5; // a seat nobody has been heard from for this long can be taken back by whoever had it
        private const double RefuseWait = 0.5, ByeWait = 0.5;
        private const int MostEachSecond = 360, // twice what the quickest guns need, and a voice
             MostVoice = 75, // a second of talking is 50
             MostPackets = 600,
             Tries = 3, CodeLength = 5;
        private const string Letters = "BCDFGHJKLMNPQRSTVWXZ"; // no vowels, so no words, and nothing that looks like a number
        private const string Prefix = "rigger-run-";

        public LobbyStatus Status { get; private set; }
        public string Problem { get; private set; } = "";
        public string Code { get; private set; } = "";
        public bool IsHost { get; private set; }
        public int MostPlayers => Message.MostPlayers;
        public IReadOnlyList<LobbyPlayer> Players => _players;
        public event Action Changed;

        /// <summary>This computer's player.</summary>
        public ushort Me { get; private set; }
        /// <summary>Seconds for a message to go to the host and back. 0 for the host.</summary>
        public double RoundTrip { get; private set; }

        /// <summary>The host has started a match: the seed, the setup and who's in it.</summary>
        public event Action<Message> Started;
        /// <summary>Anything about the match, checked, with From set by the host.</summary>
        public event Action<Message> Heard;

        /// <summary>Someone else is talking. This works in the waiting room as well as in a match.</summary>
        public event Action<Message> Spoke;

        /// <summary>While Started is being told, if this player has come back to a match that's on: every order so far, and how many seconds ago it was given.
        /// Null if the match is only starting.</summary>
        public IReadOnlyList<(double Ago, Message Order)> Past { get; private set; }

        /// <summary>The host is asked where someone was, so they can go on from there.</summary>
        public Func<ushort, (byte Race, System.Numerics.Vector3 At)?> WhereIs;

        /// <summary>Tells the host it's the same player who was here before. Only the host ever sees it.</summary>
        public ulong Key = NewKey();

        public static ulong NewKey() => BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 8) | 1;

        private sealed class Peer
        {
            public ushort Id; // 0 until they've said hello
            public double HeardAt, SecondAt, RefusedAt = -1;
            public int InSecond, Packets, Voices;
            public ushort Ping;
            public Link Link;
            public ulong Key;
        }

        public Style Style
        {
            get => _style;
            set
            {
                if (_style == value) return;
                _style = value;
                TellWorn();
            }
        }

        /// <summary>The guns they bring to an arena.</summary>
        public Loadout Loadout
        {
            get => _loadout;
            set
            {
                if (_loadout.Equals(value)) return;
                _loadout = value;
                TellWorn();
            }
        }

        private void TellWorn()
        {
            if (!IsOpen) return;
            if (IsHost) Wears(HostId, _style, _loadout);
            else Give(0, new Message { Type = Say.Wear, Style = _style, Loadout = _loadout }.Write(), false);
        }

        private Style _style;
        private Loadout _loadout = Loadout.Usual[0];
        private readonly IWire _wire;
        private readonly Func<double> _now;
        private readonly Func<MatchSetup> _setup;
        private readonly Func<ArenaSetup> _arena;
        private readonly string _build;
        private readonly Func<int, int> _roll;
        private readonly List<LobbyPlayer> _players = new List<LobbyPlayer>();
        private readonly Dictionary<int, Peer> _peers = new Dictionary<int, Peer>(); // the host's
        private readonly List<double> _trips = new List<double>();
        private Link _link; // a guest's, to the host
        private ushort _nextId;
        private string _name;
        private double _since, _heardAt, _helloAt, _pingAt, _closeAt = -1;
        private int _tries;
        private double _rejoinUntil, _againAt = -1;
        // The match that's on. The host keeps what someone coming back needs: how it started, each order since, and who has gone.
        private Message _start;
        private readonly List<(double At, byte[] Bytes)> _orders = new List<(double, byte[])>();
        private readonly Dictionary<ulong, ushort> _away = new Dictionary<ulong, ushort>();
        private int _scored; // rounds whose last scores are among the orders
        private List<(double Ago, Message Order)> _past; // a guest's, until it has them all
        private Message _resume;

        /// <summary>build is anything that has to be the same on every computer, or the courses and rules would differ.
        /// arena is asked when the match starts, and gives null for courses.</summary>
        public Room(IWire wire, Func<double> now, Func<MatchSetup> setup, string build, Func<int, int> roll = null, Func<ArenaSetup> arena = null)
        {
            _arena = arena ?? (() => null);
            _wire = wire;
            _now = now;
            _setup = setup;
            _build = build.Length > Message.LongestBuild ? build.Substring(0, Message.LongestBuild) : build;
            _roll = roll ?? new Random().Next;
            wire.Opened += Opened;
            wire.Failed += Failed;
            wire.Came += peer => { if (IsHost && IsOpen) _peers[peer] = new Peer { HeardAt = _now(), SecondAt = _now(), Link = new Link((bytes, canBeLost) => _wire.Send(peer, bytes, canBeLost)) }; };
            wire.Went += Went;
            wire.Got += Got;
        }

        private bool IsTrying => Status == LobbyStatus.Connecting || Status == LobbyStatus.Rejoining;
        private bool IsOpen => Status == LobbyStatus.Waiting || Status == LobbyStatus.Racing;

        // ---------- What the menus ask for ----------

        public void Host(string name)
        {
            Reset();
            IsHost = true;
            _name = CleanName(name);
            _tries = 0;
            Open();
        }

        private void Open()
        {
            var letters = new char[CodeLength];
            for (int i = 0; i < letters.Length; i++) letters[i] = Letters[_roll(Letters.Length)];
            Code = new string(letters);
            _since = _now();
            Tell(LobbyStatus.Connecting);
            _wire.Host(Prefix + Code.ToLowerInvariant());
        }

        public void Join(string code, string name)
        {
            Reset();
            _name = CleanName(name);
            Code = CleanCode(code);
            if (Code == null)
            {
                Code = "";
                Fail("That isn't a room code. It's five letters, like BCDFG.");
                return;
            }
            _since = _now();
            Tell(LobbyStatus.Connecting);
            _wire.Join(Prefix + Code.ToLowerInvariant());
        }

        public void Begin()
        {
            if (!IsHost || Status != LobbyStatus.Waiting) return;
            var setup = _setup();
            var arena = _arena();
            if (arena == null && setup.Courses.Count == 0) return;
            var start = new Message { Type = Say.Start, From = HostId, Seed = (ulong)_roll(int.MaxValue) << 20 ^ (ulong)_roll(int.MaxValue), Setup = setup, Arena = arena, Seats = Seats() };
            var bytes = start.Write();
            Message.TryRead(bytes, out start); // a copy, so changing the setup afterwards can't change the host's match only
            foreach (var peer in Seated()) Give(peer, bytes, false);
            _start = start;
            _orders.Clear();
            _away.Clear();
            _scored = 0;
            Tell(LobbyStatus.Racing);
            Started?.Invoke(start);
        }

        /// <summary>The host, once a match is over: the same friends can play again, and new ones can join.</summary>
        public void Reopen()
        {
            if (!IsHost || Status != LobbyStatus.Racing) return;
            Status = LobbyStatus.Waiting;
            _start = null;
            TellRoom();
        }

        public void Leave()
        {
            bool open = IsOpen;
            if (open && IsHost)
            {
                ToAll(new Message { Type = Say.Bye, From = HostId });
                _closeAt = _now() + ByeWait; // so it arrives
            }
            Forget();
            if (_closeAt < 0) _wire.Close();
            Tell(LobbyStatus.Offline);
        }

        // ---------- Every frame ----------

        public void Step()
        {
            _wire.Step();
            double now = _now();
            if (_closeAt >= 0 && now >= _closeAt)
            {
                _closeAt = -1;
                _wire.Close();
            }
            if (Status == LobbyStatus.Connecting && now - _since > JoinWait)
                Fail(IsHost ? "Couldn't open a room. Check your internet connection and try again." : "The host didn't answer. Check the code and try again.");
            if (Status == LobbyStatus.Rejoining) StepRejoin(now);
            if (!IsOpen) return;

            bool ping = now >= _pingAt;
            if (ping) _pingAt = now + PingGap;
            if (IsHost)
            {
                foreach (var (id, peer) in _peers.Select(p => (p.Key, p.Value)).ToList())
                {
                    if (now - peer.HeardAt > Silence || peer.RefusedAt >= 0 && now - peer.RefusedAt > RefuseWait)
                    {
                        _wire.Kick(id);
                        Went(id);
                    }
                    else if (ping) Give(id, new Message { Type = Say.Ping, From = HostId, Stamp = now }.Write(), true);
                }
                if (ping && Status == LobbyStatus.Waiting) TellRoom(); // carries everyone's ping
            }
            else
            {
                if (ping) Give(0, new Message { Type = Say.Ping, Stamp = now }.Write(), true);
                if (now - _heardAt > Silence) Lost();
            }
        }

        /// <summary>The end of every frame: everything said during it goes now.</summary>
        public void Flush()
        {
            double now = _now();
            foreach (var peer in _peers.Values) peer.Link.Flush(now);
            _link?.Flush(now);
            _wire.Flush();
        }

        /// <summary>Sends to one computer, 0 being the host. Only a hello and its refusal go without this, so that other versions can read them.</summary>
        private void Give(int to, byte[] bytes, bool canBeLost) => (IsHost ? _peers[to].Link : _link)?.Send(bytes, canBeLost, _now());

        // ---------- Getting back in ----------

        /// <summary>A guest has lost the host, but it may well be only for a moment.</summary>
        private void Lost()
        {
            Forget();
            _wire.Close();
            _rejoinUntil = _now() + RejoinFor;
            _againAt = _now();
            Tell(LobbyStatus.Rejoining);
        }

        private void StepRejoin(double now)
        {
            if (now > _rejoinUntil) { Fail("Lost the connection to the host."); return; }
            if (_againAt < 0 && now - _since > RejoinTry) NotYet();
            if (_againAt < 0 || now < _againAt) return;
            _againAt = -1;
            _since = now;
            _wire.Join(Prefix + Code.ToLowerInvariant());
        }

        private void NotYet()
        {
            Forget();
            _wire.Close();
            _againAt = _now() + RejoinGap;
        }

        /// <summary>The host: someone who was in this match is here again. Everyone is told, and they're told everything that has happened.</summary>
        private void Welcome(int peer, Peer from, ushort id)
        {
            _away.Remove(from.Key);
            Sit(id);
            var back = new Message { Type = Say.Return, From = HostId, You = id };
            ToAll(back);
            _orders.Add((_now(), back.Write()));
            from.Id = id;
            var where = WhereIs?.Invoke(id);
            var s = _start;
            Give(peer, new Message
            {
                Type = Say.Resume, From = HostId, Seed = s.Seed, Setup = s.Setup, Arena = s.Arena, Seats = s.Seats, You = id, Number = (ushort)_orders.Count,
                Race = where?.Race ?? Message.Nobody, P = where?.At ?? default
            }.Write(), false);
            foreach (var (at, bytes) in _orders) Give(peer, new Message { Type = Say.Past, From = HostId, Time = (float)(_now() - at), Bytes = bytes }.Write(), false);
            Heard?.Invoke(back);
            Changed?.Invoke();
        }

        /// <summary>The seat they had when the match started, in the same place.</summary>
        private void Sit(ushort id)
        {
            string name = id.ToString();
            if (_start == null || _players.Any(p => p.Id == name)) return;
            int at = _start.Seats.FindIndex(s => s.Id == id);
            if (at < 0) return;
            _players.Insert(_start.Seats.Take(at).Count(s => _players.Any(p => p.Id == s.Id.ToString())), PlayerOf(_start.Seats[at]));
        }

        /// <summary>A guest who's back has heard everything: the match goes on from here.</summary>
        private void Resume()
        {
            var (start, past) = (_resume, _past);
            _resume = null;
            _past = null;
            _start = start;
            Seat(start.Seats);
            foreach (var (_, order) in past)
                if (order.Type == Say.Left) _players.RemoveAll(p => p.Id == order.You.ToString());
                else if (order.Type == Say.Return) Sit(order.You);
            Tell(LobbyStatus.Racing);
            Past = past;
            Started?.Invoke(start);
            Past = null;
        }

        /// <summary>What someone coming back has to hear. Everything else is either over or about to be said again.</summary>
        private void Keep(Message m, byte[] bytes)
        {
            if (m.Type == Say.Scores)
            {
                // Said over and over, but only how a round ended matters later.
                if (m.Stage != (byte)Arena.Stage.Over || m.Race < _scored) return;
                _scored = m.Race + 1;
            }
            else if (m.Type != Say.Next && m.Type != Say.Go && m.Type != Say.Finish && m.Type != Say.End && m.Type != Say.Picked && m.Type != Say.Poll && m.Type != Say.Voted) return;
            _orders.Add((_now(), bytes));
        }

        // ---------- Voices ----------

        /// <summary>Is there anyone to talk to?</summary>
        public bool HasCompany => IsOpen && _players.Count > 1;

        /// <summary>20 ms of this player talking. If it's lost it's lost: it would be too late by the time it was sent again.</summary>
        public void Speak(ushort number, bool starts, byte[] bytes)
        {
            if (!HasCompany) return;
            var m = new Message { Type = Say.Voice, From = Me, Number = number, Stage = (byte)(starts ? 1 : 0), Bytes = bytes };
            if (IsHost) PassVoice(m);
            else Give(0, m.Write(), true);
        }

        private void PassVoice(Message m)
        {
            var bytes = m.Write();
            foreach (var pair in _peers) if (pair.Value.Id != 0 && pair.Value.Id != m.From) Give(pair.Key, bytes, true);
        }

        // ---------- The match ----------

        /// <summary>The host tells one person something about the match, when the others know it already.</summary>
        public void SendTo(ushort id, Message m)
        {
            if (!IsHost || Status != LobbyStatus.Racing) return;
            m.From = HostId;
            foreach (var pair in _peers) if (pair.Value.Id == id) Give(pair.Key, m.Write(), m.CanBeLost);
        }

        /// <summary>Sends something about the match. The host hears its own orders too, so every computer does the same things in the same order.</summary>
        public void Send(Message m)
        {
            if (Status != LobbyStatus.Racing) return;
            m.From = Me;
            if (IsHost) Pass(m, m.Write());
            else Give(0, m.Write(), m.CanBeLost);
        }

        private static bool IsOrder(Say type) => type == Say.Next || type == Say.Go || type == Say.Finish || type == Say.End || type == Say.Picked || type == Say.Poll || type == Say.Voted ||
            type == Say.Hurt || type == Say.Out || type == Say.Back || type == Say.Armed || type == Say.Given || type == Say.Item || type == Say.Scores || type == Say.Told;
        private static bool IsForOne(Say type) => type == Say.Hit || type == Say.Pull || type == Say.Place || type == Say.Effect;
        private static bool IsForHost(Say type) => type == Say.Ready || type == Say.Done || type == Say.Pick || type == Say.Vote || type == Say.Claim || type == Say.Fell || type == Say.Swap;
        private static bool IsForOthers(Say type) => type == Say.At || type == Say.Show || type == Say.Poses || type == Say.Fired;

        /// <summary>The host: gives a message to whoever should have it.</summary>
        private void Pass(Message m, byte[] bytes)
        {
            if (m.From == HostId) Keep(m, bytes);
            foreach (var pair in _peers)
            {
                ushort id = pair.Value.Id;
                if (id == 0 || id == m.From || IsForHost(m.Type) || IsForOne(m.Type) && id != m.To) continue;
                Give(pair.Key, bytes, m.CanBeLost);
            }
            bool mine = m.From == HostId;
            if (IsOrder(m.Type) && mine || IsForHost(m.Type) || IsForOne(m.Type) && m.To == HostId && !mine || IsForOthers(m.Type) && !mine) Heard?.Invoke(m);
        }

        // ---------- What the wire tells us ----------

        private void Opened()
        {
            if (!IsTrying) return;
            _heardAt = _now();
            _link = IsHost ? null : new Link((bytes, canBeLost) => _wire.Send(0, bytes, canBeLost));
            if (IsHost)
            {
                Me = HostId;
                _players.Add(new LobbyPlayer { Id = HostId.ToString(), Name = _name, Style = _style, Loadout = _loadout, IsHost = true, IsYou = true });
                Tell(LobbyStatus.Waiting);
            }
            else
            {
                _wire.Send(0, new Message { Type = Say.Key, Seed = Key }.Write(), false);
                _wire.Send(0, new Message { Type = Say.Hello, Number = Message.Version, Build = _build, Name = _name, Style = _style, Loadout = _loadout }.Write(), false);
                _helloAt = _now();
            }
        }

        private void Failed(WireProblem problem)
        {
            if (Status == LobbyStatus.Connecting && problem == WireProblem.Taken && IsHost && ++_tries < Tries)
            {
                Open();
                return;
            }
            if (Status == LobbyStatus.Rejoining && problem != WireProblem.NoRoom) { NotYet(); return; }
            if (!IsTrying && !IsOpen) return;
            if (problem == WireProblem.Lost && IsOpen && !IsHost) { Lost(); return; }
            switch (problem)
            {
                case WireProblem.NoRoom when Status == LobbyStatus.Rejoining: Fail("Lost the connection, and the room has closed since."); break;
                case WireProblem.NoRoom: Fail($"There's no room with the code {Code}. Check it with the host."); break;
                case WireProblem.Unreachable: Fail("Couldn't reach the online service. Check your internet connection and try again."); break;
                case WireProblem.Taken: Fail("Couldn't find a free room code. Try again."); break;
                default: Fail(IsHost ? "The room lost its connection. Host again for a new code." : "Lost the connection to the host."); break;
            }
        }

        private void Went(int peer)
        {
            if (!_peers.TryGetValue(peer, out var was)) return;
            _peers.Remove(peer);
            if (was.Id == 0 || !IsOpen) return;
            bool racing = Status == LobbyStatus.Racing;
            _players.RemoveAll(p => p.Id == was.Id.ToString());
            if (racing)
            {
                var left = new Message { Type = Say.Left, From = HostId, You = was.Id };
                if (was.Key != 0) _away[was.Key] = was.Id;
                ToAll(left);
                _orders.Add((_now(), left.Write()));
                Heard?.Invoke(left);
                Changed?.Invoke();
            }
            else TellRoom();
        }

        private void Got(int peer, byte[] bytes)
        {
            if (!IsHost) { _link?.Hear(bytes, FromHost); return; }
            double now = _now();
            if (!IsOpen || !_peers.TryGetValue(peer, out var from)) return;
            from.HeardAt = now;
            if (now - from.SecondAt >= 1)
            {
                from.SecondAt = now;
                from.InSecond = from.Packets = from.Voices = 0;
            }
            if (++from.Packets <= MostPackets) from.Link.Hear(bytes, part => FromGuest(peer, from, part));
        }

        private void FromGuest(int peer, Peer from, byte[] bytes)
        {
            double now = _now();
            if (!IsOpen) return;
            if (++from.InSecond > MostEachSecond || from.RefusedAt >= 0 || !Message.TryRead(bytes, out var m)) return;
            switch (m.Type)
            {
                case Say.Ping:
                    Give(peer, new Message { Type = Say.Pong, From = HostId, Stamp = m.Stamp }.Write(), true);
                    return;
                case Say.Pong:
                    if (now >= m.Stamp) from.Ping = (ushort)Math.Min(9999, (now - m.Stamp) * 1000);
                    return;
                case Say.Key when from.Id == 0:
                    from.Key = m.Seed;
                    return;
                case Say.Hello when from.Id == 0:
                    Greet(peer, from, m);
                    return;
                case Say.Wear when from.Id != 0:
                    Wears(from.Id, m.Style, m.Loadout);
                    return;
                case Say.Voice when from.Id != 0:
                    if (++from.Voices > MostVoice) return;
                    m.From = from.Id;
                    PassVoice(m);
                    Spoke?.Invoke(m);
                    return;
            }
            if (from.Id == 0 || Status != LobbyStatus.Racing || !(IsForOne(m.Type) || IsForHost(m.Type) || IsForOthers(m.Type)) || IsForOne(m.Type) && m.To == from.Id) return;
            m.From = from.Id;
            Pass(m, m.Write());
        }

        /// <summary>The host: someone wants to come in.</summary>
        private void Greet(int peer, Peer from, Message hello)
        {
            bool same = hello.Number == Message.Version && hello.Build == _build;
            if (same && from.Key != 0)
            {
                // Their last connection died, and only they know yet.
                foreach (var (old, was) in _peers.Select(p => (p.Key, p.Value)).ToList())
                    if (was != from && was.Key == from.Key && _now() - was.HeardAt > Quiet)
                    {
                        _wire.Kick(old);
                        Went(old);
                    }
                if (Status == LobbyStatus.Racing && _away.TryGetValue(from.Key, out ushort id))
                {
                    Welcome(peer, from, id);
                    return;
                }
            }
            Refusal? why = !same ? Refusal.Version :
                Status == LobbyStatus.Racing ? Refusal.Started : _players.Count >= MostPlayers ? Refusal.Full : (Refusal?)null;
            if (why is Refusal no)
            {
                from.RefusedAt = _now();
                _wire.Send(peer, new Message { Type = Say.Refused, From = HostId, Why = no }.Write(), false);
                return;
            }
            from.Id = ++_nextId;
            int colour = Enumerable.Range(0, MostPlayers).First(c => _players.All(p => p.Colour != c));
            _players.Add(new LobbyPlayer { Id = from.Id.ToString(), Name = Unique(CleanName(hello.Name)), Colour = colour, Style = hello.Style, Loadout = hello.Loadout });
            TellRoom();
        }

        /// <summary>The host: someone has changed. A match that's on goes by what they wore when it started.</summary>
        private void Wears(ushort id, Style style, Loadout loadout)
        {
            if (!(_players.Find(p => p.Id == id.ToString()) is LobbyPlayer player)) return;
            (player.Style, player.Loadout) = (style, loadout);
            if (Status == LobbyStatus.Waiting) TellRoom();
        }

        private void FromHost(byte[] bytes)
        {
            if (!IsTrying && !IsOpen || !Message.TryRead(bytes, out var m)) return;
            _heardAt = _now();
            switch (m.Type)
            {
                case Say.Ping:
                    Give(0, new Message { Type = Say.Pong, Stamp = m.Stamp }.Write(), true);
                    break;
                case Say.Pong:
                    if (_heardAt >= m.Stamp) {
                        _trips.Add(Math.Min(2, _heardAt - m.Stamp));
                        if (_trips.Count > 5) _trips.RemoveAt(0);
                        RoundTrip = _trips.Min(); // the others were held up by slow frames
                    }
                    break;
                case Say.Refused:
                    if (!IsTrying) break;
                    if (Status == LobbyStatus.Rejoining && m.Why == Refusal.Started) { NotYet(); break; } // the host hasn't noticed they're gone
                    Fail(m.Why == Refusal.Full ? $"That room is full. It holds {MostPlayers} players." :
                        m.Why == Refusal.Started ? "They've already started. Try again when their match is over." :
                        "You and the host have different versions of the game. Both need the newest one.");
                    break;
                case Say.Bye: Fail("The host closed the room."); break;
                case Say.Voice:
                    if (IsOpen && m.From != Me) Spoke?.Invoke(m);
                    break;
                case Say.Room:
                    if (m.Seats.All(s => s.Id != m.You)) break;
                    Me = m.You;
                    Seat(m.Seats);
                    // They changed while they were coming in.
                    var you = _players.Find(p => p.IsYou);
                    if (you.Style != _style || !_loadout.Equals(you.Loadout)) TellWorn();
                    Tell(LobbyStatus.Waiting);
                    break;
                case Say.Start when Status == LobbyStatus.Waiting && m.Seats.Any(s => s.Id == Me):
                    Seat(m.Seats);
                    _start = m;
                    Tell(LobbyStatus.Racing);
                    Started?.Invoke(m);
                    break;
                case Say.Resume when IsTrying && m.Seats.Any(s => s.Id == m.You):
                    Me = m.You;
                    RoundTrip = Math.Min(1, _heardAt - _helloAt); // near enough until the first ping is back
                    _resume = m;
                    _past = new List<(double, Message)>();
                    break;
                case Say.Past when _resume != null:
                    if (Message.TryRead(m.Bytes, out var was)) _past.Add((m.Time + RoundTrip / 2, was));
                    if (--_resume.Number == 0) Resume();
                    break;
                case Say.Return when Status == LobbyStatus.Racing:
                    Sit(m.You);
                    Heard?.Invoke(m);
                    Changed?.Invoke();
                    break;
                case Say.Left when Status == LobbyStatus.Racing:
                    _players.RemoveAll(p => p.Id == m.You.ToString());
                    Heard?.Invoke(m);
                    Changed?.Invoke();
                    break;
                default:
                    if (Status != LobbyStatus.Racing || m.From == Me && !IsOrder(m.Type)) break;
                    bool order = IsOrder(m.Type) && m.From == HostId;
                    if (order || IsForOthers(m.Type) || IsForOne(m.Type) && m.To == Me) Heard?.Invoke(m);
                    break;
            }
        }

        // ---------- Pieces ----------

        private void Seat(List<Seat> seats)
        {
            _players.Clear();
            foreach (var s in seats) _players.Add(PlayerOf(s));
        }

        private LobbyPlayer PlayerOf(Seat s) => new LobbyPlayer { Id = s.Id.ToString(), Name = CleanName(s.Name), Colour = s.Colour, Style = s.Style, Loadout = s.Loadout, IsHost = s.Id == HostId, IsYou = s.Id == Me, PingMs = s.Ping };

        private List<Seat> Seats() => _players.Select(p => new Seat { Id = ushort.Parse(p.Id), Name = p.Name, Colour = (byte)p.Colour, Style = p.Style, Loadout = p.Loadout, Ping = (ushort)p.PingMs }).ToList();

        private IEnumerable<int> Seated() => _peers.Where(p => p.Value.Id != 0).Select(p => p.Key).ToList();

        private void ToAll(Message m)
        {
            var bytes = m.Write();
            foreach (int peer in Seated()) Give(peer, bytes, false);
        }

        private void TellRoom()
        {
            foreach (var peer in _peers.Values)
                if (_players.Find(p => p.Id == peer.Id.ToString()) is LobbyPlayer player) player.PingMs = peer.Ping;
            var seats = Seats();
            foreach (int peer in Seated()) Give(peer, new Message { Type = Say.Room, From = HostId, Seats = seats, You = _peers[peer].Id }.Write(), false);
            Changed?.Invoke();
        }

        private void Tell(LobbyStatus status)
        {
            Status = status;
            Changed?.Invoke();
        }

        private void Fail(string problem)
        {
            Forget();
            _closeAt = -1;
            _wire.Close();
            Problem = problem;
            Tell(LobbyStatus.Failed);
        }

        /// <summary>Before hosting or joining: whatever was open is closed at once.</summary>
        private void Reset()
        {
            Forget();
            Problem = "";
            Code = "";
            _closeAt = -1;
            _wire.Close();
        }

        private void Forget()
        {
            IsHost = false;
            Me = 0;
            RoundTrip = 0;
            _trips.Clear();
            _nextId = HostId;
            _pingAt = 0;
            _players.Clear();
            _peers.Clear();
            _link = null;
            _start = _resume = null;
            _past = null;
            _orders.Clear();
            _away.Clear();
            _againAt = -1;
        }

        /// <summary>Spaces, dashes and small letters are fine. Null if it isn't a code.</summary>
        public static string CleanCode(string typed)
        {
            string code = new string((typed ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
            return code.Length == CodeLength && code.All(c => Letters.IndexOf(c) >= 0) ? code : null;
        }

        /// <summary>At most 16 letters, on one line, and never markup: names go into text that would obey it.</summary>
        public static string CleanName(string typed)
        {
            string name = new string((typed ?? "").Where(c => !char.IsControl(c) && !char.IsSurrogate(c) && c != '<' && c != '>').ToArray()).Trim();
            if (name.Length > Message.LongestName) name = name.Substring(0, Message.LongestName).TrimEnd();
            return name.Length > 0 ? name : "Player";
        }

        private string Unique(string name)
        {
            string now = name;
            for (int n = 2; _players.Any(p => p.Name == now); n++)
            {
                string end = " " + n;
                now = name.Substring(0, Math.Min(name.Length, Message.LongestName - end.Length)).TrimEnd() + end;
            }
            return now;
        }
    }
}
