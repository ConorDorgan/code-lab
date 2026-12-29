using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>A piece of course. The origin is the centre of the walkable top, as in PlacedPlatform.Top.</summary>
    public sealed class Platform : MonoBehaviour
    {
        public PlatformKind Kind;
        public float Width = 10, Length = 10;

        public Vector3 Top => transform.position;

        /// <summary>The nearest point to `from` on the platform, ignoring height.</summary>
        public Vector2 Nearest(Vector3 from) => new Vector2(
            Mathf.Clamp(from.x, Top.x - Width / 2, Top.x + Width / 2),
            Mathf.Clamp(from.z, Top.z - Length / 2, Top.z + Length / 2));
    }
}
