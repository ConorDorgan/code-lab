using System;
using FootRace.Core;
using Flat = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;

namespace FootRace
{
    /// <summary>What a runner wants to do this tick.</summary>
    public struct Orders
    {
        public Flat Move;
        public bool Jump, JumpHeld, Dive, Shove;
    }

    /// <summary>
    /// Someone running the course: collisions, ledges, walls, hazards, health and checkpoints, around the rules in RunnerMotor.
    /// A port of editor/runner.js that gives the same result tick for tick. It has no Unity in it.
    /// </summary>
    public sealed class RunnerBody
    {
        private const double Tick = CourseRun.Tick;
        private const double Radius = 0.3, Height = 1.5;
        private const double StepUp = 0.3, StepUpInAir = 0.05; // in the air there's no stepping up: a bit too low means the ledge
        private const double EdgeGrace = 0.1;                  // still standing this far past an edge
        private const double FallDepth = 10;                   // this far below everything nearby counts as fallen
        private const double PlaytestRespawn = 0.32;           // quicker than the game's 2.5 seconds
        private const double HammerGap = 1;                    // seconds between hits
        private const double ShoveTime = 0.35;

        public readonly RunnerMotor Motor;
        public readonly Health Health;

        public double X { get; private set; }
        public double Y { get; private set; }
        public double Z { get; private set; }
        public Block Standing { get; private set; }
        public Block Checkpoint { get; private set; }
        public bool Done { get; private set; }
        public bool IsDown => _down > 0;
        public bool IsShoving => _shoveBack > Motor.Stats.ShoveCooldown - ShoveTime;
        /// <summary>Goes up by one at each respawn, so nothing gets smoothed across the jump.</summary>
        public int Respawns { get; private set; }

        private readonly CourseRun _course;
        private Block _held;
        private double _down, _safe, _shoveBack;

        public RunnerBody(CourseRun course, CharacterStats stats)
        {
            _course = course;
            Motor = new RunnerMotor(stats);
            Health = new Health(stats);
            Respawn(course.Blocks[0]);
        }

        public Vector3 Position => new Vector3((float)X, (float)Y, (float)Z);

        public void Step(Orders orders)
        {
            _shoveBack = Math.Max(0, _shoveBack - Tick);
            if (IsDown)
            {
                _down -= Tick;
                if (_down <= 0) Respawn(Checkpoint);
                return;
            }
            if (Done) orders = default;
            Health.Tick((float)Tick);
            Motor.SpeedFactor = Health.SpeedFactor;
            if (orders.Shove && _shoveBack <= 0 && Motor.CanAct) _shoveBack = Motor.Stats.ShoveCooldown;

            var carrier = Standing ?? _held;
            if (carrier != null)
            {
                X += carrier.Moved;
                if (carrier.IsGone) Standing = null;
            }
            if (_held != null && _held.IsGone) LetGo();

            bool grounded = Standing != null;
            var input = new RunnerInput { Move = orders.Move, JumpPressed = orders.Jump, JumpHeld = orders.JumpHeld, DivePressed = orders.Dive, Grounded = grounded };
            Block ledge = null;
            if (!grounded)
            {
                ledge = FindLedge(ref input);
                FindWall(ref input);
            }
            var before = Motor.State;
            var moved = Motor.Step(input, (float)Tick);
            if (Motor.State != before)
            {
                if (Motor.State == RunnerState.Hanging) { _held = ledge; Standing = null; }
                if (Motor.State == RunnerState.Normal) _held = null;
            }

            if (Motor.State == RunnerState.Hanging || Motor.State == RunnerState.Climbing) Climb(moved);
            else Collide(moved);
            MeetHazards();
            if (Y < Floor() && !IsDown) GoDown();
        }

        /// <summary>Takes health, and pushes the runner if there's a knockback. No health left means back to the checkpoint.</summary>
        public void Hurt(float amount, Vector3 knockback)
        {
            if (Done || IsDown) return;
            Motor.Knockback(knockback);
            Standing = _held = null;
            if (Health.Hurt(amount)) GoDown();
        }

        private void GoDown() => _down = Motor.Stats.RespawnTime * PlaytestRespawn;

        private void Respawn(Block at)
        {
            Checkpoint = Standing = at;
            X = at.X;
            Y = at.Y;
            Z = at.Z;
            _held = null;
            _down = 0;
            Motor.Reset();
            Health.Reset();
            Respawns++;
        }

        /// <summary>What it was hanging from crumbled away.</summary>
        private void LetGo()
        {
            Motor.Knockback(Motor.Velocity, 0);
            _held = null;
        }

        /// <summary>How far down counts as fallen: a bit below the lowest thing nearby, since courses can drop a long way.</summary>
        private double Floor()
        {
            double lowest = Checkpoint.Y;
            foreach (var b in _course.Blocks)
                if (Math.Abs(b.Z - Z) < b.Length / 2 + 30) lowest = Math.Min(lowest, b.Y);
            return lowest - FallDepth;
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
                if (Motor.Velocity.Y <= 0 && from >= b.Y - Math.Max(snap, 0.05) && Y <= b.Y + snap && (floor == null || b.Y > floor.Y)) floor = b;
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
        }

        /// <summary>Out through the nearest side, which is short even when clipping the edge of a big island.</summary>
        private void PushOut(double step)
        {
            foreach (var b in _course.Blocks)
            {
                if (b.IsGone || b.Y - Y <= step || Y + Height <= b.Bottom || !Over(b, Radius)) continue;
                double deepX = b.Width / 2 + Radius - Math.Abs(X - b.X), deepZ = b.Length / 2 + Radius - Math.Abs(Z - b.Z);
                var v = Motor.Velocity;
                if (deepX < deepZ)
                {
                    X += (X < b.X ? -1 : 1) * (deepX + 0.0001);
                    v.X = 0;
                }
                else
                {
                    Z += (Z < b.Z ? -1 : 1) * (deepZ + 0.0001);
                    v.Z = 0;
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
            foreach (var b in _course.Blocks)
            {
                if (b.Kind != PlatformKind.Wall) continue;
                bool alongZ = b.Length >= b.Width;
                if (alongZ ? Math.Abs(Z - b.Z) > b.Length / 2 : Math.Abs(X - b.X) > b.Width / 2) continue;
                double across = alongZ ? X - b.X : Z - b.Z, distance = Math.Abs(across) - (alongZ ? b.Width : b.Length) / 2;
                if (distance < 0 || !WallRules.CanRun((float)distance, (float)(b.Y - Y), (float)(Y - b.Bottom))) continue;
                input.WallInReach = true;
                input.WallNormal = alongZ ? new Flat(Math.Sign(across), 0) : new Flat(0, Math.Sign(across));
                return;
            }
        }

        private void MeetHazards()
        {
            _safe = Math.Max(0, _safe - Tick);
            foreach (var b in _course.Blocks)
            {
                if (b.Kind == PlatformKind.Fan && Over(b, 0) && Y >= b.Y - 0.1 && Y < b.Y + Hazards.FanHeight * Hazards.FanScale(b.Plan.Length)
                    && Motor.State != RunnerState.Hanging) X += Hazards.FanSpeed * Tick;
                if (b.Kind != PlatformKind.Hammer || _safe > 0) continue;
                var head = Hazards.HammerHead(_course.Time, b.Phase, b.Plan.Width);
                double x = X - b.X - head.X, y = Y + Height / 2 - b.Y - head.Y, z = Z - b.Z, reach = Hazards.HammerRadius * Hazards.HammerScale(b.Plan.Width) + Radius;
                if (x * x + y * y + z * z >= reach * reach) continue;
                Hurt(Hazards.HammerDamage, Hazards.HammerKnockback(_course.Time, b.Phase, b.Plan.Width));
                _safe = HammerGap;
            }
        }
    }
}
