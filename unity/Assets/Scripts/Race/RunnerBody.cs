using System;
using System.Linq;
using FootRace.Core;
using Flat = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;

namespace FootRace
{
    /// <summary>What a runner wants to do this tick.</summary>
    public struct Orders
    {
        public Flat Move;
        public bool Jump, JumpHeld, Dive, Shove, Use, Switch, Hook, Lasso;
        public bool Aim, Slide, UseHeld; // held down
    }

    /// <summary>
    /// Someone running the course: collisions, ledges, walls, hazards, health and checkpoints, around how they move, which is in Mover.
    /// It has no Unity in it.
    /// </summary>
    public sealed class RunnerBody : Racer
    {
        private const double Tick = CourseRun.Tick;
        private const double Radius = 0.3, Height = 1.5;
        public const float LowHeight = 0.8f;                 // sliding, crouching or on their belly, beams and arms pass over them
        private const double StepUp = 0.3, StepUpInAir = 0.05; // in the air there's no stepping up: a bit too low means the ledge
        private const double EdgeGrace = 0.1;                  // still standing this far past an edge
        private const double PlaytestRespawn = 0.32;           // quicker than the game's 2.5 seconds
        private const double HammerGap = 1;                    // seconds between hits
        private const double SwingLands = 0.12;                // seconds from the button to the chicken landing
        private const float HardLanding = -4;                 // slower than this and knocked-over runners don't bounce
        private const float LoudLanding = -8.5f;              // short hops and small steps stay silent
        private const float JumpKick = 2;                     // suddenly going up this much faster is a jump

        public readonly Mover Motor;
        public readonly Health Health;

        public double X { get; private set; }
        public double Y { get; private set; }
        public double Z { get; private set; }
        public Block Standing { get; private set; }
        public Block Checkpoint { get; private set; }
        public bool Done { get; private set; }
        public bool IsDown => _down > 0;
        /// <summary>There's nothing to wait for but the last swing landing.</summary>
        public bool CanShove => _swing <= 0 && CanSwing;
        /// <summary>How many times they've swung the rubber chicken, which is how runners shove.</summary>
        public int Swings { get; private set; }
        private bool CanSwing => !Gone && Effects.Frozen <= 0 && Motor.CanAct;
        private double _swing; // until it lands
        private double _swungAt = double.NegativeInfinity;
        /// <summary>The chicken is out, so those hands are busy.</summary>
        public bool IsSwinging => _course.Time - _swungAt < 0.35;

        public void Swing()
        {
            Swings++;
            _swing = SwingLands;
            _swungAt = _course.Time;
        }

        /// <summary>Call every tick. True in the one when the swing lands, unless something stopped it.</summary>
        public bool Lands()
        {
            if (_swing <= 0) return false;
            if (!CanSwing) { _swing = 0; return false; }
            return (_swing -= Tick) <= 1e-9;
        }
        public override bool Gone => Done || IsDown;
        public override Vector3 Velocity => Motor.Velocity;
        public override bool IsLimp => Motor.IsLimp;
        public override bool IsGliding => Motor.IsGliding && !Gone;
        /// <summary>It goes where the platform goes.</summary>
        public override Vector3? HookedTo => _hooked == null ? (Vector3?)null : _hookAt + new Vector3((float)(_hooked.X - _hookWas.X), (float)(_hooked.Y - _hookWas.Y), 0);
        public bool HasHook => Motor.Stats.Has(Ability.GrapplingHook);
        /// <summary>Seconds until the grappling hook can be thrown again.</summary>
        public double HookBack { get; private set; }

        /// <summary>Seconds of magic mirror left.</summary>
        public float Mirror;
        public override bool HasMirror => Mirror > 0;

        // A rocket's path, and how far along it they are.
        private System.Collections.Generic.List<Vector3> _ride;
        private float _rideSpeed, _ridden;
        private int _rideAt;
        private const float RideStarts = 0.35f, RideEnds = 9, RideSafe = 1;
        public override bool IsRiding => _ride != null;

        /// <summary>How much aiming slows them, and the way they're aiming if they are.</summary>
        public float AimSpeed = 1;
        public Flat? Sight;
        public event Action Dropped;

        /// <summary>In an arena: where to come back, and facing which way, instead of at a checkpoint.</summary>
        public Func<(Vector3 At, float Yaw)> SpawnAt;
        /// <summary>Seconds they're out for.</summary>
        public double OutFor;
        /// <summary>They only come back when Restart is called: another computer decides when and where.</summary>
        public bool Waits;
        /// <summary>Running slower with less health.</summary>
        public bool HurtSlows = true;
        /// <summary>Seconds until they're back.</summary>
        public double BackIn => Math.Max(0, _down);

        /// <summary>Goes up by one at each respawn or swap, so nothing gets smoothed across the jump.</summary>
        public int Respawns { get; private set; }

        private readonly CourseRun _course;
        private Block _held;
        /// <summary>The nearest point on top of the ledge they grabbed last, where their hands go.</summary>
        public Vector3 LedgeAt { get; private set; }
        private readonly Show _show;
        private double _down, _safe, _steadyUntil, _wallTop;
        private float _limpFor;
        private Block _hooked;
        private Vector3 _hookAt;
        private (double X, double Y) _hookWas; // where that platform was then

        public RunnerBody(CourseRun course, CharacterStats stats, Show show, string id = "you") : base(id, stats)
        {
            _course = course;
            _show = show;
            Motor = new Mover(stats);
            Health = new Health(stats);
            OutFor = stats.RespawnTime * PlaytestRespawn;
            Respawn(course.Blocks[0]);
        }

        /// <summary>Turns them on the spot.</summary>
        public void Face(Flat way)
        {
            Motor.Facing = way;
            Tell();
        }

        /// <summary>Tells the rules in core where they are now.</summary>
        private void Tell()
        {
            Body.Position = new Vector3((float)X, (float)Y, (float)Z);
            Body.Facing = new Vector3(Motor.Facing.X, 0, Motor.Facing.Y);
            Body.Grounded = Standing != null;
        }

        // ---------- The grappling hook ----------

        /// <summary>What it would catch, thrown this way.</summary>
        public (Block On, Vector3 At)? FindHook(Flat way)
        {
            if (!HasHook || HookBack > 0 || _hooked != null || Gone || Effects.Frozen > 0 || Motor.IsStunned) return null;
            var here = _course.Blocks.Where(b => !b.IsGone).ToList();
            var plans = here.Select(b =>
            {
                var plan = b.Plan;
                (plan.Top.X, plan.Top.Y) = ((float)b.X, (float)b.Y); // some have moved
                return plan;
            }).ToList();
            return GrappleRules.FindLedge(Position, new Vector3(way.X, 0, way.Y), plans, _course.Clear) is var (index, at) ? (here[index], at) : ((Block, Vector3)?)null;
        }

        /// <summary>False if there's nothing to catch, or it isn't ready.</summary>
        public bool ThrowHook(Flat way)
        {
            if (!(FindHook(way) is var (block, at))) return false;
            (_hooked, _hookAt, _hookWas) = (block, at, (block.X, block.Y));
            HookBack = GrappleRules.Cooldown;
            Standing = _held = null;
            Motor.StartGrapple();
            _show.Sound("rope_pull");
            return true;
        }

        public void Step(Orders orders)
        {
            Move(orders);
            if (Motor.State != RunnerState.Grappling) _hooked = null;
            Tell();
        }

        /// <summary>Carries them along this path at so many metres a second. Nothing can touch them until just after they land.</summary>
        public void Ride(System.Collections.Generic.List<Vector3> path, float speed)
        {
            _ride = path;
            _rideSpeed = speed;
            _ridden = 0;
            _rideAt = 0;
            Standing = _held = _hooked = null;
            _swing = 0;
            Motor.Reset();
            _limpFor = 0;
        }

        private void RideOn()
        {
            Body.ImmuneUntil = Math.Max(Body.ImmuneUntil, _course.Time + RideSafe);
            _ridden += (float)Tick;
            float left = _rideSpeed * Math.Min(1, 0.3f + _ridden / RideStarts) * (float)Tick;
            var at = Position;
            while (_rideAt + 1 < _ride.Count)
            {
                var to = _ride[_rideAt + 1] - at;
                float long_ = to.Length();
                if (long_ > left) { at += to * (left / long_); break; }
                left -= long_;
                at = _ride[++_rideAt];
            }
            var moved = at - Position;
            (X, Y, Z) = (at.X, at.Y, at.Z);
            var way = new Flat(moved.X, moved.Z);
            way = way.LengthSquared() > 1e-8f ? Flat.Normalize(way) : Flat.UnitY;
            foreach (var b in _course.Blocks)
                if (b.Plan.IsCheckpoint && !b.Finish && b.Z - b.Length / 2 <= Z && b.Z > Checkpoint.Z) { Checkpoint = b; _show.Sound("checkpoint"); }
            if (_rideAt + 1 < _ride.Count)
            {
                Motor.Pose(RunnerState.Diving, moved / (float)Tick, way, false, false, Flat.Zero);
                return;
            }
            _ride = null;
            Motor.Reset();
            Motor.Facing = way;
            Motor.SetVelocity(new Vector3(way.X * RideEnds, 0, way.Y * RideEnds));
        }

        private void Move(Orders orders)
        {
            HookBack = Math.Max(0, HookBack - Tick);
            if (IsRiding)
            {
                RideOn();
                return;
            }
            if (IsDown)
            {
                if (!CountDown())
                {
                    if (SpawnAt != null && Motor.IsLimp && !_course.Lava.Takes(Y, Z)) Collide(Motor.Step(new RunnerInput { Grounded = Standing != null }, (float)Tick));
                    return;
                }
                Respawn(Checkpoint);
                _show.Sound("respawn");
                return;
            }
            if (Done) orders = default;
            Health.Tick((float)Tick);
            Motor.SpeedFactor = (HurtSlows ? Health.SpeedFactor : 1) * Effects.SpeedFactor * AimSpeed;
            if (Effects.Frozen > 0)
            {
                Ride(Standing ?? _held);
                if (Standing != null && Standing.IsGone) Standing = null;
                MeetHazards();
                return;
            }
            if (Effects.Floating > 0) Motor.SetVelocity(new Vector3(Motor.Velocity.X, PickupRules.Lift(Motor.Velocity.Y, (float)Tick), Motor.Velocity.Z));

            var carrier = Standing ?? _held;
            if (carrier != null)
            {
                Ride(carrier);
                if (carrier.IsGone) Standing = null;
            }
            if (_held != null && _held.IsGone) LetGo();

            if (Standing != null && !Standing.Isnt(TrapKind.Bounce))
            {
                // Springy: there's no standing on it.
                if (Motor.IsLimp) Motor.SetVelocity(new Vector3(Motor.Velocity.X, Standing.Is.A * 0.7f, Motor.Velocity.Z));
                else Motor.Spring(Standing.Is.A);
                _show.Sound("boing");
                _show.Sprang(Standing);
                Standing = null;
            }
            Motor.Traction = Standing != null && !Standing.Isnt(TrapKind.Ice) ? Traps.IceGrip : 1;
            bool grounded = Standing != null;
            var input = new RunnerInput { Move = orders.Move, JumpPressed = orders.Jump, JumpHeld = orders.JumpHeld, DivePressed = orders.Dive, Grounded = grounded };
            Block ledge = null;
            if (!grounded)
            {
                ledge = FindLedge(ref input);
                FindWall(ref input);
            }
            if (HookedTo is Vector3 to) input.ToLedge = to - Position;
            var before = Motor.State;
            float rising = Motor.Velocity.Y;
            bool limp = Motor.IsLimp, slid = Motor.IsSliding;
            Motor.WantsSlide = orders.Slide;
            if (limp)
            {
                _limpFor += (float)Tick;
                if (orders.Jump && grounded && _limpFor > LimpRules.StruggleAfter) Motor.Recover(LimpRules.Struggle);
            }
            var moved = Motor.Step(input, (float)Tick, new Vector3((float)((Standing?.Moved ?? 0) / Tick), 0, 0) + (Standing?.Carries ?? Vector3.Zero));
            bool airJump = Motor.TakeAirJump();
            if (Motor.State == RunnerState.WallRunning && moved.Y > 0 && Y + moved.Y > _wallTop)
            {
                // Along the top edge, rather than up and off it.
                moved.Y = (float)Math.Max(0, _wallTop - Y);
                Motor.SetVelocity(new Vector3(Motor.Velocity.X, 0, Motor.Velocity.Z));
            }
            if (limp && !Motor.IsLimp)
            {
                _limpFor = 0;
                _steadyUntil = _course.Time + LimpRules.SteadyTime;
            }
            if (!Motor.IsLimp && Sight is Flat sight && Motor.State == RunnerState.Normal) Motor.Facing = sight;
            if (Motor.State == RunnerState.Normal && before != RunnerState.Climbing && Motor.Velocity.Y > Math.Max(0, rising) + JumpKick && before != RunnerState.Grappling) _show.Sound(airJump ? "air_jump" : "jump");
            if (Motor.IsSliding && !slid) _show.Sound("belly_slide", 0.6f);
            if (Motor.State != before)
            {
                if (ledge != null && before != RunnerState.Hanging && (Motor.State == RunnerState.Hanging || Motor.State == RunnerState.Climbing))
                    LedgeAt = new Vector3((float)Math.Clamp(X, ledge.X - ledge.Width / 2, ledge.X + ledge.Width / 2), (float)ledge.Y,
                        (float)Math.Clamp(Z, ledge.Z - ledge.Length / 2, ledge.Z + ledge.Length / 2));
                if (Motor.State == RunnerState.Hanging) { _held = ledge; Standing = null; _show.Sound("ledge_grab"); }
                if (Motor.State == RunnerState.Diving && before == RunnerState.Normal) _show.Sound("dive");
                if (Motor.State == RunnerState.Sliding) _show.Sound("belly_slide");
                if (Motor.State == RunnerState.Normal) _held = null;
            }

            if (Motor.State == RunnerState.Hanging || Motor.State == RunnerState.Climbing) Climb(moved);
            else
            {
                Collide(moved);
                if (!grounded && Standing != null && rising < HardLanding && Motor.IsLimp)
                {
                    float impact = Math.Clamp((-rising - 6f) / 18f, 0.3f, 1f);
                    if (rising < LoudLanding) _show.Sound("land", impact);
                    Motor.SetVelocity(LimpRules.OffGround(Motor.Velocity));
                    if (Motor.Velocity.Y > 0) Standing = null;
                }
                else if (!grounded && Standing != null && rising < HardLanding && Motor.State == RunnerState.Normal)
                {
                    float impact = Math.Clamp((-rising - 6f) / 18f, 0.25f, 1f);
                    if (rising < LoudLanding) _show.Sound("land", impact);
                    _show.Landed(-rising);
                }
            }
            MeetHazards();
            double wide = _course.Lava.HalfWidth, far = _course.Lava.HalfLength;
            if (Math.Abs(X) > wide)
            {
                X = Math.Clamp(X, -wide, wide); // the wall of the cave
                Motor.SetVelocity(new Vector3(0, Motor.Velocity.Y, Motor.Velocity.Z));
            }
            if (Math.Abs(Z) > far)
            {
                Z = Math.Clamp(Z, -far, far);
                Motor.SetVelocity(new Vector3(Motor.Velocity.X, Motor.Velocity.Y, 0));
            }
            if (!IsDown && _course.Lava.Takes(Y, Z))
            {
                _show.Burned(new Vector3((float)X, (float)_course.Lava.Height(Z), (float)Z));
                GoDown();
            }
        }

        /// <summary>Wherever it goes they go, and a belt moves them along it. Near its edge that's how people fall off.</summary>
        private void Ride(Block on)
        {
            if (on == null) return;
            X += on.Moved;
            Y += on.Rose;
            if (on != Standing) return;
            var belt = on.Carries;
            X += belt.X * Tick;
            Z += belt.Z * Tick;
        }

        /// <summary>Takes health, and pushes the runner if there's a knockback. No health left means back to the checkpoint.</summary>
        public void Hurt(float amount, Vector3 knockback)
        {
            if (Gone || IsRiding || !Effects.TakeHit()) return;
            Take(new ShoveHit { Damage = amount, Knockback = knockback });
        }

        public override void Take(ShoveHit hit)
        {
            if (Gone) return;
            Hits++;
            if (hit.Knockback != Vector3.Zero)
            {
                Knock(hit);
                Standing = _held = null;
            }
            if (hit.Damage <= 0) return;
            bool gone = Health.Hurt(hit.Damage);
            _show.Hurt(hit.Damage, gone);
            if (gone) GoDown();
        }

        /// <summary>
        /// A hit in an arena: it shoves without taking control away or knocking them over, until the last one. True if this was that.
        /// lift is for pushes that should throw them, like a rocket's.
        /// </summary>
        public bool Strike(float damage, Vector3 push, bool lift)
        {
            if (Gone) return false;
            Hits++;
            bool gone = damage > 0 && Health.Hurt(damage);
            if (gone)
            {
                Motor.GoLimp(Motor.Velocity + push + Vector3.UnitY * 3, (float)OutFor + 1);
                Standing = _held = null;
            }
            else if (lift)
            {
                Motor.Knockback(Motor.Velocity + push, 0);
                _held = null;
                if (Motor.Velocity.Y > 0) Standing = null;
            }
            else if (push != Vector3.Zero && (Motor.State == RunnerState.Normal || Motor.State == RunnerState.Diving))
                Motor.SetVelocity(Motor.Velocity + new Vector3(push.X, Standing != null ? 0 : push.Y, push.Z));
            if (damage > 0) _show.Hurt(damage, gone);
            if (gone) GoDown();
            return gone;
        }

        /// <summary>For someone another computer moves: puts them where it says. Being out is still counted here.</summary>
        public void Pose(Vector3 at, Vector3 velocity, Flat facing, RunnerState state, bool grounded, bool slides, bool crouches, Flat wall)
        {
            (X, Y, Z) = (at.X, at.Y, at.Z);
            Standing = grounded && !IsDown ? _course.Under(at) : null;
            _held = null;
            Motor.Pose(state, velocity, facing, slides, crouches, wall);
            Tell();
        }

        /// <summary>A tick of being out. True once it's time to come back, which with Waits only Restart does.</summary>
        public bool CountDown()
        {
            _down -= Tick;
            if (_down > 0) return false;
            if (!Waits) return true;
            _down = 1e-6;
            return false;
        }

        /// <summary>Out, without being knocked over, as when they fall.</summary>
        public void PutOut()
        {
            if (Gone) return;
            Standing = _held = null;
            GoDown();
        }

        /// <summary>They had finished already, before they lost the connection.</summary>
        internal void EndHere() => Done = true;

        /// <summary>Straight to a new place with everything back, as at the start of a match.</summary>
        public void Restart() => Respawn(Checkpoint);

        /// <summary>A real knock takes them off their feet, but not again just after they've got up.</summary>
        private void Knock(ShoveHit hit)
        {
            var push = hit.Knockback;
            bool steady = !Motor.IsLimp && _course.Time < _steadyUntil;
            if (steady || (!Motor.IsLimp && push.Length() < LimpRules.LeastKnock)) Motor.Knockback(steady ? push * LimpRules.SteadyShare : push, Math.Min(RunnerMotor.KnockbackStun, hit.Stun ?? 1));
            else if (_limpFor < LimpRules.MostAtOnce) Motor.GoLimp(push, Math.Min(LimpRules.TimeFor(push, hit.Stun), LimpRules.MostAtOnce - _limpFor));
        }

        /// <summary>A rope drags them along the ground.</summary>
        public override void Pull(Vector3 velocity)
        {
            if (IsRiding) return;
            Motor.GoLimp(velocity, RunnerMotor.KnockbackStun);
            _held = null;
        }

        public override void Drop() => Dropped?.Invoke();

        public override void Place(Vector3 at, Vector3 velocity)
        {
            var facing = Motor.Facing;
            (X, Y, Z) = (at.X, at.Y, at.Z);
            _ride = null;
            Standing = _held = null;
            Motor.Reset();
            _limpFor = 0;
            Motor.SetVelocity(velocity);
            Motor.Facing = facing;
            // The last checkpoint behind the new place, or someone sent back could jump off and respawn ahead again.
            Checkpoint = _course.Blocks[0];
            foreach (var b in _course.Blocks)
                if (b.Plan.IsCheckpoint && !b.Finish && b.Z - b.Length / 2 <= Z && b.Z > Checkpoint.Z) Checkpoint = b;
            _safe = HammerGap;
            Respawns++;
            Tell();
        }

        private void GoDown()
        {
            _down = OutFor;
            _ride = null;
            _show.Sound("fall");
        }

        private void Respawn(Block at)
        {
            Checkpoint = Standing = at;
            X = at.X;
            Y = at.Y;
            Z = at.Z;
            _held = null;
            _down = 0;
            Motor.Reset();
            if (SpawnAt != null)
            {
                var (spot, yaw) = SpawnAt();
                (X, Y, Z) = (spot.X, spot.Y, spot.Z);
                Standing = null; // the first tick finds the ground
                Motor.Facing = new Flat((float)Math.Sin(yaw), (float)Math.Cos(yaw));
            }
            _limpFor = 0;
            _steadyUntil = 0;
            Health.Reset();
            Effects.Reset();
            Body.ImmuneUntil = 0;
            ShoveRules.OnRespawn(Body, _course.Time);
            Respawns++;
            Tell();
        }

        /// <summary>What it was hanging from crumbled away.</summary>
        private void LetGo()
        {
            Motor.Knockback(Motor.Velocity, 0);
            _held = null;
        }

        // ---------- Moving ----------

        private bool Over(Block b, double grow) => Math.Abs(X - b.X) <= b.Width / 2 + grow && Math.Abs(Z - b.Z) <= b.Length / 2 + grow;

        /// <summary>Hanging from a ledge or climbing it. Low ones would put their feet through the ground, and climbing would then take them too high.</summary>
        private void Climb(Vector3 moved)
        {
            double ground = double.NegativeInfinity;
            foreach (var b in _course.Blocks)
                if (!b.IsGone && b != _held && b.Y <= Y + 0.05 && Over(b, EdgeGrace)) ground = Math.Max(ground, b.Y);
            X += moved.X;
            Y = Math.Min(Math.Max(Y + moved.Y, ground), _held?.Y ?? double.PositiveInfinity);
            Z += moved.Z;
            Standing = null;
        }

        private void Collide(Vector3 moved)
        {
            double step = Standing != null ? StepUp : StepUpInAir;
            X += moved.X;
            PushOut(step);
            Z += moved.Z;
            PushOut(step);

            double from = Y, snap = Standing != null && Motor.Velocity.Y <= 0 ? StepUp : 0;
            Y += moved.Y;
            Block floor = null;
            foreach (var b in _course.Blocks)
            {
                if (b.IsGone || !Over(b, EdgeGrace)) continue;
                if (Motor.Velocity.Y <= 0 && from >= b.Y - Math.Max(snap, 0.05) - Math.Abs(b.Rose) && Y <= b.Y + snap && (floor == null || b.Y > floor.Y)) floor = b;
                if (Motor.Velocity.Y > 0 && from + Height <= b.Bottom && Y + Height > b.Bottom)
                {
                    Y = b.Bottom - Height;
                    Motor.SetVelocity(new Vector3(Motor.Velocity.X, 0, Motor.Velocity.Z));
                }
            }
            Standing = floor;
            if (floor == null) return;
            Y = floor.Y;
            if (!floor.Plan.IsCheckpoint || floor.Z <= Checkpoint.Z || Done) return;
            Checkpoint = floor;
            Done = floor.Finish;
            _show.Sound(Done ? "finish" : "checkpoint");
        }

        /// <summary>Out through the nearest side, which is short even when clipping the edge of a big island.</summary>
        private void PushOut(double step)
        {
            foreach (var b in _course.Blocks)
            {
                if (b.IsGone || b.Y - Y <= step || Y + Height <= b.Bottom || !Over(b, Radius)) continue;
                double deepX = b.Width / 2 + Radius - Math.Abs(X - b.X), deepZ = b.Length / 2 + Radius - Math.Abs(Z - b.Z);
                var v = Motor.Velocity;
                float back = Motor.IsLimp ? -LimpRules.WallBounce : 0;
                if (deepX < deepZ)
                {
                    X += (X < b.X ? -1 : 1) * (deepX + 0.0001);
                    v.X *= (X < b.X) == (v.X > 0) ? back : 1; // only if it was going in
                }
                else
                {
                    Z += (Z < b.Z ? -1 : 1) * (deepZ + 0.0001);
                    v.Z *= (Z < b.Z) == (v.Z > 0) ? back : 1;
                }
                Motor.SetVelocity(v);
            }
        }

        private Block FindLedge(ref RunnerInput input)
        {
            Block best = null;
            double nearest = double.MaxValue;
            var towards = input.Move != Flat.Zero ? input.Move : Motor.Facing;
            foreach (var b in _course.Blocks)
            {
                double height = b.Y - Y;
                if (b.IsGone || height < LedgeRules.MinHeight || height > LedgeRules.MaxHeight) continue;
                double x = Math.Max(b.X - b.Width / 2, Math.Min(b.X + b.Width / 2, X)) - X;
                double z = Math.Max(b.Z - b.Length / 2, Math.Min(b.Z + b.Length / 2, Z)) - Z;
                double distance = Math.Sqrt(x * x + z * z);
                if (distance < 0.01 || distance > nearest || !LedgeRules.CanGrab((float)height, (float)distance)) continue;
                x /= distance;
                z /= distance;
                if (towards.X * x + towards.Y * z < 0.3) continue;
                best = b;
                nearest = distance;
                input.LedgeInReach = true;
                input.LedgeHeight = (float)height;
                input.LedgeDirection = new Flat((float)x, (float)z);
            }
            return best;
        }

        private void FindWall(ref RunnerInput input)
        {
            _wallTop = double.PositiveInfinity;
            foreach (var b in _course.Blocks)
            {
                if (b.Kind != PlatformKind.Wall) continue;
                bool alongZ = b.Length >= b.Width;
                if (alongZ ? Math.Abs(Z - b.Z) > b.Length / 2 : Math.Abs(X - b.X) > b.Width / 2) continue;
                double across = alongZ ? X - b.X : Z - b.Z, distance = Math.Abs(across) - (alongZ ? b.Width : b.Length) / 2;
                if (distance < 0 || !WallRules.CanRun((float)distance, (float)(b.Y - Y), (float)(Y - b.Bottom))) continue;
                _wallTop = b.Y - WallRules.BelowTop;
                input.WallInReach = true;
                input.WallNormal = alongZ ? new Flat(Math.Sign(across), 0) : new Flat(0, Math.Sign(across));
                return;
            }
        }

        /// <summary>How tall they are to what swings and shines past.</summary>
        private float Tall => Motor.IsSliding || Motor.IsCrouching || Motor.IsLimp || Motor.State == RunnerState.Sliding || Motor.State == RunnerState.Diving ? LowHeight : (float)Height;

        private bool MeetTraps(Block b)
        {
            var from = new Vector3((float)(X - b.X), (float)(Y - b.Y), (float)(Z - b.Z));
            foreach (var t in b.Dangers)
            {
                if (!Traps.Touches(t, from, Tall, _course.Time, out var hit)) continue;
                Hurt(hit.Damage, hit.Knockback);
                _safe = HammerGap;
                _show.Sound(t.Kind == TrapKind.Flame || t.Kind == TrapKind.Geyser || t.Kind == TrapKind.Laser ? "trap_burn" : "shove_hit");
                return true;
            }
            return false;
        }

        private void MeetHazards()
        {
            _safe = Math.Max(0, _safe - Tick);
            foreach (var b in _course.Blocks)
            {
                if (b.Kind == PlatformKind.Fan && Effects.Frozen <= 0 && Over(b, 0) && Y >= b.Y - 0.1 && Y < b.Y + Hazards.FanHeight * Hazards.FanScale(b.Plan.Length)
                    && Motor.State != RunnerState.Hanging) X += Hazards.FanSpeed * Tick;
                if (_safe > 0) continue;
                if (b.Dangers.Count > 0 && MeetTraps(b)) continue;
                if (b.Kind != PlatformKind.Hammer) continue;
                var head = Hazards.HammerHead(_course.Time, b.Phase, b.Plan.Width);
                double x = X - b.X - head.X, y = Y + Height / 2 - b.Y - head.Y, z = Z - b.Z, reach = Hazards.HammerRadius * Hazards.HammerScale(b.Plan.Width) + Radius;
                if (x * x + y * y + z * z >= reach * reach) continue;
                Hurt(Hazards.HammerDamage, Hazards.HammerKnockback(_course.Time, b.Phase, b.Plan.Width));
                _safe = HammerGap;
                _show.Sound("shove_hit");
            }
        }
    }
}
