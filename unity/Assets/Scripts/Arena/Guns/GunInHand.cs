using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// A gun in the hands of a runner seen from outside: a bot, or the player in third person. The arms play the same clips as on the courses, on the
    /// animator's Arms layer, so the legs do as they like. Put it on the runner, not together with a HandsView that's in use.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class GunInHand : MonoBehaviour
    {
        private const float Bigger = 1.15f, RaiseSpeed = 14, LeanShare = 0.8f; // the first is for the hands that are closed round it to be the size of theirs
        /// <summary>How far a gun is held from where the clips have that hand, to the right, up and forwards, so it's clear of a head this big. The arms reach
        /// for it.</summary>
        private static readonly Vector3 OneHanded = new Vector3(0, -0.02f, 0.10f), TwoHanded = new Vector3(0.05f, -0.07f, 0.13f), Heavy = new Vector3(0.07f, -0.27f, 0.10f);
        private const float SwingFrom = 0.4f; // the throwing clip without its wind-up

        public Animator Animator;
        public ModelLibrary Library;
        public Style Style;
        public Color? Shirt;
        /// <summary>Set while the arms are needed for something else, like a ledge. The gun then hangs in the hand.</summary>
        public bool Busy;
        public Vector3 Barrel => _model != null ? _model.Muzzle : transform.position + Vector3.up;

        private sealed class Hands
        {
            public WrappedHand Right, Left; // Left is null for a gun held in one
        }

        private readonly Dictionary<string, Hands> _hands = new Dictionary<string, Hands>();
        private Hands _closed;
        private Transform _otherHand;
        private readonly Dictionary<string, GunModel> _models = new Dictionary<string, GunModel>();
        private Transform _chest, _hand, _holder;
        private Quaternion _oneHanded, _twoHanded; // how a gun is turned from the hand, to point forwards
        private float _pistolTime, _rifleTime, _swingTime;
        private GunModel _model;
        private ClubInHand _club;
        private int _smacks = -1;
        private HeldGun _held;
        private float _raised, _shooting, _pitch, _back, _backSpeed;
        private string _playing;

        /// <summary>Poses the runner aiming once each way, to see how a gun has to sit in the hand to point forwards. Then puts their pose back.</summary>
        private void Build()
        {
            var bones = Animator.GetComponentsInChildren<Transform>();
            _chest = bones.First(b => b.name == "Chest");
            _hand = bones.First(b => b.name == "Hand.R");
            _otherHand = bones.First(b => b.name == "Hand.L");
            _holder = new GameObject("Gun").transform;
            _holder.SetParent(Animator.transform, false); // not in the hand, which is shrunk away
            var size = Animator.transform.lossyScale;
            _holder.localScale = new Vector3(1 / size.x, 1 / size.y, 1 / size.z) * Bigger;

            var before = Animator.GetCurrentAnimatorStateInfo(0);
            float weight = Animator.GetLayerWeight(HandsView.Arms);
            Animator.Play("Idle", 0, 0);
            Animator.SetLayerWeight(HandsView.Arms, 1);
            _oneHanded = See("PistolAim");
            _twoHanded = See("RifleAim");
            Animator.SetLayerWeight(HandsView.Arms, weight);
            Animator.Play(before.fullPathHash, 0, before.normalizedTime);
            Animator.Update(0);

            foreach (var clip in Animator.runtimeAnimatorController.animationClips)
            {
                if (clip.name == "PistolShoot") _pistolTime = clip.length;
                else if (clip.name == "RifleShoot") _rifleTime = clip.length;
                else if (clip.name == "SpearThrow") _swingTime = clip.length * (1 - SwingFrom);
            }

            _club = new ClubInHand(Animator, Library, Style, Shirt); // ready for the first smack
        }

        private Quaternion See(string clip)
        {
            Animator.Play(clip, HandsView.Arms, 0);
            Animator.Update(0);
            return Quaternion.Inverse(_hand.rotation) * Animator.transform.rotation;
        }

        /// <summary>pitch is how far up they look, in degrees. smacks is how many times they've hit out with the chicken.</summary>
        public void Draw(HeldGun held, bool aimed, float pitch, int smacks, float dt)
        {
            if (held == null) { Hide(); return; }
            if (!_holder) Build();
            if (held != _held) TakeOut(held);
            if (_smacks >= 0 && smacks != _smacks && !Busy) StartClub();
            _smacks = smacks;
            if (_club.IsOut && Busy || _club.Step(dt)) EndClub();
            var gun = held.Gun;
            _pitch = pitch;
            _shooting = Mathf.Max(0, _shooting - dt);

            _reload.Step(held, _model, Busy || _club.IsOut, dt);
            int fired = _model.Draw(dt);
            if (fired > 0) _reload.Fired();
            if (fired > 0 && !_club.IsOut)
            {
                bool melee = gun.Kind == GunKind.Melee;
                _playing = melee ? "SpearThrow" : gun.TwoHanded ? "RifleShoot" : "PistolShoot";
                _shooting = melee ? _swingTime : gun.TwoHanded ? _rifleTime : _pistolTime;
                Animator.Play(_playing, HandsView.Arms, melee ? SwingFrom : 0);
                _backSpeed -= 1.4f * gun.Shove;
            }
            else if (_shooting <= 0)
            {
                string aim = gun.TwoHanded ? "RifleAim" : "PistolAim";
                if (_playing != aim) Animator.Play(_playing = aim, HandsView.Arms, 0);
            }
            _raised += ((Busy ? 0 : 1) - _raised) * Mathf.Min(1, dt * RaiseSpeed);
            Animator.SetLayerWeight(HandsView.Arms, _raised);

            for (int i = 0; i < 4; i++)
            {
                _backSpeed += (-340 * _back - 24 * _backSpeed) * Mathf.Min(dt, 0.05f) / 4;
                _back += _backSpeed * Mathf.Min(dt, 0.05f) / 4;
            }
            Vector3 at = Vector3.zero, turn = Vector3.zero;
            if (_reload.Shows)
            {
                var pose = _reload.Script.Pose(_reload.Time);
                (at, turn) = (CourseView.ToUnity(pose.At) * ReloadMoves, CourseView.ToUnity(pose.Turn) * ReloadTurns);
            }
            float soon = 1 - Mathf.Exp(-20 * dt);
            _reloadAt += (at * _reload.Share - _reloadAt) * soon;
            _reloadTurn += (turn * _reload.Share - _reloadTurn) * soon;
            _model.Root.localPosition = Vector3.forward * _back + _reloadAt;
            _model.Root.localRotation = Quaternion.Euler(_reloadTurn) * Quaternion.Euler(-60 * Mathf.Min(0, _back), 0, 0);
        }

        private void StartClub()
        {
            _holder.gameObject.SetActive(false);
            WrappedHand.Hide(_otherHand, false);
            _club.Swing();
        }

        private void EndClub()
        {
            _club.End();
            _holder.gameObject.SetActive(true);
        }

        private void TakeOut(HeldGun held)
        {
            if (_club.IsOut) EndClub();
            _model?.Hide();
            _held = held;
            _holder.gameObject.SetActive(true);
            if (!_models.TryGetValue(held.Gun.Id, out _model)) _models[held.Gun.Id] = _model = new GunModel(Library, held.Gun, _holder, false);
            _reload.Stop();
            _reloadAt = _reloadTurn = Vector3.zero;
            _model.Show(held);
            _closed = HandsOn(held.Gun);
            _leftRest = _closed.Left != null ? _model.PartAt("Pump", Vector3.zero) : Vector3.zero;
            _playing = null;
            _shooting = _back = _backSpeed = 0;
        }

        private Vector3 _leftRest;
        private const float ReloadMoves = 0.5f, ReloadTurns = 0.6f, ReloadReach = 0.34f; // the shares of the first person one they make, and how far from where it holds the gun the left hand goes
        private readonly ReloadPlay _reload = new ReloadPlay();
        private Vector3 _reloadAt, _reloadTurn;

        /// <summary>How far the left hand is from where it holds the gun, on the gun.</summary>
        private Vector3 Reaches()
        {
            if (!_reload.Shows || _reload.OnHold) return Vector3.zero;
            var (hand, _, _) = _reload.Hand(_model, CourseView.ToUnity(_held.Gun.Carry), Quaternion.identity);
            return Vector3.ClampMagnitude(hand - CourseView.ToUnity(_held.Gun.Carry) - _model.Hold, ReloadReach) * Mathf.SmoothStep(0, 1, _reload.Share);
        }

        private Hands HandsOn(GunDef gun)
        {
            if (_hands.TryGetValue(gun.Id, out var made)) return made;
            var skin = Dresser.Hands(Style, Shirt ?? Dresser.Colour(Style, StylePart.Main));
            return _hands[gun.Id] = new Hands
            {
                Right = new WrappedHand(Library, gun.Kind == GunKind.Melee ? "hand_kipper" : "hand_grip", _model.Root, skin),
                Left = gun.TwoHanded ? new WrappedHand(Library, "hand_" + gun.Model, _model.Root, skin) : null
            };
        }

        public void Hide()
        {
            if (!_holder || _held == null) return;
            if (_club.IsOut) EndClub();
            _holder.gameObject.SetActive(false);
            WrappedHand.Hide(_hand, false);
            WrappedHand.Hide(_otherHand, false);
            _held = null;
            _playing = null;
            _raised = 0;
            Animator.SetLayerWeight(HandsView.Arms, 0);
        }

        /// <summary>After the animator has moved the arms: tilts the chest to match where they look, and brings each wrist to the hand that's closed round
        /// the gun.</summary>
        private void LateUpdate()
        {
            if (_held == null) return;
            _chest.rotation = Quaternion.AngleAxis(-_pitch * LeanShare * _raised, Animator.transform.right) * _chest.rotation;
            if (_club.IsOut) { _club.Late(Time.deltaTime); return; }

            // The gun is where the right wrist meets the animator's. Then a kick moves it, and both arms follow.
            WrappedHand right = _closed.Right, left = _closed.Left;
            _holder.rotation = _hand.rotation * (_held.Gun.TwoHanded ? _twoHanded : _oneHanded);
            var clear = _held.Gun.SpinUp > 0 ? Heavy : _held.Gun.TwoHanded ? TwoHanded : _held.Gun.Kind == GunKind.Melee ? Vector3.zero : OneHanded;
            _holder.position = _hand.position + _holder.rotation * (clear * _raised - right.Wrist * Bigger);
            bool both = left != null && _raised > 0.5f;
            if (both)
            {
                // It comes back by as much as the left arm is too short.
                left.Root.localPosition = _model.Hold + _model.PartAt("Pump", Vector3.zero) - _leftRest + Reaches();
                _holder.position -= WrappedHand.Short(_otherHand, left.Joint);
            }
            WrappedHand.Hide(_hand, true);
            WrappedHand.Reach(_hand, right.Joint, 1);
            left?.Show(both);
            WrappedHand.Hide(_otherHand, both);
            if (!both) return;
            WrappedHand.Reach(_otherHand, left.Joint, 1);
        }
    }
}
