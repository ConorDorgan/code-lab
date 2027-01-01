using System;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// How a runner moves: works out their velocity each tick from what they press and what they touch. RunnerBody does the collisions.
    /// It has the same jump, dive, ledge and wall reach as core's RunnerMotor, which the courses are measured with, but it keeps
    /// momentum: running builds up, turning carries speed round, falls are heavier than rises, and moving platforms throw you.
    /// Going faster than a run takes skill: slides that are cut short or jumped out of, and hops timed to the landing.
    /// </summary>
    public sealed class Mover
    {
        // Running.
        public const float Push = 58;           // metres a second squared from a standstill
        public const float PushAtSpeed = 26;    // and close to full speed
        public const float Brake = 44;          // nothing pressed
        public const float Skid = 74;           // pressing the other way
        public const float TurnRate = 13;       // radians a second at which running speed swings round to a new way
        public const float FadeFast = 4.5f;     // how quickly speed above their own wears off on the ground
        public const float AirFadeFast = 0.5f, AirTurn = 2.6f; // in the air it lasts, and swings round with the keys at this many radians a second
        public const float MostSpeed = 1.6f;    // times running speed, however it's gained
        public const float AirLetGo = 0.45f;    // share of the air steering that slows them when nothing is pressed

        // Sliding feet first, for as long as the key is held. It starts with a burst, wears off, and can be let go or jumped out of at any time.
        public const float SlideBurst = 2.6f, SlideMost = 1.42f; // metres a second more, up to this many times running speed
        public const float SlideRecharge = 1.1f; // seconds until the next burst. A slide before then only keeps the speed
        public const float SlideFade = 3.6f, SlideSteer = 1.9f, LongestSlide = 1.5f;
        public const float SlideStarts = 0.6f, SlideEnds = 0.7f; // share of running speed
        public const float CrouchSpeed = 0.45f; // the same, with the slide key held and too slow to slide
        public const float DropSpeed = 9, DropShare = 0.3f, MostDrop = 3.5f; // sliding out of a fall turns some of it into speed

        // Bunny hops: jumping again just as they land keeps all their speed and adds a little.
        public const float HopWindow = 0.1f, HopGain = 0.75f, HopMost = 1.45f;

        // Jumping. The rise is core's; then they hang for a moment and come down harder.
        public const float CoyoteTime = 0.12f, JumpBuffer = 0.15f;
        public const float HangSpeed = 2f, HangGravity = 0.6f; // up or down slower than this, while jump is held
        public const float CutGravity = 2.6f;   // still rising with jump let go
        public const float FallGravity = 1.28f;

        // Dashing, with a power card in the arena: straight, level and very quick.
        public const float DashSpeed = 3, DashTime = 0.17f, DashKeeps = 1.3f; // times running speed, seconds, and what's left afterwards

        // Landing from high up costs a moment. An ordinary jump lands at about 11.
        public const float SoftLanding = 15, HardLanding = 27, StaggerTime = 0.4f, StaggerSpeed = 0.45f;

        // Diving ends in a belly slide, which steers a little and can be jumped out of, but late enough that diving over and over is no faster than running.
        public const float SlideTurn = 1.1f, SlideJumpAfter = 0.65f, SlideJump = 0.85f;

        // Ledges.
        public const float SettleTime = 0.07f;  // the hands reach the ledge this fast, not at once
        public const float VaultHeight = 1f, VaultTime = 0.3f; // a low ledge at a run is hopped over
        public const float ClimbOffSpeed = 0.55f; // share of running speed they step off with
        public const float VaultKeeps = 0.9f;   // share of their own speed after hopping over a low one

        // Wall running.
        public const float WallPush = 30;       // speeding up along the wall
        public const float WallFade = 2;        // speed above that wears off slowly
        public const float WallRise = 2.5f, WallMostRise = 3f;
        public const float WallEasy = 0.6f, WallEasyGravity = 1.7f, WallTired = 5.6f; // gravity is light at first, then grows
        public const float WallStick = 0.12f;   // letting go of the keys for less than this doesn't drop them
        public const float WallSteer = 0.2f;    // after kicking off, no steering for this long, then it comes back

        public CharacterStats Stats { get; set; }
        /// <summary>From being hurt, boosted or aiming.</summary>
        public float SpeedFactor { get; set; } = 1;
        public float GravityFactor { get; set; } = 1;
        public float Traction { get; set; } = 1;

        /// <summary>Over the ground while standing on something that moves, and through the air otherwise.</summary>
        public Vector3 Velocity { get; private set; }
        public RunnerState State { get; private set; }
        /// <summary>Knocked off their feet: they tumble, and can't do anything until it's over.</summary>
        public bool IsLimp => LimpLeft > 0;
        public float LimpLeft { get; private set; }
        /// <summary>No control for a moment, limp or not.</summary>
        public bool IsStunned => _stun > 0 || IsLimp;
        public bool CanAct => State == RunnerState.Normal && !IsStunned;
        public bool IsGliding { get; private set; }
        /// <summary>The slide key is held. Set it before each step.</summary>
        public bool WantsSlide { get; set; }
        /// <summary>Sliding feet first. They can still shoot, jump and use things, so the state stays Normal.</summary>
        public bool IsSliding { get; private set; }
        /// <summary>Down low, still or creeping along: what the slide key does without the speed for a slide.</summary>
        public bool IsCrouching { get; private set; }
        /// <summary>Hopping over something low at a run, rather than climbing up it.</summary>
        public bool IsVaulting { get; private set; }
        /// <summary>The way to the ledge they last held, along the ground.</summary>
        public Vector2 LedgeDirection => _ledgeDirection;
        /// <summary>Well-timed hops in a row.</summary>
        public int Hops { get; private set; }
        /// <summary>Getting over a heavy landing or a tumble, from 1 down to 0.</summary>
        public float Stagger { get; private set; }

        /// <summary>While wall running, the direction out of the wall.</summary>
        public Vector2 WallNormal => _wallNormal;
        /// <summary>The way they face along the ground, length 1. Aiming and shoving turn them, which RunnerBody does.</summary>
        public Vector2 Facing { get => _facing; set => _facing = value; }

        private float Speed => Stats.MoveSpeed * SpeedFactor;

        public bool IsDashing => _dash > 0;
        private float _dash;
        private Vector2 _dashWay;

        /// <summary>False if they can't just now.</summary>
        public bool Dash(Vector2 way)
        {
            if (IsDashing || IsStunned || State != RunnerState.Normal && State != RunnerState.WallRunning) return false;
            if (State != RunnerState.Normal) LetGo();
            _dashWay = Vector2.Normalize(way.LengthSquared() > 0.01f ? way : _facing);
            _dash = DashTime;
            Velocity = new Vector3(_dashWay.X, 0, _dashWay.Y) * (Stats.MoveSpeed * DashSpeed);
            IsSliding = _rising = false;
            _fell = Stagger = 0;
            return true;
        }

        private Vector3 DashOn(float dt)
        {
            _dash = Math.Max(0, _dash - dt);
            float fast = Stats.MoveSpeed * DashSpeed;
            if (Velocity.X * _dashWay.X + Velocity.Z * _dashWay.Y < fast * 0.5f) _dash = 0; // into a wall
            var step = Velocity * dt;
            if (_dash <= 0) Velocity *= DashKeeps / DashSpeed;
            return step;
        }

        private float _coyote, _buffer, _stun, _stateTime, _regrab, _wallCoyote, _noSteer, _loose, _settle, _climbTime, _fell, _falling, _recharge, _slid, _landed, _vaultSpeed, _dropped;
        private Vector3 _carried;
        private int _airJumpsLeft;
        private bool _rising, _diveUsed, _wasGrounded, _bounced, _airJumped, _slideSpent, _kicked;
        private Vector2 _facing = Vector2.UnitY, _ledgeDirection, _wallNormal, _wallAlong;
        private Vector2 _lastWall; // can't run on a wall facing this way again until landing

        public Mover(CharacterStats stats) { Stats = stats; }

        /// <summary>Advances one tick and returns how far to move. carried is the velocity of whatever they're standing on.</summary>
        public Vector3 Step(RunnerInput input, float dt, Vector3 carried = default)
        {
            _stun = Math.Max(0, _stun - dt);
            _regrab = Math.Max(0, _regrab - dt);
            _wallCoyote = Math.Max(0, _wallCoyote - dt);
            _noSteer = Math.Max(0, _noSteer - dt);
            Stagger = Math.Max(0, Stagger - dt / StaggerTime);
            _recharge = Math.Max(0, _recharge - dt);
            _landed += dt;
            _stateTime += dt;
            if (!WantsSlide) _slideSpent = false;
            if (State != RunnerState.Normal || IsStunned) IsSliding = false;
            IsCrouching = false;
            _buffer = input.JumpPressed ? JumpBuffer : Math.Max(0, _buffer - dt);
            IsGliding = false;

            if (IsLimp) return Tumble(input.Grounded && Velocity.Y <= 0, dt);
            if (IsDashing) return DashOn(dt);
            if (State == RunnerState.Hanging) return Hang(input, dt);
            if (State == RunnerState.Climbing) return Climb(input, dt);
            if (State == RunnerState.Grappling) return Grapple(input, dt);

            bool grounded = input.Grounded && Velocity.Y <= 0;
            if (State == RunnerState.WallRunning && WallRun(input, grounded, dt, out var along)) return along;
            if (CanGrabNow(input, grounded)) return Grab(input, dt);
            if (CanStartWallRun(input, grounded, out var way)) return StartWallRun(input.WallNormal, way, dt);
            if (State == RunnerState.Normal && input.DivePressed && !_diveUsed && _stun <= 0) StartDive(input, ref grounded, carried);
            if (State == RunnerState.Diving || State == RunnerState.Sliding)
            {
                if (State == RunnerState.Sliding && grounded && WantsSlide && !_slideSpent)
                {
                    Enter(RunnerState.Normal); // up from their belly onto their feet, still sliding
                    return Walk(input, true, dt, carried, 1);
                }
                if (!(State == RunnerState.Sliding && grounded && _buffer > 0 && _stateTime >= SlideJumpAfter)) return DiveOrSlide(input, grounded, dt);
                Enter(RunnerState.Normal); // up out of the slide, into a jump
                _coyote = CoyoteTime;
                _wasGrounded = true;
                var hop = Walk(input, true, dt, carried, SlideJump);
                _diveUsed = true; // the next dive waits until they land
                return hop;
            }
            return Walk(input, grounded, dt, carried, 1);
        }

        // ---------- On their feet, or in the air ----------

        private Vector3 Walk(RunnerInput input, bool grounded, float dt, Vector3 carried, float spring)
        {
            if (grounded && Stats.Has(Ability.SpringLanding) && _fell >= LeastBounce && _stun <= 0) grounded = !Bounce();
            if (grounded && !_wasGrounded) Land(carried);
            bool left = _wasGrounded;
            if (!grounded) IsSliding = _slideSpent = false;
            _wasGrounded = grounded;
            var v = Velocity;
            if (!grounded && left)
            {
                v.X += _carried.X; // ran off something that moves
                v.Z += _carried.Z;
            }
            _carried = grounded ? carried : default;
            if (grounded)
            {
                Refresh();
                _coyote = CoyoteTime;
                _wallCoyote = _noSteer = 0;
                _rising = false;
                v.Y = 0;
            }
            else _coyote = Math.Max(0, _coyote - dt);
            if (_buffer > 0 && _wallCoyote > 0 && _stun <= 0) return WallJump(input, dt);

            float up = v.Y;
            if (_stun <= 0)
            {
                var move = input.Move.LengthSquared() > 1 ? Vector2.Normalize(input.Move) : input.Move;
                if (move.LengthSquared() > 0.01f && _noSteer <= 0) _facing = Vector2.Normalize(move);
                var flat = Slide(new Vector2(v.X, v.Z), move, grounded, dt) ?? Steer(new Vector2(v.X, v.Z), move, grounded, dt);
                v.X = flat.X;
                v.Z = flat.Y;
                IsCrouching = grounded && WantsSlide && !IsSliding;
                if (_buffer > 0 && (_coyote > 0 || _airJumpsLeft > 0))
                {
                    if (_coyote <= 0)
                    {
                        _airJumpsLeft--;
                        _airJumped = true;
                    }
                    else Hop(ref v, move);
                    if (grounded)
                    {
                        // Whatever they stand on throws them.
                        v.X += carried.X;
                        v.Z += carried.Z;
                    }
                    v.Y = up = Stats.JumpVelocity * (float)Math.Sqrt(spring);
                    _buffer = _coyote = Stagger = 0;
                    _rising = true;
                    grounded = _wasGrounded = IsSliding = IsCrouching = false;
                }
            }
            if (grounded)
            {
                _fell = 0;
                Velocity = v;
                return v * dt;
            }
            v.Y = Fall(v.Y, input.JumpHeld, dt);
            if (v.Y <= 0) _rising = false;
            if (IsGliding = _stun <= 0 && input.JumpHeld && Stats.Has(Ability.Glide) && v.Y < -GlideRules.FallSpeed) v.Y = Math.Min(-GlideRules.FallSpeed, v.Y + GlideRules.Brake * dt);
            _fell = Math.Max(0, -v.Y);
            Velocity = v;
            return new Vector3(v.X, (up + v.Y) / 2, v.Z) * dt;
        }

        private float Fall(float speed, bool held, float dt)
        {
            float pull = speed > 0 && _rising && !held ? CutGravity : held && Math.Abs(speed) < HangSpeed ? HangGravity : speed > 0 ? 1 : FallGravity;
            return Math.Max(-RunnerMotor.MaxFallSpeed, speed - CharacterStats.Gravity * GravityFactor * pull * dt);
        }

        /// <summary>The new speed along the ground.</summary>
        private Vector2 Steer(Vector2 flat, Vector2 move, bool grounded, float dt)
        {
            float control = grounded ? Traction : _noSteer <= 0 ? 1 : Math.Clamp(1 - _noSteer / (RunnerMotor.WallJumpNoSteer - WallSteer), 0, 1);
            float most = Speed * (1 - StaggerSpeed * Stagger) * (grounded && WantsSlide ? CrouchSpeed : 1), now = flat.Length(), wanted = move.Length();
            if (control <= 0) return flat;
            if (wanted < 0.05f)
            {
                float slower = grounded ? Brake * Traction : Stats.AirAcceleration * AirLetGo;
                return now <= slower * dt ? Vector2.Zero : flat * ((now - slower * dt) / now);
            }
            var way = move / wanted;
            float ahead = now > 0.01f ? Vector2.Dot(flat / now, way) : 1;
            if (!grounded && !_kicked && now > most && wanted > 0.9f && ahead > 0.2f) // a kick off a wall is aimed at the next thing, and has to be easy to rein in
            {
                // Faster than they can run: the keys swing it round without losing any.
                float turn = (float)Math.Atan2(flat.X * way.Y - flat.Y * way.X, Vector2.Dot(flat, way)), step = AirTurn * control * dt;
                return Turn(flat, Math.Clamp(turn, -step, step)) * (Math.Max(most, now - AirFadeFast * dt) / now);
            }
            if (!grounded)
            {
                // Speed from a dive, a kick or a platform lasts in the air, but can only be steered, not added to.
                float cap = Math.Max(most * wanted, Math.Min(now, now - AirFadeFast * dt) * Math.Max(0, ahead));
                return Towards(flat, way * cap, Stats.AirAcceleration * control * dt);
            }
            if (ahead < -0.3f && now > 1) return Towards(flat, way * most * wanted, Skid * Traction * dt);
            // Swing the speed round first, so a turn isn't a stop and a start.
            if (now > 0.5f)
            {
                float turn = (float)Math.Atan2(flat.X * way.Y - flat.Y * way.X, Vector2.Dot(flat, way)), step = TurnRate * Traction * dt;
                flat = Turn(flat, Math.Clamp(turn, -step, step));
            }
            float goal = most * wanted;
            if (now > Speed && _landed < HopWindow && wanted > 0.9f) return flat; // time to hop again
            if (now > goal) return Towards(flat, way * goal, (now > Speed ? FadeFast : Brake) * Traction * dt);
            float push = Push + (PushAtSpeed - Push) * (most > 0 ? Math.Min(1, now / most) : 1);
            return Towards(flat, way * goal, push * Traction * dt);
        }

        /// <summary>The new speed along the ground while sliding feet first, or null when they aren't.</summary>
        private Vector2? Slide(Vector2 flat, Vector2 move, bool grounded, float dt)
        {
            float now = flat.Length();
            if (!grounded) return null;
            if (!IsSliding)
            {
                if (!WantsSlide || _slideSpent || now < Speed * SlideStarts) return null;
                float fast = now;
                if (_recharge <= 0)
                {
                    fast = Math.Max(now, Math.Min(now + SlideBurst, Speed * SlideMost));
                    _recharge = SlideRecharge;
                }
                if (_landed <= 0) fast += Math.Clamp((_dropped - DropSpeed) * DropShare, 0, MostDrop);
                fast = Math.Max(now, Math.Min(fast, Speed * MostSpeed));
                flat *= fast / now;
                now = fast;
                IsSliding = _slideSpent = true;
                _slid = 0;
            }
            _slid += dt;
            if (!WantsSlide || _slid > LongestSlide || now < Speed * SlideEnds)
            {
                IsSliding = false;
                return null;
            }
            if (move.LengthSquared() > 0.01f)
            {
                float turn = (float)Math.Atan2(flat.X * move.Y - flat.Y * move.X, Vector2.Dot(flat, move));
                flat = Turn(flat, Math.Clamp(turn, -SlideSteer * dt, SlideSteer * dt));
            }
            _facing = Vector2.Normalize(flat);
            return flat * ((now - SlideFade * Traction * dt) / now);
        }

        /// <summary>Jumping within a moment of landing, with the keys held the way they're going, adds some speed. Any later and the run of hops is over.</summary>
        private void Hop(ref Vector3 v, Vector2 move)
        {
            var flat = new Vector2(v.X, v.Z);
            float now = flat.Length();
            if (_landed > HopWindow || now < Speed * 0.9f || Vector2.Dot(flat, move) < 0.5f * now) { Hops = 0; return; }
            Hops++;
            float fast = Math.Max(now, Math.Min(now + HopGain, Speed * HopMost));
            v.X *= fast / now;
            v.Z *= fast / now;
        }

        private static Vector2 Towards(Vector2 from, Vector2 to, float step)
        {
            var left = to - from;
            float far = left.Length();
            return far <= step ? to : from + left * (step / far);
        }

        private static Vector2 Turn(Vector2 v, float angle)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
        }

        private void Land(Vector3 carried)
        {
            _landed = 0;
            _dropped = _fell;
            if (!WantsSlide || new Vector2(Velocity.X, Velocity.Z).Length() < Speed * SlideStarts) // a slide takes the weight
                Stagger = Math.Max(Stagger, Math.Clamp((_fell - SoftLanding) / (HardLanding - SoftLanding), 0, 1));
            Velocity -= new Vector3(carried.X, 0, carried.Z); // from through the air to over the platform
            _fell = 0;
        }

        /// <summary>The ground, a wall or a ledge gives back the dive and any extra jumps.</summary>
        private void Refresh()
        {
            _airJumpsLeft = Stats.AirJumps;
            _diveUsed = false;
            _lastWall = Vector2.Zero;
            _kicked = false;
        }

        // Falling is quicker here than core expects, which would keep bounces going for ages.
        private static readonly float FallsFaster = (float)Math.Sqrt(FallGravity);
        /// <summary>With jump upgrades an ordinary jump also lands fast, and mustn't bounce every time.</summary>
        private float LeastBounce => FallsFaster * Math.Max(SpringRules.MinFallSpeed, Stats.JumpVelocity * 1.08f);

        private bool Bounce()
        {
            Velocity = new Vector3(Velocity.X, SpringRules.BounceSpeed(_fell / FallsFaster), Velocity.Z);
            Refresh();
            _rising = false;
            _fell = 0;
            return _bounced = true;
        }

        /// <summary>Thrown up by something springy. They keep their speed along the ground, and can dive and steer again.</summary>
        public void Spring(float up)
        {
            if (State != RunnerState.Normal) Enter(RunnerState.Normal);
            Refresh();
            Velocity = new Vector3(Velocity.X, up, Velocity.Z);
            IsSliding = _rising = _wasGrounded = false;
            _coyote = _buffer = _fell = 0;
        }

        /// <summary>True once after a bounce. Launch whoever SpringRules.Launch says.</summary>
        public bool TakeBounce()
        {
            bool was = _bounced;
            _bounced = false;
            return was;
        }

        /// <summary>True once after a jump in mid-air.</summary>
        public bool TakeAirJump()
        {
            bool was = _airJumped;
            _airJumped = false;
            return was;
        }

        // ---------- Diving and sliding ----------

        private void StartDive(RunnerInput input, ref bool grounded, Vector3 carried)
        {
            if (input.Move.LengthSquared() > 0.01f) _facing = Vector2.Normalize(input.Move);
            float ahead = Math.Min(Vector2.Dot(new Vector2(Velocity.X, Velocity.Z), _facing), Speed * MostSpeed); // never slower than they already were
            IsSliding = false;
            var flat = _facing * Math.Max(ahead, Speed * RunnerMotor.DiveSpeedMultiplier);
            if (grounded) flat += new Vector2(carried.X, carried.Z);
            Velocity = new Vector3(flat.X, grounded ? RunnerMotor.DiveGroundLift : Math.Max(Velocity.Y, RunnerMotor.DiveAirLift), flat.Y);
            grounded = _wasGrounded = _rising = false;
            _diveUsed = true;
            _coyote = _buffer = _wallCoyote = _noSteer = 0;
            Enter(RunnerState.Diving);
        }

        private Vector3 DiveOrSlide(RunnerInput input, bool grounded, float dt)
        {
            var v = Velocity;
            if (!grounded)
            {
                if (State == RunnerState.Sliding) Enter(RunnerState.Diving); // off an edge
                float up = v.Y;
                v.Y = Math.Max(-RunnerMotor.MaxFallSpeed, up - CharacterStats.Gravity * GravityFactor * dt);
                _fell = Math.Max(0, -v.Y);
                Velocity = v;
                return new Vector3(v.X, (up + v.Y) / 2, v.Z) * dt;
            }
            if (State == RunnerState.Diving) Enter(RunnerState.Sliding);
            _lastWall = Vector2.Zero;
            _wasGrounded = true;
            _fell = 0;
            var flat = new Vector2(v.X, v.Z);
            float speed = flat.Length(), slower = Math.Max(0, speed - RunnerMotor.SlideFriction * Speed * Traction * dt);
            if (speed > 0.1f)
            {
                if (input.Move.LengthSquared() > 0.01f)
                {
                    float turn = (float)Math.Atan2(flat.X * input.Move.Y - flat.Y * input.Move.X, Vector2.Dot(flat, input.Move));
                    flat = Turn(flat, Math.Clamp(turn, -SlideTurn * dt, SlideTurn * dt));
                    _facing = Vector2.Normalize(flat);
                }
                flat *= slower / speed;
            }
            Velocity = new Vector3(flat.X, 0, flat.Y);
            if (_stateTime >= RunnerMotor.SlideTime) Enter(RunnerState.Normal);
            return Velocity * dt;
        }

        // ---------- Ledges ----------

        private bool CanGrabNow(RunnerInput input, bool grounded) =>
            input.LedgeInReach && !grounded && _stun <= 0 && _regrab <= 0 && Velocity.Y <= 1 && (State == RunnerState.Normal || State == RunnerState.Diving);

        private Vector3 Grab(RunnerInput input, float dt)
        {
            bool vault = input.LedgeHeight <= VaultHeight && Vector2.Dot(input.Move, input.LedgeDirection) > 0.5f;
            IsVaulting = vault;
            _vaultSpeed = vault ? Vector2.Dot(new Vector2(Velocity.X, Velocity.Z), input.LedgeDirection) * VaultKeeps : 0;
            Velocity = Vector3.Zero;
            Refresh();
            _ledgeDirection = _facing = input.LedgeDirection;
            _coyote = _buffer = _wallCoyote = _noSteer = _fell = 0;
            _rising = _wasGrounded = false;
            _settle = input.LedgeHeight - RunnerMotor.HangHeight;
            _climbTime = vault ? VaultTime : RunnerMotor.ClimbTime;
            Enter(RunnerState.Hanging);
            if (vault) Enter(RunnerState.Climbing);
            return Settle(dt);
        }

        /// <summary>Brings the hands to the ledge over a few ticks.</summary>
        private Vector3 Settle(float dt)
        {
            float step = Math.Abs(_settle) < 0.002f ? _settle : _settle * Math.Min(1, dt / SettleTime * 1.6f);
            _settle -= step;
            return Vector3.UnitY * step;
        }

        private Vector3 Hang(RunnerInput input, float dt)
        {
            float towards = Vector2.Dot(input.Move, _ledgeDirection);
            if (_buffer > 0 || (towards > 0.3f && _stateTime >= RunnerMotor.AutoClimbDelay))
            {
                _buffer = 0;
                Enter(RunnerState.Climbing);
            }
            else if (towards < -0.3f) LetGo();
            return Settle(dt);
        }

        /// <summary>Up for the first part, then forward onto the ledge.</summary>
        private Vector3 Climb(RunnerInput input, float dt)
        {
            const float upShare = 0.65f;
            float Ease(float t) => t * (2 - t);
            float Up(float t) => RunnerMotor.HangHeight * Ease(Math.Min(1, t / upShare));
            float Forward(float t) => RunnerMotor.ClimbForward * Math.Max(0, (t - upShare) / (1 - upShare));
            float now = Math.Min(1, _stateTime / _climbTime), before = Math.Max(0, (_stateTime - dt) / _climbTime), forward = Forward(now) - Forward(before);
            var moved = new Vector3(_ledgeDirection.X * forward, Up(now) - Up(before), _ledgeDirection.Y * forward) + (now >= 1 ? Vector3.UnitY * _settle : Settle(dt));
            if (now < 1) return moved;
            _settle = 0;
            // Straight into a run if they're holding a way.
            float on = Math.Clamp(Vector2.Dot(input.Move, _ledgeDirection), 0, 1) * Math.Max(Speed * ClimbOffSpeed, _vaultSpeed);
            Velocity = new Vector3(_ledgeDirection.X * on, 0, _ledgeDirection.Y * on);
            _wasGrounded = true;
            Enter(RunnerState.Normal);
            return moved;
        }

        private void LetGo()
        {
            _regrab = RunnerMotor.RegrabDelay;
            _settle = 0;
            Enter(RunnerState.Normal);
        }

        // ---------- Walls ----------

        private bool CanStartWallRun(RunnerInput input, bool grounded, out Vector2 along)
        {
            along = Vector2.Zero;
            if (!input.WallInReach || grounded || State != RunnerState.Normal || _stun > 0 || Velocity.Y > RunnerMotor.WallRunMaxRise) return false;
            if (Vector2.Dot(input.WallNormal, _lastWall) > 0.5f) return false;
            along = new Vector2(-input.WallNormal.Y, input.WallNormal.X);
            float speed = Vector2.Dot(new Vector2(Velocity.X, Velocity.Z), along);
            if (speed < 0) along = -along;
            return Math.Abs(speed) >= 0.4f * Speed && Vector2.Dot(input.Move, along) > 0.3f && Vector2.Dot(input.Move, input.WallNormal) < 0.3f;
        }

        private Vector3 StartWallRun(Vector2 normal, Vector2 along, float dt)
        {
            // Speed towards the wall turns into speed along it.
            float speed = Math.Max(Vector2.Dot(new Vector2(Velocity.X, Velocity.Z), along), new Vector2(Velocity.X, Velocity.Z).Length() * 0.9f);
            float up = Math.Clamp(WallRise + Velocity.Y * 0.2f, WallRise, WallMostRise);
            Refresh();
            _wallNormal = _lastWall = normal;
            _wallAlong = _facing = along;
            _coyote = _buffer = _wallCoyote = _noSteer = _loose = _fell = 0;
            _rising = _wasGrounded = false;
            Enter(RunnerState.WallRunning);
            Velocity = new Vector3(along.X * speed, up, along.Y * speed);
            return AlongWall(dt);
        }

        private Vector3 AlongWall(float dt)
        {
            float speed = Vector2.Dot(new Vector2(Velocity.X, Velocity.Z), _wallAlong), goal = Speed * RunnerMotor.WallRunSpeed;
            speed = speed < goal ? Math.Min(goal, speed + WallPush * dt) : Math.Max(goal, speed - WallFade * dt);
            float up = Velocity.Y, now = up - (_stateTime < WallEasy ? WallEasyGravity : WallTired) * GravityFactor * dt;
            Velocity = new Vector3(_wallAlong.X * speed, now, _wallAlong.Y * speed);
            return new Vector3(Velocity.X, (up + now) / 2, Velocity.Z) * dt;
        }

        /// <summary>False when the run is over and this tick should carry on as normal movement.</summary>
        private bool WallRun(RunnerInput input, bool grounded, float dt, out Vector3 moved)
        {
            moved = Vector3.Zero;
            _loose = Vector2.Dot(input.Move, _wallAlong) < 0.1f ? _loose + dt : 0;
            if (!grounded && _buffer > 0)
            {
                moved = WallJump(input, dt);
                return true;
            }
            bool pulledOff = Vector2.Dot(input.Move, _wallNormal) > 0.6f && _loose > 0;
            if (grounded || !input.WallInReach || _stateTime >= RunnerMotor.WallRunTime || _loose > WallStick || pulledOff)
            {
                _wallCoyote = RunnerMotor.WallCoyoteTime;
                Enter(RunnerState.Normal);
                return false;
            }
            moved = AlongWall(dt);
            return true;
        }

        private Vector3 WallJump(RunnerInput input, float dt)
        {
            float speed = Math.Max(Speed * RunnerMotor.WallRunSpeed, Vector2.Dot(new Vector2(Velocity.X, Velocity.Z), _wallAlong));
            var flat = _wallAlong * speed + _wallNormal * RunnerMotor.WallJumpPush;
            float up = Stats.JumpVelocity * RunnerMotor.WallJumpUp;
            _buffer = _coyote = _wallCoyote = _fell = 0;
            _rising = _wasGrounded = false; // always the full height
            _noSteer = RunnerMotor.WallJumpNoSteer;
            _kicked = true;
            _facing = Vector2.Normalize(flat);
            Enter(RunnerState.Normal);
            Velocity = new Vector3(flat.X, Fall(up, input.JumpHeld, dt), flat.Y);
            return new Vector3(flat.X, (up + Velocity.Y) / 2, flat.Y) * dt;
        }

        // ---------- The grappling hook ----------

        /// <summary>Call when the runner fires the hook and GrappleRules.FindLedge found something.</summary>
        public void StartGrapple()
        {
            if (State != RunnerState.Normal) LetGo();
            _coyote = _buffer = _wallCoyote = _noSteer = 0;
            _rising = _wasGrounded = false;
            Refresh();
            Enter(RunnerState.Grappling);
        }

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
            _buffer = 0;
            Velocity = new Vector3(_facing.X * Speed, GrappleRules.Hop, _facing.Y * Speed);
            Enter(RunnerState.Normal);
            return there ? input.ToLedge : Velocity * dt;
        }

        // ---------- Being knocked about ----------

        /// <summary>Pushed while still on their feet, with no steering for a moment.</summary>
        public void Knockback(Vector3 velocity, float stun = RunnerMotor.KnockbackStun)
        {
            if (State != RunnerState.Normal) LetGo();
            _dash = 0;
            Velocity = velocity;
            _stun = stun;
            _coyote = _buffer = _wallCoyote = _noSteer = _fell = 0;
            _rising = _wasGrounded = false;
        }

        /// <summary>Off their feet for this long, or as long as they had left if that's more.</summary>
        public void GoLimp(Vector3 velocity, float time)
        {
            Knockback(velocity, 0);
            LimpLeft = Math.Max(LimpLeft, time);
        }

        private Vector3 Tumble(bool grounded, float dt)
        {
            var v = Velocity;
            float up = v.Y;
            if (grounded)
            {
                up = v.Y = 0;
                var flat = Towards(new Vector2(v.X, v.Z), Vector2.Zero, LimpRules.Drag * Traction * dt);
                v = new Vector3(flat.X, 0, flat.Y);
            }
            else v.Y = Math.Max(-RunnerMotor.MaxFallSpeed, up - CharacterStats.Gravity * GravityFactor * dt);
            Velocity = v;
            // They lie there until it's over, but nobody gets up in mid-air.
            LimpLeft -= dt;
            if (LimpLeft <= 0 && !grounded && (_falling += dt) < LimpRules.MostFalling) LimpLeft = dt;
            if (LimpLeft > 0) return new Vector3(v.X, (up + v.Y) / 2, v.Z) * dt;
            LimpLeft = _buffer = 0;
            Stagger = 1;
            _falling = 0;
            _wasGrounded = grounded;
            return v * dt;
        }

        /// <summary>Gets up sooner.</summary>
        public void Recover(float time) => LimpLeft = Math.Max(LimpLeft - time, 0.001f);

        /// <summary>When a collision or something else changes it.</summary>
        public void SetVelocity(Vector3 velocity) => Velocity = velocity;

        /// <summary>For someone another computer moves: only what shows.</summary>
        public void Pose(RunnerState state, Vector3 velocity, Vector2 facing, bool slides, bool crouches, Vector2 wall)
        {
            if (state != State) Enter(state);
            Velocity = velocity;
            _facing = facing;
            _wallNormal = wall;
            IsSliding = slides;
            IsCrouching = crouches;
        }

        /// <summary>Clears everything carried over from before a respawn.</summary>
        public void Reset()
        {
            Velocity = Vector3.Zero;
            _coyote = _buffer = _stun = _regrab = _wallCoyote = _noSteer = _loose = _settle = _fell = 0;
            _dash = 0;
            LimpLeft = Stagger = _falling = _recharge = _slid = _vaultSpeed = _dropped = 0;
            _landed = 1;
            Hops = 0;
            _carried = default;
            _airJumpsLeft = 0;
            _rising = _diveUsed = _wasGrounded = _bounced = _airJumped = IsGliding = IsSliding = IsCrouching = _slideSpent = _kicked = WantsSlide = false;
            _lastWall = Vector2.Zero;
            Enter(RunnerState.Normal);
        }

        private void Enter(RunnerState state)
        {
            State = state;
            _stateTime = 0;
        }
    }
}
