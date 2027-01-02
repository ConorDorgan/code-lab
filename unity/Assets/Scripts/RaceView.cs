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
        private const float SpearTip = 0.8f, SpearEnd = 1.4f; // how far the grip and the ring for the rope are behind its point

        private readonly Race _race;
        private readonly ModelLibrary _library;
        private readonly Transform _parent;
        private readonly RaceShow _show;
        private readonly List<DummyView> _dummies;
        private readonly List<GhostView> _ghosts;
        private readonly List<Worn> _worn;
        private readonly Tumbles _tumbles;
        private readonly LassoView _lassos;
        private readonly Func<Racer, Vector3> _whereShown;
        private Vector3 _runner;
        private Transform _marker; // where the player's hook would go
        private Vector3? _spot;
        private float _look;
        private float _part;
        private readonly Dictionary<object, Transform> _things = new Dictionary<object, Transform>();
        private readonly Dictionary<SpearRope, LineRenderer> _ropes = new Dictionary<SpearRope, LineRenderer>();
        private readonly Dictionary<double, Cloud> _clouds = new Dictionary<double, Cloud>();
        private readonly Dictionary<object, (Vector3 Off, float Left)> _leaving = new Dictionary<object, (Vector3 Off, float Left)>();
        // Kept between frames, so there's nothing for the memory cleaner to stop the game for.
        private readonly HashSet<object> _now = new HashSet<object>();
        private readonly List<object> _gone = new List<object>();

        private sealed class Cloud
        {
            public Transform Body;
            public Renderer[] Balls;
            public float Shown = -1;
        }

        public RaceView(Race race, ModelLibrary library, Transform parent, RaceShow show, GunView eyes)
        {
            _race = race;
            _library = library;
            _parent = parent;
            _show = show;
            _dummies = race.Dummies.Select(d => new DummyView(d, library, parent)).ToList();
            _ghosts = race.Ghosts.Select(g => new GhostView(g, library, parent, show.Label, show.Speaker, race.Run)).ToList();
            _worn = race.Others.Prepend(race.You).Select(r => new Worn(r, library, parent, show)).ToList();
            _tumbles = Tumbles.On(parent, race.Run, library);
            foreach (var d in _dummies) _tumbles.Add(d.Dummy, d.Animator);
            foreach (var g in _ghosts) _tumbles.Add(g.Ghost, g.Animator);
            _lassos = new LassoView(race, library, parent, eyes);
            foreach (var g in _ghosts) _lassos.Add(g.Ghost, g.Animator);
            _whereShown = WhereShown;
            Powers = new PowersView(race, library, parent, show, _whereShown);
        }

        /// <summary>The big pick-ups. Drawn once the camera's in place.</summary>
        public readonly PowersView Powers;

        public void Remember()
        {
            foreach (var d in _dummies) d.Remember();
            foreach (var g in _ghosts) g.Remember();
        }

        /// <summary>The player's own runner, which outlives the race.</summary>
        public void Add(Racer racer, Animator animator)
        {
            _tumbles.Add(racer, animator);
            _lassos.Add(racer, animator);
        }

        /// <summary>Where someone is drawn, which is between where they were and are.</summary>
        private Vector3 WhereShown(Racer racer)
        {
            if (racer == _race.You) return _runner;
            foreach (var d in _dummies) if (d.Dummy == racer) return d.Shown;
            foreach (var g in _ghosts) if (g.Ghost == racer) return g.Shown;
            return CourseView.ToUnity(racer.Position);
        }

        /// <summary>Once everyone is in it.</summary>
        public void Ready() => _tumbles.Ready();

        /// <summary>After each tick.</summary>
        public void Step() => _tumbles.Step();

        /// <summary>After the animators have run.</summary>
        public void Late()
        {
            _tumbles.Late(_part, Time.deltaTime);
            foreach (var g in _ghosts) g.Late(_race.Lassos.Of(g.Ghost) != null, _race.Shots.RopeOf(g.Ghost) != null);
            _lassos.Late(_part, Time.deltaTime, _whereShown);
        }

        /// <summary>runner is where the player is drawn.</summary>
        public void Draw(float part, float dt, Vector3 runner, Vector3 camera, Vector3? barrel)
        {
            _part = part;
            _runner = runner;
            var target = _race.Lassos.Target;
            foreach (var d in _dummies) d.Draw(part, dt, camera, target);
            foreach (var g in _ghosts) g.Draw(part, dt, camera, target);
            for (int i = 0; i < _worn.Count; i++) _worn[i].Draw(i == 0 ? runner : i <= _dummies.Count ? _dummies[i - 1].Shown : _ghosts[i - 1 - _dummies.Count].Shown, dt);
            Things(barrel, dt);
            Ropes(barrel);
            Smoke(dt, camera);
            Mark(dt, camera);
        }

        /// <summary>Shows the player where their grappling hook would go. Looking for a ledge takes a while, so only ten times a second.</summary>
        private void Mark(float dt, Vector3 camera)
        {
            if (!_race.You.HasHook) return;
            if ((_look -= dt) <= 0)
            {
                _look = 0.1f;
                _spot = _race.You.FindHook(_race.Looking) is var (_, at) ? CourseView.ToUnity(at) + Vector3.up * 0.5f : (Vector3?)null;
            }
            if (!_marker) _marker = AbilityModels.Marker(_library, _parent);
            bool shown = _spot != null && _race.You.HookBack <= 0;
            if (_marker.gameObject.activeSelf != shown) _marker.gameObject.SetActive(shown);
            if (!shown) return;
            _marker.position = _spot.Value;
            _marker.rotation = Quaternion.LookRotation(_marker.position - camera);
            _marker.localScale = Vector3.one * (Mathf.Max(1, Vector3.Distance(_marker.position, camera) / 14) * (1 + Mathf.Sin(Time.time * 6) * 0.12f));
        }

        /// <summary>Makes a model for anything new, and removes those of anything gone.</summary>
        private void Things(Vector3? barrel, float dt)
        {
            if (_things.Count > 0)
            {
                _now.Clear();
                _gone.Clear();
                foreach (var peel in _race.Pickups.Peels) _now.Add(peel);
                foreach (var f in _race.Shots.Flying) _now.Add(f);
                foreach (var rope in _race.Shots.Ropes) if (rope.To != null) _now.Add(rope);
                foreach (var thing in _things.Keys)
                    if (!_now.Contains(thing)) _gone.Add(thing);
                foreach (var gone in _gone)
                {
                    UnityEngine.Object.Destroy(_things[gone].gameObject);
                    _things.Remove(gone);
                    _leaving.Remove(gone);
                }
            }
            foreach (var peel in _race.Pickups.Peels) Lying(peel, dt);
            foreach (var f in _race.Shots.Flying)             {
                var thing = Thing(f, f.Weapon);
                Point(thing, f.At, f.Way);
                if (DrawRules.IsSpear(f.Weapon)) thing.position -= thing.forward * SpearTip;
                if (DrawRules.Draws(f.Weapon)) Leave(f, thing, HandOf(f.From, barrel), dt);
            }
            foreach (var rope in _race.Shots.Ropes)
            {
                if (rope.To == null) continue; // it's still flying
                var thing = Thing(rope, DrawRules.Find(DrawRules.Spear));
                var at = Stuck(rope);
                var way = at - _whereShown(rope.From) - Vector3.up * 0.9f;
                if (way.sqrMagnitude > 0.01f) thing.rotation = Quaternion.LookRotation(way);
                thing.position = at - thing.forward * (SpearTip - 0.25f); // the point is in them
            }
        }

        /// <summary>A banana skin, or a trick box, which floats, turns and is outlined just as the real ones are. Not for whoever left it, though.</summary>
        private void Lying(Peel peel, float dt)
        {
            var at = CourseView.ToUnity(peel.Rule.Position);
            if (!peel.IsBox) { Thing(peel, null).position = at; return; }
            if (!_things.TryGetValue(peel, out var box))
            {
                _things[peel] = box = _library.Put("trick_box", _parent, at);
                if (peel.Rule.OwnerId != _race.You.Body.PlayerId) Outlines.Set(box, Outlines.Pickup);
            }
            box.position = at + Vector3.up * CourseView.BoxUp;
            box.Rotate(0, CourseView.BoxSpin * dt, 0);
        }

        /// <summary>The rules shoot from the middle of a runner, so at first it's drawn nearer the hand it came from.</summary>
        private void Leave(Flight f, Transform thing, Vector3 hand, float dt)
        {
            if (!_leaving.TryGetValue(f, out var leaving)) leaving = (Vector3.ProjectOnPlane(hand - thing.position, thing.forward), 1);
            if (leaving.Left <= 0) return;
            thing.position += leaving.Off * (leaving.Left * leaving.Left);
            _leaving[f] = (leaving.Off, leaving.Left - dt / 0.25f);
        }

        private Vector3 HandOf(Racer racer, Vector3? barrel) =>
            racer == _race.You ? barrel ?? _runner + Vector3.up : racer is Ghost g ? _ghosts.Find(v => v.Ghost == g).Hand : _whereShown(racer) + Vector3.up;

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

        private Vector3 Stuck(SpearRope rope) => _whereShown(rope.To) + Vector3.up * (rope.To.IsLimp ? 0.45f : 0.9f);

        private void Ropes(Vector3? barrel)
        {
            foreach (var rope in _race.Shots.Ropes)
            {
                if (!_ropes.TryGetValue(rope, out var line)) _ropes[rope] = line = _library.Line(RopeColour, RopeThick, _parent, RopePoints);
                var from = HandOf(rope.From, barrel);
                var thing = _things[rope.To == null ? rope.Flight : (object)rope];
                var to = thing.position - thing.forward * (SpearEnd - SpearTip);
                if (rope.To == null && Vector3.Dot(to - from, thing.forward) < 0) to = thing.position; // it has hardly left
                float sag = rope.To == null ? 0.05f * Mathf.Min(8, Vector3.Distance(from, to)) : 0.05f;
                for (int i = 0; i < RopePoints; i++)
                {
                    float k = i / (RopePoints - 1f);
                    // It snakes out behind the spear, and is pulled tight once there's someone on it.
                    float wave = rope.To == null ? Mathf.Sin(k * 14 + Time.time * 22) * 0.07f * Mathf.Sin(k * Mathf.PI) : 0;
                    line.SetPosition(i, Vector3.Lerp(from, to, k) + Vector3.down * (Mathf.Sin(k * Mathf.PI) * sag + wave));
                }
            }
            if (_ropes.Count == 0) return;
            foreach (var rope in _ropes.Keys.Where(r => !_race.Shots.Ropes.Contains(r)).ToList())
            {
                var points = new Vector3[RopePoints];
                _ropes[rope].GetPositions(points);
                _show.DropRope(points);
                UnityEngine.Object.Destroy(_ropes[rope].gameObject);
                _ropes.Remove(rope);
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

        /// <summary>Ice, bubble, balloons, trail, umbrella and hook on someone.</summary>
        private sealed class Worn
        {
            private readonly Racer _racer;
            private readonly RaceShow _show;
            private readonly ModelLibrary _library;
            private readonly Transform _parent;
            private GameObject _ice, _bubble, _balloons; // made the first time they're needed, which is never for most
            private Transform _umbrella, _claw;
            private LineRenderer _rope;
            private float _shielded, _floating, _trail, _open;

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
                    _show.SoundAt("shield_break", spot, 35);
                    _show.Puff(spot, "#6fd4ff", 1.5f);
                }
                if (_floating > 0 && e.Floating <= 0)
                {
                    _show.SoundAt("balloon_pop", spot, 35);
                    _show.Puff(spot + System.Numerics.Vector3.UnitY * 1.6f, "#f2483f");
                }
                if (e.Boosted > 0 && (_trail -= dt) <= 0)
                {
                    _trail = 0.05f;
                    _show.Trail(feet + Vector3.up * (0.3f + UnityEngine.Random.value * 0.8f));
                }
                Umbrella(feet, dt);
                Hook(feet);
                _shielded = e.Shielded;
                _floating = e.Floating;
            }

            /// <summary>It pops open over them, swinging a little as they drift down.</summary>
            private void Umbrella(Vector3 feet, float dt)
            {
                _open = Mathf.MoveTowards(_open, _racer.IsGliding ? 1 : 0, dt * 9);
                if (!_umbrella)
                {
                    if (_open <= 0) return;
                    _umbrella = AbilityModels.Umbrella(_library, _parent);
                }
                if (_umbrella.gameObject.activeSelf != _open > 0) _umbrella.gameObject.SetActive(_open > 0);
                if (_open <= 0) return;
                var facing = CourseView.ToUnity(_racer.Body.Facing);
                var turned = facing.sqrMagnitude > 0.01f ? Quaternion.LookRotation(facing) : Quaternion.identity;
                float swing = Mathf.Sin(Time.time * 3.1f) * 5;
                _umbrella.position = feet + turned * new Vector3(0.3f, 1.02f, 0.12f);
                _umbrella.rotation = turned * Quaternion.Euler(9, 0, 6 + swing);
                _umbrella.localScale = new Vector3(_open, 0.6f + 0.4f * _open, _open) * 1.15f;
            }

            private void Hook(Vector3 feet)
            {
                bool shown = _racer.HookedTo != null;
                if (!_rope)
                {
                    if (!shown) return;
                    _rope = _library.Line(RopeColour, RopeThick * 1.4f, _parent, 2);
                    _claw = AbilityModels.Claw(_library, _parent);
                }
                if (_claw.gameObject.activeSelf != shown)
                {
                    _claw.gameObject.SetActive(shown);
                    _rope.gameObject.SetActive(shown);
                }
                if (!shown) return;
                Vector3 from = feet + Vector3.up, to = CourseView.ToUnity(_racer.HookedTo.Value) + Vector3.up * 0.35f;
                _rope.SetPosition(0, from);
                _rope.SetPosition(1, to);
                _claw.position = to;
                if (to != from) _claw.rotation = Quaternion.LookRotation(to - from);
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
        private bool _outlined, _wasGone, _dissolvingOut;
        private readonly BodyMotion _motion;
        private float _goneFor;
        private int _hits;

        public DummyView(Dummy dummy, ModelLibrary library, Transform parent)
        {
            _dummy = dummy;
            _before = Shown = CourseView.ToUnity(dummy.Position);
            _body = library.Put("runner", parent, Shown, 180);
            var model = _body.GetChild(0).gameObject;
            Dresser.Dress(model.transform, default, ModelLibrary.Colour("#3fa7f5"), forGood: true);
            if (!model.TryGetComponent(out _animator)) _animator = model.AddComponent<Animator>();
            _animator.runtimeAnimatorController = library.Runner;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms; // out of view they needn't move their bones
            _motion = BodyMotion.On(_animator);
            _flash = new HitFlash(_body, library.HitRim, library.Dissolve);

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
            bool gone = _dummy.Gone;
            if (gone)
            {
                _goneFor += dt;
                if (!_dissolvingOut && _goneFor >= 0.65f)
                {
                    _dissolvingOut = true;
                    _flash.DissolveOut(0.65f, HitFlash.KoEdge);
                }
            }
            else if (_wasGone)
            {
                _goneFor = 0f;
                _dissolvingOut = false;
                _flash.DissolveIn(0.42f, HitFlash.SpawnEdge);
            }
            _wasGone = gone;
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
                _motion.Clear(); // the animator starts from Idle again
            }
            if (near) _motion.Draw(_dummy.IsLimp ? "Fall" : "Idle", Vector3.zero, _body.forward, !_dummy.IsLimp, dt);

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
