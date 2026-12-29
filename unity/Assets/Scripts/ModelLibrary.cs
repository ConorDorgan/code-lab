using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>The course models by file name, so courses can be built while the game runs. Filled in by Rigger Run > Rebuild Courses Scene.</summary>
    public sealed class ModelLibrary : ScriptableObject
    {
        public GameObject[] Models = new GameObject[0];
        public RuntimeAnimatorController Dog;

        private Dictionary<string, GameObject> _byName;

        /// <summary>Puts a model in the course, inside a holder so its own import rotation and scale are left alone.</summary>
        public Transform Put(string model, Transform parent, Vector3 at, float turn = 0, float size = 1)
        {
            if (_byName == null || _byName.Count != Models.Length)
            {
                _byName = new Dictionary<string, GameObject>();
                foreach (var m in Models) _byName[m.name] = m;
            }
            if (!_byName.TryGetValue(model, out var original)) throw new KeyNotFoundException($"There's no model called {model}. Rebuild the courses scene if it's new.");
            var holder = new GameObject(model).transform;
            holder.SetParent(parent, false);
            holder.localPosition = at;
            holder.localRotation = Quaternion.Euler(0, turn, 0);
            holder.localScale = Vector3.one * size;
            Instantiate(original, holder, false);
            return holder;
        }
    }
}
