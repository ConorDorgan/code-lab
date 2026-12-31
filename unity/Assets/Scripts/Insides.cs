using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Models are drawn without the faces buried inside them (Editor/ModelImport.cs puts this on each). The camera can fly through a platform
    /// after a fall, and from in there those faces show, so whatever it's in or nearly in is drawn whole.
    /// </summary>
    public sealed class Insides : MonoBehaviour
    {
        private const float Near = 0.5f; // metres

        private static readonly List<Insides> All = new List<Insides>();

        public Mesh Outside, Whole;
        public MeshFilter Filter;
        public Renderer Drawn;

        private bool _isWhole;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>They're all drawn from outside again.</summary>
        internal static void Forget()
        {
            foreach (var one in All) one._isWhole = false;
        }

        /// <summary>Once a frame, when the camera is where it'll draw from.</summary>
        public static void Look(Vector3 eye)
        {
            if (Plainer.IsOn) return; // low poly models don't have a version with the insides
            foreach (var one in All)
            {
                bool whole = one.Drawn.bounds.SqrDistance(eye) < Near * Near;
                if (whole == one._isWhole) continue;
                one._isWhole = whole;
                one.Filter.sharedMesh = whole ? one.Whole : one.Outside;
            }
        }
    }
}
