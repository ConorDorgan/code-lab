using System;
using System.Collections.Generic;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace FootRace
{
    /// <summary>Plays a race's sounds, shows its messages, and draws the things that flash by. An arena's is ArenaShow.</summary>
    public class RaceShow : Show
    {
        private const float FistReach = 4.5f * 0.7f, RingReach = 11;
        private const float BigHit = 50;                         // health
        private const float SoftLanding = 12, HardLanding = 25;  // metres a second: an ordinary jump doesn't shake the picture

        private readonly Sounds _sounds;
        private readonly Hud _hud;
        private readonly HandsView _hands;
        private readonly GunView _arms;
        private readonly ModelLibrary _library;
        private readonly Func<Transform> _parent;
        private readonly Runner _runner;
        private readonly Shake _shake;
        private readonly List<Passing> _passing = new List<Passing>();
        private readonly Dictionary<string, Stack<Passing>> _spare = new Dictionary<string, Stack<Passing>>(); // finished with, to use again

        /// <summary>Null in an arena.</summary>
        public CourseView Course;
        public override void Sprang(Block from) => Course.Sprang(from);

        /// <summary>Draws what the big pick-ups do. Null in an arena.</summary>
        public PowersView Powers;

        /// <summary>Something that flashes by. They're used again, because making and removing them all the time causes stutters.</summary>
        private sealed class Passing
        {
            public string Name;
            public Transform Made;
            public Renderer[] Parts;
            public Vector3[] Ways;
            public Vector3 Way;
            public Color Colour;
            public float Age, Life, Size;
            public Action<Passing, float> Change; // gets how far through it is, 0 to 1

            public LineRenderer Line => (LineRenderer)Parts[0];
        }

        public RaceShow(Sounds sounds, Hud hud, HandsView hands, ModelLibrary library, Func<Transform> parent, Runner runner, Shake shake, GunView arms)
        {
            _arms = arms;
            _sounds = sounds;
            _hud = hud;
            _hands = hands;
            _library = library;
            _parent = parent;
            _runner = runner;
            _shake = shake;
        }

        public override void Sound(string name) => _sounds.Play(name);
        public override void Sound(string name, float intensity) => _sounds.Play(name, intensity);
        public override void SoundAt(string name, Point where, float range, float intensity = 1f) => _sounds.PlayAt(name, CourseView.ToUnity(where), range, intensity);
        public Sounds Speaker => _sounds;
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

        public override void Smacked()
        {
            _hands.Smacked();
            _arms.Smacked();
            _shake.Raise(0.4f);
        }

        public override void Struck(Strike strike) => Powers?.Struck(strike);
        public override void Boom(Point at, float reach) => Powers?.Burst(CourseView.ToUnity(at), reach);
        public void Shake(float amount) => _shake.Raise(amount);

        public override void Lassoed() => _shake.Raise(0.3f);

        public override void Fired(string weapon)
        {
            _hands.Kick();
            _arms.Kick(weapon == "sniper" ? 1.6f : weapon == "pistol" ? 0.9f : 0.4f);
            _shake.Add(weapon == "sniper" ? 0.5f : weapon == "pistol" ? 0.3f : 0);
        }

        /// <summary>Makes one of everything that flashes by, in a row from here. Call Clear to put them away.</summary>
        public void ShowAll(Point at)
        {
            Puff(at, "#ffffff");
            Dust(at);
            Trail(CourseView.ToUnity(at));
            Flash(at, false);
            Ring(at);
            Fist(at, Point.UnitZ);
            Tracer(at, at + Point.UnitX, false);
            Beam(at, at + Point.UnitX);
        }

        /// <summary>Puts away whatever is flashing by, to be used again.</summary>
        public void Clear() => Draw(float.PositiveInfinity);

        public void Draw(float dt)
        {
            for (int i = _passing.Count - 1; i >= 0; i--)
            {
                var p = _passing[i];
                p.Age += dt / p.Life;
                if (p.Age < 1) { p.Change(p, p.Age); continue; }
                p.Made.gameObject.SetActive(false);
                _spare[p.Name].Push(p);
                _passing.RemoveAt(i);
            }
        }

        /// <summary>One that's finished with, or a new one with the parts that build gives it. Set it up, then call Go.</summary>
        private Passing Pass(string name, Vector3 at, float life, Func<Transform, Renderer[]> build)
        {
            if (!_spare.TryGetValue(name, out var spare)) _spare[name] = spare = new Stack<Passing>();
            Passing p;
            if (spare.Count > 0) p = spare.Pop();
            else
            {
                var made = new GameObject(name).transform;
                made.SetParent(_parent(), false);
                p = new Passing { Name = name, Made = made, Parts = build(made) };
                p.Ways = new Vector3[p.Parts.Length];
            }
            p.Made.position = at;
            p.Life = life;
            p.Age = 0;
            return p;
        }

        private void Go(Passing p, Action<Passing, float> change)
        {
            p.Change = change;
            change(p, 0);
            p.Made.gameObject.SetActive(true);
            _passing.Add(p);
        }

        private Renderer[] Balls(int count, Material material, float size, Transform parent)
        {
            var balls = new Renderer[count];
            for (int i = 0; i < count; i++) balls[i] = _library.Shape(PrimitiveType.Sphere, material, Color.white, parent, Vector3.zero, Vector3.one * size);
            return balls;
        }

        // ---------- What flashes by ----------

        public override void Puff(Point feet, string colour, float size = 1)
        {
            var p = Pass("Puff", CourseView.ToUnity(feet) + Vector3.up * 0.6f, 0.6f, made => Balls(9, _library.Clear, 0.44f, made));
            for (int i = 0; i < p.Ways.Length; i++) p.Ways[i] = new Vector3(Mathf.Sin(i * 0.7f), i % 3 * 0.5f, Mathf.Cos(i * 0.7f));
            p.Colour = ModelLibrary.Colour(colour);
            p.Size = size;
            Go(p, (q, t) =>
            {
                for (int i = 0; i < q.Parts.Length; i++)
                {
                    q.Parts[i].transform.localPosition = q.Ways[i] * (0.4f + t * 1.6f * q.Size);
                    ModelLibrary.Paint(q.Parts[i], Faded(q.Colour, 1 - t));
                }
            });
        }

        /// <summary>Blobs of lava leap up and fall back, with a hot ring spreading over the surface.</summary>
        public override void Burned(Point at)
        {
            Splash(at);
            _shake.Add(0.45f);
        }

        public void Splash(Point at)
        {
            var p = Pass("Splash", CourseView.ToUnity(at), 0.9f, made => Balls(16, _library.Glow, 0.5f, made));
            for (int i = 0; i < p.Ways.Length; i++)
            {
                float turn = i * 2.4f, luck = Mathf.Repeat(i * i * 0.37f + i * 0.11f, 1);
                p.Ways[i] = new Vector3(Mathf.Sin(turn) * (1.2f + 2.6f * luck), 6 + 5 * (1 - luck), Mathf.Cos(turn) * (1.2f + 2.6f * luck));
                ModelLibrary.Paint(p.Parts[i], ModelLibrary.Colour(i % 3 == 0 ? "#ffd84a" : i % 3 == 1 ? "#ff8a1c" : "#f2500f"));
            }
            Go(p, (q, t) =>
            {
                float s = t * q.Life;
                for (int i = 0; i < q.Parts.Length; i++)
                {
                    q.Parts[i].transform.localPosition = q.Ways[i] * s + Vector3.down * (11 * s * s);
                    q.Parts[i].transform.localScale = Vector3.one * ((0.2f + 0.1f * (i % 5)) * (1 - 0.7f * t));
                }
            });
            var ring = Line("Lava Ring", 0.7f, "#ffc24a", 0.9f, 0.3f, 33, true);
            Go(ring, (q, t) =>
            {
                for (int i = 0; i < 33; i++)
                    q.Line.SetPosition(i, CourseView.ToUnity(at) + new Vector3(Mathf.Sin(i * Mathf.PI / 16), 0, Mathf.Cos(i * Mathf.PI / 16)) * (0.6f + 4.5f * t) + Vector3.up * 0.35f);
                ModelLibrary.Paint(q.Line, Faded(q.Colour, 0.9f * (1 - t)));
            });
        }

        private static Color Faded(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, alpha);

        public override void Beam(Point from, Point to)
        {
            var p = Line("Beam", 0.3f, "#a8f0ff", 0.99f, 0.14f, 2);
            Between(p.Line, CourseView.ToUnity(from), CourseView.ToUnity(to));
            Go(p, (q, t) => ModelLibrary.Paint(q.Line, Faded(q.Colour, 1 - t)));
        }

        public override void Tracer(Point from, Point to, bool yours = true)
        {
            Vector3 start = yours && _hands && _hands.Barrel is Vector3 barrel ? barrel : CourseView.ToUnity(from), end = CourseView.ToUnity(to);
            // From the scope the line would fill the view, so start it a little way out.
            if (yours && _hud.Scoped) start = Vector3.Lerp(start, end, 0.15f) + Vector3.down * 0.05f;
            var p = Line("Tracer", 0.3f, "#ffc93c", 1, 0.05f, 2);
            Between(p.Line, start, end);
            Go(p, (q, t) => q.Line.widthMultiplier = 0.05f * (1 - t));
        }

        private Passing Line(string name, float life, string colour, float alpha, float thick, int points, bool loop = false)
        {
            var c = ModelLibrary.Colour(colour, alpha);
            var p = Pass(name, Vector3.zero, life, made => new Renderer[] { _library.Line(c, thick, made, points, loop) });
            p.Colour = c;
            return p;
        }

        private static void Between(LineRenderer line, Vector3 from, Vector3 to)
        {
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }

        public override void Flash(Point at, bool yours = true)
        {
            var p = Pass("Flash", yours && _hands && _hands.Barrel is Vector3 barrel ? barrel : CourseView.ToUnity(at), 0.07f,
                made => new[] { _library.Shape(PrimitiveType.Cube, _library.Glow, ModelLibrary.Colour("#ffc93c"), made, Vector3.zero, Vector3.one * 0.2f) });
            p.Parts[0].transform.localRotation = UnityEngine.Random.rotation;
            Go(p, (q, t) => q.Made.localScale = Vector3.one * (0.6f + t));
        }

        public override void Dust(Point at)
        {
            var p = Pass("Dust", CourseView.ToUnity(at), 0.35f, made =>
            {
                var balls = Balls(5, _library.Glow, 0, made);
                foreach (var ball in balls) ModelLibrary.Paint(ball, ModelLibrary.Colour("#fff4e0"));
                return balls;
            });
            for (int i = 0; i < p.Ways.Length; i++) p.Ways[i] = new Vector3(UnityEngine.Random.value - 0.5f, UnityEngine.Random.value * 0.8f, UnityEngine.Random.value - 0.5f);
            Go(p, (q, t) =>
            {
                for (int i = 0; i < q.Parts.Length; i++)
                {
                    var ball = q.Parts[i].transform;
                    ball.localPosition = q.Ways[i] * (t * 1.6f);
                    ball.localScale = Vector3.one * (0.24f * (1 - t));
                }
            });
        }

        public override void Fist(Point feet, Point way)
        {
            var p = Pass("Fist", CourseView.ToUnity(feet) + Vector3.up * 0.7f, 0.4f, made =>
            {
                _library.Put("giant_fist", made, Vector3.zero);
                return new Renderer[0];
            });
            p.Way = CourseView.ToUnity(way);
            p.Made.GetChild(0).localRotation = Quaternion.Euler(0, Mathf.Atan2(p.Way.x, p.Way.z) * Mathf.Rad2Deg, 0);
            Go(p, (q, t) =>
            {
                float reach = Mathf.Sin(Mathf.Min(1, t * 1.6f) * Mathf.PI / 2);
                var fist = q.Made.GetChild(0);
                fist.localPosition = q.Way * (reach * FistReach);
                fist.localScale = Vector3.one * (1 + reach * 1.2f);
            });
        }

        public override void Ring(Point feet, float reach = RingReach)
        {
            const int points = 48;
            bool horn = reach >= RingReach; // or else a bounce, along the ground
            var p = Line("Ring", 0.5f, horn ? "#ffc93c" : "#3fa7f5", 1, 0.2f, points, true);
            p.Size = reach;
            p.Made.position = CourseView.ToUnity(feet) + Vector3.up * (horn ? 0.8f : 0.15f);
            Go(p, (q, t) =>
            {
                for (int i = 0; i < points; i++)
                    q.Line.SetPosition(i, new Vector3(Mathf.Cos(i * 2 * Mathf.PI / points), 0, Mathf.Sin(i * 2 * Mathf.PI / points)) * (1 + t * (q.Size - (q.Size >= RingReach ? 0 : 1))));
                ModelLibrary.Paint(q.Line, Faded(q.Colour, 1 - t));
            });
        }

        /// <summary>The energy drink's trail.</summary>
        public void Trail(Vector3 at)
        {
            var p = Pass("Trail", at, 0.6f, made => Balls(1, _library.Clear, 0.48f, made));
            Go(p, (q, t) =>
            {
                ModelLibrary.Paint(q.Parts[0], ModelLibrary.Colour("#ff7a1f", 0.8f * (1 - t)));
                q.Made.localScale = Vector3.one * (1 - t * 0.6f);
            });
        }

        /// <summary>A rope that's let go of.</summary>
        public void DropRope(Vector3[] points)
        {
            var p = Pass("Rope", Vector3.zero, 0.5f, made => new Renderer[] { _library.Line(RaceView.RopeColour, RaceView.RopeThick, made, points.Length) });
            p.Ways = points;
            Go(p, (q, t) =>
            {
                for (int i = 0; i < q.Ways.Length; i++) q.Line.SetPosition(i, q.Ways[i] + Vector3.down * (t * t * 2));
                q.Line.widthMultiplier = RaceView.RopeThick * (1 - t);
            });
        }
    }
}
