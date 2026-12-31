using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace FootRace
{
    /// <summary>One model the owner put in, with where it goes and what they want done with it. Saved as request.json beside the model; docs/WORKSHOP.md is how to act on it.</summary>
    [Serializable]
    public sealed class ModelRequest
    {
        public const string Draft = "draft", Sent = "sent", Done = "done";

        public string Id, Name, File;
        public string State = Draft;
        /// <summary>The model in the game it takes the place of, or empty for something new, which is a Kind.</summary>
        public string Replaces = "", Kind = "";
        /// <summary>What the owner wrote, and what was answered once it was done.</summary>
        public string Notes = "", Reply = "";
        /// <summary>Drawn instead of the real one, on this computer only.</summary>
        public bool Try;

        // What was chosen: times as big as it needs to be to fit (metres for something new), degrees, and shares of the size of what it replaces.
        public float Size = 1;
        public Vector3 Turn, Move;

        // Worked out from those. A point of the model as Unity loads it ends up at At + Turned * (point * Scale), in metres, facing +z.
        public float Scale = 1;
        public Vector3 At;
        public Quaternion Turned = Quaternion.identity;
        public Vector3 Middle, Whole; // the box it then fills
        public int Triangles;

        public bool IsNew => Replaces.Length == 0;
    }

    /// <summary>Where uploaded models are kept: "workshop" beside the project when played from the editor, and with the game's saved files otherwise.</summary>
    public static class Workshop
    {
        public static readonly string[] Endings = { "glb", "fbx", "obj" };
        public const long MostBytes = 200L << 20;

        private const string Request = "request.json";

        public static string Folder =>
#if UNITY_EDITOR
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../workshop"));
#else
            Path.Combine(Application.persistentDataPath, "workshop");
#endif

        public static string FolderOf(ModelRequest r) => Path.Combine(Folder, r.Id);
        public static string PathOf(ModelRequest r) => Path.Combine(FolderOf(r), r.File);

        public static List<ModelRequest> All()
        {
            var all = new List<ModelRequest>();
            if (!Directory.Exists(Folder)) return all;
            foreach (var folder in Directory.GetDirectories(Folder).OrderBy(Directory.GetCreationTimeUtc))
            {
                string path = Path.Combine(folder, Request);
                if (!File.Exists(path)) continue;
                try
                {
                    var r = JsonUtility.FromJson<ModelRequest>(File.ReadAllText(path));
                    r.Id = Path.GetFileName(folder);
                    r.File = Path.GetFileName(r.File); // never anywhere but its own folder
                    if (File.Exists(PathOf(r))) all.Add(r);
                }
                catch (ArgumentException e) { Debug.LogWarning($"Can't read {path}: {e.Message}"); }
            }
            return all;
        }

        public static void Save(ModelRequest r) => File.WriteAllText(Path.Combine(FolderOf(r), Request), JsonUtility.ToJson(r, true));

        /// <summary>Copies a model in. Throws with words to show the player if it can't be used.</summary>
        public static ModelRequest Take(string path)
        {
            var file = new FileInfo(path);
            string ending = file.Extension.TrimStart('.').ToLowerInvariant();
            if (!Endings.Contains(ending)) throw new WorkshopException($"That's a .{ending} file. Save the model as .glb or .fbx and try again.");
            if (!Application.isEditor && ending != "glb") throw new WorkshopException("The finished game can only open .glb models. Save it as .glb and try again.");
            if (!file.Exists) throw new WorkshopException("That file isn't there any more.");
            if (file.Length > MostBytes) throw new WorkshopException("That file is over 200 MB. Make the model or its pictures smaller first.");
            if (ending == "glb" && !IsGlb(path)) throw new WorkshopException("That isn't really a .glb file. Export the model again and try that.");

            string name = Path.GetFileNameWithoutExtension(file.Name), plain = Plain(name), id = plain;
            for (int i = 2; Directory.Exists(Path.Combine(Folder, id)); i++) id = $"{plain}_{i}";
            var made = new ModelRequest { Id = id, Name = name, File = "model." + ending };
            Directory.CreateDirectory(FolderOf(made));
            file.CopyTo(PathOf(made));
            if (ending == "obj") TakeColours(file, FolderOf(made));
            Save(made);
            return made;
        }

        private static bool IsGlb(string path)
        {
            using var file = File.OpenRead(path);
            var start = new byte[4];
            return file.Read(start, 0, 4) == 4 && Encoding.ASCII.GetString(start) == "glTF";
        }

        /// <summary>An .obj keeps its colours in another file, and that one names its pictures.</summary>
        private static void TakeColours(FileInfo obj, string to)
        {
            void Copy(string named, Action<string> then = null)
            {
                string from = Path.Combine(obj.DirectoryName, Path.GetFileName(named.Trim())), copy = Path.Combine(to, Path.GetFileName(named.Trim()));
                if (!File.Exists(from) || File.Exists(copy)) return;
                File.Copy(from, copy);
                then?.Invoke(from);
            }
            foreach (var line in File.ReadLines(obj.FullName).Where(l => l.StartsWith("mtllib ", StringComparison.Ordinal)))
                Copy(line.Substring(7), colours =>
                {
                    foreach (var picture in File.ReadLines(colours).Select(l => l.Trim()).Where(l => l.StartsWith("map_", StringComparison.OrdinalIgnoreCase) && l.Contains(' '))) Copy(picture.Substring(picture.LastIndexOf(' ')));
                });
        }

        public static void Remove(ModelRequest r)
        {
            WorkshopModels.Forget(r);
            Directory.Delete(FolderOf(r), true);
        }

        private static string Plain(string name)
        {
            var words = new StringBuilder();
            foreach (char c in name.ToLowerInvariant())
                if (c < 128 && char.IsLetterOrDigit(c)) words.Append(c);
                else if (words.Length > 0 && words[words.Length - 1] != '_') words.Append('_');
            string made = words.ToString().Trim('_');
            return made.Length == 0 ? "model" : made.Length > 40 ? made.Substring(0, 40) : made;
        }

        // ---------- Where it goes ----------

        /// <summary>Works out where it ends up. raw is the box the model fills as it's loaded, and old the box of what it replaces.</summary>
        public static void Place(ModelRequest r, Bounds raw, Bounds? old)
        {
            float big = Mathf.Max(1e-5f, Longest(raw)), fit = old.HasValue ? Longest(old.Value) : 1;
            r.Turned = Quaternion.Euler(r.Turn);
            r.Scale = fit / big * r.Size;
            var turned = Around(raw, r.Turned, r.Scale);
            // Something new stands on the ground. A replacement has its middle where the old one's was.
            var goal = old?.center ?? Vector3.up * turned.extents.y;
            r.At = goal + r.Move * (old.HasValue ? fit : r.Size) - turned.center;
            r.Middle = turned.center + r.At;
            r.Whole = turned.size;
        }

        public static float Longest(Bounds b) => Mathf.Max(b.size.x, b.size.y, b.size.z);

        private static Bounds Around(Bounds box, Quaternion turn, float scale)
        {
            var made = new Bounds(turn * box.center * scale, Vector3.zero);
            for (int i = 0; i < 8; i++) made.Encapsulate(turn * (box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1))) * scale);
            return made;
        }
    }

    /// <summary>Something the player can put right, in words for them.</summary>
    public sealed class WorkshopException : Exception
    {
        public WorkshopException(string words) : base(words) { }
    }
}
