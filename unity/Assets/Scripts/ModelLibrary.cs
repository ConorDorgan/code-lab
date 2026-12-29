using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>The course models by file name, so courses can be built while the game runs. Filled in by Rigger Run > Rebuild Courses Scene.</summary>
    public sealed class ModelLibrary : ScriptableObject
    {
        public GameObject[] Models = new GameObject[0];
        [Tooltip("The crumbling platforms again, in pieces.")]
        public Broken[] Slabs = new Broken[0];
        public RuntimeAnimatorController Dog, Runner;
        [Tooltip("Lit, plain colour, see-through, see-through but hiding what's behind it, and see-through plain colour.")]
        public Material Solid, Glow, Clear, Smoke, Faint;

        [System.Serializable]
        public sealed class Broken
        {
            public string Model;
            public Piece[] Pieces;
        }

        [System.Serializable]
        public sealed class Piece
        {
            public Mesh Shape;
            public Vector3 Middle;
            public Material Colour;
        }

        private static readonly int BaseColour = Shader.PropertyToID("_BaseColor");

        private Dictionary<string, GameObject> _byName;

        /// <summary>The model itself, not a copy.</summary>
        public GameObject Original(string model)
        {
            if (_byName == null || _byName.Count != Models.Length)
            {
                _byName = new Dictionary<string, GameObject>();
                foreach (var m in Models) _byName[m.name] = m;
            }
            if (!_byName.TryGetValue(model, out var original)) throw new KeyNotFoundException($"There's no model called {model}. Rebuild the courses scene if it's new.");
            return original;
        }

        /// <summary>Puts a model in the course, inside a holder so its own import rotation and scale are left alone.</summary>
        public Transform Put(string model, Transform parent, Vector3 at, float turn = 0, float size = 1)
        {
            var original = Original(model);
            var holder = new GameObject(model).transform;
            holder.SetParent(parent, false);
            holder.localPosition = at;
            holder.localRotation = Quaternion.Euler(0, turn, 0);
            holder.localScale = Vector3.one * size;
            Instantiate(original, holder, false);
            return holder;
        }

        /// <summary>A model that comes apart, in its pieces. They start where they are in the whole one.</summary>
        public Transform[] PutPieces(string model, Transform parent)
        {
            var broken = System.Array.Find(Slabs, s => s.Model == model) ?? throw new KeyNotFoundException($"There are no pieces of {model}. Rebuild the courses scene if it's new.");
            return System.Array.ConvertAll(broken.Pieces, p =>
            {
                var made = new GameObject(p.Shape.name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                made.SetParent(parent, false);
                made.localPosition = p.Middle;
                made.GetComponent<MeshFilter>().sharedMesh = p.Shape;
                made.GetComponent<MeshRenderer>().sharedMaterial = p.Colour;
                return made;
            });
        }

        /// <summary>A plain ball, cube or cylinder without a collider.</summary>
        public Renderer Shape(PrimitiveType shape, Material material, Color colour, Transform parent, Vector3 at, Vector3 size)
        {
            var made = GameObject.CreatePrimitive(shape);
            DestroyImmediate(made.GetComponent<Collider>());
            made.transform.SetParent(parent, false);
            made.transform.localPosition = at;
            made.transform.localScale = size;
            var renderer = made.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            if (material != Solid) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Paint(renderer, colour);
            return renderer;
        }

        public LineRenderer Line(Color colour, float thick, Transform parent, int points, bool loop = false)
        {
            var line = new GameObject("Line").AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = colour.a < 1 || loop ? Faint : Glow;
            line.positionCount = points;
            line.widthMultiplier = thick;
            line.loop = loop;
            line.useWorldSpace = !loop;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Paint(line, colour);
            return line;
        }

        public static void Paint(Renderer renderer, Color colour)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor(BaseColour, colour);
            renderer.SetPropertyBlock(block);
        }

        public static Color Colour(string hex, float alpha = 1)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            c.a = alpha;
            return c;
        }
    }
}
