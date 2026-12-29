using UnityEngine;

namespace FootRace
{
    /// <summary>Follows the runner from behind, the way editor/aim.js does but closer.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FollowCamera : MonoBehaviour
    {
        private const float Away = 7, Above = 1.2f;
        private const float Lift = 0.15f;        // looks this far above the runner, so the middle of the screen clears their head
        private const float LowestOrbit = -0.05f; // stays above the ground when looking up
        private const float Catch = 12;          // higher follows more tightly

        public Runner Runner;
        public PlayerControls Controls;

        private Vector3 _focus;
        private int _cuts;

        private void LateUpdate()
        {
            _focus = _cuts == Runner.Cuts ? Vector3.Lerp(_focus, Runner.Shown, 1 - Mathf.Exp(-Time.deltaTime * Catch)) : Runner.Shown;
            _cuts = Runner.Cuts;
            float orbit = Mathf.Max(Controls.Pitch, LowestOrbit), down = Controls.Pitch - Lift;
            var ahead = Controls.Ahead;
            transform.position = _focus - ahead * (Mathf.Cos(orbit) * Away) + Vector3.up * (Above + Mathf.Sin(orbit) * Away);
            transform.rotation = Quaternion.LookRotation(ahead * Mathf.Cos(down) + Vector3.down * Mathf.Sin(down));
        }
    }
}
