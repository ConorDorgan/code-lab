using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace;
using FootRace.Core;

namespace GunTests
{
    public sealed class Dummy : IGunTarget
    {
        public string Id { get; set; }
        public Vector3 Position { get; set; }
        public Vector3 Velocity { get; set; }
        public bool Safe { get; set; }
        public float Tall { get; set; } = WeaponRules.RunnerHeight;
    }

    /// <summary>A small world to shoot in: boxes, dummies and a list of what was hit.</summary>
    public sealed class GunRange : IGunWorld
    {
        public readonly List<Dummy> Dummies = new List<Dummy>();
        public readonly List<GunHit> Hits = new List<GunHit>();
        public readonly List<string> Heard = new List<string>();
        private readonly List<(Vector3 Min, Vector3 Max)> _boxes = new List<(Vector3, Vector3)>();
        public readonly Bullets Bullets;

        public GunRange(ulong seed = 1)
        {
            Rng = new Rng(seed);
            Bullets = new Bullets(this);
        }

        public int Ticks;
        public double Time => Ticks * CourseRun.Tick;
        public Rng Rng { get; }
        public Show Show { get; } = new Show();
        public IReadOnlyList<IGunTarget> Targets => Dummies;
        public void Hit(GunHit hit) => Hits.Add(hit);
        public void SoundAt(string name, Vector3 where, double range, float intensity = 1) => Heard.Add(name);

        public GunRange Box(Vector3 min, Vector3 max) { _boxes.Add((min, max)); return this; }
        public GunRange Floor() => Box(new Vector3(-100, -5, -100), new Vector3(100, 0, 100));
        public Dummy Stand(string id, Vector3 at)
        {
            var d = new Dummy { Id = id, Position = at };
            Dummies.Add(d);
            return d;
        }

        public (float Share, Vector3 Normal) Cover(Vector3 from, Vector3 step)
        {
            float share = 1;
            var normal = Vector3.Zero;
            foreach (var (min, max) in _boxes)
            {
                float k = WeaponRules.Cover(from, step, min, max);
                if (k >= share) continue;
                share = k;
                var at = from + step * k;
                float best = float.MaxValue;
                foreach (var (gap, way) in new[] { (at.X - min.X, -Vector3.UnitX), (max.X - at.X, Vector3.UnitX), (at.Y - min.Y, -Vector3.UnitY), (max.Y - at.Y, Vector3.UnitY), (at.Z - min.Z, -Vector3.UnitZ), (max.Z - at.Z, Vector3.UnitZ) })
                    if (Math.Abs(gap) < best && Vector3.Dot(way, step) < 0) { best = Math.Abs(gap); normal = way; }
            }
            return (share, normal);
        }

        /// <summary>One shot with no spread, from someone standing at the middle, looking along +z from `eye`.</summary>
        public HeldGun Shoot(string gun, Vector3 eye, Vector3 way, Vector3? barrel = null)
        {
            var held = new HeldGun(GunCatalog.Get(gun));
            held.Step(new Trigger { Aimed = true }, Time);
            Bullets.Fire("me", held, eye, way, barrel ?? eye + Vector3.Normalize(way) * 0.5f, true);
            return held;
        }

        public void Run(double seconds)
        {
            for (int i = 0; i < seconds * 60; i++) { Ticks++; Bullets.Step(); }
        }

        public float DamageTo(string id) => Hits.Where(h => h.Target == id).Sum(h => h.Damage);
    }
}
