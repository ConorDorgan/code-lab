using System.IO;
using UnityEditor;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>Takes the picture of each course that Match Setup shows. Run it while playing, after adding or changing a course, then rebuild the scene.</summary>
    public static class CoursePictures
    {
        private const string Folder = "Assets/UI/Courses";
        private const int Wide = 384, Tall = 216;

        [MenuItem("Rigger Run/Take Course Pictures (While Playing)", true)]
        private static bool CanDraw() => Application.isPlaying;

        [MenuItem("Rigger Run/Take Course Pictures (While Playing)")]
        public static void Draw()
        {
            Directory.CreateDirectory(Folder);
            var game = Object.FindAnyObjectByType<Game>();
            for (int i = 0; i < game.Courses.Count; i++) Draw(game, i);
            AssetDatabase.Refresh();
            foreach (var course in game.Courses)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath($"{Folder}/{course.Id}.png");
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        public static void Draw(Game game, int index)
        {
            foreach (Transform old in game.View.transform) old.gameObject.SetActive(false); // Destroy waits until the end of the frame
            game.Load(index);
            var blocks = game.Race.Run.Blocks;
            // From behind and above a third of the way along, looking ahead, where a course is usually busiest.
            float from = (float)blocks[0].Z, to = (float)blocks[blocks.Count - 1].Z;
            Vector3 On(float share)
            {
                Block near = blocks[0];
                foreach (var b in blocks)
                    if (Mathf.Abs((float)b.Z - Mathf.Lerp(from, to, share)) < Mathf.Abs((float)near.Z - Mathf.Lerp(from, to, share))) near = b;
                return new Vector3((float)near.X, (float)near.Y, (float)near.Z);
            }
            Vector3 start = On(0.3f), end = On(0.55f);
            var camera = game.Camera;
            var (place, turn, view) = (camera.transform.position, camera.transform.rotation, camera.fieldOfView);
            camera.transform.position = start + new Vector3(17, 15, -24);
            camera.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(start, end, 0.45f) - camera.transform.position);
            camera.fieldOfView = 42;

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
            File.WriteAllBytes($"{Folder}/{game.Courses[index].Id}.png", picture.EncodeToPNG());
            Object.Destroy(picture);
            camera.transform.SetPositionAndRotation(place, turn);
            camera.fieldOfView = view;
        }
    }
}
