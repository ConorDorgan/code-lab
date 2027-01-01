using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// What a runner seen from outside hits people with, in their right hand. It's swung wide, from out on the right, across and up on the left, so it shows
    /// from behind too. This moves the arm itself, over whatever the animator does with it, so the legs do as they like. While IsOut, whoever draws
    /// the runner hides anything else in that hand.
    /// </summary>
    public sealed class ClubInHand
    {
        private const float Bigger = 1.3f;                 // it's small from behind otherwise
        private const float Tip = 50;                     // degrees: the chicken follows the line of the arm
        private const float Time = 0.6f;

        private static readonly Vector3 KeptUpper = new Vector3(0.62f, -0.72f, 0.3f), KeptLower = new Vector3(0.35f, 0.62f, 0.7f), KeptTurn = new Vector3(8, 200, -10);

        private const float KnucklesLeft = 38;            // degrees: how far round to the left hold_bar's knuckles are, in guns.py

        private struct Key
        {
            public float When, On; // On is how much of the arm is the swing's
            public Vector3 Way;    // where the arm points, as the runner sees it
            public float Twist;    // of the chest, in degrees to the right
        }

        private static readonly Key[] Keys =
        {
            new Key { When = 0, On = 0.3f, Way = new Vector3(1, -0.4f, 0), Twist = 0 },
            new Key { When = 0.055f, On = 1, Way = new Vector3(1, 0.35f, -0.35f), Twist = 32 },
            new Key { When = Fighter.SmackLands, On = 1, Way = new Vector3(0.30f, 0.12f, 1), Twist = -8 },
            new Key { When = 0.20f, On = 1, Way = new Vector3(-0.75f, 0.25f, 0.75f), Twist = -38 },
            new Key { When = 0.42f, On = 1, Way = new Vector3(-0.72f, 0.55f, 0.6f), Twist = -34 },
            new Key { When = Time, On = 0, Way = new Vector3(0.2f, -0.5f, 0.8f), Twist = 0 },
        };

        private readonly Transform _body, _chest, _upper, _lower, _hand, _holder;
        private readonly WrappedHand _fist;
        private readonly Color? _shirt;
        private readonly ModelLibrary _library;
        private Club _wields;
        private GunModel _club;
        private Renderer[] _parts;
        private HeldGun _held;
        private Key _now, _start; // where the arm is, and where this swing began: straight from the last one, if it was still out
        private float _at = Time;
        private bool _cut, _onlyShadow, _kept;

        public IReadOnlyList<Renderer> Parts => _parts;
        public bool IsOut => _at < Time;

        /// <summary>shirt is what they wear if it isn't their style's own colour.</summary>
        public ClubInHand(Animator animator, ModelLibrary library, Style style, Color? shirt = null)
        {
            _library = library;
            _body = animator.transform;
            var bones = animator.GetComponentsInChildren<Transform>();
            _hand = bones.First(b => b.name == "Hand.R");
            _lower = _hand.parent;
            _upper = _lower.parent;
            _chest = bones.First(b => b.name == "Chest");
            _holder = new GameObject("Club").transform;
            _holder.SetParent(_body, false); // not in the hand, which is shrunk away
            var size = _body.lossyScale;
            _holder.localScale = new Vector3(1 / size.x, 1 / size.y, 1 / size.z) * Bigger;
            _shirt = shirt;
            _fist = new WrappedHand(library, "hold_bar", _holder, Color.white, Grip.BarWrist);
            Take(style);
        }

        /// <summary>Swaps it for the one in this style.</summary>
        public void Take(Style style)
        {
            _fist.Paint(Dresser.Hands(style, _shirt ?? Dresser.Colour(style, StylePart.Main)));
            var club = Club.Of(style);
            if (club == _wields) return;
            if (_club != null) Object.Destroy(_club.Root.gameObject);
            _wields = club;
            _held = new HeldGun(club.Gun);
            _club = new GunModel(_library, club.Gun, _holder, false);
            _parts = _club.Root.GetComponentsInChildren<Renderer>(true).Concat(_fist.Root.GetComponentsInChildren<Renderer>(true)).ToArray();
            Shade();
            _cut = true;
            Out(IsOut || _kept);
        }

        /// <summary>Held up to be looked at, when it isn't being swung.</summary>
        public bool Kept
        {
            set
            {
                if (value == _kept) return;
                _kept = _cut = value;
                if (value || !IsOut) Out(value);
            }
        }

        public void Swing()
        {
            _start = IsOut ? _now : Keys[0];
            _cut = !IsOut && !_kept;
            _at = 0;
            Out(true);
        }

        private void Out(bool on)
        {
            if (on) _club.Show(_held);
            else _club.Hide();
            _fist.Show(on);
            if (!on) WrappedHand.Hide(_hand, false);
        }

        /// <summary>Call each frame. True in the one when it's put away.</summary>
        public bool Step(float dt)
        {
            if (!IsOut) return false;
            if (_at + dt < Time) { _at += dt; return false; }
            End();
            return true;
        }

        public void End()
        {
            if (IsOut && !_kept) Out(false);
            _at = Time;
        }

        /// <summary>It hit someone, so its head whips round.</summary>
        public void Whip() { if (IsOut) _club.Whip(new Vector2(500, 1500)); }

        /// <summary>For seeing through their eyes, where another one is drawn.</summary>
        public void OnlyShadow(bool only)
        {
            if (only == _onlyShadow) return;
            _onlyShadow = only;
            Shade();
        }

        private void Shade()
        {
            foreach (var r in _parts) r.shadowCastingMode = _onlyShadow ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>Call after the animator has moved the arms.</summary>
        public void Late(float dt)
        {
            if (!IsOut && !_kept) return;
            if (_kept)
            {
                Point(_upper, _lower.position, _body.TransformDirection(KeptUpper), 1);
                Point(_lower, _hand.position, _body.TransformDirection(KeptLower), 1);
                _holder.rotation = _body.rotation * Quaternion.Euler(KeptTurn) * Quaternion.Euler(0, _wields.Shown, 0);
            }
            if (IsOut) Swung();
            // The fist turns round the handle until its knuckles are in line with the arm.
            var arm = Quaternion.Inverse(_holder.rotation) * (_hand.position - _lower.position);
            _fist.Root.localRotation = Quaternion.Euler(0, Mathf.Atan2(arm.x, arm.z) * Mathf.Rad2Deg + KnucklesLeft, 0);
            WrappedHand.Hide(_hand, true);
            _holder.position += _hand.position - _fist.Joint;
            _club.Wobble(Mathf.Min(dt, 0.05f), _cut);
            _cut = false;
        }

        private void Swung()
        {
            int i = 0;
            while (i < Keys.Length - 2 && _at >= Keys[i + 1].When) i++;
            Key from = i == 0 ? _start : Keys[i], to = Keys[i + 1];
            float k = Mathf.Clamp01((_at - from.When) / (to.When - from.When));
            k = i switch { 1 => k * k * (1.5f - 0.5f * k), 2 => 1 - (1 - k) * (1 - k), _ => Mathf.SmoothStep(0, 1, k) }; // faster and faster until it lands
            _now = new Key { On = Mathf.Lerp(from.On, to.On, k), Way = Vector3.Slerp(from.Way.normalized, to.Way.normalized, k), Twist = Mathf.Lerp(from.Twist, to.Twist, k) };
            float on = _now.On;
            var way = _body.TransformDirection(_now.Way);

            _chest.rotation = Quaternion.AngleAxis(_now.Twist, _body.up) * _chest.rotation;
            Point(_upper, _lower.position, way, on);
            Point(_lower, _hand.position, way, on);
            var turned = Quaternion.LookRotation(way, _body.up) * Quaternion.Euler(Tip, 0, 0);
            _holder.rotation = _kept ? Quaternion.Slerp(_holder.rotation, turned, on) : turned;
        }

        /// <summary>Turns a bone so its far end points that way. on is how much, 0 to 1.</summary>
        internal static void Point(Transform bone, Vector3 end, Vector3 way, float on) =>
            bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(end - bone.position, way), on) * bone.rotation;
    }
}
