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
        public const string Layer = "Arms";

        internal const int Arms = 1;
        internal const float Palm = 0.09f; // from the wrist to what's in the hand
        private const float RaiseSpeed = 14, LeanShare = 0.8f;

        public Animator Animator;
        public ModelLibrary Library;

        private sealed class Held
        {
            public Transform Model;
            public float Tip;
        }

        private readonly Dictionary<string, Held> _weapons = new Dictionary<string, Held>();
        private ItemInHand _item;
        private Transform _chest, _right;
        private WeaponArms _arms;
        private BowModel _bow;
        private Renderer[] _renderers;
        private Race _race;
        private WeaponDef _weapon;      // the last one held, which stays out until its shot is over
        private float _raised, _shooting;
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
                return DrawRules.IsSpear(_weapon) ? held.Model.position : held.Model.TransformPoint(0, 0.12f, held.Tip);
            }
        }

        private void Awake()
        {
            var bones = Animator.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => bones.First(b => b.name == name);
            _chest = Bone("Chest");
            _right = Bone("Hand.R");
            _arms = new WeaponArms(Animator);
            foreach (var w in WeaponCatalog.All) Hang(w, w.Id == "bow" ? Bone("Hand.L") : _right);
            _bow = new BowModel(_weapons["bow"].Model, Library);
            Animator.Play("Idle", 0, 0);
            Animator.SetLayerWeight(Arms, 0);
            Animator.Update(0);
            _renderers = Animator.GetComponentsInChildren<Renderer>(true);
            _club = new ClubInHand(Animator, Library, Comfort.Style); // not one of those, as it can be swapped
            _item = new ItemInHand(Library, Animator, _right, transform, Color.white);
            foreach (var item in Loot.All.Where(i => !_weapons.ContainsKey(i.Id))) _item.Prepare(item.Id);
        }

        internal static string ModelOf(string item) => item == "swap" ? "swapper" : item;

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
            animator.Play(AimState(w), Arms, IsDrawn(w) ? WeaponArms.Most : 0);
            animator.Update(0);
            var model = library.Put(w.Model, null, hand.position + hand.up * Palm);
            model.rotation = animator.transform.rotation;
            model.SetParent(hand, true);
            return model;
        }

        internal static bool IsDrawn(WeaponDef w) => w.AimClip == w.ShootClip;
        internal static string AimState(WeaponDef w) => IsDrawn(w) ? WeaponArms.BowDrawn : w.AimClip;

        public void Follow(Race race, Color skin)
        {
            _item.Skin = skin;
            _race = race;
            _swings = race.You.Swings;
            _club.End();
            _club.Take(Comfort.Style);
            _weapon = null;
            _raised = _shooting = 0;
        }

        /// <summary>Plays the shot, without the wind-up, so the click and the shot happen together.</summary>
        public void Kick()
        {
            _club.End();
            var w = _race.Hands.Weapon;
            _shooting = _arms.Shoot(w);
        }

        /// <summary>The swing hit someone.</summary>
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
            bool ready = holding != null && (!IsDrawn(holding) || _race.Hands.Drawn > 0) && (state == RunnerState.Normal || state == RunnerState.WallRunning) && !you.Motor.IsStunned;
            _raised += ((ready ? 1 : 0) - _raised) * Mathf.Min(1, dt * RaiseSpeed);
            float up = _weapon == null ? 0 : _shooting > 0 ? 1 : Mathf.Max(_race.Aim.Blend, _raised);
            if (_swings != you.Swings) _club.Swing();
            _swings = you.Swings;
            if (state != RunnerState.Normal && state != RunnerState.WallRunning || you.IsLimp || you.Gone) _club.End();
            _club.Step(dt);
            _club.OnlyShadow(_race.Aim.FirstPerson);
            OnlyShadow(_race.Aim.FirstPerson);
            bool swings = _club.IsOut || _race.Lassos.Yours != null; // or that arm is throwing the lasso
            Animator.SetLayerWeight(Arms, up);
            _arms.Hold(_shooting > 0 ? null : _weapon, _race.Hands.Drawn, up > 0.01f, dt);

            foreach (var pair in _weapons)
            {
                bool shown = !swings && _weapon != null && pair.Key == _weapon.Id;
                // A thrown spear has left the hand.
                if (shown && DrawRules.IsSpear(_weapon) && (_shooting > 0 || _race.Shots.RopeOf(you) != null || holding == null)) shown = false;
                pair.Value.Model.gameObject.SetActive(shown);
            }
            string held = _race.Hands.InHand?.Item.Id;
            _item.Show(swings || you.Gone || held == null || _weapons.ContainsKey(held) ? null : held);
            foreach (var r in _renderers) r.enabled = !_race.Aim.Scoped;
            foreach (var r in _club.Parts) r.enabled = !_race.Aim.Scoped;
        }

        /// <summary>For seeing through their eyes, where GunView holds everything instead.</summary>
        private void OnlyShadow(bool only)
        {
            if (only == _onlyShadow) return;
            _onlyShadow = only;
            _item.OnlyShadow = only;
            foreach (var held in _weapons.Values)
                foreach (var r in held.Model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = only ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>After the animator has moved the arms: tilts the chest to match the aim, and keeps pick-ups in the hand.</summary>
        private void LateUpdate()
        {
            if (_race == null) return;
            var way = _race.Aim.View(_race.You.Position).Way;
            float lean = -Mathf.Asin(Mathf.Clamp(way.Y, -1, 1)) * Mathf.Rad2Deg * LeanShare * _race.Aim.Blend;
            if (lean != 0 && !_race.You.IsLimp) _chest.rotation = Quaternion.AngleAxis(lean, Animator.transform.right) * _chest.rotation;
            _bow.Draw(_race.Hands.Drawn > 0 ? _right.position + _right.up * Palm : (Vector3?)null, _race.Hands.Drawn, _race.Hands.IsLoaded, Time.deltaTime);
            var state = _race.You.Motor.State;
            _item.Late((state == RunnerState.Normal || state == RunnerState.WallRunning) && !_race.You.IsLimp, Time.deltaTime);
            _club.Late(Time.deltaTime); // after the item has let go of that hand
        }
    }
}
