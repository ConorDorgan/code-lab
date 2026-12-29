using UnityEngine;

namespace FootRace
{
    /// <summary>Which outline something is drawn with. The colours are in Assets/Settings/Outlines.asset, set by Rigger Run > Rebuild Courses Scene.</summary>
    public static class Outlines
    {
        /// <summary>The names in Project Settings > Tags and Layers, which the outline package looks for.</summary>
        public const string Pickup = "Outline_1", Target = "Outline_2";

        private static uint All => RenderingLayerMask.GetMask(Pickup, Target);

        /// <summary>Outlines a model and everything in it, or stops when outline is null. They show through walls.</summary>
        public static void Set(Transform thing, string outline)
        {
            uint mask = outline == null ? 0 : (uint)RenderingLayerMask.GetMask(outline);
            foreach (var part in thing.GetComponentsInChildren<Renderer>(true)) part.renderingLayerMask = (part.renderingLayerMask & ~All) | mask;
        }
    }
}
