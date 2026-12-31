using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// What the runner is holding, and how their arms hold it. Aiming and shooting play on the animator's Arms layer, so the legs
    /// keep running. How each one is held copies editor/weapons.js: the bow in the left hand, the rest in the right.
    /// </summary>
    public sealed class HandsView : MonoBehaviour
    {
        public const string Layer = "Arms", BowDrawn = "BowDrawn";
        /// <summary>A clip that shoots is held here while aiming, where the string is drawn back.</summary>
        public const float DrawnAt = 0.4f;

        internal const int Arms = 1;
        private const float RaiseSpeed = 14, Grip = 0.09f, LeanShare = 0.8f, PickupSize = 0.6f;

        public Animator Animator;
        public ModelLibrary Library;

        private sealed class Held
        {
            public Transform Model;
            public float Tip;
        }

        private readonly Dictionary<string, Held> _weapons = new Dictionary<string, Held>();
        private readonly Dictionary<string, Transform> _pickups = new Dictionary<string, Transform>();
        private Transform _chest, _right;
        private Renderer[] _renderers;
        private Race _race;
        private WeaponDef _weapon;      // the last one held, which stays out until its shot is over
        private float _raised, _shooting;
        private string _playing;
        private ClubInHand _club;
        private int _swings;
        private bool _onlyShadow;

        /// <summary>Where the end of the barrel is drawn, or null without a weapon.</summary>
        public Vector3? Barrel
        {
            get
            {
                if (_weapon == null) return null;
                var held = _weapons[_weapon.Id];
                return _weapon.LockDegrees > 0 ? held.Model.position : held.Model.TransformPoint(0, 0.12f, held.Tip);
            }
        }

        private void Awake()
        {
            var bones = Animator.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => bones.First(b => b.name == name);
            _chest = Bone("Chest");
            _right = Bone("Hand.R");
            foreach (var w in WeaponCatalog.All) Hang(w, w.Id == "bow" ? Bone("Hand.L") : _right);
            _club = new ClubInHand(Animator, Library);
            Animator.Play("Idle", 0, 0);
            Animator.SetLayerWeight(Arms, 0);
            Animator.Update(0);
            _renderers = Animator.GetComponentsInChildren<Renderer>(true);
            foreach (var item in ItemCatalog.All.Where(i => !_weapons.ContainsKey(i.Id)))
            {
                var model = Library.Put(ModelOf(item.Id), transform, Vector3.zero, 0, Size(item.Id));
                model.gameObject.SetActive(false);
                _pickups[item.Id] = model;
            }
        }

        internal static string ModelOf(string item) => item == "swap" ? "swapper" : item;

        /// <summary>The models are made big, so most are shrunk to fit a hand.</summary>
        internal static float Size(string id)
        {
            switch (id)
            {
                case "air_horn": return 1;
                case "freeze_ray": return 0.75f;
                case "giant_fist": case "balloons": return 0.8f;
                default: return PickupSize;
            }
        }

        /// <summary>Poses the runner aiming, then hangs the weapon on their hand so it points forwards in that pose.</summary>
        private void Hang(WeaponDef w, Transform hand)
        {
            var model = Hang(Animator, Library, w, hand);
            float tip = model.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.z) - model.position.z;
            model.gameObject.SetActive(false);
            _weapons[w.Id] = new Held { Model = model, Tip = tip };
        }

        internal static Transform Hang(Animator animator, ModelLibrary library, WeaponDef w, Transform hand)
        {
            animator.SetLayerWeight(Arms, 1);
            animator.Play(AimState(w), Arms, IsDrawn(w) ? DrawnAt : 0);
            animator.Update(0);
            var model = library.Put(w.Model, null, hand.position + hand.up * Grip);
            model.rotation = animator.transform.rotation;
            model.SetParent(hand, true);
            return model;
        }

        internal static bool IsDrawn(WeaponDef w) => w.AimClip == w.ShootClip;
        internal static string AimState(WeaponDef w) => IsDrawn(w) ? BowDrawn : w.AimClip;

        public void Follow(Race race)
        {
            _race = race;
            _swings = race.You.Swings;
            _club.End();
            _weapon = null;
            _raised = _shooting = 0;
        }

        /// <summary>Plays the shot, without the wind-up, so the click and the shot happen together.</summary>
        public void Kick()
        {
            _club.End();
            var w = _race.Hands.Weapon;
            float from = w.ShootClip == "BowShoot" ? 0.35f : w.ShootClip == "SpearThrow" ? 0.4f : 0;
            float length = Animator.runtimeAnimatorController.animationClips.First(c => c.name == w.ShootClip).length;
            _shooting = length * (1 - from);
            _playing = w.ShootClip;
            Animator.Play(_playing, Arms, from);
        }

        /// <summary>The chicken hit someone.</summary>
        public void Smacked() => _club.Whip();

        public void Draw(float dt)
        {
            var you = _race.You;
            var holding = _race.Hands.Weapon;
            _shooting = Mathf.Max(0, _shooting - dt);
            if (holding != null && _shooting <= 0) _weapon = holding;
            else if (holding == null && _shooting <= 0) _weapon = null;

            // Guns and spears are carried ready. The bow hangs at the runner's side, and everything does while the arms are busy.
            var state = you.Motor.State;
            bool ready = holding != null && !IsDrawn(holding) && (state == RunnerState.Normal || state == RunnerState.WallRunning) && !you.Motor.IsStunned;
            _raised += ((ready ? 1 : 0) - _raised) * Mathf.Min(1, dt * RaiseSpeed);
            float up = _weapon == null ? 0 : _shooting > 0 ? 1 : Mathf.Max(_race.Aim.Blend, _raised);
            if (_swings != you.Swings) _club.Swing();
            _swings = you.Swings;
            if (state != RunnerState.Normal && state != RunnerState.WallRunning || you.IsLimp || you.Gone) _club.End();
            _club.Step(dt);
            _club.OnlyShadow(_race.Aim.FirstPerson);
            OnlyShadow(_race.Aim.FirstPerson);
            bool swings = _club.IsOut;
            Animator.SetLayerWeight(Arms, up);
            if (_weapon != null && _shooting <= 0 && up > 0.01f && _playing != AimState(_weapon)) Animator.Play(_playing = AimState(_weapon), Arms, IsDrawn(_weapon) ? DrawnAt : 0);
            if (_weapon == null) _playing = null;

            foreach (var pair in _weapons)
            {
                bool shown = !swings && _weapon != null && pair.Key == _weapon.Id;
                // A thrown spear has left the hand.
                if (shown && _weapon.LockDegrees > 0 && (_shooting > 0 || _race.Shots.Ropes.Count > 0 || holding == null)) shown = false;
                pair.Value.Model.gameObject.SetActive(shown);
            }
            foreach (var pair in _pickups) pair.Value.gameObject.SetActive(!swings && _race.Hands.InHand?.Item.Id == pair.Key);
            foreach (var r in _renderers) r.enabled = !_race.Aim.Scoped;
        }

        /// <summary>For seeing through their eyes, where GunView holds everything instead.</summary>
        private void OnlyShadow(bool only)
        {
            if (only == _onlyShadow) return;
            _onlyShadow = only;
            foreach (var model in _weapons.Values.Select(w => w.Model).Concat(_pickups.Values))
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = only ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>After the animator has moved the arms: tilts the chest to match the aim, and keeps pick-ups in the hand.</summary>
        private void LateUpdate()
        {
            if (_race == null) return;
            var way = _race.Aim.View(_race.You.Position).Way;
            float lean = -Mathf.Asin(Mathf.Clamp(way.Y, -1, 1)) * Mathf.Rad2Deg * LeanShare * _race.Aim.Blend;
            if (lean != 0 && !_race.You.IsLimp) _chest.rotation = Quaternion.AngleAxis(lean, Animator.transform.right) * _chest.rotation;
            _club.Late(Time.deltaTime);
            foreach (var model in _pickups.Values)
                if (model.gameObject.activeSelf) model.SetPositionAndRotation(_right.position, Animator.transform.rotation);
        }
    }
}
