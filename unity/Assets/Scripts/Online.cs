using System;
using System.Linq;
using System.Text;
using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Racing friends: keeps the room going, and has Game load and run each course when the match says so. The race never waits for one player,
    /// so it runs by the clock and goes on behind the pause menu.
    /// </summary>
    public sealed class Online
    {
        private const float Tick = (float)CourseRun.Tick;
        private const int MostTicks = 30; // in a frame, to catch up after a stutter
        private const float RoomAfter = 10, RoomAfterRounds = 15;

        public readonly Room Room;
        public OnlineMatch Match { get; private set; }
        /// <summary>Set instead of Match while they're in the arenas.</summary>
        public OnlineArena Arena { get; private set; }
        /// <summary>A course with friends is loaded, whether or not it has started.</summary>
        public bool IsOn => Match != null;

        private readonly Game _game;
        private readonly bool _isReal;
        private bool _prepared;
        private OnlineRace _race;
        private double _started = -1, _roomAt = -1;
        private long _ran;
        private bool _sentDone;
        private int _count;

        private static double Now => Time.realtimeSinceStartupAsDouble;

        public Online(Game game, string sections, IWire wire = null)
        {
            _game = game;
            _isReal = wire == null;
            Room = new Room(wire ?? new PurrWire(), () => Now, () => game.Setup, Build(sections), null, () => game.Menus.ArenaForFriends) { Style = Comfort.Style, Loadout = ArenaPrefs.Loadout };
            if (_isReal) Room.Key = Comfort.RoomKey; // so even closing the game doesn't lose their place
            Room.Started += start => { if (start.Arena != null) BeginArena(start); else Begin(start); };
            Room.Changed += () =>
            {
                if (Room.Status == LobbyStatus.Failed || Room.Status == LobbyStatus.Offline || Room.Status == LobbyStatus.Rejoining) Stop();
                if (!_isReal || Room.IsHost) return;
                // Only a match they dropped out of is worth offering again.
                if (Room.Status == LobbyStatus.Racing) Comfort.LastRoom = Room.Code;
                else if (Room.Status == LobbyStatus.Waiting) Comfort.LastRoom = "";
            };
        }

        /// <summary>Friends need the same game, courses, guns and arenas. Raise the version in the player settings whenever the rules change.</summary>
        private static string Build(string sections)
        {
            var all = new StringBuilder(sections.Replace("\r", ""));
            foreach (var g in GunCatalog.Everything) all.Append(FormattableString.Invariant($"{g.Id} {g.Damage} {g.Pellets} {g.Rate} {g.Magazine} {g.Speed}\n"));
            foreach (var p in ArenaPowers.All) all.Append($"{p.Id} {p.Description} {p.Rarity}\n");
            foreach (var m in ArenaMaps.All)
            {
                all.Append(m.Id);
                foreach (var b in m.Build().Blocks) all.Append(FormattableString.Invariant($" {b.X:0.##} {b.Y:0.##} {b.Z:0.##} {b.Width:0.##} {b.Length:0.##}"));
            }
            uint hash = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(all.ToString())) hash = (hash ^ b) * 16777619;
            return $"{Application.version}-{hash:x8}";
        }

        private void Begin(Message start)
        {
            Clear();
            var match = Match = new OnlineMatch(Room, start, _game.Courses, () => Now);
            match.CourseStarts += Load;
            match.Goes += late => { _started = Now - late; };
            match.Finished += (who, place) =>
            {
                if (_sentDone) _game.ShowResults(match);
                else _game.Hud.Note($"{who.Name} finished", $"{Place(place)} place");
            };
            match.PlayerLeft += who =>
            {
                if (match.Now == OnlineMatch.Phase.Racing && _sentDone) _game.ShowResults(match);
                else _game.Hud.Note($"{who.Name} left", "");
            };
            match.PlayerBack += who =>
            {
                if (match.Now == OnlineMatch.Phase.Racing && _sentDone) _game.ShowResults(match);
                else _game.Hud.Note($"{who.Name} is back", "");
            };
            match.Picked += who => _game.Menus.Picked();
            match.RaceOver += Over;
            match.Progress = id => Share(id == Room.Me ? _game.Race.You.Position.Z : _game.Race.Ghosts.Find(g => g.Id == id)?.Position.Z ?? 0);
            bool isBack = Room.Past != null;
            match.Begin();
            if (isBack) CameBack(start);
        }

        /// <summary>They dropped out and are in the middle of the match again. The race has gone on without them.</summary>
        private void CameBack(Message start)
        {
            if (Match.Now != OnlineMatch.Phase.Racing || _race == null) return;
            _ran = Math.Max(0, (long)((Now - _started) / Tick));
            var finished = Match.TimeOf(Match.You);
            _game.Race.Rejoin(_ran * CourseRun.Tick, start.Race == Match.Race ? start.P : (System.Numerics.Vector3?)null, finished);
            _count = 0;
            if (finished != null)
            {
                _sentDone = true;
                _game.ShowResults(Match);
            }
            else _game.Hud.Note("You’re back in", "From your last checkpoint");
        }

        private void BeginArena(Message start)
        {
            Clear();
            var match = Arena = new OnlineArena(Room, start, () => Now);
            match.RoundStarts += () => _game.PlayArenaOnline(match);
            match.PlayerLeft += who => _game.Arena.Hud.Tell($"{who.Name} left", "A bot is playing for them");
            match.PlayerBack += who => _game.Arena.Hud.Tell($"{who.Name} is back", "");
            match.VoteOpens += () => _game.Arena.OpenVote();
            match.Chose += () => _game.Arena.Chose();
            match.RoundOver += () => { if (match.Now == OnlineArena.Phase.Over) _roomAt = Now + RoomAfterRounds; };
            match.Begin();
        }

        private float Share(float z)
        {
            var blocks = _game.Race.Run.Blocks;
            double from = blocks[0].Z, to = blocks[blocks.Count - 1].Z;
            return Mathf.Clamp01((float)((z - from) / Math.Max(1, to - from)));
        }

        public static string Place(int n) => n + (n == 1 ? "st" : n == 2 ? "nd" : n == 3 ? "rd" : "th");

        private void Load()
        {
            _race?.Dispose();
            _race = new OnlineRace(Room, Match);
            _started = _roomAt = -1;
            _ran = 0;
            _count = 0;
            _sentDone = false;
            _game.PlayOnline(Match, _race, Match.Seed + (ulong)Match.Race * 8 + Room.Me);
            _game.Hud.Note("Waiting for everyone", "");
            Match.Loaded();
        }

        private void Over()
        {
            _race?.Dispose();
            _race = null;
            _started = -1;
            if (Match.TimeOf(Match.You) is float mine && !_game.Race.You.Done) _game.Race.Rejoin(0, null, mine); // they finished before they dropped out
            if (Match.Now == OnlineMatch.Phase.Over) _roomAt = Now + RoomAfter;
            _game.ShowResults(Match);
        }

        /// <summary>Back to racing alone. Nothing happens if there was no match.</summary>
        private void Stop()
        {
            if (!IsOn && Arena == null) return;
            Clear();
            _game.OnlineOver();
        }

        private void Clear()
        {
            _race?.Dispose();
            Match?.Dispose();
            Arena?.Dispose();
            _race = null;
            Match = null;
            Arena = null;
            _started = _roomAt = -1;
        }

        /// <summary>Every frame, whether or not anyone is racing.</summary>
        public void Step()
        {
            if (_isReal && !_prepared && _game.Menus.FriendsScreen.activeInHierarchy)
            {
                _prepared = true;
                PurrWire.Prepare();
            }
            Room.Step();
            Match?.Step();
            Arena?.Step();
            if (_roomAt >= 0 && Now >= _roomAt) ToRoom();
        }

        /// <summary>The end of every frame.</summary>
        public void Flush() => Room.Flush();

        /// <summary>Once the match is over, before it happens by itself.</summary>
        public void ToRoom()
        {
            if (Arena != null ? Arena.Now != OnlineArena.Phase.Over : !IsOn || Match.Now != OnlineMatch.Phase.Over) return;
            Clear();
            _game.BackToRoom();
        }

        /// <summary>What happens next, for someone who has finished.</summary>
        public string Waiting => Match.Now == OnlineMatch.Phase.Results ? Match.You.Kit.CanChoose ? $"{Mathf.CeilToInt((float)Match.NextIn)} seconds to pick" : Match.Picking ? "Waiting for the others to pick" : $"Next course in {Mathf.CeilToInt((float)Match.NextIn)}" :
            Match.Now == OnlineMatch.Phase.Racing && Match.TimeLeft is double left ? $"{Mathf.CeilToInt((float)left)} seconds left for the others" : "";

        /// <summary>Runs the ticks that are due and says where this player is. Returns how far it is to the next tick, 0 to 1.</summary>
        public float Run(Func<Orders> orders)
        {
            if (_race == null || _started < 0) return 1;
            double due = (Now - _started) / Tick;
            for (int n = 0; n < MostTicks && _ran + 1 <= due; n++, _ran++) _game.Step(orders());
            _race.Flush(_game.Runner.Playing);
            Count();
            if (_game.Race.You.Done && !_sentDone)
            {
                _sentDone = true;
                Match.FinishedHere(_game.Race.Clock);
                _game.ShowResults(Match);
            }
            return Mathf.Clamp01((float)(due - _ran));
        }

        /// <summary>3, 2, 1, Go! Then the last seconds, once someone has finished.</summary>
        private void Count()
        {
            int n = Mathf.CeilToInt((float)_game.Race.StartsIn);
            if (n > 0)
            {
                if (n == _count) return;
                _count = n;
                _game.Hud.Call(n.ToString());
                _game.Sounds.Play("countdown");
            }
            else if (_count > 0)
            {
                _count = 0;
                _game.Hud.Call("Go!");
                _game.Sounds.Play("go");
            }
            else if (Match.TimeLeft is double left && !_sentDone && left <= 10 && Mathf.CeilToInt((float)left) != -_count)
            {
                _count = -Mathf.CeilToInt((float)left);
                if (_count == 0) return;
                _game.Hud.Call((-_count).ToString());
                _game.Sounds.Play("countdown");
            }
        }
    }
}
