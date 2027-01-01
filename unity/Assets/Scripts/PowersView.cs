using System;
using System.Collections.Generic;
using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Draws the big pick-ups: the storm and its bolts, meteors, the chicken, the potato, shockwaves, rockets and mirrors. The rules are in Race/Powers.
    /// What shows where something will land is always the size of what it hits.
    /// </summary>
    public sealed class PowersView
    {
        private const float CloudUp = 4.3f, CloudAhead = 3.4f, CloudSize = 0.34f, Arrives = 0.5f;
        private const float CloudLeaves = 0.7f, BoltTime = 0.3f, Jitter = 0.045f, FlashTime = 0.35f;
        private const float MeteorFalls = 0.85f, MeteorSize = 1.35f, ChickenSize = 1.7f;
        private const int BoltPoints = 11, Strands = 3, Slabs = 12, RingPoints = 40, Lights = 3;
        private const string White = "#ffffff", Electric = "#ffe66b", Sky = "#9fd8ff", Hot = "#ff6a2b", Gold = "#ffc93c", Smoke = "#cfd3dc", Dark = "#4a4e63";

        private readonly Race _race;
        private readonly ModelLibrary _library;
        private readonly Transform _parent;
        private readonly RaceShow _show;
        private readonly Func<Racer, Vector3> _whereShown;
        private readonly Specks _specks;
        private readonly Dictionary<Strike, Marked> _marks = new Dictionary<Strike, Marked>();
        private readonly Dictionary<object, Transform> _things = new Dictionary<object, Transform>();
        private readonly Dictionary<Surge, List<Transform>> _ridges = new Dictionary<Surge, List<Transform>>();
        private readonly Dictionary<Racer, Transform> _rockets = new Dictionary<Racer, Transform>(), _mirrors = new Dictionary<Racer, Transform>();
        private readonly List<Bolt> _bolts = new List<Bolt>();
        private readonly Light[] _lights = new Light[Lights];
        private readonly float[] _lit = new float[Lights];
        private readonly List<(Transform Cloud, float Left)> _leaving = new List<(Transform, float)>();
        private readonly List<object> _gone = new List<object>();
        private readonly HashSet<object> _now = new HashSet<object>();
        private int _light;
        private float _tick, _puffs;
        private bool _puff;

        private static Mesh _ring, _disc;

        /// <summary>A circle on the ground, what's filling it, and the rock on its way.</summary>
        private sealed class Marked
        {
            public Transform Whole, Fill, Rock;
            public Renderer Edge, Inside, Beam;
        }

        private sealed class Bolt
        {
            public LineRenderer[] Lines;
            public Vector3 From, To;
            public float Age, Next;
        }

        public PowersView(Race race, ModelLibrary library, Transform parent, RaceShow show, Func<Racer, Vector3> whereShown)
        {
            _race = race;
            _library = library;
            _parent = parent;
            _show = show;
            _whereShown = whereShown;
            _specks = new Specks(library, parent);
            for (int i = 0; i < Lights; i++)
            {
                _lights[i] = new GameObject("Power Light").AddComponent<Light>();
                _lights[i].transform.SetParent(parent, false);
                _lights[i].type = LightType.Point;
                _lights[i].range = 26;
                _lights[i].enabled = false;
            }
            show.Powers = this;
        }

        public void Draw(float dt, Camera camera)
        {
            _puff = (_puffs -= dt) <= 0; // trails are the same at any frame rate
            if (_puff) _puffs = 0.025f;
            var powers = _race.Powers;
            Tidy(powers);
            foreach (var b in powers.Barrages) if (b.Item == Loot.Storm) Cloud(b, dt);
            foreach (var s in powers.Strikes) Mark(s);
            foreach (var h in powers.Hunters) Chicken(h);
            Potatoes(powers, dt);
            foreach (var w in powers.Surges) Wave(w);
            foreach (var r in _race.All)
            {
                if (r is DogBody) continue;
                Ride(r);
                Mirror(r);
            }
            Leave(dt);
            Bolts(dt);
            for (int i = 0; i < Lights; i++)
            {
                if (!_lights[i].enabled) continue;
                _lit[i] -= dt / FlashTime;
                if (_lit[i] <= 0) { _lights[i].enabled = false; continue; }
                _lights[i].intensity = _lit[i] * _lit[i] * (Comfort.Flashes ? 60 : 12);
            }
            _specks.Draw(dt, camera.transform.position, camera.transform.rotation);
        }

        /// <summary>Puts away whatever belongs to something that's over.</summary>
        private void Tidy(Powers powers)
        {
            if (_marks.Count + _things.Count + _ridges.Count == 0) return;
            _now.Clear();
            _gone.Clear();
            foreach (var x in powers.Strikes) _now.Add(x);
            foreach (var x in powers.Barrages) _now.Add(x);
            foreach (var x in powers.Hunters) _now.Add(x);
            foreach (var x in powers.Spuds) _now.Add(x);
            foreach (var x in powers.Surges) _now.Add(x);
            foreach (var x in _marks.Keys) if (!_now.Contains(x)) _gone.Add(x);
            foreach (var x in _things.Keys) if (!_now.Contains(x)) _gone.Add(x);
            foreach (var x in _ridges.Keys) if (!_now.Contains(x)) _gone.Add(x);
            foreach (var x in _gone)
            {
                if (x is Strike s) { UnityEngine.Object.Destroy(_marks[s].Whole.gameObject); _marks.Remove(s); }
                else if (x is Surge w) { foreach (var ridge in _ridges[w]) UnityEngine.Object.Destroy(ridge.gameObject); _ridges.Remove(w); }
                else
                {
                    if (x is Barrage) _leaving.Add((_things[x], CloudLeaves)); else UnityEngine.Object.Destroy(_things[x].gameObject);
                    _things.Remove(x);
                }
            }
        }

        private Transform Thing(object key, string model, float size) => _things.TryGetValue(key, out var made) ? made : _things[key] = _library.Put(model, _parent, Vector3.zero, 0, size);

        private static Vector3 Around(float most) => UnityEngine.Random.insideUnitSphere * most;

        // ---------- The storm ----------

        /// <summary>It hangs a little ahead of them, where they can see it, and rains.</summary>
        private void Cloud(Barrage b, float dt)
        {
            var cloud = Thing(b, "storm_cloud", CloudSize);
            float age = (float)(_race.Run.Time - b.Began), left = (float)(b.Ends - _race.Run.Time);
            var at = CloudOver(b) + Vector3.up * (Mathf.Sin(Time.time * 2.3f) * 0.12f);
            cloud.position = at;
            float size = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / Arrives)) * Mathf.Clamp01(left / 0.3f + 0.2f);
            cloud.localScale = Vector3.one * (CloudSize * size * (1 + 0.04f * Mathf.Sin(Time.time * 9)));
            cloud.rotation = Quaternion.Euler(0, 180 + Mathf.Sin(Time.time * 1.6f) * 14, Mathf.Sin(Time.time * 2.1f) * 3); // it glares back at them
            if (!_puff) return;
            for (int i = 0; i < 2; i++) _specks.Spark(Sky, at + new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), -0.8f, UnityEngine.Random.Range(-0.8f, 0.8f)), new Vector3(0, -15, 0), 0.035f, 0.3f);
            if (UnityEngine.Random.value < 0.12f) _specks.Spark(Electric, at + Around(1.3f), Around(7), 0.06f, 0.15f);
        }

        /// <summary>Its work done, a cloud drifts up and shrinks away.</summary>
        private void Leave(float dt)
        {
            for (int i = _leaving.Count - 1; i >= 0; i--)
            {
                var (cloud, left) = _leaving[i];
                left -= dt;
                _leaving[i] = (cloud, left);
                cloud.position += Vector3.up * (4 * dt);
                cloud.localScale = Vector3.one * (CloudSize * Mathf.SmoothStep(0, 1, left / CloudLeaves));
                if (left > 0) continue;
                UnityEngine.Object.Destroy(cloud.gameObject);
                _leaving.RemoveAt(i);
            }
        }

        private static Vector3 CloudOver(Barrage b) => CourseView.ToUnity(b.At) + new Vector3(0, CloudUp, CloudAhead);

        // ---------- Where things land ----------

        private void Mark(Strike s)
        {
            if (!_marks.TryGetValue(s, out var m)) _marks[s] = m = MakeMark(s);
            float fuse = Mathf.Clamp01((float)((_race.Run.Time - s.Aimed) / (s.Lands - s.Aimed)));
            m.Whole.position = CourseView.ToUnity(s.At) + Vector3.up * 0.06f;
            string colour = s.IsBolt ? Electric : Hot;
            bool blink = fuse > 0.6f && Mathf.Repeat(fuse * 14, 1) < 0.4f;
            ModelLibrary.Paint(m.Edge, ModelLibrary.Colour(blink ? White : colour));
            ModelLibrary.Paint(m.Inside, ModelLibrary.Colour(colour, 0.25f + 0.3f * fuse));
            m.Fill.localScale = new Vector3(fuse, 1, fuse) * s.Radius;
            if (m.Beam)
            {
                ModelLibrary.Paint(m.Beam, ModelLibrary.Colour(colour, 0.07f + 0.13f * fuse));
                if (_puff) _specks.Spark(Electric, m.Whole.position + Flat(s.Radius), new Vector3(0, 3 + 4 * fuse, 0), 0.05f, 0.25f);
            }
            if (!m.Rock) return;
            float left = (float)(s.Lands - _race.Run.Time);
            bool falls = left < MeteorFalls;
            if (m.Rock.gameObject.activeSelf != falls) m.Rock.gameObject.SetActive(falls);
            if (!falls) return;
            var way = new Vector3(7, 24, 9) * (left / MeteorFalls);
            m.Rock.position = m.Whole.position + Vector3.up * 0.4f + way;
            if (_puff)
            {
                _specks.Blob(Hot, m.Rock.position + Around(0.3f), Around(1), 0.9f, 0.35f);
                _specks.Blob(Dark, m.Rock.position + Around(0.4f), Around(0.6f), 0.7f, 0.7f, 0, -0.6f, 0.5f);
            }
        }

        private static Vector3 Flat(float reach)
        {
            float turn = UnityEngine.Random.value * Mathf.PI * 2;
            return new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * reach;
        }

        private Marked MakeMark(Strike s)
        {
            if (!_ring) (_ring, _disc) = (Annulus(0.9f), Annulus(0));
            var whole = new GameObject("Strike").transform;
            whole.SetParent(_parent, false);
            var m = new Marked
            {
                Whole = whole,
                Edge = _library.Shape(_ring, _library.Glow, Color.white, whole, Vector3.zero, new Vector3(s.Radius, 1, s.Radius)),
                Inside = _library.Shape(_disc, _library.Faint, Color.white, whole, Vector3.down * 0.01f, Vector3.one)
            };
            m.Fill = m.Inside.transform;
            if (s.IsBolt) m.Beam = _library.Shape(PrimitiveType.Cylinder, _library.Faint, Color.white, whole, Vector3.up * 1.4f, new Vector3(s.Radius * 1.4f, 1.4f, s.Radius * 1.4f));
            else
            {
                m.Rock = _library.Put("meteor", whole, Vector3.zero, UnityEngine.Random.value * 360, MeteorSize);
                m.Rock.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(7, 24, 9).normalized) * m.Rock.rotation;
                m.Rock.gameObject.SetActive(false);
            }
            return m;
        }

        /// <summary>Flat on the ground, 1 m in radius, with a hole this big.</summary>
        private static Mesh Annulus(float hole)
        {
            var points = new Vector3[RingPoints * 2];
            var faces = new int[RingPoints * 6];
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i * 2 * Mathf.PI / RingPoints;
                var out_ = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                (points[i * 2], points[i * 2 + 1]) = (out_ * hole, out_);
                int j = (i + 1) % RingPoints, f = i * 6;
                (faces[f], faces[f + 1], faces[f + 2], faces[f + 3], faces[f + 4], faces[f + 5]) = (i * 2, j * 2 + 1, i * 2 + 1, i * 2, j * 2, j * 2 + 1);
            }
            return Made("Circle", points, faces);
        }

        private static Mesh Made(string name, Vector3[] points, int[] faces)
        {
            var mesh = new Mesh { name = name, vertices = points, triangles = faces };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A bolt or a meteor has landed.</summary>
        public void Struck(Strike s)
        {
            var at = CourseView.ToUnity(s.At);
            if (!s.IsBolt)
            {
                Burst(at + Vector3.up * 0.3f, s.Radius * 1.2f);
                return;
            }
            var from = at + new Vector3(0, 11, 0);
            foreach (var b in _race.Powers.Barrages)
                if (b.Item == Loot.Storm && Vector3.Distance(CloudOver(b), at) < 22) from = CloudOver(b) + Vector3.down * 0.5f;
            var bolt = _bolts.Find(b => b.Age >= BoltTime);
            if (bolt == null)
            {
                bolt = new Bolt { Lines = new LineRenderer[Strands] };
                for (int i = 0; i < Strands; i++)
                {
                    bolt.Lines[i] = _library.Line(ModelLibrary.Colour(i == 0 ? White : Electric), 1, _parent, BoltPoints);
                    bolt.Lines[i].numCornerVertices = 2;
                }
                _bolts.Add(bolt);
            }
            (bolt.From, bolt.To, bolt.Age, bolt.Next) = (from, at, 0, 0);
            foreach (var line in bolt.Lines) line.gameObject.SetActive(true);
            Shine(at + Vector3.up * 2, ModelLibrary.Colour("#fff3b0"));
            _specks.Blob(White, at + Vector3.up * 0.2f, Vector3.zero, 0.9f, 0.1f);
            for (int i = 0; i < 18; i++)
            {
                var way = (Flat(1) + Vector3.up * UnityEngine.Random.Range(0.3f, 1.5f)) * UnityEngine.Random.Range(4f, 9f);
                _specks.Spark(i % 3 == 0 ? White : Electric, at, way, 0.09f, UnityEngine.Random.Range(0.25f, 0.5f), 1, 18);
                if (i < 8) _specks.Blob(Dark, at + Flat(s.Radius * 0.5f), Flat(1.5f) + Vector3.up * 1.5f, 0.3f, 0.7f, 1, -0.6f, 0.4f);
            }
            _specks.Mark(Dark, at + Vector3.up * 0.03f, Vector3.up, s.Radius * 0.6f, 3);
            Shake(at, 0.55f, 26);
        }

        private void Bolts(float dt)
        {
            foreach (var bolt in _bolts)
            {
                if (bolt.Age >= BoltTime) continue;
                bolt.Age += dt;
                if (bolt.Age >= BoltTime) { foreach (var line in bolt.Lines) line.gameObject.SetActive(false); continue; }
                float left = 1 - bolt.Age / BoltTime;
                for (int i = 0; i < Strands; i++) bolt.Lines[i].widthMultiplier = (i == 0 ? 0.5f : i == 1 ? 0.34f : 0.18f) * left;
                if ((bolt.Next -= dt) > 0) continue;
                bolt.Next = Jitter;
                for (int i = 0; i < Strands; i++)
                    for (int p = 0; p < BoltPoints; p++)
                    {
                        float k = p / (BoltPoints - 1f), loose = Mathf.Sin(k * Mathf.PI) * (0.45f + 0.35f * i);
                        bolt.Lines[i].SetPosition(p, Vector3.Lerp(bolt.From, bolt.To, k) + Around(loose));
                    }
            }
        }

        private void Shine(Vector3 at, Color colour)
        {
            _light = (_light + 1) % Lights;
            _lights[_light].transform.position = at;
            _lights[_light].color = colour;
            _lights[_light].enabled = true;
            _lit[_light] = 1;
        }

        private void Shake(Vector3 at, float amount, float range) => _show.Shake(amount * Mathf.Clamp01(1 - Vector3.Distance(at, _whereShown(_race.You)) / range));

        /// <summary>Fire, smoke and sparks out to about this far.</summary>
        public void Burst(Vector3 at, float reach)
        {
            Shine(at + Vector3.up, ModelLibrary.Colour("#ffb25a"));
            _specks.Blob(White, at, Vector3.zero, reach * 0.7f, 0.08f);
            for (int i = 0; i < 20; i++)
            {
                var way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * 0.9f + 0.1f;
                _specks.Blob(i % 3 == 0 ? Gold : Hot, at + way * 0.2f, way * (reach * UnityEngine.Random.Range(1.8f, 4)), reach * 0.24f, UnityEngine.Random.Range(0.3f, 0.55f), 4, 2);
                if (i < 12) _specks.Blob(i % 2 == 0 ? Dark : Smoke, at + way * (reach * 0.3f), way * reach + Vector3.up * 1.5f, reach * 0.18f, UnityEngine.Random.Range(0.8f, 1.3f), 3, -1.2f, reach * 0.2f);
                _specks.Spark(i % 2 == 0 ? White : Gold, at, way * (reach * 5), 0.08f, 0.4f, 2, 12);
            }
            _specks.Mark(Dark, at + Vector3.down * 0.25f, Vector3.up, reach * 0.9f, 3);
            Shake(at, 0.7f, 24);
        }

        // ---------- The chicken and the potato ----------

        private void Chicken(Hunter h)
        {
            var hen = Thing(h, "homing_chicken", ChickenSize);
            var way = CourseView.ToUnity(h.Way);
            var at = CourseView.ToUnity(h.At);
            hen.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * (h.Dives ? 40 : 11)) * (h.Dives ? 6 : 14));
            hen.position = at - hen.up * (0.45f * ChickenSize);
            if (!_puff) return;
            var tail = at - way * (0.7f * ChickenSize) + hen.up * 0.4f;
            _specks.Blob(h.Dives ? Hot : Gold, tail + Around(0.1f), way * 3 + Around(1), 0.45f, 0.22f);
            _specks.Blob(Smoke, tail + Around(0.2f), Around(0.7f), 0.4f, 0.8f, 1, -0.5f, 0.5f);
            if (UnityEngine.Random.value < 0.15f) _specks.Blob(White, at + Around(0.4f), Around(2), 0.2f, 0.9f, 2, 1.5f); // a feather
        }

        private void Potatoes(Powers powers, float dt)
        {
            Spud closest = null;
            foreach (var s in powers.Spuds)
            {
                var spud = Thing(s, "hot_potato", 1);
                float left = (float)(s.Blows - _race.Run.Time), hurry = 1 - Mathf.Clamp01(left / Powers.PotatoTime);
                float beat = Mathf.Abs(Mathf.Sin(Time.time * (3 + 14 * hurry * hurry)));
                spud.position = _whereShown(s.On) + Vector3.up * (s.On.IsLimp ? 1.1f : 1.72f);
                spud.localScale = Vector3.one * (0.85f + 0.3f * beat * hurry + Mathf.Clamp01(0.25f - (float)(_race.Run.Time - s.Stuck)) * 2);
                spud.rotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 2) * 30 + 180, Mathf.Sin(Time.time * 13) * 8 * hurry);
                if (_puff)
                {
                    _specks.Spark(UnityEngine.Random.value < 0.5f ? Gold : White, spud.TransformPoint(0.17f, 0.93f, 0), Around(2.5f) + Vector3.up * 2, 0.05f, 0.25f, 0, 6);
                    if (hurry > 0.6f) _specks.Blob(Dark, spud.TransformPoint(0.1f, 0.9f, 0), Vector3.up * 1.4f, 0.16f, 0.5f);
                }
                if (s.On == _race.You || closest == null) closest = s;
            }
            if (closest == null) { _tick = 0; return; }
            if ((_tick -= dt) > 0) return;
            _tick = Mathf.Clamp((float)(closest.Blows - _race.Run.Time) * 0.11f, 0.07f, 0.8f);
            if (closest.On == _race.You) _show.Sound("potato_tick"); else _race.SoundAt("potato_tick", closest.On.Position, 20);
        }

        /// <summary>Slabs of rock heaving up across every platform it's passing, with a bright edge to jump over.</summary>
        private void Wave(Surge w)
        {
            if (!_ridges.TryGetValue(w, out var ridges)) _ridges[w] = ridges = new List<Transform>();
            string glow = w.From == _race.You ? Sky : Hot;
            int used = 0;
            foreach (var b in _race.Run.Blocks)
            {
                if (b.IsGone || b.Kind == PlatformKind.Wall || w.At < b.Z - b.Length / 2 || w.At > b.Z + b.Length / 2) continue;
                if (used == ridges.Count) ridges.Add(MakeRidge(glow));
                var ridge = ridges[used++];
                ridge.gameObject.SetActive(true);
                ridge.position = new Vector3((float)b.X, (float)b.Y, w.At);
                float wide = (float)b.Width;
                ridge.GetChild(0).localScale = new Vector3(wide, 0.12f, 0.3f);
                int rows = (ridge.childCount - 1) / Slabs;
                for (int i = 0; i < ridge.childCount - 1; i++)
                {
                    int row = i / Slabs, place = i % Slabs;
                    var slab = ridge.GetChild(i + 1);
                    float rise = (row == 0 ? 0.95f : 0.5f) * (0.75f + 0.25f * Mathf.Sin(Time.time * 26 + place * 2.4f + row));
                    slab.localPosition = new Vector3(((place + 0.5f) / Slabs - 0.5f) * wide, rise / 2 - 0.15f, 0.1f - row * 0.75f);
                    slab.localScale = new Vector3(wide / Slabs * 1.05f, rise, 0.5f);
                }
                if (!_puff) continue;
                for (int i = 0; i < 4; i++)
                {
                    var at = ridge.position + new Vector3(UnityEngine.Random.Range(-0.5f, 0.5f) * wide, 0.4f, -0.3f * rows);
                    _specks.Blob(i == 0 ? "#8a7f9e" : Smoke, at, new Vector3(0, UnityEngine.Random.Range(1.5f, 4f), 3) + Around(1), i == 0 ? 0.3f : 0.4f, 0.6f, 1, i == 0 ? 12 : 1, 0.5f);
                }
            }
            for (int i = used; i < ridges.Count; i++) ridges[i].gameObject.SetActive(false);
        }

        private Transform MakeRidge(string glow)
        {
            var made = new GameObject("Shockwave").transform;
            made.SetParent(_parent, false);
            _library.Shape(PrimitiveType.Cube, _library.Glow, ModelLibrary.Colour(glow), made, new Vector3(0, 0.08f, 0.55f), Vector3.one);
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < Slabs; i++)
                    _library.Shape(PrimitiveType.Cube, _library.Solid, ModelLibrary.Colour(i % 3 == 0 ? "#8a7f9e" : i % 3 == 1 ? "#6f6585" : "#a096b3"), made, Vector3.zero, Vector3.one).transform.localRotation = Quaternion.Euler(row == 0 ? 24 : -14, i * 37 % 17 - 8, i * 53 % 15 - 7);
            return made;
        }

        // ---------- On someone ----------

        private void Ride(Racer r)
        {
            bool rides = r.IsRiding;
            if (!_rockets.TryGetValue(r, out var rocket))
            {
                if (!rides) return;
                _rockets[r] = rocket = _library.Put("rocket_ride", _parent, Vector3.zero, 0, 1.15f);
            }
            if (rocket.gameObject.activeSelf != rides)
            {
                rocket.gameObject.SetActive(rides);
                if (!rides) Burst(rocket.position, 1.6f); // it goes off once they're off it
            }
            if (!rides) return;
            var way = CourseView.ToUnity(r.Velocity);
            rocket.position = _whereShown(r) + Vector3.up * 0.12f;
            if (way.sqrMagnitude > 1) rocket.rotation = Quaternion.Slerp(rocket.rotation, Quaternion.LookRotation(way) * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 14) * 5), 0.35f);
            if (!_puff) return;
            var tail = rocket.position - rocket.forward * 0.95f;
            for (int i = 0; i < 2; i++) _specks.Blob(i == 0 ? Hot : Gold, tail + Around(0.15f), rocket.forward * -4 + Around(1.5f), 0.6f, 0.28f);
            _specks.Blob(Smoke, tail + Around(0.25f), Around(0.8f), 0.55f, 1.1f, 1, -0.4f, 0.8f);
            _specks.Spark(White, tail, rocket.forward * -14 + Around(4), 0.07f, 0.3f);
        }

        /// <summary>Three little mirrors going round them.</summary>
        private void Mirror(Racer r)
        {
            bool shown = r.HasMirror && !r.Gone;
            if (!_mirrors.TryGetValue(r, out var whole))
            {
                if (!shown) return;
                whole = new GameObject("Mirrors").transform;
                whole.SetParent(_parent, false);
                for (int i = 0; i < 3; i++)
                {
                    var turn = Quaternion.Euler(0, i * 120, 0);
                    _library.Put("magic_mirror", whole, turn * Vector3.forward * 0.95f, i * 120, 0.62f);
                }
                _mirrors[r] = whole;
            }
            if (r == _race.You && _race.You.Mirror < 2.5f) shown &= Mathf.Sin(_race.You.Mirror * 22) > -0.3f; // nearly gone
            if (whole.gameObject.activeSelf != shown) whole.gameObject.SetActive(shown);
            if (!shown) return;
            float up = r == _race.You && _race.Aim.FirstPerson ? -0.35f : 0.45f; // out of the way of the view
            whole.position = _whereShown(r) + Vector3.up * (up + Mathf.Sin(Time.time * 3) * 0.06f);
            whole.rotation = Quaternion.Euler(0, Time.time * 150 % 360, 0);
            if (_puff && UnityEngine.Random.value < 0.25f) _specks.Spark(White, whole.position + Flat(0.95f) + Vector3.up * 0.4f, Vector3.up * 1.5f, 0.04f, 0.3f);
        }

        /// <summary>One of everything for a moment, out of sight, so the first time in a race doesn't stutter.</summary>
        public void WarmUp(Vector3 at)
        {
            var point = new System.Numerics.Vector3(at.x, at.y, at.z);
            foreach (string item in new[] { Loot.Storm, Loot.Meteors })
            {
                var s = new Strike { Item = item, At = point, Radius = 2, Aimed = 0, Lands = 1 };
                Mark(s);
                Struck(s);
            }
            foreach (string model in new[] { "storm_cloud", "homing_chicken", "hot_potato", "rocket_ride", "magic_mirror", "trick_box" }) Thing(model, model, 1).position = at;
        }
    }
}
