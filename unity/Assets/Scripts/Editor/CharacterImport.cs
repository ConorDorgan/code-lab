using System.Linq;
using UnityEditor;

namespace FootRace.Editor
{
    /// <summary>Import settings for the runner and the dog, so re-running their Blender scripts needs no clicking in Unity.</summary>
    public sealed class CharacterImport : AssetPostprocessor
    {
        public const string Runner = "Assets/models/characters/runner.fbx", Dog = "Assets/models/characters/dog.fbx";

        private static readonly string[] Loops = 
        {
            "Idle", "Walk", "Jog", "Run", "Sprint", "WalkBack", "RunBack", "CrouchWalk", "Fall", "Skid", "Slide", "Crouch", "Victory", "BellySlide",
            "LedgeHang", "WallRunLeft", "WallRunRight", "Scared", "PistolAim", "RifleAim", "SpearAim"
        };

        /// <summary>Blender names clips "Rig|Run".</summary>
        public static string ClipName(string take) => take.Substring(take.LastIndexOf('|') + 1);

        private bool IsCharacter => assetPath == Runner || assetPath == Dog;

        private void OnPreprocessModel()
        {
            if (IsCharacter) ((ModelImporter)assetImporter).animationType = ModelImporterAnimationType.Generic;
        }

        private void OnPreprocessAnimation()
        {
            if (!IsCharacter) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = ClipName(clip.takeName);
                clip.loopTime = Loops.Contains(clip.name);
            }
            importer.clipAnimations = clips;
        }

        public override uint GetVersion() => 4;
    }
}
