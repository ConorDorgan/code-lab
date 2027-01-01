using System.IO;
using UnityEditor;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>Takes the pictures of courses and arenas for the menus. Run it while playing, after adding or changing one, then rebuild the scene.</summary>
    public static class CoursePictures
    {
        private const string Folder = "Assets/UI/Courses", Arenas = "Assets/UI/Arenas";
        private const int Wide = 768, Tall = 432;

        [MenuItem("Rigger Run/Take Course Pictures (While Playing)", true)]
        private static bool CanDraw() => Application.isPlaying;

        [MenuItem("Rigger Run/Take Course Pictures (While Playing)")]
        public static void Draw()
        {
            Directory.CreateDirectory(Folder);
            var game = Object.FindAnyObjectByType<Game>();
            game.Arena.Gun.Hide();
            for (int i = 0; i < game.Courses.Count; i++) Draw(game, i);
            foreach (var course in game.Courses) Import($"{Folder}/{course.Id}.png");
        }

        [MenuItem("Rigger Run/Take Arena Pictures (While Playing)", true)]
        private static bool CanDrawArenas() => Application.isPlaying;

        [MenuItem("Rigger Run/Take Arena Pictures (While Playing)")]
        public static void DrawArenas()
        {
            Directory.CreateDirectory(Arenas);
            var game = Object.FindAnyObjectByType<Game>();
            game.Arena.Gun.Hide();
            game.View.Root.gameObject.SetActive(false);
            game.Runner.Animator.gameObject.SetActive(false);
            foreach (var map in ArenaMaps.All)
            {
                var run = map.Build();
                game.Arena.Map.Show(map, run);
                // From above the spawn that sees furthest over the arena.
                Vector3 to = CourseView.ToUnity(map.Hill) + Vector3.up, best = Vector3.zero;
                float most = -1;
                foreach (var spot in map.Spawns)
                    foreach (float up in new[] { 2.5f, 4.5f, 6.5f, 9 })
                    {
                        var eye = spot.At + System.Numerics.Vector3.UnitY * up;
                        if (!run.Clear(spot.At + System.Numerics.Vector3.UnitY * 0.5f, eye)) continue;
                        float seen = 0;
                        foreach (int down in new[] { 0, 14 })
                        for (int turn = -40; turn <= 40; turn += 8)
                        {
                            var way = Quaternion.Euler(down, turn, 0) * (to - CourseView.ToUnity(eye)).normalized * 45;
                            float share = run.Cover(eye, new System.Numerics.Vector3(way.x, way.y, way.z)).Share;
                            seen += share < 0.2f ? -1 : share; // nothing right in front
                        }
                        if (seen > most) (most, best) = (seen, CourseView.ToUnity(eye));
                    }
                game.Arena.Map.Draw(1, best);
                Take(game.Camera, best, Quaternion.LookRotation(to - best), 58, $"{Arenas}/{map.Id}.png");
            }
            game.Arena.Map.Clear();
            game.View.Root.gameObject.SetActive(true);
            game.Runner.Animator.gameObject.SetActive(true);
            foreach (var map in ArenaMaps.All) Import($"{Arenas}/{map.Id}.png");
        }

        private static void Import(string file)
        {
            AssetDatabase.ImportAsset(file);
            var importer = (TextureImporter)AssetImporter.GetAtPath(file);
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        public static void Draw(Game game, int index)
        {
            foreach (Transform old in game.View.transform) old.gameObject.SetActive(false); // Destroy waits until the end of the frame
            game.Load(index);
            var blocks = game.Race.Run.Blocks;
            // From just behind and above the 45 metres with the most going on.
            const float span = 45;
            Block first = blocks[0];
            int most = -1;
            foreach (var b in blocks)
            {
                if (b.IsSafe && b.Plan.IsCheckpoint) continue; // an empty island would fill the picture
                int busy = 0;
                foreach (var o in blocks) if (o.Z >= b.Z && o.Z < b.Z + span) busy += Mathf.Min(4, o.Dangers.Count) + (o.Is != null ? 1 : 0);
                if (busy > most) (most, first) = (busy, b);
            }
            Vector3 start = CourseView.ToUnity(first.Plan.Top) - Vector3.forward * (first.Plan.Length / 2);
            var eye = start + new Vector3(8, 8.5f, -9);
            for (int i = 0; i < 90; i++) game.Race.Step(default); // so there are balls in the air
            game.View.Draw(1, 0.02f, eye);
            Take(game.Camera, eye, Quaternion.LookRotation(start + new Vector3(0, 0, 14) - eye), 50, $"{Folder}/{game.Courses[index].Id}.png");
        }

        private static void Take(Camera camera, Vector3 eye, Quaternion way, float wide, string file)
        {
            var (place, turn, view) = (camera.transform.position, camera.transform.rotation, camera.fieldOfView);
            camera.transform.SetPositionAndRotation(eye, way);
            camera.fieldOfView = wide;

            var target = RenderTexture.GetTemporary(Wide * 2, Tall * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var small = RenderTexture.GetTemporary(Wide, Tall, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            Graphics.Blit(target, small);
            RenderTexture.active = small;
            var picture = new Texture2D(Wide, Tall, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Wide, Tall), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(target);
            RenderTexture.ReleaseTemporary(small);
            File.WriteAllBytes(file, picture.EncodeToPNG());
            Object.Destroy(picture);
            camera.transform.SetPositionAndRotation(place, turn);
            camera.fieldOfView = view;
        }
    }
}
