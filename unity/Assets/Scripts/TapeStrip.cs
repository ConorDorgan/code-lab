using UnityEngine;

namespace FootRace
{
    /// <summary>Repeats a picture along its whole length without stretching it, whatever the shape of the screen.</summary>
    [ExecuteAlways, RequireComponent(typeof(UnityEngine.UI.RawImage))]
    public sealed class TapeStrip : MonoBehaviour
    {
        public float Size = 64; // of one repeat

        private void OnEnable() => OnRectTransformDimensionsChange();

        private void OnRectTransformDimensionsChange()
        {
            if (!TryGetComponent(out UnityEngine.UI.RawImage picture) || Size <= 0) return;
            var size = ((RectTransform)transform).rect.size;
            picture.uvRect = new Rect(picture.uvRect.position, size / Size);
        }
    }
}
