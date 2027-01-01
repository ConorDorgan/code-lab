using System;
using System.Collections.Generic;
using System.Linq;

namespace FootRace
{
    /// <summary>
    /// Rounds in the arenas with friends: what OnlineMatch is for courses. The host's computer says when a round is loaded, starts and is over.
    /// In a Power-Up Showdown everyone votes on the gun once a round is loaded, and picks a card after it. Call Step every frame, and Run to play.
    /// </summary>
    public sealed class OnlineArena
    {
        public enum Phase { Loading, Voting, Playing, Results, Over }

        public const double LoadWait = OnlineMatch.LoadWait, ResultsTime = 13; // with the winner going round on screen first
        /// <summary>In a showdown: time to vote, and then to see what won. And a look at the results, time to pick a card, and a moment to see what everyone took.</summary>
        public const double VoteTime = 15, VotedLook = 2, ResultsLook = 7, PickTime = ResultsLook + 20, PickedLook = 3;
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
        public double NextIn => Now == Phase.Results ? Math.Max(0, NextAt - _now()) : 0;
        private double NextAt => !Game.IsShowdown ? _overAt + ResultsTime : _settledAt is double at ? Math.Max(_overAt + ResultsLook, at + PickedLook) : _overAt + PickTime;
        /// <summary>Seconds left to vote.</summary>
        public double VoteLeft => Now == Phase.Voting && Game.Vote.IsOpen ? Math.Max(0, _votingAt + VoteTime - _now()) : 0;
        /// <summary>Seconds since the round ended.</summary>
        public double SinceOver => _now() - _overAt;

        /// <summary>Call Load, and then Loaded.</summary>
        public event Action RoundStarts;
        public event Action RoundOver;
        public event Action<Entrant> PlayerLeft;
        /// <summary>Someone who had left is here again.</summary>
        public event Action<Entrant> PlayerBack;
        /// <summary>The vote on the gun is open.</summary>
        public event Action VoteOpens;
        /// <summary>Someone has voted, or has their card.</summary>
        public event Action Chose;

        private readonly Room _room;
        private readonly Func<double> _now;
        private readonly HashSet<ushort> _ready = new HashSet<ushort>();
        private ArenaNet _net;
        private double _loadingAt, _overAt, _votingAt;
        private double? _began, _settledAt;
        private long _ran;
        private double _ago;    // while catching up, how long ago what's being heard was said
        private bool _catching, _isOld; // and it's from a round that's over
        private double Clock => _now() - _ago;
        private bool _sentPoll, _sentGo, _sentNext, _reopened;

        public OnlineArena(Room room, Message start, Func<double> now)
        {
            _room = room;
            _now = now;
            Players = start.Seats.Select(s => new Entrant { Id = s.Id, Name = Room.CleanName(s.Name), Colour = s.Colour, Style = s.Style, Loadout = s.Loadout, IsYou = s.Id == room.Me }).ToList();
            Game = new ArenaGame(start.Arena, start.Seed, Players.Select(p => new Part { Id = IdOf(p), Name = p.Name, Colour = p.Colour, Style = p.Style, Loadout = p.Loadout, IsYou = p.IsYou }));
            room.Heard += Hear;
        }

        private static string IdOf(Entrant p) => "p" + p.Id;

        /// <summary>Everyone, once they're listening for RoundStarts.</summary>
        public void Begin()
        {
            if (_room.IsHost) SendNext(0);
            if (_room.Past != null) CatchUp(_room.Past);
        }

        /// <summary>Goes through everything that has happened, each at the time it did, so the draws and deals come out as they did for everyone else.
        /// Only the round that's on now is shown.</summary>
        private void CatchUp(IReadOnlyList<(double Ago, Message Order)> past)
        {
            _catching = true;
            int last = -1;
            for (int i = 0; i < past.Count; i++) if (past[i].Order.Type == Say.Next) last = i;
            for (int i = 0; i < past.Count; i++)
            {
                _isOld = i < last;
                _ago = past[i].Ago;
                Hear(past[i].Order);
            }
            _ago = 0;
            _catching = _isOld = false;
            if (!(_began is double began)) return;
            _ran = Math.Max(0, (long)((_now() - began) / Arena.Tick));
            Arena.Run.Skip(_ran * (double)Arena.Tick);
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

        /// <summary>This computer's player votes on the gun, or wants one of the cards on offer. It counts once Chose says so.</summary>
        public void VoteHere(int choice) => _room.Send(new Message { Type = Say.Vote, Race = (byte)Round, Number = (ushort)choice });
        public void PickHere(int index) => _room.Send(new Message { Type = Say.Pick, Race = (byte)Round, Number = (ushort)index });

        private void Tell(Say what, int who, int number) => _room.Send(new Message { Type = what, Race = (byte)Round, You = Players[who].Id, Number = (ushort)number });

        private int IndexOf(ushort id)
        {
            for (int i = 0; i < Players.Count; i++) if (Players[i].Id == id) return i;
            return -1;
        }

        /// <summary>Runs the ticks that are due by the clock, whatever this player is doing. Returns how far it is to the next one, 0 to 1.</summary>
        public float Run(Action tick)
        {
            if (!(_began is double began)) return 1;
            double due = (_now() - began) / Arena.Tick;
            for (int n = 0; n < MostTicks && _ran + 1 <= due; n++, _ran++) tick();
            _net.Flush();
            return (float)Math.Clamp(due - _ran, 0, 1);
        }

        public void Step()
        {
            double now = _now();
            if (Now == Phase.Voting && !Game.Vote.IsOpen || Now == Phase.Results && !Game.Picking) _settledAt ??= now;
            if (!_room.IsHost || Round < 0) return;
            if (Now == Phase.Loading && !_sentGo && !_sentPoll && (now - _loadingAt >= LoadWait || Players.All(p => p.HasLeft || _ready.Contains(p.Id))))
            {
                if (!Game.IsShowdown) SendGo();
                else
                {
                    _sentPoll = true;
                    _room.Send(new Message { Type = Say.Poll, Race = (byte)Round });
                }
            }
            if (Now == Phase.Voting && !_sentGo)
            {
                // Out of time, so whoever hasn't voted gets whatever comes.
                if (Game.Vote.IsOpen && now >= _votingAt + VoteTime)
                    for (int i = 0; i < Players.Count; i++) if (!Game.Vote.HasVoted(i)) Tell(Say.Voted, i, Ballot.Random);
                if (_settledAt is double at && now >= at + VotedLook) SendGo();
            }
            if (Now == Phase.Results && !_sentNext && now >= NextAt)
            {
                for (int i = 0; i < Players.Count && Game.IsShowdown; i++) if (Game.Kits[i].CanChoose) Tell(Say.Picked, i, _luck.Next(Game.Kits[i].Offer.Count));
                SendNext(Round + 1);
            }
            if (Now == Phase.Over && !_reopened && now >= _overAt + ReopenAfter)
            {
                _reopened = true;
                _room.Reopen();
            }
        }

        private readonly Random _luck = new Random();

        private void SendGo()
        {
            _sentGo = true;
            _room.Send(new Message { Type = Say.Go, Race = (byte)Round });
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
                    if (_catching) break;
                    PlayerLeft?.Invoke(who);
                    Chose?.Invoke();
                    break;
                case Say.Return:
                    int at = IndexOf(m.You);
                    if (at < 0 || !Players[at].HasLeft) break;
                    Players[at].HasLeft = false;
                    Game.Back(IdOf(Players[at]));
                    _net?.Returned(m.You, at);
                    if (_catching) break;
                    PlayerBack?.Invoke(Players[at]);
                    Chose?.Invoke();
                    break;
                case Say.Scores when _catching: _net?.Hear(m); break;
                case Say.Next when m.Race == Round + 1 && Now != Phase.Playing && Now != Phase.Voting && Now != Phase.Over:
                    Round = m.Race;
                    Now = Phase.Loading;
                    _loadingAt = Clock;
                    _began = _settledAt = null;
                    _ran = 0;
                    _sentPoll = _sentGo = _sentNext = false;
                    _ready.Clear();
                    if (_isOld) Load(new Show());
                    else RoundStarts?.Invoke();
                    break;
                case Say.Ready when _room.IsHost && m.Race == Round && Now == Phase.Loading: _ready.Add(m.From); break;
                case Say.Poll when m.Race == Round && Now == Phase.Loading && Game.IsShowdown:
                    Now = Phase.Voting;
                    _votingAt = Clock;
                    _settledAt = null;
                    if (!_isOld) VoteOpens?.Invoke();
                    break;
                case Say.Vote when _room.IsHost && m.Race == Round && Now == Phase.Voting && IndexOf(m.From) is var voter && voter >= 0 && !Game.Vote.HasVoted(voter) && m.Number < Ballot.Choices:
                    Tell(Say.Voted, voter, m.Number);
                    break;
                case Say.Voted when m.Race == Round && Now == Phase.Voting && Game.Cast(IndexOf(m.You), m.Number): if (!_catching) Chose?.Invoke(); break;
                case Say.Pick when _room.IsHost && m.Race == Round && Now == Phase.Results && !_sentNext && Game.IsShowdown && IndexOf(m.From) is var picker && picker >= 0
                        && Game.Kits[picker].CanChoose && m.Number < Game.Kits[picker].Offer.Count:
                    Tell(Say.Picked, picker, m.Number);
                    break;
                case Say.Picked when m.Race == Round && Game.IsShowdown && Game.Take(IndexOf(m.You), m.Number): if (!_catching) Chose?.Invoke(); break;
                case Say.Go when m.Race == Round && Now == (Game.IsShowdown ? Phase.Voting : Phase.Loading):
                    Now = Phase.Playing;
                    _began = _catching ? Clock : _now() - _room.RoundTrip / 2;
                    if (_room.IsHost) _net.Begin();
                    break;
            }
        }

        private void Over()
        {
            Game.Count();
            _overAt = Clock;
            _settledAt = null;
            Now = Game.IsOver ? Phase.Over : Phase.Results;
            if (!_isOld) RoundOver?.Invoke();
        }
    }
}
