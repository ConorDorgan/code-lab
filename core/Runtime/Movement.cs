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
        public bool Grounded;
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

        public CharacterStats Stats { get; set; }
        public Vector3 Velocity { get; private set; }
        public bool IsStunned => _stun > 0;

        private float _coyote, _buffer, _stun;
        private int _airJumpsLeft;
        private bool _canCutJump;

        public RunnerMotor(CharacterStats stats) { Stats = stats; }

        /// <summary>Advances one tick and returns how far to move.</summary>
        public Vector3 Step(RunnerInput input, float dt)
        {
            var start = Velocity;
            var v = Velocity;
            bool grounded = input.Grounded && v.Y <= 0;

            _stun = Math.Max(0, _stun - dt);
            _buffer = input.JumpPressed ? JumpBuffer : Math.Max(0, _buffer - dt);
            if (grounded)
            {
                _coyote = CoyoteTime;
                _airJumpsLeft = Stats.AirJumps;
                _canCutJump = false;
                v.Y = 0;
                start.Y = 0;
            }
            else
            {
                _coyote = Math.Max(0, _coyote - dt);
            }

            if (_stun <= 0)
            {
                var move = input.Move.LengthSquared() > 1 ? Vector2.Normalize(input.Move) : input.Move;
                var target = move * Stats.MoveSpeed;
                var flat = new Vector2(v.X, v.Z);
                float maxChange = (grounded ? GroundAcceleration : Stats.AirAcceleration) * dt;
                var delta = target - flat;
                flat = delta.Length() <= maxChange ? target : flat + Vector2.Normalize(delta) * maxChange;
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

            if (!grounded) v.Y = Math.Max(-MaxFallSpeed, v.Y - CharacterStats.Gravity * dt);

            Velocity = v;
            return (start + v) * 0.5f * dt;
        }

        public void Knockback(Vector3 velocity)
        {
            Velocity = velocity;
            _stun = KnockbackStun;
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
