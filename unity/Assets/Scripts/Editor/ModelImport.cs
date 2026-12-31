using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>
    /// Leaves out the faces nobody can ever see. The models are made of solid parts pushed into each other, so the bottom of every pebble
    /// and patch of grass is buried. A face only goes if all of it is inside one solid, bulging part, so the picture stays the same.
    /// </summary>
    public sealed class ModelImport : AssetPostprocessor
    {
        private const float Deep = 0.001f; // how far inside a face has to be, in metres

        public override uint GetVersion() => 10; // raise it to import every model again

        private void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith("Assets/models/")) return;
            LeaveOut(model);
            foreach (var part in model.GetComponentsInChildren<Renderer>(true)) Simplify(part);
        }

        /// <summary>Adds the version for the Low poly setting. It's made from what's left once the buried faces have gone.</summary>
        private void Simplify(Renderer part)
        {
            var skin = part as SkinnedMeshRenderer;
            part.TryGetComponent<MeshFilter>(out var filter);
            var full = skin ? skin.sharedMesh : filter ? filter.sharedMesh : null;
            var low = full ? LowPoly.Make(full) : null;
            if (!low) return;
            low.name = $"{part.name} {low.name}";
            context.AddObjectToAsset(low.name, low);
            Forget(low);
            var plainer = part.gameObject.AddComponent<Plainer>();
            (plainer.Full, plainer.Low, plainer.Filter, plainer.Skin) = (full, low, filter, skin);
        }

        /// <summary>The game never reads it, so needn't keep a second copy in memory.</summary>
        private static void Forget(Mesh mesh)
        {
            using var saved = new SerializedObject(mesh);
            saved.FindProperty("m_IsReadable").boolValue = false;
            saved.ApplyModifiedPropertiesWithoutUndo();
        }

        private void LeaveOut(GameObject model)
        {
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (IsPlain(skin)) DropUnused(skin.sharedMesh);
            // Crumbling platforms come apart, which would show the holes. Skinned models move.
            if (assetPath.Contains("/crumbling_") || model.GetComponentInChildren<SkinnedMeshRenderer>(true)) return;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (mesh.blendShapeCount > 0 || filter.transform.lossyScale != Vector3.one * filter.transform.lossyScale.x) continue;
                if (!IsPlain(renderer)) continue;
                DropUnused(mesh);
                var whole = Object.Instantiate(mesh);
                whole.name = mesh.name + " Whole";
                if (!Clean(mesh, Deep / filter.transform.lossyScale.x)) { Object.DestroyImmediate(whole); continue; }
                context.AddObjectToAsset(whole.name, whole);
                Forget(whole);
                var insides = filter.gameObject.AddComponent<Insides>();
                (insides.Outside, insides.Whole, insides.Filter, insides.Drawn) = (mesh, whole, filter, renderer);
            }
        }

        /// <summary>Not see-through, and without a picture on it.</summary>
        private static bool IsPlain(Renderer renderer) =>
            renderer.sharedMaterials.All(c => c && c.renderQueue < 2450 && !c.GetTexturePropertyNames().Any(t => c.GetTexture(t)));

        /// <summary>Plain colours don't use tangents or texture places, which are two fifths of a model's size.</summary>
        private static void DropUnused(Mesh mesh)
        {
            mesh.tangents = null;
            for (int i = 0; i < 8; i++) mesh.SetUVs(i, (Vector2[])null);
        }

        /// <summary>False if there was nothing to leave out.</summary>
        private static bool Clean(Mesh mesh, float deep)
        {
            var points = mesh.vertices;
            var normals = mesh.normals;
            var lists = Enumerable.Range(0, mesh.subMeshCount).Select(i => mesh.GetTriangles(i)).ToArray();
            var solids = Solids(points, lists.SelectMany(l => l).ToArray(), deep, out var part);

            var moved = new Dictionary<int, int>();
            var kept = new List<int>();
            for (int i = 0; i < lists.Length; i++)
            {
                var left = new List<int>();
                for (int t = 0; t < lists[i].Length; t += 3)
                {
                    int a = lists[i][t], b = lists[i][t + 1], c = lists[i][t + 2];
                    if (solids.Any(s => s.Part != part[a] && s.Holds(points[a], deep) && s.Holds(points[b], deep) && s.Holds(points[c], deep))) continue;
                    foreach (int v in new[] { a, b, c })
                    {
                        if (!moved.TryGetValue(v, out int to)) { moved[v] = to = kept.Count; kept.Add(v); }
                        left.Add(to);
                    }
                }
                if (left.Count == 0) return false; // a colour with nothing left would upset the order of the others
                lists[i] = left.ToArray();
            }

            if (kept.Count == points.Length) return false;
            var bounds = mesh.bounds;
            // Not mesh.Clear(): after it Unity won't let the triangles be set.
            for (int i = 0; i < lists.Length; i++) mesh.SetTriangles(new int[0], i, false);
            mesh.normals = null;
            mesh.SetVertices(kept.Select(v => points[v]).ToArray());
            mesh.SetNormals(kept.Select(v => normals[v]).ToArray());
            for (int i = 0; i < lists.Length; i++) mesh.SetTriangles(lists[i], i, false);
            mesh.bounds = bounds;
            mesh.Optimize();
            return true;
        }

        /// <summary>A closed part with no dents: a point is inside if it's behind every face.</summary>
        private sealed class Solid
        {
            public int Part;
            public Bounds Box;
            public Plane[] Faces;

            public bool Holds(Vector3 p, float deep)
            {
                if (!Box.Contains(p)) return false;
                foreach (var f in Faces) if (f.GetDistanceToPoint(p) > -deep) return false;
                return true;
            }
        }

        private static List<Solid> Solids(Vector3[] points, int[] corners, float deep, out int[] part)
        {
            // Points in the same place are one point, however many normals it has there.
            var places = new Dictionary<Vector3Int, int>();
            float grain = deep * 0.05f;
            var place = points.Select(p =>
            {
                var key = Vector3Int.RoundToInt(p / grain);
                if (!places.TryGetValue(key, out int at)) places[key] = at = places.Count;
                return at;
            }).ToArray();
            var parent = Enumerable.Range(0, places.Count).ToArray();
            int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            for (int t = 0; t < corners.Length; t += 3)
            {
                parent[Root(place[corners[t + 1]])] = Root(place[corners[t]]);
                parent[Root(place[corners[t + 2]])] = Root(place[corners[t]]);
            }
            var parts = part = place.Select(Root).ToArray();

            var made = new List<Solid>();
            var around = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) around.Encapsulate(p);
            float whole = around.size.magnitude, rounding = whole * 5e-7f;
            foreach (var faces in Enumerable.Range(0, corners.Length / 3).GroupBy(t => parts[corners[t * 3]]))
            {
                var sides = new Dictionary<(int, int), int>();
                var planes = new List<Plane>();
                var slack = new List<float>();
                var box = new Bounds(points[corners[faces.First() * 3]], Vector3.zero);
                var its = new HashSet<Vector3>();
                foreach (int t in faces)
                {
                    int a = corners[t * 3], b = corners[t * 3 + 1], c = corners[t * 3 + 2];
                    foreach (var side in new[] { (place[a], place[b]), (place[b], place[c]), (place[c], place[a]) })
                        sides[side] = sides.TryGetValue(side, out int n) ? n + 1 : 1;
                    foreach (int v in new[] { a, b, c }) { box.Encapsulate(points[v]); its.Add(points[v]); }
                    var facing = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                    if (facing.magnitude < 1e-12f) continue;
                    planes.Add(new Plane(facing / facing.magnitude, points[a]));
                    // A corner is only as exact as a float, so a tiny face on a big platform points slightly wrong, more so further away.
                    float longest = Mathf.Max((points[b] - points[a]).magnitude, (points[c] - points[b]).magnitude, (points[a] - points[c]).magnitude);
                    slack.Add(rounding * whole / (facing.magnitude / longest));
                }
                // Closed means each side is shared by one face going the other way.
                if (sides.Any(s => s.Value != 1 || !sides.ContainsKey((s.Key.Item2, s.Key.Item1)))) continue;
                if (planes.Zip(slack, (f, s) => its.Any(p => f.GetDistanceToPoint(p) > deep * 0.5f + s)).Any(dented => dented)) continue;
                made.Add(new Solid { Part = faces.Key, Box = box, Faces = planes.ToArray() });
            }
            return made;
        }
    }
}
