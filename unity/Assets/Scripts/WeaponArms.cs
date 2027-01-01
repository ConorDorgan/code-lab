using System.Linq;
using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>Holds and shoots weapons on a runner's Arms layer, whoever they are. The bow and spear go back as far as they're held.</summary>
    public sealed class WeaponArms
    {
        public const string BowDrawn = "BowDrawn", SpearWound = "SpearWound";
        /// <summary>The end of a clip, without going round to its start.</summary>
        public const float Most = 0.999f;

        private readonly Animator _animator;
        private string _playing;
        private float _drawn;

        public WeaponArms(Animator animator) => _animator = animator;

        /// <summary>Call every frame. Without a weapon the arms carry on with whatever they were doing.</summary>
        public void Hold(WeaponDef w, float drawn, bool seen, float dt)
        {
            _drawn = drawn > _drawn ? drawn : Mathf.MoveTowards(_drawn, drawn, dt * 5); // let down gently
            if (w == null || !seen) { _playing = null; return; }
            if (HandsView.IsDrawn(w)) Play(BowDrawn, _drawn * Most);
            else if (DrawRules.IsSpear(w) && _drawn > 0) Play(SpearWound, _drawn * Most);
            else if (_playing != w.AimClip) Play(w.AimClip, 0);
        }

        private void Play(string state, float at) => _animator.Play(_playing = state, HandsView.Arms, at);

        /// <summary>Plays a shot without its wind-up, so the click and the shot happen together. Returns how long it lasts.</summary>
        public float Shoot(WeaponDef w)
        {
            float from = w.ShootClip == "SpearThrow" ? 0.33f : 0;
            float length = _animator.runtimeAnimatorController.animationClips.First(c => c.name == w.ShootClip).length;
            if (from > 0 || HandsView.IsDrawn(w)) _animator.CrossFadeInFixedTime(w.ShootClip, 0.04f, HandsView.Arms, from * length);
            else _animator.Play(w.ShootClip, HandsView.Arms, 0);
            _playing = null;
            _drawn = 0;
            return length * (1 - from);
        }
    }
}
