using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>How someone is doing in an online match.</summary>
    public sealed class Entrant
    {
        public ushort Id;
        public string Name;
        public int Colour;
        public bool IsYou, HasLeft;
        public int Points, LastPoints, LastPlace;
        /// <summary>One for each course so far. Null for one they didn't finish.</summary>
        public readonly List<float?> Times = new List<float?>();
    }

    /// <summary>
    /// A match in step on every computer: course after course, with points for each. It only moves on when the host says so, and those orders
    /// reach everyone in the same order. The host's own computer decides when. Call Step every frame.
    /// </summary>
    public sealed class OnlineMatch
    {
        public enum Phase { Loading, Racing, Results, Over }

        public const double LoadWait = 25, Overtime = Match.OvertimeSeconds, ResultsTime = 10, Countdown = 3;
        private static readonly int[] PointsByPlace = { 10, 8, 6, 5, 4, 3, 2, 2 }; // as in core's Match, which also deals out upgrades. The last course counts double

        public readonly IReadOnlyList<SectionDef> Courses;
        public readonly MatchSetup Setup;
        public readonly IReadOnlyList<Entrant> Players;
        public readonly ulong Seed;

        public Phase Now { get; private set; }
        public int Race { get; private set; } = -1;
        public SectionDef Course => Courses[Math.Max(0, Race)];
        public bool IsLast => Race == Courses.Count - 1;
        public Entrant You => Players.First(p => p.IsYou);
        /// <summary>Their time on this course, or null if they're still running.</summary>
        public float? TimeOf(Entrant who) => _times.TryGetValue(who.Id, out float t) ? t : (float?)null;
        /// <summary>Everyone still here.</summary>
        public IEnumerable<Entrant> Present => Players.Where(p => !p.HasLeft);
        /// <summary>Best first.</summary>
        public IEnumerable<Entrant> Table => Players.OrderByDescending(p => p.Points).ThenBy(p => p.HasLeft).ThenBy(p => p.Times.Sum(t => t ?? 1000)).ThenBy(p => p.Id);

        /// <summary>Seconds until the race is stopped, once someone has finished. Null before that.</summary>
        public double? TimeLeft => Now == Phase.Racing && _firstAt is double at ? Math.Max(0, at + Overtime - _now()) : (double?)null;
        /// <summary>Seconds until the next course.</summary>
        public double NextIn => Now == Phase.Results ? Math.Max(0, _overAt + ResultsTime - _now()) : 0;

        /// <summary>Load Course and call Loaded.</summary>
        public event Action CourseStarts;
        /// <summary>The countdown starts. It really started this many seconds ago, on the host's computer.</summary>
        public event Action<double> Goes;
        /// <summary>Someone finished, and in which place.</summary>
        public event Action<Entrant, int> Finished;
        /// <summary>The race is over and the points are in.</summary>
        public event Action RaceOver;
        public event Action<Entrant> PlayerLeft;

        /// <summary>How far along the course someone is, 0 to 1. The host uses it to place whoever didn't finish.</summary>
        public Func<ushort, float> Progress = id => 0;

        private readonly Room _room;
        private readonly Func<double> _now;
        private readonly HashSet<ushort> _ready = new HashSet<ushort>();
        private readonly Dictionary<ushort, float> _times = new Dictionary<ushort, float>();
        private double _loadingAt, _overAt;
        private double? _firstAt;
        private bool _gone, _sentEnd, _sentNext, _reopened;

        public OnlineMatch(Room room, Message start, IReadOnlyList<SectionDef> library, Func<double> now)
        {
            _room = room;
            _now = now;
            Setup = start.Setup;
            Setup.Tidy(library);
            Seed = start.Seed;
            Courses = new MatchRun(Setup, library, new Rng(Seed)).Courses;
            Players = start.Seats.Select(s => new Entrant { Id = s.Id, Name = Room.CleanName(s.Name), Colour = s.Colour, IsYou = s.Id == room.Me }).ToList();
            room.Heard += Hear;
        }

        /// <summary>Everyone, once they're listening for CourseStarts.</summary>
        public void Begin()
        {
            if (_room.IsHost) SendNext(0);
        }

        public void Dispose() => _room.Heard -= Hear;

        public void Loaded() => _room.Send(new Message { Type = Say.Ready, Race = (byte)Race });

        /// <summary>This computer's player crossed the line.</summary>
        public void FinishedHere(float seconds) => _room.Send(new Message { Type = Say.Done, Race = (byte)Race, Time = seconds });

        public void Step()
        {
            if (!_room.IsHost || Race < 0) return;
            double now = _now();
            switch (Now)
            {
                case Phase.Loading: CheckGo(now - _loadingAt >= LoadWait); break;
                case Phase.Racing:
                    if (!_sentEnd && (_firstAt is double at && now - at >= Overtime || Present.All(p => _times.ContainsKey(p.Id)))) SendEnd();
                    break;
                case Phase.Results:
                    if (!_sentNext && now - _overAt >= ResultsTime) SendNext(Race + 1);
                    break;
                case Phase.Over:
                    if (_reopened) break;
                    _reopened = true;
                    _room.Reopen();
                    break;
            }
        }

        private void SendNext(int race)
        {
            _sentNext = true;
            _room.Send(new Message { Type = Say.Next, Race = (byte)race });
        }

        private void CheckGo(bool force)
        {
            if (_gone || !force && !Present.All(p => _ready.Contains(p.Id))) return;
            _gone = true;
            _room.Send(new Message { Type = Say.Go, Race = (byte)Race });
        }

        private void SendEnd()
        {
            _sentEnd = true;
            _room.Send(new Message { Type = Say.End, Race = (byte)Race, Seats = Players.Select(p => new Seat { Id = p.Id, Progress = p.HasLeft ? 0 : Math.Clamp(Progress(p.Id), 0, 1) }).ToList() });
        }

        private void Hear(Message m)
        {
            if (m.Type == Say.Left) { Leave(m.You); return; }
            if (m.Type == Say.Next)
            {
                if (m.Race != Race + 1 || m.Race >= Courses.Count || Now == Phase.Racing) return;
                Race = m.Race;
                Now = Phase.Loading;
                _loadingAt = _now();
                _firstAt = null;
                _gone = _sentEnd = _sentNext = false;
                _ready.Clear();
                _times.Clear();
                CourseStarts?.Invoke();
                return;
            }
            if (m.Race != Race) return;
            switch (m.Type)
            {
                case Say.Ready when _room.IsHost && Now == Phase.Loading:
                    _ready.Add(m.From);
                    break;
                case Say.Go when Now == Phase.Loading:
                    Now = Phase.Racing;
                    Goes?.Invoke(_room.RoundTrip / 2);
                    break;
                case Say.Done when _room.IsHost && Now == Phase.Racing && !_sentEnd && !_times.ContainsKey(m.From) && Present.Any(p => p.Id == m.From):
                    _room.Send(new Message { Type = Say.Finish, Race = m.Race, You = m.From, Time = m.Time });
                    break;
                case Say.Finish when Now == Phase.Racing && !_times.ContainsKey(m.You) && Players.FirstOrDefault(p => p.Id == m.You) is Entrant who:
                    _times[m.You] = m.Time;
                    _firstAt ??= _now();
                    Finished?.Invoke(who, _times.Values.Count(t => t < m.Time) + 1);
                    break;
                case Say.End when Now == Phase.Racing:
                    Score(m.Seats);
                    break;
            }
        }

        private void Score(List<Seat> progress)
        {
            float Reached(Entrant p) => progress.FirstOrDefault(s => s.Id == p.Id).Progress;
            var order = Players.OrderBy(p => _times.TryGetValue(p.Id, out float t) ? t : float.MaxValue).ThenBy(p => p.HasLeft).ThenByDescending(Reached).ThenBy(p => p.Id).ToList();
            for (int i = 0; i < order.Count; i++)
            {
                var p = order[i];
                bool finished = _times.TryGetValue(p.Id, out float time);
                p.LastPoints = finished ? PointsByPlace[i] * (IsLast ? 2 : 1) : 0;
                p.LastPlace = i + 1;
                p.Points += p.LastPoints;
                p.Times.Add(finished ? time : (float?)null);
            }
            _overAt = _now();
            Now = IsLast ? Phase.Over : Phase.Results;
            RaceOver?.Invoke();
        }

        private void Leave(ushort id)
        {
            var who = Players.FirstOrDefault(p => p.Id == id);
            if (who == null || who.HasLeft) return;
            who.HasLeft = true;
            PlayerLeft?.Invoke(who);
        }
    }
}
