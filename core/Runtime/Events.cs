using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace.Core
{
    public enum EventKind { Lightning, Meteors, Gust, MoonGravity, ButterRain }

    /// <summary>Someone on the course. Leave out runners who are respawning or have finished.</summary>
    public struct EventRunner
    {
        public string Id;
        public Vector3 Position; // feet
        public bool Bystander;   // can be hit, but isn't aimed at
    }

    /// <summary>A circle on the ground that something is about to land in.</summary>
    public sealed class Mark
    {
        public EventKind Kind { get; internal set; } // Lightning or Meteors
        public Vector3 Position => new Vector3((float)X, (float)Y, (float)Z);
        public double Radius { get; internal set; }
        public double TimeLeft { get; internal set; }
        internal double X, Y, Z;
    }

    public struct EventHit
    {
        public string RunnerId;
        public EventKind Kind;
        public float Damage; // all of it for lightning
        public Vector3 Knockback;
    }

    public sealed class EventTick
    {
        public readonly List<Mark> Marked = new List<Mark>();  // new circles to show
        public readonly List<Mark> Landed = new List<Mark>();  // scare the dogs near these
        public readonly List<EventHit> Hits = new List<EventHit>();
    }

    /// <summary>
    /// The random events of one race. The host ticks it from when the race starts and sends out the marks and hits.
    /// What happens and when depends only on the seed and the race number. Where things land also depends on where
    /// the runners are. editor/rules-storm.js matches this exactly, so everything here is doubles, and only uses
    /// + - * / and square roots.
    ///
    /// Every map can still be finished: each event is over in seconds, there's always a rest before the next, and
    /// a bot can finish every map with moon gravity or butter on the whole time.
    /// </summary>
    public sealed class RaceEvents
    {
        public const double FirstRest = 12;          // nothing at all before this, give or take 30%
        public const double Rest = 9, RestPerRace = 1; // seconds between events, and how much less each later race
        public const double Grace = 2.5;             // after respawning, nothing aims at or hits you for this long

        public const double LightningWarning = 1.25;
        public const double LightningRadius = 3;     // smaller on small platforms, so there's always room beside it
        public const double RadiusShare = 0.3;       // of the platform's shorter side
        public const double LightningGap = 1;        // between bolts in later races
        public const double Between = 2.5;           // at least this much room to run between two circles

        public const double MeteorWarning = 1.15;
        public const double MeteorRadius = 1.9;
        public const double MeteorGap = 0.4;
        public const double MeteorSpread = 6;        // every third is aimed straight at someone, the rest land around them
        public const float MeteorDamage = 25f;
        public const double MeteorHeight = 2.5;
        public const double MeteorPush = 7, MeteorLift = 5;
        public const double MeteorSafe = 1;          // after one hits you, the next can't for this long

        public const double GustWarning = 1.6, GustTime = 3.5;
        public const double GustGround = 1.5, GustAir = 4.5; // metres a second sideways
        public const double MoonWarning = 1.2, MoonTime = 8;
        public const float MoonGravity = 0.45f;
        public const double ButterWarning = 1.2, ButterTime = 7;
        public const float ButterTraction = 0.2f;

        private const double Reach = 10;             // no circle if the nearest ground is further off than this
        private const double TopSpeed = 12;          // aim no further ahead than this, however hard someone was hit

        private static readonly EventKind[] Bag =
        {
            EventKind.Lightning, EventKind.Lightning, EventKind.Lightning, EventKind.Meteors, EventKind.Meteors,
            EventKind.Gust, EventKind.Gust, EventKind.MoonGravity, EventKind.ButterRain
        };

        private sealed class Track
        {
            public string Id;
            public double X, Y, Z, VX, VZ, Age, Safe;
            public bool Seen, Bystander;
        }

        private readonly Rng _rng;
        private readonly int _race;
        private readonly bool _scheduled;
        private readonly List<EventKind> _bag = new List<EventKind>();
        private readonly List<Track> _tracks = new List<Track>();
        private readonly List<Mark> _marks = new List<Mark>();
        private Rng _aim;
        private double _rest, _gap;
        private int _shot, _shots;

        /// <summary>What's happening now, or null.</summary>
        public EventKind? Current { get; private set; }
        /// <summary>Seconds since it began, and how long until it bites, for the ones that change how you run.</summary>
        public double Time { get; private set; }
        public double Warning { get; private set; }
        public double Duration { get; private set; }
        /// <summary>Which way a gust blows: 1 is +X.</summary>
        public int WindDirection { get; private set; }
        public IReadOnlyList<Mark> Marks => _marks;

        /// <summary>The one place to block a hit. Return true if this runner's shield takes it.</summary>
        public Func<string, bool> Shielded { get; set; } = _ => false;

        /// <summary>race counts from 1. With scheduled off, only Trigger starts anything.</summary>
        public RaceEvents(ulong seed, int race, bool scheduled = true)
        {
            _rng = new Rng(seed);
            _race = Math.Max(1, race);
            _scheduled = scheduled;
            _rest = FirstRest * (0.7 + 0.6 * _rng.NextDouble());
        }

        private bool Biting(EventKind kind) => Current == kind && Time >= Warning;

        /// <summary>Give these to RunnerMotor every tick.</summary>
        public float GravityFactor => Biting(EventKind.MoonGravity) ? MoonGravity : 1;
        public float Traction => Biting(EventKind.ButterRain) ? ButterTraction : 1;

        /// <summary>Metres a second along X to push a runner. Holding on to a ledge or running on a wall keeps you put.</summary>
        public double WindPush(bool grounded, bool holdingOn) =>
            holdingOn || !Biting(EventKind.Gust) ? 0 : WindDirection * (grounded ? GustGround : GustAir);

        /// <summary>Starts an event now, whatever else is happening.</summary>
        public void Trigger(EventKind kind)
        {
            _aim = new Rng((ulong)(_rng.NextDouble() * 9007199254740992.0));
            _rest = Math.Max(3, Rest - RestPerRace * (_race - 1)) * (0.7 + 0.6 * _rng.NextDouble());
            Current = kind;
            Time = 0;
            _shot = _shots = 0;
            WindDirection = _aim.NextDouble() < 0.5 ? -1 : 1;
            switch (kind)
            {
                case EventKind.Lightning: Volley(1 + _race / 3, LightningGap, LightningWarning); break;
                case EventKind.Meteors: Volley(7 + _race / 2, MeteorGap, MeteorWarning); break;
                case EventKind.Gust: Lasting(GustWarning, GustTime); break;
                case EventKind.MoonGravity: Lasting(MoonWarning, MoonTime); break;
                default: Lasting(ButterWarning, ButterTime); break;
            }
        }

        private void Volley(int shots, double gap, double warning)
        {
            _shots = shots;
            _gap = gap;
            Warning = warning;
            Duration = (shots - 1) * gap + warning + 0.5;
        }

        private void Lasting(double warning, double time)
        {
            Warning = warning;
            Duration = warning + time;
        }

        private EventKind Next()
        {
            if (_bag.Count == 0) _bag.AddRange(Bag);
            int i = _rng.NextInt(_bag.Count);
            var kind = _bag[i];
            _bag.RemoveAt(i);
            return kind;
        }

        /// <summary>Moves everything on by dt seconds. ground is every platform that's there right now, where it is right now.</summary>
        public EventTick Tick(double dt, IEnumerable<EventRunner> runners, IReadOnlyList<PlacedPlatform> ground)
        {
            var tick = new EventTick();
            Watch(dt, runners);
            Land(dt, tick);
            if (Current != null)
            {
                Time += dt;
                if (Time >= Duration) Current = null;
            }
            else if (_scheduled && (_rest -= dt) <= 0) Trigger(Next());
            if (Current == null) return tick;
            for (; _shot < _shots && Time >= _shot * _gap; _shot++)
                foreach (var t in _tracks)
                    if (!t.Bystander && t.Age >= Grace) AimAt(t, ground, tick);
            return tick;
        }

        private void Watch(double dt, IEnumerable<EventRunner> runners)
        {
            foreach (var t in _tracks) { t.Seen = false; t.Safe = Math.Max(0, t.Safe - dt); }
            foreach (var r in runners)
            {
                double x = r.Position.X, y = r.Position.Y, z = r.Position.Z;
                var t = _tracks.Find(k => k.Id == r.Id);
                bool isNew = t == null;
                // Runners get the grace when the race starts too.
                if (isNew) _tracks.Add(t = new Track { Id = r.Id, X = x, Y = y, Z = z });
                double dx = x - t.X, dy = y - t.Y, dz = z - t.Z;
                bool jumped = dx * dx + dy * dy + dz * dz > 1; // it respawned, so that wasn't running
                double speed = Math.Sqrt(dx * dx + dz * dz) / dt, most = speed > TopSpeed ? TopSpeed / speed : 1;
                t.VX = jumped ? 0 : dx / dt * most;
                t.VZ = jumped ? 0 : dz / dt * most;
                t.Age = jumped || isNew ? 0 : t.Age + dt;
                t.X = x; t.Y = y; t.Z = z;
                t.Bystander = r.Bystander;
                t.Seen = true;
            }
            _tracks.RemoveAll(t => !t.Seen);
        }

        /// <summary>Marks the ground where this runner will be when it lands, if they keep going the way they are.</summary>
        private void AimAt(Track t, IReadOnlyList<PlacedPlatform> ground, EventTick tick)
        {
            bool lightning = Current == EventKind.Lightning;
            double spread = lightning || _shot % 3 == 0 ? 1 : MeteorSpread;
            double x = t.X + t.VX * Warning + (_aim.NextDouble() * 2 - 1) * spread;
            double z = t.Z + t.VZ * Warning + (_aim.NextDouble() * 2 - 1) * spread;
            double radius = lightning ? LightningRadius : MeteorRadius, best = Reach * Reach, y = 0, atX = 0, atZ = 0;
            bool found = false;
            foreach (var p in ground)
            {
                if (p.Kind == PlatformKind.Wall) continue;
                double w = p.Width / 2.0, l = p.Length / 2.0, top = p.Top.Y;
                double px = Math.Min(p.Top.X + w, Math.Max(p.Top.X - w, x)), pz = Math.Min(p.Top.Z + l, Math.Max(p.Top.Z - l, z));
                double far = (px - x) * (px - x) + (pz - z) * (pz - z);
                // Of the platforms under it, the highest that isn't well overhead.
                if (top > t.Y + 4 || far > best || (found && far == best && top <= y)) continue;
                found = true;
                best = far;
                y = top;
                atX = px;
                atZ = pz;
                if (lightning) radius = Math.Min(LightningRadius, RadiusShare * Math.Min(p.Width, p.Length));
            }
            if (!found) return;
            foreach (var m in _marks)
            {
                double dx = m.X - atX, dz = m.Z - atZ, room = m.Radius + (lightning ? radius + Between : 0);
                if (dx * dx + dz * dz < room * room) return;
            }
            var mark = new Mark { Kind = Current.Value, X = atX, Y = y, Z = atZ, Radius = radius, TimeLeft = Warning };
            _marks.Add(mark);
            tick.Marked.Add(mark);
        }

        private void Land(double dt, EventTick tick)
        {
            foreach (var m in _marks)
            {
                m.TimeLeft -= dt;
                if (m.TimeLeft > 0) continue;
                tick.Landed.Add(m);
                foreach (var t in _tracks) Strike(m, t, tick);
            }
            _marks.RemoveAll(m => m.TimeLeft <= 0);
        }

        private void Strike(Mark m, Track t, EventTick tick)
        {
            double x = t.X - m.X, z = t.Z - m.Z, distance = Math.Sqrt(x * x + z * z);
            bool lightning = m.Kind == EventKind.Lightning;
            // Jumping doesn't save you from lightning.
            if (distance > m.Radius || t.Age < Grace || t.Y < m.Y - 1.5 || (!lightning && (t.Safe > 0 || t.Y > m.Y + MeteorHeight))) return;
            if (Shielded(t.Id)) return;
            t.Safe = MeteorSafe;
            double push = lightning || distance < 1e-6 ? 0 : MeteorPush / distance;
            tick.Hits.Add(new EventHit
            {
                RunnerId = t.Id, Kind = m.Kind, Damage = lightning ? Health.Max : MeteorDamage,
                Knockback = new Vector3((float)(x * push), (float)MeteorLift, (float)(z * push))
            });
        }
    }
}
