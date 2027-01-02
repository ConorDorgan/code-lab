using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>Draws the player's runner, with BodyMotion. RunnerBody decides where it is.</summary>
    public sealed class Runner : MonoBehaviour
    {
        private const float TurnSpeed = 16;
        private const float MostSquash = 0.13f, FastLanding = 18, SquashTime = 0.32f, GetUpTime = 0.5f;

        public Animator Animator;

        /// <summary>Where the runner is drawn, smoothed between ticks.</summary>
        public Vector3 Shown { get; private set; }
        public string Playing { get; private set; }
        /// <summary>Changes when the runner is put somewhere new, so the camera cuts there instead of flying.</summary>
        public int Cuts { get; private set; }

        private RunnerBody _body;
        private Vector3 _before;
        private int _respawns, _hits;
        private bool _wasLimp, _hidden;
        private SkinnedMeshRenderer[] _skins;
        private float _gettingUp;
        private Quaternion _turned = Quaternion.identity; // before leaning
        private BodyMotion _motion;
        private HitFlash _flash;
        private OwnHat _hat;
        private Vector3? _size;
        private readonly Footsteps _feet = new Footsteps();
        private float _squash, _squashed = 1; // how much, and how far through

        public void Follow(RunnerBody body, Material hitRim, Material dissolve = null)
        {
            _body = body;
            _hits = body.Hits;
            Animator.keepAnimatorStateOnDisable = true; // it's put away while an arena is played
            _size ??= Animator.transform.localScale;
            _motion = BodyMotion.On(Animator);
            _flash ??= new HitFlash(Animator.transform, hitRim, dissolve);
            Cut(spawnIn: false);
            Animator.transform.rotation = _turned = Quaternion.LookRotation(Facing());
        }

        public Color Shirt { get; private set; }
        /// <summary>Their skin, or their gloves.</summary>
        public Color Hands { get; private set; }

        /// <summary>shirt is their colour in the room if they haven't picked one, or null.</summary>
        public void Wear(Style style, Color? shirt = null)
        {
            _flash?.Stop(); // it puts back the materials it knows
            Shirt = shirt ?? Dresser.Colour(style, StylePart.Main);
            Hands = Dresser.Hands(style, Shirt);
            Dresser.Dress(Animator.transform, style, shirt);
            (_hat ??= new OwnHat(Animator.transform)).Wear(style);
        }

        /// <summary>Call before each tick.</summary>
        public void Remember() => _before = CourseView.ToUnity(_body.Position);

        /// <summary>Squashes them down for a moment after landing this fast.</summary>
        public void Squash(float speed)
        {
            _squash = MostSquash * Mathf.Clamp01(speed / FastLanding);
            _squashed = 0;
        }

        public void Draw(float part, float dt)
        {
            if (_respawns != _body.Respawns) Cut(spawnIn: true);
            if (_hits != _body.Hits) _flash.Start();
            _hits = _body.Hits;
            _flash.Draw(dt);
            _squashed = _body.IsLimp ? 1 : Mathf.Min(1, _squashed + dt / SquashTime);
            // Quickly down, then back up past their usual height a little, and settle.
            float low = _squashed >= 1 ? 0 : _squash * Mathf.Sin(Mathf.Sqrt(_squashed) * 2 * Mathf.PI) * (1 - _squashed) * (1 - _squashed) * 1.1f;
            Animator.transform.localScale = Vector3.Scale(_size.Value, new Vector3(1 + low * 0.6f, 1 - low, 1 + low * 0.6f));
            Shown = Vector3.Lerp(_before, CourseView.ToUnity(_body.Position), part);
            var model = Animator.transform;
            var facing = Facing();
            model.position = Shown;
            model.rotation = _turned = Quaternion.Slerp(_turned, Quaternion.LookRotation(facing), Mathf.Min(1, dt * TurnSpeed));

            var motor = _body.Motor;
            var velocity = new Vector3(motor.Velocity.X, 0, motor.Velocity.Z);
            if (_wasLimp && !_body.IsLimp) _gettingUp = GetUpTime;
            _wasLimp = _body.IsLimp;
            _gettingUp = Mathf.Max(0, _gettingUp - dt);
            Playing = PickAnimation(_body, velocity.magnitude, _gettingUp > 0);
            _motion.Draw(Playing, CourseView.ToUnity(_body.Velocity), facing, _body.Standing != null, dt);
            model.rotation *= _motion.Tip;
        }

        /// <summary>Their footsteps. inHead is how many they've taken by the way the view moves, when it's through their eyes.</summary>
        public void Hear(Sounds sounds, int? inHead)
        {
            var v = _body.Motor.Velocity;
            _feet.Hear(sounds, _motion, Shown, Mathf.Sqrt(v.X * v.X + v.Z * v.Z), true, inHead);
        }

        /// <summary>Leaves only their shadow, for seeing through their eyes.</summary>
        public void Hide(bool hide)
        {
            if (hide == _hidden) return;
            _hidden = hide;
            _skins ??= Animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var skin in _skins) skin.shadowCastingMode = hide ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>Once the camera's in place.</summary>
        public void KeepClear(Vector3 eye) => _hat?.Look(Shown, eye, _hidden);

        private void Cut(bool spawnIn)
        {
            _respawns = _body.Respawns;
            _before = Shown = CourseView.ToUnity(_body.Position);
            _squashed = 1;
            _wasLimp = false;
            _gettingUp = 0;
            if (spawnIn) _flash.DissolveIn(0.35f, HitFlash.SpawnEdge);
            else _flash.Stop();
            _motion.Clear();
            Cuts++;
        }

        private Vector3 Facing() => new Vector3(_body.Motor.Facing.X, 0, _body.Motor.Facing.Y);

        /// <summary>The clip for what someone's doing.</summary>
        internal static string PickAnimation(RunnerBody body, float speed, bool gettingUp)
        {
            var motor = body.Motor;
            bool grounded = body.Standing != null;
            if (body.Done && grounded) return "Victory";
            switch (motor.State)
            {
                case RunnerState.Diving: return "Dive";
                case RunnerState.Sliding: return "BellySlide";
                case RunnerState.Hanging: return "LedgeHang";
                case RunnerState.Climbing: return "LedgeClimb";
                case RunnerState.WallRunning:
                    return motor.WallNormal.X * motor.Facing.Y - motor.WallNormal.Y * motor.Facing.X > 0 ? "WallRunLeft" : "WallRunRight";
            }
            if (body.IsLimp) return "Fall"; // the body hides it
            if (motor.IsStunned) return "Stumble";
            if (motor.IsSliding) return "Slide";
            if (motor.IsCrouching) return speed > 0.5f ? "CrouchWalk" : "Crouch";
            if (!grounded) return motor.Velocity.Y > 0 ? "Jump" : "Fall";
            return speed > 0.5f ? "Run" : gettingUp ? "GetUp" : "Idle";
        }
    }
}
