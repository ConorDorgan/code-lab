using System;
using FootRace.Core;
using UnityEngine;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>
    /// The player's runner. RunnerMotor decides how it moves; this finds the ground and ledges, moves the
    /// CharacterController and picks the animation, the way editor/runner.js does.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class Runner : MonoBehaviour
    {
        public const float Tick = 1f / 60;
        private const float Radius = 0.3f, Height = 1.5f, Skin = 0.03f;
        private const float StepUp = 0.3f, StepUpInAir = 0.05f; // in the air, a bit too low means the ledge
        private const float EdgeGrace = 0.1f;      // still standing this far past an edge
        private const float FallDepth = 10;        // this far below the platform counts as fallen
        private const float PlaytestRespawn = 0.32f; // the playtest is quicker than the game's 2.5 seconds
        private const float ShoveTime = 0.35f;
        private const float TurnSpeed = 16;
        private const float LongestFrame = 0.1f;

        private static readonly int RunSpeed = Animator.StringToHash("RunSpeed");

        public PlayerControls Controls;
        public Animator Animator;
        public Platform Spawn;

        public RunnerState State => _motor.State;
        public bool Grounded { get; private set; }
        public Vector3 Velocity => ToUnity(_motor.Velocity);
        public string Playing { get; private set; }
        /// <summary>Where the runner is drawn, smoothed between ticks.</summary>
        public Vector3 Shown { get; private set; }

        private readonly RunnerMotor _motor = new RunnerMotor(CharacterStats.From(Array.Empty<UpgradeDef>()));
        private CharacterController _body;
        private Platform[] _platforms;
        private Platform _held;
        private Vector3 _facing = Vector3.forward, _before, _position;
        private float _left, _down, _shoveBack;

        private void Awake()
        {
            _platforms = FindObjectsByType<Platform>();
            _body = GetComponent<CharacterController>();
            _body.radius = Radius;
            _body.height = Height;
            _body.skinWidth = Skin;
            _body.center = Vector3.up * (Height / 2 + Skin); // so the origin is at the feet
            _body.minMoveDistance = 0;
            Respawn();
            Shown = _position;
        }

        private void Update()
        {
            if (!Controls.Playing)
            {
                Animator.speed = 0;
                return;
            }
            Animator.speed = 1;
            if (Controls.TakeRestart()) Respawn();
            _left = Mathf.Min(_left + Time.deltaTime, LongestFrame);
            for (; _left >= Tick; _left -= Tick) Step();
            Draw();
        }

        private void Respawn()
        {
            _motor.Reset();
            _held = null;
            _down = _shoveBack = 0;
            Place(Spawn.Top);
            _before = _position;
            Grounded = true;
        }

        private void Step()
        {
            _before = _position;
            _shoveBack = Mathf.Max(0, _shoveBack - Tick);
            if (_down > 0)
            {
                _down -= Tick;
                Controls.Forget(); // or a dive pressed on the way down happens at the checkpoint
                if (_down <= 0) Respawn();
                return;
            }

            if (Controls.TakeShove() && _shoveBack <= 0 && _motor.CanAct)
            {
                _shoveBack = _motor.Stats.ShoveCooldown;
                _facing = Controls.Ahead;
            }

            var ahead = Controls.Ahead;
            var move = new Vector3(ahead.z, 0, -ahead.x) * Controls.Stick.x + ahead * Controls.Stick.y;
            var input = new RunnerInput
            {
                Move = ToFlat(move),
                JumpPressed = Controls.TakeJump(),
                JumpHeld = Controls.JumpHeld,
                DivePressed = Controls.TakeDive(),
                Grounded = Grounded
            };
            var ledge = Grounded ? null : FindLedge(move, ref input);

            var before = _motor.State;
            var moved = ToUnity(_motor.Step(input, Tick));
            if (_motor.State == RunnerState.Hanging && before != RunnerState.Hanging) _held = ledge;

            Face(move, input);
            if (_held) Climb(moved);
            else Collide(moved);
            if (_motor.State != RunnerState.Hanging && _motor.State != RunnerState.Climbing) _held = null;

            if (_position.y < Spawn.Top.y - FallDepth) _down = _motor.Stats.RespawnTime * PlaytestRespawn;
        }

        // ---------- Moving ----------

        private void Place(Vector3 at)
        {
            _body.enabled = false; // or the controller puts it back
            transform.position = _position = at;
            _body.enabled = true;
        }

        /// <summary>Hanging from a ledge or climbing it, which goes through the platform's edge.</summary>
        private void Climb(Vector3 moved)
        {
            var to = _position + moved;
            to.y = Mathf.Min(to.y, _held.Top.y);
            Place(to);
            Grounded = false;
        }

        private void Collide(Vector3 moved)
        {
            _body.stepOffset = Grounded ? StepUp : StepUpInAir;
            var hit = _body.Move(moved);
            var velocity = Velocity;
            if ((hit & CollisionFlags.Sides) != 0)
            {
                // Whatever the wall stopped is gone.
                var went = (transform.position - _position) / Tick;
                if (Mathf.Abs(went.x) < Mathf.Abs(velocity.x)) velocity.x = went.x;
                if (Mathf.Abs(went.z) < Mathf.Abs(velocity.z)) velocity.z = went.z;
            }
            if ((hit & CollisionFlags.Above) != 0) velocity.y = Mathf.Min(0, velocity.y);
            if (hit != CollisionFlags.None && velocity != Velocity) _motor.SetVelocity(new System.Numerics.Vector3(velocity.x, velocity.y, velocity.z));

            Grounded = velocity.y <= 0 && FindGround(Grounded ? StepUp : StepUpInAir);
            _position = transform.position;
        }

        /// <summary>Looks for ground up to `reach` below the feet, and settles onto it.</summary>
        private bool FindGround(float reach)
        {
            const float lift = 0.5f;
            var from = transform.position + Vector3.up * (lift + EdgeGrace);
            if (!Physics.SphereCast(from, EdgeGrace, Vector3.down, out var ground, lift + reach, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore)) return false;
            float drop = ground.distance - lift;
            if (drop > 0) _body.Move(Vector3.down * drop);
            return true;
        }

        private Platform FindLedge(Vector3 move, ref RunnerInput input)
        {
            Platform best = null;
            float nearest = float.MaxValue;
            var towards = move.sqrMagnitude > 0 ? move : _facing;
            foreach (var platform in _platforms)
            {
                float height = platform.Top.y - _position.y;
                var offset = platform.Nearest(_position) - new Vector2(_position.x, _position.z);
                float distance = offset.magnitude;
                if (distance < 0.01f || distance >= nearest || !LedgeRules.CanGrab(height, distance)) continue;
                var way = offset / distance;
                if (towards.x * way.x + towards.z * way.y < 0.3f) continue;
                best = platform;
                nearest = distance;
                input.LedgeInReach = true;
                input.LedgeHeight = height;
                input.LedgeDirection = new Flat(way.x, way.y);
            }
            return best;
        }

        // ---------- Looks ----------

        /// <summary>RunnerMotor keeps its facing to itself, so this follows the same rules.</summary>
        private void Face(Vector3 move, RunnerInput input)
        {
            var velocity = Velocity;
            velocity.y = 0;
            switch (_motor.State)
            {
                case RunnerState.Normal when !_motor.IsStunned && move.sqrMagnitude > 0.01f: _facing = move.normalized; break;
                case RunnerState.Diving when velocity.sqrMagnitude > 0.01f: _facing = velocity.normalized; break;
                case RunnerState.Hanging when input.LedgeInReach: _facing = new Vector3(input.LedgeDirection.X, 0, input.LedgeDirection.Y); break;
            }
        }

        private void Draw()
        {
            Shown = Vector3.Lerp(_before, _position, _left / Tick);
            var model = Animator.transform;
            model.position = Shown;
            model.rotation = Quaternion.Slerp(model.rotation, Quaternion.LookRotation(_facing), Mathf.Min(1, Time.deltaTime * TurnSpeed));

            var velocity = Velocity;
            velocity.y = 0;
            float pace = Mathf.Max(0.5f, velocity.magnitude / _motor.Stats.MoveSpeed);
            Animator.SetFloat(RunSpeed, Vector3.Dot(velocity, _facing) < -0.5f ? -pace : pace); // backwards when backing away

            string clip = PickAnimation(velocity.magnitude);
            if (clip == Playing) return;
            Animator.CrossFadeInFixedTime(clip, clip == "BellySlide" ? 0.04f : 0.1f, 0, 0);
            Playing = clip;
        }

        private string PickAnimation(float speed)
        {
            switch (_motor.State)
            {
                case RunnerState.Diving: return "Dive";
                case RunnerState.Sliding: return "BellySlide";
                case RunnerState.Hanging: return "LedgeHang";
                case RunnerState.Climbing: return "LedgeClimb";
            }
            if (_motor.IsStunned) return "Stumble";
            if (_shoveBack > _motor.Stats.ShoveCooldown - ShoveTime) return "Shove";
            if (!Grounded) return _motor.Velocity.Y > 0 ? "Jump" : "Fall";
            return speed > 0.5f ? "Run" : "Idle";
        }

        private static Flat ToFlat(Vector3 v) => new Flat(v.x, v.z);
        private static Vector3 ToUnity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
