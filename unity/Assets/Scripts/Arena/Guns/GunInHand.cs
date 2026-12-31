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
        private const float Grip = 0.09f, RaiseSpeed = 14, LeanShare = 0.8f;
        private const float ClubTip = 65; // degrees: the chicken follows the line of the arm
        private const float SwingFrom = 0.4f; // the throwing clip without its wind-up

        public Animator Animator;
        public ModelLibrary Library;
        /// <summary>Set while the arms are needed for something else, like a ledge. The gun then hangs in the hand.</summary>
        public bool Busy;
        public Vector3 Barrel => _model != null ? _model.Muzzle : transform.position + Vector3.up;

        private struct Hang
        {
            public Vector3 At;
            public Quaternion Turned;
        }

        private readonly Dictionary<string, GunModel> _models = new Dictionary<string, GunModel>();
        private Transform _chest, _hand, _holder;
        private Hang _oneHanded, _twoHanded;
        private float _pistolTime, _rifleTime, _swingTime;
        private GunModel _model, _club;
        private HeldGun _clubHeld;
        private Transform _clubHolder;
        private float _clubbing;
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
            _holder = new GameObject("Gun").transform;
            _holder.SetParent(_hand, false);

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

            // Ready for the first smack.
            _clubHolder = new GameObject("Club").transform;
            _clubHolder.SetParent(_hand, false);
            _clubHolder.localPosition = _oneHanded.At;
            _clubHolder.localRotation = _oneHanded.Turned * Quaternion.Euler(ClubTip, 0, 0);
            var size = _hand.lossyScale;
            _clubHolder.localScale = new Vector3(1 / size.x, 1 / size.y, 1 / size.z);
            _clubHeld = new HeldGun(GunCatalog.Smacker);
            _club = new GunModel(Library, GunCatalog.Smacker, _clubHolder, false);
            _club.Hide();
        }

        private Hang See(string clip)
        {
            Animator.Play(clip, HandsView.Arms, 0);
            Animator.Update(0);
            return new Hang { At = _hand.InverseTransformPoint(_hand.position + _hand.up * Grip), Turned = Quaternion.Inverse(_hand.rotation) * Animator.transform.rotation };
        }

        /// <summary>pitch is how far up they look, in degrees. smacks is how many times they've hit out with the chicken.</summary>
        public void Draw(HeldGun held, bool aimed, float pitch, int smacks, float dt)
        {
            if (held == null) { Hide(); return; }
            if (!_holder) Build();
            if (held != _held) TakeOut(held);
            if (_smacks >= 0 && smacks != _smacks && !Busy) StartClub();
            _smacks = smacks;
            if (_clubbing > 0 && ((_clubbing -= dt) <= 0 || Busy)) EndClub();
            var gun = held.Gun;
            _pitch = pitch;
            _shooting = Mathf.Max(0, _shooting - dt);

            if (_model.Draw(dt) > 0 && _clubbing <= 0)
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
            float reload = Mathf.SmoothStep(0, 1, _model.Busy);
            _model.Root.localPosition = Vector3.forward * _back;
            _model.Root.localRotation = Quaternion.Euler(-14 * reload - 60 * Mathf.Min(0, _back), 0, 28 * reload);
        }

        private void StartClub()
        {
            _clubbing = _shooting = _swingTime;
            _holder.gameObject.SetActive(false);
            _club.Show(_clubHeld);
            _club.Wobble(0, true);
            Animator.Play(_playing = "SpearThrow", HandsView.Arms, SwingFrom);
        }

        private void EndClub()
        {
            _clubbing = _shooting = 0;
            _club.Hide();
            _holder.gameObject.SetActive(true);
        }

        private void TakeOut(HeldGun held)
        {
            if (_clubbing > 0) EndClub();
            _model?.Hide();
            _held = held;
            _holder.gameObject.SetActive(true);
            if (!_models.TryGetValue(held.Gun.Id, out _model)) _models[held.Gun.Id] = _model = new GunModel(Library, held.Gun, _holder, false);
            _model.Show(held);
            var hang = held.Gun.TwoHanded ? _twoHanded : _oneHanded;
            _holder.localPosition = hang.At;
            _holder.localRotation = hang.Turned;
            var size = _hand.lossyScale;
            _holder.localScale = new Vector3(1 / size.x, 1 / size.y, 1 / size.z);
            _playing = null;
            _shooting = _back = _backSpeed = 0;
        }

        public void Hide()
        {
            if (!_holder || _held == null) return;
            if (_clubbing > 0) EndClub();
            _holder.gameObject.SetActive(false);
            _held = null;
            _playing = null;
            _raised = 0;
            Animator.SetLayerWeight(HandsView.Arms, 0);
        }

        /// <summary>After the animator has moved the arms: tilts the chest to match where they look.</summary>
        private void LateUpdate()
        {
            if (_held == null || _raised < 0.01f) return;
            _chest.rotation = Quaternion.AngleAxis(-_pitch * LeanShare * _raised, Animator.transform.right) * _chest.rotation;
            if (_clubbing > 0) _club.Wobble(Mathf.Min(Time.deltaTime, 0.05f));
        }
    }
}
