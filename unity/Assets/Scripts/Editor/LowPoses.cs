using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>
    /// Makes what the runner does down low, which the model has no animations for: sliding feet first (leaning back, one leg out in front, a hand
    /// trailing), crouching, and creeping along.
    /// </summary>
    public static class LowPoses
    {
        private const float SlideHips = 0.17f, SlideLength = 0.36f, Jolt = 0.012f, Breath = 2.4f, Stride = 0.62f;

        // The way each bone points, from the hips outwards, with x to the runner's right, y up and z ahead.
        private static readonly (string Bone, Vector3 Way)[] Slide =
        {
            ("Hips", new Vector3(0, 0.9f, -0.42f)), ("Spine", new Vector3(0, 0.86f, -0.5f)), ("Chest", new Vector3(0, 0.95f, -0.32f)), ("Head", new Vector3(0, 1, 0.12f)),
            ("UpperLeg.L", new Vector3(-0.12f, 0.02f, 1)), ("LowerLeg.L", new Vector3(-0.04f, -0.14f, 1)), ("Foot.L", new Vector3(-0.05f, 0.86f, 0.5f)),
            ("UpperLeg.R", new Vector3(0.4f, 0.62f, 0.68f)), ("LowerLeg.R", new Vector3(-0.12f, -0.98f, -0.05f)), ("Foot.R", new Vector3(0.1f, -0.1f, 1)),
            ("UpperArm.L", new Vector3(-0.92f, 0.12f, 0.1f)), ("LowerArm.L", new Vector3(-0.55f, 0.6f, 0.5f)), ("Hand.L", new Vector3(-0.4f, 0.8f, 0.45f)),
            ("UpperArm.R", new Vector3(0.62f, -0.45f, -0.64f)), ("LowerArm.R", new Vector3(0.35f, -0.5f, -0.78f)), ("Hand.R", new Vector3(0.3f, -0.3f, -0.9f)),
        };

        private static readonly (string Bone, Vector3 Way)[] Low =
        {
            ("Hips", new Vector3(0, 0.95f, 0.3f)), ("Spine", new Vector3(0, 0.88f, 0.48f)), ("Chest", new Vector3(0, 0.95f, 0.32f)), ("Head", new Vector3(0, 1, -0.06f)),
            ("UpperArm.L", new Vector3(-0.55f, -0.75f, 0.35f)), ("LowerArm.L", new Vector3(0.15f, -0.1f, 1)), ("Hand.L", new Vector3(0.2f, 0, 1)),
            ("UpperArm.R", new Vector3(0.55f, -0.75f, 0.35f)), ("LowerArm.R", new Vector3(-0.15f, -0.1f, 1)), ("Hand.R", new Vector3(-0.2f, 0, 1)),
        };

        // Thigh, shin and foot for the left leg. The right one is the same the other way round.
        private static readonly Vector3[]
            Bent = { new Vector3(-0.32f, 0.02f, 0.95f), new Vector3(0.05f, -1, -0.22f), new Vector3(-0.1f, -0.1f, 1) },
            Knelt = { new Vector3(-0.3f, -0.72f, 0.62f), new Vector3(0, -0.42f, -0.9f), new Vector3(0, -0.75f, 0.66f) },
            Ahead = { new Vector3(-0.2f, -0.3f, 0.95f), new Vector3(0, -1, 0.05f), new Vector3(0, -0.05f, 1) },
            Under = { new Vector3(-0.2f, -0.35f, 0.92f), new Vector3(0, -0.88f, -0.5f), new Vector3(0, -0.1f, 1) },
            Behind = { new Vector3(-0.15f, -0.95f, 0.25f), new Vector3(0, -0.5f, -0.86f), new Vector3(0, -0.8f, 0.6f) },
            Lifted = { new Vector3(-0.2f, -0.1f, 1), new Vector3(0, -0.72f, -0.7f), new Vector3(0, -0.4f, 0.9f) };

        private static (string, Vector3)[] Legs(Vector3[] left, Vector3[] right)
        {
            string[] bones = { "UpperLeg", "LowerLeg", "Foot" };
            Vector3 Over(Vector3 v) => new Vector3(-v.x, v.y, v.z);
            return Low.Concat(bones.Select((b, i) => (b + ".L", left[i]))).Concat(bones.Select((b, i) => (b + ".R", Over(right[i])))).ToArray();
        }

        public static IEnumerable<AnimationClip> Make(AnimatorController home)
        {
            yield return Clip(home, "Slide", SlideLength, new[] { Slide, Slide }, 0, Jolt);
            yield return Clip(home, "Crouch", Breath, new[] { Legs(Bent, Knelt), Legs(Bent, Knelt) }, null, Jolt);
            yield return Clip(home, "CrouchWalk", Stride, new[] { Legs(Ahead, Behind), Legs(Under, Lifted), Legs(Behind, Ahead), Legs(Lifted, Under) }, null, 0);
        }

        /// <summary>One loop through some poses, evenly spaced. The feet are on the ground, unless the hips' height is given. Every other pose is `bob` higher.</summary>
        private static AnimationClip Clip(AnimatorController home, string name, float length, IReadOnlyList<(string Bone, Vector3 Way)[]> poses, float? lift, float bob)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterImport.Runner);
            var clip = new AnimationClip { name = name, frameRate = 30 };
            var turns = new Dictionary<string, List<Quaternion>>();
            var places = new List<Vector3>();
            string root = null;
            foreach (var pose in poses)
            {
                var runner = Object.Instantiate(asset, Vector3.zero, Quaternion.identity);
                try
                {
                    AssetDatabase.LoadAllAssetsAtPath(CharacterImport.Runner).OfType<AnimationClip>().First(c => c.name == "Idle").SampleAnimation(runner, 0);
                    var bones = runner.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name, t => t);
                    var hips = bones["Hips"];
                    float Lowest() => Mathf.Min(bones["Foot.L"].position.y, bones["Foot.R"].position.y);
                    float ground = Lowest();
                    foreach (var (bone, way) in pose)
                        bones[bone].rotation = Quaternion.FromToRotation(bones[bone].up, way.normalized) * bones[bone].rotation; // bones point along their y
                    hips.position = lift.HasValue ? new Vector3(0, SlideHips, -0.12f) : hips.position + Vector3.up * (ground - Lowest());
                    hips.position += Vector3.up * (places.Count % 2 * bob);
                    root = AnimationUtility.CalculateTransformPath(hips, runner.transform);
                    places.Add(hips.localPosition);
                    foreach (var bone in hips.GetComponentsInChildren<Transform>().Where(b => b == hips || pose.Any(p => p.Bone == b.name) || b.name.StartsWith("Shoulder")))
                    {
                        string path = AnimationUtility.CalculateTransformPath(bone, runner.transform);
                        if (!turns.TryGetValue(path, out var list)) turns[path] = list = new List<Quaternion>();
                        list.Add(bone.localRotation);
                    }
                }
                finally { Object.DestroyImmediate(runner); }
            }

            AnimationCurve Loop(System.Func<int, float> value)
            {
                var curve = new AnimationCurve(Enumerable.Range(0, poses.Count + 1).Select(i => new Keyframe(length * i / poses.Count, value(i % poses.Count))).ToArray());
                for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0);
                return curve;
            }
            foreach (var (path, list) in turns)
                for (int axis = 0; axis < 4; axis++)
                    clip.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[axis], Loop(i => list[i][axis] * (Quaternion.Dot(list[0], list[i]) < 0 ? -1 : 1)));
            for (int axis = 0; axis < 3; axis++) clip.SetCurve(root, typeof(Transform), "localPosition." + "xyz"[axis], Loop(i => places[i][axis]));
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.AddObjectToAsset(clip, home);
            return clip;
        }
    }
}
