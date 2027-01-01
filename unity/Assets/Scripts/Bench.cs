#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using FootRace.Core;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Flat = System.Numerics.Vector2;
using Point = System.Numerics.Vector3;

namespace FootRace
{
    /// <summary>
    /// Measures how fast the game runs, by playing recorded runs of courses with the clock watched. Only in the editor and development builds.
    /// Start the built game with -bench and a folder. docs/HANDOVER.md says how the folder is made and what the results mean.
    /// </summary>
    public sealed class Bench : MonoBehaviour
    {
        private const float Settle = 1; // seconds left out of the averages, while the course appears

        private sealed class Part
        {
            public string Name, Course, Kind;
            public float Seconds;
            public Dictionary<string, float> Set = new Dictionary<string, float>();
        }

        private readonly List<Part> _parts = new List<Part>();
        private readonly Dictionary<string, ProfilerRecorder> _counts = new Dictionary<string, ProfilerRecorder>();
        private readonly Dictionary<string, List<double>> _seen = new Dictionary<string, List<double>>();
        private readonly List<(string Name, ProfilerRecorder Watch)> _every = new List<(string, ProfilerRecorder)>();
        private readonly List<(double Sum, double Most, int Frames)> _everySeen = new List<(double, double, int)>();
        private readonly List<(float At, float Took)> _slow = new List<(float, float)>();
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private readonly Stopwatch _clock = new Stopwatch();
        private Game _game;
        private string _folder;
        private bool _quits;
        private int _at = -1, _tick, _collected;
        private List<Orders> _orders;
        private double _began, _load, _firstLongest, _friendsTime;
        private Friends _friends;
        private int[] _tips;
        private string _picture; // the player's own settings, put back afterwards

        private static readonly string[] TipKeys = { "Wall Tips", "Box Tips" }; // the player's own count of the tips they've seen

        public bool IsOver { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void FromCommandLine()
        {
            var said = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(said, "-bench");
            if (i >= 0 && i + 1 < said.Length) Begin(said[i + 1], true);
        }

        public static Bench Begin(string folder, bool quits)
        {
            var made = new GameObject("Bench").AddComponent<Bench>();
            made._folder = folder;
            made._quits = quits;
            return made;
        }

        private void Start()
        {
            _game = FindAnyObjectByType<Game>();
            _picture = PlayerPrefs.GetString("Graphics", null);
            _tips = Array.ConvertAll(TipKeys, k => PlayerPrefs.GetInt(k, 0));
            Application.runInBackground = true;
            Picture.Unlimited = true;
            // Each line: name, course, seconds, kind (run, mess or friends), then settings like msaa=1.
            foreach (var line in File.ReadAllLines(Path.Combine(_folder, "plan.txt")))
            {
                var words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length < 4 || words[0].StartsWith("#")) continue;
                var part = new Part { Name = words[0], Course = words[1], Seconds = Number(words[2]), Kind = words[3] };
                foreach (var w in words.Skip(4)) part.Set[w.Split('=')[0]] = Number(w.Split('=')[1]);
                _parts.Add(part);
            }
            foreach (var name in new[] { "Draw Calls Count", "SetPass Calls Count", "Batches Count", "Triangles Count", "Vertices Count", "Shadow Casters Count", "Visible Skinned Meshes Count" }) Watch(ProfilerCategory.Render, name);
            foreach (var name in new[] { "GC Allocated In Frame", "GC Used Memory", "Total Used Memory", "System Used Memory", "Gfx Used Memory" }) Watch(ProfilerCategory.Memory, name);
            foreach (var name in new[] { "BehaviourUpdate", "LateBehaviourUpdate" }) Watch(ProfilerCategory.Scripts, name);
            Say($"machine {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {Screen.width}x{Screen.height} editor={Application.isEditor} unity={Application.unityVersion}");
            Next();
        }

        private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
        private void Watch(ProfilerCategory kind, string name) => _counts[name] = ProfilerRecorder.StartNew(kind, name);
        private void Say(string line) => File.AppendAllText(Path.Combine(_folder, "results.txt"), line + "\n");

        private void Next()
        {
            _friends?.Close();
            _friends = null;
            if (++_at >= _parts.Count)
            {
                IsOver = true;
                _game.Driver = null;
                Picture.Unlimited = false;
                for (int i = 0; i < _tips.Length; i++) PlayerPrefs.SetInt(TipKeys[i], _tips[i]);
                if (string.IsNullOrEmpty(_picture)) PlayerPrefs.DeleteKey("Graphics"); else PlayerPrefs.SetString("Graphics", _picture);
                Say("over");
                foreach (var watch in _counts.Values) watch.Dispose();
                if (_quits) Application.Quit();
                else Destroy(gameObject);
                return;
            }
            var part = _parts[_at];
            foreach (var set in part.Set) Change(set.Key, set.Value);
            _seen.Clear();
            _slow.Clear();
            _firstLongest = _friendsTime = 0;
            _tick = 0;
            string file = Path.Combine(_folder, part.Course + ".txt");
            _orders = part.Kind == "run" && File.Exists(file) ? File.ReadAllLines(file).Select(Order).ToList() : null;
            _game.Driver = Drive;
            GC.Collect();
            _clock.Restart();
            if (part.Kind == "friends") _friends = new Friends(_game, part.Course);
            else _game.PlayAgain(part.Course, 1);
            _load = _clock.Elapsed.TotalMilliseconds;
            _collected = GC.CollectionCount(0);
            _began = Time.realtimeSinceStartupAsDouble;
        }

        /// <summary>Sideways, forwards, jump, jump held.</summary>
        private static Orders Order(string line)
        {
            var w = line.Split(' ');
            return new Orders { Move = new Flat(Number(w[0]), Number(w[1])), Jump = w[2] == "1", JumpHeld = w[3] == "1", Slide = w[4] == "1" };
        }

        /// <summary>Plays instead of the player, once each tick.</summary>
        private Orders Drive()
        {
            int t = _tick++;
            var race = _game.Race;
            if (_parts[_at].Kind == "run") return _orders != null && t < _orders.Count ? _orders[t] : default;
            if (_friends != null) return new Orders { Move = new Flat(Mathf.Sin(t / 40f) * 0.6f, 0.4f), Jump = t % 90 == 0 };
            // Everything at once: knocks, smoke, and whatever flashes by.
            Point feet = race.You.Position, ahead = feet + new Point(Mathf.Sin(t) * 3, 0.5f, 6);
            if (t % 20 == 0) race.Show.Puff(ahead, "#b48cff");
            if (t % 30 == 5) race.Show.Dust(ahead);
            if (t % 40 == 10) race.Show.Tracer(feet, ahead, false);
            if (t % 60 == 15) race.Show.Beam(feet + Point.UnitY, ahead);
            if (t % 90 == 25) race.Show.Ring(ahead);
            if (t % 150 == 0) race.You.Effects.Boost();
            if (t % 180 == 30) race.Pickups.Clouds.Add(new SmokeCloud { Position = ahead + Point.UnitZ * 14, MadeAt = race.Run.Time });
            if (t % 240 == 100) race.You.Hurt(0.1f, new Point(3, 7, -5));
            foreach (var d in race.Dummies)
                if (t % 240 == 160) d.Take(new ShoveHit { TargetId = d.Body.PlayerId, Knockback = new Point(2, 6, 4), Damage = 1 });
            return new Orders { Move = new Flat(Mathf.Sin(t / 50f), Mathf.Cos(t / 50f) * 0.6f), Jump = t % 100 == 60 };
        }

        private void Update()
        {
            if (IsOver) return;
            if (_friends != null)
            {
                _clock.Restart();
                _friends.Step();
                _friendsTime = _clock.Elapsed.TotalMilliseconds;
                if (!_friends.IsRacing) { _began = Time.realtimeSinceStartupAsDouble; return; }
            }
            float at = (float)(Time.realtimeSinceStartupAsDouble - _began), took = Time.unscaledDeltaTime * 1000;
            if (at < Settle && at > 0.001f && took > 35) _slow.Add((at, took));
            if (at < Settle) { _firstLongest = Math.Max(_firstLongest, at <= 0.001f ? 0 : took); return; }
            if (_every.Count == 0 && _parts[_at].Set.TryGetValue("all", out float all) && all > 0) WatchEverything();
            Add("frame", took);
            if (_friends != null) Add("friends", _friendsTime);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timing) > 0)
            {
                Add("main", _timing[0].cpuMainThreadFrameTime);
                Add("wait", _timing[0].cpuMainThreadPresentWaitTime);
                Add("render", _timing[0].cpuRenderThreadFrameTime);
                if (_timing[0].gpuFrameTime > 0) Add("gpu", _timing[0].gpuFrameTime);
            }
            foreach (var c in _counts)
                if (c.Value.Valid) Add(c.Key, c.Value.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds ? c.Value.LastValue / 1e6 : c.Value.LastValue);
            for (int i = 0; i < _every.Count; i++)
            {
                double v = _every[i].Watch.LastValue / 1e6;
                var (sum, most, frames) = _everySeen[i];
                _everySeen[i] = (sum + v, Math.Max(most, v), frames + 1);
            }
            if (took > 25) _slow.Add((at, took));
            if (at < _parts[_at].Seconds) return;
            Tell(_parts[_at]);
            Next();
        }

        private void Add(string name, double value)
        {
            if (!_seen.TryGetValue(name, out var list)) _seen[name] = list = new List<double>(8192);
            list.Add(value);
        }

        private void Tell(Part part)
        {
            var said = new StringBuilder(part.Name).Append(" course=").Append(part.Course);
            void Put(string name, double value) => said.Append(' ').Append(name.Replace(" ", "")).Append('=').Append(value.ToString("0.###", CultureInfo.InvariantCulture));
            var frames = _seen["frame"].OrderByDescending(f => f).ToList();
            Put("frames", frames.Count);
            Put("fps", 1000 / frames.Average());
            Put("low1", 1000 / frames.Take(Math.Max(1, frames.Count / 100)).Average());
            Put("p50", frames[frames.Count / 2]);
            Put("p99", frames[frames.Count / 100]);
            Put("longest", frames[0]);
            Put("over17", 100.0 * frames.Count(f => f > 16.9) / frames.Count);
            Put("start", _firstLongest);
            Put("load", _load);
            Put("gcs", GC.CollectionCount(0) - _collected);
            Put("z", _game.Race.You.Z);
            foreach (var s in _seen.Where(s => s.Key != "frame")) Put(s.Key, s.Value.Average());
            Say(said.ToString());
            if (_slow.Count > 0) Say("  slow " + string.Join(" ", _slow.OrderByDescending(s => s.Took).Take(8).Select(s => FormattableString.Invariant($"{s.At:0.0}s:{s.Took:0}ms"))));
            if (_every.Count == 0) return;
            foreach (var (name, i) in _every.Select((e, i) => (e.Name, i)).OrderByDescending(e => _everySeen[e.i].Sum).Take(90))
                Say(FormattableString.Invariant($"    {_everySeen[i].Sum / _everySeen[i].Frames,8:0.000} ms, most {_everySeen[i].Most,8:0.00}  {name}"));
            foreach (var e in _every) e.Watch.Dispose();
            _every.Clear();
            _everySeen.Clear();
        }

        /// <summary>Times everything Unity can time. That's slow itself, so the frame rate means nothing meanwhile.</summary>
        private void WatchEverything()
        {
            var all = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(all);
            foreach (var h in all)
            {
                var about = ProfilerRecorderHandle.GetDescription(h);
                if (about.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                _every.Add((about.Category + "/" + about.Name, new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame)));
                _everySeen.Add((0, 0, 0));
            }
            foreach (var e in _every) e.Watch.Start();
        }

        /// <summary>One drawing setting, to see what it costs. Only for the built game: in the editor these would stay changed.</summary>
        private void Change(string what, float to)
        {
            if (what == "all") return;
            if (what == "limits") { Picture.Unlimited = to <= 0; return; } // vsync and frame limits, as the player has them
            if (what == "preset") { Picture.Change(p => p.Use(new[] { Preset.Low, Preset.Medium, Preset.High, Preset.Ultra }[(int)to])); return; }
            if (Application.isEditor) return;
            var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            switch (what)
            {
                case "msaa": urp.msaaSampleCount = (int)to; break;
                case "scale": urp.renderScale = to; break;
                case "shadow": urp.shadowDistance = to; break;
                case "cascades": urp.shadowCascadeCount = (int)to; break;
                case "shadowmap": urp.mainLightShadowmapResolution = (int)to; break;
                case "hdr": urp.supportsHDR = to > 0; break;
                case "opaque": urp.supportsCameraOpaqueTexture = to > 0; break;
                case "depth": urp.supportsCameraDepthTexture = to > 0; break;
                case "post": _game.Camera.GetUniversalAdditionalCameraData().renderPostProcessing = to > 0; break;
                case "hud": _game.Hud.GetComponent<Canvas>().enabled = to > 0; break;
                case "ssao": case "outline":
                    foreach (var f in Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>())
                        if (f.GetType().Name.StartsWith(what == "ssao" ? "ScreenSpaceAmbient" : "Outline")) f.SetActive(to > 0);
                    break;
                default: Say("what's " + what + "?"); break;
            }
        }

        /// <summary>Seven friends in the same room, all on this computer with nothing in between.</summary>
        private sealed class Friends
        {
            private sealed class Friend
            {
                public Room Room;
                public OnlineMatch Match;
                public OnlineRace Net;
                public Race Race;
                public double Began = -1;
                public long Ran;
            }

            private readonly Game _game;
            private readonly List<Friend> _all = new List<Friend>();
            private readonly double _since;
            private readonly List<string> _courses;
            private bool _begun;
            /// <summary>Which of them stands still and holds the use button down.</summary>
            public int Holds = -1;

            public Friends(Game game, string course)
            {
                _game = game;
                _since = Now;
                var hub = new Wire(null);
                game.PlayOver(hub);
                _courses = game.Setup.Courses;
                game.Setup.Courses = new List<string> { course };
                var room = game.Online.Room;
                string build = (string)typeof(Room).GetField("_build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(room);
                room.Host("Player");
                room.Step();
                for (int i = 0; i < 7; i++)
                {
                    var f = new Friend();
                    f.Room = new Room(new Wire(hub), () => Now, () => game.Setup, build, new System.Random(i).Next);
                    f.Room.Started += start =>
                    {
                        f.Match = new OnlineMatch(f.Room, start, game.Courses, () => Now);
                        f.Match.CourseStarts += () =>
                        {
                            f.Net = new OnlineRace(f.Room, f.Match);
                            f.Race = new Race(CourseBuilder.Build(1, 1, 1, new[] { f.Match.Course }), f.Match.StatsOf(f.Match.You), new Show(), 5, f.Match.Setup.Rules(), f.Net);
                            f.Match.Loaded();
                        };
                        f.Match.Goes += late => f.Began = Now - late;
                        f.Match.Begin();
                    };
                    _all.Add(f);
                    f.Room.Join(room.Code, "Player");
                }
            }

            private static double Now => Time.realtimeSinceStartupAsDouble;
            public bool IsRacing => _begun && _game.Online.IsOn && _game.Race.StartsIn <= 0 && _all.All(f => f.Began >= 0);

            public void Step()
            {
                if (!_begun && Now - _since > 1 && _game.Online.Room.Players.Count == 8) { _begun = true; _game.Online.Room.Begin(); }
                for (int i = 0; i < _all.Count; i++)
                {
                    var f = _all[i];
                    f.Room.Step();
                    f.Match?.Step();
                    if (f.Began < 0) continue;
                    long due = (long)((Now - f.Began) / CourseRun.Tick);
                    for (; f.Ran < due; f.Ran++) f.Race.Step(i == Holds ? new Orders { UseHeld = true } : new Orders { Move = new Flat(Mathf.Sin(f.Ran / 40f + i) * 0.6f, 0.4f), Jump = f.Ran % 90 == i * 7 });
                    f.Net.Flush(f.Race.You.Velocity.Length() > 1 ? "Run" : "Idle");
                    f.Room.Flush();
                }
            }

            public void Close()
            {
                foreach (var f in _all) { f.Net?.Dispose(); f.Match?.Dispose(); f.Room.Leave(); }
                _game.Online.Room.Leave();
                _game.Setup.Courses = _courses;
                _game.PlayOver(null);
            }
        }

        private sealed class Wire : IWire
        {
            public event Action Opened;
            public event Action<WireProblem> Failed;
            public event Action<int> Came, Went;
            public event Action<int, byte[]> Got;

            private readonly Wire _host;
            private readonly List<Wire> _joined = new List<Wire>(); // the host's, numbered from 1
            private readonly Queue<Action> _due = new Queue<Action>();
            private int _number;

            public Wire(Wire host) => _host = host;

            public void Host(string room) => _due.Enqueue(() => Opened?.Invoke());

            public void Join(string room)
            {
                _host._joined.Add(this);
                _number = _host._joined.Count;
                _host._due.Enqueue(() => _host.Came?.Invoke(_number));
                _due.Enqueue(() => Opened?.Invoke());
            }

            public void Send(int to, byte[] bytes, bool canBeLost)
            {
                var copy = (byte[])bytes.Clone(); // whoever sent it may use it again
                if (_host != null) _host._due.Enqueue(() => _host.Got?.Invoke(_number, copy));
                else
                {
                    var them = _joined[to - 1];
                    them._due.Enqueue(() => them.Got?.Invoke(0, copy));
                }
            }

            public void Kick(int peer) => Went?.Invoke(peer);
            public void Flush() { }
            public void Close() => Failed = null;

            public void Step()
            {
                for (int n = _due.Count; n > 0 && _due.Count > 0; n--) _due.Dequeue()();
            }
        }
    }
}
#endif
