using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>The course models by file name, so courses can be built while the game runs. Filled in by Rigger Run > Rebuild Courses Scene.</summary>
    public sealed class ModelLibrary : ScriptableObject
    {
        public GameObject[] Models = new GameObject[0];
        [Tooltip("Which folder each of them is from.")]
        public string[] Folders = new string[0];
        [Tooltip("The crumbling platforms again, in pieces.")]
        public Broken[] Slabs = new Broken[0];
        public RuntimeAnimatorController Dog, Runner;
        [Tooltip("Lit, plain colour, see-through, see-through but hiding what's behind it, and see-through plain colour.")]
        public Material Solid, Glow, Clear, Smoke, Faint;
        public Material Rock, Lava, Embers, Shaft; // the cave
        [Tooltip("Lit, but shadows don't fall on it.")]
        public Material Close;
        [Tooltip("Hit flash with Fresnel rim, and 3D procedural dissolve with glowing edge.")]
        public Material HitRim, Dissolve;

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

        [Tooltip("For GunSolids.")]
        public TextAsset Solids;

        private static readonly int BaseColour = Shader.PropertyToID("_BaseColor");

        // Painting and making shapes happens many times a frame, so nothing here is made twice.
        private static readonly Dictionary<string, Color> Colours = new Dictionary<string, Color>();
        private static readonly Dictionary<PrimitiveType, Mesh> Shapes = new Dictionary<PrimitiveType, Mesh>();
        private static MaterialPropertyBlock _paint;

        private Dictionary<string, GameObject> _byName;

        /// <summary>The model itself, not a copy, or the one being tried in its place from the model workshop.</summary>
        public GameObject Original(string model) => WorkshopModels.InsteadOf(model, Real(model));

        /// <summary>The game's own, whatever is being tried.</summary>
        public GameObject Real(string model)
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

        /// <summary>What a model that comes apart is made of.</summary>
        public Piece[] Pieces(string model) =>
            (System.Array.Find(Slabs, s => s.Model == model) ?? throw new KeyNotFoundException($"There are no pieces of {model}. Rebuild the courses scene if it's new.")).Pieces;

        /// <summary>One of those pieces, where it is in the whole model. It's hidden until it's needed.</summary>
        public static Transform PutPiece(Piece piece, Transform parent)
        {
            var made = new GameObject("Slab");
            made.SetActive(false);
            made.transform.SetParent(parent, false);
            made.transform.localPosition = piece.Middle;
            made.AddComponent<MeshFilter>().sharedMesh = piece.Shape;
            made.AddComponent<MeshRenderer>().sharedMaterial = piece.Colour;
            return made.transform;
        }

        /// <summary>A plain ball, cube or cylinder without a collider.</summary>
        public Renderer Shape(PrimitiveType shape, Material material, Color colour, Transform parent, Vector3 at, Vector3 size)
        {
            if (!Shapes.TryGetValue(shape, out var mesh) || !mesh)
            {
                var whole = GameObject.CreatePrimitive(shape);
                Shapes[shape] = mesh = whole.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(whole);
            }
            return Shape(mesh, material, colour, parent, at, size);
        }

        public Renderer Shape(Mesh mesh, Material material, Color colour, Transform parent, Vector3 at, Vector3 size)
        {
            var made = new GameObject(mesh.name);
            made.transform.SetParent(parent, false);
            made.transform.localPosition = at;
            made.transform.localScale = size;
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = made.AddComponent<MeshRenderer>();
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
            _paint ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(_paint);
            _paint.SetColor(BaseColour, colour);
            renderer.SetPropertyBlock(_paint);
        }

        public static Color Colour(string hex, float alpha = 1)
        {
            if (!Colours.TryGetValue(hex, out var c))
            {
                ColorUtility.TryParseHtmlString(hex, out c);
                Colours[hex] = c;
            }
            c.a = alpha;
            return c;
        }
    }
}
