using UnityEngine;

namespace FootRace
{
    /// <summary>How the gun in view is being carried this frame.</summary>
    public struct GunPose
    {
        public HeldGun Held;
        public float Aimed;     // sights, 0 to 1
        public float Speed;     // metres per second along the ground
        public float Rising;    // and upwards
        public bool Grounded, Sliding;
        public Vector2 Turned;  // degrees the view turned this frame, right and down
    }

    /// <summary>The player's own gun and hands in first person. It's a child of the camera.</summary>
    public sealed class GunView : MonoBehaviour
    {
        public ModelLibrary Library;
        /// <summary>Where the end of the barrel is drawn.</summary>
        public Vector3 Barrel => transform.position;
        /// <summary>The player's sleeves and skin.</summary>
        public void Wear(Color sleeve, Color skin) { }
        public void Draw(GunPose pose, float dt) { }
        public void Hide() { }
    }

    /// <summary>A gun in the hands of a runner seen from outside: a bot, or the player in third person.</summary>
    public sealed class GunInHand : MonoBehaviour
    {
        public Animator Animator;
        public ModelLibrary Library;
        public Vector3 Barrel => transform.position;
        /// <summary>pitch is how far up they look, in degrees.</summary>
        public void Draw(HeldGun held, bool aimed, float pitch, float dt) { }
        public void Hide() { }
    }

    /// <summary>Rockets, bolts and discs in the air.</summary>
    public sealed class BulletsView : MonoBehaviour
    {
        public ModelLibrary Library;
        public void Draw(Bullets bullets, float part, float dt) { }
    }
}
