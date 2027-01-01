using System.Linq;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// The rubber chicken in the right hand of a runner seen from outside. It's swung wide, from out on the right, across and up on the left, so it shows
    /// from behind too. This moves the arm itself, over whatever the animator does with it, so the legs do as they like. While IsOut, whoever draws
    /// the runner hides anything else in that hand.
    /// </summary>
    public sealed class ClubInHand
    {
        private const float Grip = 0.09f, Bigger = 1.45f; // it's small from behind otherwise
        private const float Tip = 62;                     // degrees: the chicken follows the line of the arm
        private const float Time = 0.6f;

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
        private readonly GunModel _club;
        private readonly Renderer[] _parts;
        private readonly HeldGun _held = new HeldGun(GunCatalog.Smacker);
        private Key _now, _start; // where the arm is, and where this swing began: straight from the last one, if it was still out
        private float _at = Time;
        private bool _cut, _onlyShadow;

        public bool IsOut => _at < Time;

        public ClubInHand(Animator animator, ModelLibrary library)
        {
            _body = animator.transform;
            var bones = animator.GetComponentsInChildren<Transform>();
            _hand = bones.First(b => b.name == "Hand.R");
            _lower = _hand.parent;
            _upper = _lower.parent;
            _chest = bones.First(b => b.name == "Chest");
            _holder = new GameObject("Club").transform;
            _holder.SetParent(_hand, false);
            _holder.position = _hand.position + _hand.up * Grip;
            var size = _hand.lossyScale;
            _holder.localScale = new Vector3(1 / size.x, 1 / size.y, 1 / size.z) * Bigger;
            _club = new GunModel(library, GunCatalog.Smacker, _holder, false);
            _parts = _holder.GetComponentsInChildren<Renderer>(true);
            _club.Hide();
        }

        public void Swing()
        {
            _start = IsOut ? _now : Keys[0];
            _cut = !IsOut;
            _at = 0;
            _club.Show(_held);
        }

        /// <summary>Call each frame. True in the one when it's put away.</summary>
        public bool Step(float dt)
        {
            if (!IsOut || (_at += dt) < Time) return false;
            End();
            return true;
        }

        public void End()
        {
            _at = Time;
            _club.Hide();
        }

        /// <summary>It hit someone, so its head whips round.</summary>
        public void Whip() { if (IsOut) _club.Whip(new Vector2(500, 1500)); }

        /// <summary>For seeing through their eyes, where another one is drawn.</summary>
        public void OnlyShadow(bool only)
        {
            if (only == _onlyShadow) return;
            _onlyShadow = only;
            foreach (var r in _parts) r.shadowCastingMode = only ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>Call after the animator has moved the arms.</summary>
        public void Late(float dt)
        {
            if (!IsOut) return;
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
            _holder.rotation = Quaternion.LookRotation(way, _body.up) * Quaternion.Euler(Tip, 0, 0);
            _club.Wobble(Mathf.Min(dt, 0.05f), _cut);
            _cut = false;
        }

        /// <summary>Turns a bone so its far end points that way. on is how much, 0 to 1.</summary>
        internal static void Point(Transform bone, Vector3 end, Vector3 way, float on) =>
            bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(end - bone.position, way), on) * bone.rotation;
    }
}
