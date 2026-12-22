using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace.Core
{
    public enum DogState { Idle, Bark, Chase, Crouch, Lunge, Recover, GoHome, Scared }

    /// <summary>Someone the dogs can go for. Leave out runners who are respawning or have finished.</summary>
    public struct DogTarget
    {
        public string Id;
        public Vector3 Position; // feet
    }

    public struct DogBite
    {
        public string TargetId;
        public int Dog;
        public float Damage;
        public Vector3 Knockback; // keeps some of the runner's speed, so it's a stumble and not a dead stop
    }

    public sealed class Dog
    {
        public DogState State { get; internal set; }
        public Vector3 Position => new Vector3((float)X, (float)Y, (float)Z);
        public Vector3 Facing => new Vector3((float)FaceX, 0, (float)FaceZ);

        internal double X, Y, Z, VX, VZ, HomeX, HomeZ, FaceX, FaceZ = 1, Timer, Speed, Reaction, FearX, FearZ;
        internal bool Bitten; // already bit someone in this lunge
        internal bool High;   // leaping at someone in the air

        internal bool Awake => State != DogState.Idle && State != DogState.GoHome;
    }

    /// <summary>
    /// The dogs on one platform. The host ticks them and sends their positions. The same Rng seed and the
    /// same targets always give the same result, and editor/rules-dogs.js matches this exactly, so
    /// everything here is doubles, and only uses + - * / and square roots.
    /// </summary>
    public sealed class DogPack
    {
        public const double AreaPerDog = 100;       // square metres
        public const int MinDogs = 2, MaxDogs = 24;
        public const float BiteDamage = 12f;
        public const double RunSpeed = 7;           // give or take 6%. A healthy runner does 8, a badly hurt one 5.5
        public const double HomeSpeed = 4;
        public const double ScaredSpeed = 8;
        public const double Acceleration = 24;
        public const double NoticeRange = 14;
        public const double LoseRange = 24;
        public const double LungeRange = 3.2;
        public const double LungeFrom = 2.2;        // a crouching dog creeps no closer, to leave time to react
        public const double CrouchTime = 0.22;      // the warning before a lunge
        public const double CrouchSpeed = 0.7;      // share of running speed
        public const double LungeTime = 0.42;
        public const double LungeSpeed = 11;
        public const double LungeHop = 0.5;
        public const double RecoverTime = 1;
        public const double BiteReach = 0.7;
        public const double BiteHeight = 1;         // jump higher than this to clear a lunge
        public const double HighBite = 1.7, HighHop = 1.2; // the same for someone who was already in the air when it ducked
        public const double BiteGap = 0.55;         // between bites on the same runner, whichever dog it is
        public const double ScareTime = 3;
        public const double Spacing = 1;
        public const double EdgeMargin = 0.6;
        public const double KeepSpeed = 0.5, Push = 2.5;

        /// <summary>What the pack knows about a target: how it's moving, and when it can be bitten again.</summary>
        private sealed class Track
        {
            public string Id;
            public double X, Y, Z, VX, VY, VZ, Safe;
            public bool Seen, Here;
        }

        public IReadOnlyList<Dog> Dogs => _dogs;
        private readonly List<Dog> _dogs = new List<Dog>();
        private readonly List<Track> _tracks = new List<Track>();
        private readonly double _x, _y, _z, _halfWidth, _halfLength;

        public static int CountFor(float width, float length) =>
            Math.Min(MaxDogs, Math.Max(MinDogs, (int)Math.Floor((double)width * length / AreaPerDog + 0.5)));

        public DogPack(Vector3 top, float width, float length, Rng rng)
        {
            _x = top.X; _y = top.Y; _z = top.Z;
            _halfWidth = width / 2.0; _halfLength = length / 2.0;
            // One dog per cell of a grid, somewhere inside it, so they start spread out.
            int count = CountFor(width, length);
            int columns = Math.Max(1, (int)Math.Floor(Math.Sqrt(count * (double)width / length) + 0.5));
            int rows = (count + columns - 1) / columns;
            double usableW = Math.Max(0, width - 2 * EdgeMargin), usableL = Math.Max(0, length - 2 * EdgeMargin);
            for (int i = 0; i < count; i++)
            {
                int row = i / columns, inRow = Math.Min(columns, count - row * columns);
                var d = new Dog { Y = _y };
                d.X = d.HomeX = _x - usableW / 2 + (i % columns + 0.2 + rng.NextDouble() * 0.6) * usableW / inRow;
                d.Z = d.HomeZ = _z - usableL / 2 + (row + 0.2 + rng.NextDouble() * 0.6) * usableL / rows;
                d.Speed = RunSpeed * (0.94 + rng.NextDouble() * 0.12);
                d.Reaction = 0.15 + rng.NextDouble() * 0.35;
                d.FaceZ = rng.NextDouble() < 0.5 ? -1 : 1;
                _dogs.Add(d);
            }
        }

        /// <summary>Moves every dog on by dt seconds and returns the bites. The host takes the health.</summary>
        public List<DogBite> Tick(double dt, IEnumerable<DogTarget> targets)
        {
            Watch(dt, targets);
            var bites = new List<DogBite>();
            for (int i = 0; i < _dogs.Count; i++) Step(i, dt, bites);
            KeepApart();
            return bites;
        }

        /// <summary>Sends a dog running the given way for a few seconds. Call it when a shove, shot or other item hits one.</summary>
        public void Scare(int dog, Vector3 away, double seconds = ScareTime) => Scare(_dogs[dog], away.X, away.Z, seconds);

        /// <summary>Scares every dog within the radius away from a point, for bangs and blasts.</summary>
        public void ScareNear(Vector3 point, double radius, double seconds = ScareTime)
        {
            foreach (var d in _dogs)
            {
                double x = d.X - point.X, z = d.Z - point.Z;
                if (x * x + z * z <= radius * radius) Scare(d, x, z, seconds);
            }
        }

        private static void Scare(Dog d, double awayX, double awayZ, double seconds)
        {
            double length = Math.Sqrt(awayX * awayX + awayZ * awayZ);
            if (length < 1e-6) { awayX = -d.FaceX; awayZ = -d.FaceZ; length = 1; }
            d.FearX = awayX / length;
            d.FearZ = awayZ / length;
            Enter(d, DogState.Scared, seconds);
        }

        private static void Enter(Dog d, DogState state, double seconds = 0)
        {
            d.State = state;
            d.Timer = seconds;
        }

        private void Watch(double dt, IEnumerable<DogTarget> targets)
        {
            foreach (var t in _tracks) { t.Seen = false; t.Safe = Math.Max(0, t.Safe - dt); }
            foreach (var target in targets)
            {
                double x = target.Position.X, y = target.Position.Y, z = target.Position.Z;
                var t = _tracks.Find(k => k.Id == target.Id);
                if (t == null) _tracks.Add(t = new Track { Id = target.Id, X = x, Y = y, Z = z });
                double dx = x - t.X, dy = y - t.Y, dz = z - t.Z;
                bool jumped = dx * dx + dy * dy + dz * dz > 1; // it respawned, so that wasn't running
                t.VX = jumped ? 0 : dx / dt;
                t.VY = jumped ? 0 : dy / dt;
                t.VZ = jumped ? 0 : dz / dt;
                t.X = x; t.Y = y; t.Z = z;
                t.Seen = true;
                // Only runners over the platform count, so dogs never wait at the edge for someone to land.
                t.Here = Math.Abs(x - _x) <= _halfWidth && Math.Abs(z - _z) <= _halfLength && y >= _y - 0.5 && y <= _y + 6;
            }
            _tracks.RemoveAll(t => !t.Seen);
        }

        private Track Nearest(Dog d)
        {
            Track best = null;
            double range = d.Awake ? LoseRange : NoticeRange, closest = range * range;
            foreach (var t in _tracks)
            {
                double x = t.X - d.X, z = t.Z - d.Z, distance = x * x + z * z;
                if (!t.Here || distance > closest) continue;
                closest = distance;
                best = t;
            }
            return best;
        }

        private void Step(int index, double dt, List<DogBite> bites)
        {
            var d = _dogs[index];
            var target = Nearest(d);
            d.Timer = Math.Max(0, d.Timer - dt);
            double wantX = 0, wantZ = 0;
            double toX = 0, toZ = 0, distance = 0;
            if (target != null)
            {
                toX = target.X - d.X;
                toZ = target.Z - d.Z;
                distance = Math.Sqrt(toX * toX + toZ * toZ);
            }

            switch (d.State)
            {
                case DogState.Idle:
                    if (target != null) Enter(d, DogState.Bark, d.Reaction);
                    break;
                case DogState.Bark:
                    if (target == null) Enter(d, DogState.GoHome);
                    else if (d.Timer <= 0) Enter(d, DogState.Chase);
                    else Face(d, toX, toZ);
                    break;
                case DogState.Chase:
                    if (target == null) { Enter(d, DogState.GoHome); break; }
                    // Dogs don't jump at someone on the way up, and leap higher at someone in the air, so hopping all the way across doesn't work.
                    if (distance < LungeRange && target.VY <= 0.5) { d.High = target.Y > _y + 0.3; Enter(d, DogState.Crouch, CrouchTime); break; }
                    Head(target, d, d.Speed, 0.7, d.Speed, ref wantX, ref wantZ);
                    break;
                case DogState.Crouch:
                    if (target == null) { Enter(d, DogState.GoHome); break; }
                    if (d.Timer > 0 && distance < LungeFrom) break;
                    if (d.Timer > 0) { Head(target, d, d.Speed * CrouchSpeed, 0.3, d.Speed, ref wantX, ref wantZ); break; }
                    // The leap's direction is fixed from here on, so it can be dodged.
                    Head(target, d, LungeSpeed, LungeTime, LungeSpeed, ref wantX, ref wantZ);
                    d.VX = wantX;
                    d.VZ = wantZ;
                    d.Bitten = false;
                    Enter(d, DogState.Lunge, LungeTime);
                    break;
                case DogState.Lunge:
                    if (d.Timer <= 0) Enter(d, DogState.Recover, RecoverTime);
                    break;
                case DogState.Recover:
                    if (d.Timer <= 0) Enter(d, target != null ? DogState.Chase : DogState.GoHome);
                    break;
                case DogState.GoHome:
                    if (target != null) { Enter(d, DogState.Chase); break; }
                    double homeX = d.HomeX - d.X, homeZ = d.HomeZ - d.Z, far = Math.Sqrt(homeX * homeX + homeZ * homeZ);
                    if (far < 0.3) { Enter(d, DogState.Idle); break; }
                    double speed = Math.Min(HomeSpeed, far * 4);
                    wantX = homeX / far * speed;
                    wantZ = homeZ / far * speed;
                    break;
                case DogState.Scared:
                    if (d.Timer <= 0) { Enter(d, target != null ? DogState.Chase : DogState.GoHome); break; }
                    wantX = d.FearX * ScaredSpeed;
                    wantZ = d.FearZ * ScaredSpeed;
                    break;
            }

            if (d.State != DogState.Lunge)
            {
                double dx = wantX - d.VX, dz = wantZ - d.VZ, change = Math.Sqrt(dx * dx + dz * dz), most = Acceleration * dt;
                double k = change <= most ? 1 : most / change;
                d.VX += dx * k;
                d.VZ += dz * k;
            }
            if (d.VX * d.VX + d.VZ * d.VZ > 0.25) Face(d, d.VX, d.VZ);
            d.X += d.VX * dt;
            d.Z += d.VZ * dt;
            StayOn(d);
            double t = 1 - d.Timer / LungeTime;
            d.Y = _y + (d.State == DogState.Lunge ? 4 * (d.High ? HighHop : LungeHop) * t * (1 - t) : 0);
            if (d.State == DogState.Lunge && !d.Bitten) Bite(index, d, bites);
        }

        /// <summary>Velocity towards where the target will be when something moving at closingSpeed gets there.</summary>
        private static void Head(Track target, Dog d, double speed, double mostAhead, double closingSpeed, ref double x, ref double z)
        {
            double toX = target.X - d.X, toZ = target.Z - d.Z;
            double ahead = Math.Min(mostAhead, Math.Sqrt(toX * toX + toZ * toZ) / closingSpeed);
            toX += target.VX * ahead;
            toZ += target.VZ * ahead;
            double length = Math.Sqrt(toX * toX + toZ * toZ);
            x = length < 1e-6 ? d.FaceX * speed : toX / length * speed;
            z = length < 1e-6 ? d.FaceZ * speed : toZ / length * speed;
        }

        private void Bite(int index, Dog d, List<DogBite> bites)
        {
            foreach (var t in _tracks)
            {
                double x = t.X - d.X, z = t.Z - d.Z;
                if (!t.Here || t.Safe > 0 || t.Y > _y + (d.High ? HighBite : BiteHeight) || x * x + z * z > BiteReach * BiteReach) continue;
                t.Safe = BiteGap;
                d.Bitten = true;
                bites.Add(new DogBite
                {
                    TargetId = t.Id, Dog = index, Damage = BiteDamage,
                    Knockback = new Vector3((float)(t.VX * KeepSpeed + d.FaceX * Push), 0, (float)(t.VZ * KeepSpeed + d.FaceZ * Push))
                });
                return;
            }
        }

        private static void Face(Dog d, double x, double z)
        {
            double length = Math.Sqrt(x * x + z * z);
            if (length < 1e-6) return;
            d.FaceX = x / length;
            d.FaceZ = z / length;
        }

        private void KeepApart()
        {
            for (int i = 0; i < _dogs.Count; i++)
                for (int j = i + 1; j < _dogs.Count; j++)
                {
                    Dog a = _dogs[i], b = _dogs[j];
                    double x = b.X - a.X, z = b.Z - a.Z, distance = Math.Sqrt(x * x + z * z);
                    if (distance >= Spacing) continue;
                    double push = (Spacing - distance) / 2;
                    if (distance < 1e-6) { x = 1; z = 0; distance = 1; }
                    a.X -= x / distance * push;
                    a.Z -= z / distance * push;
                    b.X += x / distance * push;
                    b.Z += z / distance * push;
                    StayOn(a);
                    StayOn(b);
                }
        }

        private void StayOn(Dog d)
        {
            double w = Math.Max(0, _halfWidth - EdgeMargin), l = Math.Max(0, _halfLength - EdgeMargin);
            d.X = Math.Min(_x + w, Math.Max(_x - w, d.X));
            d.Z = Math.Min(_z + l, Math.Max(_z - l, d.Z));
        }
    }
}
