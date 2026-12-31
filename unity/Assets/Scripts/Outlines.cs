using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>Which outline something is drawn with. The colours are in Assets/Settings/Outlines.asset, set by Rigger Run > Rebuild Courses Scene.</summary>
    public static class Outlines
    {
        /// <summary>The names in Project Settings > Tags and Layers, which the outline package looks for.</summary>
        public const string Pickup = "Outline_1", Target = "Outline_2";

        private static readonly List<Renderer> Outlined = new List<Renderer>();
        private static readonly Plane[] Edges = new Plane[6];

        private static uint All => RenderingLayerMask.GetMask(Pickup, Target);

        /// <summary>Outlines a model and everything in it, or stops when outline is null. They show through walls.</summary>
        public static void Set(Transform thing, string outline)
        {
            uint mask = outline == null ? 0 : (uint)RenderingLayerMask.GetMask(outline);
            foreach (var part in thing.GetComponentsInChildren<Renderer>(true))
            {
                part.renderingLayerMask = (part.renderingLayerMask & ~All) | mask;
                if (mask == 0) Outlined.Remove(part);
                else if (!Outlined.Contains(part)) Outlined.Add(part);
            }
        }

        /// <summary>
        /// Drawing outlines goes over the whole screen twice, even with nothing to outline, so it's skipped unless something outlined is in view.
        /// Call once the camera and everything else is in place.
        /// </summary>
        public static void Look(Camera camera)
        {
            bool any = false;
            uint target = RenderingLayerMask.GetMask(Target); // low poly leaves the rest out
            if (Outlined.Count > 0) GeometryUtility.CalculateFrustumPlanes(camera, Edges);
            for (int i = Outlined.Count - 1; i >= 0 && !any; i--)
            {
                var part = Outlined[i];
                if (!part) Outlined.RemoveAt(i); // its course has gone
                else any = (!Plainer.IsOn || (part.renderingLayerMask & target) != 0) && part.enabled && part.gameObject.activeInHierarchy && GeometryUtility.TestPlanesAABB(Edges, part.bounds);
            }
            OutlineRendererFeature.ForceCullPass = !any;
        }
    }
}
