using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>Makes the low poly version of a model: far fewer faces, and each one flat.</summary>
    public static class LowPoly
    {
        private const int Enough = 120;     // triangles. Anything with fewer is left as it is
        private const float Share = 0.14f;  // of the triangles are kept
        private const int Least = 8;        // in each colour, so small parts don't vanish

        /// <summary>null if there'd be nothing to gain.</summary>
        public static Mesh Make(Mesh full)
        {
            int before = Triangles(full);
            if (before < Enough || full.blendShapeCount > 0) return null;
            var work = Object.Instantiate(full);
            MeshLodUtility.GenerateMeshLods(work, -1);
            if (work.lodCount < 2)
            {
                // Unity gives up on a few models unless it only has their shape to think about.
                Object.DestroyImmediate(work);
                work = Object.Instantiate(full);
                work.normals = null;
                work.tangents = null;
                MeshLodUtility.GenerateMeshLods(work, -1);
            }
            var points = work.vertices;
            var bones = work.boneWeights;
            var lists = Enumerable.Range(0, work.subMeshCount).Select(i => Pick(work, i)).ToArray();
            Object.DestroyImmediate(work);
            int after = lists.Sum(l => l.Length) / 3;
            if (after > before * 0.7f) return null;

            // Corners aren't shared, so every face can be flat.
            var places = new List<Vector3>();
            var ways = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var made = new Mesh { name = full.name + " Low", subMeshCount = lists.Length };
            var corners = new List<int>[lists.Length];
            for (int i = 0; i < lists.Length; i++)
            {
                corners[i] = new List<int>();
                for (int t = 0; t < lists[i].Length; t += 3)
                {
                    int a = lists[i][t], b = lists[i][t + 1], c = lists[i][t + 2];
                    var way = Vector3.Cross(points[b] - points[a], points[c] - points[a]).normalized;
                    foreach (int v in new[] { a, b, c })
                    {
                        corners[i].Add(places.Count);
                        places.Add(points[v]);
                        ways.Add(way);
                        if (bones.Length > 0) weights.Add(bones[v]);
                    }
                }
            }
            if (places.Count > 65535) made.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            made.SetVertices(places);
            made.SetNormals(ways);
            if (weights.Count > 0) { made.boneWeights = weights.ToArray(); made.bindposes = full.bindposes; }
            for (int i = 0; i < corners.Length; i++) made.SetTriangles(corners[i], i, false);
            made.bounds = full.bounds;
            return made;
        }

        public static int Triangles(Mesh mesh) => Enumerable.Range(0, mesh.subMeshCount).Sum(i => (int)mesh.GetIndexCount(i) / 3);

        /// <summary>The first of Unity's simpler versions with few enough triangles, or its simplest that still has some.</summary>
        private static int[] Pick(Mesh mesh, int colour)
        {
            var best = mesh.GetTriangles(colour, 0, true);
            int want = Mathf.Max(Least * 3, (int)(best.Length * Share));
            for (int i = 1; i < mesh.lodCount && best.Length > want; i++)
            {
                var next = mesh.GetTriangles(colour, i, true);
                if (next.Length < Least * 3) break;
                best = next;
            }
            return best;
        }
    }
}
