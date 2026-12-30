using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>Draws whatever comes and goes in a race: dummies, banana skins, smoke, arrows, ropes, and what pick-ups are doing to people.</summary>
    public sealed class RaceView
    {
        public const float RopeThick = 0.06f;
        public static Color RopeColour => ModelLibrary.Colour("#e8c48a");

        private const float OwnSmokeRange = 15; // your own smoke mustn't blind you while the camera follows you out of it
        private const int RopePoints = 15;

        private readonly Race _race;
        private readonly ModelLibrary _library;
        private readonly Transform _parent;
        private readonly RaceShow _show;
        private readonly List<DummyView> _dummies;
        private readonly List<GhostView> _ghosts;
        private readonly List<Worn> _worn;
        private readonly Dictionary<OnlineRace.Rope, LineRenderer> _theirRopes = new Dictionary<OnlineRace.Rope, LineRenderer>();
        private readonly Tumbles _tumbles;
        private float _part;
        private readonly Dictionary<object, Transform> _things = new Dictionary<object, Transform>();
        private readonly Dictionary<RopeSpear, LineRenderer> _ropes = new Dictionary<RopeSpear, LineRenderer>();
        private readonly Dictionary<double, Cloud> _clouds = new Dictionary<double, Cloud>();
        // Kept between frames, so there's nothing for the memory cleaner to stop the game for.
        private readonly HashSet<object> _now = new HashSet<object>();
        private readonly List<object> _gone = new List<object>();

        private sealed class Cloud
        {
            public Transform Body;
            public Renderer[] Balls;
            public float Shown = -1;
        }

        public RaceView(Race race, ModelLibrary library, Transform parent, RaceShow show)
        {
            _race = race;
            _library = library;
            _parent = parent;
            _show = show;
            _dummies = race.Dummies.Select(d => new DummyView(d, library, parent)).ToList();
            _ghosts = race.Ghosts.Select(g => new GhostView(g, library, parent, show.Label)).ToList();
            _worn = race.Others.Prepend(race.You).Select(r => new Worn(r, library, parent, show)).ToList();
            _tumbles = Tumbles.On(parent, race.Run, library);
            foreach (var d in _dummies) _tumbles.Add(d.Dummy, d.Animator);
            foreach (var g in _ghosts) _tumbles.Add(g.Ghost, g.Animator);
        }

        public void Remember()
        {
            foreach (var d in _dummies) d.Remember();
            foreach (var g in _ghosts) g.Remember();
        }

        /// <summary>The player's own runner, which outlives the race.</summary>
        public void Add(Racer racer, Animator animator) => _tumbles.Add(racer, animator);

        /// <summary>Once everyone is in it.</summary>
        public void Ready() => _tumbles.Ready();

        /// <summary>After each tick.</summary>
        public void Step() => _tumbles.Step();

        /// <summary>After the animators have run.</summary>
        public void Late()
        {
            _tumbles.Late(_part, Time.deltaTime);
            foreach (var g in _ghosts) g.Late();
        }

        /// <summary>runner is where the player is drawn.</summary>
        public void Draw(float part, float dt, Vector3 runner, Vector3 camera, Vector3? barrel)
        {
            _part = part;
            foreach (var d in _dummies) d.Draw(part, dt, camera, _race.Hands.Lock);
            foreach (var g in _ghosts) g.Draw(part, dt, camera, _race.Hands.Lock);
            for (int i = 0; i < _worn.Count; i++) _worn[i].Draw(i == 0 ? runner : i <= _dummies.Count ? _dummies[i - 1].Shown : _ghosts[i - 1 - _dummies.Count].Shown, dt);
            Things();
            Ropes(runner, barrel);
            if (_race.Net != null) TheirRopes(runner);
            Smoke(dt, camera);
        }

        /// <summary>Makes a model for anything new, and removes those of anything gone.</summary>
        private void Things()
        {
            if (_things.Count > 0)
            {
                _now.Clear();
                _gone.Clear();
                foreach (var peel in _race.Pickups.Peels) _now.Add(peel);
                foreach (var f in _race.Shots.Flying) _now.Add(f);
                foreach (var rope in _race.Shots.Ropes) _now.Add(rope);
                foreach (var thing in _things.Keys)
                    if (!_now.Contains(thing)) _gone.Add(thing);
                foreach (var gone in _gone)
                {
                    UnityEngine.Object.Destroy(_things[gone].gameObject);
                    _things.Remove(gone);
                }
            }
            foreach (var peel in _race.Pickups.Peels) Thing(peel, null).position = CourseView.ToUnity(peel.Rule.Position);
            foreach (var f in _race.Shots.Flying) Point(Thing(f, f.Weapon), f.At, f.Way);
            foreach (var rope in _race.Shots.Ropes)
            {
                var to = rope.State == RopeSpear.Phase.Flying ? WeaponRules.Middle(rope.Target) - rope.Position : WeaponRules.Middle(rope.Target) - rope.Thrower.Position;
                Point(Thing(rope, rope.Weapon), rope.Position, to);
            }
        }

        /// <summary>The model for something, made the first time. Without a weapon it's a banana skin.</summary>
        private Transform Thing(object key, WeaponDef weapon) =>
            _things.TryGetValue(key, out var made) ? made : _things[key] = weapon == null ? _library.Put("banana", _parent, Vector3.zero) : Projectile(weapon);

        private Transform Projectile(WeaponDef w)
        {
            if (w.Projectile != null) return _library.Put(w.Projectile, _parent, Vector3.zero);
            var bullet = new GameObject("Bullet").transform;
            bullet.SetParent(_parent, false);
            _library.Shape(PrimitiveType.Cube, _library.Glow, ModelLibrary.Colour("#ffc93c"), bullet, Vector3.back * 0.9f, new Vector3(0.06f, 0.06f, 1.8f));
            return bullet;
        }

        private static void Point(Transform thing, System.Numerics.Vector3 at, System.Numerics.Vector3 way)
        {
            thing.position = CourseView.ToUnity(at);
            if (way.LengthSquared() > 1e-6f) thing.rotation = Quaternion.LookRotation(CourseView.ToUnity(way));
        }

        private void Ropes(Vector3 runner, Vector3? barrel)
        {
            foreach (var rope in _race.Shots.Ropes)
            {
                if (!_ropes.TryGetValue(rope, out var line)) _ropes[rope] = line = _library.Line(RopeColour, RopeThick, _parent, RopePoints);
                Vector3 from = barrel ?? runner + Vector3.up * rope.Weapon.ShootHeight, to = CourseView.ToUnity(rope.Position);
                float sag = rope.State == RopeSpear.Phase.Flying ? 0.6f : 0.05f;
                for (int i = 0; i < RopePoints; i++)
                {
                    float k = i / (RopePoints - 1f);
                    line.SetPosition(i, Vector3.Lerp(from, to, k) + Vector3.down * (Mathf.Sin(k * Mathf.PI) * sag));
                }
            }
            if (_ropes.Count == 0) return;
            foreach (var rope in _ropes.Keys.Where(r => r.Over).ToList())
            {
                var points = new Vector3[RopePoints];
                _ropes[rope].GetPositions(points);
                _show.DropRope(points);
                UnityEngine.Object.Destroy(_ropes[rope].gameObject);
                _ropes.Remove(rope);
            }
        }

        private void TheirRopes(Vector3 runner)
        {
            if (_theirRopes.Count + _race.Net.Ropes.Count == 0) return;
            foreach (var gone in _theirRopes.Keys.Where(r => !_race.Net.Ropes.Contains(r)).ToList())
            {
                UnityEngine.Object.Destroy(_theirRopes[gone].gameObject);
                _theirRopes.Remove(gone);
            }
            foreach (var rope in _race.Net.Ropes)
            {
                if (!_theirRopes.TryGetValue(rope, out var line)) _theirRopes[rope] = line = _library.Line(RopeColour, RopeThick, _parent, 2);
                var to = rope.To is Ghost other ? _ghosts.Find(g => g.Ghost == other).Shown : runner;
                line.SetPosition(0, _ghosts.Find(g => g.Ghost == rope.From).Hand);
                line.SetPosition(1, to + Vector3.up * 0.9f);
            }
        }

        private void Smoke(float dt, Vector3 camera)
        {
            if (_clouds.Count + _race.Pickups.Clouds.Count == 0) return;
            foreach (var made in _clouds.Keys.Where(k => _race.Pickups.Clouds.All(c => c.MadeAt != k)).ToList())
            {
                UnityEngine.Object.Destroy(_clouds[made].Body.gameObject);
                _clouds.Remove(made);
            }
            foreach (var c in _race.Pickups.Clouds)
            {
                if (!_clouds.TryGetValue(c.MadeAt, out var cloud)) _clouds[c.MadeAt] = cloud = MakeCloud(CourseView.ToUnity(c.Position));
                float age = (float)(_race.Run.Time - c.MadeAt), thin = Vector3.Distance(cloud.Body.position, camera) < OwnSmokeRange ? 0.09f : 0.96f;
                cloud.Body.localScale = Vector3.one * Mathf.Min(1, 0.25f + age * 3);
                cloud.Shown = cloud.Shown < 0 ? thin : Mathf.Lerp(cloud.Shown, thin, Mathf.Min(1, dt * 6));
                var colour = ModelLibrary.Colour("#e9edf2", cloud.Shown * Mathf.Clamp01(PickupRules.SmokeTime - age));
                foreach (var ball in cloud.Balls)
                {
                    ball.sharedMaterial = cloud.Shown > 0.8f ? _library.Smoke : _library.Clear;
                    ModelLibrary.Paint(ball, colour);
                }
            }
        }

        private Cloud MakeCloud(Vector3 at)
        {
            var body = new GameObject("Smoke").transform;
            body.SetParent(_parent, false);
            body.position = at;
            var balls = new Renderer[26];
            for (int i = 0; i < balls.Length; i++)
            {
                // Spread evenly over a dome.
                float up = i / 25f, turn = i * 2.4f, reach = Mathf.Sqrt(1 - up * up) * 3.4f;
                balls[i] = _library.Shape(PrimitiveType.Sphere, _library.Clear, Color.white, body, new Vector3(Mathf.Cos(turn) * reach, 0.8f + up * 3, Mathf.Sin(turn) * reach), Vector3.one * (3 + i % 3 * 0.7f));
            }
            return new Cloud { Body = body, Balls = balls };
        }

        /// <summary>Ice, bubble, balloons and trail on someone.</summary>
        private sealed class Worn
        {
            private readonly Racer _racer;
            private readonly RaceShow _show;
            private readonly ModelLibrary _library;
            private readonly Transform _parent;
            private GameObject _ice, _bubble, _balloons; // made the first time they're needed, which is never for most
            private float _shielded, _floating, _trail;

            public Worn(Racer racer, ModelLibrary library, Transform parent, RaceShow show)
            {
                _racer = racer;
                _show = show;
                _library = library;
                _parent = parent;
            }

            private GameObject Ice() => _library.Shape(PrimitiveType.Cube, _library.Clear, ModelLibrary.Colour("#a8ecff", 0.55f), _parent, Vector3.zero, new Vector3(1.1f, 1.75f, 1)).gameObject;
            private GameObject Bubble() => _library.Shape(PrimitiveType.Sphere, _library.Clear, ModelLibrary.Colour("#6fd4ff", 0.4f), _parent, Vector3.zero, Vector3.one * 2.3f).gameObject;

            public void Draw(Vector3 feet, float dt)
            {
                var e = _racer.Effects;
                var spot = new System.Numerics.Vector3(feet.x, feet.y, feet.z);
                if (e.Frozen > 0 && !_ice) _ice = Ice();
                if (e.Shielded > 0 && !_bubble) _bubble = Bubble();
                if (e.Floating > 0 && !_balloons) _balloons = _library.Put("balloons", _parent, Vector3.zero, 0, 1.2f).gameObject;
                Put(_ice, e.Frozen > 0, feet + Vector3.up * 0.85f);
                Put(_bubble, e.Shielded > 1.5f || Mathf.Sin(e.Shielded * 25) > 0, feet + Vector3.up * 0.8f); // flickers just before it runs out
                Put(_balloons, e.Floating > 0, feet + Vector3.up * 1.5f);
                if (_shielded > 0 && e.Shielded <= 0 && e.Covered > 0)
                {
                    _show.Sound("shield_break");
                    _show.Puff(spot, "#6fd4ff", 1.5f);
                }
                if (_floating > 0 && e.Floating <= 0)
                {
                    _show.Sound("balloon_pop");
                    _show.Puff(spot + System.Numerics.Vector3.UnitY * 1.6f, "#f2483f");
                }
                if (e.Boosted > 0 && (_trail -= dt) <= 0)
                {
                    _trail = 0.05f;
                    _show.Trail(feet + Vector3.up * (0.3f + UnityEngine.Random.value * 0.8f));
                }
                _shielded = e.Shielded;
                _floating = e.Floating;
            }

            private static void Put(GameObject thing, bool shown, Vector3 at)
            {
                if (!thing) return;
                if (thing.activeSelf != shown) thing.SetActive(shown);
                if (shown) thing.transform.position = at;
            }
        }
    }

    /// <summary>Someone in a blue shirt to practise on, with a health bar while they're hurt.</summary>
    public sealed class DummyView
    {
        private const float Near = 110, BarWide = 0.9f, BarTall = 0.13f, BarUp = 1.75f;

        public Vector3 Shown { get; private set; }

        public Dummy Dummy => _dummy;
        public Animator Animator => _animator;

        private readonly Dummy _dummy;
        private readonly Transform _body, _bar, _left;
        private readonly Renderer _colour;
        private readonly Animator _animator;
        private Vector3 _before;
        private readonly HitFlash _flash;
        private bool _down, _outlined;
        private int _hits;

        public DummyView(Dummy dummy, ModelLibrary library, Transform parent)
        {
            _dummy = dummy;
            _before = Shown = CourseView.ToUnity(dummy.Position);
            _body = library.Put("runner", parent, Shown, 180);
            var model = _body.GetChild(0).gameObject;
            foreach (var part in model.GetComponentsInChildren<Transform>(true))
                if (part.name.StartsWith("Hair_")) part.gameObject.SetActive(part.name == "Hair_Spiky");
            foreach (var part in model.GetComponentsInChildren<Renderer>())
            {
                var materials = part.materials;
                foreach (var m in materials)
                    if (m.name.StartsWith("Shirt")) m.color = ModelLibrary.Colour("#3fa7f5");
            }
            if (!model.TryGetComponent(out _animator)) _animator = model.AddComponent<Animator>();
            _animator.runtimeAnimatorController = library.Runner;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms; // out of view they needn't move their bones
            _flash = new HitFlash(_body, library.Glow);

            _bar = new GameObject("Health").transform;
            _bar.SetParent(parent, false);
            library.Shape(PrimitiveType.Cube, library.Glow, ModelLibrary.Colour("#14304a"), _bar, Vector3.zero, new Vector3(BarWide + 0.07f, BarTall + 0.07f, 0.01f));
            _colour = library.Shape(PrimitiveType.Cube, library.Glow, Color.green, _bar, Vector3.zero, Vector3.one);
            _left = _colour.transform;
        }

        public void Remember() => _before = CourseView.ToUnity(_dummy.Position);

        public void Draw(float part, float dt, Vector3 camera, Racer target)
        {
            if (_outlined != (target == _dummy)) Outlines.Set(_body, (_outlined = !_outlined) ? Outlines.Target : null);
            if (_hits != _dummy.Hits) _flash.Start();
            _hits = _dummy.Hits;
            _flash.Draw(dt);
            var now = CourseView.ToUnity(_dummy.Position);
            Shown = Vector3.Distance(_before, now) > 2 ? now : Vector3.Lerp(_before, now, part); // cuts when it's put somewhere
            _body.position = Shown;
            bool near = Mathf.Abs(Shown.z - camera.z) < Near;
            if (_body.gameObject.activeSelf != near)
            {
                _body.gameObject.SetActive(near);
                _down = false; // the animator starts from Idle again
            }
            if (near && _down != _dummy.IsLimp)
            {
                _down = _dummy.IsLimp;
                _animator.CrossFadeInFixedTime(_down ? "Fall" : "Idle", 0.05f, 0, 0);
            }

            float health = Mathf.Max(0.001f, _dummy.Health.Current / _dummy.Health.Most);
            bool hurt = near && health < 1;
            if (_bar.gameObject.activeSelf != hurt) _bar.gameObject.SetActive(hurt);
            if (!hurt) return;
            _bar.position = Shown + Vector3.up * BarUp;
            if (_bar.position != camera) _bar.rotation = Quaternion.LookRotation(_bar.position - camera);
            _left.localScale = new Vector3(BarWide * health, BarTall, 0.01f);
            _left.localPosition = new Vector3(BarWide * (health - 1) / 2, 0, -0.02f); // shrinks towards its left end
            ModelLibrary.Paint(_colour, ModelLibrary.Colour(health > 0.5f ? "#5fd04a" : health > 0.25f ? "#ffc93c" : "#e23b32"));
        }
    }
}
