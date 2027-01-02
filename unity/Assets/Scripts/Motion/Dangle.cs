using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Swings what hangs loose: long hair, ponytails, braids, a durag's ends, a cape, a dinosaur's tail, the ends of a belt, the tip of a wizard's hat. The bones are
    /// DANGLES in art/scripts/runner.py. Each is a row of little weights on springs that the air drags at. Drawing only.
    /// </summary>
    [DefaultExecutionOrder(100)] // once everything else has moved the body
    public sealed class Dangle : MonoBehaviour
    {
        private const float Cut = 1.5f, Longest = 1 / 20f, Step = 1 / 90f, Clear = 0.03f;

        private sealed class Kind
        {
            public string Name, Side = "";
            public string[] Worn;       // the meshes that use it
            public float Spring, Damp, Air, Weight, Forward, Most; // how firmly it goes back, how soon it stops, how much the air and its weight pull, how far towards the body it may swing, and how many degrees each bone may bend
        }

        private static readonly Kind[] Kinds =
        {
            new Kind { Name = "HairBack", Worn = new[] { "Hair_Long", "Hair_Bob", "Hair_Cornrows", "Hair_Mullet", "Hair_UnderLong", "Hair_UnderTied", "Hat_Durag" }, Spring = 16, Damp = 8, Air = 2.2f, Weight = 4, Forward = 0.01f, Most = 26 },
            new Kind { Name = "Tail", Worn = new[] { "Hair_Ponytail" }, Spring = 16, Damp = 5, Air = 2f, Weight = 3, Forward = 0.05f, Most = 32 },
            new Kind { Name = "Plait", Side = ".L", Worn = new[] { "Hair_Braids" }, Spring = 9, Damp = 3, Air = 1.4f, Weight = 9, Forward = 0.12f, Most = 34 },
            new Kind { Name = "Plait", Side = ".R", Worn = new[] { "Hair_Braids" }, Spring = 9, Damp = 3, Air = 1.4f, Weight = 9, Forward = 0.12f, Most = 34 },
            new Kind { Name = "HatTip", Worn = new[] { "Hat_Wizard" }, Spring = 18, Damp = 6, Air = 2f, Weight = 0, Forward = 1, Most = 16 },
            new Kind { Name = "Cape", Worn = new[] { "Outfit_Hero" }, Spring = 8, Damp = 3, Air = 3.2f, Weight = 7, Forward = 0.01f, Most = 38 },
            new Kind { Name = "DinoTail", Worn = new[] { "Outfit_Dino" }, Spring = 15, Damp = 5, Air = 1.4f, Weight = 0, Forward = 1, Most = 20 },
            new Kind { Name = "Sash", Worn = new[] { "Outfit_Karate" }, Spring = 11, Damp = 3, Air = 2f, Weight = 8, Forward = 1, Most = 60 },
        };

        private sealed class Chain
        {
            public Kind Kind;
            public GameObject[] Worn;
            public Transform[] Bones;
            public Quaternion[] Rest;
            public Vector3[] Ends;            // of each bone, in its own space
            public float[] Out;               // how far each end is from the body when it hangs still
            public Vector3[] At, Speed, WasGoal; // of each end, in the world
            public Vector3 Back;              // away from the body, in the space of what it hangs from
            public bool On;
        }

        private readonly List<Chain> _chains = new List<Chain>();
        private BodyMotion _body;
        private Vector3 _was;

        public void Follow(BodyMotion body, Dictionary<string, Transform> bones)
        {
            _body = body;
            foreach (var kind in Kinds)
            {
                var links = new List<Transform>();
                while (bones.TryGetValue(kind.Name + (links.Count + 1) + kind.Side, out var link)) links.Add(link);
                if (links.Count == 0) continue;
                var worn = new List<GameObject>();
                foreach (var name in kind.Worn)
                    if (bones.TryGetValue(name, out var mesh)) worn.Add(mesh.gameObject);
                if (worn.Count == 0) continue;
                int n = links.Count;
                var chain = new Chain { Kind = kind, Worn = worn.ToArray(), Bones = links.ToArray(), Rest = new Quaternion[n], Ends = new Vector3[n], Out = new float[n], At = new Vector3[n], Speed = new Vector3[n], WasGoal = new Vector3[n] };
                chain.Back = links[0].parent.InverseTransformDirection(-transform.forward).normalized;
                for (int i = 0; i < n; i++)
                {
                    chain.Rest[i] = links[i].localRotation;
                    // The last has nothing at its end, so it's taken to be as long as the one before.
                    chain.Ends[i] = i + 1 < n ? links[i + 1].localPosition : i > 0 ? Vector3.up * chain.Ends[i - 1].magnitude : Vector3.up * 0.1f;
                    chain.Out[i] = Vector3.Dot(links[i].TransformPoint(chain.Ends[i]) - links[0].position, links[0].parent.TransformDirection(chain.Back)) - kind.Forward;
                }
                _chains.Add(chain);
            }
        }

        private void OnEnable()
        {
            foreach (var chain in _chains) chain.On = false;
        }

        private void LateUpdate()
        {
            if (_chains.Count == 0) return;
            float dt = Mathf.Min(Time.deltaTime, Longest);
            var at = transform.position;
            bool moved = (at - _was).sqrMagnitude > Cut * Cut;
            float floor = _body.Grounded ? at.y + Clear : float.MinValue;
            foreach (var chain in _chains)
            {
                bool on = false;
                foreach (var worn in chain.Worn) on |= worn && worn.activeInHierarchy;
                if (on) Swing(chain, dt, moved || !chain.On ? at - _was : (Vector3?)null, floor);
                chain.On = on;
            }
            _was = at;
        }

        private static void Swing(Chain chain, float dt, Vector3? put, float floor)
        {
            var kind = chain.Kind;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / Step));
            float t = dt / steps;
            var back = chain.Bones[0].parent.TransformDirection(chain.Back);
            for (int i = 0; i < chain.Bones.Length; i++)
            {
                var bone = chain.Bones[i];
                bone.localRotation = chain.Rest[i];
                Vector3 head = bone.position, goal = bone.TransformPoint(chain.Ends[i]), rest = goal - head;
                float length = rest.magnitude;
                if (put.HasValue || !chain.On)
                {
                    chain.At[i] = chain.WasGoal[i] = goal;
                    chain.Speed[i] = Vector3.zero;
                }
                var carried = dt > 0 ? (goal - chain.WasGoal[i]) / dt : Vector3.zero;
                Vector3 x = chain.At[i], v = chain.Speed[i], from = chain.WasGoal[i];
                for (int s = 1; s <= steps && dt > 0; s++)
                {
                    var to = Vector3.Lerp(from, goal, s / (float)steps);
                    v += (kind.Spring * kind.Spring * (to - x) + kind.Damp * (carried - v) - kind.Air * v + Vector3.down * kind.Weight) * t;
                    x += v * t;
                }
                chain.WasGoal[i] = goal;

                var way = x - head;
                if (way.sqrMagnitude < 1e-6f) way = rest;
                way = Vector3.RotateTowards(rest, way, kind.Most * Mathf.Deg2Rad, 0).normalized * length;
                // It can swing out, but not into the body.
                float least = chain.Out[i] - Vector3.Dot(head - chain.Bones[0].position, back), away = Vector3.Dot(way, back);
                if (away < least)
                {
                    least = Mathf.Min(least, length * 0.95f);
                    var along = Vector3.ProjectOnPlane(way, back);
                    if (along.sqrMagnitude < 1e-6f) along = Vector3.down;
                    way = back * least + along.normalized * Mathf.Sqrt(Mathf.Max(0, length * length - least * least));
                }
                if (head.y + way.y < floor && head.y > floor)
                {
                    float down = floor - head.y, flat = Mathf.Sqrt(Mathf.Max(0, length * length - down * down));
                    var level = new Vector3(way.x, 0, way.z);
                    way = (level.sqrMagnitude > 1e-6f ? level.normalized : back) * flat + Vector3.up * down;
                }
                chain.At[i] = head + way;
                chain.Speed[i] = Vector3.ClampMagnitude(carried + Vector3.ProjectOnPlane(v - carried, way), 40); // it can't stretch
                bone.rotation = Quaternion.FromToRotation(rest, way) * bone.rotation;
            }
        }
    }
}
