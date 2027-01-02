using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootRace
{
    /// <summary>How a pick-up is held: which hand goes round it, and which part of it is in that hand. The hands are made in art/scripts/guns.py.</summary>
    public readonly struct Grip
    {
        /// <summary>The hand's model, or null for the giant fist, which is worn.</summary>
        public readonly string Hand;
        public readonly float Size;
        /// <summary>The point of the item that's in the middle of the hand, before it's shrunk.</summary>
        public readonly Vector3 At;
        public readonly Vector3 HandTurn;
        /// <summary>Where the arm joins, from the middle of the hand.</summary>
        public readonly Vector3 Wrist;

        // guns.py prints these when it makes the hands.
        internal static readonly Vector3 BarWrist = new Vector3(0.100f, -0.024f, -0.041f), CanWrist = new Vector3(0.106f, 0, -0.069f), BallWrist = new Vector3(0.129f, 0, -0.079f);

        private Grip(string hand, float size, Vector3 at, Vector3 turn = default)
        {
            (Hand, Size, At, HandTurn) = (hand, size, at, turn);
            Wrist = Quaternion.Euler(HandTurn) * (hand == "hold_bar" ? BarWrist : hand == "hold_can" ? CanWrist : hand == "hold_ball" ? BallWrist : Vector3.zero);
        }

        public static Grip Of(string item) => item switch
        {
            // Round the middle of it. The hands are a can's and a ball's size, so these sizes make each fit.
            "energy_drink" => new Grip("hold_can", 0.26f, new Vector3(0.046f, 0.399f, 0.012f)),
            "smoke_bomb" => new Grip("hold_ball", 0.26f, new Vector3(0.092f, 0.346f, 0)),
            "shield_bubble" => new Grip("hold_ball", 0.186f, new Vector3(0.065f, 0.559f, 0)),
            "first_aid_kit" => new Grip("hold_can", 0.28f, new Vector3(0.258f, 0.449f, 0.043f)), // by one end, like a book
            // Round a handle, a stem or a string.
            "swap" => new Grip("hold_bar", 0.26f, new Vector3(0, 0.039f, 0.081f), new Vector3(0, 0, -90)), // the lower arrow, from underneath
            "banana" => new Grip("hold_bar", 0.30f, new Vector3(-0.02f, 0.37f, 0)),
            "balloons" => new Grip("hold_bar", 0.34f, new Vector3(0, -0.02f, 0)),
            "freeze_ray" => new Grip("hold_bar", 0.27f, new Vector3(0.044f, 0.067f, -0.098f)),
            "air_horn" => new Grip("hold_bar", 0.60f, new Vector3(0, -0.02f, 0)),
            "pistol" => new Grip("hold_bar", 0.68f, new Vector3(0, -0.071f, 0)),
            "rope_spear" => new Grip("hold_bar", 0.72f, Vector3.zero, new Vector3(-90, 0, 0)), // overhand, from underneath, with the thumb towards its tail
            "sniper" => new Grip("hold_bar", 0.62f, new Vector3(0, -0.058f, 0)),
            "bow" => new Grip("hand_club", 0.55f, Vector3.zero),
            "storm_curse" => new Grip("hold_bar", 0.30f, new Vector3(0, 0.12f, 0)), // by the bolt
            "meteor_shower" => new Grip("hold_ball", 0.20f, new Vector3(0, 0.34f, 0)),
            "homing_chicken" => new Grip("hold_ball", 0.24f, new Vector3(0.013f, 0.125f, 0.020f)), // under her belly
            "hot_potato" => new Grip("hold_ball", 0.25f, new Vector3(0, 0.34f, 0)),
            "earthshaker" => new Grip("hold_bar", 0.34f, new Vector3(0, 0.66f, 0)), // round the rod, under its handle
            "rocket_ride" => new Grip("hold_can", 0.25f, new Vector3(0.084f, -0.084f, 0.220f), new Vector3(90, 0, 0)),
            "trick_box" => new Grip("hold_can", 0.22f, new Vector3(0.659f, 0.500f, 0)),
            "magic_mirror" => new Grip("hold_bar", 0.34f, new Vector3(0, 0.12f, 0)),
            "giant_fist" => new Grip(null, 0.26f, new Vector3(0, 0.44f, -0.31f)),
            _ => new Grip("hold_can", 0.26f, new Vector3(0, 0.3f, 0))
        };

        /// <summary>The item in its hand, under a new object whose middle is the middle of the hand. put makes a model.</summary>
        public Transform Build(string model, Func<string, Transform> put)
        {
            var whole = new GameObject(model).transform;
            var item = put(model);
            item.SetParent(whole, false);
            item.localScale *= Size;
            item.localPosition = -At * Size;
            if (Hand == null) return whole;
            var hand = put(Hand);
            hand.SetParent(whole, false);
            hand.localRotation = Quaternion.Euler(HandTurn) * hand.localRotation;
            return whole;
        }
    }

    /// <summary>
    /// A pick-up in the right hand of a runner seen from outside. The runner's own fingers only make a fist, so while they hold something that hand is
    /// shrunk to nothing and one that's closed round the item takes its place.
    /// </summary>
    public sealed class ItemInHand
    {
        private const float Bigger = 1.35f; // these hands are as much again as life size (BIG in guns.py), and a runner's are a cartoon's: HAND_SIZE in runner.py
        private const float Hidden = 0.001f;

        private sealed class Made
        {
            public Transform Whole;
            public Vector3 Wrist;
            public Renderer[] Parts;
        }

        private readonly ModelLibrary _library;
        private readonly Transform _body, _hand, _lower, _upper, _parent;
        private readonly List<Material> _skins = new List<Material>();
        private readonly Dictionary<string, Made> _made = new Dictionary<string, Made>();
        private Color _skin;
        private Made _shown;
        private bool _onlyShadow, _shrunk;
        private float _out;

        public ItemInHand(ModelLibrary library, Animator animator, Transform hand, Transform parent, Color skin)
        {
            _library = library;
            _body = animator.transform;
            _hand = hand;
            _lower = hand.parent;
            _upper = _lower.parent;
            _parent = parent;
            _skin = skin;
        }

        public Color Skin { set { _skin = value; foreach (var m in _skins) m.color = value; } }

        /// <summary>For seeing through their eyes, where another one is drawn.</summary>
        public bool OnlyShadow
        {
            set
            {
                if (value == _onlyShadow) return;
                _onlyShadow = value;
                foreach (var made in _made.Values) Shade(made);
            }
        }

        /// <summary>Makes it ready, so holding it for the first time doesn't cause a stutter.</summary>
        public void Prepare(string item) => Get(item);

        /// <summary>Which pick-up shows, or null.</summary>
        public void Show(string item)
        {
            var now = item == null ? null : Get(item);
            if (now == _shown) return;
            if (_shown != null) _shown.Whole.gameObject.SetActive(false);
            _shown = now;
            if (_shown != null) _shown.Whole.gameObject.SetActive(true);
        }

        /// <summary>Call after the animator has moved the arms. free is when that arm has nothing better to do, so it can carry things out to the side,
        /// where they show from behind too. It still swings a little.</summary>
        public void Late(bool free, float dt)
        {
            _out = Mathf.MoveTowards(_out, free && _shown != null ? 1 : 0, dt / 0.15f);
            if (_out > 0)
            {
                float on = Mathf.SmoothStep(0, 1, _out);
                ClubInHand.Point(_upper, _lower.position, _body.rotation * new Vector3(0.80f, -0.58f, 0.05f), on * 0.8f);
                ClubInHand.Point(_lower, _hand.position, _body.rotation * new Vector3(0.42f, 0.42f, 0.80f), on * 0.8f);
            }
            if (_shown != null)
            {
                _hand.localScale = Vector3.one * Hidden;
                _shrunk = true;
                _shown.Whole.rotation = _body.rotation;
                _shown.Whole.position = _hand.position - _body.rotation * (_shown.Wrist * Bigger);
            }
            else if (_shrunk)
            {
                _hand.localScale = Vector3.one;
                _shrunk = false;
            }
        }

        private Made Get(string item)
        {
            if (_made.TryGetValue(item, out var made)) return made;
            var grip = Grip.Of(item);
            var whole = grip.Build(HandsView.ModelOf(item), model => _library.Put(model, null, Vector3.zero));
            whole.SetParent(_parent, false);
            whole.localScale = Vector3.one * Bigger;
            made = new Made { Whole = whole, Wrist = grip.Wrist, Parts = whole.GetComponentsInChildren<Renderer>(true) };
            foreach (var part in made.Parts)
            {
                if (Array.TrueForAll(part.sharedMaterials, m => !IsSkin(m))) continue;
                foreach (var m in part.materials) if (IsSkin(m)) { m.color = _skin; _skins.Add(m); }
            }
            Shade(made);
            whole.gameObject.SetActive(false);
            return _made[item] = made;
        }

        private static bool IsSkin(Material m) => m.name.StartsWith("Skin", StringComparison.Ordinal);

        private void Shade(Made made)
        {
            foreach (var part in made.Parts) part.shadowCastingMode = _onlyShadow ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }
}
