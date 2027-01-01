using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using FootRace.Core;

namespace FootRace.Tests
{
    /// <summary>How good a Scout is. The perfect one shows a course can be finished; the others are for how hard it is.</summary>
    public sealed class Skill
    {
        public int Ideas = 72;            // how many ways of going on it weighs up
        public int Every = 12;            // ticks between thinking again: whole parts of a plan, or it'd keep starting the same one over
        public double Late, Aim, Blind;   // seconds its presses are out by, radians its steering is, and how often it misses that something's about to hurt
        public static readonly Skill Perfect = new Skill();
        public static readonly Skill Good = new Skill { Ideas = 26, Every = 12, Late = 0.05, Aim = 0.10, Blind = 0.10 };
        public static readonly Skill Decent = new Skill { Ideas = 18, Every = 24, Late = 0.09, Aim = 0.18, Blind = 0.3 };
    }

    /// <summary>
    /// A player who looks ahead. A few times a second it tries out a handful of ways of carrying on, in a copy of the race that runs by the very same rules,
    /// and does whichever ends best. So it can get past anything that can be got past, without being told how.
    /// </summary>
    public sealed class Scout
    {
        private const int Parts = 8, PartTicks = 12, Landing = 45;

        private struct Part { public float Turn, Push; public bool Jump, Slide, Led; public int At; } // Led: Turn is from whichever way the next stop is by then

        public readonly Race Race;
        public readonly List<(string Where, double At, double From)> Falls = new List<(string, double, double)>();
        private readonly Skill _skill;
        private readonly Random _luck;
        private readonly CourseRun _run;     // the copy
        private readonly RunnerBody _body;
        private readonly Block[] _blocks;
        private readonly Copy _copy;
        private readonly List<SectionValidator.Stop> _route;
        private Part[] _plan = new Part[Parts];
        private int _into;
        private float _off;
        private int _late;

        public Scout(SectionDef section, CharacterStats stats, Skill skill, int seed = 1, RaceRules rules = null)
        {
            _skill = skill;
            _luck = new Random(seed);
            var course = CourseBuilder.Build((ulong)seed, 1, 1, new[] { section });
            Race = new Race(course, stats, new Show(), (ulong)seed, rules ?? new RaceRules { Boxes = false, Dummies = false });
            _run = new CourseRun(course, Race.Run.Lava);
            _body = new RunnerBody(_run, stats, new Show());
            _blocks = _run.Blocks.ToArray();
            _copy = new Copy(Race.Run.Blocks.ToArray(), _blocks);
            _route = SectionValidator.Route(section);
        }

        public bool Run(double limit, Action<Orders> each = null, double patience = double.PositiveInfinity)
        {
            double furthest = 0, since = 0;
            for (int i = 0; i < limit * 60 && !Race.You.Done; i++)
            {
                if (Race.You.Checkpoint.Z > furthest) (furthest, since) = (Race.You.Checkpoint.Z, Race.Run.Time);
                if (Race.Run.Time - since > patience) { Stuck = $"{Race.You.Position.X:0.0} {Race.You.Position.Y:0.0} {Race.You.Position.Z:0.0} {Race.You.Motor.State} on {Name(Race.You.Standing)} phase {Race.You.Standing?.Phase} y {Race.You.Standing?.Y:0.0}, best {_worth:0}, next {Next()}"; break; }
                if (Race.You.IsDown) { Race.Step(default); each?.Invoke(default); _into = 1000; continue; }
                if (_into >= (_walls ? PartTicks : _skill.Every)) Think();
                var orders = Orders(_plan, _into++, _off, _late, Race.You, Race.Run.Blocks);
                float z = Race.You.Position.Z;
                var on = Race.You.Standing;
                Race.Step(orders);
                each?.Invoke(orders);
                if (on != null) _last = on;
                if (Race.You.IsDown) Falls.Add(($"{Name(_last)} at {z:0}", Race.Run.Time, Race.You.Checkpoint.Z));
            }
            return Race.You.Done;
        }

        private Block _last;
        /// <summary>Where it gave up, and what it was after.</summary>
        public string Stuck = "";
        private double _worth;
        private string Next() { foreach (var s in _route) if (s.Z1 > Race.You.Position.Z + 1.5) return $"piece {s.Piece} wall {s.IsWall} x {s.X0:0.0}..{s.X1:0.0} y {s.Y:0.0} z {s.Z0:0.0}..{s.Z1:0.0}"; return "none"; }
        private double _furthest, _since;
        private int _lives;
        private bool _walls;
        private static string Name(Block b) => b == null ? "?" : b.Is != null ? b.Is.Kind.ToString() : b.Dangers.Count > 0 ? string.Join("+", b.Dangers.Select(d => d.Kind).Distinct()) : b.Kind.ToString();

        private Orders Orders(Part[] plan, int tick, float off, int late, RunnerBody body, IReadOnlyList<Block> blocks)
        {
            int at = Math.Min(Parts * PartTicks - 1, tick);
            var part = plan[at / PartTicks];
            int press = Math.Max(0, tick - late);
            var pressed = plan[Math.Min(Parts - 1, press / PartTicks)];
            float turn = part.Turn + off + (part.Led ? Towards(body, blocks) : 0);
            return new Orders
            {
                Move = new Vector2((float)Math.Sin(turn), (float)Math.Cos(turn)) * part.Push,
                Jump = press < Parts * PartTicks && pressed.Jump && press % PartTicks == pressed.At, JumpHeld = true, Slide = part.Slide
            };
        }

        private double Normal() => Math.Sqrt(-2 * Math.Log(1 - _luck.NextDouble())) * Math.Cos(2 * Math.PI * _luck.NextDouble());

        private void Think()
        {
            var you = Race.You;
            bool blind = _luck.NextDouble() < _skill.Blind;
            // Only what's near matters, which makes it many times quicker.
            _run.Blocks.Clear();
            foreach (var b in _blocks) if (b.Z + b.Length / 2 > you.Z - 12 && b.Z - b.Length / 2 < you.Z + 34) _run.Blocks.Add(b);
            float towards = Towards(you, Race.Run.Blocks);
            // Running along walls is second nature to people, and only looks hard to something that goes by trying things out.
            bool walls = _run.Blocks.Any(b => b.Kind == PlatformKind.Wall && b.Z - b.Length / 2 < you.Z + 6);
            if (_walls = walls) blind = false;
            // What's left of the last plan, moved up to now.
            var old = new Part[Parts];
            int gone = Math.Min(Parts, _into / PartTicks);
            for (int i = 0; i < Parts; i++) old[i] = i + gone < Parts ? _plan[i + gone] : new Part { Turn = towards, Push = 1 };
            Part[] best = null;
            double most = double.NegativeInfinity;
            // Anyone who's been in one place for a while looks harder.
            if (you.Position.Z > _furthest + 2 || Race.You.Respawns != _lives) (_furthest, _since, _lives) = (you.Position.Z, Race.Run.Time, Race.You.Respawns);
            int ideas = _skill.Ideas * (Race.Run.Time - _since > 4 ? 4 : walls ? 3 : 1);
            for (int n = 0; n < ideas; n++)
            {
                var idea = n == 0 ? old : Idea(n, old, towards);
                double worth = Try(idea, blind) + (n == 0 ? 6 : 0); // sticking to a plan, or it'd keep putting off the jump
                if (worth <= most) continue;
                most = worth;
                best = idea;
            }
            _plan = best;
            _worth = most;
            _into = 0;
            _off = (float)(Normal() * _skill.Aim * (walls ? 0.3 : 1));
            _late = (int)Math.Round(Math.Abs(Normal()) * _skill.Late * (walls ? 20 : 60));
        }

        /// <summary>Which way the next stop on the way is.</summary>
        private float Towards(RunnerBody you, IReadOnlyList<Block> blocks)
        {
            if (you.Motor.State == RunnerState.WallRunning) return 0;
            var at = you.Position;
            double ahead = you.Standing != null ? 1.5 : 0.5;
            for (int i = 0; i < _route.Count; i++)
            {
                var s = _route[i];
                if (s.Z1 < at.Z + ahead) continue;
                var b = Whole(blocks[s.Piece + 1], at.X, blocks);
                double x = s.IsWall ? s.X0 + s.Side * 0.3 : Math.Clamp(at.X, b.X - b.Width / 2 + 1, b.X + b.Width / 2 - 1), z = Math.Max(at.Z + 3, Math.Min(s.Z1, s.Z0 + 2));
                if (s.IsWall && you.Standing != null && Math.Abs(x - at.X) > 1) z = at.Z + Math.Clamp(s.Z0 - 2 - at.Z, -1, 3); // along the edge first

                return (float)Math.Atan2(x - at.X, z - at.Z);
            }
            return 0;
        }

        /// <summary>Glass: the nearest pane in that row that hasn't been broken.</summary>
        private static Block Whole(Block b, double x, IReadOnlyList<Block> blocks)
        {
            if (b.Isnt(TrapKind.Glass)) return b;
            Block best = b;
            double near = double.MaxValue;
            for (int i = Math.Max(0, b.Phase - 3); i < Math.Min(blocks.Count, b.Phase + 4); i++)
            {
                var o = blocks[i];
                if (o.Isnt(TrapKind.Glass) || o.Is.A != b.Is.A || o.IsGone || Math.Abs(o.X - x) >= near) continue;
                near = Math.Abs(o.X - x);
                best = o;
            }
            return best;
        }

        private Part[] Idea(int n, Part[] old, float towards)
        {
            var idea = (Part[])old.Clone();
            if (n % 4 == 0)
            {
                // The same with a change or two.
                for (int k = 0; k < 2; k++)
                {
                    int i = _luck.Next(Parts);
                    idea[i].Turn += (float)Normal() * 0.5f;
                    if (_luck.Next(2) == 0) { idea[i].Jump = !idea[i].Jump; idea[i].At = _luck.Next(PartTicks); }
                    if (_luck.Next(4) == 0) idea[i].Push = 1 - idea[i].Push;
                }
                return idea;
            }
            if (n % 4 == 3)
            {
                // Straight on, with a jump or two at just the right moment, as along walls.
                bool led = _luck.Next(4) != 0;
                float ahead = led ? 0 : towards;
                int first = _luck.Next(Parts * PartTicks), second = _luck.Next(3) == 0 ? -1 : _luck.Next(Parts * PartTicks);
                float after = (float)Normal() * 0.4f;
                for (int i = 0; i < Parts; i++)
                    idea[i] = new Part { Led = led, Turn = ahead + (!led && i > first / PartTicks ? after : 0), Push = 1, Jump = i == first / PartTicks || i == second / PartTicks, At = (i == first / PartTicks ? first : Math.Max(0, second)) % PartTicks };
                return idea;
            }
            // Wait a while, or not, then go, jumping now and then.
            int wait = n % 4 == 1 ? _luck.Next(1, 7) : 0;
            float way = towards + (float)Normal() * (n % 4 == 2 ? 0.15f : 0.6f);
            double jumps = _luck.NextDouble() * 0.6;
            bool slides = _luck.Next(5) == 0, back = _luck.Next(3) == 0, lead = !back && _luck.Next(2) == 0;
            if (lead) way -= towards;
            for (int i = 0; i < Parts; i++)
                idea[i] = new Part
                {
                    Led = lead, Turn = i < wait && back ? way + (float)Math.PI : way += (float)Normal() * 0.25f, Push = i < wait ? back && i == 0 ? 0.6f : 0 : 1,
                    Jump = i >= wait && _luck.NextDouble() < jumps, At = _luck.Next(PartTicks), Slide = slides && i >= wait && _luck.Next(2) == 0
                };
            return idea;
        }

        private double Try(Part[] idea, bool blind)
        {
            var real = Race.You;
            _copy.Race(Race.Run, _run, real, _body);
            int hits = _body.Hits, t = 0;
            float health = _body.Health.Current, began = _body.Position.Z, soon = 0;
            for (; t < Parts * PartTicks + Landing; t++)
            {
                if (t >= Parts * PartTicks && _body.Standing != null) break;
                _run.Step(_body.Standing);
                _body.Step(Orders(idea, t, 0, 0, _body, _blocks));
                if (t == 30 || t == 60) soon += _body.Position.Z - began;
                if (_body.IsDown) return blind && _body.Hits > hits ? 0 : -1000 + t * 3;
                if (_body.Done) return 1000 - t;
            }
            double worth = (_body.Position.Z - began) * 3 + soon * 0.7 - (blind ? 0 : (_body.Hits - hits) * 40 + (health - _body.Health.Current) * 1.5);
            if (_body.Checkpoint.Z > real.Checkpoint.Z) worth += 40;
            var on = _body.Standing;
            if (on == null && _body.Motor.State != RunnerState.WallRunning && _body.Motor.State != RunnerState.Hanging && _body.Motor.State != RunnerState.Climbing)
                worth -= 60; // still falling after all that
            if (on != null)
            {
                if (on.Kind == PlatformKind.Crumbling) worth -= on.Stood * 15;
                if (!on.Isnt(TrapKind.Blink)) worth -= Traps.StaysFor(on.Is, _run.Time) < 0.5 ? 60 : 0;
            }
            foreach (var s in _route)
            {
                if (s.Z1 < _body.Position.Z + 1) continue;
                var b = Whole(_blocks[s.Piece + 1], _body.Position.X, _blocks);
                worth -= Math.Max(0, Math.Abs((s.IsWall ? s.X0 : b.X) - _body.Position.X) - (s.IsWall ? 0.5 : b.Width / 2)) * (s.IsWall ? 2.5 : 0.8);
                break;
            }
            return worth;
        }

        /// <summary>Makes one runner and course just like another, field by field.</summary>
        private sealed class Copy
        {
            private readonly Block[] _from, _to;
            private static readonly Dictionary<Type, FieldInfo[]> Known = new Dictionary<Type, FieldInfo[]>();

            public Copy(Block[] from, Block[] to) { _from = from; _to = to; }

            private static FieldInfo[] Fields(Type type)
            {
                lock (Known)
                {
                    if (Known.TryGetValue(type, out var known)) return known;
                    var all = new List<FieldInfo>();
                    for (var t = type; t != null && t != typeof(object); t = t.BaseType)
                        all.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
                    return Known[type] = all.Where(f => !f.IsInitOnly && !typeof(Delegate).IsAssignableFrom(f.FieldType)).ToArray();
                }
            }

            private void One(object from, object to)
            {
                foreach (var f in Fields(from.GetType()))
                {
                    var value = f.GetValue(from);
                    if (value is Block b) value = _to[b.Phase];
                    f.SetValue(to, value);
                }
            }

            public void Race(CourseRun from, CourseRun to, RunnerBody you, RunnerBody copy)
            {
                One(from, to);
                foreach (var b in to.Blocks)
                {
                    var was = _from[b.Phase];
                    (b.X, b.Y, b.Moved, b.Rose, b.Stood, b.Gone) = (was.X, was.Y, was.Moved, was.Rose, was.Stood, was.Gone);
                }
                One(you, copy);
                One(you.Motor, copy.Motor);
                One(you.Health, copy.Health);
                One(you.Body, copy.Body);
                One(you.Effects, copy.Effects);
            }
        }
    }
}
