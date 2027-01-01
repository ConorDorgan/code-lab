using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using FootRace.Core;

namespace FootRace.Online.Tests
{
    /// <summary>One player's whole game, without the pictures: the room, the match and the race on their own computer.</summary>
    public sealed class Friend
    {
        public static readonly IReadOnlyList<SectionDef> Library = SectionText.Parse(File.ReadAllText(Find("core/Runtime/Resources/sections.txt")) + "\n" + File.ReadAllText(Find("race-tests/practice.txt")));

        public readonly PretendNet.Wire Wire;
        public readonly Room Room;
        public readonly MatchSetup Setup;
        public readonly Loud Show = new Loud();
        public OnlineMatch Match;
        public OnlineRace Net;
        public Race Race;
        /// <summary>What this player presses each tick.</summary>
        public Func<Friend, Orders> Plays = f => default;
        /// <summary>Which upgrade this player takes. Null to never choose.</summary>
        public Func<Friend, int?> Picks = f => 0;
        public List<UpgradeDef> Extra = new List<UpgradeDef>();
        public readonly List<string> Said = new List<string>();
        public int Races, Goes;
        /// <summary>Its computer is busy, so nothing runs.</summary>
        public bool Asleep;

        private readonly PretendNet _net;
        private double _goneAt;
        private long _ran;
        private bool _finished;

        public sealed class Loud : Show
        {
            public readonly List<string> Heard = new List<string>();
            public override void Sound(string name) => Heard.Add(name);
            public override void Note(string title, string text = "") => Heard.Add("note: " + title);
            public override void Hurt(float amount, bool gone) => Heard.Add("hurt");
            public override void Tracer(System.Numerics.Vector3 a, System.Numerics.Vector3 b, bool yours = true) => Heard.Add(yours ? "tracer" : "their tracer");
        }

        public Friend(PretendNet net, string build = "test")
        {
            _net = net;
            Wire = net.NewWire();
            Setup = new MatchSetup { Courses = { "practice" } };
            Setup[MatchSetup.Dials.First(d => d.Id == "dogs")] = 0;
            Room = new Room(Wire, () => net.Now, () => Setup, build, new Random(GetHashCode()).Next);
            Room.Started += start =>
            {
                Net?.Dispose();
                Match?.Dispose();
                Match = new OnlineMatch(Room, start, Library, () => net.Now);
                Match.CourseStarts += Load;
                Match.Goes += late => { Goes++; _goneAt = net.Now - late; };
                Match.Finished += (who, place) => Said.Add($"{who.Id} finished {place}");
                Match.RaceOver += () => { Said.Add("over"); Net.Dispose(); Net = null; };
                Match.Progress = id => (Racer(id)?.Position.Z ?? 0) / 1000;
                Match.PlayerLeft += who => Said.Add($"{who.Id} left");
                Match.PlayerBack += who => Said.Add($"{who.Id} is back");
                bool isBack = Room.Past != null;
                Match.Begin();
                if (!isBack || Match.Now != OnlineMatch.Phase.Racing) return;
                // As in Online.CameBack.
                _ran = (long)((net.Now - _goneAt) / CourseRun.Tick);
                _finished = Match.TimeOf(Match.You) != null;
                Race.Rejoin(_ran * CourseRun.Tick, start.Race == Match.Race ? start.P : (System.Numerics.Vector3?)null, Match.TimeOf(Match.You));
            };
        }

        public Racer Racer(ushort id) => id == Room.Me ? Race.You : (Racer)Race.Ghosts.Find(g => g.Id == id);
        public Ghost Ghost(Friend of) => Race.Ghosts.Find(g => g.Id == of.Room.Me);

        private void Load()
        {
            Races++;
            Net = new OnlineRace(Room, Match);
            Race = new Race(CourseBuilder.Build(Net.Seed, 1, 1, new[] { Match.Course }), Match.Setup.Stats(Match.You.Kit.Has.Concat(Extra)), Show, Match.Seed + Room.Me, Match.Setup.Rules(), Net);
            _ran = 0;
            _finished = false;
            Match.Loaded();
        }

        public void Frame()
        {
            if (Asleep) return;
            Play();
            Room.Flush();
        }

        private void Play()
        {
            Room.Step();
            Match?.Step();
            if (Match != null && Match.Now == OnlineMatch.Phase.Results && Match.You.Kit.CanChoose && Picks(this) is int pick) Match.PickHere(pick);
            if (Match == null || Net == null || Match.Now != OnlineMatch.Phase.Racing) return;
            long due = (long)((_net.Now - _goneAt) / CourseRun.Tick);
            for (; _ran < due; _ran++) Race.Step(Plays(this));
            Race.Aim.Follow(Race.You.Position, 1 / 60f, true);
            Net.Flush("Run");
            if (!Race.You.Done || _finished) return;
            _finished = true;
            Match.FinishedHere(Race.Clock);
        }

        private static string Find(string file, [CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here), "..", file);
    }

    /// <summary>A room of friends sharing one pretend network.</summary>
    public sealed class Party
    {
        public readonly PretendNet Net = new PretendNet();
        public readonly List<Friend> Friends = new List<Friend>();
        public Friend Host => Friends[0];

        public Party(int players, Action<PretendNet> net = null)
        {
            net?.Invoke(Net);
            for (int i = 0; i < players; i++) Friends.Add(new Friend(Net));
            Host.Room.Host("Player");
            Run(0.5);
            foreach (var f in Friends.Skip(1)) f.Room.Join(Host.Room.Code, "Player");
            Run(1);
            Until(() => Friends.All(f => f.Room.Players.Count == players), 30); // on a bad connection
        }

        public void Run(double seconds) => Until(() => false, seconds);

        public bool Until(Func<bool> done, double most)
        {
            for (double end = Net.Now + most; Net.Now < end;)
            {
                if (done()) return true;
                Net.Now += 1 / 60.0;
                foreach (var f in Friends) f.Frame();
            }
            return done();
        }

        public Party Begin(params string[] courses)
        {
            if (courses.Length > 0) { Host.Setup.Courses.Clear(); Host.Setup.Courses.AddRange(courses); }
            Host.Room.Begin();
            Until(() => Friends.All(f => f.Goes > 0), 30);
            return this;
        }

        /// <summary>Until the countdown is over and everyone's settled.</summary>
        public Party Racing()
        {
            Until(() => Friends.All(f => f.Race.StartsIn <= 0), 10);
            Run(2.5); // nobody is safe from the start any more
            return this;
        }
    }
}
