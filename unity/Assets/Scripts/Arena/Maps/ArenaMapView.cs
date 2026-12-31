using UnityEngine;

namespace FootRace
{
    /// <summary>Draws an arena and lights it. ArenaMapView.Show replaces whatever arena was there.</summary>
    public sealed class ArenaMapView : MonoBehaviour
    {
        public ModelLibrary Library;
        public void Show(ArenaMap map, CourseRun run) { }
        public void Draw(float dt, Vector3 camera) { }
        /// <summary>Takes the arena away and puts the light back as the courses have it.</summary>
        public void Clear() { }
    }
}
