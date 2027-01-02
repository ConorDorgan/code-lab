using System.Linq;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// The fingers and wrist of an empty hand in first person, on springs: each finger gets where it's told a little after the last, and the wrist trails behind
    /// the arm and swings past. The bones are arm_loose in art/scripts/guns.py. Which way they bend is read off the model, so it works for both hands.
    /// </summary>
    public sealed class LooseHand
    {
        private const float Rest = 0.36f;                 // how closed the model itself is, from flat to a fist
        private const float MostBend = 32, MostTurn = 22; // degrees at the wrist
        private static readonly Vector3 Flat = new Vector3(-4, 5, 4), Fist = new Vector3(80, 98, 58);
        private static readonly Vector3[] Model = { new Vector3(25, 34, 22), new Vector3(28, 36, 23), new Vector3(32, 40, 26), new Vector3(38, 44, 28) }; // LOOSE in guns.py
        private static readonly Vector3 ThumbFlat = new Vector3(-4, -2, -2), ThumbFist = new Vector3(22, 40, 42);

        private static readonly float[] Tips = { 0.027f, 0.028f, 0.028f, 0.024f, 0.035f }; // how long the last bones are

        /// <summary>Balls that fill the palm, the root of the thumb and the wrist to within a few millimetres of the skin, from the Palm bone. w is how big.</summary>
        public static readonly Vector4[] Flesh =
        {
            new Vector4(0.002f, -0.004f, -0.004f, 0.044f), new Vector4(0.006f, 0.079f, -0.004f, 0.028f), new Vector4(-0.005f, -0.068f, -0.004f, 0.037f), new Vector4(0.011f, 0.085f, -0.035f, 0.028f),
            new Vector4(-0.005f, 0.035f, 0.010f, 0.039f), new Vector4(-0.008f, 0.101f, 0.035f, 0.026f), new Vector4(0.005f, 0.034f, -0.021f, 0.036f), new Vector4(0.013f, 0.108f, -0.020f, 0.026f),
            new Vector4(-0.003f, -0.008f, 0.010f, 0.041f), new Vector4(0.003f, 0.120f, 0.016f, 0.027f), new Vector4(-0.016f, 0.028f, 0.021f, 0.038f), new Vector4(0.003f, -0.040f, -0.001f, 0.044f),
            new Vector4(-0.015f, 0.060f, 0.030f, 0.030f)
        };

        private sealed class Joint
        {
            public Transform Bone;
            public Quaternion Was;
            public Vector3 Axis; // it closes round this, in its parent's space
        }

        private readonly Joint[][] _fingers; // from the forefinger, and the thumb last
        private readonly (Vector3 Axis, float Out)[] _spread; // round what each finger is spread in the model, and how many degrees
        private readonly Joint _palm;
        private readonly Vector3 _sideways;  // the wrist turns round this
        private readonly float[] _at, _speed = new float[5];
        private readonly Vector3[] _tips;    // the end of each finger, from its last bone
        private readonly float[] _goal = new float[5]; // how closed HandFit wants each of them, or less than nothing for wherever they're told
        private Vector2 _wrist, _wristSpeed;
        private readonly float _seed;

        public LooseHand(Transform arm, float seed)
        {
            _seed = seed;
            var bones = arm.GetComponentsInChildren<Transform>(true);
            Transform Bone(string name) => bones.First(b => b.name == name);
            _fingers = new[] { "Finger0", "Finger1", "Finger2", "Finger3", "Thumb" }.Select(f =>
            {
                Transform a = Bone(f + "a"), b = Bone(f + "b"), c = Bone(f + "c");
                // In the arm's own space, which the lens and the mirror don't stretch.
                Vector3 In(Transform t) => arm.InverseTransformPoint(t.position);
                var axis = Vector3.Cross(In(b) - In(a), In(c) - In(b)).normalized;
                return new[] { a, b, c }.Select(t => new Joint { Bone = t, Was = t.localRotation, Axis = Into(arm, t.parent, axis) }).ToArray();
            }).ToArray();
            var palm = Bone("Palm");
            var across = Vector3.Cross(arm.InverseTransformPoint(_fingers[1][1].Bone.position) - arm.InverseTransformPoint(_fingers[1][0].Bone.position),
                arm.InverseTransformPoint(_fingers[1][2].Bone.position) - arm.InverseTransformPoint(_fingers[1][1].Bone.position)).normalized;
            var along = (arm.InverseTransformPoint(_fingers[1][0].Bone.position) - arm.InverseTransformPoint(palm.position)).normalized;
            _palm = new Joint { Bone = palm, Was = palm.localRotation, Axis = Into(arm, palm.parent, across) };
            _sideways = Into(arm, palm.parent, Vector3.Cross(across, along).normalized);
            var outward = Vector3.Cross(across, along).normalized;
            _spread = _fingers.Select((f, i) =>
            {
                var way = Vector3.ProjectOnPlane(arm.InverseTransformPoint(f[1].Bone.position) - arm.InverseTransformPoint(f[0].Bone.position), outward);
                return (Into(arm, f[0].Bone.parent, outward), i == 4 ? 0 : Vector3.SignedAngle(along, way, outward));
            }).ToArray();
            _tips = _fingers.Select((f, i) =>
            {
                Vector3 In(Transform t) => arm.InverseTransformPoint(t.position);
                Vector3 a = In(f[0].Bone), b = In(f[1].Bone), c = In(f[2].Bone);
                var axis = Vector3.Cross(b - a, c - b).normalized;
                return f[2].Bone.InverseTransformPoint(arm.TransformPoint(c + Quaternion.AngleAxis(i == 4 ? 15 : Model[i].z, axis) * (c - b).normalized * Tips[i]));
            }).ToArray();
            _at = Enumerable.Repeat(Rest, 5).ToArray();
            Free();
        }

        /// <summary>A direction in the arm's space, in a bone's. Only the turns between them count.</summary>
        private static Vector3 Into(Transform arm, Transform bone, Vector3 way)
        {
            var turn = Quaternion.identity;
            for (var t = bone; t != arm; t = t.parent) turn = t.localRotation * turn;
            return Quaternion.Inverse(turn) * way;
        }

        /// <summary>close is 0 for flat and 1 for a fist. bend is degrees the wrist would like to curl towards the palm, and turn degrees towards the thumb.
        /// loose is how much the fingers wander by themselves.</summary>
        public void Step(float close, float bend, float turn, float loose, float time, float dt)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 240));
            float t = dt / steps;
            var wrist = new Vector2(Mathf.Clamp(bend, -MostBend, MostBend), Mathf.Clamp(turn, -MostTurn, MostTurn));
            for (int n = 0; n < steps; n++)
            {
                _wristSpeed += (19 * 19 * (wrist - _wrist) - 2 * 0.42f * 19 * _wristSpeed) * t;
                _wrist += _wristSpeed * t;
                for (int i = 0; i < 5; i++)
                {
                    float quick = Mathf.Lerp(i == 4 ? 17 : 23 - 2.6f * i, 34, (close - 0.6f) / 0.3f); // the small finger is the last, unless they're grabbing something
                    float wander = (Mathf.PerlinNoise(time * 0.9f + i * 0.37f, _seed + i * 1.3f) - 0.5f) * 0.3f * loose;
                    float curled = i == 0 ? 0.07f * loose : 0; // the forefinger would point otherwise
                    float goal = _goal[i] >= 0 ? _goal[i] : close + wander + curled;
                    _speed[i] += (quick * quick * (goal - _at[i]) - 2 * 0.62f * quick * _speed[i]) * t;
                    _at[i] += _speed[i] * t;
                }
            }
            for (int i = 0; i < 5; i++) Bend(i, _at[i]);
            _palm.Bone.localRotation = Quaternion.AngleAxis(_wrist.x, _palm.Axis) * Quaternion.AngleAxis(_wrist.y, _sideways) * _palm.Was;
        }

        // ---------- For HandFit, in the world ----------

        public Vector3 Middle(int ball) => _palm.Bone.TransformPoint(Flesh[ball]);
        public (Vector3, Vector3, Vector3, Vector3) Joints(int finger)
        {
            var f = _fingers[finger];
            return (f[0].Bone.position, f[1].Bone.position, f[2].Bone.position, f[2].Bone.TransformPoint(_tips[finger]));
        }
        public float At(int finger) => _at[finger];

        /// <summary>It's against something closed as far as most, and would like to be as closed as goal.</summary>
        public void Stop(int finger, float most, float goal)
        {
            _goal[finger] = Mathf.Min(most, goal);
            if (_at[finger] > most) (_at[finger], _speed[finger]) = (most, Mathf.Min(0, _speed[finger]));
            Bend(finger, _at[finger]);
        }

        public void Free() { for (int i = 0; i < 5; i++) _goal[i] = -1; }

        /// <summary>Shows a finger this closed, until the next Step.</summary>
        public void Bend(int i, float close)
        {
            float k = Mathf.Clamp(close, -0.05f, 1);
            Vector3 flat = i == 4 ? ThumbFlat : Flat - Model[i], fist = i == 4 ? ThumbFist : Fist - Model[i];
            var bends = k < Rest ? flat * (1 - k / Rest) : fist * ((k - Rest) / (1 - Rest));
            for (int j = 0; j < 3; j++) Turn(_fingers[i][j], bends[j]);
            float together = k < Rest ? Mathf.Lerp(0.4f, 0.8f, k / Rest) : Mathf.Lerp(0.8f, 1, (k - Rest) / (1 - Rest)); // from fanned out to side by side
            _fingers[i][0].Bone.localRotation = Quaternion.AngleAxis(-_spread[i].Out * together, _spread[i].Axis) * _fingers[i][0].Bone.localRotation;
        }

        private static void Turn(Joint joint, float degrees) => joint.Bone.localRotation = Quaternion.AngleAxis(degrees, joint.Axis) * joint.Was;
    }
}
