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
        public LassoThrow.Phase? Lasso; // being thrown, or null. A thrown spear's rope is the same
        public float Drawn;        // how far back the bow or spear is held, 0 to 1
        public bool Loaded;        // an arrow on the string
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

        private static readonly Vector3 BowWrist = new Vector3(-0.100f, -0.024f, -0.041f); // from the middle of hand_club, as guns.py prints it
        private Transform _swingerRight, _carry, _carryArm;
        private readonly Dictionary<string, Transform> _carried = new Dictionary<string, Transform>();
        private Transform _carries;
        private string _carrying;
        private float _airs, _dives, _bellies, _walls, _armsUp, _takes;
        private int _wall = 1;
        private Place _thrown;     // where the lasso has the right arm
        private float _throws;
        private Spring _kick;
        private BowModel _bow;
        private Place _pulled;     // where the bowstring has it
        private float _pulls, _draws, _wound;

        /// <summary>Where shots and ropes from the hand in view start.</summary>
        public Vector3 RopeFrom { get; private set; }

        /// <summary>How much smaller than life the hands are drawn.</summary>
        public float Small => _lens ? _lens.localScale.x : 1;

        private void BuildArms()
        {
            _swingerRight = Arm("arm_fist", true);
            _carry = new GameObject("Carry").transform;
            _carry.SetParent(_lens, false);
            _carryArm = Arm("arm_bare", false); // joins at the wrist, so the hand can turn without taking the arm with it
        }

        /// <summary>The arms only the courses use, which would otherwise still be out in the arena after one.</summary>
        private void PutArmsAway()
        {
            if (!_swingerRight) return;
            Show(_swingerRight, false);
            Show(_carry, false);
            Show(_carryArm, false);
        }

        /// <summary>For the courses, where there are arms in view instead of a gun. Call it instead of Draw.</summary>
        public void DrawArms(ArmsPose pose, float dt)
        {
            if (!_lens) Build();
            if (!_swingerRight) BuildArms();
            dt = Mathf.Min(dt, 0.05f);
            if (!_lens.gameObject.activeSelf) { _lens.gameObject.SetActive(true); _airs = _dives = _bellies = _walls = _armsUp = _runs = _throws = _pulls = _draws = _wound = 0; }
            if (_held != null) EndLook();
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
            Towards(ref _armsUp, _runs > 0.01f || flies || pose.Dives || pose.Belly || pose.Wall != 0 || body.Sliding || _smacked < SmackTime, _smacked < SmackTime ? 16 : 8, dt);
            if (pose.Wall != 0) _wall = pose.Wall;

            Lasso(pose.Lasso, dt);
            StepLook(pose.Aimed, dt);
            bool bow = Carry(pose, dt), swats = _smacked < SmackTime;
            Show(_clubArm, swats);
            Show(_clubAt, swats);
            if (swats) Swat(dt);
            bool holds = _carries != null;
            PlaceArm(_swinger, -1, body, !(holds && bow));
            PlaceArm(_swingerRight, 1, body, !swats && (!(holds && !bow) || _throws > 0.02f || _pulls > 0.02f));
            PlaceHolds();
            PlaceOnWall();
        }

        /// <summary>One of the player's shots went off.</summary>
        public void Kick(float hard) => _kick.Speed += hard;

        private static void Towards(ref float at, bool on, float rate, float dt) => at += ((on ? 1 : 0) - at) * (1 - Mathf.Exp(-rate * dt));

        private Vector3 Trail() => Vector3.up * ((_lag.At + _dip.At) * 0.8f) + new Vector3(-Soft(_swayRight.At, MostRight) * 0.003f, Soft(_swayDown.At, MostDown) * 0.0026f, 0);

        /// <summary>A loose fist goes from beside the hip, low and out, up and in to the chest, each arm against the other. It comes forwards lower than it goes
        /// back, so it rolls round instead of sliding along a line, and the elbow opens as it drops. motion.py's runs do the same from outside.</summary>
        private Place Pumping(GunPose body, int side)
        {
            float swing = -side * Mathf.Sin(body.Stride) * _walk, goes = -side * Mathf.Cos(body.Stride) * _walk, lift = swing > 0 ? swing * swing : 0;
            return new Place(0.235f - 0.085f * swing, -0.205f + 0.080f * swing + 0.030f * lift - 0.020f * goes, 0.39f + 0.125f * swing,
                0.36f + 0.015f * swing, -0.41f - 0.045f * swing - 0.010f * goes, 0.09f + 0.085f * swing);
        }

        private void PlaceArm(Transform arm, int side, GunPose body, bool wanted)
        {
            float busy = side < 0 ? Mathf.Max(_climbs, _vaults) : _climbs;
            if (side == _wall) busy = Mathf.Max(busy, Mathf.InverseLerp(0.1f, 0.5f, _walls)); // the open hand is there instead
            float throws = side > 0 ? Mathf.SmoothStep(0, 1, _throws) : 0, pulls = side > 0 ? Mathf.SmoothStep(0, 1, _pulls) : 0, shown = Mathf.Max(_armsUp * (1 - busy), Mathf.Max(throws, pulls));
            Show(arm, wanted && shown > 0.01f);
            if (!wanted || shown <= 0.01f) return;
            var at = Pumping(body, side);
            // In the air they go out for balance: up as they fall, and one a little higher than the other.
            float falls = Mathf.Clamp(-body.Rising * 0.007f, -0.035f, 0.075f), sways = Mathf.Sin(_breath * 5 + side) * 0.008f;
            at = Place.Mix(at, new Place(0.285f, -0.165f + falls + sways + side * 0.012f, 0.43f, 0.42f, -0.37f + falls * 0.5f, 0.12f), _airs);
            at = Place.Mix(at, side < 0 ? SlideFront : SlideBack, Mathf.Clamp01(_slides.At));
            at = Place.Mix(at, InDive, _dives);
            at = Place.Mix(at, OnBelly, _bellies);
            at = Place.Mix(Place.Mix(Away, at, Mathf.SmoothStep(0, 1, shown)), _thrown, throws);
            at = Place.Mix(at, _pulled, pulls).Side(side);
            var trail = Trail() * (1 - pulls); // the string has it, which has moved already
            float twist = side * (12 - 10 * side * Mathf.Sin(body.Stride) * _walk * (1 - _airs));
            Reach(arm, at.Hand + trail, at.Elbow + trail, Quaternion.Euler(0, 0, twist));
            if (side > 0) RopeFrom = arm.TransformPoint(0, 0.01f, 0.03f);
        }

        /// <summary>The right hand goes round overhead, snaps out after the rope, and hauls back once it has someone.</summary>
        private void Lasso(LassoThrow.Phase? phase, float dt)
        {
            _throws = Mathf.MoveTowards(_throws, phase != null ? 1 : 0, dt / (phase != null ? 0.07f : 0.22f));
            if (phase == null) return;
            _takes = 0; // whatever was in that hand comes back up afterwards
            float a = _breath * 15;
            var to = phase == LassoThrow.Phase.Winding ? new Place(0.27f + 0.035f * Mathf.Cos(a), -0.035f + 0.025f * Mathf.Sin(a), 0.47f, 0.40f, -0.36f, 0.24f)
                : phase == LassoThrow.Phase.Flying ? new Place(0.13f, -0.105f, 0.62f, 0.26f, -0.34f, 0.20f) : new Place(0.23f, -0.165f, 0.40f, 0.42f, -0.34f, 0.04f);
            _thrown = _throws < 0.3f && phase == LassoThrow.Phase.Winding ? to : Place.Mix(_thrown, to, 1 - Mathf.Exp(-24 * dt));
        }

        /// <summary>The palm nearest the wall slides along it.</summary>
        private void PlaceOnWall()
        {
            float on = Mathf.InverseLerp(0.1f, 0.6f, _walls);
            if (on <= 0.01f || _climbs > 0.01f || _vaults > 0.01f || _wall > 0 && (_carries != null && _carrying != "bow" || _pulls > 0.02f) || _wall < 0 && _carrying == "bow" || _wall > 0 && _smacked < SmackTime) return;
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
                EndLook();
                if (_carries) Show(_carries, false);
                _carrying = id;
                _carries = id == null ? null : Carried(pose);
                _takes = 0;
            }
            _takes = Mathf.Min(1, _takes + dt / 0.3f);
            _kick.Step(dt, 20, 0.6f);
            bool bow = id == "bow", shown = _carries && _climbs < 0.98f && pose.Aimed * (pose.Weapon != null && pose.Weapon.Scope ? 1 : 0) < 0.8f && !(!bow && _smacked < SmackTime);
            shown &= bow || _throws < 0.02f;
            Towards(ref _draws, pose.Drawn > 0, pose.Drawn > 0 ? 16 : 6, dt);
            _wound = pose.Drawn > 0 ? pose.Drawn : Mathf.MoveTowards(_wound, 0, dt * 5);
            _pulls = Mathf.MoveTowards(_pulls, bow && shown && pose.Drawn > 0 ? 1 : 0, dt / (pose.Drawn > 0 ? 0.10f : 0.24f));
            Show(_carry, shown);
            Show(_carryArm, shown);
            if (!shown || _kick.Speed > 0.2f) EndLook(); // it's gone, or gone off
            if (!shown) return bow;
            Show(_carries, true);

            int side = bow ? -1 : 1;
            float aim = Mathf.Max(Mathf.SmoothStep(0, 1, pose.Aimed), _draws), swing = -side * Mathf.Sin(pose.Body.Stride) * _walk * (1 - aim), away = 1 - Mathf.SmoothStep(0, 1, _takes);
            var (at, turn, raised, raisedTurn) = Carriage(pose);
            at += new Vector3(-side * 0.035f * swing, 0.040f * swing, 0.075f * swing) + new Vector3(0, 0.03f, -0.02f) * _airs;
            turn += new Vector3(-9 * swing, 0, 0);
            at = Vector3.Lerp(at, new Vector3(side * InDive.Hand.x, InDive.Hand.y, InDive.Hand.z - 0.08f), Mathf.Max(_dives, _bellies) * (1 - aim));
            at = Vector3.Lerp(at, raised, aim) + Trail() * (1 - 0.7f * aim) + Vector3.back * _kick.At;
            if (_draws > 0.001f)
            {
                // It comes in a little as it's drawn, and strains once it's all the way back.
                float back = Mathf.SmoothStep(0, 1, _wound), full = Mathf.InverseLerp(0.9f, 1, _wound) * 0.0016f;
                at += (bow ? new Vector3(0, 0, 0.05f) : new Vector3(0.01f, 0.03f, -0.17f)) * back + new Vector3(Mathf.Sin(_breath * 47), Mathf.Sin(_breath * 39 + 1), 0) * full;
                if (!bow) raisedTurn += new Vector3(-5, 4, 0) * back;
            }
            at += new Vector3(side * 0.05f, -0.42f, -0.10f) * Mathf.Max(away, Mathf.SmoothStep(0, 1, _climbs));
            var turned = Quaternion.Slerp(Quaternion.Euler(turn), Quaternion.Euler(raisedTurn), aim) * Quaternion.Euler(-160 * _kick.At, 0, 0);
            if (_look != null) Looked(_lookBox.center, ref at, ref turned);
            _carry.SetLocalPositionAndRotation(at, turned);
            var wrist = at + _carry.localRotation * (bow ? BowWrist : Grip.Of(id).Wrist);
            Reach(_carryArm, wrist, new Vector3(side * 0.34f, -0.45f, 0.05f) + (wrist - new Vector3(side * 0.26f, -0.24f, 0.44f)) * 0.35f, Quaternion.identity);
            if (_look != null)
            {
                // The arm goes round with it instead of staying where it was.
                var was = (_carryArm.localRotation * Vector3.back).normalized;
                var straight = ArmFrom(wrist, _carry.localRotation * BarWay, wrist + was);
                Reach(_carryArm, wrist, wrist + Vector3.Slerp(was, straight, LookShare), Quaternion.identity);
            }
            if (_throws < 0.02f) RopeFrom = _carry.TransformPoint(0, 0.06f, pose.Weapon != null && pose.Weapon.Projectile == null ? 0.25f : 0);
            if (!bow) return false;
            // The string is pulled from in front of the bow to the chin, with the fist round it.
            _bow.Pull(pose.Drawn, pose.Loaded, dt);
            if (pose.Drawn > 0)
            {
                var nock = _lens.InverseTransformPoint(_bow.Nock);
                _pulled = new Place { Hand = nock, Elbow = new Vector3(0.40f, nock.y - 0.10f, nock.z - 0.30f) };
            }
            else _pulled.Hand += new Vector3(0.25f, 0.02f, -0.45f) * (dt * _pulls); // flicks back as the arrow goes
            return true;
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
                default: return (new Vector3(0.22f, -0.165f, 0.47f), new Vector3(-8, -14, 0), new Vector3(0.22f, -0.165f, 0.47f), new Vector3(-8, -14, 0));
            }
        }

        private Transform Carried(ArmsPose pose)
        {
            string id = pose.Item.Id;
            if (_carried.TryGetValue(id, out var made)) return made;
            made = Grip.Of(id).Build(pose.Weapon != null ? pose.Weapon.Model : HandsView.ModelOf(id), Hand);
            made.SetParent(_carry, false);
            if (id == "bow") _bow = new BowModel(made.GetChild(0), Library, Hand);
            return _carried[id] = made;
        }
    }
}
