using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>Draws the player's runner, with the animations editor/runner.js picks. RunnerBody decides where it is.</summary>
    public sealed class Runner : MonoBehaviour
    {
        private const float TurnSpeed = 16;
        private const float ClipSpeed = 8; // metres a second the Run clip is made for
        private static readonly int RunSpeed = Animator.StringToHash("RunSpeed");

        public Animator Animator;

        /// <summary>Where the runner is drawn, smoothed between ticks.</summary>
        public Vector3 Shown { get; private set; }
        public string Playing { get; private set; }
        /// <summary>Changes when the runner is put somewhere new, so the camera cuts there instead of flying.</summary>
        public int Cuts { get; private set; }

        private RunnerBody _body;
        private Vector3 _before, _shove;
        private int _respawns;

        public void Follow(RunnerBody body)
        {
            _body = body;
            Cut();
            Animator.transform.rotation = Quaternion.LookRotation(Facing());
        }

        /// <summary>Call before each tick.</summary>
        public void Remember() => _before = CourseView.ToUnity(_body.Position);

        /// <summary>A shove goes where the camera points, whichever way the runner is going.</summary>
        public void ShoveTowards(Vector3 way) => _shove = way;

        public void Draw(float part, float dt)
        {
            if (_respawns != _body.Respawns) Cut();
            Shown = Vector3.Lerp(_before, CourseView.ToUnity(_body.Position), part);
            var model = Animator.transform;
            var facing = Facing();
            model.position = Shown;
            model.rotation = Quaternion.Slerp(model.rotation, Quaternion.LookRotation(facing), Mathf.Min(1, dt * TurnSpeed));

            var motor = _body.Motor;
            var velocity = new Vector3(motor.Velocity.X, 0, motor.Velocity.Z);
            float pace = Mathf.Max(0.5f, velocity.magnitude / ClipSpeed);
            Animator.SetFloat(RunSpeed, Vector3.Dot(velocity, facing) < -0.5f ? -pace : pace); // backwards when backing away

            string clip = PickAnimation(motor, velocity.magnitude);
            if (clip == Playing) return;
            Animator.CrossFadeInFixedTime(clip, clip == "BellySlide" ? 0.04f : 0.1f, 0, 0);
            Playing = clip;
        }

        private void Cut()
        {
            _respawns = _body.Respawns;
            _before = Shown = CourseView.ToUnity(_body.Position);
            Cuts++;
        }

        private Vector3 Facing() => _body.IsShoving && _body.Motor.State == RunnerState.Normal ? _shove : new Vector3(_body.Motor.Facing.X, 0, _body.Motor.Facing.Y);

        private string PickAnimation(RunnerMotor motor, float speed)
        {
            bool grounded = _body.Standing != null;
            if (_body.Done && grounded) return "Victory";
            switch (motor.State)
            {
                case RunnerState.Diving: return "Dive";
                case RunnerState.Sliding: return "BellySlide";
                case RunnerState.Hanging: return "LedgeHang";
                case RunnerState.Climbing: return "LedgeClimb";
                case RunnerState.WallRunning:
                    return motor.WallNormal.X * motor.Facing.Y - motor.WallNormal.Y * motor.Facing.X > 0 ? "WallRunLeft" : "WallRunRight";
            }
            if (motor.IsStunned) return "Stumble";
            if (_body.IsShoving) return "Shove";
            if (!grounded) return motor.Velocity.Y > 0 ? "Jump" : "Fall";
            return speed > 0.5f ? "Run" : "Idle";
        }
    }
}
