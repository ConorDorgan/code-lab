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

        /// <summary>Something pulled back to its place that swings past it a little.</summary>
        private struct Spring
        {
            public float At, Speed;

            public void Step(float dt, float pull, float drag)
            {
                Speed += (-pull * At - drag * Speed) * dt;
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
        private Spring _back, _up, _roll, _dip;
        private float _drawn, _stride, _swayRight, _swayDown, _slide, _lag, _fell, _breath;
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

            // Breathing and walking.
            _breath += dt;
            float walk = pose.Grounded && !pose.Sliding ? Mathf.Clamp01(pose.Speed / 8) : 0, calm = Mathf.Lerp(0.12f, 1, hip);
            at += new Vector3(Mathf.Sin(_stride) * 0.012f, -Mathf.Abs(Mathf.Cos(_stride)) * 0.014f, 0) * (walk * calm);
            at.y += Mathf.Sin(_breath * 1.7f) * 0.0022f * calm;
            turn *= Quaternion.Euler(0, 0, Mathf.Sin(_stride) * 1.3f * walk * calm);

            // Lagging behind turns, jumps and landings, and tilting in a slide.
            turn *= Quaternion.Euler(-_swayDown * Mathf.Lerp(0.15f, 1, hip), -_swayRight * Mathf.Lerp(0.15f, 1, hip), _swayRight * 0.8f * hip);
            at += new Vector3(-_swayRight * 0.0035f, _swayDown * 0.003f, 0) * hip;
            at.y += (_lag + _dip.At) * Mathf.Lerp(0.2f, 1, hip);
            turn *= Quaternion.Euler(_lag * -70 * hip, 0, _slide * 17 * hip);
            at += new Vector3(-0.03f, -0.025f, 0) * (_slide * hip);

            // The kick. With the sights up it goes straight back, so they stay on what's being aimed at.
            at.z -= _back.At;
            turn *= Quaternion.Euler(-_up.At * Mathf.Lerp(0.22f, 1, hip), 0, _roll.At * Mathf.Lerp(0.3f, 1, hip));
            if (gun.ChargeTime > 0 && _held.Charge > 0) at += Random.insideUnitSphere * (0.0035f * _held.Charge * _held.Charge) + Vector3.back * (0.03f * _held.Charge);
            if (gun.SpinUp > 0) at += Random.insideUnitSphere * (0.0014f * _held.Spin);

            Reload(gun, ref at, ref turn);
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
            PlaceLeft(gun);
            DrawCases(dt);
        }

        private void TakeOut(HeldGun held)
        {
            _model?.Hide();
            _held = held;
            _model = Model(held.Gun);
            _model.Show(held);
            _drawn = 0;
            _back = _up = _roll = default;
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
            _back.Speed += 1.15f * gun.Shove;
            _up.Speed += 75 * gun.Shove;
            _roll.Speed += _side * 42 * gun.Shove;
            if (gun.Shells) Eject(gun);
        }

        private void Settle(GunPose pose, float dt)
        {
            float turnedRight = dt > 0 ? pose.Turned.x / dt : 0, turnedDown = dt > 0 ? pose.Turned.y / dt : 0, soon = 1 - Mathf.Exp(-13 * dt);
            _swayRight += (Mathf.Clamp(turnedRight * 0.017f, -6, 6) - _swayRight) * soon;
            _swayDown += (Mathf.Clamp(turnedDown * 0.017f, -5, 5) - _swayDown) * soon;
            _slide += ((pose.Sliding ? 1 : 0) - _slide) * (1 - Mathf.Exp(-11 * dt));
            _lag += ((pose.Grounded ? 0 : Mathf.Clamp(-pose.Rising * 0.0045f, -0.035f, 0.05f)) - _lag) * (1 - Mathf.Exp(-9 * dt));
            if (pose.Grounded && !_wasGrounded) _dip.Speed -= Mathf.Clamp(_fell * 0.055f, 0, 0.9f);
            _wasGrounded = pose.Grounded;
            _fell = pose.Grounded ? 0 : -pose.Rising;
            if (pose.Grounded) _stride = Mathf.Repeat(_stride + pose.Speed * dt * 1.35f, Mathf.PI * 2);

            for (int i = 0; i < 6; i++) // small steps, so stiff springs behave at any frame rate
            {
                _back.Step(dt / 6, 380, 24);
                _up.Step(dt / 6, 300, 20);
                _roll.Step(dt / 6, 260, 17);
                _dip.Step(dt / 6, 190, 19);
            }
        }

        private void Reload(GunDef gun, ref Vector3 at, ref Quaternion turn)
        {
            float busy = Mathf.SmoothStep(0, 1, _model.Busy), far = _held.Reloading;
            if (busy <= 0) return;
            switch (gun.Reload)
            {
                case ReloadStyle.Magazine:
                    float slap = far > 0.70f ? Mathf.Clamp01(1 - (far - 0.70f) / 0.12f) : 0; // as it goes home
                    at += new Vector3(-0.045f, 0.035f + 0.03f * slap, -0.02f) * busy;
                    turn *= Quaternion.Euler(-13 * busy - 6 * slap, 9 * busy, -24 * busy);
                    break;
                case ReloadStyle.Shells:
                    float push = Mathf.Clamp01(1 - far * 5);
                    at += new Vector3(-0.04f, -0.02f + 0.012f * push, 0.015f * push) * busy;
                    turn *= Quaternion.Euler(-16 * busy, 10 * busy, 26 * busy);
                    break;
                case ReloadStyle.Break:
                    at += new Vector3(-0.05f, 0.0f, 0) * busy;
                    turn *= Quaternion.Euler(-26 * busy, 0, -12 * busy);
                    break;
                case ReloadStyle.Cylinder:
                    at += new Vector3(-0.05f, 0.03f, 0) * busy;
                    turn *= Quaternion.Euler(-24 * busy, 12 * busy, 34 * busy);
                    break;
                case ReloadStyle.Hopper:
                    at += new Vector3(-0.03f, -0.07f, 0.03f) * busy + Vector3.up * (0.008f * Mathf.Sin(far * 60) * busy);
                    turn *= Quaternion.Euler(11 * busy, 0, (-9 + 4 * Mathf.Sin(far * 45)) * busy);
                    break;
                case ReloadStyle.Shake:
                    at += new Vector3(-0.04f, 0.045f * Mathf.Sin(far * 44), 0) * busy;
                    turn *= Quaternion.Euler(-20 * busy, 0, 20 * busy + 9 * Mathf.Sin(far * 44) * busy);
                    break;
            }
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
        private void PlaceLeft(GunDef gun)
        {
            float busy = Mathf.SmoothStep(0, 1, _model.Busy), far = _held.Reloading;
            Vector3 rest = gun.TwoHanded ? _model.Hold : new Vector3(-0.10f, -0.42f, -0.10f), to = rest;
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
            _left.localPosition = Vector3.Lerp(rest, to, busy);
        }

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
