using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using UnityEngine;
using Point = System.Numerics.Vector3;
using Turn = System.Numerics.Quaternion;

namespace FootRace
{
    /// <summary>
    /// Everyone who's gone limp in a race: takes their bones over from the animator, in a Jolt copy of the course,
    /// and hands them back smoothly when they get up. It hangs off the course, so it goes when the course does.
    /// </summary>
    public sealed class Tumbles : MonoBehaviour
    {
        private const float Tick = (float)CourseRun.Tick;
        private const float RiseTime = 0.35f, Cut = 2; // seconds to blend back, and metres that mean they were put somewhere else

        private sealed class One
        {
            public Racer Racer;
            public Transform Root;
            public Transform[] Bones;       // the ones Jolt moves
            public Transform[] Others;      // and the ones between, which keep still
            public Quaternion[] OthersRest;
            public Transform Spine;
            public LimpBody.Skeleton Skeleton;
            public LimpBody Body;
            public float Risen = 1;
            public Vector3 Hips, From;      // where they lay
            public Quaternion[] Lay, Goal;
        }

        private readonly List<One> _all = new List<One>();
        private readonly List<(Block Block, uint Id, bool Gone)> _moving = new List<(Block, uint, bool)>();
        private readonly List<(Block Block, uint Id)> _hammers = new List<(Block, uint)>();
        private CourseRun _run;
        private ModelLibrary _library;
        private JoltWorld _world;
        private uint _groups;
        private static bool _tried;

        public static Tumbles On(Transform course, CourseRun run, ModelLibrary library)
        {
            var made = course.gameObject.AddComponent<Tumbles>();
            made._run = run;
            made._library = library;
            return made;
        }

        /// <summary>How many are limp now.</summary>
        public int Down
        {
            get
            {
                int down = 0;
                foreach (var one in _all)
                    if (one.Body != null) down++;
                return down;
            }
        }

        public void Add(Racer racer, Animator animator)
        {
            var rest = _library.Original("runner").transform;
            var named = new Dictionary<string, Transform>();
            foreach (var t in animator.GetComponentsInChildren<Transform>(true)) named[t.name] = t;
            var resting = new Dictionary<string, Transform>();
            foreach (var t in rest.GetComponentsInChildren<Transform>(true)) resting[t.name] = t;
            float size = animator.transform.lossyScale.y / rest.lossyScale.y;
            Pose3 Rest(string bone)
            {
                var t = resting[bone];
                return new Pose3(Out(Quaternion.Inverse(rest.rotation) * (t.position - rest.position) * size), Out(Quaternion.Inverse(rest.rotation) * t.rotation));
            }
            var others = new[] { "Spine", "Shoulder.L", "Shoulder.R", "Hand.L", "Hand.R", "Foot.L", "Foot.R" };
            _all.Add(new One
            {
                Racer = racer, Root = animator.transform, Spine = named["Spine"],
                Bones = LimpBody.Bones.Select(b => named[b]).ToArray(),
                Others = others.Select(b => named[b]).ToArray(), OthersRest = others.Select(b => resting[b].localRotation).ToArray(),
                Skeleton = new LimpBody.Skeleton(Rest), Lay = new Quaternion[LimpBody.Bones.Count], Goal = new Quaternion[LimpBody.Bones.Count]
            });
        }

        /// <summary>Makes the Jolt course now, and the first time tries a fall in it, or the first knock of a race would hold it up.</summary>
        public void Ready()
        {
            if (_world == null) Build();
            if (_tried || _all.Count == 0) return;
            _tried = true;
            var body = new LimpBody(_world, _all[0].Skeleton, b => new Pose3(new Point(0, 500, 0) + _all[0].Skeleton.Start(b), Turn.Identity), Point.UnitZ, Point.UnitZ, _groups++);
            body.Follow(new Point(0, 500, 0), Point.UnitZ, true, Tick);
            _world.Step(Tick);
            body.Read();
            body.Bone(0, 1);
            body.Dispose();
        }

        /// <summary>After each tick of the race.</summary>
        public void Step()
        {
            foreach (var one in _all)
            {
                if (one.Racer.IsLimp && one.Body == null) Drop(one);
                else if (!one.Racer.IsLimp && one.Body != null) Rise(one);
            }
            if (Down == 0) return;
            Course(true);
            foreach (var one in _all)
            {
                if (one.Body == null) continue;
                if (one.Racer.Effects.Frozen > 0) one.Body.Hold();
                else one.Body.Follow(one.Racer.Position, one.Racer.Velocity, one.Racer.Velocity.Y != 0, Tick);
            }
            _world.Step(Tick);
            foreach (var one in _all)
                if (one.Body != null && one.Racer.Effects.Frozen <= 0) one.Body.Read();
        }

        private void Drop(One one)
        {
            if (_world == null) Build();
            if (Down == 0) Course(false);
            Pose3 Now(string bone)
            {
                var t = one.Bones[LimpBody.Bones.TakeWhile(b => b != bone).Count()];
                return new Pose3(Out(t.position), Out(t.rotation));
            }
            var v = one.Racer.Velocity;
            one.Body = new LimpBody(_world, one.Skeleton, Now, v, v, _groups++);
        }

        private static void Rise(One one)
        {
            for (int i = 0; i < one.Bones.Length; i++) one.Lay[i] = In(one.Body.Bone(i, 1).Rotation);
            one.Hips = In(one.Body.Bone(0, 1).Position);
            one.From = CourseView.ToUnity(one.Racer.Position);
            one.Risen = Vector3.Distance(one.Hips, one.From) > Cut ? 1 : 0;
            one.Body.Dispose();
            one.Body = null;
        }

        /// <summary>After the animators have run.</summary>
        public void Late(float part, float dt)
        {
            foreach (var one in _all)
            {
                if (one.Body != null) Lie(one, part);
                else if (one.Risen < 1) GetUp(one, dt);
            }
        }

        private static void Lie(One one, float part)
        {
            for (int i = 0; i < one.Others.Length; i++) one.Others[i].localRotation = one.OthersRest[i];
            Quaternion hips = In(one.Body.Bone(0, part).Rotation), chest = In(one.Body.Bone(1, part).Rotation);
            for (int i = 0; i < one.Bones.Length; i++)
            {
                var at = one.Body.Bone(i, part);
                one.Bones[i].SetPositionAndRotation(In(at.Position), In(at.Rotation));
                if (i == 0) one.Spine.rotation = Quaternion.Slerp(hips, chest, 0.5f);
            }
        }

        private static void GetUp(One one, float dt)
        {
            one.Risen = Mathf.Min(1, one.Risen + dt / RiseTime);
            if (Vector3.Distance(one.Root.position, one.From) > Cut + 3) one.Risen = 1; // put somewhere else
            float k = Mathf.SmoothStep(0, 1, one.Risen);
            var goal = one.Goal;
            for (int i = 0; i < goal.Length; i++) goal[i] = one.Bones[i].rotation;
            one.Bones[0].position = Vector3.Lerp(one.Hips + one.Root.position - one.From, one.Bones[0].position, k);
            for (int i = 0; i < goal.Length; i++) one.Bones[i].rotation = Quaternion.Slerp(one.Lay[i], goal[i], k);
        }

        // ---------- The course ----------

        private void Build()
        {
            _world = new JoltWorld(CharacterStats.Gravity);
            foreach (var b in _run.Blocks)
            {
                uint id = _world.AddBox(Middle(b), new Point((float)b.Width, (float)(b.Y - b.Bottom), (float)b.Length));
                if (b.Kind == PlatformKind.Sliding || b.Kind == PlatformKind.Crumbling || b.Is != null) _moving.Add((b, id, false));
                if (b.Kind == PlatformKind.Hammer) _hammers.Add((b, _world.AddBall(Head(b), Hazards.HammerRadius * Hazards.HammerScale(b.Plan.Width))));
            }
        }

        private static Point Middle(Block b) => new Point((float)b.X, (float)(b.Y + b.Bottom) / 2, (float)b.Z);
        private Point Head(Block b) => new Point((float)b.X, (float)b.Y, (float)b.Z) + Hazards.HammerHead(_run.Time, b.Phase, b.Plan.Width);

        /// <summary>Brings the moving parts to where they are now. They push, unless nobody has been there to push.</summary>
        private void Course(bool push)
        {
            for (int i = 0; i < _moving.Count; i++)
            {
                var (b, id, gone) = _moving[i];
                var at = Middle(b);
                if (b.IsGone) at.Y -= 1000; // fallen
                if (push && !gone && !b.IsGone) _world.Move(id, at, Tick);
                else _world.Put(id, at);
                _moving[i] = (b, id, b.IsGone);
            }
            foreach (var (b, id) in _hammers)
                if (push) _world.Move(id, Head(b), Tick);
                else _world.Put(id, Head(b));
        }

        private void OnDestroy()
        {
            foreach (var one in _all) one.Body?.Dispose();
            _world?.Dispose();
            _world = null;
        }

        private static Point Out(Vector3 v) => new Point(v.x, v.y, v.z);
        private static Turn Out(Quaternion q) => new Turn(q.x, q.y, q.z, q.w);
        private static Vector3 In(Point v) => new Vector3(v.X, v.Y, v.Z);
        private static Quaternion In(Turn q) => new Quaternion(q.X, q.Y, q.Z, q.W);
    }
}
