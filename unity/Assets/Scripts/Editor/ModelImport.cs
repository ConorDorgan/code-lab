using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>
    /// Has Unity make simpler versions of every model, which it draws instead when the difference would be smaller than a pixel. The platforms have tens
    /// of thousands of triangles each, and the shadows draw them all again.
    /// </summary>
    public sealed class ModelImport : AssetPostprocessor
    {
        private const int Small = 2000; // triangles. Not worth it below this

        /// <summary>When to swap to a simpler one: about what Unity picks for the other platforms, which are made of the same tufts and stones.</summary>
        private static readonly Mesh.LodSelectionCurve Swap = new Mesh.LodSelectionCurve(6, 26);

        private void OnPreprocessModel()
        {
            if (assetPath.StartsWith("Assets/models/")) ((ModelImporter)assetImporter).generateMeshLods = true;
        }

        /// <summary>Unity gives up on a whole model when one of its colours can't be made simpler, so those are done one colour at a time.</summary>
        private void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith("Assets/models/")) return;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
                if (filter.sharedMesh.lodCount < 2 && filter.sharedMesh.triangles.Length / 3 > Small) Simplify(filter.sharedMesh);
        }

        public static void Simplify(Mesh mesh)
        {
            var all = new List<int>();
            var parts = new List<MeshLodRange[]>(); // counted from where their colour starts
            var starts = new List<int>();
            int most = 1;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var part = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = mesh.vertices, normals = mesh.normals };
                part.triangles = mesh.GetTriangles(s);
                MeshLodUtility.GenerateMeshLods(part, -1);
                var ranges = part.GetLods(0);
                starts.Add(all.Count);
                using (var data = Mesh.AcquireReadOnlyMeshData(part))
                {
                    var from = data[0].GetIndexData<int>();
                    for (int i = 0; i < ranges.Length; i++)
                    {
                        uint start = (uint)(all.Count - starts[s]);
                        for (uint k = 0; k < ranges[i].indexCount; k++) all.Add(from[(int)(ranges[i].indexStart + k)]);
                        ranges[i] = new MeshLodRange(start, ranges[i].indexCount);
                    }
                }
                parts.Add(ranges);
                most = Mathf.Max(most, ranges.Length);
                Object.DestroyImmediate(part);
            }
            if (most < 2) return;
            var bounds = new List<UnityEngine.Rendering.SubMeshDescriptor>();
            for (int s = 0; s < mesh.subMeshCount; s++) bounds.Add(mesh.GetSubMesh(s));
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetIndexBufferParams(all.Count, UnityEngine.Rendering.IndexFormat.UInt32);
            mesh.SetIndexBufferData(all, 0, 0, all.Count, UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
            mesh.subMeshCount = parts.Count;
            for (int s = 0; s < parts.Count; s++)
            {
                var sub = bounds[s];
                sub.indexStart = starts[s];
                sub.indexCount = (s + 1 < parts.Count ? starts[s + 1] : all.Count) - sub.indexStart; // every version of it
                sub.baseVertex = 0;
                mesh.SetSubMesh(s, sub, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            }
            mesh.lodCount = most;
            for (int s = 0; s < parts.Count; s++)
                for (int i = 0; i < most; i++) mesh.SetLod(s, i, parts[s][Mathf.Min(i, parts[s].Length - 1)]);
            mesh.lodSelectionCurve = Swap;
        }

        public override uint GetVersion() => 5;
    }
}
