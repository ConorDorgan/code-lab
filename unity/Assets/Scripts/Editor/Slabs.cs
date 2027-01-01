using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>Takes the crumbling platforms and panes of glass apart along the cracks they're modelled with, so they can fall in pieces.</summary>
    public static class Slabs
    {
        private const string Path = "Assets/Settings/Slabs.asset";
        private const float Weld = 10000; // corners closer than 1 / this metres are the same one
        private const float Sheet = 2;     // metres. Anything bigger both ways is the hidden sheet under the slabs, which would hide them as they fall

        public static ModelLibrary.Broken[] Make(IEnumerable<GameObject> models)
        {
            var broken = models.Where(m => m.name.StartsWith("crumbling_") || m.name.StartsWith("glass_")).Select(Break).ToArray();
            AssetDatabase.DeleteAsset(Path);
            var all = broken.SelectMany(b => b.Pieces).Select(p => p.Shape).ToList();
            if (all.Count == 0) return broken;
            AssetDatabase.CreateAsset(all[0], Path);
            foreach (var mesh in all.Skip(1)) AssetDatabase.AddObjectToAsset(mesh, Path);
            return broken;
        }

        private static ModelLibrary.Broken Break(GameObject model)
        {
            var pieces = new List<ModelLibrary.Piece>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                var place = filter.transform.localToWorldMatrix; // a model file sits at the origin
                var corners = mesh.vertices.Select(v => place.MultiplyPoint3x4(v)).ToArray();
                var ways = mesh.normals.Select(n => place.inverse.transpose.MultiplyVector(n).normalized).ToArray();
                var materials = filter.GetComponent<Renderer>().sharedMaterials;
                var part = Parts(corners, mesh.triangles);
                for (int m = 0; m < mesh.subMeshCount; m++)
                {
                    var triangles = mesh.GetTriangles(m);
                    foreach (var group in Enumerable.Range(0, triangles.Length / 3).GroupBy(t => part[triangles[t * 3]]))
                        pieces.Add(Piece($"{model.name} {pieces.Count}", group.SelectMany(t => triangles.Skip(t * 3).Take(3)).ToArray(), corners, ways, materials[m]));
                }
            }
            return new ModelLibrary.Broken { Model = model.name, Pieces = pieces.Where(p => Mathf.Min(p.Shape.bounds.size.x, p.Shape.bounds.size.z) < Sheet).ToArray() };
        }

        private static ModelLibrary.Piece Piece(string name, int[] triangles, Vector3[] corners, Vector3[] ways, Material colour)
        {
            var used = triangles.Distinct().ToList();
            var place = used.Select((old, now) => (old, now)).ToDictionary(p => p.old, p => p.now);
            var bounds = new Bounds(corners[used[0]], Vector3.zero);
            foreach (int c in used) bounds.Encapsulate(corners[c]);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(used.Select(c => corners[c] - bounds.center).ToList());
            mesh.SetNormals(used.Select(c => ways[c]).ToList());
            mesh.SetTriangles(triangles.Select(c => place[c]).ToList(), 0);
            return new ModelLibrary.Piece { Shape = mesh, Middle = bounds.center, Colour = colour };
        }

        /// <summary>For each corner, a number shared by everything it's joined to.</summary>
        private static int[] Parts(Vector3[] corners, int[] triangles)
        {
            var spots = new Dictionary<Vector3Int, int>();
            var spot = corners.Select(c =>
            {
                var key = Vector3Int.RoundToInt(c * Weld);
                return spots.TryGetValue(key, out int s) ? s : spots[key] = spots.Count;
            }).ToArray();
            var joined = Enumerable.Range(0, spots.Count).ToArray();
            int First(int s)
            {
                while (joined[s] != s) s = joined[s] = joined[joined[s]];
                return s;
            }
            for (int t = 0; t < triangles.Length; t += 3)
            {
                joined[First(spot[triangles[t]])] = First(spot[triangles[t + 1]]);
                joined[First(spot[triangles[t + 1]])] = First(spot[triangles[t + 2]]);
            }
            return spot.Select(First).ToArray();
        }
    }
}
