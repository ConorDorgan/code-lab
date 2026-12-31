using System.Collections.Generic;
using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>What the player's arms have to follow in a course. Body's gun and sights aren't used.</summary>
    public struct ArmsPose
    {
        public GunPose Body;
        public bool Dives, Belly;  // through the air, and along the ground after it
        public int Wall;           // running along one on the left, -1, or the right, 1
        public ItemDef Item;       // in hand, or null
        public WeaponDef Weapon;   // the same, if it is one
        public float Aimed;        // 0 to 1
    }

    /// <summary>
    /// The player's own arms in the courses' first person. Both pump as they run, reach out in a jump, a dive or along a wall, and hold whatever
    /// pick-up they have. Everything is a place for each hand and elbow, and the places blend, so nothing ever jumps.
    /// </summary>
    public sealed partial class GunView
    {
        private struct Place
        {
            public Vector3 Hand, Elbow;
            public Place(float x, float y, float z, float ex, float ey, float ez) => (Hand, Elbow) = (new Vector3(x, y, z), new Vector3(ex, ey, ez));
            public static Place Mix(Place a, Place b, float k) => new Place { Hand = Vector3.Lerp(a.Hand, b.Hand, k), Elbow = Vector3.Lerp(a.Elbow, b.Elbow, k) };
            public Place Side(int side) => new Place { Hand = new Vector3(Hand.x * side, Hand.y, Hand.z), Elbow = new Vector3(Elbow.x * side, Elbow.y, Elbow.z) };
        }

        // For the right arm; Side turns them over for the left.
        private static readonly Place InDive = new Place(0.13f, -0.115f, 0.60f, 0.24f, -0.34f, 0.18f), OnBelly = new Place(0.19f, -0.185f, 0.52f, 0.33f, -0.36f, 0.16f),
            SlideFront = new Place(0.23f, -0.165f, 0.47f, 0.36f, -0.38f, 0.14f), SlideBack = new Place(0.31f, -0.235f, 0.36f, 0.42f, -0.42f, 0.08f),
            AtWall = new Place(0.37f, -0.075f, 0.50f, 0.40f, -0.36f, 0.12f), Away = new Place(0.27f, -0.50f, 0.30f, 0.36f, -0.72f, 0.02f);

        private Transform _swingerRight, _carry, _carryHand, _carryBow, _bowArm;
        private readonly Dictionary<string, Transform> _carried = new Dictionary<string, Transform>();
        private Transform _carries;
        private string _carrying;
        private float _airs, _dives, _bellies, _walls, _armsUp, _takes;
        private int _wall = 1;
        private Spring _kick;

        /// <summary>Where shots and ropes from the hand in view start.</summary>
        public Vector3 RopeFrom { get; private set; }

        private void BuildArms()
        {
            _swingerRight = Arm("arm_fist", true);
            _carry = new GameObject("Carry").transform;
            _carry.SetParent(_lens, false);
            _carryHand = Hand("mitten_grip");
            _carryHand.SetParent(_carry, false);
            _carryBow = Hand("hand_club"); // the arm joins it at the wrist, so the bow can lean without taking the arm with it
            _carryBow.SetParent(_carry, false);
            _bowArm = Arm("arm_bare", false);
        }

        /// <summary>For the courses, where there are arms in view instead of a gun. Call it instead of Draw.</summary>
        public void DrawArms(ArmsPose pose, float dt)
        {
            if (!_lens) Build();
            if (!_swingerRight) BuildArms();
            dt = Mathf.Min(dt, 0.05f);
            if (!_lens.gameObject.activeSelf) { _lens.gameObject.SetActive(true); _airs = _dives = _bellies = _walls = _armsUp = _runs = 0; }
            _held = null;
            _shown = false;
            Show(_rig, false);
            foreach (var c in _cases) Show(c.Body, false);
            FitLens();
            var body = pose.Body;
            Settle(body, dt);
            Busy(body, dt);
            _breath += dt;

            bool climbs = body.Climbs || body.Vaults, flies = !body.Grounded && !climbs && pose.Wall == 0 && !pose.Dives && !pose.Belly;
            Towards(ref _airs, flies, 7, dt);
            Towards(ref _dives, pose.Dives, 11, dt);
            Towards(ref _bellies, pose.Belly, 9, dt);
            Towards(ref _walls, pose.Wall != 0 && !climbs, 9, dt);
            Towards(ref _armsUp, _runs > 0.01f || flies || pose.Dives || pose.Belly || pose.Wall != 0 || body.Sliding, 8, dt);
            if (pose.Wall != 0) _wall = pose.Wall;

            bool bow = Carry(pose, dt), swats = _smacked < SmackTime;
            Show(_clubArm, swats);
            Show(_clubAt, swats);
            if (swats) Swat(dt);
            bool holds = _carries != null;
            PlaceArm(_swinger, -1, body, !swats && !(holds && bow));
            PlaceArm(_swingerRight, 1, body, !(holds && !bow));
            PlaceHolds();
            PlaceOnWall();
        }

        /// <summary>One of the player's shots went off.</summary>
        public void Kick(float hard) => _kick.Speed += hard;

        private static void Towards(ref float at, bool on, float rate, float dt) => at += ((on ? 1 : 0) - at) * (1 - Mathf.Exp(-rate * dt));

        private Vector3 Trail() => Vector3.up * ((_lag.At + _dip.At) * 0.8f) + new Vector3(-Soft(_swayRight.At, MostRight) * 0.003f, Soft(_swayDown.At, MostDown) * 0.0026f, 0);

        /// <summary>Forwards, up and in, then back, down and out, each arm against the other.</summary>
        private Place Pumping(GunPose body, int side)
        {
            float swing = -side * Mathf.Sin(body.Stride) * _walk, lift = swing > 0 ? swing * swing : 0;
            return new Place(0.235f - 0.075f * swing, -0.185f + 0.060f * swing + 0.030f * lift, 0.40f + 0.115f * swing, 0.35f + 0.02f * swing, -0.40f - 0.05f * swing, 0.10f + 0.08f * swing);
        }

        private void PlaceArm(Transform arm, int side, GunPose body, bool wanted)
        {
            float busy = side < 0 ? Mathf.Max(_climbs, _vaults) : _climbs;
            if (side == _wall) busy = Mathf.Max(busy, Mathf.InverseLerp(0.1f, 0.5f, _walls)); // the open hand is there instead
            float shown = _armsUp * (1 - busy);
            Show(arm, wanted && shown > 0.01f);
            if (!wanted || shown <= 0.01f) return;
            var at = Pumping(body, side);
            // In the air they go out for balance: up as they fall, and one a little higher than the other.
            float falls = Mathf.Clamp(-body.Rising * 0.007f, -0.035f, 0.075f), sways = Mathf.Sin(_breath * 5 + side) * 0.008f;
            at = Place.Mix(at, new Place(0.285f, -0.165f + falls + sways + side * 0.012f, 0.43f, 0.42f, -0.37f + falls * 0.5f, 0.12f), _airs);
            at = Place.Mix(at, side < 0 ? SlideFront : SlideBack, Mathf.Clamp01(_slides.At));
            at = Place.Mix(at, InDive, _dives);
            at = Place.Mix(at, OnBelly, _bellies);
            at = Place.Mix(Away, at, Mathf.SmoothStep(0, 1, shown)).Side(side);
            var trail = Trail();
            float twist = side * (12 - 10 * side * Mathf.Sin(body.Stride) * _walk * (1 - _airs));
            Reach(arm, at.Hand + trail, at.Elbow + trail, Quaternion.Euler(0, 0, twist));
            if (side > 0) RopeFrom = arm.position;
        }

        /// <summary>The palm nearest the wall slides along it.</summary>
        private void PlaceOnWall()
        {
            float on = Mathf.InverseLerp(0.1f, 0.6f, _walls);
            if (on <= 0.01f || _climbs > 0.01f || _vaults > 0.01f || _wall > 0 && _carries != null && !_carryBow.gameObject.activeSelf || _wall < 0 && _smacked < SmackTime) return;
            var arm = _wall < 0 ? _holdLeft : _holdRight;
            Show(arm, true);
            var at = Place.Mix(Away, AtWall, Mathf.SmoothStep(0, 1, on)).Side(_wall);
            float pats = Mathf.Sin(_breath * 11) * 0.012f;
            Reach(arm, at.Hand + new Vector3(0, pats, pats) + Trail(), at.Elbow + Trail(), Quaternion.Euler(0, 0, _wall * 78));
        }

        // ---------- What they're holding ----------

        /// <summary>Puts the pick-up in its hand. True if that's the left one, which is only for the bow.</summary>
        private bool Carry(ArmsPose pose, float dt)
        {
            string id = pose.Item?.Id;
            if (id != _carrying)
            {
                if (_carries) Show(_carries, false);
                _carrying = id;
                _carries = id == null ? null : Carried(pose);
                _takes = 0;
            }
            _takes = Mathf.Min(1, _takes + dt / 0.3f);
            _kick.Step(dt, 20, 0.6f);
            bool bow = id == "bow", shown = _carries && _climbs < 0.98f && pose.Aimed * (pose.Weapon != null && pose.Weapon.Scope ? 1 : 0) < 0.8f && !(bow && _smacked < SmackTime);
            Show(_carry, shown);
            Show(_bowArm, shown && bow);
            if (!shown) return bow;
            Show(_carries, true);
            Show(_carryHand, !bow);
            Show(_carryBow, bow);

            int side = bow ? -1 : 1;
            float aim = Mathf.SmoothStep(0, 1, pose.Aimed), swing = -side * Mathf.Sin(pose.Body.Stride) * _walk * (1 - aim), away = 1 - Mathf.SmoothStep(0, 1, _takes);
            var (at, turn, raised, raisedTurn) = Carriage(pose);
            at += new Vector3(-side * 0.035f * swing, 0.040f * swing, 0.075f * swing) + new Vector3(0, 0.03f, -0.02f) * _airs;
            turn += new Vector3(-9 * swing, 0, 0);
            at = Vector3.Lerp(at, new Vector3(side * InDive.Hand.x, InDive.Hand.y, InDive.Hand.z - 0.08f), Mathf.Max(_dives, _bellies) * (1 - aim));
            at = Vector3.Lerp(at, raised, aim) + Trail() * (1 - 0.7f * aim) + Vector3.back * _kick.At;
            at += new Vector3(side * 0.05f, -0.42f, -0.10f) * Mathf.Max(away, Mathf.SmoothStep(0, 1, _climbs));
            _carry.SetLocalPositionAndRotation(at, Quaternion.Slerp(Quaternion.Euler(turn), Quaternion.Euler(raisedTurn), aim) * Quaternion.Euler(-160 * _kick.At, 0, 0));
            if (bow) Reach(_bowArm, at + _carry.localRotation * Wrist, new Vector3(-0.33f, -0.44f, 0.06f), Quaternion.identity);
            RopeFrom = _carry.TransformPoint(0, 0.06f, pose.Weapon != null && pose.Weapon.Projectile == null ? 0.25f : 0);
            return bow;
        }

        /// <summary>Where each is carried and how it's turned, then the same while aiming.</summary>
        private static (Vector3 At, Vector3 Turn, Vector3 Raised, Vector3 RaisedTurn) Carriage(ArmsPose pose)
        {
            switch (pose.Item.Id)
            {
                case "bow": return (new Vector3(-0.23f, -0.21f, 0.50f), new Vector3(4, 10, 38), new Vector3(-0.09f, -0.12f, 0.58f), new Vector3(0, 0, 24));
                case "rope_spear": return (new Vector3(0.24f, -0.19f, 0.42f), new Vector3(-6, -5, 0), new Vector3(0.30f, -0.06f, 0.46f), new Vector3(2, -9, 0));
                case "pistol": return (new Vector3(0.19f, -0.20f, 0.46f), new Vector3(-4, -5, 0), new Vector3(0.0f, -0.145f, 0.46f), Vector3.zero);
                case "sniper": return (new Vector3(0.17f, -0.20f, 0.36f), new Vector3(-3, -5, 0), new Vector3(0.0f, -0.15f, 0.34f), Vector3.zero);
                default: return (new Vector3(0.23f, -0.20f, 0.46f), new Vector3(-8, -14, 0), new Vector3(0.23f, -0.20f, 0.46f), new Vector3(-8, -14, 0));
            }
        }

        /// <summary>The models are made to be seen from across a course, so in the hand they're smaller. And how far up the hand holds them.</summary>
        private static (float Size, float Up) Fit(string id) => id switch
        {
            "bow" => (0.55f, 0), "pistol" => (0.68f, 0), "rope_spear" => (0.72f, 0), "sniper" => (0.62f, 0),
            "banana" => (0.24f, 0.02f), "giant_fist" => (0.20f, 0.03f), "freeze_ray" => (0.27f, 0), "swap" => (0.24f, 0.035f), "balloons" => (0.34f, 0.02f),
            "air_horn" => (0.52f, 0.01f), _ => (0.26f, 0.03f)
        };

        private Transform Carried(ArmsPose pose)
        {
            string id = pose.Item.Id;
            if (_carried.TryGetValue(id, out var made)) return made;
            var model = Hand(pose.Weapon != null ? pose.Weapon.Model : HandsView.ModelOf(id));
            model.SetParent(_carry, false);
            var (size, up) = Fit(id);
            model.localScale *= size;
            model.localPosition = Vector3.up * up;
            return _carried[id] = model;
        }
    }
}
