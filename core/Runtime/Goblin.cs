using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>Appear is the warning. Trip is when his boots are out. Everything after that is how it went.</summary>
    public enum GoblinState { Appear, Trip, Laugh, ShakeFist, FallOver, HurtFoot, Squeal, Vanish }

    public enum GoblinEventKind
    {
        Appeared,
        Tripped,   // give the runner PickupRules.Slip, with GoblinRules.Damage as its damage
        Blocked,   // a shield took it, so pop it with RunnerEffects.TakeHit
        Dodged,
        Collected  // the runner picked up what he dropped: roll them a pick-up as a box would
    }

    /// <summary>Someone on the course. Leave out runners who are respawning or have finished.</summary>
    public struct GoblinRunner
    {
        public string Id;
        public Vector3 Position; // feet
        public bool Grounded;
        public bool Open;        // not immune, not already down
        public bool Shielded;    // or still covered by one that just popped
        public bool Bystander;   // can be tripped, but he never comes for them
    }

    public struct GoblinEvent
    {
        public GoblinEventKind Kind;
        public Goblin Goblin; // null for Collected
        public string RunnerId;
    }

    public sealed class Goblin
    {
        public int Id { get; internal set; }
        public GoblinState State { get; internal set; }
        /// <summary>Seconds in this state.</summary>
        public double Time { get; internal set; }
        /// <summary>He ran in from the side instead of popping up out of the ground.</summary>
        public bool FromSide { get; internal set; }
        /// <summary>He's on his way somewhere, so show him running.</summary>
        public bool Moving => Time >= MoveStart && Time < MoveEnd;
        /// <summary>0 to 11. Picks the laugh and the taunt, so everyone gets the same ones.</summary>
        public int Mood { get; internal set; }
        public string VictimId { get; internal set; }
        public Vector3 Position => new Vector3((float)X, (float)Y, (float)Z);
        public Vector3 Facing => new Vector3((float)FX, 0, (float)FZ);
        /// <summary>Can he be aimed at and hit?</summary>
        public bool Open => State != GoblinState.Squeal && State != GoblinState.Vanish;

        internal double X, Y, Z, FX, FZ, FromX, FromZ, ToX, ToZ, WayX, WayZ, MoveStart, MoveEnd;
    }

    /// <summary>A pick-up he dropped. Anyone can take it.</summary>
    public sealed class GoblinDrop
    {
        public double X { get; internal set; }
        public double Y { get; internal set; }
        public double Z { get; internal set; }
        public double TimeLeft { get; internal set; }
    }

    /// <summary>
    /// A goblin who turns up now and then just ahead of someone, trips them and laughs at them. The host ticks it from
    /// when the race starts and sends out the goblins and events. Everything random comes from the seed.
    /// editor/rules-goblin.js matches this exactly, so it's all doubles, + - * / and square roots.
    ///
    /// He only stands on solid ground with room for the runner to tumble, so a trip costs time and never a fall. Anyone who
    /// jumps, swerves or stops within the warning gets away.
    /// </summary>
    public sealed class GoblinRules
    {
        public const double Quiet = 8;               // nothing at all before this
        public const double Visits = 50, VisitsPerRace = 3, FewestVisits = 35; // mean seconds between visits to each runner, and how much less each later race
        public const double LeaderShare = 3;         // he picks whoever is first this many times as often as whoever is last
        public const double Patience = 6;            // then he picks someone else
        public const double Eagerness = 1.2;         // chances a second of pouncing once there's a good spot
        public const double Rest = 10;               // at least this long between visits to the same runner
        public const double Grace = 3;               // after respawning
        public const int Most = 3;                   // at once, and as many more looking for a good spot

        public const double Warning = 0.7;
        public const double PopUpTime = 0.35;        // then he darts into the way
        public const double Strike = 0.7;            // how long his boots stay out
        public const double Early = 0.12;            // a runner who carries on gets there this long after the warning
        public const double Reach = 1;
        public const double JumpOver = 0.5;          // feet higher than this clear him
        public const double Damage = 5;
        public const double SlowEnough = 4;          // metres a second. Nobody slower is worth tripping
        private const double TopSpeed = 13;

        public const double Runout = 4;              // solid ground needed past him, in the running direction
        public const double SideRoom = 1.2;          // and to either side
        public const double SideRun = 4.5;           // how far he scurries in from
        public const double PopUpSide = 2;           // and how far from his spot he pops up, so the runner isn't hiding him
        public const double FromStart = 20, FromFinish = 25;
        public const double Apart = 6;               // between two goblins
        public const double MarkRoom = 2;            // clear of circles that something is about to land in, by this much
        public const double StormRoom = 6;           // never this close to the storm

        public const double LaughTime = 3, RunToLaugh = 0.55;
        public const double SulkTime = 1.4, HurtTime = 2, SquealTime = 0.47, VanishTime = 0.47;
        public const double LaughSide = 1.5;
        private static readonly double[] LaughAhead = { 5.2, 4.2, 3.2 }; // past where they tripped, so they tumble towards him

        public const double DropChance = 0.35, DropTime = 15, DropReach = 1.2;

        private sealed class Track
        {
            public string Id;
            public double X, Y, Z, VX, VZ, Age, Visited;
            public bool Seen, Grounded, Open, Shielded, Bystander;
        }

        private sealed class Search
        {
            public string Prey;
            public double Patience;
        }

        private readonly Rng _rng;
        private readonly double _start, _finish, _every;
        private readonly List<Track> _tracks = new List<Track>();
        private readonly List<Goblin> _goblins = new List<Goblin>();
        private readonly List<GoblinDrop> _drops = new List<GoblinDrop>();
        private readonly List<Search> _searches = new List<Search>();
        private double _time, _wait;
        private IReadOnlyList<Mark> _marks;
        private double _storm;
        private int _next;

        public IReadOnlyList<Goblin> Goblins => _goblins;
        public IReadOnlyList<GoblinDrop> Drops => _drops;

        /// <summary>race counts from 1. start and finish are the middles (Z) of the first and last platforms.</summary>
        public GoblinRules(ulong seed, int race, double start, double finish)
        {
            _rng = new Rng(seed);
            _start = start;
            _finish = finish;
            _every = Math.Max(FewestVisits, Visits - VisitsPerRace * (Math.Max(1, race) - 1));
            _wait = _rng.NextDouble();
        }

        public GoblinRules(ulong seed, int race, Course course) : this(seed, race, course.Start.Z, course.Finish.Z) { }

        /// <summary>
        /// Moves everything on by dt seconds. ground is every platform that's there right now, where it is right now.
        /// marks are RaceEvents.Marks, and storm is Storm.Front.
        /// </summary>
        public List<GoblinEvent> Tick(double dt, IEnumerable<GoblinRunner> runners, IReadOnlyList<PlacedPlatform> ground, IReadOnlyList<Mark> marks = null, double storm = double.NegativeInfinity)
        {
            _marks = marks ?? Array.Empty<Mark>();
            _storm = storm;
            var events = new List<GoblinEvent>();
            _time += dt;
            Watch(dt, runners);
            foreach (var g in _goblins) Move(g, dt, ground, events);
            _goblins.RemoveAll(g => g.State == GoblinState.Vanish && g.Time >= VanishTime);
            Collect(dt, events);
            if (_time >= Quiet) Hunt(dt, ground, events);
            return events;
        }

        /// <summary>Shot, shoved or punched. False if he's already leaving. Now and then he drops a pick-up.</summary>
        public bool Hit(Goblin g)
        {
            if (!g.Open) return false;
            Enter(g, GoblinState.Squeal);
            if (_rng.NextDouble() < DropChance) _drops.Add(new GoblinDrop { X = g.X, Y = g.Y, Z = g.Z, TimeLeft = DropTime });
            return true;
        }

        private void Watch(double dt, IEnumerable<GoblinRunner> runners)
        {
            foreach (var t in _tracks) { t.Seen = false; t.Visited = Math.Max(0, t.Visited - dt); }
            foreach (var r in runners)
            {
                double x = r.Position.X, y = r.Position.Y, z = r.Position.Z;
                var t = _tracks.Find(k => k.Id == r.Id);
                bool isNew = t == null;
                if (isNew) _tracks.Add(t = new Track { Id = r.Id, X = x, Y = y, Z = z });
                double dx = x - t.X, dy = y - t.Y, dz = z - t.Z;
                bool jumped = isNew || dx * dx + dy * dy + dz * dz > 1; // it respawned, so that wasn't running
                t.VX = jumped ? 0 : t.VX + (dx / dt - t.VX) * 0.2;
                t.VZ = jumped ? 0 : t.VZ + (dz / dt - t.VZ) * 0.2;
                t.Age = jumped ? 0 : t.Age + dt;
                t.X = x; t.Y = y; t.Z = z;
                t.Grounded = r.Grounded; t.Open = r.Open; t.Shielded = r.Shielded; t.Bystander = r.Bystander;
                t.Seen = true;
            }
            _tracks.RemoveAll(t => !t.Seen);
        }

        // ---------- Picking someone ----------

        private void Hunt(double dt, IReadOnlyList<PlacedPlatform> ground, List<GoblinEvent> events)
        {
            int racers = _tracks.Count(t => !t.Bystander);
            if (racers == 0) return;
            _wait -= dt * racers / _every;
            if (_wait <= 0 && _searches.Count < Most)
            {
                _wait = 0.2 + 1.6 * _rng.NextDouble();
                _searches.Add(new Search());
            }
            for (int i = 0; i < _searches.Count && _goblins.Count < Most; i++)
            {
                var s = _searches[i];
                var prey = _tracks.Find(t => t.Id == s.Prey);
                if (prey == null || prey.Bystander || (s.Patience -= dt) <= 0)
                {
                    s.Patience = Patience;
                    s.Prey = null;
                    prey = Pick();
                    s.Prey = prey?.Id;
                }
                if (prey != null && Appear(prey, dt, ground, events)) _searches.RemoveAt(i--);
            }
        }

        /// <summary>Leaders more often than stragglers, and nobody he's already after.</summary>
        private Track Pick()
        {
            var racers = _tracks.Where(t => !t.Bystander && t.Visited <= 0 && !_searches.Any(s => s.Prey == t.Id)).ToList();
            if (racers.Count == 0) return null;
            var weights = racers.Select(t => 1 + (racers.Count > 1 ? (LeaderShare - 1) * racers.Count(o => o.Z < t.Z) / (racers.Count - 1) : 0)).ToList();
            double roll = _rng.NextDouble() * weights.Sum();
            int i = 0;
            while (i < racers.Count - 1 && roll >= weights[i]) roll -= weights[i++];
            return racers[i];
        }

        private bool Appear(Track t, double dt, IReadOnlyList<PlacedPlatform> ground, List<GoblinEvent> events)
        {
            double speed = Math.Sqrt(t.VX * t.VX + t.VZ * t.VZ);
            if (!t.Open || !t.Grounded || t.Age < Grace || t.Visited > 0 || speed < SlowEnough || speed > TopSpeed) return false;
            double wx = t.VX / speed, wz = t.VZ / speed, lead = speed * (Warning + Early) + Reach;
            double x = t.X + wx * lead, z = t.Z + wz * lead, y = t.Y;
            if (z < _start + FromStart || z > _finish - FromFinish || t.Z < _storm + StormRoom) return false;
            if (Marked(x, z) || Marked(x + wx * Runout, z + wz * Runout)) return false;
            if (_goblins.Any(g => Square(g.X - x) + Square(g.Z - z) < Apart * Apart)) return false;
            if (!Clear(ground, y, t.X, t.Z, x + wx * Runout, z + wz * Runout)) return false;
            if (!Clear(ground, y, x - wz * SideRoom, z + wx * SideRoom, x + wz * SideRoom, z - wx * SideRoom)) return false;
            if (_rng.NextDouble() >= dt * Eagerness) return false;

            var goblin = new Goblin
            {
                Id = _next++, X = x, Y = Level(ground, y, x, z), Z = z, FX = -wx, FZ = -wz, WayX = wx, WayZ = wz,
                FromX = x, FromZ = z, ToX = x, ToZ = z, VictimId = t.Id, Mood = _rng.NextInt(12)
            };
            goblin.FromSide = _rng.NextDouble() < 0.5;
            double hand = _rng.NextDouble() < 0.5 ? -1 : 1;
            // Comes in from whichever side there's room, or pops up right there if there's none.
            if (!(goblin.FromSide && ComeFrom(goblin, SideRun, hand, ground)))
            {
                goblin.FromSide = false;
                ComeFrom(goblin, PopUpSide, hand, ground);
            }
            t.Visited = Rest;
            _goblins.Add(goblin);
            events.Add(new GoblinEvent { Kind = GoblinEventKind.Appeared, Goblin = goblin, RunnerId = t.Id });
            return true;
        }

        private bool ComeFrom(Goblin g, double away, double hand, IReadOnlyList<PlacedPlatform> ground)
        {
            for (int i = 0; i < 2; i++, hand = -hand)
            {
                double x = g.ToX - g.WayZ * away * hand, z = g.ToZ + g.WayX * away * hand;
                if (Marked(x, z) || !Clear(ground, g.Y, g.ToX, g.ToZ, x, z)) continue;
                g.X = g.FromX = x;
                g.Z = g.FromZ = z;
                g.MoveStart = g.FromSide ? 0 : PopUpTime;
                g.MoveEnd = Warning;
                return true;
            }
            return false;
        }

        // ---------- Where he can stand ----------

        /// <summary>Is something about to land there?</summary>
        private bool Marked(double x, double z) =>
            _marks.Any(m => Square(m.Position.X - x) + Square(m.Position.Z - z) < Square(m.Radius + MarkRoom));

        /// <summary>Is there solid ground at this height all the way along the line, and nothing else in the way?</summary>
        private static bool Clear(IReadOnlyList<PlacedPlatform> ground, double y, double ax, double az, double bx, double bz)
        {
            const int steps = 24; // a step is at most 0.6 m
            for (int i = 0; i <= steps; i++)
                if (!SolidAt(ground, y, ax + (bx - ax) * i / steps, az + (bz - az) * i / steps)) return false;
            return true;
        }

        private static bool Covers(PlacedPlatform p, double x, double z, double grow) =>
            Math.Abs(x - p.Top.X) <= p.Width / 2.0 + grow && Math.Abs(z - p.Top.Z) <= p.Length / 2.0 + grow;

        /// <summary>Solid ground, with nothing that moves, crumbles, blows or bites there and nothing to run into.</summary>
        public static bool SolidAt(IReadOnlyList<PlacedPlatform> ground, double y, double x, double z)
        {
            bool solid = false;
            foreach (var p in ground)
            {
                double up = p.Top.Y - y;
                if (p.Kind == PlatformKind.Wall)
                {
                    if (up > 0.3 && up - p.Height < 2 && Covers(p, x, z, 0.4)) return false;
                }
                else if (up > 0.3 ? up < 4 && Covers(p, x, z, 0.4) : up >= -0.3 && p.Kind != PlatformKind.Solid && Covers(p, x, z, 0.4)) return false;
                else if (up <= 0.3 && up >= -0.3 && Covers(p, x, z, 0)) solid = true;
            }
            return solid;
        }

        private static double Level(IReadOnlyList<PlacedPlatform> ground, double y, double x, double z)
        {
            double level = y - 1;
            foreach (var p in ground)
                if (p.Kind == PlatformKind.Solid && Covers(p, x, z, 0) && Math.Abs(p.Top.Y - y) <= 0.3) level = Math.Max(level, p.Top.Y);
            return level < y - 0.5 ? y : level;
        }

        // ---------- What he does ----------

        private static double Square(double v) => v * v;

        private static void Enter(Goblin g, GoblinState state)
        {
            g.State = state;
            g.Time = 0;
            g.MoveStart = g.MoveEnd = 0;
        }

        private static void Face(Goblin g, double x, double z)
        {
            double length = Math.Sqrt(x * x + z * z);
            if (length < 0.01) return;
            g.FX = x / length;
            g.FZ = z / length;
        }

        private void Move(Goblin g, double dt, IReadOnlyList<PlacedPlatform> ground, List<GoblinEvent> events)
        {
            g.Time += dt;
            var victim = _tracks.Find(t => t.Id == g.VictimId);
            if (g.MoveEnd > 0 && g.Time >= g.MoveStart)
            {
                double k = Math.Min(1, (g.Time - g.MoveStart) / (g.MoveEnd - g.MoveStart));
                g.X = g.FromX + (g.ToX - g.FromX) * k;
                g.Z = g.FromZ + (g.ToZ - g.FromZ) * k;
                if (k < 1) Face(g, g.ToX - g.FromX, g.ToZ - g.FromZ);
            }
            if (!g.Moving && victim != null && g.Open && g.State != GoblinState.FallOver) Face(g, victim.X - g.X, victim.Z - g.Z);
            switch (g.State)
            {
                case GoblinState.Appear: if (g.Time >= Warning) Enter(g, GoblinState.Trip); break;
                case GoblinState.Trip: Trip(g, victim, ground, events); break;
                case GoblinState.Laugh: if (g.Time >= LaughTime) Enter(g, GoblinState.Vanish); break;
                case GoblinState.HurtFoot: if (g.Time >= HurtTime) Enter(g, GoblinState.Vanish); break;
                case GoblinState.ShakeFist:
                case GoblinState.FallOver: if (g.Time >= SulkTime) Enter(g, GoblinState.Vanish); break;
                // The squeal ends in the same puff.
                case GoblinState.Squeal: if (g.Time >= SquealTime) { Enter(g, GoblinState.Vanish); g.Time = VanishTime; } break;
            }
        }

        private void Trip(Goblin g, Track victim, IReadOnlyList<PlacedPlatform> ground, List<GoblinEvent> events)
        {
            foreach (var t in _tracks)
            {
                if (!t.Open || t.Age < Grace || Math.Abs(t.Y - g.Y) >= JumpOver || Square(t.X - g.X) + Square(t.Z - g.Z) >= Reach * Reach) continue;
                g.VictimId = t.Id;
                events.Add(new GoblinEvent { Kind = t.Shielded ? GoblinEventKind.Blocked : GoblinEventKind.Tripped, Goblin = g, RunnerId = t.Id });
                Enter(g, t.Shielded ? GoblinState.HurtFoot : GoblinState.Laugh);
                if (!t.Shielded) GoAndLaugh(g, t, ground);
                return;
            }
            bool past = victim == null || (victim.X - g.X) * g.WayX + (victim.Z - g.Z) * g.WayZ > Reach;
            if (g.Time < Strike && !past) return;
            events.Add(new GoblinEvent { Kind = GoblinEventKind.Dodged, Goblin = g, RunnerId = g.VictimId });
            Enter(g, _rng.NextDouble() < 0.5 ? GoblinState.ShakeFist : GoblinState.FallOver);
        }

        /// <summary>Scurries round in front of them, a little to one side, so they get a good view of it.</summary>
        private void GoAndLaugh(Goblin g, Track t, IReadOnlyList<PlacedPlatform> ground)
        {
            double side = _rng.NextDouble() < 0.5 ? -LaughSide : LaughSide;
            foreach (double ahead in LaughAhead)
                for (int i = 0; i < 2; i++, side = -side)
                {
                    double x = t.X + g.WayX * ahead - g.WayZ * side, z = t.Z + g.WayZ * ahead + g.WayX * side;
                    if (!Clear(ground, g.Y, g.X, g.Z, x, z) || !SolidAt(ground, g.Y, x + g.WayX, z + g.WayZ)) continue;
                    g.FromX = g.X; g.FromZ = g.Z; g.ToX = x; g.ToZ = z;
                    g.MoveEnd = RunToLaugh;
                    return;
                }
        }

        private void Collect(double dt, List<GoblinEvent> events)
        {
            foreach (var d in _drops)
            {
                d.TimeLeft -= dt;
                var taker = _tracks.Find(t => !t.Bystander && Math.Abs(t.Y - d.Y) < 1 && Square(t.X - d.X) + Square(t.Z - d.Z) < DropReach * DropReach);
                if (d.TimeLeft <= 0 || taker == null) continue;
                d.TimeLeft = 0;
                events.Add(new GoblinEvent { Kind = GoblinEventKind.Collected, RunnerId = taker.Id });
            }
            _drops.RemoveAll(d => d.TimeLeft <= 0);
        }
    }
}
