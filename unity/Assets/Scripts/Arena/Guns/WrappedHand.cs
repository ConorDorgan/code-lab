using System;
using System.Linq;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// A hand modelled closed round the very thing it holds, in place of one of a runner's own when they're seen from outside. Their own fingers only
    /// make a fist, so that hand is shrunk to nothing at the wrist while this one shows, and the arm is brought to meet it. The hands are made in
    /// art/scripts/guns.py.
    /// </summary>
    internal sealed class WrappedHand
    {
        private const float Gone = 0.001f;

        public readonly Transform Root;
        /// <summary>Where the arm joins, from Root.</summary>
        public readonly Vector3 Wrist;

        public Vector3 Joint => Root.TransformPoint(Wrist);

        /// <summary>wrist is only for a model without an empty of that name.</summary>
        public WrappedHand(ModelLibrary library, string model, Transform parent, Color skin, Vector3 wrist = default)
        {
            Root = library.Put(model, parent, Vector3.zero);
            var joint = Root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Wrist");
            Wrist = joint ? Root.InverseTransformPoint(joint.position) : wrist;
            Paint(skin);
        }

        public void Show(bool on) { if (Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on); }

        public void Paint(Color skin)
        {
            foreach (var part in Root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in part.materials)
                    if (m.name.StartsWith("Skin", StringComparison.Ordinal)) m.color = skin;
        }

        /// <summary>Puts away one of the runner's own hands, or brings it back.</summary>
        public static void Hide(Transform own, bool hidden)
        {
            var size = hidden ? Vector3.one * Gone : Vector3.one;
            if (own.localScale != size) own.localScale = size;
        }

        /// <summary>How much further away than that arm is long a place is, and which way, or zero.</summary>
        public static Vector3 Short(Transform hand, Vector3 goal)
        {
            Transform lower = hand.parent, upper = lower.parent;
            float most = (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position)) * 0.985f;
            var way = goal - upper.position;
            return way.magnitude <= most ? Vector3.zero : way - way.normalized * most;
        }

        /// <summary>Bends an arm to put its wrist somewhere, with the elbow out the way it was. on is how much, 0 to 1.</summary>
        public static void Reach(Transform hand, Vector3 goal, float on)
        {
            Transform lower = hand.parent, upper = lower.parent;
            Vector3 shoulder = upper.position, elbow = lower.position, wrist = hand.position;
            goal = Vector3.Lerp(wrist, goal, on);
            float a = Vector3.Distance(shoulder, elbow), b = Vector3.Distance(elbow, wrist);
            var way = goal - shoulder;
            float far = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.999f);
            way = way.normalized;
            var line = (wrist - shoulder).normalized;
            var bend = Vector3.ProjectOnPlane(elbow - shoulder, line);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.down;
            bend = Vector3.ProjectOnPlane(Quaternion.FromToRotation(line, way) * bend, way).normalized;
            float along = (a * a - b * b + far * far) / (2 * far);
            var to = shoulder + way * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(elbow - shoulder, to - shoulder) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, shoulder + way * far - lower.position) * lower.rotation;
        }
    }
}
