using System;
using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// How a runner's body gets from one thing to the next. The clips come from art/scripts/motion.py; this picks between them by how the runner moves, and
    /// adds what a clip can't know: moves flow into each other keeping their momentum, the hips turn the way they go while the chest keeps facing ahead,
    /// feet stay where they stand until they have to step, knees give on landing, and the body leans. Drawing only.
    /// </summary>
    [DefaultExecutionOrder(-50)] // after the animator, before anything that moves arms, or bodies that have gone limp
    public sealed class BodyMotion : MonoBehaviour
    {
        /// <summary>What the gait clips are made for: metres a second, and seconds for both steps. They match art/scripts/motion.py.</summary>
        public static readonly (string Clip, float Speed, float Time)[]
            Ahead = { ("Walk", 1.6f, 15 / 30f), ("Jog", 4, 17 / 30f), ("Run", 8, 18 / 30f), ("Sprint", 12.5f, 15 / 30f) },
            Behind = { ("WalkBack", 1.6f, 15 / 30f), ("RunBack", 7.5f, 12 / 30f) };
        public const string Pace = "RunSpeed", Speed = "Speed", Air = "Air";

        private const float CreepSpeed = 3.6f, WallSpeed = 8, SlowestPace = 0.35f, FastestPace = 1.35f, PaceEase = 14;
        private const float BackFrom = 105, BackUntil = 75, HipShare = 0.6f, MostHip = 52, TurnEase = 14, MostGlance = 38, GlanceEase = 9; // degrees
        private const float PushTip = 0.32f, BendTip = 0.32f, MostPush = 11, MostBend = 14, LeanSpring = 13, LeanDamp = 0.62f, PushEase = 24;
        private const float SkidFrom = 26, SkidUntil = 10, SkidSpeed = 3, SkidTime = 0.17f;
        private const float HardLanding = 4, Give = 0.3f, MostGive = 0.17f, GiveSpring = 19, GiveDamp = 0.6f, GiveNod = 90;
        private const float LandTime = 13 / 30f, StepTime = 0.17f, StepLift = 0.065f, StepFar = 0.09f, StepTurn = 26, TooFarRound = 70;
        private const float FidgetAfter = 7, Usual = 0.075f; // the last is seconds for half of a change of move to be over

        private static readonly (string Clip, float Time)[] Fidgets = { ("LookAbout", 84 / 30f), ("Stretch", 78 / 30f) };
        private static readonly string[] Names =
        {
            "Hips", "Spine", "Chest", "Head", "Shoulder.L", "UpperArm.L", "LowerArm.L", "Hand.L", "Shoulder.R", "UpperArm.R", "LowerArm.R", "Hand.R",
            "UpperLeg.L", "LowerLeg.L", "Foot.L", "Toe.L", "UpperLeg.R", "LowerLeg.R", "Foot.R", "Toe.R"
        };
        private const int Spine = 1, Chest = 2, Head = 3, FirstArm = 5, PerArm = 4, Legs = 12, Upper = 0, Lower = 1, Foot = 2, PerLeg = 4;
        private static readonly int PaceId = Animator.StringToHash(Pace), SpeedId = Animator.StringToHash(Speed), AirId = Animator.StringToHash(Air);

        private sealed class Planted
        {
            public Vector3 At, From;      // from the runner's feet
            public float Yaw, FromYaw, Rise, FromRise, Step = 1;
        }

        /// <summary>The clip that's playing, which can be a variation on what was asked for.</summary>
        public string State { get; private set; }
        public bool Grounded { get; private set; } = true;
        /// <summary>How many times a foot has come down as they went along, how many times they've landed, and how fast they were falling the last time.</summary>
        public int Steps { get; private set; }
        public int Landings { get; private set; }
        public float Fell { get; private set; }

        private Animator _animator;
        private Transform _root;
        private readonly Transform[] _bones = new Transform[Names.Length];
        private readonly Quaternion[] _raw = new Quaternion[Names.Length], _out = new Quaternion[Names.Length];
        private readonly Vector3[] _speed = new Vector3[Names.Length], _off = new Vector3[Names.Length], _offSpeed = new Vector3[Names.Length];
        private Vector3 _rawAt, _outAt, _wroteAt, _atSpeed, _offAt, _offAtSpeed;
        private bool _drawn, _changed, _nudge;
        private float _half = Usual, _changeHalf, _dt;

        private int _state;
        private float _in, _since, _pace, _way, _hips, _hipGoal, _glance, _glanceGoal, _fidget = FidgetAfter;
        private bool _strides, _righty;
        private int _foot = -1; // the one that came down last
        private float _wanders, _wandered, _seed;
        private Vector3 _was, _push;
        private float _fell, _rose, _lastUp;
        private Vector2 _lean, _leanSpeed;
        private float _give, _giveSpeed;
        private readonly Planted[] _feet = { new Planted(), new Planted() };
        private readonly Vector3[] _shown = new Vector3[2]; // where the ankles were last drawn, from the runner's feet
        private bool _standing;

        public static BodyMotion On(Animator animator)
        {
            if (animator.TryGetComponent(out BodyMotion made)) return made;
            made = animator.gameObject.AddComponent<BodyMotion>();
            made._animator = animator;
            made._seed = UnityEngine.Random.value * 90;
            made._root = animator.transform;
            var found = new Dictionary<string, Transform>();
            foreach (var t in animator.GetComponentsInChildren<Transform>(true)) found[t.name] = t;
            for (int i = 0; i < Names.Length; i++) made._bones[i] = found[Names[i]];
            animator.gameObject.AddComponent<Dangle>().Follow(made, found);
            return made;
        }

        /// <summary>The lean into starts, stops and bends, to turn the whole runner by.</summary>
        public Quaternion Tip => Quaternion.Euler(_lean.x, 0, _lean.y);

        /// <summary>They've been put somewhere else, so nothing carries over.</summary>
        public void Clear()
        {
            _was = _push = Vector3.zero;
            _lean = _leanSpeed = Vector2.zero;
            _give = _giveSpeed = _way = _hips = _hipGoal = _glance = _glanceGoal = _fell = 0;
            _state = 0;
            _drawn = _standing = false;
            Array.Clear(_off, 0, _off.Length);
            Array.Clear(_offSpeed, 0, _offSpeed.Length);
            _offAt = _offAtSpeed = _reel = _reelSpeed = Vector3.zero;
        }

        /// <summary>
        /// Call once a frame, when the runner has been moved and turned. clip is what they're doing, as Runner.PickAnimation has it, and facing is
        /// where they're turning to.
        /// </summary>
        public void Draw(string clip, Vector3 velocity, Vector3 facing, bool grounded, float dt)
        {
            _dt = dt *= _animator.speed;
            var flat = new Vector3(velocity.x, 0, velocity.z);
            float speed = flat.magnitude, up = velocity.y;
            if (dt > 0)
            {
                // Speed changes in ticks, not frames, so even it out.
                _push = Vector3.Lerp(_push, (flat - _was) / dt, 1 - Mathf.Exp(-PushEase * dt));
                _was = flat;
                _in += dt;
                _since += dt;
            }
            if (!grounded) _fell = Mathf.Max(0, -up);
            else if (!Grounded) Landed(clip);
            Grounded = grounded;
            Tread();

            var ahead = Flat(_root.forward);
            float way = speed > 0.3f ? Vector3.SignedAngle(ahead, flat, Vector3.up) : 0;
            Choose(clip, speed, up, way, dt);
            Lean(clip, ahead, dt);
            _glanceGoal = Mathf.Clamp(Vector3.SignedAngle(ahead, Flat(facing), Vector3.up) * 1.2f, -MostGlance, MostGlance);
        }

        /// <summary>Every gait has its left foot come down as the clip begins and the right one halfway. This goes by the clip, as bones don't move out of view.</summary>
        private void Tread()
        {
            bool goes = State == "Run" || State == "RunBack" || State == "CrouchWalk" || State != null && State.StartsWith("WallRun", StringComparison.Ordinal);
            int foot = goes ? Phase() < 0.5f ? 0 : 1 : -1;
            if (foot != _foot && foot >= 0 && _foot >= 0 && _was.sqrMagnitude > 0.5f) Steps++;
            _foot = foot;
        }

        // ---------- Which clip ----------

        private void Choose(string clip, float speed, float up, float way, float dt)
        {
            string want = clip;
            float from = 0, half = Usual;
            bool strides = false;
            float turn = way;
            switch (clip)
            {
                case "Run":
                    bool back = Mathf.Abs(way) > (State == "RunBack" ? BackUntil : BackFrom);
                    float slowing = speed > 0.1f ? -Vector3.Dot(_push, _was) / speed : 0;
                    bool skids = State == "Skid" ? slowing > SkidUntil || _in < SkidTime : State == "Run" && slowing > SkidFrom && speed > SkidSpeed && Mathf.Abs(way) < 60;
                    want = skids ? "Skid" : back ? "RunBack" : "Run";
                    strides = !skids;
                    from = State == "Run" || State == "RunBack" || State == "CrouchWalk" ? Phase() : IsAir(State) ? (_righty ? 0.5f : 0) : 0.8f;
                    if (back) turn = way - Mathf.Sign(way) * 180;
                    break;
                case "CrouchWalk":
                    strides = true;
                    from = State == "Run" || State == "RunBack" ? Phase() : 0;
                    if (Mathf.Abs(way) > (_pace < 0 ? BackUntil : BackFrom)) { turn = way - Mathf.Sign(way) * 180; speed = -speed; }
                    break;
                case "Idle":
                    if (State == "Skid" && _in < SkidTime) want = "Skid";
                    else if (State == "Land" && _in < LandTime) want = "Land";
                    else if (IsAir(State) && _fell > HardLanding) (want, half) = ("Land", 0.035f);
                    else want = Fidget(dt);
                    break;
                case "Jump":
                    if (!IsJump(State) || up > _lastUp + 3) // or another, in the air
                    {
                        if (State == "Run" || State == "RunBack") { float at = Phase(); _righty = at < 0.25f || at > 0.75f; } // off whichever foot is down
                        else _righty = !_righty;
                        _rose = Mathf.Max(3, up);
                        half = 0.045f;
                        if (IsJump(State)) _state = 0;
                    }
                    want = _righty ? "JumpRight" : "Jump";
                    _animator.SetFloat(AirId, Mathf.Clamp01(1 - up / _rose));
                    break;
                case "Fall": half = 0.1f; break;
                case "Slide": half = 0.05f; break;
                case "BellySlide": half = 0.03f; break;
                case "Stumble": half = 0.04f; break;
                case "LedgeHang": half = 0.05f; break;
                case "LedgeClimb": half = 0.05f; break;
            }
            if (clip != "Idle") _fidget = Mathf.Max(_fidget, FidgetAfter);
            _lastUp = up;

            // The hips and feet go the way they're going, whichever way the chest faces.
            float goal = strides || clip == "Slide" ? turn : IsAir(clip) && speed > 1 ? Mathf.Clamp(turn, -90, 90) * 0.5f : 0;
            bool cut = want != State && (want == "RunBack" || State == "RunBack") || _strides != strides;
            _way = cut ? goal : Mathf.LerpAngle(_way, goal, 1 - Mathf.Exp(-TurnEase * dt));
            _strides = strides;
            _hipGoal = Mathf.Clamp(_way * (clip == "Slide" ? 0.9f : HipShare), -MostHip, MostHip);

            if (clip == "CrouchWalk") _animator.SetFloat(PaceId, _pace = Mathf.Clamp(speed / CreepSpeed, -FastestPace, FastestPace));
            else if (clip == "Run") _pace = Stride(want == "RunBack" ? Behind : Ahead, speed, State == "Run" || State == "RunBack" ? dt : 1);
            else if (clip.StartsWith("WallRun", StringComparison.Ordinal)) _animator.SetFloat(PaceId, Mathf.Clamp(speed / WallSpeed, 0.6f, FastestPace));

            Change(want, from, half);
        }

        /// <summary>Picks between walking and sprinting, and how fast to play it so the feet keep up with the ground.</summary>
        private float Stride((string Clip, float Speed, float Time)[] gaits, float speed, float dt)
        {
            float blend = Mathf.Lerp(Mathf.Abs(_pace), speed, 1 - Mathf.Exp(-PaceEase * dt));
            blend = Mathf.Clamp(blend, gaits[0].Speed, gaits[gaits.Length - 1].Speed);
            int i = 0;
            while (i < gaits.Length - 2 && blend > gaits[i + 1].Speed) i++;
            var (a, b) = (gaits[i], gaits[i + 1]);
            float k = (blend - a.Speed) / (b.Speed - a.Speed);
            float made = Mathf.Lerp(a.Speed * a.Time, b.Speed * b.Time, k) / Mathf.Lerp(a.Time, b.Time, k);
            _animator.SetFloat(SpeedId, blend);
            _animator.SetFloat(PaceId, Mathf.Clamp(speed / made, SlowestPace, FastestPace));
            return blend;
        }

        /// <summary>After standing about for a while with nothing in their hands, they look around or stretch.</summary>
        private string Fidget(float dt)
        {
            foreach (var (clip, time) in Fidgets)
                if (State == clip && _in < time - 0.1f) return clip;
            if (_animator.GetLayerWeight(HandsView.Arms) > 0.01f) _fidget = FidgetAfter;
            if ((_fidget -= dt) > 0) return "Idle";
            _fidget = FidgetAfter * UnityEngine.Random.Range(0.8f, 1.8f);
            return Fidgets[UnityEngine.Random.Range(0, Fidgets.Length)].Clip;
        }

        private void Change(string want, float from, float half)
        {
            int hash = Animator.StringToHash(want);
            // Someone else may have posed the animator since, to see how a gun fits.
            if (hash == _state && (_since < 0.05f || _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == hash)) return;
            if (!_animator.isActiveAndEnabled) return;
            if (State != want) _in = 0;
            _state = hash;
            _since = 0;
            State = want;
            _animator.Play(hash, 0, from);
            _changed = true;
            _changeHalf = half;
        }

        private float Phase() => Mathf.Repeat(_animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1);
        private static bool IsJump(string clip) => clip == "Jump" || clip == "JumpRight";
        private static bool IsAir(string clip) => clip == "Fall" || IsJump(clip);
        private static bool Stands(string clip) => clip == "Idle" || clip == "Land" || clip == "Crouch" || clip == "LookAbout" || clip == "Stretch";
        private static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        // ---------- Weight ----------

        private void Landed(string clip)
        {
            Landings++;
            Fell = _fell;
            if (clip == "Idle" && _fell > HardLanding) return; // that has a clip of its own
            _giveSpeed -= Mathf.Min(_fell, 16) * Give;
        }

        private void Lean(string clip, Vector3 ahead, float dt)
        {
            if (dt <= 0) return;
            bool leans = Grounded && (clip == "Run" || clip == "Idle" || clip == "CrouchWalk");
            float share = State == "Skid" ? 0.2f : 1;
            var goal = !leans ? Vector2.zero : new Vector2(Mathf.Clamp(Vector3.Dot(_push, ahead) * PushTip * share, -MostPush, MostPush),
                Mathf.Clamp(-Vector3.Dot(_push, Vector3.Cross(Vector3.up, ahead)) * BendTip, -MostBend, MostBend));
            for (float left = Mathf.Min(dt, 0.1f); left > 0; left -= 0.01f) // small steps, or a slow frame would shake it
            {
                float t = Mathf.Min(left, 0.01f);
                _leanSpeed += (LeanSpring * LeanSpring * (goal - _lean) - 2 * LeanDamp * LeanSpring * _leanSpeed) * t;
                _lean += _leanSpeed * t;
                _giveSpeed += (-GiveSpring * GiveSpring * _give - 2 * GiveDamp * GiveSpring * _giveSpeed) * t;
                _give = Mathf.Max(-MostGive, _give + _giveSpeed * t);
            }
        }

        // ---------- The pose ----------

        private void LateUpdate()
        {
            float dt = _dt;
            _dt = 0;
            if (_state == 0) return;
            var hips = _bones[0];
            // Out of view the animator leaves the bones as they were, which already has all of this in it.
            var at = hips.localPosition;
            bool fresh = !_drawn || at.x != _wroteAt.x || at.y != _wroteAt.y || at.z != _wroteAt.z;
            for (int i = 0; i < _bones.Length; i++)
                if (fresh) _raw[i] = _bones[i].localRotation;
                else _bones[i].localRotation = _raw[i];
            if (fresh) _rawAt = at;
            hips.localPosition = _rawAt;

            Turn(dt);
            Flow(dt);
            Stand(dt);
            for (int i = 0; i < _bones.Length; i++)
            {
                var now = _bones[i].localRotation;
                if (dt > 0) _speed[i] = _drawn ? ToVector(now * Quaternion.Inverse(_out[i])) / dt : Vector3.zero;
                _out[i] = now;
            }
            if (dt > 0) _atSpeed = _drawn ? (hips.localPosition - _outAt) / dt : Vector3.zero;
            _outAt = hips.localPosition;

            Sink();
            Glance(dt);
            Wander(dt);
            Reel(dt);
            for (int s = 0; s < 2; s++) _shown[s] = Bone(s, Foot).position - _root.position;
            // Never quite the same place twice, to be able to tell when the animator has moved them.
            _nudge = !_nudge;
            hips.localPosition += new Vector3(0, _nudge ? 2e-6f : -2e-6f, 0);
            _wroteAt = hips.localPosition;
            _drawn = true;
        }

        private Transform Bone(int side, int part) => _bones[Legs + side * PerLeg + part];

        /// <summary>Turns the hips and the stride the way they're going. The chest stays as the clip has it.</summary>
        private void Turn(float dt)
        {
            _hips = _strides ? _hipGoal : Mathf.Lerp(_hips, _hipGoal, 1 - Mathf.Exp(-TurnEase * dt));
            if (Mathf.Abs(_hips) < 0.05f && (!_strides || Mathf.Abs(_way) < 0.05f)) return;
            Vector3 up = _root.up, origin = _root.position, side = _root.right, ahead = _root.forward;
            Vector3 left = Bone(0, Foot).position - origin, right = Bone(1, Foot).position - origin;
            var turn = Quaternion.AngleAxis(_hips, up);
            Quaternion spine = _bones[Spine].rotation, chest = _bones[Chest].rotation;
            _bones[0].rotation = turn * _bones[0].rotation;
            _bones[Spine].rotation = Quaternion.Slerp(_bones[Spine].rotation, spine, 0.5f);
            _bones[Chest].rotation = chest;
            if (!_strides) return;
            var way = Quaternion.AngleAxis(_way, up) * ahead;
            Vector3 Moved(Vector3 p) => origin + turn * (side * Vector3.Dot(p, side)) + way * Vector3.Dot(p, ahead) + up * Vector3.Dot(p, up);
            Reach(0, Moved(left), Bone(0, Foot).rotation);
            Reach(1, Moved(right), Bone(1, Foot).rotation);
        }

        /// <summary>
        /// A change of clip is a jump from one pose to another. This remembers how far off the new one is and lets that die away, starting at
        /// the speed each bone was going, so a swinging arm swings on.
        /// </summary>
        private void Flow(float dt)
        {
            var hips = _bones[0];
            if (_changed && _drawn)
            {
                _half = _changeHalf;
                for (int i = 0; i < _bones.Length; i++)
                {
                    _off[i] = ToVector(_out[i] * Quaternion.Inverse(_bones[i].localRotation));
                    _offSpeed[i] = Vector3.ClampMagnitude(_speed[i] * 0.5f, 9);
                }
                _offAt = _outAt - hips.localPosition;
                _offAtSpeed = Vector3.ClampMagnitude(_atSpeed * 0.5f, 1.5f);
            }
            _changed = false;
            for (int i = 0; i < _bones.Length; i++)
            {
                Die(ref _off[i], ref _offSpeed[i], _half, dt);
                if (_off[i].sqrMagnitude > 1e-8f) _bones[i].localRotation = ToTurn(_off[i]) * _bones[i].localRotation;
            }
            Die(ref _offAt, ref _offAtSpeed, _half, dt);
            hips.localPosition += _offAt;
        }

        /// <summary>A spring that settles without swinging past.</summary>
        private static void Die(ref Vector3 x, ref Vector3 v, float half, float dt)
        {
            float y = 2 * 0.6931f / half, e = Mathf.Exp(-y * dt);
            var j = v + x * y;
            x = e * (x + j * dt);
            v = e * (v - j * (y * dt));
        }

        /// <summary>While they stand, their feet stay where they are as the body turns over them, and step when that gets too far.</summary>
        private void Stand(float dt)
        {
            bool stands = Grounded && Stands(State);
            if (!stands) { _standing = false; return; }
            float yaw = _root.eulerAngles.y;
            for (int s = 0; s < 2; s++)
            {
                var foot = _feet[s];
                var home = Bone(s, Foot).position - _root.position;
                if (!_standing)
                {
                    (foot.At, foot.Yaw, foot.Step) = (_drawn ? _shown[s] : home, yaw, 1);
                    foot.Rise = Mathf.Max(0, foot.At.y - home.y);
                }
            }
            _standing = true;
            float Far(int s) => Vector2.Distance(Plan(_feet[s].At), Plan(Bone(s, Foot).position - _root.position)) / StepFar;
            float Round(int s) => Mathf.Abs(Mathf.DeltaAngle(_feet[s].Yaw, yaw));
            for (int s = 0; s < 2; s++)
            {
                var foot = _feet[s];
                var other = _feet[1 - s];
                if (foot.Step < 1) continue;
                float mine = Mathf.Max(Far(s), Round(s) / StepTurn), its = other.Step < 1 ? 0 : Mathf.Max(Far(1 - s), Round(1 - s) / StepTurn);
                if (mine < 1 || mine < its || other.Step < 0.75f && Round(s) < TooFarRound && Far(s) < 3) continue;
                (foot.From, foot.FromYaw, foot.FromRise, foot.Step) = (foot.At, foot.Yaw, foot.Rise, 0);
            }
            for (int s = 0; s < 2; s++)
            {
                var foot = _feet[s];
                Vector3 now = Bone(s, Foot).position, home = now - _root.position;
                if (foot.Step < 1)
                {
                    foot.Step = Mathf.Min(1, foot.Step + dt / StepTime);
                    float k = Mathf.SmoothStep(0, 1, foot.Step);
                    foot.At = Vector3.Lerp(foot.From, home, k);
                    foot.Yaw = Mathf.LerpAngle(foot.FromYaw, yaw, k);
                    foot.Rise = foot.FromRise * (1 - k) + StepLift * Mathf.Sin(Mathf.PI * foot.Step);
                }
                else foot.Rise *= Mathf.Exp(-18 * dt);
                var goal = _root.position + new Vector3(foot.At.x, home.y + foot.Rise, foot.At.z);
                Reach(s, goal, Quaternion.AngleAxis(Mathf.DeltaAngle(yaw, foot.Yaw), Vector3.up) * Bone(s, Foot).rotation);
            }
        }

        /// <summary>The knees take a landing, with the feet where they are.</summary>
        private void Sink()
        {
            if (!Grounded || Mathf.Abs(_give) < 0.0005f || State == "Slide" || State == "BellySlide" || State == "LedgeHang" || State == "LedgeClimb") return;
            Vector3 left = Bone(0, Foot).position, right = Bone(1, Foot).position;
            Quaternion leftTurn = Bone(0, Foot).rotation, rightTurn = Bone(1, Foot).rotation;
            _bones[0].position += _root.up * Mathf.Min(_give, 0.02f);
            var nod = Quaternion.AngleAxis(-_give * GiveNod, _root.right);
            var head = _bones[Head].rotation;
            _bones[Spine].rotation = nod * _bones[Spine].rotation;
            _bones[Head].rotation = Quaternion.Slerp(_bones[Head].rotation, head, 0.7f);
            Reach(0, left, leftTurn);
            Reach(1, right, rightTurn);
        }

        /// <summary>The head goes round before the body does.</summary>
        private void Glance(float dt)
        {
            _glance = Mathf.Lerp(_glance, _glanceGoal, 1 - Mathf.Exp(-GlanceEase * dt));
            if (Mathf.Abs(_glance) > 0.1f) _bones[Head].rotation = Quaternion.AngleAxis(_glance, _root.up) * _bones[Head].rotation;
        }

        /// <summary>
        /// A clip is the same every time round, so the arms and chest wander a little as they go: slowly, each in its own way, and never in step with the run.
        /// Arms that are holding something up keep still.
        /// </summary>
        private void Wander(float dt)
        {
            bool goes = Grounded && (State == "Walk" || State == "Jog" || State == "Run" || State == "Sprint" || State == "WalkBack" || State == "RunBack");
            _wanders += ((goes ? 1 : 0) - _wanders) * (1 - Mathf.Exp(-6 * dt));
            _wandered += dt;
            if (_wanders < 0.01f) return;
            float free = _wanders * (1 - _animator.GetLayerWeight(HandsView.Arms));
            float Drift(int row, float quick) => (Mathf.PerlinNoise(_wandered * quick, _seed + row * 5.3f) - 0.5f) * 2;
            _bones[Chest].rotation = Quaternion.AngleAxis(2.2f * Drift(0, 0.5f) * _wanders, _root.up) * Quaternion.AngleAxis(1.6f * Drift(1, 0.43f) * _wanders, _root.forward) * _bones[Chest].rotation;
            if (free < 0.01f) return;
            for (int s = 0; s < 2; s++)
                for (int part = 0; part < 3; part++) // upper arm, forearm, hand
                {
                    var bone = _bones[FirstArm + s * PerArm + part];
                    int row = 2 + s * 9 + part * 3;
                    float most = free * (part == 0 ? 7 : part == 1 ? 8 : 12);
                    bone.rotation = Quaternion.AngleAxis(most * Drift(row, 0.62f + part * 0.17f), _root.right) * Quaternion.AngleAxis(most * 0.7f * Drift(row + 1, 0.51f + part * 0.13f), _root.up) * bone.rotation;
                }
        }

        /// <summary>A shot went into them this way: the chest gives, and the head too if that's where it went. hard is 0 to 1. Only for show: they're hit where they were.</summary>
        public void Flinch(Vector3 way, float hard, bool head)
        {
            way.y = 0;
            if (way.sqrMagnitude < 1e-4f) return;
            _reelSpeed = Vector3.ClampMagnitude(_reelSpeed + Vector3.Cross(Vector3.up, way.normalized) * Mathf.Lerp(260, 640, hard), 900);
            _reelHead = head ? 1.3f : 0.3f;
        }

        private Vector3 _reel, _reelSpeed; // degrees about an axis in the world
        private float _reelHead;

        private void Reel(float dt)
        {
            if (_reel == Vector3.zero && _reelSpeed == Vector3.zero) return;
            for (float left = Mathf.Min(dt, 0.1f); left > 0; left -= 0.005f)
            {
                float t = Mathf.Min(left, 0.005f);
                _reelSpeed += (-ReelSpring * ReelSpring * _reel - 2 * ReelDamp * ReelSpring * _reelSpeed) * t;
                _reel += _reelSpeed * t;
            }
            float far = _reel.magnitude;
            if (far < 0.05f && _reelSpeed.sqrMagnitude < 1) { _reel = _reelSpeed = Vector3.zero; return; }
            _bones[Spine].rotation = Quaternion.AngleAxis(far * 0.4f, _reel) * _bones[Spine].rotation;
            _bones[Chest].rotation = Quaternion.AngleAxis(far * 0.6f, _reel) * _bones[Chest].rotation;
            _bones[Head].rotation = Quaternion.AngleAxis(far * _reelHead, _reel) * _bones[Head].rotation;
        }

        private const float ReelSpring = 17, ReelDamp = 0.6f;

        /// <summary>Bends a leg to put its ankle somewhere, with the knee facing the way it did.</summary>
        private void Reach(int side, Vector3 goal, Quaternion turned)
        {
            Transform upper = Bone(side, Upper), lower = Bone(side, Lower), foot = Bone(side, Foot);
            Vector3 hip = upper.position, knee = lower.position, ankle = foot.position;
            float a = Vector3.Distance(hip, knee), b = Vector3.Distance(knee, ankle);
            var way = goal - hip;
            float far = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + 0.02f, (a + b) * 0.998f);
            way = way.normalized;
            var line = (ankle - hip).normalized;
            var bend = Vector3.ProjectOnPlane(knee - hip, line);
            if (bend.sqrMagnitude < 1e-5f) bend = foot.forward; // straight, so there's nothing to go by
            bend = Vector3.ProjectOnPlane(Quaternion.FromToRotation(line, way) * bend, way).normalized;
            float along = (a * a - b * b + far * far) / (2 * far);
            var to = hip + way * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(knee - hip, to - hip) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, hip + way * far - lower.position) * lower.rotation;
            foot.rotation = turned;
        }

        private static Vector2 Plan(Vector3 v) => new Vector2(v.x, v.z);

        private static Vector3 ToVector(Quaternion q)
        {
            if (q.w < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            var v = new Vector3(q.x, q.y, q.z);
            float sin = v.magnitude;
            return sin < 1e-6f ? v * 2 : v * (2 * Mathf.Atan2(sin, q.w) / sin);
        }

        private static Quaternion ToTurn(Vector3 v)
        {
            float angle = v.magnitude;
            if (angle < 1e-6f) return Quaternion.identity;
            v *= Mathf.Sin(angle / 2) / angle;
            return new Quaternion(v.x, v.y, v.z, Mathf.Cos(angle / 2));
        }
    }
}
