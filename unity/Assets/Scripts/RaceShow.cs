using System;
using System.Collections.Generic;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace FootRace
{
    /// <summary>Plays a race's sounds, shows its messages, and draws the things that flash by.</summary>
    public sealed class RaceShow : Show
    {
        private const float FistReach = 4.5f * 0.7f, RingReach = 11;
        private const float BigHit = 50;                         // health
        private const float SoftLanding = 12, HardLanding = 25;  // metres a second: an ordinary jump doesn't shake the picture

        private readonly Sounds _sounds;
        private readonly Hud _hud;
        private readonly HandsView _hands;
        private readonly ModelLibrary _library;
        private readonly Func<Transform> _parent;
        private readonly Runner _runner;
        private readonly Shake _shake;
        private readonly List<Passing> _passing = new List<Passing>();

        private sealed class Passing
        {
            public GameObject Made;
            public float Age, Life;
            public Action<float> Change; // gets how far through it is, 0 to 1
        }

        public RaceShow(Sounds sounds, Hud hud, HandsView hands, ModelLibrary library, Func<Transform> parent, Runner runner, Shake shake)
        {
            _sounds = sounds;
            _hud = hud;
            _hands = hands;
            _library = library;
            _parent = parent;
            _runner = runner;
            _shake = shake;
        }

        public override void Sound(string name) => _sounds.Play(name);
        /// <summary>Words in the game's lettering, for others to match.</summary>
        public TMPro.TMP_Text Label => _hud.Course;

        public override void Note(string title, string text = "") => _hud.Note(title, text);

        public override void Hurt(float amount, bool gone)
        {
            _hud.Flash();
            _shake.Add(gone ? 0.9f : Mathf.Lerp(0.5f, 0.85f, amount / BigHit));
        }

        public override void Landed(float speed)
        {
            _runner.Squash(speed);
            _shake.Add(0.5f * Mathf.InverseLerp(SoftLanding, HardLanding, speed));
        }

        public override void Marker(bool finished) => _hud.Mark(finished);

        public override void Fired(string weapon)
        {
            _hands.Kick();
            _shake.Add(weapon == "sniper" ? 0.5f : weapon == "pistol" ? 0.3f : 0);
        }

        public void Draw(float dt)
        {
            for (int i = _passing.Count - 1; i >= 0; i--)
            {
                var p = _passing[i];
                p.Age += dt / p.Life;
                if (p.Age < 1) { p.Change(p.Age); continue; }
                UnityEngine.Object.Destroy(p.Made);
                _passing.RemoveAt(i);
            }
        }

        private Transform Pass(string name, Vector3 at, float life, Func<Transform, Action<float>> build)
        {
            var made = new GameObject(name).transform;
            made.SetParent(_parent(), false);
            made.position = at;
            var change = build(made);
            change(0);
            _passing.Add(new Passing { Made = made.gameObject, Life = life, Change = change });
            return made;
        }

        // ---------- What flashes by ----------

        public override void Puff(Point feet, string colour, float size = 1) => Pass("Puff", CourseView.ToUnity(feet) + Vector3.up * 0.6f, 0.6f, made =>
        {
            var balls = new List<(Renderer Ball, Vector3 Way)>();
            for (int i = 0; i < 9; i++)
                balls.Add((_library.Shape(PrimitiveType.Sphere, _library.Clear, Color.white, made, Vector3.zero, Vector3.one * 0.44f), new Vector3(Mathf.Sin(i * 0.7f), i % 3 * 0.5f, Mathf.Cos(i * 0.7f))));
            return t =>
            {
                foreach (var (ball, way) in balls)
                {
                    ball.transform.localPosition = way * (0.4f + t * 1.6f * size);
                    ModelLibrary.Paint(ball, ModelLibrary.Colour(colour, 1 - t));
                }
            };
        });

        public override void Beam(Point from, Point to) => Pass("Beam", Vector3.zero, 0.3f, made =>
        {
            var line = Between(CourseView.ToUnity(from), CourseView.ToUnity(to), ModelLibrary.Colour("#a8f0ff", 0.99f), 0.14f, made);
            return t => ModelLibrary.Paint(line, ModelLibrary.Colour("#a8f0ff", 1 - t));
        });

        public override void Tracer(Point from, Point to, bool yours = true) => Pass("Tracer", Vector3.zero, 0.3f, made =>
        {
            Vector3 start = yours && _hands.Barrel is Vector3 barrel ? barrel : CourseView.ToUnity(from), end = CourseView.ToUnity(to);
            // From the scope the line would fill the view, so start it a little way out.
            if (yours && _hud.Scoped) start = Vector3.Lerp(start, end, 0.15f) + Vector3.down * 0.05f;
            var line = Between(start, end, ModelLibrary.Colour("#ffc93c"), 0.05f, made);
            return t => line.widthMultiplier = 0.05f * (1 - t);
        });

        private LineRenderer Between(Vector3 from, Vector3 to, Color colour, float thick, Transform parent)
        {
            var line = _library.Line(colour, thick, parent, 2);
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            return line;
        }

        public override void Flash(Point at, bool yours = true) => Pass("Flash", yours && _hands.Barrel is Vector3 barrel ? barrel : CourseView.ToUnity(at), 0.07f, made =>
        {
            var star = _library.Shape(PrimitiveType.Cube, _library.Glow, ModelLibrary.Colour("#ffc93c"), made, Vector3.zero, Vector3.one * 0.2f).transform;
            star.localRotation = UnityEngine.Random.rotation;
            return t => made.localScale = Vector3.one * (0.6f + t);
        });

        public override void Dust(Point at) => Pass("Dust", CourseView.ToUnity(at), 0.35f, made =>
        {
            var balls = new List<(Transform Ball, Vector3 Way)>();
            for (int i = 0; i < 5; i++)
                balls.Add((_library.Shape(PrimitiveType.Sphere, _library.Glow, ModelLibrary.Colour("#fff4e0"), made, Vector3.zero, Vector3.zero).transform,
                    new Vector3(UnityEngine.Random.value - 0.5f, UnityEngine.Random.value * 0.8f, UnityEngine.Random.value - 0.5f)));
            return t =>
            {
                foreach (var (ball, way) in balls)
                {
                    ball.localPosition = way * (t * 1.6f);
                    ball.localScale = Vector3.one * (0.24f * (1 - t));
                }
            };
        });

        public override void Fist(Point feet, Point way) => Pass("Fist", CourseView.ToUnity(feet) + Vector3.up * 0.7f, 0.4f, made =>
        {
            var ahead = CourseView.ToUnity(way);
            var fist = _library.Put("giant_fist", made, Vector3.zero, Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg);
            return t =>
            {
                float reach = Mathf.Sin(Mathf.Min(1, t * 1.6f) * Mathf.PI / 2);
                fist.localPosition = ahead * (reach * FistReach);
                fist.localScale = Vector3.one * (1 + reach * 1.2f);
            };
        });

        public override void Ring(Point feet) => Pass("Ring", CourseView.ToUnity(feet) + Vector3.up * 0.8f, 0.5f, made =>
        {
            const int points = 48;
            var ring = _library.Line(ModelLibrary.Colour("#ffc93c"), 0.2f, made, points, true);
            return t =>
            {
                for (int i = 0; i < points; i++)
                    ring.SetPosition(i, new Vector3(Mathf.Cos(i * 2 * Mathf.PI / points), 0, Mathf.Sin(i * 2 * Mathf.PI / points)) * (1 + t * RingReach));
                ModelLibrary.Paint(ring, ModelLibrary.Colour("#ffc93c", 1 - t));
            };
        });

        /// <summary>The energy drink's trail.</summary>
        public void Trail(Vector3 at) => Pass("Trail", at, 0.6f, made =>
        {
            var ball = _library.Shape(PrimitiveType.Sphere, _library.Clear, Color.white, made, Vector3.zero, Vector3.one * 0.48f);
            return t =>
            {
                ModelLibrary.Paint(ball, ModelLibrary.Colour("#ff7a1f", 0.8f * (1 - t)));
                made.localScale = Vector3.one * (1 - t * 0.6f);
            };
        });

        /// <summary>A rope that's let go of.</summary>
        public void DropRope(Vector3[] points) => Pass("Rope", Vector3.zero, 0.5f, made =>
        {
            var line = _library.Line(RaceView.RopeColour, RaceView.RopeThick, made, points.Length);
            return t =>
            {
                for (int i = 0; i < points.Length; i++) line.SetPosition(i, points[i] + Vector3.down * (t * t * 2));
                line.widthMultiplier = RaceView.RopeThick * (1 - t);
            };
        });
    }
}
