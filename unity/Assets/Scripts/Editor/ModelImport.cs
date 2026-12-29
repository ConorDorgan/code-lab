using UnityEditor;

namespace FootRace.Editor
{
    /// <summary>
    /// Has Unity make simpler versions of every model, which it draws instead when the difference would be smaller than a pixel. The platforms have tens
    /// of thousands of triangles each, and the shadows draw them all again.
    /// </summary>
    public sealed class ModelImport : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (assetPath.StartsWith("Assets/models/")) ((ModelImporter)assetImporter).generateMeshLods = true;
        }

        public override uint GetVersion() => 1;
    }
}
