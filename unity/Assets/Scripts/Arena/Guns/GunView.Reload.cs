using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Reloading in first person. What each gun's owner does is in Reload, and ReloadPlay keeps its time. Here the gun is moved about in front of them, the left hand
    /// goes where it's told with its fingers opening and closing, and whatever it lets go of falls out of view.
    /// </summary>
    public sealed partial class GunView
    {
        private static readonly Vector3 Guard = new Vector3(0, 0.045f, 0.076f);            // what a gun turns over round
        private static readonly Vector3 ElbowLeft = new Vector3(-0.40f, -0.62f, 0.08f);    // about where that elbow is, in view
        private const float BitGravity = 7, MostBits = 90;

        /// <summary>Something that has been let go of, or a drop of what's poured.</summary>
        private struct Bit
        {
            public Transform Body;
            public string Kind;
            public Vector3 Speed, Spin;
            public float Left, Lasts, Size, Falls;
            public bool Shrinks;
        }

        private readonly ReloadPlay _play = new ReloadPlay();
        private readonly List<Bit> _bits = new List<Bit>();
        private readonly Dictionary<string, Stack<Transform>> _spares = new Dictionary<string, Stack<Transform>>();
        private readonly Dictionary<string, Transform> _brought = new Dictionary<string, Transform>();
        private static GunSolids _solids;
        private HandFit _fit;
        private float _tossed; // how far out of the gun's way the right hand is while it turns over in the air
        private float _poured;
        private bool _handsOut;

        /// <summary>Makes what this gun's reload needs, so the first one doesn't stutter.</summary>
        private void PrepareReload(GunDef gun)
        {
            if (!(Reload.Of(gun.Id) is { } script)) return;
            LookWith("hand_grip", true);
            if (gun.TwoHanded) LookWith("hand_" + gun.Model, false);
            foreach (var prop in script.Props) Brought(prop.Model);
            foreach (var drop in script.Drops) if (drop.Model != null) Spare("model " + drop.Model, Body(drop.Model));
        }

        /// <summary>Call before the model is drawn, as it moves parts of that.</summary>
        private void StepReload(GunPose pose, float dt)
        {
            bool busy = _smacked < SmackTime || _climbs > 0 || _vaults > 0 || _play.Finishes && (pose.Aimed > 0 || _held.Charge > 0 || _held.Spin > 0);
            _play.Step(_held, _model, busy, dt);
            if (_play.Script == null) return;
            foreach (var cue in _play.Script.Cues)
                if (_play.Is(cue.When))
                {
                    Heard?.Invoke(cue.Sound);
                    _slap.Speed += cue.Knock;
                }
        }

        /// <summary>Takes the gun from where it's carried to where the reload has it. What comes back is where the hand is, which is the same unless the gun is in the air.</summary>
        private (Vector3 At, Quaternion Turn) Reloads(GunDef gun, float aim, ref Vector3 at, ref Quaternion turn, float dt)
        {
            float share = Mathf.SmoothStep(0, 1, _play.Share);
            Vector3 to = Vector3.zero, angle = Vector3.zero;
            if (_play.Shows)
            {
                var (by, way) = _play.Script.Pose(_play.Time);
                (to, angle) = (CourseView.ToUnity(by), CourseView.ToUnity(way));
                foreach (var toy in _play.Script.Toys)
                    if (toy.Part == null && toy.At(_play.Time) is var on && on != 0) { to += CourseView.ToUnity(toy.By) * on; angle += CourseView.ToUnity(toy.Turn) * on; }
                at = Vector3.Lerp(at, CourseView.ToUnity(gun.Carry) + Aside, aim * share); // the sights come down for it
            }
            float soon = 1 - Mathf.Exp(-38 * dt);
            _reloadAt += (to * share - _reloadAt) * soon;
            _reloadTurn += (angle * share - _reloadTurn) * soon;
            at += _reloadAt + Vector3.up * _slap.At;
            turn *= Quaternion.Euler(_reloadTurn) * Quaternion.Euler(-200 * _slap.At, 0, 0);
            var held = (at, turn);
            _tossed = 0;
            if (_play.Shows && _play.Time > _play.Script.TossFrom && _play.Time < _play.Script.TossTo)
            {
                float k = Mathf.InverseLerp(_play.Script.TossFrom, _play.Script.TossTo, _play.Time);
                var round = at + turn * Guard;
                turn *= Quaternion.AngleAxis(-360 * _play.Script.Flips * Mathf.SmoothStep(0, 1, (k - 0.14f) / 0.72f) * share, Vector3.right);
                at = round - turn * Guard + Vector3.up * (0.62f * k * (1 - k) * share);
                _tossed = Mathf.Sin(k * Mathf.PI) * share;
            }
            return held;
        }

        /// <summary>Both hands while it goes on, what the left one has brought, and what falls. held is where the gun would be if it weren't in the air.</summary>
        private void PlaceReload(GunDef gun, (Vector3 At, Quaternion Turn) held, float dt)
        {
            if (!_play.Shows)
            {
                if (_handsOut) PutHandsAway();
                return;
            }
            if (!_handsOut) _fit.Forget();
            _handsOut = true;
            Show(_right, false);
            Show(_left, false);
            var carry = CourseView.ToUnity(gun.Carry) + Aside;
            PlaceLookHand(LookWith("hand_grip", true), held.At + Dropped * _tossed, held.Turn * Quaternion.Euler(-14 * _tossed, 0, 0), carry);

            // The one that's made closed round this gun until it lets go, and then the one with fingers that move.
            bool holds = gun.TwoHanded && _play.OnHold;
            var closed = gun.TwoHanded ? LookWith("hand_" + gun.Model, false) : null;
            if (closed != null && !holds) { Show(closed.Whole, false); Show(closed.Arm, false); }
            var (hand, close, roll) = _play.Hand(_model, held.At, held.Turn);
            float away = 1 - Mathf.SmoothStep(0, 1, _play.Share);
            if (holds) PlaceLookHand(closed, held.At + held.Turn * (_model.Hold + _model.PartAt("Pump", Vector3.zero) - PumpRest()), held.Turn, carry + _model.Hold);
            float time = _play.Time;
            _fit.Clear();
            if (!holds)
            {
                // Left off half way, it goes back to the gun, or down out of view if that only takes one.
                hand = Vector3.Lerp(hand, gun.TwoHanded ? held.At + held.Turn * _model.Hold : new Vector3(-0.24f, -0.55f, 0.34f), away);
            }
            Show(_swinger, !holds);

            foreach (var prop in _play.Script.Props)
            {
                var body = Brought(prop.Model);
                bool on = time >= prop.From && time < prop.To && away < 0.5f;
                Show(body, on);
                if (!on) continue;
                var (by, way) = Reload.Between(prop.Keys, time);
                var turn = held.Turn * Quaternion.Euler(CourseView.ToUnity(way));
                body.localPosition = hand + turn * CourseView.ToUnity(prop.At + by);
                body.localRotation = turn * Quaternion.Euler(CourseView.ToUnity(prop.Turn));
                body.localScale = Vector3.one * prop.Size;
                _fit.Add(_solids.Of(prop.Model), body.localPosition, body.localRotation, prop.Size);
            }
            if (!holds)
            {
                _loose.Step(close, 4, 0, 0.25f, _breath, dt);
                KeepOut(gun);
                _fit.Add(_solids.Of("hand_grip"), held.At, held.Turn);
                _fit.Place(hand, ElbowLeft, Quaternion.Euler(0, 0, roll), close, dt);
            }
            foreach (var drop in _play.Script.Drops) if (_play.Is(drop)) LetGo(drop);
            _play.Seen();
            foreach (var pour in _play.Script.Pours) if (time >= pour.From && time < pour.To && away <= 0) Pours(pour, dt);
        }

        /// <summary>The left hand can't go into any of this gun.</summary>
        private void KeepOut(GunDef gun)
        {
            _fit.Add(_solids.Of(gun.Id + "/Body"), _rig.localPosition, _rig.localRotation);
            foreach (string part in _model.Showing())
            {
                var (at, turn) = _model.Where(part);
                _fit.Add(_solids.Of(gun.Id + "/" + part), _rig.localPosition + _rig.localRotation * at, _rig.localRotation * turn);
            }
        }

        private void PutHandsAway()
        {
            _loose.Free();
            _handsOut = false;
            _poured = 0;
            foreach (var body in _brought.Values) Show(body, false);
            if (_look != null) return;
            Show(_swinger, false);
            Show(_lookArmRight, false);
            Show(_lookArmLeft, false);
            foreach (var hand in _lookHands.Values) Show(hand.Whole, false);
        }

        // ---------- What falls ----------

        private void LetGo(Reload.Drop drop)
        {
            int many = drop.EachMissing ? Mathf.Clamp(_play.Missing, 1, 6) : 1;
            for (int i = 0; i < many; i++)
            {
                string kind = drop.Part != null ? _model.Gun.Id + " " + drop.Part : "model " + drop.Model;
                var body = Spare(kind, null) ?? (drop.Part != null ? _model.Copy(drop.Part, _lens) : Body(drop.Model));
                var (at, turn) = drop.Part != null ? _model.Where(drop.Part) : (CourseView.ToUnity(drop.At), Quaternion.identity);
                if (drop.From != null)
                {
                    at = _play.Moved(_model, drop.From, at);
                    turn = _model.Where(drop.From).Turn;
                }
                var loose = many > 1 ? new Vector3(Random.Range(-0.045f, 0.045f), Random.Range(-0.03f, 0.03f), Random.Range(-0.03f, 0.03f)) : Vector3.zero;
                body.localPosition = _rig.localPosition + _rig.localRotation * (at + loose);
                body.localRotation = _rig.localRotation * turn;
                body.localScale = Vector3.one * drop.Size;
                _bits.Add(new Bit { Body = body, Kind = kind, Speed = CourseView.ToUnity(drop.Speed) + loose * 7, Spin = CourseView.ToUnity(drop.Spin) * (many > 1 ? Random.Range(0.6f, 1.3f) : 1), Left = 1.1f, Lasts = 1.1f, Size = drop.Size, Falls = BitGravity });
            }
        }

        private void Pours(Reload.Pour pour, float dt)
        {
            _poured += pour.Rate * dt;
            for (; _poured >= 1; _poured--)
            {
                if (_bits.Count >= MostBits) continue;
                var body = Spare(pour.Colour, null);
                if (!body)
                {
                    var made = Library.Shape(PrimitiveType.Sphere, pour.Falls < 0 ? Library.Glow : Library.Solid, ModelLibrary.Colour(pour.Colour), _lens, Vector3.zero, Vector3.one);
                    made.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    made.receiveShadows = false;
                    body = made.transform;
                }
                float size = pour.Size * Random.Range(0.75f, 1.25f);
                body.gameObject.SetActive(true);
                body.localPosition = _rig.localPosition + _rig.localRotation * (CourseView.ToUnity(pour.At) + Random.insideUnitSphere * pour.Size * 0.6f);
                body.localScale = Vector3.one * size;
                _bits.Add(new Bit { Body = body, Kind = pour.Colour, Speed = CourseView.ToUnity(pour.Speed) + Random.insideUnitSphere * pour.Spread, Left = pour.Lasts, Lasts = pour.Lasts, Size = size, Falls = pour.Falls, Shrinks = true });
            }
        }

        private void DrawBits(float dt)
        {
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Left -= dt;
                if (b.Left <= 0)
                {
                    Spare(b.Kind, b.Body);
                    _bits.RemoveAt(i);
                    continue;
                }
                b.Speed += Vector3.down * (b.Falls * dt);
                b.Body.localPosition += b.Speed * dt;
                if (b.Shrinks) b.Body.localScale = Vector3.one * (b.Size * Mathf.Min(1, 3 * b.Left / b.Lasts));
                else b.Body.localRotation = Quaternion.Euler(b.Spin * dt) * b.Body.localRotation;
                _bits[i] = b;
            }
        }

        private void ClearBits()
        {
            foreach (var b in _bits) Spare(b.Kind, b.Body);
            _bits.Clear();
        }

        /// <summary>Puts one of these away for the next time, or with null takes one out again if there is one.</summary>
        private Transform Spare(string kind, Transform body)
        {
            if (!_spares.TryGetValue(kind, out var kept)) _spares[kind] = kept = new Stack<Transform>();
            if (body)
            {
                body.gameObject.SetActive(false);
                kept.Push(body);
                return body;
            }
            if (kept.Count == 0) return null;
            body = kept.Pop();
            body.gameObject.SetActive(true);
            return body;
        }

        private Transform Body(string model)
        {
            var body = Library.Put(model, _lens, Vector3.zero);
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r.TryGetComponent<Insides>(out var insides)) Destroy(insides);
                GunModel.Unshade(r);
            }
            return body;
        }

        private Transform Brought(string model)
        {
            if (_brought.TryGetValue(model, out var body)) return body;
            _brought[model] = body = Body(model);
            body.gameObject.SetActive(false);
            return body;
        }
    }
}
