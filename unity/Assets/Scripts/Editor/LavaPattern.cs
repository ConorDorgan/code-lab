using System.IO;
using UnityEditor;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>Makes the one picture the lava and rock are patterned with. It repeats without a seam. Red is how far from the edge of a plate, green is soft clouds, blue is a number for each plate, and alpha is fine grain.</summary>
    public static class LavaPattern
    {
        private const string Path = "Assets/Materials/LavaPattern.png";
        private const int Size = 512, Plates = 9;

        public static Texture2D Get()
        {
            if (!File.Exists(Path)) Make();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
        }

        private static void Make()
        {
            var random = new System.Random(5);
            var spots = new Vector3[Plates, Plates];
            for (int y = 0; y < Plates; y++)
                for (int x = 0; x < Plates; x++) spots[x, y] = new Vector3((float)random.NextDouble() * 0.86f, (float)random.NextDouble() * 0.86f, (float)random.NextDouble());
            var colours = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = (float)x / Size, v = (float)y / Size;
                    float wu = u + (Clouds(u, v, 6, 2, 11) - 0.5f) * 0.07f, wv = v + (Clouds(u, v, 6, 2, 37) - 0.5f) * 0.07f;
                    float first = 9, second = 9, plate = 0;
                    int cx = Mathf.FloorToInt(wu * Plates), cy = Mathf.FloorToInt(wv * Plates);
                    for (int j = -1; j <= 1; j++)
                        for (int i = -1; i <= 1; i++)
                        {
                            var s = spots[(cx + i + Plates * 2) % Plates, (cy + j + Plates * 2) % Plates];
                            float away = new Vector2(cx + i + s.x - wu * Plates, cy + j + s.y - wv * Plates).magnitude;
                            if (away < first) { second = first; first = away; plate = s.z; }
                            else if (away < second) second = away;
                        }
                    float soft = Mathf.Clamp01((Clouds(u, v, 3, 5, 71) - 0.5f) * 1.7f + 0.5f), grain = Mathf.Clamp01((Clouds(u, v, 24, 3, 93) - 0.5f) * 1.6f + 0.5f);
                    colours[y * Size + x] = new Color(Mathf.Clamp01(second - first), soft, plate, grain);
                }
            var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            picture.SetPixels(colours);
            File.WriteAllBytes(Path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(Path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Path);
            importer.sRGBTexture = false;
            importer.alphaIsTransparency = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4; // it's nearly always seen at a slant
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        /// <summary>Layers of noise that meet themselves at the edges.</summary>
        private static float Clouds(float u, float v, int cells, int layers, int seed)
        {
            float sum = 0, size = 0.5f, most = 0;
            for (int i = 0; i < layers; i++, size *= 0.5f, cells *= 2)
            {
                sum += Bumps(u * cells, v * cells, cells, seed + i * 17) * size;
                most += size;
            }
            return sum / most;
        }

        private static float Bumps(float x, float y, int cells, int seed)
        {
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            float s = Mathf.SmoothStep(0, 1, x - i), t = Mathf.SmoothStep(0, 1, y - j);
            float At(int a, int b)
            {
                unchecked
                {
                    uint n = (uint)((a % cells + cells) % cells * 374761393 + (b % cells + cells) % cells * 668265263 + seed * 1274126177);
                    n = (n ^ n >> 13) * 1274126177;
                    return ((n ^ n >> 16) & 0xffff) / 65535f;
                }
            }
            return Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), s), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), s), t);
        }
    }
}
