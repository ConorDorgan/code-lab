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
        public Style Style;
        public Loadout Loadout;
        public bool IsYou, HasLeft;
        public int Points, LastPoints, LastPlace;
        public readonly Kit Kit = new Kit();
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
        /// <summary>With upgrades on: a look at the results, time to pick, and a moment to see what everyone took. It moves on early once they all have.</summary>
        public const double ResultsLook = 5, PickTime = ResultsLook + Match.DraftSeconds, PickedLook = 3;
        private static readonly int[] PointsByPlace = { 10, 8, 6, 5, 4, 3, 2, 2 }; // as in core's Match, which can't play courses the host picked. The last course counts double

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
        public float? TimeOf(Entrant who) => TimeOf(who.Id);
        public float? TimeOf(ushort who) => _times.TryGetValue(who, out float t) ? t : (float?)null;
        /// <summary>Everyone still here.</summary>
        public IEnumerable<Entrant> Present => Players.Where(p => !p.HasLeft);
        /// <summary>Best first.</summary>
        public IEnumerable<Entrant> Table => Players.OrderByDescending(p => p.Points).ThenBy(p => p.HasLeft).ThenBy(p => p.Times.Sum(t => t ?? 1000)).ThenBy(p => p.Id);

        /// <summary>Seconds until the race is stopped, once someone has finished. Null before that.</summary>
        public double? TimeLeft => Now == Phase.Racing && _firstAt is double at ? Math.Max(0, at + Overtime - _now()) : (double?)null;
        /// <summary>Seconds until the next course.</summary>
        public double NextIn => Now == Phase.Results ? Math.Max(0, NextAt - _now()) : 0;
        private double NextAt => !Setup.HasUpgrades ? _overAt + ResultsTime : _settledAt is double at ? Math.Max(_overAt + ResultsLook, at + PickedLook) : _overAt + PickTime;
        /// <summary>Is anyone still picking an upgrade?</summary>
        public bool Picking => Now == Phase.Results && Present.Any(p => p.Kit.CanChoose);
        /// <summary>Seconds since the race ended.</summary>
        public double SinceOver => _now() - _overAt;

        public CharacterStats StatsOf(Entrant who) => Setup.Stats(who.Kit.Has);

        /// <summary>Load Course and call Loaded.</summary>
        public event Action CourseStarts;
        /// <summary>The countdown starts. It really started this many seconds ago, on the host's computer.</summary>
        public event Action<double> Goes;
        /// <summary>Someone finished, and in which place.</summary>
        public event Action<Entrant, int> Finished;
        /// <summary>The race is over and the points are in.</summary>
        public event Action RaceOver;
        public event Action<Entrant> PlayerLeft;
        /// <summary>Someone who had left is here again.</summary>
        public event Action<Entrant> PlayerBack;
        /// <summary>Someone has their upgrade.</summary>
        public event Action<Entrant> Picked;

        /// <summary>How far along the course someone is, 0 to 1. The host uses it to place whoever didn't finish.</summary>
        public Func<ushort, float> Progress = id => 0;

        private readonly Room _room;
        private readonly Func<double> _now;
        private readonly HashSet<ushort> _ready = new HashSet<ushort>();
        private readonly Dictionary<ushort, float> _times = new Dictionary<ushort, float>();
        private double _loadingAt, _overAt;
        private double? _firstAt, _settledAt;
        private readonly Rng _deals; // the same on every computer, so nobody has to send the offers
        private readonly IReadOnlyList<UpgradeDef> _pool;
        private double _ago;    // while catching up, how long ago what's being heard was said
        private bool _catching, _isOld; // and it's from a course that's over
        private double Clock => _now() - _ago;
        private bool _gone, _sentEnd, _sentNext, _reopened;

        public OnlineMatch(Room room, Message start, IReadOnlyList<SectionDef> library, Func<double> now)
        {
            _room = room;
            _now = now;
            Setup = start.Setup;
            Setup.Tidy(library);
            Seed = start.Seed;
            Courses = new MatchRun(Setup, library, new Rng(Seed)).Courses;
            Players = start.Seats.Select(s => new Entrant { Id = s.Id, Name = Room.CleanName(s.Name), Colour = s.Colour, Style = s.Style, IsYou = s.Id == room.Me }).ToList();
            _deals = new Rng(Seed ^ 0x9e3779b97f4a7c15);
            _pool = Setup.Upgrades(false);
            room.Heard += Hear;
        }

        /// <summary>Everyone, once they're listening for CourseStarts.</summary>
        public void Begin()
        {
            if (_room.IsHost) SendNext(0);
            if (_room.Past != null) CatchUp(_room.Past);
        }

        /// <summary>Goes through everything that has happened, each at the time it did. Only the course that's on now is loaded.</summary>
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
        }

        public void Dispose() => _room.Heard -= Hear;

        public void Loaded() => _room.Send(new Message { Type = Say.Ready, Race = (byte)Race });

        /// <summary>This computer's player crossed the line.</summary>
        public void FinishedHere(float seconds) => _room.Send(new Message { Type = Say.Done, Race = (byte)Race, Time = seconds });

        /// <summary>This computer's player wants one of the upgrades on offer. It's theirs once Picked says so.</summary>
        public void PickHere(int index) => _room.Send(new Message { Type = Say.Pick, Race = (byte)Race, Number = (ushort)index });

        public void Step()
        {
            double now = _now();
            if (Now == Phase.Results && !Picking) _settledAt ??= now;
            if (!_room.IsHost || Race < 0) return;
            switch (Now)
            {
                case Phase.Loading: CheckGo(now - _loadingAt >= LoadWait); break;
                case Phase.Racing:
                    if (!_sentEnd && (_firstAt is double at && now - at >= Overtime || Present.All(p => _times.ContainsKey(p.Id)))) SendEnd();
                    break;
                case Phase.Results:
                    if (_sentNext || now < NextAt) break;
                    // Out of time, so anyone still thinking gets one at random.
                    foreach (var p in Present.Where(p => p.Kit.CanChoose).ToList()) SendPicked(p, _host.Next(p.Kit.Offer.Count));
                    SendNext(Race + 1);
                    break;
                case Phase.Over:
                    if (_reopened) break;
                    _reopened = true;
                    _room.Reopen();
                    break;
            }
        }

        private readonly Random _host = new Random();

        private void SendPicked(Entrant who, int index) => _room.Send(new Message { Type = Say.Picked, Race = (byte)Race, You = who.Id, Number = (ushort)index });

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
            if (m.Type == Say.Return) { Return(m.You); return; }
            if (m.Type == Say.Next)
            {
                if (m.Race != Race + 1 || m.Race >= Courses.Count || Now == Phase.Racing) return;
                Race = m.Race;
                Now = Phase.Loading;
                _loadingAt = Clock;
                _firstAt = _settledAt = null;
                foreach (var p in Players) p.Kit.Close(); // whoever left without picking
                _gone = _sentEnd = _sentNext = false;
                _ready.Clear();
                _times.Clear();
                if (!_isOld) CourseStarts?.Invoke();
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
                    if (!_isOld) Goes?.Invoke(_catching ? _ago : _room.RoundTrip / 2);
                    break;
                case Say.Done when _room.IsHost && Now == Phase.Racing && !_sentEnd && !_times.ContainsKey(m.From) && Present.Any(p => p.Id == m.From):
                    _room.Send(new Message { Type = Say.Finish, Race = m.Race, You = m.From, Time = m.Time });
                    break;
                case Say.Finish when Now == Phase.Racing && !_times.ContainsKey(m.You) && Players.FirstOrDefault(p => p.Id == m.You) is Entrant who:
                    _times[m.You] = m.Time;
                    _firstAt ??= Clock;
                    if (!_catching) Finished?.Invoke(who, _times.Values.Count(t => t < m.Time) + 1);
                    break;
                case Say.Pick when _room.IsHost && Now == Phase.Results && !_sentNext && Present.FirstOrDefault(p => p.Id == m.From) is Entrant picker && picker.Kit.CanChoose && m.Number < picker.Kit.Offer.Count:
                    SendPicked(picker, m.Number);
                    break;
                case Say.Picked when Now == Phase.Results && Players.FirstOrDefault(p => p.Id == m.You) is Entrant picked && picked.Kit.Take(m.Number):
                    if (!_catching) Picked?.Invoke(picked);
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
            // Everyone is dealt to, even if they've left, so no computer gets out of step.
            if (Setup.HasUpgrades && !IsLast)
                foreach (var p in Players) p.Kit.Deal(_deals, p.LastPlace, Players.Count, _pool);
            _overAt = Clock;
            Now = IsLast ? Phase.Over : Phase.Results;
            if (!_isOld) RaceOver?.Invoke();
        }

        private void Leave(ushort id)
        {
            var who = Players.FirstOrDefault(p => p.Id == id);
            if (who == null || who.HasLeft) return;
            who.HasLeft = true;
            if (!_isOld) PlayerLeft?.Invoke(who);
        }

        private void Return(ushort id)
        {
            var who = Players.FirstOrDefault(p => p.Id == id);
            if (who == null || !who.HasLeft) return;
            who.HasLeft = false;
            _settledAt = null; // they may have something to pick
            if (!_isOld) PlayerBack?.Invoke(who);
        }
    }
}
