using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Having a good look at the gun in hand. What each one does is in Inspect. Here the gun is held up in the middle, as far away as it takes to fit, and the hands on
    /// it come off their arms: each turns with the gun, and its forearm goes along with it as soon as the wrist has bent as far as it may.
    /// </summary>
    public sealed partial class GunView
    {
        private const float LookIn = 0.34f, LookOut = 0.36f, LookDrops = 0.11f; // seconds to bring it up, to put it back, and to drop everything for something else
        private const float WristBends = 26, Forearm = 0.36f;                  // degrees, and metres
        private const float FitsHigh = 0.90f, FitsWide = 0.74f, LookNear = 0.20f; // the share of the view it may fill, and the nearest any of it comes
        private const float LongHalf = 0.36f;                                  // half the length of the longest gun that's seen whole

        /// <summary>A hand without its arm, which joins at the wrist. Arm is the way the arm runs with the wrist straight, as guns.py made it.</summary>
        private sealed class LookHand
        {
            public Transform Whole, Arm;
            public Vector3 Wrist, Way;
        }

        /// <summary>A sound one of its parts makes.</summary>
        public event System.Action<string> Heard;

        public bool IsInspecting => _look != null;

        private readonly Dictionary<string, LookHand> _lookHands = new Dictionary<string, LookHand>();
        private Inspect _look;
        private float _looked, _lookWas, _lookFades; // seconds into it, the same a frame ago, and 1 until it's dropped
        private bool _lookDrops;
        private float[] _lookAway;
        private Transform _lookArmRight, _lookArmLeft;
        private LookHand _lookRight, _lookLeft;

        /// <summary>Starts a look at whatever's in hand, unless that hand is busy.</summary>
        public void Inspect()
        {
            if (_look != null || !_lens) return;
            if (_held != null)
            {
                if (!_shown || _drawn < 0.9f || MustDrop(_held, 0)) return;
                _look = FootRace.Inspect.Of(_held.Gun.Id);
                FarEnough(_lookBox = Worth(_model.Box));
                _lookRight = LookWith(_held.Gun.Kind == GunKind.Melee ? "hand_kipper" : "hand_grip", true);
                _lookLeft = _held.Gun.TwoHanded ? LookWith("hand_" + _held.Gun.Model, false) : null;
            }
            else if (_carries && _carry.gameObject.activeSelf && (_carrying == "pistol" || _carrying == "sniper") && _takes >= 1)
            {
                _look = FootRace.Inspect.Of(null);
                FarEnough(CarriedBox());
            }
            else return;
            _looked = _lookWas = 0;
            _lookFades = 1;
            _lookDrops = false;
        }

        private bool MustDrop(HeldGun held, float aimed) =>
            aimed > 0 || _smacked < SmackTime || _climbs > 0 || _vaults > 0 || held != null && (held.Reloading > 0 || _model.Busy > 0 || held.Charge > 0 || held.Spin > 0);

        /// <summary>Moves it on. Call before the model is drawn, as it moves parts of that.</summary>
        private void StepLook(float aimed, float dt)
        {
            if (_look == null) return;
            _lookWas = _looked;
            _looked += dt;
            _lookDrops |= MustDrop(_held, aimed);
            if (_lookDrops) _lookFades -= dt / LookDrops;
            if (_looked >= _look.Time || _lookFades <= 0) { EndLook(); return; }
            foreach (var toy in _look.Toys)
            {
                float on = toy.At(_looked) * _lookFades;
                if (toy.Part != null && on != 0 && _held != null) _model.Play(toy.Part, CourseView.ToUnity(toy.By) * on, Quaternion.Euler(CourseView.ToUnity(toy.Turn) * on));
                if (toy.Sound != null && !_lookDrops && _lookWas <= toy.From && _looked > toy.From) Heard?.Invoke(toy.Sound);
            }
            if (!_lookDrops && _lookWas < _look.Catch && _looked >= _look.Catch)
            {
                _slap.Speed -= 0.55f; // it lands in the hand
                Heard?.Invoke("gun_thunk");
            }
        }

        private void EndLook()
        {
            _look = null;
            if (!_lookArmRight) return;
            Show(_lookArmRight, false);
            Show(_lookArmLeft, false);
            foreach (var hand in _lookHands.Values) Show(hand.Whole, false);
        }

        /// <summary>How much of where it's held is the look's.</summary>
        private float LookShare => _look == null ? 0 : Mathf.SmoothStep(0, 1, _looked / LookIn) * Mathf.SmoothStep(0, 1, (_look.Time - _looked) / LookOut) * Mathf.SmoothStep(0, 1, _lookFades);

        /// <summary>Works out how far away it has to be at each key for all of this box to be in view.</summary>
        private void FarEnough(Bounds box)
        {
            float high = Mathf.Tan(Lens * Mathf.Deg2Rad / 2), wide = high * (_camera ? Mathf.Clamp(_camera.aspect, 1.2f, 1.8f) : 1.6f);
            _lookAway = _look.Keys.Select(key =>
            {
                var turn = Quaternion.Euler(CourseView.ToUnity(key.Turn));
                float away = 0.32f;
                for (int i = 0; i < 8; i++)
                {
                    var at = turn * Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1));
                    away = Mathf.Max(away, Mathf.Max(Mathf.Max(Mathf.Abs(at.y) / (high * FitsHigh), Mathf.Abs(at.x) / (wide * FitsWide)), LookNear) - at.z);
                }
                return away;
            }).ToArray();
        }

        /// <summary>A long gun is looked at near its grip, where everything is, and the end of its barrel may leave the view.</summary>
        private static Bounds Worth(Bounds box)
        {
            Vector3 middle = box.center, half = box.extents;
            if (half.z > LongHalf)
            {
                half.z = LongHalf + (half.z - LongHalf) * 0.35f;
                middle.z = Mathf.Min(middle.z, 0.20f);
            }
            return new Bounds(middle, half * 2);
        }

        /// <summary>Where its middle is and how it's turned, between two keys.</summary>
        private (Vector3 At, Quaternion Turn) LookPose()
        {
            var keys = _look.Keys;
            int i = 0;
            while (i < keys.Length && keys[i].When <= _looked) i++;
            int a = Mathf.Max(0, i - 1), b = Mathf.Min(i, keys.Length - 1);
            float k = a == b ? 0 : Mathf.SmoothStep(0, 1, (_looked - keys[a].When) / (keys[b].When - keys[a].When));
            Vector3 At(int n) => new Vector3(keys[n].Right, keys[n].Up, _lookAway[n]);
            var turn = Quaternion.Slerp(Quaternion.Euler(CourseView.ToUnity(keys[a].Turn)), Quaternion.Euler(CourseView.ToUnity(keys[b].Turn)), k);
            return (Vector3.Lerp(At(a), At(b), k), turn);
        }

        /// <summary>Takes a gun from where it's carried to where it's looked at. Held is where the hands are, which is the same unless it's in the air.</summary>
        private (Vector3 At, Quaternion Turn) Looked(Vector3 middle, ref Vector3 at, ref Quaternion turn)
        {
            float share = LookShare;
            var (to, way) = LookPose();
            foreach (var toy in _look.Toys)
            {
                float on = toy.Part == null ? toy.At(_looked) : 0;
                if (on == 0) continue;
                to += CourseView.ToUnity(toy.By) * on;
                way *= Quaternion.Euler(CourseView.ToUnity(toy.Turn) * on);
            }
            to += Trail() + Vector3.up * _slap.At;
            at = Vector3.Lerp(at, to - way * middle, share);
            turn = Quaternion.Slerp(turn, way, share);
            var held = (at, turn);
            float air = Mathf.Clamp01((_looked - _look.Throw) / (_look.Catch - _look.Throw));
            if (air > 0 && air < 1 && _look.Throw < _look.Time)
            {
                var centre = at + turn * middle + Vector3.up * (0.16f * 4 * air * (1 - air));
                turn *= Quaternion.AngleAxis(-360 * _look.Flips * air, Vector3.right);
                at = centre - turn * middle;
            }
            return held;
        }

        // ---------- The hands ----------

        private LookHand LookWith(string model, bool right)
        {
            if (!_lookArmRight)
            {
                _lookArmRight = Arm("arm_bare", true);
                _lookArmLeft = Arm("arm_bare", false);
            }
            if (_lookHands.TryGetValue(model, out var made)) return made;
            var whole = new GameObject(model).transform;
            whole.SetParent(_lens, false);
            var hand = Hand(model);
            hand.SetParent(whole, false);
            made = new LookHand
            {
                Whole = whole, Arm = right ? _lookArmRight : _lookArmLeft,
                Wrist = whole.InverseTransformPoint(hand.GetComponentsInChildren<Transform>(true).First(t => t.name == "Wrist").position),
                // As in on_grip, on_tail, over and under in guns.py.
                Way = (model == "hand_grip" ? new Vector3(0.10f, -0.46f, -0.80f) : model == "hand_kipper" ? new Vector3(0.16f, -0.50f, -0.78f)
                    : model == "hand_coffee_grinder" ? new Vector3(-0.50f, -0.60f, -0.62f) : new Vector3(-0.42f, -0.52f, -0.70f)).normalized
            };
            return _lookHands[model] = made;
        }

        /// <summary>The way a forearm runs from a wrist: towards where its elbow would be, but no further from straight than a wrist bends.</summary>
        private static Vector3 ArmFrom(Vector3 wrist, Vector3 straight, Vector3 elbow) =>
            Vector3.RotateTowards(straight, (elbow - wrist).normalized, WristBends * Mathf.Deg2Rad, 0);

        private void PlaceLookHand(LookHand hand, Vector3 at, Quaternion turn, Vector3 carried)
        {
            Show(hand.Whole, true);
            Show(hand.Arm, true);
            hand.Whole.SetLocalPositionAndRotation(at, turn);
            var wrist = at + turn * hand.Wrist;
            var elbow = wrist + ArmFrom(wrist, turn * hand.Way, carried + hand.Wrist + hand.Way * Forearm);
            if (hand.Arm == _lookArmLeft)
            {
                _fit.Clear();
                KeepOut(_held.Gun);
                elbow = _fit.Elbow(wrist, elbow);
            }
            Reach(hand.Arm, wrist, elbow, Quaternion.identity);
        }

        /// <summary>Instead of the hands that are made in one with their arms. held is where the gun would be if it weren't in the air.</summary>
        private void PlaceLookHands(GunDef gun, (Vector3 At, Quaternion Turn) held)
        {
            Show(_right, false);
            Show(_left, false);
            var carry = CourseView.ToUnity(gun.Carry) + Aside;
            // Down and out of the way while it turns over in the air.
            float air = Mathf.Clamp01((_looked - _look.Throw) / (_look.Catch - _look.Throw)), drop = Mathf.Sin(air * Mathf.PI);
            PlaceLookHand(_lookRight, held.At + Dropped * drop, held.Turn * Quaternion.Euler(-14 * drop, 0, 0), carry);

            // The left hand that's made closed round this gun until it lets go, and then the one with fingers that move.
            Vector3 low = new Vector3(-0.34f, -0.50f, 0.36f), from = low;
            float free = 1;
            if (_lookLeft != null)
            {
                free = Mathf.SmoothStep(0, 1, Mathf.Min((_looked - _look.Free) / 0.22f, (_look.Holds + 0.05f - _looked) / 0.22f)) * Mathf.SmoothStep(0, 1, _lookFades);
                var on = _model.Hold + _model.PartAt("Pump", Vector3.zero) - PumpRest();
                from = Vector3.Lerp(held.At + held.Turn * on, low, free);
                if (free < 0.001f) PlaceLookHand(_lookLeft, held.At + held.Turn * on, held.Turn, carry + _model.Hold);
                else { Show(_lookLeft.Whole, false); Show(_lookArmLeft, false); }
            }

            // Whatever the free hand's nearest to having hold of.
            Inspect.Touch touch = null;
            float near = 0.01f;
            foreach (var t in _look.Touches)
                if (Mathf.SmoothStep(0, 1, Mathf.Min(_looked - t.From, t.To - _looked) / 0.2f) * Mathf.SmoothStep(0, 1, _lookFades) is var k && k > near) (touch, near) = (t, k);
            if (free < 0.001f || touch == null && free > 0.999f)
            {
                _fit.Forget();
                return;
            }
            var at = from;
            float roll = 75, close = 0.5f;
            if (touch != null) Touches(touch, held, near, ref at, ref roll, ref close);
            Show(_swinger, true);
            _loose.Step(close, 4, 0, 0.1f, _breath, Time.deltaTime);
            _fit.Clear();
            KeepOut(gun);
            _fit.Add(_solids.Of("hand_grip"), _lookRight.Whole.localPosition, _lookRight.Whole.localRotation);
            _fit.Place(at, at + new Vector3(-0.17f, -0.27f, -0.17f) * 2, Quaternion.Euler(0, 0, roll), close, Time.deltaTime);
        }

        /// <summary>Takes the free hand from where it is to what it touches. near is how nearly it's there.</summary>
        private void Touches(Inspect.Touch touch, (Vector3 At, Quaternion Turn) held, float near, ref Vector3 at, ref float roll, ref float close)
        {
            // It follows the part it has hold of.
            Vector3 spot = CourseView.ToUnity(touch.At);
            if (touch.Part != null)
            {
                var pivot = _model.RestOf(touch.Part);
                foreach (var toy in _look.Toys)
                    if (toy.Part == touch.Part && toy.At(_looked) is var by && by != 0) spot = pivot + Quaternion.Euler(CourseView.ToUnity(toy.Turn) * by) * (spot - pivot) + CourseView.ToUnity(toy.By) * by;
            }
            // Round the near side to get there, and over the top for the far side, with the palm towards the gun.
            Vector3 from = at, to = held.At + held.Turn * spot;
            var round = held.At + held.Turn * new Vector3(-0.20f, spot.x > -0.03f && spot.y > 0.05f ? 0.27f : spot.y, spot.z);
            at = Vector3.Lerp(from, to, near) + 4 * near * (1 - near) * (round - (from + to) / 2);
            roll = Mathf.Lerp(roll, spot.x > 0.03f ? -75 : Mathf.Clamp(Mathf.Atan2(0.10f - spot.y, 0.04f - spot.x) * Mathf.Rad2Deg, -85, 85), near);
            close = Mathf.Lerp(close, touch.Fist ? 0.8f : 0.12f, near);
        }

        // ---------- The courses' guns ----------

        private Bounds CarriedBox()
        {
            var box = new Bounds();
            bool any = false;
            foreach (var part in _carries.GetChild(0).GetComponentsInChildren<MeshFilter>())
                for (int i = 0; i < 8; i++)
                {
                    var b = part.sharedMesh.bounds;
                    var corner = _carry.InverseTransformPoint(part.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1))));
                    if (any) box.Encapsulate(corner); else box = new Bounds(corner, Vector3.zero);
                    any = true;
                }
            return _lookBox = Worth(box);
        }

        private Bounds _lookBox;
        private static readonly Vector3 Dropped = new Vector3(0.10f, -0.42f, -0.06f); // where the right hand goes while what it held is in the air
        private static readonly Vector3 BarWay = new Vector3(0.597f, -0.242f, -0.765f); // the arm of hold_bar, as club_hand in guns.py has it
    }
}
