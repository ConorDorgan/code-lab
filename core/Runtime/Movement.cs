using System;
using System.Numerics;

namespace FootRace.Core
{
    public struct RunnerInput
    {
        /// <summary>Direction on the ground plane (X and Z), length 0 to 1.</summary>
        public Vector2 Move;
        public bool JumpPressed;
        public bool JumpHeld;
        public bool DivePressed;
        public bool Grounded;

        /// <summary>True when LedgeRules.CanGrab says there is a ledge in front.</summary>
        public bool LedgeInReach;
        /// <summary>How far the top of that ledge is above the runner's feet.</summary>
        public float LedgeHeight;
        /// <summary>Ground-plane direction from the runner towards the ledge, length 1.</summary>
        public Vector2 LedgeDirection;

        /// <summary>True when WallRules.CanRun says there is a wall beside the runner.</summary>
        public bool WallInReach;
        /// <summary>Ground-plane direction out of that wall towards the runner, length 1.</summary>
        public Vector2 WallNormal;

        /// <summary>From the feet to GrappleRules.FindLedge's answer, while grappling.</summary>
        public Vector3 ToLedge;
    }

    /// <summary>What the runner is doing. The game layer uses this to pick the animation.</summary>
    public enum RunnerState { Normal, Diving, Sliding, Hanging, Climbing, WallRunning, Grappling }

    public static class LedgeRules
    {
        public const float MaxDistance = 0.6f;
        public const float MinHeight = 0.5f;
        public const float MaxHeight = 1.6f;

        /// <summary>Height is measured from the feet to the ledge top, distance from the runner to the wall.</summary>
        public static bool CanGrab(float height, float distance) =>
            distance <= MaxDistance && height >= MinHeight && height <= MaxHeight;
    }

    /// <summary>Only Wall pieces can be run on, along their two long faces.</summary>
    public static class WallRules
    {
        public const float MaxDistance = 0.6f;  // runner's centre to the wall's face
        public const float BelowTop = 0.5f;     // feet must be at least this far below the top
        public const float AboveBottom = -0.2f;

        public static bool CanRun(float distance, float feetBelowTop, float feetAboveBottom) =>
            distance <= MaxDistance && feetBelowTop >= BelowTop && feetAboveBottom >= AboveBottom;
    }

    /// <summary>
    /// Works out a runner's velocity each tick. The game layer handles collision:
    /// it moves the character by the returned amount and reports whether it is grounded.
    /// </summary>
    public sealed class RunnerMotor
    {
        public const float GroundAcceleration = 60f;
        public const float CoyoteTime = 0.10f;     // still allowed to jump just after leaving a ledge
        public const float JumpBuffer = 0.12f;     // a jump pressed just before landing still counts
        public const float JumpCut = 0.45f;        // releasing jump early gives a shorter hop
        public const float KnockbackStun = 0.35f;  // no steering just after being shoved
        public const float MaxFallSpeed = 30f;

        // Dive: a lunge that gains distance, paid for with a belly slide you can't steer.
        public const float DiveSpeedMultiplier = 1.35f;
        public const float DiveGroundLift = 5f;
        public const float DiveAirLift = 3.5f;
        public const float SlideTime = 0.7f;
        public const float SlideFriction = 2f;     // share of run speed lost per second

        // Ledge grab.
        public const float HangHeight = 1.3f;      // ledge top above the feet while hanging
        public const float AutoClimbDelay = 0.15f; // holding towards the ledge climbs after this
        public const float ClimbTime = 0.45f;
        public const float ClimbForward = 0.6f;
        public const float RegrabDelay = 0.4f;

        // Wall run: jump at a wall while moving along it. You rise, then sink, then drop off.
        public const float WallRunTime = 1.8f;
        public const float WallRunSpeed = 1.15f;     // times run speed
        public const float WallRunLift = 3f;
        public const float WallRunGravity = 4f;
        public const float WallRunMaxRise = 4f;      // rising faster than this, you finish the jump first
        public const float WallJumpUp = 1f;          // times jump velocity
        public const float WallJumpPush = 9f;        // metres per second away from the wall
        public const float WallJumpNoSteer = 0.35f;
        public const float WallCoyoteTime = 0.15f;   // still allowed to wall jump just after running out of wall

        public CharacterStats Stats { get; set; }
        /// <summary>Set from Health.SpeedFactor each tick. Being hurt slows running, diving and wall running.</summary>
        public float SpeedFactor { get; set; } = 1;
        /// <summary>Set from RaceEvents each tick. Less gravity means higher, longer jumps. Less traction means a slippery floor.</summary>
        public float GravityFactor { get; set; } = 1;
        public float Traction { get; set; } = 1;
        private float Speed => Stats.MoveSpeed * SpeedFactor;
        public Vector3 Velocity { get; private set; }
        public bool IsStunned => _stun > 0;
        public RunnerState State { get; private set; }
        /// <summary>Runners can only shove or use pick-ups while on their feet or jumping normally.</summary>
        public bool CanAct => State == RunnerState.Normal && !IsStunned;

        private float _coyote, _buffer, _stun;
        private int _airJumpsLeft;
        private bool _canCutJump;
        private bool _diveUsed;
        private float _stateTime, _regrab;
        private Vector2 _facing = Vector2.UnitY;
        private Vector2 _ledgeDirection;
        private Vector2 _wallNormal, _wallAlong;
        private Vector2 _lastWall;                   // can't run on a wall facing this way again until landing
        private float _wallCoyote, _noSteer;
        private bool _bounced;

        public bool IsGliding { get; private set; }

        /// <summary>While wall running, the direction out of the wall. Use it to pick the left or right animation.</summary>
        public Vector2 WallNormal => _wallNormal;

        /// <summary>The way the runner faces on the ground plane, length 1. Aiming and shoving turn them, which the game layer does.</summary>
        public Vector2 Facing { get => _facing; set => _facing = value; }

        public RunnerMotor(CharacterStats stats) { Stats = stats; }

        /// <summary>Advances one tick and returns how far to move.</summary>
        public Vector3 Step(RunnerInput input, float dt)
        {
            _stun = Math.Max(0, _stun - dt);
            _regrab = Math.Max(0, _regrab - dt);
            _stateTime += dt;
            _wallCoyote = Math.Max(0, _wallCoyote - dt);
            _noSteer = Math.Max(0, _noSteer - dt);
            IsGliding = false;

            if (State == RunnerState.Hanging) return Hang(input);
            if (State == RunnerState.Climbing) return Climb(dt);
            if (State == RunnerState.Grappling) return Grapple(input, dt);

            bool grounded = input.Grounded && Velocity.Y <= 0;
            if (State == RunnerState.WallRunning && WallRun(input, grounded, dt, out var moved)) return moved;
            if (CanGrabNow(input, grounded)) return Grab(input);
            if (CanStartWallRun(input, grounded, out var along)) return StartWallRun(input.WallNormal, along, dt);

            if (State == RunnerState.Normal && input.DivePressed && !_diveUsed && _stun <= 0) StartDive(input, ref grounded);
            if (State == RunnerState.Diving || State == RunnerState.Sliding) return DiveOrSlide(grounded, dt);

            if (grounded && Stats.Has(Ability.SpringLanding) && Velocity.Y <= -SpringRules.MinFallSpeed && _stun <= 0) grounded = !Bounce();

            var start = Velocity;
            var v = Velocity;
            _buffer = input.JumpPressed ? JumpBuffer : Math.Max(0, _buffer - dt);
            if (grounded)
            {
                _coyote = CoyoteTime;
                _airJumpsLeft = Stats.AirJumps;
                _canCutJump = false;
                _diveUsed = false;
                _lastWall = Vector2.Zero;
                _wallCoyote = 0;
                _noSteer = 0;
                v.Y = 0;
                start.Y = 0;
            }
            else
            {
                _coyote = Math.Max(0, _coyote - dt);
            }

            if (_buffer > 0 && _wallCoyote > 0 && _stun <= 0) return WallJump(dt);

            if (_stun <= 0)
            {
                var move = input.Move.LengthSquared() > 1 ? Vector2.Normalize(input.Move) : input.Move;
                if (move.LengthSquared() > 0.01f && _noSteer <= 0) _facing = Vector2.Normalize(move);
                var target = move * Speed;
                var flat = new Vector2(v.X, v.Z);
                float maxChange = _noSteer > 0 ? 0 : (grounded ? GroundAcceleration * Traction : Stats.AirAcceleration) * dt;
                var delta = target - flat;
                flat = _noSteer > 0 ? flat : delta.Length() <= maxChange ? target : flat + Vector2.Normalize(delta) * maxChange;
                v.X = flat.X;
                v.Z = flat.Y;

                if (_buffer > 0 && (_coyote > 0 || _airJumpsLeft > 0))
                {
                    if (_coyote <= 0) _airJumpsLeft--;
                    v.Y = Stats.JumpVelocity;
                    start.Y = v.Y;
                    _buffer = 0;
                    _coyote = 0;
                    _canCutJump = true;
                    grounded = false;
                }
                else if (_canCutJump && !input.JumpHeld && v.Y > 0)
                {
                    v.Y *= JumpCut;
                    start.Y = v.Y;
                    _canCutJump = false;
                }
            }

            if (!grounded) v.Y = Math.Max(-MaxFallSpeed, v.Y - CharacterStats.Gravity * GravityFactor * dt);
            if (IsGliding = !grounded && _stun <= 0 && input.JumpHeld && Stats.Has(Ability.Glide) && v.Y < -GlideRules.FallSpeed)
                v.Y = Math.Min(-GlideRules.FallSpeed, v.Y + GlideRules.Brake * dt);

            Velocity = v;
            return (start + v) * 0.5f * dt;
        }

        private bool Bounce()
        {
            Velocity = new Vector3(Velocity.X, SpringRules.BounceSpeed(-Velocity.Y), Velocity.Z);
            _airJumpsLeft = Stats.AirJumps;
            _canCutJump = _diveUsed = false;
            _lastWall = Vector2.Zero;
            return _bounced = true;
        }

        /// <summary>True once after a bounce. Launch whoever SpringRules.Launch says.</summary>
        public bool TakeBounce()
        {
            bool was = _bounced;
            _bounced = false;
            return was;
        }

        /// <summary>Call when the runner fires the hook and GrappleRules.FindLedge found something.</summary>
        public void StartGrapple()
        {
            if (State != RunnerState.Normal) LetGo();
            _coyote = _buffer = _wallCoyote = _noSteer = 0;
            _canCutJump = _diveUsed = false;
            _lastWall = Vector2.Zero;
            _airJumpsLeft = Stats.AirJumps;
            Enter(RunnerState.Grappling);
        }

        /// <summary>Reeled in until just short of the ledge, then hops onto it. Jumping lets go early.</summary>
        private Vector3 Grapple(RunnerInput input, float dt)
        {
            float left = input.ToLedge.Length();
            var flat = new Vector2(input.ToLedge.X, input.ToLedge.Z);
            if (flat.LengthSquared() > 0.01f) _facing = Vector2.Normalize(flat);
            bool there = left <= GrappleRules.PullSpeed * dt;
            if (!there && !input.JumpPressed && _stateTime < GrappleRules.MaxTime)
            {
                Velocity = input.ToLedge * (GrappleRules.PullSpeed / left);
                return Velocity * dt;
            }
            Velocity = new Vector3(_facing.X * Speed, GrappleRules.Hop, _facing.Y * Speed);
            Enter(RunnerState.Normal);
            return there ? input.ToLedge : Velocity * dt;
        }

        private void StartDive(RunnerInput input, ref bool grounded)
        {
            if (input.Move.LengthSquared() > 0.01f) _facing = Vector2.Normalize(input.Move);
            var flat = _facing * Speed * DiveSpeedMultiplier;
            float lift = grounded ? DiveGroundLift : Math.Max(Velocity.Y, DiveAirLift);
            Velocity = new Vector3(flat.X, lift, flat.Y);
            grounded = false;
            _diveUsed = true;
            _coyote = 0;
            _buffer = 0;
            _canCutJump = false;
            _wallCoyote = _noSteer = 0;
            Enter(RunnerState.Diving);
        }

        private Vector3 DiveOrSlide(bool grounded, float dt)
        {
            var start = Velocity;
            var v = Velocity;
            if (grounded)
            {
                if (State == RunnerState.Diving) Enter(RunnerState.Sliding);
                start.Y = 0;
                _lastWall = Vector2.Zero;
                var flat = new Vector2(v.X, v.Z);
                float speed = flat.Length();
                float slower = Math.Max(0, speed - SlideFriction * Speed * dt);
                flat = speed > 0 ? flat * (slower / speed) : flat;
                v = new Vector3(flat.X, 0, flat.Y);
                if (_stateTime >= SlideTime) Enter(RunnerState.Normal);
            }
            else
            {
                // Sliding off an edge carries on as a dive.
                if (State == RunnerState.Sliding) Enter(RunnerState.Diving);
                v.Y = Math.Max(-MaxFallSpeed, v.Y - CharacterStats.Gravity * GravityFactor * dt);
            }
            Velocity = v;
            return (start + v) * 0.5f * dt;
        }

        private bool CanGrabNow(RunnerInput input, bool grounded) =>
            input.LedgeInReach && !grounded && _stun <= 0 && _regrab <= 0 && Velocity.Y <= 1f
            && (State == RunnerState.Normal || State == RunnerState.Diving);

        private Vector3 Grab(RunnerInput input)
        {
            Velocity = Vector3.Zero;
            _lastWall = Vector2.Zero;
            _wallCoyote = _noSteer = 0;
            _ledgeDirection = input.LedgeDirection;
            _facing = input.LedgeDirection;
            _buffer = 0;
            _coyote = 0;
            _canCutJump = false;
            Enter(RunnerState.Hanging);
            // Settle so the hands meet the ledge.
            return new Vector3(0, input.LedgeHeight - HangHeight, 0);
        }

        private Vector3 Hang(RunnerInput input)
        {
            float towards = Vector2.Dot(input.Move, _ledgeDirection);
            if (input.JumpPressed || (towards > 0.3f && _stateTime >= AutoClimbDelay)) Enter(RunnerState.Climbing);
            else if (towards < -0.3f) LetGo();
            return Vector3.Zero;
        }

        /// <summary>Goes up for the first part of the climb, then forward onto the ledge.</summary>
        private Vector3 Climb(float dt)
        {
            const float upShare = 0.65f;
            float now = Math.Min(1, _stateTime / ClimbTime);
            float before = Math.Max(0, (_stateTime - dt) / ClimbTime);
            float Up(float t) => HangHeight * Math.Min(1, t / upShare);
            float Forward(float t) => ClimbForward * Math.Max(0, (t - upShare) / (1 - upShare));
            float forward = Forward(now) - Forward(before);
            if (now >= 1)
            {
                Enter(RunnerState.Normal);
                _diveUsed = false;
            }
            return new Vector3(_ledgeDirection.X * forward, Up(now) - Up(before), _ledgeDirection.Y * forward);
        }

        private bool CanStartWallRun(RunnerInput input, bool grounded, out Vector2 along)
        {
            along = Vector2.Zero;
            if (!input.WallInReach || grounded || State != RunnerState.Normal || _stun > 0 || Velocity.Y > WallRunMaxRise) return false;
            if (Vector2.Dot(input.WallNormal, _lastWall) > 0.5f) return false;
            along = new Vector2(-input.WallNormal.Y, input.WallNormal.X);
            float speed = Vector2.Dot(new Vector2(Velocity.X, Velocity.Z), along);
            if (speed < 0) along = -along;
            return Math.Abs(speed) >= 0.4f * Speed
                && Vector2.Dot(input.Move, along) > 0.3f && Vector2.Dot(input.Move, input.WallNormal) < 0.3f;
        }

        private Vector3 StartWallRun(Vector2 normal, Vector2 along, float dt)
        {
            _wallNormal = _lastWall = normal;
            _wallAlong = _facing = along;
            _coyote = _buffer = _wallCoyote = _noSteer = 0;
            _canCutJump = false;
            // A wall counts as a fresh start, so the dive and extra jumps come back.
            _diveUsed = false;
            _airJumpsLeft = Stats.AirJumps;
            Enter(RunnerState.WallRunning);
            Velocity = new Vector3(0, WallRunLift, 0);
            return AlongWall(dt);
        }

        private Vector3 AlongWall(float dt)
        {
            var flat = _wallAlong * Speed * WallRunSpeed;
            var start = new Vector3(flat.X, Velocity.Y, flat.Y);
            Velocity = new Vector3(flat.X, Velocity.Y - WallRunGravity * dt, flat.Y);
            return (start + Velocity) * 0.5f * dt;
        }

        /// <summary>Returns false when the run has ended and this tick should carry on as normal movement.</summary>
        private bool WallRun(RunnerInput input, bool grounded, float dt, out Vector3 moved)
        {
            moved = Vector3.Zero;
            if (!grounded && input.JumpPressed)
            {
                moved = WallJump(dt);
                return true;
            }
            if (grounded || !input.WallInReach || _stateTime >= WallRunTime || Vector2.Dot(input.Move, _wallAlong) < 0.1f)
            {
                _wallCoyote = WallCoyoteTime;
                Enter(RunnerState.Normal);
                return false;
            }
            moved = AlongWall(dt);
            return true;
        }

        private Vector3 WallJump(float dt)
        {
            var flat = _wallAlong * Speed * WallRunSpeed + _wallNormal * WallJumpPush;
            var start = new Vector3(flat.X, Stats.JumpVelocity * WallJumpUp, flat.Y);
            Velocity = start - new Vector3(0, CharacterStats.Gravity * GravityFactor * dt, 0);
            _buffer = _coyote = _wallCoyote = 0;
            _canCutJump = false;
            _noSteer = WallJumpNoSteer;
            _facing = Vector2.Normalize(flat);
            Enter(RunnerState.Normal);
            return (start + Velocity) * 0.5f * dt;
        }

        private void LetGo()
        {
            _regrab = RegrabDelay;
            Enter(RunnerState.Normal);
        }

        private void Enter(RunnerState state)
        {
            State = state;
            _stateTime = 0;
        }

        public void Knockback(Vector3 velocity, float stun = KnockbackStun)
        {
            if (State != RunnerState.Normal) LetGo();
            Velocity = velocity;
            _stun = stun;
            _wallCoyote = _noSteer = 0;
            _coyote = 0;
            _buffer = 0;
            _canCutJump = false;
        }

        /// <summary>Call on respawn or when the game layer hits a wall or ceiling.</summary>
        public void SetVelocity(Vector3 velocity) { Velocity = velocity; }

        /// <summary>Clears everything carried over from before a respawn.</summary>
        public void Reset()
        {
            Velocity = Vector3.Zero;
            _coyote = _buffer = _stun = 0;
            _airJumpsLeft = 0;
            _canCutJump = false;
            _diveUsed = false;
            _regrab = 0;
            _wallCoyote = _noSteer = 0;
            _lastWall = Vector2.Zero;
            _bounced = IsGliding = false;
            Enter(RunnerState.Normal);
        }
    }

    public static class JumpMath
    {
        /// <summary>
        /// Longest gap a running jump clears when landing `rise` metres higher (or lower
        /// if negative). Returns -1 if the landing is too high to reach.
        /// </summary>
        public static float MaxGap(CharacterStats stats, float rise)
        {
            float vy = stats.JumpVelocity;
            float inside = vy * vy - 2 * CharacterStats.Gravity * rise;
            if (inside < 0) return -1;
            return stats.MoveSpeed * (vy + (float)Math.Sqrt(inside)) / CharacterStats.Gravity;
        }
    }
}
