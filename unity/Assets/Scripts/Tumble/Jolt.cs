using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace FootRace
{
    /// <summary>The few functions used from joltc, the C version of Jolt Physics. See Assets/Plugins/Jolt.</summary>
    internal static class Jolt
    {
        private const string Library = "joltc";

        public enum Motion { Static, Kinematic, Dynamic }

        [StructLayout(LayoutKind.Sequential)]
        public struct SystemSettings
        {
            public uint MaxBodies, BodyMutexes, MaxBodyPairs, MaxContacts, Padding;
            public IntPtr BroadLayers, LayerPairs, LayerVsBroad;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Threads
        {
            public uint MaxJobs, MaxBarriers;
            public int Count;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Group
        {
            public IntPtr Filter;
            public uint Id, Part;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Motor
        {
            public int SpringMode;
            public float Frequency, Damping, MinForce, MaxForce, MinTorque, MaxTorque;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct ConstraintSettings
        {
            public byte Enabled;
            public uint Priority, VelocitySteps, PositionSteps;
            public float DrawSize;
            public ulong UserData;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SwingTwist
        {
            public ConstraintSettings Base;
            public int Space; // 0: relative to each body's centre of mass
            public Vector3 Position1, Twist1, Plane1, Position2, Twist2, Plane2;
            public int SwingType;
            public float NormalHalfCone, PlaneHalfCone, TwistMin, TwistMax, FrictionTorque;
            public Motor SwingMotor, TwistMotor;
        }

        [DllImport(Library)] public static extern void JPH_RegisterDefaultAllocator();
        [DllImport(Library)] public static extern void JPH_CreateFactory();
        [DllImport(Library)] public static extern void JPH_RegisterTypes();
        [DllImport(Library)] public static extern IntPtr JPH_JobSystemThreadPool_Create(in Threads threads);
        [DllImport(Library)] public static extern void JPH_JobSystem_Destroy(IntPtr jobs);
        [DllImport(Library)] public static extern IntPtr JPH_TempAllocator_CreateDefault();
        [DllImport(Library)] public static extern void JPH_TempAllocator_Destroy(IntPtr allocator);

        [DllImport(Library)] public static extern IntPtr JPH_BroadPhaseLayerInterfaceTable_Create(uint layers, uint broadLayers);
        [DllImport(Library)] public static extern void JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(IntPtr table, uint layer, byte broadLayer);
        [DllImport(Library)] public static extern IntPtr JPH_ObjectLayerPairFilterTable_Create(uint layers);
        [DllImport(Library)] public static extern void JPH_ObjectLayerPairFilterTable_EnableCollision(IntPtr table, uint a, uint b);
        [DllImport(Library)] public static extern IntPtr JPH_ObjectVsBroadPhaseLayerFilterTable_Create(IntPtr broadLayers, uint broadCount, IntPtr pairs, uint layers);
        [DllImport(Library)] public static extern IntPtr JPH_GroupFilterTable_Create(uint parts);
        [DllImport(Library)] public static extern void JPH_GroupFilterTable_DisableCollision(IntPtr table, uint a, uint b);
        [DllImport(Library)] public static extern void JPH_GroupFilter_Destroy(IntPtr filter);

        [DllImport(Library)] public static extern IntPtr JPH_PhysicsSystem_Create(in SystemSettings settings);
        [DllImport(Library)] public static extern void JPH_PhysicsSystem_Destroy(IntPtr system);
        [DllImport(Library)] public static extern void JPH_PhysicsSystem_SetGravity(IntPtr system, in Vector3 gravity);
        [DllImport(Library)] public static extern int JPH_PhysicsSystem_Update(IntPtr system, float time, int steps, IntPtr allocator, IntPtr jobs);
        [DllImport(Library)] public static extern IntPtr JPH_PhysicsSystem_GetBodyInterface(IntPtr system);
        [DllImport(Library)] public static extern uint JPH_PhysicsSystem_GetNumBodies(IntPtr system);
        [DllImport(Library)] public static extern void JPH_PhysicsSystem_AddConstraint(IntPtr system, IntPtr constraint);
        [DllImport(Library)] public static extern void JPH_PhysicsSystem_RemoveConstraint(IntPtr system, IntPtr constraint);

        [DllImport(Library)] public static extern IntPtr JPH_BoxShape_Create(in Vector3 half, float rounding);
        [DllImport(Library)] public static extern IntPtr JPH_SphereShape_Create(float radius);
        [DllImport(Library)] public static extern IntPtr JPH_CapsuleShape_Create(float halfHeight, float radius);
        [DllImport(Library)] public static extern void JPH_Shape_Destroy(IntPtr shape);

        [DllImport(Library)] public static extern IntPtr JPH_BodyCreationSettings_Create3(IntPtr shape, in Vector3 position, in Quaternion rotation, Motion motion, uint layer);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_Destroy(IntPtr settings);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_SetFriction(IntPtr settings, float value);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_SetRestitution(IntPtr settings, float value);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_SetLinearDamping(IntPtr settings, float value);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_SetAngularDamping(IntPtr settings, float value);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_SetMaxAngularVelocity(IntPtr settings, float value);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_SetMotionQuality(IntPtr settings, int quality);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_SetOverrideMassProperties(IntPtr settings, int which);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_SetMassPropertiesOverride(IntPtr settings, in Mass mass);
        [DllImport(Library)] public static extern void JPH_BodyCreationSettings_SetCollisionGroup(IntPtr settings, in Group group);

        [StructLayout(LayoutKind.Sequential)]
        public struct Mass
        {
            public float Kilograms;
            public Matrix4x4 Inertia; // worked out from the shape
        }

        [DllImport(Library)] public static extern IntPtr JPH_BodyInterface_CreateBody(IntPtr bodies, IntPtr settings);
        [DllImport(Library)] public static extern void JPH_BodyInterface_AddBody(IntPtr bodies, uint id, int asleep);
        [DllImport(Library)] public static extern void JPH_BodyInterface_RemoveAndDestroyBody(IntPtr bodies, uint id);
        [DllImport(Library)] public static extern void JPH_BodyInterface_SetPosition(IntPtr bodies, uint id, in Vector3 position, int asleep);
        [DllImport(Library)] public static extern void JPH_BodyInterface_SetPositionAndRotation(IntPtr bodies, uint id, in Vector3 position, in Quaternion rotation, int asleep);
        [DllImport(Library)] public static extern void JPH_BodyInterface_GetPositionAndRotation(IntPtr bodies, uint id, out Vector3 position, out Quaternion rotation);
        [DllImport(Library)] public static extern void JPH_BodyInterface_MoveKinematic(IntPtr bodies, uint id, in Vector3 position, in Quaternion rotation, float time);
        [DllImport(Library)] public static extern void JPH_BodyInterface_SetLinearAndAngularVelocity(IntPtr bodies, uint id, in Vector3 linear, in Vector3 angular);
        [DllImport(Library)] public static extern void JPH_BodyInterface_GetLinearVelocity(IntPtr bodies, uint id, out Vector3 velocity);
        [DllImport(Library)] public static extern void JPH_BodyInterface_AddLinearVelocity(IntPtr bodies, uint id, in Vector3 velocity);
        [DllImport(Library)] public static extern uint JPH_Body_GetID(IntPtr body);

        [DllImport(Library)] public static extern void JPH_SwingTwistConstraintSettings_Init(out SwingTwist settings);
        [DllImport(Library)] public static extern IntPtr JPH_SwingTwistConstraint_Create(in SwingTwist settings, IntPtr body1, IntPtr body2);
        [DllImport(Library)] public static extern void JPH_Constraint_Destroy(IntPtr constraint);
    }

    /// <summary>A Jolt world: a course made of boxes, with limp bodies in it. Dispose it, because Jolt's memory isn't C#'s.</summary>
    public sealed class JoltWorld : IDisposable
    {
        internal const uint Still = 0, Limbs = 1;
        private const int Asleep = 1, Substeps = 3; // so joints hold when they hit the ground
        private static bool _ready;

        internal readonly IntPtr System, Bodies;
        private readonly IntPtr _jobs, _memory;
        private bool _gone;

        public JoltWorld(float gravity)
        {
            if (!_ready)
            {
                Jolt.JPH_RegisterDefaultAllocator();
                Jolt.JPH_CreateFactory();
                Jolt.JPH_RegisterTypes();
                _ready = true;
            }
            _jobs = Jolt.JPH_JobSystemThreadPool_Create(new Jolt.Threads { Count = 1 }); // a few bodies need no more
            _memory = Jolt.JPH_TempAllocator_CreateDefault();
            var broad = Jolt.JPH_BroadPhaseLayerInterfaceTable_Create(2, 2);
            Jolt.JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(broad, Still, 0);
            Jolt.JPH_BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(broad, Limbs, 1);
            var pairs = Jolt.JPH_ObjectLayerPairFilterTable_Create(2);
            Jolt.JPH_ObjectLayerPairFilterTable_EnableCollision(pairs, Still, Limbs);
            Jolt.JPH_ObjectLayerPairFilterTable_EnableCollision(pairs, Limbs, Limbs);
            // The system takes these three with it when it's destroyed.
            System = Jolt.JPH_PhysicsSystem_Create(new Jolt.SystemSettings
            {
                MaxBodies = 2048, MaxBodyPairs = 4096, MaxContacts = 2048,
                BroadLayers = broad, LayerPairs = pairs, LayerVsBroad = Jolt.JPH_ObjectVsBroadPhaseLayerFilterTable_Create(broad, 2, pairs, 2)
            });
            Bodies = Jolt.JPH_PhysicsSystem_GetBodyInterface(System);
            Jolt.JPH_PhysicsSystem_SetGravity(System, new Vector3(0, -gravity, 0));
        }

        public int Count => (int)Jolt.JPH_PhysicsSystem_GetNumBodies(System);

        /// <summary>Something limbs hit but can't move. It can be moved itself.</summary>
        public uint AddBox(Vector3 middle, Vector3 size) => AddFixed(Jolt.JPH_BoxShape_Create(size / 2, Math.Min(0.05f, Math.Min(size.X, Math.Min(size.Y, size.Z)) / 4)), middle);
        public uint AddBall(Vector3 middle, float radius) => AddFixed(Jolt.JPH_SphereShape_Create(radius), middle);

        private uint AddFixed(IntPtr shape, Vector3 at)
        {
            var settings = Jolt.JPH_BodyCreationSettings_Create3(shape, at, Quaternion.Identity, Jolt.Motion.Kinematic, Still);
            Jolt.JPH_BodyCreationSettings_SetFriction(settings, 0.8f);
            uint id = Jolt.JPH_Body_GetID(Jolt.JPH_BodyInterface_CreateBody(Bodies, settings));
            Jolt.JPH_BodyInterface_AddBody(Bodies, id, Asleep);
            Jolt.JPH_BodyCreationSettings_Destroy(settings);
            Jolt.JPH_Shape_Destroy(shape); // the body keeps its own hold on it
            return id;
        }

        /// <summary>Moves it there during the next step, pushing what's in the way.</summary>
        public void Move(uint id, Vector3 to, float time) => Jolt.JPH_BodyInterface_MoveKinematic(Bodies, id, to, Quaternion.Identity, time);
        public void Put(uint id, Vector3 at) => Jolt.JPH_BodyInterface_SetPosition(Bodies, id, at, Asleep);

        public void Step(float time)
        {
            int error = Jolt.JPH_PhysicsSystem_Update(System, time, Substeps, _memory, _jobs);
            if (error != 0) throw new InvalidOperationException($"Jolt ran out of room ({error}).");
        }

        public void Dispose()
        {
            if (_gone) return;
            _gone = true;
            Jolt.JPH_PhysicsSystem_Destroy(System);
            Jolt.JPH_JobSystem_Destroy(_jobs);
            Jolt.JPH_TempAllocator_Destroy(_memory);
        }
    }
}
