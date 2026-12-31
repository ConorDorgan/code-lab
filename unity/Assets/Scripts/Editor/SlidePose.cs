using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>Makes the runner's feet-first slide, which the model has no animation for: leaning back, one leg out in front, a hand trailing.</summary>
    public static class SlidePose
    {
        private const float HipsUp = 0.17f, Length = 0.36f, Bob = 0.012f;

        // The way each bone points, from the hips outwards, with x to the runner's right, y up and z ahead.
        private static readonly (string Bone, Vector3 Way)[] Pose =
        {
            ("Hips", new Vector3(0, 0.9f, -0.42f)), ("Spine", new Vector3(0, 0.86f, -0.5f)), ("Chest", new Vector3(0, 0.95f, -0.32f)), ("Head", new Vector3(0, 1, 0.12f)),
            ("UpperLeg.L", new Vector3(-0.12f, 0.02f, 1)), ("LowerLeg.L", new Vector3(-0.04f, -0.14f, 1)), ("Foot.L", new Vector3(-0.05f, 0.86f, 0.5f)),
            ("UpperLeg.R", new Vector3(0.4f, 0.62f, 0.68f)), ("LowerLeg.R", new Vector3(-0.12f, -0.98f, -0.05f)), ("Foot.R", new Vector3(0.1f, -0.1f, 1)),
            ("UpperArm.L", new Vector3(-0.92f, 0.12f, 0.1f)), ("LowerArm.L", new Vector3(-0.55f, 0.6f, 0.5f)), ("Hand.L", new Vector3(-0.4f, 0.8f, 0.45f)),
            ("UpperArm.R", new Vector3(0.62f, -0.45f, -0.64f)), ("LowerArm.R", new Vector3(0.35f, -0.5f, -0.78f)), ("Hand.R", new Vector3(0.3f, -0.3f, -0.9f)),
        };

        public static AnimationClip Make(AnimatorController home)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterImport.Runner);
            var runner = Object.Instantiate(asset, Vector3.zero, Quaternion.identity);
            try
            {
                AssetDatabase.LoadAllAssetsAtPath(CharacterImport.Runner).OfType<AnimationClip>().First(c => c.name == "Idle").SampleAnimation(runner, 0);
                var bones = runner.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name, t => t);
                foreach (var (name, way) in Pose)
                {
                    var bone = bones[name];
                    bone.rotation = Quaternion.FromToRotation(bone.up, way.normalized) * bone.rotation; // bones point along their y
                }
                var hips = bones["Hips"];
                hips.position = new Vector3(0, HipsUp, -0.12f);

                var clip = new AnimationClip { name = "Slide", frameRate = 30 };
                foreach (var bone in hips.GetComponentsInChildren<Transform>().Where(b => b == hips || Pose.Any(p => p.Bone == b.name) || b.name.StartsWith("Shoulder")))
                {
                    string path = AnimationUtility.CalculateTransformPath(bone, runner.transform);
                    var turn = bone.localRotation;
                    foreach (var (axis, value) in new[] { ("x", turn.x), ("y", turn.y), ("z", turn.z), ("w", turn.w) })
                        clip.SetCurve(path, typeof(Transform), "localRotation." + axis, AnimationCurve.Constant(0, Length, value));
                }
                // A little jolting over the ground.
                Vector3 low = hips.localPosition, high = hips.parent.InverseTransformPoint(hips.position + Vector3.up * Bob);
                string root = AnimationUtility.CalculateTransformPath(hips, runner.transform);
                for (int i = 0; i < 3; i++)
                    clip.SetCurve(root, typeof(Transform), "localPosition." + "xyz"[i], new AnimationCurve(new Keyframe(0, low[i]), new Keyframe(Length / 2, high[i]), new Keyframe(Length, low[i])));
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.AddObjectToAsset(clip, home);
                return clip;
            }
            finally { Object.DestroyImmediate(runner); }
        }
    }
}
