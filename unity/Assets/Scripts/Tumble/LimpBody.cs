using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace
{
    /// <summary>Where a bone is.</summary>
    public readonly struct Pose3
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;

        public Pose3(Vector3 position, Quaternion rotation)
        {
            Position = position;
            Rotation = rotation;
        }

        public Vector3 Out(Vector3 local) => Position + Vector3.Transform(local, Rotation);
        public Vector3 In(Vector3 world) => Vector3.Transform(world - Position, Quaternion.Conjugate(Rotation));
        public Pose3 Times(Pose3 local) => new Pose3(Out(local.Position), Quaternion.Normalize(Rotation * local.Rotation));
        public Pose3 Inverse() => new Pose3(Vector3.Transform(-Position, Quaternion.Conjugate(Rotation)), Quaternion.Conjugate(Rotation));
    }

    /// <summary>
    /// A runner gone limp: a Jolt body for each main bone, held together by joints that bend the way people do. It's only for show.
    /// Where the runner really is comes from Race, and the body is pulled along with it. Jolt has no left or right hand,
    /// so Unity's coordinates go straight in.
    /// </summary>
    public sealed class LimpBody : IDisposable
    {
        private const float Friction = 0.7f, Bounce = 0.15f, AirDrag = 0.1f, SpinDrag = 0.6f, FastestSpin = 25;
        private const float Pull = 45, Match = 9, MostPull = 140; // how hard it's drawn to where the runner really is
        private const float LyingHeight = 0.3f, FarUp = 0.6f, TooFar = 2.5f;
        private const float Topple = 0.55f, LeastTopple = 2.5f, MostTopple = 8;

        private sealed class Part
        {
            public string Bone, End;       // the bone, and the one its far end is at
            public int Parent = -1;
            public float Beyond;           // how far past that, or up from the bone if there's no End
            public float Radius, Kilograms;
            public Vector3 Bends;          // the way it bends
            public float Middle, Bend, Side, Twist, Stiff; // degrees: the middle of its bending, then how far each way. Stiff is newton metres
        }

        private static readonly Part[] Parts = Build();

        private static Part[] Build()
        {
            var ahead = Vector3.UnitZ;
            var list = new List<Part>
            {
                new Part { Bone = "Hips", Beyond = 0.06f, Radius = 0.16f, Kilograms = 9 },
                new Part { Bone = "Chest", End = "Head", Parent = 0, Radius = 0.17f, Kilograms = 10, Bends = ahead, Middle = 10, Bend = 35, Side = 22, Twist = 30, Stiff = 6 },
                new Part { Bone = "Head", Beyond = 0.58f, Parent = 1, Radius = 0.29f, Kilograms = 5, Bends = ahead, Middle = 5, Bend = 40, Side = 32, Twist = 50, Stiff = 4 }
            };
            foreach (string side in new[] { ".L", ".R" })
            {
                int first = list.Count;
                list.Add(new Part { Bone = "UpperArm" + side, End = "LowerArm" + side, Parent = 1, Radius = 0.06f, Kilograms = 1.8f, Bends = ahead, Middle = 25, Bend = 80, Side = 75, Twist = 50, Stiff = 0.8f });
                list.Add(new Part { Bone = "LowerArm" + side, End = "Hand" + side, Beyond = 0.08f, Parent = first, Radius = 0.06f, Kilograms = 1.4f, Bends = ahead, Middle = 62, Bend = 66, Side = 5, Twist = 35, Stiff = 0.5f });
                list.Add(new Part { Bone = "UpperLeg" + side, End = "LowerLeg" + side, Parent = 0, Radius = 0.085f, Kilograms = 3.5f, Bends = ahead, Middle = 35, Bend = 60, Side = 28, Twist = 20, Stiff = 1.5f });
                list.Add(new Part { Bone = "LowerLeg" + side, End = "Foot" + side, Beyond = 0.05f, Parent = first + 2, Radius = 0.08f, Kilograms = 2.8f, Bends = -ahead, Middle = 60, Bend = 64, Side = 4, Twist = 10, Stiff = 1 });
            }
            return list.ToArray();
        }

        /// <summary>The bones that move, parents first.</summary>
        public static IReadOnlyList<string> Bones { get; } = Array.ConvertAll(Parts, p => p.Bone);

        /// <summary>A runner's bones standing at 0 and facing +Z, before any animation, so every body knows its size and its joints.</summary>
        public sealed class Skeleton
        {
            internal readonly Pose3[] Middle = new Pose3[Parts.Length]; // of each body, its length along Y
            internal readonly Pose3[] Bone = new Pose3[Parts.Length];   // seen from the body
            internal readonly Vector3[] Joint = new Vector3[Parts.Length];
            internal readonly float[] HalfLength = new float[Parts.Length];

            /// <summary>Where a bone is while standing.</summary>
            public Vector3 Start(string bone) => Joint[Array.FindIndex(Parts, p => p.Bone == bone)];

            public Skeleton(Func<string, Pose3> rest)
            {
                for (int i = 0; i < Parts.Length; i++)
                {
                    var p = Parts[i];
                    var bone = rest(p.Bone);
                    var from = bone.Position;
                    var way = p.End == null ? Vector3.UnitY : Vector3.Normalize(rest(p.End).Position - from);
                    var to = (p.End == null ? from : rest(p.End).Position) + way * p.Beyond;
                    Joint[i] = from;
                    Middle[i] = new Pose3((from + to) / 2, Between(Vector3.UnitY, way));
                    Bone[i] = Middle[i].Inverse().Times(bone);
                    HalfLength[i] = Math.Max(0, (to - from).Length() / 2 - (p.End == null ? p.Radius : p.Radius / 2));
                }
            }
        }

        private readonly JoltWorld _world;
        private readonly Skeleton _skeleton;
        private readonly uint[] _ids = new uint[Parts.Length];
        private readonly IntPtr[] _bodies = new IntPtr[Parts.Length];
        private readonly List<IntPtr> _joints = new List<IntPtr>();
        private readonly Pose3[] _before = new Pose3[Parts.Length], _now = new Pose3[Parts.Length];
        private bool _gone;

        /// <summary>From where its bones are now. push is the velocity that knocked it over.</summary>
        public LimpBody(JoltWorld world, Skeleton skeleton, Func<string, Pose3> bones, Vector3 velocity, Vector3 push, uint group)
        {
            _world = world;
            _skeleton = skeleton;
            var filter = Jolt.JPH_GroupFilterTable_Create((uint)Parts.Length);
            for (int i = 0; i < Parts.Length; i++)
                for (int j = 0; j < i; j++)
                    if (Parts[i].Parent == j || Parts[i].Parent == Parts[j].Parent || (i > 2 && j == 2 && Parts[i].Parent == 1)) Jolt.JPH_GroupFilterTable_DisableCollision(filter, (uint)i, (uint)j);

            var flat = new Vector3(push.X, 0, push.Z);
            var spin = flat.Length() < 0.5f ? Vector3.Zero : Vector3.Cross(Vector3.UnitY, Vector3.Normalize(flat)) * Math.Clamp(flat.Length() * Topple, LeastTopple, MostTopple);
            var middle = bones(Parts[0].Bone).Position;
            for (int i = 0; i < Parts.Length; i++)
            {
                var p = Parts[i];
                _now[i] = _before[i] = bones(p.Bone).Times(skeleton.Bone[i].Inverse());
                var shape = skeleton.HalfLength[i] < 0.02f ? Jolt.JPH_SphereShape_Create(p.Radius) : Jolt.JPH_CapsuleShape_Create(skeleton.HalfLength[i], p.Radius);
                var settings = Jolt.JPH_BodyCreationSettings_Create3(shape, _now[i].Position, _now[i].Rotation, Jolt.Motion.Dynamic, JoltWorld.Limbs);
                Jolt.JPH_BodyCreationSettings_SetFriction(settings, Friction);
                Jolt.JPH_BodyCreationSettings_SetRestitution(settings, Bounce);
                Jolt.JPH_BodyCreationSettings_SetLinearDamping(settings, AirDrag);
                Jolt.JPH_BodyCreationSettings_SetAngularDamping(settings, SpinDrag);
                Jolt.JPH_BodyCreationSettings_SetMaxAngularVelocity(settings, FastestSpin);
                Jolt.JPH_BodyCreationSettings_SetMotionQuality(settings, 1); // never through a thin platform
                Jolt.JPH_BodyCreationSettings_SetOverrideMassProperties(settings, 1);
                Jolt.JPH_BodyCreationSettings_SetMassPropertiesOverride(settings, new Jolt.Mass { Kilograms = p.Kilograms });
                Jolt.JPH_BodyCreationSettings_SetCollisionGroup(settings, new Jolt.Group { Filter = filter, Id = group, Part = (uint)i });
                _bodies[i] = Jolt.JPH_BodyInterface_CreateBody(world.Bodies, settings);
                _ids[i] = Jolt.JPH_Body_GetID(_bodies[i]);
                Jolt.JPH_BodyInterface_AddBody(world.Bodies, _ids[i], 0);
                Jolt.JPH_BodyInterface_SetLinearAndAngularVelocity(world.Bodies, _ids[i], velocity + Vector3.Cross(spin, _now[i].Position - middle), spin);
                Jolt.JPH_BodyCreationSettings_Destroy(settings);
                Jolt.JPH_Shape_Destroy(shape);
            }
            Jolt.JPH_GroupFilter_Destroy(filter); // the bodies keep it
            for (int i = 1; i < Parts.Length; i++) Join(i);
        }

        private void Join(int i)
        {
            var p = Parts[i];
            Pose3 parent = _skeleton.Middle[p.Parent], child = _skeleton.Middle[i];
            var way = Vector3.Transform(Vector3.UnitY, child.Rotation);
            var hinge = Vector3.Normalize(Vector3.Cross(way, p.Bends));
            var middle = Vector3.Transform(way, Quaternion.CreateFromAxisAngle(hinge, Radians(p.Middle)));
            Vector3 Turn(Pose3 of, Vector3 v) => Vector3.Transform(v, Quaternion.Conjugate(of.Rotation));

            Jolt.JPH_SwingTwistConstraintSettings_Init(out var s);
            s.Space = 0;
            s.Position1 = parent.In(_skeleton.Joint[i]);
            s.Twist1 = Turn(parent, middle);
            s.Plane1 = Turn(parent, hinge);
            s.Position2 = child.In(_skeleton.Joint[i]);
            s.Twist2 = Turn(child, way);
            s.Plane2 = Turn(child, hinge);
            s.NormalHalfCone = Radians(p.Bend); // turning about the hinge, whatever the names suggest
            s.PlaneHalfCone = Radians(p.Side);
            s.TwistMin = -Radians(p.Twist);
            s.TwistMax = Radians(p.Twist);
            s.FrictionTorque = p.Stiff;
            var joint = Jolt.JPH_SwingTwistConstraint_Create(s, _bodies[p.Parent], _bodies[i]);
            Jolt.JPH_PhysicsSystem_AddConstraint(_world.System, joint);
            _joints.Add(joint);
        }

        /// <summary>Call before the world's step, with where the runner really is and how fast they're going.</summary>
        public void Follow(Vector3 feet, Vector3 velocity, bool airborne, float time)
        {
            Array.Copy(_now, _before, _now.Length);
            var off = feet + Vector3.UnitY * LyingHeight - _now[0].Position;
            if (off.Length() > TooFar)
            {
                for (int i = 0; i < Parts.Length; i++)
                {
                    _before[i] = _now[i] = new Pose3(_now[i].Position + off, _now[i].Rotation);
                    Jolt.JPH_BodyInterface_SetPosition(_world.Bodies, _ids[i], _now[i].Position, 0);
                }
                off = Vector3.Zero;
            }
            Jolt.JPH_BodyInterface_GetLinearVelocity(_world.Bodies, _ids[0], out var hips);
            var pull = off * Pull + (velocity - hips) * Match;
            if (!airborne) pull.Y = Math.Abs(off.Y) > FarUp ? off.Y * Pull : 0; // on the ground, weight does it
            if (pull.Length() > MostPull) pull *= MostPull / pull.Length();
            foreach (uint id in _ids) Jolt.JPH_BodyInterface_AddLinearVelocity(_world.Bodies, id, pull * time);
        }

        /// <summary>Frozen: call instead of Follow and Read, and nothing moves.</summary>
        public void Hold()
        {
            var none = Vector3.Zero;
            for (int i = 0; i < Parts.Length; i++)
            {
                _before[i] = _now[i];
                Jolt.JPH_BodyInterface_SetPositionAndRotation(_world.Bodies, _ids[i], _now[i].Position, _now[i].Rotation, 0);
                Jolt.JPH_BodyInterface_SetLinearAndAngularVelocity(_world.Bodies, _ids[i], none, none);
            }
        }

        /// <summary>Call after the world's step.</summary>
        public void Read()
        {
            for (int i = 0; i < Parts.Length; i++)
            {
                Jolt.JPH_BodyInterface_GetPositionAndRotation(_world.Bodies, _ids[i], out var at, out var turn);
                _now[i] = new Pose3(at, turn);
            }
        }

        /// <summary>Where a bone is between the last two steps. The numbers are those of Bones.</summary>
        public Pose3 Bone(int i, float part) =>
            new Pose3(Vector3.Lerp(_before[i].Position, _now[i].Position, part), Quaternion.Slerp(_before[i].Rotation, _now[i].Rotation, part)).Times(_skeleton.Bone[i]);

        public void Dispose()
        {
            if (_gone) return;
            _gone = true;
            foreach (var joint in _joints)
            {
                Jolt.JPH_PhysicsSystem_RemoveConstraint(_world.System, joint);
                Jolt.JPH_Constraint_Destroy(joint);
            }
            foreach (uint id in _ids) Jolt.JPH_BodyInterface_RemoveAndDestroyBody(_world.Bodies, id);
        }

        private static float Radians(float degrees) => degrees * (float)Math.PI / 180;

        private static Quaternion Between(Vector3 a, Vector3 b)
        {
            float dot = Vector3.Dot(a, b);
            if (dot < -0.9999f) return Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)Math.PI);
            return Quaternion.Normalize(new Quaternion(Vector3.Cross(a, b), 1 + dot));
        }
    }
}
