using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// A model's low poly version, for the Low poly setting. Editor/ModelImport.cs puts this on each part of a model worth making simpler. It has as many colours
    /// as the full one and fills the same space, so nothing else needs to know which is being drawn.
    /// </summary>
    public sealed class Plainer : MonoBehaviour
    {
        private static readonly List<Plainer> All = new List<Plainer>();
        private static readonly int Plain = Shader.PropertyToID("_RigPlain");

        /// <summary>Low poly is on. The shaders know it as _RigPlain, and leave out their patterns.</summary>
        public static bool IsOn { get; private set; }

        public Mesh Full, Low;
        public MeshFilter Filter;
        public SkinnedMeshRenderer Skin;

        public static void Use(bool on)
        {
            Shader.SetGlobalFloat(Plain, on ? 1 : 0);
            if (IsOn == on) return;
            IsOn = on;
            foreach (var one in All) one.Show();
            Insides.Forget();
        }

        private void OnEnable()
        {
            All.Add(this);
            Show();
        }

        private void OnDisable() => All.Remove(this);

        private void Show()
        {
            var mesh = IsOn ? Low : Full;
            if (Skin) { if (Skin.sharedMesh != mesh) Skin.sharedMesh = mesh; }
            else if (Filter && Filter.sharedMesh != mesh) Filter.sharedMesh = mesh;
        }
    }
}
