using System;
using System.Collections.Generic;
using System.Linq;

namespace FootRace
{
    /// <summary>
    /// Rounds in the arenas with friends: what OnlineMatch is for courses. The host's computer says when a round is loaded, starts and is over.
    /// Call Step every frame, and Run to play.
    /// </summary>
    public sealed class OnlineArena
    {
        public enum Phase { Loading, Playing, Results, Over }

        public const double LoadWait = OnlineMatch.LoadWait, ResultsTime = 13; // with the winner going round on screen first
        private const double ReopenAfter = 2;
        private const int MostTicks = 30; // in a frame, to catch up after a stutter

        public readonly ArenaGame Game;
        public readonly IReadOnlyList<Entrant> Players;
        public Phase Now { get; private set; }
        public int Round { get; private set; } = -1;
        public Arena Arena => Game.Arena;
        /// <summary>The round is being played. Until then everyone stands still.</summary>
        public bool IsGoing => _began.HasValue;
        /// <summary>Seconds until the next round.</summary>
        public double NextIn => Now == Phase.Results ? Math.Max(0, _overAt + ResultsTime - _now()) : 0;

        /// <summary>Call Load, and then Loaded.</summary>
        public event Action RoundStarts;
        public event Action RoundOver;
        public event Action<Entrant> PlayerLeft;

        private readonly Room _room;
        private readonly Func<double> _now;
        private readonly HashSet<ushort> _ready = new HashSet<ushort>();
        private ArenaNet _net;
        private double _loadingAt, _overAt;
        private double? _began;
        private long _ran;
        private bool _sentGo, _sentNext, _reopened;

        public OnlineArena(Room room, Message start, Func<double> now)
        {
            _room = room;
            _now = now;
            Players = start.Seats.Select(s => new Entrant { Id = s.Id, Name = Room.CleanName(s.Name), Colour = s.Colour, Style = s.Style, IsYou = s.Id == room.Me }).ToList();
            Game = new ArenaGame(start.Arena, start.Seed, Players.Select(p => new Part { Id = IdOf(p), Name = p.Name, Colour = p.Colour, Style = p.Style, IsYou = p.IsYou }));
            room.Heard += Hear;
        }

        private static string IdOf(Entrant p) => "p" + p.Id;

        /// <summary>Everyone, once they're listening for RoundStarts.</summary>
        public void Begin()
        {
            if (_room.IsHost) SendNext(0);
        }

        public void Dispose()
        {
            _net?.Dispose();
            _room.Heard -= Hear;
        }

        public Arena Load(Show show)
        {
            _net?.Dispose();
            _net = new ArenaNet(_room, Round, Players);
            var arena = Game.Next(show, false, _net);
            _net.Join(arena);
            arena.Ended += Over;
            return arena;
        }

        public void Loaded() => _room.Send(new Message { Type = Say.Ready, Race = (byte)Round });

        /// <summary>Runs the ticks that are due by the clock, whatever this player is doing. Returns how far it is to the next one, 0 to 1.</summary>
        public float Run(Action tick)
        {
            if (!(_began is double began)) return 1;
            double due = (_now() - began) / Arena.Tick;
            for (int n = 0; n < MostTicks && _ran + 1 <= due; n++, _ran++) tick();
            return (float)Math.Clamp(due - _ran, 0, 1);
        }

        public void Step()
        {
            if (!_room.IsHost || Round < 0) return;
            double now = _now();
            if (Now == Phase.Loading && !_sentGo && (now - _loadingAt >= LoadWait || Players.All(p => p.HasLeft || _ready.Contains(p.Id))))
            {
                _sentGo = true;
                _room.Send(new Message { Type = Say.Go, Race = (byte)Round });
            }
            if (Now == Phase.Results && !_sentNext && now >= _overAt + ResultsTime) SendNext(Round + 1);
            if (Now == Phase.Over && !_reopened && now >= _overAt + ReopenAfter)
            {
                _reopened = true;
                _room.Reopen();
            }
        }

        private void SendNext(int round)
        {
            _sentNext = true;
            _room.Send(new Message { Type = Say.Next, Race = (byte)round });
        }

        private void Hear(Message m)
        {
            switch (m.Type)
            {
                case Say.Left:
                    var who = Players.FirstOrDefault(p => p.Id == m.You);
                    if (who == null || who.HasLeft) break;
                    who.HasLeft = true;
                    Game.Left(IdOf(who));
                    _net?.Left(who.Id);
                    PlayerLeft?.Invoke(who);
                    break;
                case Say.Next when m.Race == Round + 1 && Now != Phase.Playing && Now != Phase.Over:
                    Round = m.Race;
                    Now = Phase.Loading;
                    _loadingAt = _now();
                    _began = null;
                    _ran = 0;
                    _sentGo = _sentNext = false;
                    _ready.Clear();
                    RoundStarts?.Invoke();
                    break;
                case Say.Ready when _room.IsHost && m.Race == Round && Now == Phase.Loading: _ready.Add(m.From); break;
                case Say.Go when m.Race == Round && Now == Phase.Loading:
                    Now = Phase.Playing;
                    _began = _now() - _room.RoundTrip / 2;
                    if (_room.IsHost) _net.Begin();
                    break;
            }
        }

        private void Over()
        {
            Game.Count();
            _overAt = _now();
            Now = Game.IsOver ? Phase.Over : Phase.Results;
            RoundOver?.Invoke();
        }
    }
}
