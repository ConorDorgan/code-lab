using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FootRace
{
    /// <summary>How the gun in view is being carried this frame.</summary>
    public struct GunPose
    {
        public HeldGun Held;
        public float Aimed;     // sights, 0 to 1
        public float Speed;     // metres per second along the ground
        public float Rising;    // and upwards
        public float Stride;    // where they are in their run, in radians: two steps to a whole turn
        public float Running;   // and how much of a run it is, 0 to about 1
        public bool Grounded, Sliding;
        public int Smacks;      // how many times they've hit out with the chicken
        public bool Climbs;     // both hands are on a ledge
        public bool Vaults;     // or one is, on the way over something low
        public Vector3 Ledge, Along; // where that ledge is and the way it runs, to the right, in the world
        public float Across;    // metres per second to the right
        public Vector2 Turned;  // degrees the view turned this frame, right and down
    }

    /// <summary>
    /// The player's own gun and hands in first person. It's a child of the camera, at its place and turned the same way. Call Draw after the camera's field
    /// of view is set for the frame: the gun is always drawn as if through a 60 degree lens, whatever the camera's is, so it looks the same with
    /// any view setting and while zoomed. It's also made small and close, which looks no different but keeps it out of walls. A near plane of
    /// 0.05 is best for that. It works with others, but the gun then reaches further into walls.
    /// </summary>
    public sealed partial class GunView : MonoBehaviour
    {
        private const float Lens = 60;                       // degrees from top to bottom
        private const float Nearest = 0.115f;                // no part of a gun is closer to the eye than this, before it's made small
        private const float SightAway = 0.34f, BackAway = 0.16f; // aiming: from the eye to the sight, and at least this to the back of the gun
        private static readonly Vector3 Aside = new Vector3(0.045f, -0.03f, 0); // every gun, to keep clear of the crosshair
        private const float QuickDraw = 0.24f, SlowDraw = 0.44f, StowTime = 0.09f, SwingTime = 0.4f; // seconds: a light gun and a heavy one
        private const int Cases = 8;

        public ModelLibrary Library;
        /// <summary>Where the end of the barrel is drawn.</summary>
        public Vector3 Barrel => _model != null && _shown ? _model.Muzzle : transform.position + transform.forward * 0.4f - transform.up * 0.08f;

        /// <summary>How far back the last shots have thrown it, in metres, and round, in degrees. The camera feels a little of both.</summary>
        public float Thump => _held != null ? _back.At : 0;
        public float Twist => _held != null ? _roll.At : 0;

        /// <summary>Something pulled to its place that swings past it a little. `quick` is how fast, in radians a second; `calm` 1 doesn't swing past at all.</summary>
        private struct Spring
        {
            public float At, Speed;

            public void Step(float dt, float quick, float calm, float to = 0)
            {
                Speed += (quick * quick * (to - At) - 2 * calm * quick * Speed) * dt;
                At += Speed * dt;
            }
        }

        private struct Case
        {
            public Transform Body;
            public Vector3 Speed, Spin;
            public float Left;
        }

        private readonly Dictionary<string, GunModel> _models = new Dictionary<string, GunModel>();
        private readonly Case[] _cases = new Case[Cases];
        private readonly List<Material> _sleeves = new List<Material>(), _skins = new List<Material>();
        private Transform _lens, _rig, _right, _left;
        private readonly Dictionary<string, Transform> _hands = new Dictionary<string, Transform>(); // closed round each gun
        private Transform _swinger, _holdLeft, _holdRight; // whole arms: the left one swinging in a run, and two flat on a ledge
        private LooseHand _loose, _looseRight;
        private Transform _clubArm, _clubAt, _clubFist;    // the right one that swings the chicken, up to the wrist, and what's beyond it
        private Vector3 _clubWrist;
        private Quaternion _clubFistWas;
        private GunModel _club;
        private HeldGun _clubHeld;
        private Club _wields = FootRace.Club.All[0];
        private Camera _camera;
        private GunModel _model;
        private HeldGun _held;
        private bool _shown = true, _wasGrounded = true;
        private Color _sleeve = new Color(1, 0.35f, 0.31f), _skin = new Color(0.95f, 0.71f, 0.55f);
        private const float Substep = 1 / 480f;
        private const float Behind = 0.125f, MostRight = 6.5f, MostDown = 5; // the share of a turn it's left behind by at first, and most degrees
        private const float RunsAfter = 0.55f;                               // seconds after a shot before it's carried for running again
        private const float SmackTime = Fighter.SmackTime, SmackLands = Fighter.SmackLands, SmackStays = 0.055f; // the last is how long it stops for when it hits
        private const float SwatEnds = 0.52f;                                // and when the chicken starts to go away
        private const float HandsApart = 0.17f, LowestHold = -0.27f;         // metres either side on a ledge, and how low the hands may go in view while they pull
        private bool _ran, _climbed;
        private float _climbs, _vaults, _smacked = 99, _stays, _climbing;
        private int _smacks = -1;
        private bool _smacksOn;             // straight from one into the next
        private Swing3 _swat, _swatFrom;
        private Vector3 _ledge, _along = Vector3.right;
        private Spring _back, _up, _roll, _yaw, _dip, _swayRight, _swayDown, _slides, _lag, _slap, _strafe;
        private float _heft, _quick = 1;    // how heavy it feels, 0 to 1, and how quick its springs are because of it
        private float _stow;                // how far the last one has gone down, 0 to 1
        private HeldGun _next;              // the one that comes up after it
        private int _nextShots;
        private bool _aimedFully;
        private float _drawn, _walk, _runs, _fell, _breath;
        private Vector3 _reloadAt, _reloadTurn;
        private int _nextCase, _side = 1;

        /// <summary>The player's sleeves and skin, and what they hit people with.</summary>
        public void Wear(Color sleeve, Color skin, Club club)
        {
            if (_lens && club != _wields) TakeClub(club);
            _wields = club;
            (_sleeve, _skin) = (sleeve, skin);
            foreach (var m in _sleeves) m.color = sleeve;
            foreach (var m in _skins) m.color = skin;
        }

        private void Build()
        {
            _camera = GetComponentInParent<Camera>();
            _lens = new GameObject("Lens").transform;
            _lens.SetParent(transform, false);
            _rig = new GameObject("Rig").transform;
            _rig.SetParent(_lens, false);
            _swinger = Arm("arm_loose", false);
            _loose = new LooseHand(_swinger, 2.3f);
            _fit = new HandFit(_swinger, _lens, _loose);
            _solids ??= new GunSolids(Library.Solids.bytes);
            _holdLeft = Arm("arm_open", false);
            _holdRight = Arm("arm_open", true);
            _clubArm = Arm("arm_bare", true);
            _clubAt = new GameObject("Club").transform;
            _clubAt.SetParent(_lens, false);
            _clubFist = Hand("hold_club");
            _clubFist.SetParent(_clubAt, false);
            _clubFistWas = _clubFist.localRotation;
            _clubWrist = _clubAt.InverseTransformPoint(_clubFist.GetComponentsInChildren<Transform>().First(t => t.name == "Wrist").position);
            TakeClub(_wields);
            _clubAt.gameObject.SetActive(false);
            for (int i = 0; i < Cases; i++)
            {
                var body = Library.Shape(PrimitiveType.Cylinder, Library.Solid, ModelLibrary.Colour("#f2b632"), _lens, Vector3.zero, new Vector3(0.014f, 0.017f, 0.014f));
                body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                body.gameObject.SetActive(false);
                _cases[i].Body = body.transform;
            }
        }

        private void TakeClub(Club club)
        {
            if (_club != null) Destroy(_club.Root.gameObject);
            _clubHeld = new HeldGun(club.Gun);
            _club = new GunModel(Library, club.Gun, _clubAt, true);
        }

        /// <summary>A whole arm, held by the camera rather than the gun. They're made as left arms, and turned over for the right.</summary>
        private Transform Arm(string model, bool right)
        {
            var arm = new GameObject(model).transform;
            arm.SetParent(_lens, false);
            Hand(model).SetParent(arm, false);
            if (right) arm.localScale = new Vector3(-1, 1, 1);
            arm.gameObject.SetActive(false);
            return arm;
        }

        private Transform Hand(string model)
        {
            var hand = Library.Put(model, _rig, Vector3.zero);
            foreach (var r in hand.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r.TryGetComponent<Insides>(out var insides)) Destroy(insides);
                GunModel.Unshade(r);
                foreach (var m in r.materials)
                {
                    if (m.name.StartsWith("Sleeve", System.StringComparison.Ordinal)) { m.color = _sleeve; _sleeves.Add(m); }
                    else if (m.name.StartsWith("Skin", System.StringComparison.Ordinal)) { m.color = _skin; _skins.Add(m); }
                }
            }
            return hand;
        }

        /// <summary>Makes these ready, so taking one out for the first time doesn't cause a stutter.</summary>
        public void Prepare(IEnumerable<GunDef> guns)
        {
            if (!_lens) Build();
            foreach (var gun in guns)
            {
                if (Model(gun) != _model) Model(gun).Hide();
                PrepareReload(gun);
            }
        }

        private GunModel Model(GunDef gun)
        {
            if (!_models.TryGetValue(gun.Id, out var model)) _models[gun.Id] = model = new GunModel(Library, gun, _rig, true);
            Closed(RightOn(gun));
            Closed(LeftOn(gun));
            return model;
        }

        private static string RightOn(GunDef gun) => gun.Kind == GunKind.Melee ? "mitten_kipper" : "mitten_grip";
        /// <summary>A gun for one hand only has the other for reloading, closed as if round a tube.</summary>
        private static string LeftOn(GunDef gun) => gun.TwoHanded ? "mitten_" + gun.Model : "mitten_pipe_dream";

        private Transform Closed(string model)
        {
            if (_hands.TryGetValue(model, out var hand)) return hand;
            _hands[model] = hand = Hand(model);
            hand.gameObject.SetActive(false);
            return hand;
        }

        public void Hide()
        {
            if (_lens && _lens.gameObject.activeSelf) _lens.gameObject.SetActive(false);
            _shown = false;
            if (_held != null) _held.QuietReload = false;
            _play.Stop();
            if (_handsOut) PutHandsAway();
            ClearBits();
            _held = _next = null; // it's drawn again when it comes back
            _stow = 0;
            _smacked = 99;
            _smacks = -1;
            _climbs = _vaults = _stays = 0;
            EndLook();
        }

        public void Draw(GunPose pose, float dt)
        {
            if (pose.Held == null) { Hide(); return; }
            if (!_lens) Build();
            if (pose.Held == _held) _stow = Mathf.MoveTowards(_stow, 0, dt / StowTime);
            else if (Stows(pose.Held, dt)) pose.Held = _held;
            else TakeOut(pose.Held);
            PutArmsAway();
            var gun = _held.Gun;
            bool melee = gun.Kind == GunKind.Melee;
            float aim = melee ? 0 : Mathf.SmoothStep(0, 1, pose.Aimed), hip = 1 - aim;
            dt = Mathf.Min(dt, 0.05f);

            _shown = !(gun.Scope && pose.Aimed > 0.8f);
            if (_lens.gameObject.activeSelf != _shown) _lens.gameObject.SetActive(_shown);
            FitLens();

            StepLook(pose.Aimed, dt);
            StepReload(pose, dt);
            int fired = _model.Draw(dt);
            if (fired > 0 && _look != null) EndLook(); // a shot comes out of a gun that's pointing forwards
            if (fired > 0) _play.Fired();
            for (int i = 0; i < fired; i++) Fired(gun);
            Settle(pose, dt);
            Busy(pose, dt);

            // Where it's held: at the hip, or with the sight in the middle of the view.
            var carry = CourseView.ToUnity(gun.Carry) + Aside;
            var raised = new Vector3(-_model.Sight.x, -_model.Sight.y, Mathf.Max(SightAway - _model.Sight.z, _model.Back + BackAway));
            var at = Vector3.Lerp(carry, raised, aim);
            var turn = Quaternion.identity;

            // Breathing, and swinging from side to side in a flat figure of eight with each pair of steps.
            _breath += dt;
            float calm = Mathf.Lerp(0.06f, 1, hip), swing = _walk * calm, across = Mathf.Sin(pose.Stride), down = Mathf.Sin(pose.Stride * 2 - 0.5f);
            at += new Vector3(across * 0.011f, down * 0.0055f, 0) * swing;
            turn *= Quaternion.Euler(down * 0.5f * swing, across * 0.9f * swing, across * -1.1f * swing);
            at += new Vector3(Mathf.Sin(_breath * 0.8f) * 0.0012f, Mathf.Sin(_breath * 1.6f) * 0.002f, 0) * calm;
            // In one hand while running flat out, tipped up and pumping against the other arm, and straight back into both to fire.
            float runs = Mathf.SmoothStep(0, 1, _runs) * hip, pump = across * _walk * runs;
            at += new Vector3(0.012f, -0.030f, -0.045f) * runs + new Vector3(0.006f, -0.016f, -0.030f) * pump;
            turn *= Quaternion.Euler(-17 * runs + 5 * pump, -15 * runs - 2 * pump, 13 * runs);
            // It comes up to the eye in a curve rather than a straight line.
            float curve = Mathf.Sin(aim * Mathf.PI);
            at += new Vector3(0.006f, -0.012f, 0) * curve;
            turn *= Quaternion.Euler(0, 0, -5 * curve);

            // Lagging behind turns, jumps and landings, and tilting in a slide.
            float right = Soft(_swayRight.At, MostRight), lower = Soft(_swayDown.At, MostDown), share = Mathf.Lerp(0.08f, 1, hip), slide = _slides.At;
            turn *= Quaternion.Euler(-lower * share, -right * share, right * 0.8f * hip);
            at += new Vector3(-right * 0.0035f, lower * 0.003f, 0) * hip;
            at.y += (_lag.At + _dip.At) * Mathf.Lerp(0.12f, 1, hip);
            turn *= Quaternion.Euler(_lag.At * -70 * hip, 0, slide * 17 * hip);
            at += new Vector3(-0.03f, -0.025f, 0) * (slide * hip);

            // Leaning into a step to the side, a little behind it.
            float side = _strafe.At;
            at.x -= 0.009f * side * hip;
            turn *= Quaternion.Euler(0, 0, -4.5f * side * Mathf.Lerp(0.2f, 1, hip));

            // The kick. With the sights up it goes straight back, so they stay on what's being aimed at.
            at.z -= _back.At;
            turn *= Quaternion.Euler(-_up.At * Mathf.Lerp(0.22f, 1, hip), _yaw.At * Mathf.Lerp(0.15f, 1, hip), _roll.At * Mathf.Lerp(0.3f, 1, hip));
            // Whatever else moves it, the tip of the front sight stays in the middle of the view, which is where shots go.
            var tip = at + turn * new Vector3(_model.Sight.x, _model.Sight.y, _model.MuzzleAt.z * 0.85f);
            at -= new Vector3(tip.x, tip.y, 0) * aim;
            if (gun.ChargeTime > 0) at += Hum(53) * (0.003f * _held.Charge * _held.Charge) + Vector3.back * (0.03f * _held.Charge);
            if (gun.SpinUp > 0) at += Hum(71) * (0.0011f * _held.Spin);

            var (gripAt, gripTurn) = Reloads(gun, aim, ref at, ref turn, dt);
            Vector3 twirlAt = at - gripAt;
            var twirl = Quaternion.Inverse(gripTurn) * turn;
            if (melee) Swing(ref at, ref turn);

            // Down out of the way for a ledge, or while a hand is busy.
            float away = Mathf.SmoothStep(0, 1, _climbs), aside = Mathf.SmoothStep(0, 1, _vaults) * 0.6f, lowered = Lowered();
            at += new Vector3(0.05f, -0.55f, -0.10f) * away + new Vector3(0.06f, -0.15f, -0.06f) * aside + new Vector3(0.04f, -0.62f, -0.08f) * lowered; // right out of view for a smack, as that takes the same hand
            turn *= Quaternion.Euler(42 * away - 10 * aside, 12 * aside, -24 * away - 16 * aside) * Quaternion.Euler(30 * lowered, 0, 0);

            // Up from below when it's taken out, a little too far and back.
            _drawn = Mathf.Min(1, _drawn + dt / Mathf.Lerp(QuickDraw, SlowDraw, _heft));
            float left = 1 - _drawn, low = left * left * (1 - 2.2f * _drawn);
            at.y -= 0.42f * low;
            turn *= Quaternion.Euler(48 * low, 0, -18 * low);
            float stowed = _stow * _stow;
            at += new Vector3(0.03f, -0.40f, -0.04f) * stowed;
            turn *= Quaternion.Euler(38 * stowed, 0, -14 * stowed);

            // Nothing gets nearer than the near plane allows. At the hip the back of a long gun is out of view, so it can come closer.
            at.z = Mathf.Max(at.z, _model.Back + Mathf.Lerp(0.04f, Nearest, aim));
            var held = _look != null ? Looked(_lookBox.center, ref at, ref turn) : default;
            _rig.localPosition = at;
            _rig.localRotation = turn;
            PlaceLeft(gun);
            bool gone = away > 0.98f;
            if (_rig.gameObject.activeSelf == gone) _rig.gameObject.SetActive(!gone);
            PlaceSwinger(pose, runs, dt);
            PlaceHolds();
            if (_look != null) PlaceLookHands(gun, held);
            else Show(_right, !_play.Shows);
            if (_look == null) PlaceReload(gun, (at - twirlAt, turn * Quaternion.Inverse(twirl)), dt);
            DrawBits(dt);
            DrawCases(dt);
        }

        // ---------- The arms ----------

        /// <summary>It hit someone: it stops for a moment, and its head whips round.</summary>
        public void Smacked()
        {
            if (_smacked > SmackTime) return;
            _stays = SmackStays;
            _club.Whip(new Vector2(500, 1500));
        }

        /// <summary>Starts a smack when there's been another, and keeps its time.</summary>
        private void Swats(int smacks, float dt)
        {
            if (_smacks >= 0 && smacks != _smacks)
            {
                _smacksOn = _smacked < SmackTime;
                _swatFrom = _swat;
                _smacked = 0;
                _stays = 0;
                _club.Show(_clubHeld);
            }
            _smacks = smacks;
            if (_stays > 0 && _smacked >= SmackLands) _stays -= dt;
            else _smacked += dt;
        }

        /// <summary>What the arms have to do besides holding a gun.</summary>
        private void Busy(GunPose pose, float dt)
        {
            Swats(pose.Smacks, dt);
            if (pose.Climbs || pose.Vaults)
            {
                // The ledge stays where it is in the world while they go up past it.
                _ledge = pose.Ledge;
                _along = pose.Along;
                if (!_climbed) _climbing = 0;
            }
            _climbed = pose.Climbs || pose.Vaults;
            _climbing += dt;
            _climbs = Mathf.MoveTowards(_climbs, pose.Climbs ? 1 : 0, dt / (pose.Climbs ? 0.09f : 0.22f));
            _vaults = Mathf.MoveTowards(_vaults, pose.Vaults ? 1 : 0, dt / (pose.Vaults ? 0.07f : 0.16f));
        }

        /// <summary>How far the gun is lowered for a smack: down at once, and up as the arm goes.</summary>
        private float Lowered() => _smacked >= SmackTime ? 0 : (_smacksOn ? 1 : Mathf.SmoothStep(0, 1, _smacked / 0.08f)) * Mathf.SmoothStep(1, 0, (_smacked - SwatEnds) / (SmackTime - SwatEnds));

        private static void Show(Transform arm, bool on) { if (arm.gameObject.activeSelf != on) arm.gameObject.SetActive(on); }

        /// <summary>The hand goes there, and the arm runs back to the elbow.</summary>
        private static void Reach(Transform arm, Vector3 hand, Vector3 elbow, Quaternion roll) =>
            arm.SetLocalPositionAndRotation(hand, Quaternion.LookRotation(hand - elbow) * roll);

        /// <summary>One arm by itself: the left pumping in a run, or the right swinging the chicken across, with the left out for balance.</summary>
        private void PlaceSwinger(GunPose pose, float runs, float dt)
        {
            bool swats = _smacked < SmackTime;
            Show(_clubArm, swats);
            Show(_clubAt, swats);
            if (swats)
            {
                Swat(dt);
                Balance(pose, dt);
                return;
            }
            // It comes in once the hand has let go of the gun.
            if (_play.Shows && _look == null) return; // it's reloading
            float shown = Mathf.SmoothStep(0, 1, (runs - 0.35f) / 0.65f) * (1 - _climbs) * (1 - _vaults);
            Show(_swinger, shown > 0.01f);
            if (shown <= 0.01f) return;
            var at = Pumping(pose, -1).Side(-1);
            var low = new Vector3(-0.05f, -0.30f, -0.08f) * (1 - shown) + Vector3.up * ((_lag.At + _dip.At) * 0.8f);
            low += new Vector3(-Soft(_swayRight.At, MostRight) * 0.003f, Soft(_swayDown.At, MostDown) * 0.0026f, 0);
            Reach(_swinger, at.Hand + low, at.Elbow + low, Quaternion.Euler(0, 0, -Roll(pose, -1)));
            Relax(_loose, pose, -1, 0.25f, 0, dt);
        }

        /// <summary>The other hand, out to the left while the club's swung: back as it goes over and forwards as it comes across.</summary>
        private void Balance(GunPose pose, float dt)
        {
            float on = Mathf.SmoothStep(0, 1, _smacked / 0.1f) * Mathf.SmoothStep(1, 0, (_smacked - SwatEnds) / (SmackTime - SwatEnds)), over = Mathf.SmoothStep(0, 1, _smacked / 0.2f);
            Show(_swinger, on > 0.01f);
            if (on <= 0.01f) return;
            var at = new Vector3(-0.30f - 0.03f * over, -0.24f - 0.02f * over, 0.47f - 0.06f * over) + new Vector3(-0.04f, -0.34f, -0.08f) * (1 - on);
            Reach(_swinger, at, at + new Vector3(-0.13f, -0.22f, -0.32f), Quaternion.Euler(0, 0, -34));
            Relax(_loose, pose, -1, 0.15f, 1, dt);
        }

        private struct Swing3
        {
            public float When;
            public Vector3 Hand, Elbow, Club; // where the wrist and the elbow are, and which way the club would like to point
            public float Face;                // how far round its handle it's turned, in degrees, for the ones with a front
        }

        // Up by the right shoulder, across the middle as it lands, a little past and held there while it wobbles, and away. The elbow goes with it, so it's the
        // whole arm that swings and the wrist stays straight.
        private static readonly Swing3[] Keys =
        {
            new Swing3 { When = 0, Hand = new Vector3(0.36f, -0.42f, 0.34f), Elbow = new Vector3(0.44f, -0.66f, 0.10f), Club = new Vector3(0.1f, 1, 0.1f), Face = 20 },
            new Swing3 { When = 0.05f, Hand = new Vector3(0.33f, -0.10f, 0.40f), Elbow = new Vector3(0.42f, -0.36f, 0.18f), Club = new Vector3(0.45f, 1, -0.1f), Face = 25 },
            new Swing3 { When = SmackLands, Hand = new Vector3(0.10f, -0.17f, 0.54f), Elbow = new Vector3(0.36f, -0.36f, 0.26f), Club = new Vector3(-0.25f, 0.75f, 0.75f), Face = -10 },
            new Swing3 { When = 0.21f, Hand = new Vector3(-0.05f, -0.22f, 0.52f), Elbow = new Vector3(0.26f, -0.40f, 0.28f), Club = new Vector3(-0.9f, 0.55f, 0.5f), Face = -35 },
            new Swing3 { When = SwatEnds, Hand = new Vector3(-0.02f, -0.215f, 0.51f), Elbow = new Vector3(0.28f, -0.42f, 0.27f), Club = new Vector3(-0.7f, 0.7f, 0.45f), Face = -30 },
            new Swing3 { When = SmackTime, Hand = new Vector3(0.20f, -0.70f, 0.42f), Elbow = new Vector3(0.40f, -0.90f, 0.14f), Club = new Vector3(-0.3f, 1, 0.3f), Face = 0 },
        };

        /// <summary>The arm swings, the club follows as far as the wrist lets it, and the fist stays closed round its handle.</summary>
        private void Swat(float dt)
        {
            int i = 0;
            while (i < Keys.Length - 2 && _smacked >= Keys[i + 1].When) i++;
            Swing3 from = Keys[i], to = Keys[i + 1];
            float k = Mathf.Clamp01((_smacked - from.When) / (to.When - from.When));
            k = i switch { 1 => k * k * (1.5f - 0.5f * k), 2 => 1 - (1 - k) * (1 - k), 4 => k * k, _ => Mathf.SmoothStep(0, 1, k) }; // faster and faster until it lands
            if (i == 0 && _smacksOn) from = _swatFrom;
            _swat = new Swing3 { Hand = Vector3.Lerp(from.Hand, to.Hand, k), Elbow = Vector3.Lerp(from.Elbow, to.Elbow, k), Club = Vector3.Slerp(from.Club.normalized, to.Club.normalized, k), Face = Mathf.Lerp(from.Face, to.Face, k) };
            var arm = _swat.Hand - _swat.Elbow;
            var turn = ClubSwing.Held(Quaternion.FromToRotation(Vector3.up, _swat.Club) * Quaternion.Euler(0, _swat.Face, 0), arm);
            _clubFist.localRotation = ClubSwing.Fist(turn, arm) * _clubFistWas;
            _clubAt.SetLocalPositionAndRotation(_swat.Hand - turn * ClubSwing.Fist(turn, arm) * _clubWrist, turn);
            Reach(_clubArm, _swat.Hand, _swat.Elbow, Quaternion.identity);
            _club.Wobble(dt, _smacked <= dt);
        }

        /// <summary>Both hands on the ledge while they pull themselves up, or the left one on the way over something low.</summary>
        private void PlaceHolds()
        {
            bool left = _climbs > 0.01f || _vaults > 0.01f, right = _climbs > 0.01f;
            Show(_holdLeft, left);
            Show(_holdRight, right);
            if (left) Hold(_holdLeft, -1, Mathf.Max(_climbs, _vaults));
            if (right) Hold(_holdRight, 1, _climbs);
        }

        private void Hold(Transform arm, int side, float on)
        {
            // Where that is on the screen. The lens is made shallower or deeper than the camera, so how far away it is has to allow for that.
            var eye = transform;
            float deep = _lens.localScale.z / _lens.localScale.x;
            var at = eye.InverseTransformPoint(_ledge + _along * (side * HandsApart));
            at.z /= deep;
            // Looking away from the ledge leaves the hands to the side, but still in front of the eyes, and they stay in sight while they pull.
            at.x = Mathf.Clamp(at.x, side < 0 ? -0.42f : -0.10f, side < 0 ? 0.10f : 0.42f);
            at.z = Mathf.Clamp(at.z, 0.34f, 0.62f);
            at.y = Mathf.Clamp(at.y, LowestHold, 0.16f);
            float gone = 1 - Mathf.SmoothStep(0, 1, on), press = Mathf.Clamp01(_climbing / 0.5f);
            var low = new Vector3(side * 0.05f, -0.34f, -0.10f) * gone;
            // The elbows start below and come up beside them as they push.
            var elbow = new Vector3(side * (0.27f + 0.06f * press), -0.46f + 0.10f * press, 0.06f);
            Reach(arm, at + low, elbow + low, Quaternion.Euler(0, 0, side * -8));
        }

        /// <summary>The last gun goes down before the next comes up, unless that's already being fired: what's seen never holds a shot up.</summary>
        private bool Stows(HeldGun next, float dt)
        {
            if (_held == null || !_shown || _climbs > 0 || _smacked < SmackTime) return false;
            if (_next != next)
            {
                _next = next;
                _nextShots = next.Shots;
                next.QuietReload = true;
            }
            _stow += dt / StowTime;
            return _stow < 1 && next.Shots == _nextShots;
        }

        /// <summary>How heavy a gun feels: how long it takes to come up, and how far it trails behind the view.</summary>
        private static float HeftOf(GunDef gun) => gun.Kind switch
        {
            GunKind.Pistol => gun.Shove > 1.5f ? 0.3f : 0.1f, GunKind.Melee => 0.15f, GunKind.Smg => 0.25f, GunKind.Rifle => gun.Shove > 1.2f ? 0.7f : 0.45f, GunKind.Shotgun => 0.6f,
            GunKind.Sniper => gun.Scope ? 0.75f : 0.5f, GunKind.Launcher => 0.8f, GunKind.Heavy => 1, _ => 0.5f
        };

        private void TakeOut(HeldGun held)
        {
            _stow = 0;
            _next = null;
            _aimedFully = false;
            _heft = HeftOf(held.Gun);
            _quick = Mathf.Lerp(1.15f, 0.8f, _heft);
            EndLook();
            if (_held != null) _held.QuietReload = false;
            _model?.Hide();
            _held = held;
            _model = Model(held.Gun);
            _model.Show(held);
            if (_right) Show(_right, false);
            if (_left) Show(_left, false);
            _right = Closed(RightOn(held.Gun));
            _left = Closed(LeftOn(held.Gun));
            Show(_right, true);
            _drawn = 0;
            _back = _up = _roll = _yaw = _slap = default;
            _reloadAt = _reloadTurn = Vector3.zero;
            _play.Stop();
            if (_handsOut) PutHandsAway();
            ClearBits();
            held.QuietReload = true; // what's heard is what the hands do
        }

        /// <summary>
        /// Stretches the gun away from the eye by as much as the camera is zoomed, which cancels out. Everything is then made smaller about the eye, which
        /// can't be seen.
        /// </summary>
        private void FitLens()
        {
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            float deep = 1, near = 0.05f;
            if (_camera)
            {
                deep = Mathf.Tan(Lens * Mathf.Deg2Rad / 2) / Mathf.Tan(Mathf.Clamp(_camera.fieldOfView, 5, 150) * Mathf.Deg2Rad / 2);
                near = _camera.nearClipPlane;
            }
            float small = Mathf.Max(0.35f, near / (Nearest * deep) * 1.05f);
            _lens.localScale = new Vector3(small, small, small * deep);
        }

        private void Fired(GunDef gun)
        {
            _side = -_side;
            // Hard and at once, then smoothly home.
            // A pistol flips up about the wrist. A stock against the shoulder sends it straight back. No two are quite the same.
            float hard = gun.Shove * _quick, flip = gun.TwoHanded ? 0.85f : 1.3f, back = gun.TwoHanded ? 1.12f : 0.85f;
            _back.Speed += 1.75f * hard * back * Random.Range(0.9f, 1.1f);
            _up.Speed += 105 * hard * flip * Random.Range(0.88f, 1.12f);
            _roll.Speed += _side * 56 * hard * Random.Range(0.4f, 1.15f);
            _yaw.Speed += Random.Range(-26f, 26) * hard;
            if (gun.Shells) Eject(gun);
        }

        private void Settle(GunPose pose, float dt)
        {
            // It's left behind by however far the view has turned, and a spring brings it along. How fast the mouse says it's going jumps about from frame to
            // frame, but how far it's gone doesn't, so this is smooth with any mouse at any frame rate.
            float behind = Behind * Mathf.Lerp(0.8f, 1.25f, _heft);
            _swayRight.At = Mathf.Clamp(_swayRight.At + pose.Turned.x * behind, -3 * MostRight, 3 * MostRight);
            _swayDown.At = Mathf.Clamp(_swayDown.At + pose.Turned.y * behind, -3 * MostDown, 3 * MostDown);
            _walk += (pose.Running - _walk) * (1 - Mathf.Exp(-9 * dt));
            // A hop doesn't put the hand back on the gun, or it would never stop going to and fro.
            bool free = _look == null && (_held == null || pose.Speed > 5.5f && pose.Aimed <= 0 && _model.Since > RunsAfter && _smacked >= SmackTime && _held.Reloading <= 0 && !_play.Shows && _held.Spin <= 0 && _held.Charge <= 0);
            bool runs = free && (pose.Grounded ? !pose.Sliding : _ran) && pose.Speed > 2 && !pose.Climbs && !pose.Vaults;
            _ran = runs;
            _runs = Mathf.MoveTowards(_runs, runs ? 1 : 0, dt / (runs ? 0.26f : 0.09f));
            float lag = pose.Grounded ? 0 : Mathf.Clamp(-pose.Rising * 0.0045f, -0.035f, 0.05f);
            if (pose.Grounded && !_wasGrounded) _dip.Speed -= Mathf.Clamp(_fell * 0.055f, 0, 0.9f);
            _wasGrounded = pose.Grounded;
            _fell = pose.Grounded ? 0 : -pose.Rising;

            // It settles into the shoulder as the sights come up.
            if (pose.Aimed >= 1 && !_aimedFully) _back.Speed += 0.2f;
            _aimedFully = pose.Aimed >= 1;
            float strafe = pose.Grounded && !pose.Sliding ? Mathf.Clamp(pose.Across / 8, -1.2f, 1.2f) : 0;

            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / Substep)); // small ones, so stiff springs behave the same at any frame rate
            for (int i = 0; i < steps; i++)
            {
                float t = dt / steps;
                _back.Step(t, 27 * _quick, 0.72f);
                _up.Step(t, 24 * _quick, 0.62f);
                _roll.Step(t, 21 * _quick, 0.5f);
                _yaw.Step(t, 21 * _quick, 0.6f);
                _slap.Step(t, 26, 0.6f);
                _dip.Step(t, 14, 0.65f);
                _strafe.Step(t, 10 * _quick, 0.75f, strafe);
                _swayRight.Step(t, 13 * _quick, 0.8f);
                _swayDown.Step(t, 13 * _quick, 0.8f);
                _slides.Step(t, 13, 0.75f, pose.Sliding ? 1 : 0);
                _lag.Step(t, 12 * _quick, 0.8f, lag);
            }
        }

        /// <summary>Close to what it's given while small, and never past the most.</summary>
        private static float Soft(float at, float most) => most * (float)System.Math.Tanh(at / most);

        /// <summary>Trembling, in smooth waves: a new random place each frame would look like a fault.</summary>
        private Vector3 Hum(float speed) => new Vector3(Mathf.Sin(_breath * speed), Mathf.Sin(_breath * speed * 1.31f + 1), Mathf.Sin(_breath * speed * 0.77f + 2));

        /// <summary>Back over the shoulder for an instant, then down across the view.</summary>
        private void Swing(ref Vector3 at, ref Quaternion turn)
        {
            float t = _model.Since / SwingTime;
            if (t >= 1) return;
            float hit = t < 0.3f ? Mathf.Sin(t / 0.3f * Mathf.PI / 2) : Mathf.SmoothStep(1, 0, (t - 0.3f) / 0.7f);
            at += new Vector3(-0.20f, 0.06f, 0.16f) * hit;
            turn *= Quaternion.Euler(68 * hit, -34 * _side * hit, 58 * _side * hit);
        }

        /// <summary>The left hand holds the front.</summary>
        private void PlaceLeft(GunDef gun)
        {
            // It lets go downwards, to run, climb or swing.
            float lets = gun.TwoHanded ? Mathf.Max(Mathf.SmoothStep(0, 1, _runs / 0.5f), Mathf.SmoothStep(0, 1, _vaults * 2), Mathf.Min(1, Lowered() * 2)) : 0;
            bool shown = gun.TwoHanded && lets < 0.99f && !_play.Shows;
            if (_left.gameObject.activeSelf != shown) _left.gameObject.SetActive(shown);
            if (shown) _left.localPosition = _model.Hold + _model.PartAt("Pump", Vector3.zero) - PumpRest() + new Vector3(-0.10f, -0.34f, -0.10f) * lets;
        }

        private string _pumpOf;
        private Vector3 _pumpRest;

        private Vector3 PumpRest()
        {
            if (_pumpOf == _held.Gun.Id) return _pumpRest;
            _pumpOf = _held.Gun.Id;
            return _pumpRest = _model.PartAt("Pump", Vector3.zero); // it has only just been taken out, so it's at rest
        }

        // ---------- Empty cases ----------

        private void Eject(GunDef gun)
        {
            ref var c = ref _cases[_nextCase];
            _nextCase = (_nextCase + 1) % Cases;
            bool shell = gun.Kind == GunKind.Shotgun;
            c.Body.localPosition = _rig.localPosition + _rig.localRotation * new Vector3(0.045f, 0.13f, 0.03f);
            c.Body.localRotation = Quaternion.Euler(90, 0, 0);
            c.Body.localScale = shell ? new Vector3(0.026f, 0.028f, 0.026f) : new Vector3(0.014f, 0.017f, 0.014f);
            ModelLibrary.Paint(c.Body.GetComponent<Renderer>(), ModelLibrary.Colour(shell ? "#e2352f" : "#f2b632"));
            c.Speed = new Vector3(Random.Range(0.8f, 1.2f), Random.Range(1, 1.5f), Random.Range(-0.35f, 0.05f));
            c.Spin = Random.insideUnitSphere * 1100;
            c.Left = 0.5f;
            c.Body.gameObject.SetActive(true);
        }

        private void DrawCases(float dt)
        {
            for (int i = 0; i < Cases; i++)
            {
                ref var c = ref _cases[i];
                if (c.Left <= 0) continue;
                c.Left -= dt;
                if (c.Left <= 0) { c.Body.gameObject.SetActive(false); continue; }
                c.Speed += Vector3.down * (7 * dt);
                c.Body.localPosition += c.Speed * dt;
                c.Body.localRotation = Quaternion.Euler(c.Spin * dt) * c.Body.localRotation;
            }
        }
    }
}
