using System;
using System.Collections.Generic;
using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Draws one of the things on a platform that hurt. Where it is comes from Traps in core, for the very moment that's being drawn, so what you see is what hits you.
    /// Anything that strikes shows it half a second before.
    /// </summary>
    public sealed class TrapView
    {
        private const float SawTurns = 900, Recoil = 0.35f;
        private static readonly Color Danger = new Color(1, 0.16f, 0.1f);

        private readonly TrapDef _t;
        private readonly ModelLibrary _library;
        private readonly Transform _root;
        private readonly Vector3 _at;
        private readonly List<Transform> _balls = new List<Transform>();
        private readonly float _length;
        private Transform _part, _second;
        private Renderer _zone;
        private float _shown = -1;

        public TrapView(TrapDef t, ModelLibrary library, Transform platform, bool first)
        {
            _t = t;
            _library = library;
            _at = CourseView.ToUnity(t.At);
            _root = new GameObject(t.Kind.ToString()).transform;
            _root.SetParent(platform, false);
            var path = new Vector3(t.A, t.Kind == TrapKind.Flame ? t.D : 0, t.B);
            switch (t.Kind)
            {
                case TrapKind.Sweeper:
                    if (first) library.Put("sweeper_hub", _root, new Vector3(_at.x, 0, _at.z));
                    _part = Holder(_at);
                    for (int i = 0; i < (int)t.B; i++)
                    {
                        float turn = -360f * i / t.B;
                        library.Put("sweeper_arm", _part, Vector3.zero, turn).localScale = new Vector3(1, 1, t.A - 0.15f);
                        library.Put("sweeper_tip", _part, Quaternion.Euler(0, turn, 0) * Vector3.forward * (t.A - 0.15f), turn);
                    }
                    break;
                case TrapKind.Stomper:
                    Zone(_at, t.A, t.B);
                    _part = Holder(_at);
                    library.Put("stomper", _part, Vector3.zero).localScale = new Vector3(t.A, 1.2f, t.B);
                    library.Put("stomper_shaft", _part, Vector3.up * 1.3f);
                    break;
                case TrapKind.Saw:
                    bool along = Mathf.Abs(t.B) > Mathf.Abs(t.A);
                    float slot = Mathf.Max(Mathf.Abs(t.A), Mathf.Abs(t.B)) * 2 + 1.5f;
                    library.Shape(PrimitiveType.Cube, library.Solid, ModelLibrary.Colour("#1e1b26"), _root, new Vector3(_at.x, 0.005f, _at.z), along ? new Vector3(0.24f, 0.03f, slot) : new Vector3(slot, 0.03f, 0.24f));
                    _part = library.Put("saw", _root, _at, along ? 90 : 0, t.C);
                    _second = _part.GetChild(0);
                    break;
                case TrapKind.Spikes:
                    string size = FormattableString.Invariant($"{t.A}x{t.B}");
                    library.Put("spike_plate_" + size, _root, _at);
                    _part = library.Put("spikes_" + size, _root, _at);
                    break;
                case TrapKind.Flame:
                    _length = path.magnitude;
                    library.Put("flame_pipe", _root, _at).localRotation = Quaternion.LookRotation(path);
                    _part = library.Put("flame_jet", _root, _at);
                    _part.localRotation = Quaternion.LookRotation(path);
                    break;
                case TrapKind.Cannon:
                    _length = path.magnitude;
                    _part = library.Put("cannon", _root, _at, 0, t.D);
                    _part.localRotation = Quaternion.LookRotation(path);
                    library.Shape(PrimitiveType.Cylinder, library.Solid, ModelLibrary.Colour("#484b6c"), _root, _at - path.normalized * t.D + Vector3.down * (17 + t.D * 1.6f), new Vector3(1.3f, 17, 1.3f));
                    break;
                case TrapKind.Boulder:
                    _length = path.magnitude;
                    break;
                case TrapKind.Geyser:
                    _part = library.Put("geyser", _root, _at);
                    break;
                case TrapKind.Ram:
                    float way = Mathf.Sign(t.A), wide = t.B / 3.2f;
                    Zone(_at + new Vector3(t.A / 2, 0, 0), Mathf.Abs(t.A) - 0.2f, t.B);
                    library.Put("ram_case", _root, _at, 90 * way, wide);
                    _part = library.Put("ram", _root, _at, 90 * way, wide);
                    break;
                case TrapKind.Laser:
                    _part = Holder(_at);
                    float half = t.A / 2;
                    library.Put("laser_post", _part, Vector3.left * (half + 0.15f), 90);
                    library.Put("laser_post", _part, Vector3.right * (half + 0.15f), -90);
                    foreach (var (thick, material, colour) in new[] { (0.1f, library.Glow, new Color(1, 0.85f, 0.82f)), (Traps.BeamRadius * 2, library.Faint, new Color(1, 0.05f, 0.1f, 0.85f)), (0.4f, library.Faint, new Color(1, 0.05f, 0.1f, 0.25f)) })
                        library.Shape(PrimitiveType.Cylinder, material, colour, _part, Vector3.zero, new Vector3(thick, half + 0.1f, thick)).transform.localRotation = Quaternion.Euler(0, 0, 90);
                    Mark(t.A, 0.3f).SetParent(_part, false);
                    break;
            }
        }

        private Transform Holder(Vector3 at)
        {
            var made = new GameObject("Part").transform;
            made.SetParent(_root, false);
            made.localPosition = at;
            return made;
        }

        /// <summary>The red glow a beam throws on the floor below it, which shows how near it is.</summary>
        private Transform Mark(float width, float length) =>
            _library.Shape(PrimitiveType.Cube, _library.Faint, new Color(1, 0.1f, 0.1f, 0.35f), _root, Vector3.up * (0.02f - _at.y), new Vector3(width, 0.02f, length)).transform;

        private void Zone(Vector3 middle, float width, float length) =>
            _zone = _library.Shape(PrimitiveType.Cube, _library.Faint, Danger, _root, new Vector3(middle.x, 0.015f, middle.z), new Vector3(width, 0.02f, length));

        /// <summary>How brightly the floor shows where it will land.</summary>
        private void Glow(float share)
        {
            if (Mathf.Abs(share - _shown) < 0.01f) return;
            _shown = share;
            ModelLibrary.Paint(_zone, new Color(Danger.r, Danger.g, Danger.b, 0.12f + 0.55f * share));
        }

        public void Draw(double now, float dt)
        {
            float warns = Traps.Warns(_t, now);
            float shake = warns > 0 ? Mathf.Sin((float)(now % 100) * 90) * 0.05f * warns : 0;
            switch (_t.Kind)
            {
                case TrapKind.Sweeper:
                    _part.localRotation = Quaternion.Euler(0, 90 - (float)(Traps.ArmAngle(_t, now, 0) * Mathf.Rad2Deg), 0);
                    break;
                case TrapKind.Stomper:
                    _part.localPosition = _at + new Vector3(shake, Traps.StompAt(_t, now) + 0.01f, 0);
                    Glow(warns);
                    break;
                case TrapKind.Saw:
                    _part.localPosition = CourseView.ToUnity(Traps.SlidesTo(_t, now));
                    _part.Rotate(0, 0, SawTurns * dt, Space.Self);
                    break;
                case TrapKind.Spikes:
                    float share = Traps.Extent(_t, now);
                    _part.localPosition = _at + Vector3.up * (share > 0 ? (share - 1) * 0.7f : -0.85f + 0.2f * warns); // the tips show first
                    break;
                case TrapKind.Flame:
                    float blows = Traps.Extent(_t, now);
                    Shown(_part, blows > 0 || warns > 0);
                    float flicker = 1 + 0.06f * Mathf.Sin((float)(now % 100) * 47), thick = blows > 0 ? 1.1f * flicker : 0.35f + 0.25f * warns;
                    _part.localScale = new Vector3(thick, thick, Mathf.Max(blows * _length, 0.5f * warns) * flicker);
                    _part.localRotation *= Quaternion.Euler(0, 0, 200 * dt);
                    break;
                case TrapKind.Cannon:
                    float since = Traps.Phase(_t, now) * _t.Period;
                    _part.localPosition = _at - _part.localRotation * Vector3.forward * (Recoil * Mathf.Exp(-6 * since));
                    Balls(now, "cannon_ball");
                    break;
                case TrapKind.Boulder:
                    Balls(now, "boulder");
                    break;
                case TrapKind.Geyser:
                    float high = Traps.Extent(_t, now);
                    bool up = high > 0;
                    _part.localScale = new Vector3(_t.A * (up ? 1 : 0.5f + 0.4f * warns), Mathf.Max(high * _t.B, _t.B * 0.38f * warns, 0.1f) * (1 + 0.04f * Mathf.Sin((float)(now % 100) * 31)), _t.A * (up ? 1 : 0.5f + 0.4f * warns));
                    _part.Rotate(0, 140 * dt, 0);
                    Shown(_part, up || warns > 0);
                    break;
                case TrapKind.Ram:
                    _part.localPosition = _at + new Vector3(_t.A * Traps.RamAt(_t, now) - Mathf.Sign(_t.A) * 0.12f, 0, shake);
                    Glow(warns);
                    break;
                case TrapKind.Laser:
                    _part.localPosition = CourseView.ToUnity(Traps.SlidesTo(_t, now));
                    break;
            }
        }

        private static void Shown(Transform part, bool on)
        {
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        private void Balls(double now, string model)
        {
            int n = 0;
            foreach (var ball in Traps.Balls(_t, now))
            {
                if (n == _balls.Count) _balls.Add(_library.Put(model, _root, Vector3.zero));
                var b = _balls[n++];
                Shown(b, true);
                b.localPosition = CourseView.ToUnity(ball);
                float gone = (ball - _t.At).Length();
                // They swell out of nowhere and burst at the end, both where there's nobody to be hit unseen.
                b.localScale = Vector3.one * (_t.D * Mathf.Clamp01(Mathf.Min(gone / 0.8f + 0.2f, (_length - gone) / 0.4f + 0.2f)));
                b.localRotation = Quaternion.LookRotation(new Vector3(_t.A, 0, _t.B)) * Quaternion.Euler(_t.Kind == TrapKind.Boulder ? gone / _t.D * Mathf.Rad2Deg : 0, 0, 0);
            }
            for (; n < _balls.Count; n++) Shown(_balls[n], false);
        }
    }
}
