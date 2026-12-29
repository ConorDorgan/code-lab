using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>Leans a picture over, the way the lettering leans.</summary>
    public sealed class Slant : UnityEngine.UI.BaseMeshEffect
    {
        public float Lean = 0.16f; // sideways for each step up

        public override void ModifyMesh(UnityEngine.UI.VertexHelper mesh)
        {
            if (!IsActive()) return;
            float middle = ((RectTransform)transform).rect.center.y;
            var v = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref v, i);
                v.position.x += (v.position.y - middle) * Lean;
                mesh.SetUIVertex(v, i);
            }
        }
    }
}
