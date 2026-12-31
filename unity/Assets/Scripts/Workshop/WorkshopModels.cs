using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Logging;
using GLTFast.Materials;
using GLTFast.Schema;
using UnityEngine;
using Material = UnityEngine.Material;
using Mesh = UnityEngine.Mesh;
using Object = UnityEngine.Object;

namespace FootRace
{
    /// <summary>Loads uploaded models while the game runs, and puts the ones being tried in place of the game's own.</summary>
    public static class WorkshopModels
    {
        private sealed class Loaded
        {
            public GameObject Model;
            public GltfImport From; // owns the meshes and pictures
        }

        private static readonly Dictionary<string, Task<Loaded>> Models = new Dictionary<string, Task<Loaded>>();
        private static readonly Dictionary<string, (ModelRequest Request, GameObject Model)> Tried = new Dictionary<string, (ModelRequest, GameObject)>();
        private static readonly Dictionary<string, GameObject> StandIns = new Dictionary<string, GameObject>();
        private static Transform _store;

        /// <summary>What's being tried has changed since the scene was made, and most of it only looks for its models then.</summary>
        public static bool Changed { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear()
        {
            Models.Clear();
            Tried.Clear();
            StandIns.Clear();
            _store = null;
            Changed = false;
        }

        /// <summary>Loads whatever is being tried. The title makes the scene again once it's here.</summary>
        public static async void Begin(ModelLibrary library)
        {
            if (Tried.Count > 0) return;
            foreach (var r in Workshop.All().Where(r => r.Try && !r.IsNew))
            {
                try { await Try(r, library); }
                catch (Exception e) { Debug.LogWarning($"Can't try {r.Name}: {e.Message}"); }
            }
        }

        public static async Task Try(ModelRequest r, ModelLibrary library)
        {
            var model = await Load(r, library);
            foreach (var other in Tried.Where(t => t.Value.Request.Id == r.Id).Select(t => t.Key).ToList()) Drop(other);
            if (r.Try && !r.IsNew)
            {
                Drop(r.Replaces);
                Tried[r.Replaces] = (r, model);
            }
            Changed = true;
        }

        private static void Drop(string replaced)
        {
            Tried.Remove(replaced);
            if (StandIns.TryGetValue(replaced, out var made) && made) Object.Destroy(made);
            StandIns.Remove(replaced);
        }

        /// <summary>What to use for one of the game's models: the model itself unless another is being tried.</summary>
        internal static GameObject InsteadOf(string name, GameObject original)
        {
            if (Tried.Count == 0 || !Tried.TryGetValue(name, out var tried)) return original;
            if (StandIns.TryGetValue(name, out var made) && made) return made;
            // The old one without its shapes, so whatever looks for the end of a barrel or a part that moves still finds it.
            made = Object.Instantiate(original, Store, false);
            made.name = original.name;
            foreach (var one in made.GetComponentsInChildren<Plainer>(true)) Object.DestroyImmediate(one);
            foreach (var one in made.GetComponentsInChildren<Insides>(true)) Object.DestroyImmediate(one);
            foreach (var one in made.GetComponentsInChildren<Renderer>(true)) Object.DestroyImmediate(one);
            foreach (var one in made.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(one);
            var put = Put(tried.Request, tried.Model, Store);
            put.name = "Body";
            put.SetParent(made.transform, true);
            return StandIns[name] = made;
        }

        /// <summary>A copy, where the request says it goes.</summary>
        public static Transform Put(ModelRequest r, GameObject model, Transform parent)
        {
            var put = new GameObject(r.Name).transform;
            put.SetParent(parent, false);
            Object.Instantiate(model, put, false);
            put.localPosition = r.At;
            put.localRotation = r.Turned;
            put.localScale = Vector3.one * r.Scale;
            return put;
        }

        /// <summary>Hidden, so what's in it is never drawn, but copies of it are.</summary>
        private static Transform Store
        {
            get
            {
                if (_store) return _store;
                var made = new GameObject("Workshop Models");
                made.SetActive(false);
                Object.DontDestroyOnLoad(made);
                return _store = made.transform;
            }
        }

        public static void Forget(ModelRequest r)
        {
            foreach (var other in Tried.Where(t => t.Value.Request.Id == r.Id).Select(t => t.Key).ToList()) { Drop(other); Changed = true; }
            if (Models.TryGetValue(r.Id, out var task) && task.Status == TaskStatus.RanToCompletion)
            {
                Object.Destroy(task.Result.Model);
                task.Result.From?.Dispose();
            }
            Models.Remove(r.Id);
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.DeleteAsset(Imported + r.Id);
#endif
        }

        public static async Task<GameObject> Load(ModelRequest r, ModelLibrary library)
        {
            if (!Models.TryGetValue(r.Id, out var task)) Models[r.Id] = task = r.File.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) ? LoadGlb(r, library) : Task.FromResult(LoadHere(r));
            try { return (await task).Model; }
            catch { Models.Remove(r.Id); throw; }
        }

        private static async Task<Loaded> LoadGlb(ModelRequest r, ModelLibrary library)
        {
            var log = new CollectingLogger();
            var gltf = new GltfImport(null, null, new Paints(library), log);
            var model = new GameObject(r.Id);
            model.transform.SetParent(Store, false);
            bool fine = await gltf.Load(File.ReadAllBytes(Workshop.PathOf(r)), new Uri(Workshop.PathOf(r))) && await gltf.InstantiateMainSceneAsync(model.transform);
            if (fine && model.GetComponentInChildren<Renderer>(true)) return new Loaded { Model = Tidy(model), From = gltf };
            Object.Destroy(model);
            gltf.Dispose();
            string why = log.Items == null ? "" : string.Join(" ", log.Items.Where(i => i.Type == LogType.Error).Select(i => i.ToString()));
            if (why.IndexOf("draco", StringComparison.OrdinalIgnoreCase) >= 0) throw new WorkshopException("That .glb is squashed with Draco. Export it again with compression turned off.");
            if (why.Length > 0) Debug.LogWarning($"{r.Name}: {why}");
            throw new WorkshopException("There's nothing in that file I can show. Export it again as .glb.");
        }

        /// <summary>The editor imports the kinds only it can read, into a folder that git leaves out.</summary>
        private static Loaded LoadHere(ModelRequest r)
        {
#if UNITY_EDITOR
            string folder = Imported + r.Id, full = Path.GetFullPath(folder);
            Directory.CreateDirectory(full);
            foreach (var file in Directory.GetFiles(Workshop.FolderOf(r)))
                if (!file.EndsWith("request.json", StringComparison.Ordinal) && !file.EndsWith("picture.png", StringComparison.Ordinal)) File.Copy(file, Path.Combine(full, Path.GetFileName(file)), true);
            UnityEditor.AssetDatabase.Refresh();
            // Pictures packed inside an .fbx aren't used until they're taken out of it.
            if (Directory.GetFiles(full).Length <= 2 && UnityEditor.AssetImporter.GetAtPath($"{folder}/{r.File}") is UnityEditor.ModelImporter importer && importer.ExtractTextures(folder))
            {
                foreach (var file in Directory.GetFiles(full).Where(f => !f.EndsWith(".meta", StringComparison.Ordinal) && !f.EndsWith(r.File, StringComparison.Ordinal)))
                    UnityEditor.AssetDatabase.ImportAsset($"{folder}/{Path.GetFileName(file)}");
                UnityEditor.AssetDatabase.ImportAsset($"{folder}/{r.File}", UnityEditor.ImportAssetOptions.ForceUpdate);
            }
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{r.File}");
            if (!asset || !asset.GetComponentInChildren<Renderer>(true)) throw new WorkshopException("There's nothing in that file I can show. Export it again as .glb.");
            var model = new GameObject(r.Id);
            model.transform.SetParent(Store, false);
            Object.Instantiate(asset, model.transform, false);
            return new Loaded { Model = Tidy(model) };
#else
            throw new WorkshopException("The finished game can only open .glb models.");
#endif
        }
#if UNITY_EDITOR
        private const string Imported = "Assets/Workshop/";
#endif

        /// <summary>Some files bring lights, cameras and things that move by themselves.</summary>
        private static GameObject Tidy(GameObject model)
        {
            foreach (var extra in model.GetComponentsInChildren<Behaviour>(true)) Object.DestroyImmediate(extra);
            return model;
        }

        // ---------- Measuring ----------

        /// <summary>The box a model fills, as seen by whatever it's put in.</summary>
        public static Bounds Box(GameObject model)
        {
            Bounds? all = null;
            foreach (var part in model.GetComponentsInChildren<Renderer>(true))
            {
                var mesh = MeshOf(part);
                if (!mesh) continue;
                var into = model.transform.parent ? model.transform.parent.worldToLocalMatrix * part.transform.localToWorldMatrix : part.transform.localToWorldMatrix;
                var box = part is SkinnedMeshRenderer skin && skin.rootBone ? skin.localBounds : mesh.bounds;
                if (part is SkinnedMeshRenderer s && s.rootBone) into = (model.transform.parent ? model.transform.parent.worldToLocalMatrix : Matrix4x4.identity) * s.rootBone.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var at = into.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1)));
                    if (all.HasValue) { var b = all.Value; b.Encapsulate(at); all = b; }
                    else all = new Bounds(at, Vector3.zero);
                }
            }
            return all ?? new Bounds(Vector3.zero, Vector3.one);
        }

        public static int Triangles(GameObject model)
        {
            long corners = 0;
            foreach (var part in model.GetComponentsInChildren<Renderer>(true))
                if (MeshOf(part) is Mesh mesh && mesh) for (int i = 0; i < mesh.subMeshCount; i++) corners += mesh.GetIndexCount(i);
            return (int)(corners / 3);
        }

        private static Mesh MeshOf(Renderer part) => part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;

        // ---------- Colours ----------

        /// <summary>Gives uploaded models the game's own kind of material, so they're lit like everything else and need no shaders of their own.</summary>
        private sealed class Paints : IMaterialGenerator
        {
            private readonly ModelLibrary _library;
            public Paints(ModelLibrary library) => _library = library;
            public void SetLogger(ICodeLogger logger) { }
            public Material GetDefaultMaterial(bool pointsSupport = false) => new Material(_library.Solid);

            public Material GenerateMaterial(MaterialBase from, IGltfReadable gltf, bool pointsSupport = false)
            {
                bool clear = from.GetAlphaMode() == MaterialBase.AlphaMode.Blend;
                var made = new Material(clear ? _library.Clear : _library.Solid) { name = from.name ?? "Material" };
                var paint = from.PbrMetallicRoughness;
                if (paint != null)
                {
                    made.SetColor("_BaseColor", paint.BaseColor.gamma);
                    Picture(made, "_BaseMap", paint.BaseColorTexture, gltf);
                    // With a picture of how shiny it is the numbers mean nothing alone.
                    bool plain = paint.MetallicRoughnessTexture == null || paint.MetallicRoughnessTexture.index < 0;
                    made.SetFloat("_Metallic", plain ? paint.metallicFactor : 0);
                    made.SetFloat("_Smoothness", plain ? 1 - paint.roughnessFactor : 0.3f);
                }
                if (Picture(made, "_BumpMap", from.NormalTexture, gltf)) made.EnableKeyword("_NORMALMAP");
                bool glows = Picture(made, "_EmissionMap", from.EmissiveTexture, gltf);
                if (glows || from.Emissive.maxColorComponent > 0)
                {
                    made.SetColor("_EmissionColor", from.Emissive);
                    made.EnableKeyword("_EMISSION");
                }
                if (from.GetAlphaMode() == MaterialBase.AlphaMode.Mask)
                {
                    made.SetFloat("_AlphaClip", 1);
                    made.SetFloat("_Cutoff", from.alphaCutoff);
                    made.EnableKeyword("_ALPHATEST_ON");
                }
                if (from.doubleSided) made.SetFloat("_Cull", 0);
                return made;
            }

            private static bool Picture(Material on, string where, TextureInfoBase info, IGltfReadable gltf)
            {
                if (info == null || info.index < 0) return false;
                var picture = gltf.GetTexture(info.index);
                if (!picture) return false;
                on.SetTexture(where, picture);
                if (gltf.IsTextureYFlipped(info.index))
                {
                    on.SetTextureScale(where, new Vector2(1, -1));
                    on.SetTextureOffset(where, new Vector2(0, 1));
                }
                return true;
            }
        }
    }
}
