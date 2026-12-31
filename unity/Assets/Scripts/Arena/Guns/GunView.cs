using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>How the gun in view is being carried this frame.</summary>
    public struct GunPose
    {
        public HeldGun Held;
        public float Aimed;     // sights, 0 to 1
        public float Speed;     // metres per second along the ground
        public float Rising;    // and upwards
        public float Stride;    // where they are in their run, in radians: two steps to a whole turn
        public float Running;   // and how much of a run it is, 0 to about 1
        public bool Grounded, Sliding;
        public Vector2 Turned;  // degrees the view turned this frame, right and down
    }

    /// <summary>
    /// The player's own gun and hands in first person. It's a child of the camera, at its place and turned the same way. Call Draw after the camera's field
    /// of view is set for the frame: the gun is always drawn as if through a 60 degree lens, whatever the camera's is, so it looks the same with
    /// any view setting and while zoomed. It's also made small and close, which looks no different but keeps it out of walls. A near plane of
    /// 0.05 is best for that. It works with others, but the gun then reaches further into walls.
    /// </summary>
    public sealed class GunView : MonoBehaviour
    {
        private const float Lens = 60;                       // degrees from top to bottom
        private const float Nearest = 0.115f;                // no part of a gun is closer to the eye than this, before it's made small
        private const float SightAway = 0.34f, BackAway = 0.16f; // aiming: from the eye to the sight, and at least this to the back of the gun
        private static readonly Vector3 Aside = new Vector3(0.045f, -0.03f, 0); // every gun, to keep clear of the crosshair
        private const float DrawTime = 0.34f, SwingTime = 0.4f;
        private const int Cases = 8;

        public ModelLibrary Library;
        /// <summary>Where the end of the barrel is drawn.</summary>
        public Vector3 Barrel => _model != null && _shown ? _model.Muzzle : transform.position + transform.forward * 0.4f - transform.up * 0.08f;

        /// <summary>How far back the last shots have thrown it, in metres, and round, in degrees. The camera feels a little of both.</summary>
        public float Thump => _shown ? _back.At : 0;
        public float Twist => _shown ? _roll.At : 0;

        /// <summary>Something pulled to its place that swings past it a little. `quick` is how fast, in radians a second; `calm` 1 doesn't swing past at all.</summary>
        private struct Spring
        {
            public float At, Speed;

            public void Step(float dt, float quick, float calm, float to = 0)
            {
                Speed += (quick * quick * (to - At) - 2 * calm * quick * Speed) * dt;
                At += Speed * dt;
            }
        }

        private struct Case
        {
            public Transform Body;
            public Vector3 Speed, Spin;
            public float Left;
        }

        private readonly Dictionary<string, GunModel> _models = new Dictionary<string, GunModel>();
        private readonly Case[] _cases = new Case[Cases];
        private readonly List<Material> _sleeves = new List<Material>(), _skins = new List<Material>();
        private Transform _lens, _rig, _right, _left;
        private Camera _camera;
        private GunModel _model;
        private HeldGun _held;
        private bool _shown = true, _wasGrounded = true;
        private Color _sleeve = new Color(1, 0.35f, 0.31f), _skin = new Color(0.95f, 0.71f, 0.55f);
        private const float Substep = 1 / 480f;
        private const float Behind = 0.125f, MostRight = 6.5f, MostDown = 5; // the share of a turn it's left behind by at first, and most degrees
        private const float RunsAfter = 0.35f;                               // seconds after a shot before it's carried for running again
        private Spring _back, _up, _roll, _yaw, _dip, _swayRight, _swayDown, _slides, _lag, _slap;
        private float _drawn, _walk, _runs, _fell, _breath, _far;
        private Vector3 _reloadAt, _reloadTurn, _leftAt;
        private bool _slapped;
        private int _nextCase, _side = 1;

        /// <summary>The player's sleeves and skin.</summary>
        public void Wear(Color sleeve, Color skin)
        {
            (_sleeve, _skin) = (sleeve, skin);
            foreach (var m in _sleeves) m.color = sleeve;
            foreach (var m in _skins) m.color = skin;
        }

        private void Build()
        {
            _camera = GetComponentInParent<Camera>();
            _lens = new GameObject("Lens").transform;
            _lens.SetParent(transform, false);
            _rig = new GameObject("Rig").transform;
            _rig.SetParent(_lens, false);
            _right = Hand("mitten_grip");
            _left = Hand("mitten_under");
            for (int i = 0; i < Cases; i++)
            {
                var body = Library.Shape(PrimitiveType.Cylinder, Library.Solid, ModelLibrary.Colour("#f2b632"), _lens, Vector3.zero, new Vector3(0.014f, 0.017f, 0.014f));
                body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                body.gameObject.SetActive(false);
                _cases[i].Body = body.transform;
            }
        }

        private Transform Hand(string model)
        {
            var hand = Library.Put(model, _rig, Vector3.zero);
            foreach (var r in hand.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r.TryGetComponent<Insides>(out var insides)) Destroy(insides);
                GunModel.Unshade(r);
                foreach (var m in r.materials)
                {
                    if (m.name.StartsWith("Sleeve", System.StringComparison.Ordinal)) { m.color = _sleeve; _sleeves.Add(m); }
                    else if (m.name.StartsWith("Skin", System.StringComparison.Ordinal)) { m.color = _skin; _skins.Add(m); }
                }
            }
            return hand;
        }

        /// <summary>Makes these ready, so taking one out for the first time doesn't cause a stutter.</summary>
        public void Prepare(IEnumerable<GunDef> guns)
        {
            if (!_lens) Build();
            foreach (var gun in guns) if (Model(gun) != _model) Model(gun).Hide();
        }

        private GunModel Model(GunDef gun)
        {
            if (!_models.TryGetValue(gun.Id, out var model)) _models[gun.Id] = model = new GunModel(Library, gun, _rig, true);
            return model;
        }

        public void Hide()
        {
            if (_lens && _lens.gameObject.activeSelf) _lens.gameObject.SetActive(false);
            _shown = false;
            _held = null; // it's drawn again when it comes back
        }

        public void Draw(GunPose pose, float dt)
        {
            if (pose.Held == null) { Hide(); return; }
            if (!_lens) Build();
            if (pose.Held != _held) TakeOut(pose.Held);
            var gun = _held.Gun;
            bool melee = gun.Kind == GunKind.Melee;
            float aim = melee ? 0 : Mathf.SmoothStep(0, 1, pose.Aimed), hip = 1 - aim;
            dt = Mathf.Min(dt, 0.05f);

            _shown = !(gun.Scope && pose.Aimed > 0.8f);
            if (_lens.gameObject.activeSelf != _shown) _lens.gameObject.SetActive(_shown);
            FitLens();

            int fired = _model.Draw(dt);
            for (int i = 0; i < fired; i++) Fired(gun);
            Settle(pose, dt);

            // Where it's held: at the hip, or with the sight in the middle of the view.
            var carry = CourseView.ToUnity(gun.Carry) + Aside;
            var raised = new Vector3(-_model.Sight.x, -_model.Sight.y, Mathf.Max(SightAway - _model.Sight.z, _model.Back + BackAway));
            var at = Vector3.Lerp(carry, raised, aim);
            var turn = Quaternion.identity;

            // Breathing, and swinging from side to side in a flat figure of eight with each pair of steps.
            _breath += dt;
            float calm = Mathf.Lerp(0.06f, 1, hip), swing = _walk * calm, across = Mathf.Sin(pose.Stride), down = Mathf.Sin(pose.Stride * 2 - 0.5f);
            at += new Vector3(across * 0.011f, down * 0.0055f, 0) * swing;
            turn *= Quaternion.Euler(down * 0.5f * swing, across * 0.9f * swing, across * -1.1f * swing);
            at += new Vector3(Mathf.Sin(_breath * 0.8f) * 0.0012f, Mathf.Sin(_breath * 1.6f) * 0.002f, 0) * calm;
            // Tucked in while running flat out, and straight back out to fire.
            float runs = _runs * hip;
            at += new Vector3(-0.012f, -0.016f, -0.015f) * runs;
            turn *= Quaternion.Euler(3 * runs, -7 * runs, 7 * runs);
            // It comes up to the eye in a curve rather than a straight line.
            float curve = Mathf.Sin(aim * Mathf.PI);
            at += new Vector3(0.006f, -0.012f, 0) * curve;
            turn *= Quaternion.Euler(0, 0, -5 * curve);

            // Lagging behind turns, jumps and landings, and tilting in a slide.
            float right = Soft(_swayRight.At, MostRight), lower = Soft(_swayDown.At, MostDown), share = Mathf.Lerp(0.08f, 1, hip), slide = _slides.At;
            turn *= Quaternion.Euler(-lower * share, -right * share, right * 0.8f * hip);
            at += new Vector3(-right * 0.0035f, lower * 0.003f, 0) * hip;
            at.y += (_lag.At + _dip.At) * Mathf.Lerp(0.12f, 1, hip);
            turn *= Quaternion.Euler(_lag.At * -70 * hip, 0, slide * 17 * hip);
            at += new Vector3(-0.03f, -0.025f, 0) * (slide * hip);

            // The kick. With the sights up it goes straight back, so they stay on what's being aimed at.
            at.z -= _back.At;
            turn *= Quaternion.Euler(-_up.At * Mathf.Lerp(0.22f, 1, hip), _yaw.At * Mathf.Lerp(0.15f, 1, hip), _roll.At * Mathf.Lerp(0.3f, 1, hip));
            if (gun.ChargeTime > 0) at += Hum(53) * (0.003f * _held.Charge * _held.Charge) + Vector3.back * (0.03f * _held.Charge);
            if (gun.SpinUp > 0) at += Hum(71) * (0.0011f * _held.Spin);

            Reload(gun, ref at, ref turn, dt);
            if (melee) Swing(ref at, ref turn);

            // Up from below when it's taken out, a little too far and back.
            _drawn = Mathf.Min(1, _drawn + dt / DrawTime);
            float left = 1 - _drawn, low = left * left * (1 - 2.2f * _drawn);
            at.y -= 0.42f * low;
            turn *= Quaternion.Euler(48 * low, 0, -18 * low);

            // Nothing gets nearer than the near plane allows. At the hip the back of a long gun is out of view, so it can come closer.
            at.z = Mathf.Max(at.z, _model.Back + Mathf.Lerp(0.04f, Nearest, aim));
            _rig.localPosition = at;
            _rig.localRotation = turn;
            PlaceLeft(gun, dt);
            DrawCases(dt);
        }

        private void TakeOut(HeldGun held)
        {
            _model?.Hide();
            _held = held;
            _model = Model(held.Gun);
            _model.Show(held);
            _drawn = 0;
            _back = _up = _roll = _yaw = _slap = default;
            _reloadAt = _reloadTurn = Vector3.zero;
            _far = 0;
            _slapped = false;
            _leftAt = RestLeft(held.Gun);
        }

        /// <summary>
        /// Stretches the gun away from the eye by as much as the camera is zoomed, which cancels out. Everything is then made smaller about the eye, which
        /// can't be seen.
        /// </summary>
        private void FitLens()
        {
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            float deep = 1, near = 0.05f;
            if (_camera)
            {
                deep = Mathf.Tan(Lens * Mathf.Deg2Rad / 2) / Mathf.Tan(Mathf.Clamp(_camera.fieldOfView, 5, 150) * Mathf.Deg2Rad / 2);
                near = _camera.nearClipPlane;
            }
            float small = Mathf.Max(0.35f, near / (Nearest * deep) * 1.05f);
            _lens.localScale = new Vector3(small, small, small * deep);
        }

        private void Fired(GunDef gun)
        {
            _side = -_side;
            // Hard and at once, then smoothly home.
            _back.Speed += 1.75f * gun.Shove;
            _up.Speed += 105 * gun.Shove;
            _roll.Speed += _side * 56 * gun.Shove;
            _yaw.Speed += Random.Range(-26f, 26) * gun.Shove;
            _runs = 0;
            if (gun.Shells) Eject(gun);
        }

        private void Settle(GunPose pose, float dt)
        {
            // It's left behind by however far the view has turned, and a spring brings it along. How fast the mouse says it's going jumps about from frame to
            // frame, but how far it's gone doesn't, so this is smooth with any mouse at any frame rate.
            _swayRight.At = Mathf.Clamp(_swayRight.At + pose.Turned.x * Behind, -3 * MostRight, 3 * MostRight);
            _swayDown.At = Mathf.Clamp(_swayDown.At + pose.Turned.y * Behind, -3 * MostDown, 3 * MostDown);
            _walk += (pose.Running - _walk) * (1 - Mathf.Exp(-9 * dt));
            bool runs = pose.Grounded && !pose.Sliding && pose.Speed > 6.5f && pose.Aimed <= 0 && _model.Since > RunsAfter && _held.Reloading <= 0 && _held.Spin <= 0 && _held.Charge <= 0;
            _runs += ((runs ? 1 : 0) - _runs) * (1 - Mathf.Exp(-(runs ? 7 : 16) * dt));
            float lag = pose.Grounded ? 0 : Mathf.Clamp(-pose.Rising * 0.0045f, -0.035f, 0.05f);
            if (pose.Grounded && !_wasGrounded) _dip.Speed -= Mathf.Clamp(_fell * 0.055f, 0, 0.9f);
            _wasGrounded = pose.Grounded;
            _fell = pose.Grounded ? 0 : -pose.Rising;

            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / Substep)); // small ones, so stiff springs behave the same at any frame rate
            for (int i = 0; i < steps; i++)
            {
                float t = dt / steps;
                _back.Step(t, 27, 0.72f);
                _up.Step(t, 24, 0.62f);
                _roll.Step(t, 21, 0.5f);
                _yaw.Step(t, 21, 0.6f);
                _slap.Step(t, 26, 0.6f);
                _dip.Step(t, 14, 0.65f);
                _swayRight.Step(t, 13, 0.8f);
                _swayDown.Step(t, 13, 0.8f);
                _slides.Step(t, 13, 0.75f, pose.Sliding ? 1 : 0);
                _lag.Step(t, 12, 0.8f, lag);
            }
        }

        /// <summary>Close to what it's given while small, and never past the most.</summary>
        private static float Soft(float at, float most) => most * (float)System.Math.Tanh(at / most);

        /// <summary>Trembling, in smooth waves: a new random place each frame would look like a fault.</summary>
        private Vector3 Hum(float speed) => new Vector3(Mathf.Sin(_breath * speed), Mathf.Sin(_breath * speed * 1.31f + 1), Mathf.Sin(_breath * speed * 0.77f + 2));

        /// <summary>Each part of a reload says where it wants the gun, and the gun goes there smoothly.</summary>
        private void Reload(GunDef gun, ref Vector3 at, ref Quaternion turn, float dt)
        {
            float busy = Mathf.SmoothStep(0, 1, _model.Busy), far = _model.Reloading;
            Vector3 to = Vector3.zero, angle = Vector3.zero;
            bool again = far < _far - 0.3f; // the next round is going in
            if (busy > 0)
                switch (gun.Reload)
                {
                    case ReloadStyle.Magazine:
                        bool home = far > 0.70f;
                        if (home && !_slapped) _slap.Speed += 1.2f; // it's knocked home
                        _slapped = home;
                        (to, angle) = (new Vector3(-0.045f, 0.035f, -0.02f), new Vector3(-13, 9, -24));
                        break;
                    case ReloadStyle.Shells:
                        if (again) _slap.Speed += 0.5f;
                        (to, angle) = (new Vector3(-0.04f, -0.02f, 0), new Vector3(-16, 10, 26));
                        break;
                    case ReloadStyle.Break:
                        (to, angle) = (new Vector3(-0.05f, 0, 0), new Vector3(-26, 0, -12));
                        break;
                    case ReloadStyle.Cylinder:
                        if (again) _slap.Speed += 0.35f;
                        (to, angle) = (new Vector3(-0.05f, 0.03f, 0), new Vector3(-24, 12, 34));
                        break;
                    case ReloadStyle.Hopper:
                        (to, angle) = (new Vector3(-0.03f, -0.07f + 0.008f * Mathf.Sin(far * 45), 0.03f), new Vector3(11, 0, -9 + 4 * Mathf.Sin(far * 45)));
                        break;
                    case ReloadStyle.Shake:
                        (to, angle) = (new Vector3(-0.04f, 0.045f * Mathf.Sin(far * 44), 0), new Vector3(-20, 0, 20 + 9 * Mathf.Sin(far * 44)));
                        break;
                }
            _far = far;
            float soon = 1 - Mathf.Exp(-24 * dt);
            _reloadAt += (to * busy - _reloadAt) * soon;
            _reloadTurn += (angle * busy - _reloadTurn) * soon;
            at += _reloadAt + Vector3.up * _slap.At;
            turn *= Quaternion.Euler(_reloadTurn) * Quaternion.Euler(-200 * _slap.At, 0, 0);
        }

        /// <summary>Back over the shoulder for an instant, then down across the view.</summary>
        private void Swing(ref Vector3 at, ref Quaternion turn)
        {
            float t = _model.Since / SwingTime;
            if (t >= 1) return;
            float hit = t < 0.3f ? Mathf.Sin(t / 0.3f * Mathf.PI / 2) : Mathf.SmoothStep(1, 0, (t - 0.3f) / 0.7f);
            at += new Vector3(-0.20f, 0.06f, 0.16f) * hit;
            turn *= Quaternion.Euler(68 * hit, -34 * _side * hit, 58 * _side * hit);
        }

        /// <summary>The left hand holds the front, or helps with the reload.</summary>
        private void PlaceLeft(GunDef gun, float dt)
        {
            float busy = Mathf.SmoothStep(0, 1, _model.Busy), far = _model.Reloading;
            Vector3 rest = RestLeft(gun), to = rest;
            bool shown = gun.TwoHanded || busy > 0.02f;
            if (_left.gameObject.activeSelf != shown) _left.gameObject.SetActive(shown);
            if (!shown) return;
            if (gun.TwoHanded) rest += _model.PartAt("Pump", Vector3.zero) - PumpRest();
            if (busy > 0)
                switch (gun.Reload)
                {
                    case ReloadStyle.Magazine: to = _model.PartAt("Magazine", new Vector3(0, -0.05f, 0.05f)) + new Vector3(0, -0.10f, 0); break;
                    case ReloadStyle.Shells: to = new Vector3(-0.02f, -0.02f - 0.13f * Mathf.Sin(far * Mathf.PI), gun.Kind == GunKind.Shotgun ? 0.08f : _model.MuzzleAt.z + 0.05f); break;
                    case ReloadStyle.Break: to = new Vector3(-0.05f, 0.10f - 0.22f * Mathf.Sin(far * Mathf.PI * 2), 0.02f); break;
                    case ReloadStyle.Cylinder: to = new Vector3(-0.12f, 0.06f - 0.10f * Mathf.Sin(far * Mathf.PI), 0.05f); break;
                    case ReloadStyle.Hopper: to = new Vector3(-0.13f, 0.16f + 0.05f * Mathf.Sin(far * 30), 0); break;
                    default: to = _model.Hold; break;
                }
            // Straight there when it's holding the gun, so it never slips.
            to = Vector3.Lerp(rest, to, busy);
            _leftAt = busy > 0 ? Vector3.Lerp(_leftAt, to, 1 - Mathf.Exp(-28 * dt)) : to;
            _left.localPosition = _leftAt;
        }

        private Vector3 RestLeft(GunDef gun) => gun.TwoHanded ? _model.Hold : new Vector3(-0.10f, -0.42f, -0.10f);

        private string _pumpOf;
        private Vector3 _pumpRest;

        private Vector3 PumpRest()
        {
            if (_pumpOf == _held.Gun.Id) return _pumpRest;
            _pumpOf = _held.Gun.Id;
            return _pumpRest = _model.PartAt("Pump", Vector3.zero); // it has only just been taken out, so it's at rest
        }

        // ---------- Empty cases ----------

        private void Eject(GunDef gun)
        {
            ref var c = ref _cases[_nextCase];
            _nextCase = (_nextCase + 1) % Cases;
            bool shell = gun.Kind == GunKind.Shotgun;
            c.Body.localPosition = _rig.localPosition + _rig.localRotation * new Vector3(0.045f, 0.13f, 0.03f);
            c.Body.localRotation = Quaternion.Euler(90, 0, 0);
            c.Body.localScale = shell ? new Vector3(0.026f, 0.028f, 0.026f) : new Vector3(0.014f, 0.017f, 0.014f);
            ModelLibrary.Paint(c.Body.GetComponent<Renderer>(), ModelLibrary.Colour(shell ? "#e2352f" : "#f2b632"));
            c.Speed = new Vector3(Random.Range(0.8f, 1.2f), Random.Range(1, 1.5f), Random.Range(-0.35f, 0.05f));
            c.Spin = Random.insideUnitSphere * 1100;
            c.Left = 0.5f;
            c.Body.gameObject.SetActive(true);
        }

        private void DrawCases(float dt)
        {
            for (int i = 0; i < Cases; i++)
            {
                ref var c = ref _cases[i];
                if (c.Left <= 0) continue;
                c.Left -= dt;
                if (c.Left <= 0) { c.Body.gameObject.SetActive(false); continue; }
                c.Speed += Vector3.down * (7 * dt);
                c.Body.localPosition += c.Speed * dt;
                c.Body.localRotation = Quaternion.Euler(c.Spin * dt) * c.Body.localRotation;
            }
        }
    }
}
