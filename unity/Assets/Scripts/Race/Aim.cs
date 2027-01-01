using System;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>Where the player is looking: turning, aiming down sights, the camera's place and the point under the crosshair. A port of editor/aim.js.</summary>
    public sealed class Aim
    {
        private const float Tick = (float)CourseRun.Tick, BlendTime = 0.16f; // seconds to raise or lower the sights
        private const float Away = 4.2f;           // zoomed-in arcade distance (was 7; browser is 10)
        private const float Right = 0.62f;         // over-the-shoulder offset so the crosshair stays clear
        private const float Above = 1.55f;         // shoulder-height orbit pivot
        private const float Lift = 0.08f;          // subtle clearance above the runner so the horizon reads clearly
        private const float LowestOrbit = -0.22f;  // lets you look up at high ledges while staying above the ground
        private const float CrouchDip = 0.3f;
        private const float SlideDip = 0.42f;      // lower while sliding
        private const float OverLava = 1.2f;       // the camera never goes in
        private const float LowestPitch = -0.6f, HighestPitch = 1.2f;
        private const float Far = 250, LingerTime = 0.5f, DrawnTime = 0.45f, Catch = 16;
        private const float ShoulderAway = 2.15f, ShoulderRight = 0.78f, ShoulderUp = 1.52f;

        private float _low;
        private bool _firstPerson;

        /// <summary>The head whose eyes the player sees through in first person.</summary>
        public readonly Head Head = new Head();
        /// <summary>Seeing through the runner's eyes, rather than from behind them. It keeps looking the same way when it changes.</summary>
        public bool FirstPerson
        {
            get => _firstPerson;
            set
            {
                _firstPerson = value;
                _turnYaw = _turnPitch = 0;
                Pitch = Limited(Pitch);
            }
        }

        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = 0.18f;
        /// <summary>How far up the sights are, 0 to 1.</summary>
        public float Blend { get; private set; }
        /// <summary>Are the sights up, or on their way?</summary>
        public bool Active { get; private set; }
        /// <summary>The weapon being aimed, or null.</summary>
        public WeaponDef Weapon { get; private set; }
        /// <summary>What the camera follows, a little behind the runner.</summary>
        public Vector3 Focus { get; private set; }

        /// <summary>Are they up enough for an accurate shot?</summary>
        public bool Steady => Active && Blend > 0.7f;
        /// <summary>Aiming slows them down. Just drawing a bow doesn't, though the camera comes in the same.</summary>
        public float Speed => Weapon == null ? 1 : Mix(1, Weapon.AimSpeed, _slow);
        public float Zoom => Weapon == null ? 1 : (float)Math.Pow(Weapon.Zoom, Smooth(Blend));
        public bool Scoped => Weapon != null && Weapon.Scope && Blend > 0.8f;
        /// <summary>Along the ground.</summary>
        public Vector3 Ahead => new Vector3((float)Math.Sin(Yaw), 0, (float)Math.Cos(Yaw));

        private readonly Race _race;
        private float _slow, _drew; // how much of the sights is the player's own doing, and time left since they drew something
        private float _linger, _turnYaw, _turnPitch;

        public Aim(Race race)
        {
            _race = race;
            Focus = race.You.Position;
        }

        public void Turn(float right, float down)
        {
            Yaw += right / Zoom;
            Pitch = Limited(Pitch + down / Zoom);
        }

        private float Limited(float pitch) => FirstPerson ? Math.Clamp(pitch, Lift - Eyes.MostPitch, Lift + Eyes.MostPitch) : Math.Clamp(pitch, LowestPitch, HighestPitch);

        /// <summary>The camera catches up with the runner. Call every frame, with cut after a respawn or swap.</summary>
        public void Follow(Vector3 runner, float dt, bool cut)
        {
            Focus = cut ? runner : Vector3.Lerp(Focus, runner, 1 - (float)Math.Exp(-dt * Catch));
            _low += ((_race.You.Motor.IsSliding ? SlideDip : _race.You.Motor.IsCrouching ? CrouchDip : 0) - _low) * (1 - (float)Math.Exp(-dt * 11));
            Head.Follow(_race.You, runner, Yaw, dt, cut);
        }

        public void Step(bool held)
        {
            var you = _race.You;
            var inHand = _race.Hands.Weapon;
            // Keep the sights up for a moment after the last shot, to see where it went.
            _linger = inHand != null ? LingerTime : Math.Max(0, _linger - Tick);
            // From behind, the runner's own back hides what they draw, so the camera comes round their shoulder until the shot has gone.
            _drew = FirstPerson ? 0 : _race.Hands.Drawn > 0 ? DrawnTime : Math.Max(0, _drew - Tick);
            bool asked = held;
            held |= _drew > 0;
            bool want = held && _linger > 0 && !you.Gone && you.Motor.State == RunnerState.Normal && !you.IsLimp && (inHand ?? Weapon) != null;
            if (want && inHand != null) Weapon = inHand;
            if (want != Active) Settle(want);
            Active = want;
            float before = Blend;
            Blend = Math.Clamp(before + (want ? 1 : -1) * Tick / BlendTime, 0, 1);
            _slow = Math.Min(Blend, Math.Clamp(_slow + (want && asked ? 1 : -1) * Tick / BlendTime, 0, 1));
            float moved = Math.Abs(Blend - before);
            Yaw += _turnYaw * moved;
            Pitch = Limited(Pitch + _turnPitch * moved);
            if (!want && Blend <= 0) Weapon = null;
        }

        /// <summary>The camera moves to one side when aiming, so turn it to keep the crosshair on the same thing.</summary>
        private void Settle(bool up)
        {
            _turnYaw = _turnPitch = 0;
            if (FirstPerson) return; // the eyes stay where they are
            var point = Point();
            float goal = up ? 1 : 0, left = Math.Abs(goal - Blend);
            if (left <= 0 || Race.Apart(point, _race.You.Position) < 5) return;
            float yaw = Yaw, pitch = Pitch;
            for (int i = 0; i < 4; i++)
            {
                var to = point - View(_race.You.Position, yaw, pitch, goal, Focus).Eye;
                yaw += (float)Math.IEEERemainder(Math.Atan2(to.X, to.Z) - yaw, 2 * Math.PI);
                pitch = Lift - (float)Math.Atan2(to.Y, Math.Sqrt(to.X * to.X + to.Z * to.Z));
            }
            if (Math.Abs(yaw - Yaw) >= 0.6f) return;
            _turnYaw = (yaw - Yaw) / left;
            _turnPitch = (pitch - Pitch) / left;
        }

        /// <summary>The camera's place and direction, with the runner drawn at `runner`.</summary>
        public (Vector3 Eye, Vector3 Way) View(Vector3 runner) => View(runner, Yaw, Pitch, Blend, Focus);

        private (Vector3 Eye, Vector3 Way) View(Vector3 runner, float yaw, float pitch, float blend, Vector3 focus)
        {
            if (FirstPerson) return (Eyes.At(_race.Run, runner, Head.Up), Eyes.Way(yaw, Lift - pitch));
            float k = Smooth(blend);
            var body = Vector3.Lerp(focus, runner, k);
            var way = Eyes.Way(yaw, Lift - pitch);
            var eye = Behind(_race.Run, body, yaw, pitch, _low);
            if (k <= 0) return (eye, way);
            var near = Weapon != null && Weapon.Scope ? body + Vector3.UnitY * Weapon.ShootHeight : Shoulder(_race.Run, body, yaw, way);
            return (Vector3.Lerp(eye, near, k), way);
        }

        /// <summary>The camera's usual place, in front of any wall behind the runner. pitch grows downwards, and low is how far a slide lowers it.</summary>
        internal static Vector3 Behind(CourseRun run, Vector3 body, float yaw, float pitch, float low)
        {
            float orbit = Math.Max(pitch, LowestOrbit);
            Vector3 ahead = new Vector3((float)Math.Sin(yaw), 0, (float)Math.Cos(yaw)), right = new Vector3(ahead.Z, 0, -ahead.X);
            Vector3 pivot = body + Vector3.UnitY * (Above - low);
            Vector3 back = right * Right - ahead * ((float)Math.Cos(orbit) * Away) + Vector3.UnitY * ((float)Math.Sin(orbit) * Away);
            back.Y = Math.Max(back.Y, 0.45f - Above);
            float clear = run.Cover(pivot, back).Share;
            var eye = pivot + back * (clear < 1f ? Math.Max(0, clear * 1.02f - 0.1f) : 1f);
            eye.Y = Math.Max(eye.Y, (float)run.Lava.Height(eye.Z) + OverLava);
            return eye;
        }

        /// <summary>And with the sights up, close over their shoulder.</summary>
        internal static Vector3 Shoulder(CourseRun run, Vector3 body, float yaw, Vector3 way)
        {
            var right = new Vector3((float)Math.Cos(yaw), 0, -(float)Math.Sin(yaw));
            Vector3 head = body + Vector3.UnitY * ShoulderUp, step = right * ShoulderRight - way * ShoulderAway;
            step.Y = Math.Max(step.Y, 0.4f - ShoulderUp);
            float clear = run.Cover(head, step).Share;
            return head + step * (clear < 1f ? Math.Max(0, clear * 1.02f - 0.12f) : 1f);
        }

        /// <summary>What's under the crosshair, looking past anything nearer the camera than the runner.</summary>
        public Vector3 Point()
        {
            var runner = _race.You.Position;
            bool jumped = Vector3.Distance(Focus, runner) > 4; // the camera is still catching up
            var (eye, way) = View(runner, Yaw, Pitch, Blend, jumped ? runner : Focus);
            Vector3 middle = runner + Vector3.UnitY * (WeaponRules.RunnerHeight / 2), start = eye + way * (FirstPerson ? 0 : Math.Max(0, Vector3.Dot(middle - eye, way))), step = way * Far;
            float share = _race.Run.Cover(start, step).Share;
            foreach (var r in _race.Seen())
            {
                float hit = WeaponRules.Touch(start, step, WeaponRules.Middle(r.Body), 0.55f);
                if (hit >= 0 && hit < share) share = hit;
            }
            Vector3 point = start + step * share, from = runner + Vector3.UnitY * (Weapon?.ShootHeight ?? WeaponRules.ShootHeight);
            return Vector3.Distance(point, from) < 1.5f ? from + step : point;
        }

        private static float Mix(float a, float b, float k) => a + (b - a) * k;
        private static float Smooth(float k) => k * k * (3 - 2 * k);
    }
}
