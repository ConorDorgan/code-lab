using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Everything shots do that's seen: rockets, bolts and discs in the air, tracers, sparks, marks on walls and blasts. It reads Bullets.Flying and
    /// Bullets.Marks, so nothing else has to tell it about them.
    /// </summary>
    public sealed class BulletsView : MonoBehaviour
    {
        private const float Tick = (float)CourseRun.Tick;
        private const string White = "#fffbe8", Smoke = "#59607a", Wisp = "~#c9cede", Soot = "#2a2d44";

        public ModelLibrary Library;
        /// <summary>What it's seen through. The main camera if it isn't set.</summary>
        public Camera Camera;
        /// <summary>Where the player's own barrel is drawn, from GunView or GunInHand. Set it every frame before Draw, and their shots come out of it.</summary>
        public Vector3? YourBarrel;

        private sealed class Flyer
        {
            public string Kind;
            public Transform Body;
            public TrailRenderer Trail;
            public LineRenderer Rope;
            public Vector3 Off, From; // from where the rules have it to where it's drawn at first, and where a rope is tied
            public float Age;
            public int Id;
            public bool Seen;
        }

        private sealed class Boom
        {
            public Renderer Ball;
            public Color Colour;
            public float Age, Size;
        }

        private readonly Dictionary<int, Flyer> _flyers = new Dictionary<int, Flyer>();
        private readonly Dictionary<string, Stack<Flyer>> _spare = new Dictionary<string, Stack<Flyer>>();
        private readonly List<int> _gone = new List<int>();
        private readonly List<Boom> _booms = new List<Boom>();
        private Specks _specks;

        // Shots light up what's round them, and a barrel that has been busy smokes for a moment.
        private const int Glows = 4; // as many as Arena.shader has
        private const float GlowTime = 0.07f, GlowBright = 1.1f, SmokesFrom = 0.4f;
        private static readonly int ShotAt = Shader.PropertyToID("_ShotAt"), ShotColour = Shader.PropertyToID("_ShotColour");
        private readonly Vector4[] _glows = new Vector4[Glows], _colours = new Vector4[Glows]; // where, and how bright it is now
        private int _nextGlow;
        private bool _lit;
        private float _heat, _sinceShot = 9, _wisp;

        private void Shot(GunDef gun, Vector3 at, Vector3 way, bool yours)
        {
            if (gun.Kind == GunKind.Melee) return;
            if (yours)
            {
                _sinceShot = 0;
                if (gun.Flash) _heat = Mathf.Min(3, _heat + 0.15f + gun.Shove * 0.4f);
            }
            if (!gun.Flash || !Comfort.Flashes) return;
            int i = _nextGlow = (_nextGlow + 1) % Glows;
            _glows[i] = at + way * 0.3f;
            _glows[i].w = GlowBright * Mathf.Lerp(0.6f, 1.5f, gun.Shove / 2);
            _colours[i] = Color.Lerp(ModelLibrary.Colour(gun.Colour), new Color(1, 0.8f, 0.5f), 0.5f).linear;
            _lit = true;
        }

        private void Glow(float dt)
        {
            if (_lit)
            {
                Shader.SetGlobalVectorArray(ShotAt, _glows);
                Shader.SetGlobalVectorArray(ShotColour, _colours);
                _lit = false;
                for (int i = 0; i < Glows; i++)
                {
                    if (_glows[i].w <= 0) continue;
                    _glows[i].w = Mathf.Max(0, _glows[i].w - dt * GlowBright / GlowTime);
                    _lit = true; // once more after the last, to put it out
                }
            }
            _sinceShot += dt;
            _heat = Mathf.Max(0, _heat - dt * 1.6f);
            if (_sinceShot < 0.12f || _heat < SmokesFrom || !(YourBarrel is Vector3 barrel) || (_wisp -= dt) > 0) return;
            _wisp = 0.02f;
            _specks.Blob(Wisp, barrel, Vector3.up * 0.3f + Random.insideUnitSphere * 0.05f, 0.022f, 0.6f, 1, -0.25f, 0.05f);
        }

        public void Draw(Bullets bullets, float part, float dt)
        {
            if (!Camera) Camera = Camera.main;
            if (_specks == null)
            {
                transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // the specks are placed in the world
                _specks = new Specks(Library, transform);
            }
            foreach (var mark in bullets.Marks) Show(mark);
            bullets.Marks.Clear();
            Glow(dt);

            foreach (var flyer in _flyers.Values) flyer.Seen = false;
            for (int i = 0; i < bullets.Flying.Count; i++) Fly(bullets.Flying[i], part, dt);
            _gone.Clear();
            foreach (var pair in _flyers) if (!pair.Value.Seen) _gone.Add(pair.Key);
            foreach (int id in _gone) PutAway(id);

            for (int i = 0; i < _booms.Count; i++) DrawBoom(_booms[i], dt);
            var eye = Camera ? Camera.transform : transform;
            _specks.Draw(dt, eye.position, eye.rotation);
        }

        /// <summary>Takes everything away, for a new round.</summary>
        public void Clear()
        {
            _gone.Clear();
            _gone.AddRange(_flyers.Keys);
            foreach (int id in _gone) PutAway(id);
            foreach (var boom in _booms) { boom.Age = 1; boom.Ball.gameObject.SetActive(false); }
            _specks?.Clear();
            _heat = 0;
            System.Array.Clear(_glows, 0, Glows);
            _lit = true;
        }

        // ---------- In the air ----------

        private void Fly(Bolt bolt, float part, float dt)
        {
            if (!_flyers.TryGetValue(bolt.Id, out var flyer)) flyer = _flyers[bolt.Id] = TakeOut(bolt);
            flyer.Seen = true;
            flyer.Age += dt;
            var way = CourseView.ToUnity(bolt.Way);
            var at = CourseView.ToUnity(bolt.At);
            if (!bolt.Stuck) at -= way * (Tick * (1 - part));
            at += flyer.Off * Mathf.Exp(-14 * flyer.Age); // from the drawn barrel on to its real path
            var turn = flyer.Body.rotation;
            var gun = bolt.Gun;
            if (gun.Bolt == "shot_disc") turn = Quaternion.LookRotation(Flat(way), Vector3.up) * Quaternion.Euler(0, flyer.Age * 1400, 0);
            else if (gun.Bounces > 0) turn = Quaternion.AngleAxis(way.magnitude * 45 * dt, Vector3.Cross(Vector3.up, Flat(way))) * turn;
            else if (!bolt.Stuck && way.sqrMagnitude > 0.01f) turn = Quaternion.LookRotation(way) * (gun.BlastRadius > 0 ? Quaternion.Euler(0, 0, flyer.Age * 400) : Quaternion.identity);
            flyer.Body.SetPositionAndRotation(at, turn);

            if (gun.Bolt == null && gun.BlastRadius > 0) // a bubble grows, and wobbles
            {
                float size = gun.BoltSize * Mathf.Min(1, 0.35f + flyer.Age * 4), wobble = 0.08f * Mathf.Sin(flyer.Age * 11 + bolt.Id);
                flyer.Body.localScale = new Vector3(size * (1 + wobble), size * (1 - wobble), size * (1 + wobble));
            }
            if (gun.Bolt == "shot_rocket" && dt > 0)
            {
                var back = at - way.normalized * 0.2f;
                _specks.Blob(Smoke, back, Random.insideUnitSphere * 0.5f, 0.10f, 0.55f, 2, -0.6f, 0.26f);
                _specks.Blob("#ffc93c", back, Random.insideUnitSphere * 0.4f, 0.17f, 0.12f);
            }
            if (flyer.Rope)
            {
                flyer.Rope.enabled = flyer.Age < 0.7f;
                if (bolt.Yours && YourBarrel is Vector3 barrel) flyer.From = barrel;
                flyer.Rope.SetPosition(0, flyer.From);
                flyer.Rope.SetPosition(1, at - turn * Vector3.forward * 0.28f);
            }
        }

        private static Vector3 Flat(Vector3 way)
        {
            way.y = 0;
            return way.sqrMagnitude < 1e-4f ? Vector3.forward : way.normalized;
        }

        private Flyer TakeOut(Bolt bolt)
        {
            var gun = bolt.Gun;
            if (!_spare.TryGetValue(gun.Id, out var spare)) _spare[gun.Id] = spare = new Stack<Flyer>();
            var flyer = spare.Count > 0 ? spare.Pop() : Make(gun);
            flyer.Age = 0;
            flyer.Id = bolt.Id;
            var at = CourseView.ToUnity(bolt.At) - CourseView.ToUnity(bolt.Way) * bolt.Age;
            var barrel = bolt.Yours && YourBarrel is Vector3 yours ? yours : CourseView.ToUnity(bolt.Barrel);
            flyer.From = barrel;
            flyer.Off = Vector3.Distance(barrel, at) < 2.5f ? barrel - at : Vector3.zero;
            flyer.Body.position = at + flyer.Off;
            flyer.Body.gameObject.SetActive(true);
            if (flyer.Trail) flyer.Trail.Clear();
            return flyer;
        }

        private Flyer Make(GunDef gun)
        {
            var flyer = new Flyer { Kind = gun.Id };
            var body = flyer.Body = new GameObject(gun.Name).transform;
            body.SetParent(transform, false);
            if (gun.Bolt != null) Library.Put(gun.Bolt, body, Vector3.zero);
            else
            {
                bool bubble = gun.BlastRadius > 0;
                if (!bubble) body.localScale = Vector3.one * gun.BoltSize;
                Library.Shape(PrimitiveType.Sphere, bubble ? Library.Clear : Library.Solid, ModelLibrary.Colour(gun.Colour, bubble ? 0.45f : 1), body, Vector3.zero, Vector3.one);
                if (bubble) Library.Shape(PrimitiveType.Sphere, Library.Glow, Color.white, body, new Vector3(-0.2f, 0.24f, -0.2f), Vector3.one * 0.16f);
            }
            if (gun.StickTime > 1.8f) flyer.Rope = Library.Line(ModelLibrary.Colour("#fff3da"), 0.025f, body, 2);
            else if (gun.Bolt != "shot_rocket" && gun.BoltSize < 0.3f)
            {
                var trail = flyer.Trail = body.gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial = Library.Glow;
                trail.time = gun.Bolt == "shot_staple" ? 0.05f : 0.16f;
                trail.widthCurve = AnimationCurve.Linear(0, 1, 1, 0);
                trail.widthMultiplier = gun.Bolt == "shot_disc" ? 0.1f : gun.Bolt == "shot_staple" ? 0.03f : 0.09f;
                trail.minVertexDistance = 0.15f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ModelLibrary.Paint(trail, ModelLibrary.Colour(gun.Colour));
            }
            return flyer;
        }

        private void PutAway(int id)
        {
            var flyer = _flyers[id];
            _flyers.Remove(id);
            flyer.Body.gameObject.SetActive(false);
            _spare[flyer.Kind].Push(flyer);
        }

        // ---------- What shots do ----------

        private void Show(in GunMark mark)
        {
            var gun = mark.Gun;
            Vector3 at = CourseView.ToUnity(mark.At), to = CourseView.ToUnity(mark.To);
            switch (mark.Kind)
            {
                case MarkKind.Shot:
                    Shot(gun, mark.Yours && YourBarrel is Vector3 own ? own : at, to.normalized, mark.Yours);
                    break;
                case MarkKind.Trail:
                    Trail(gun, mark.Yours && YourBarrel is Vector3 barrel ? barrel : at, to, mark.Yours);
                    break;
                case MarkKind.Wall:
                    if (gun.StickTime <= 0) _specks.Mark(Soot, at, to, gun.Pellets > 1 ? 0.07f : 0.11f, 5);
                    int chips = gun.Pellets > 1 ? 2 : 4;
                    for (int i = 0; i < chips; i++) _specks.Blob("#fff4e0", at, (to * 0.6f + Random.insideUnitSphere * 0.9f) * Random.Range(1.2f, 3), 0.075f, 0.28f, 3, 7);
                    if (gun.Pellets == 1) for (int i = 0; i < 3; i++) _specks.Spark(gun.Colour, at, (to + Random.insideUnitSphere * 0.8f) * Random.Range(3, 7f), 0.025f, 0.18f, 3, 6);
                    break;
                case MarkKind.Body:
                    for (int i = gun.Pellets > 1 ? 2 : 5; i > 0; i--) _specks.Blob(gun.Colour, at, (to + Random.insideUnitSphere) * Random.Range(1.5f, 3.5f), 0.12f, 0.3f, 2, 6);
                    _specks.Blob(White, at, Vector3.zero, gun.Kind == GunKind.Melee ? 0.28f : 0.2f, 0.07f);
                    break;
                case MarkKind.Bounce:
                    _specks.Mark(gun.Colour, at, to, 0.3f, 0.16f);
                    for (int i = 0; i < 4; i++) _specks.Spark(gun.Colour, at, (to * 0.6f + Random.insideUnitSphere) * 4, 0.03f, 0.2f, 4);
                    break;
                case MarkKind.Blast:
                    Blast(gun, at, to.magnitude);
                    break;
            }
        }

        private void Trail(GunDef gun, Vector3 from, Vector3 to, bool yours)
        {
            float far = Vector3.Distance(from, to);
            if (far < 1.5f) return;
            if (gun.Mode == FireMode.Charge) // a jet of steam
            {
                _specks.Dash(gun.Colour, from, to, 0.16f, 0.26f, true);
                _specks.Dash(White, from, to, 0.07f, 0.20f, true);
                for (float d = 0.5f; d < far && d < 24; d += 1.6f) _specks.Blob(White, Vector3.Lerp(from, to, d / far), Random.insideUnitSphere * 0.7f, 0.10f, 0.5f, 2, -1, 0.16f);
                return;
            }
            if (gun.Kind == GunKind.Sniper) { _specks.Dash(gun.Colour, from, to, gun.Scope ? yours ? 0.02f : 0.07f : 0.04f, gun.Scope ? yours ? 0.16f : 0.35f : 0.12f, true); return; }
            _specks.Dash(gun.Colour, from, to, gun.Pellets > 1 ? 0.025f : yours ? 0.035f : 0.05f, Mathf.Clamp(far / 330, 0.045f, 0.16f));
        }

        private void Blast(GunDef gun, Vector3 at, float reach)
        {
            if (reach < 2) // a bubble bursting
            {
                for (int i = 0; i < 9; i++) _specks.Spark(gun.Colour, at, Random.onUnitSphere * 5, 0.05f, 0.16f, 5);
                _specks.Blob(White, at, Vector3.zero, 0.35f, 0.08f);
                return;
            }
            var boom = _booms.Find(Finished);
            if (boom == null)
            {
                boom = new Boom { Ball = Library.Shape(PrimitiveType.Sphere, Library.Faint, Color.white, transform, Vector3.zero, Vector3.one) };
                _booms.Add(boom);
            }
            boom.Age = 0;
            boom.Size = reach * 2;
            boom.Colour = ModelLibrary.Colour(gun.Colour);
            boom.Ball.transform.position = at;
            boom.Ball.gameObject.SetActive(true);

            _specks.Blob(White, at, Vector3.zero, reach * 0.9f, 0.13f);
            for (int i = 0; i < 16; i++)
            {
                var way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * 0.9f + 0.1f;
                _specks.Blob(i % 2 == 0 ? gun.Colour : "#ffc93c", at, way * (reach * Random.Range(2.2f, 4.5f)), reach * 0.16f, Random.Range(0.3f, 0.5f), 4, 2);
                if (i < 9) _specks.Blob(Smoke, at + way * (reach * 0.2f), way * reach + Vector3.up * 1.3f, reach * 0.12f, Random.Range(0.7f, 1.1f), 3, -1.2f, reach * 0.14f);
                if (i < 12) _specks.Spark(White, at, way * (reach * 6), 0.06f, 0.3f, 3, 8);
            }
        }

        private static readonly System.Predicate<Boom> Finished = b => b.Age >= 1;

        /// <summary>A shell as wide as the blast reaches, so it can be seen how far that is.</summary>
        private static void DrawBoom(Boom boom, float dt)
        {
            if (boom.Age >= 1) return;
            boom.Age += dt / 0.28f;
            if (boom.Age >= 1) { boom.Ball.gameObject.SetActive(false); return; }
            float left = 1 - boom.Age;
            boom.Ball.transform.localScale = Vector3.one * (boom.Size * (1 - left * left * left));
            boom.Colour.a = 0.42f * left;
            ModelLibrary.Paint(boom.Ball, boom.Colour);
        }
    }
}
