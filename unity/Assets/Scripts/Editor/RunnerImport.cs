using System.Linq;
using UnityEditor;

namespace FootRace.Editor
{
    /// <summary>Import settings for runner.fbx, so re-running the Blender script needs no clicking in Unity.</summary>
    public sealed class RunnerImport : AssetPostprocessor
    {
        public const string Model = "Assets/models/characters/runner.fbx";

        private static readonly string[] Loops = { "Idle", "Run", "Fall", "Victory", "BellySlide", "LedgeHang", "WallRunLeft", "WallRunRight" };

        /// <summary>Blender names clips "Rig|Run".</summary>
        public static string ClipName(string take) => take.Substring(take.LastIndexOf('|') + 1);

        private void OnPreprocessModel()
        {
            if (assetPath != Model) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
        }

        private void OnPreprocessAnimation()
        {
            if (assetPath != Model) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = ClipName(clip.takeName);
                clip.loopTime = Loops.Contains(clip.name);
            }
            importer.clipAnimations = clips;
        }

        public override uint GetVersion() => 1;
    }
}
