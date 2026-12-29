using UnityEngine;

namespace FootRace
{
    /// <summary>How a runner's stride and lean follow their speed. Drawing only.</summary>
    public sealed class Gait
    {
        private const float ClipSpeed = 8;                  // metres a second the Run clip is made for
        private const float SlowStride = 0.62f;             // share of the full stride rate at a crawl: faster running takes longer steps, not only quicker ones
        private const float PushTip = 0.32f, BendTip = 0.30f; // degrees for each metre a second squared
        private const float MostPush = 11, MostBend = 13, Ease = 9;

        /// <summary>The lean into starts, stops and bends.</summary>
        public Quaternion Tip => Quaternion.Euler(Mathf.Clamp(_lean.x, -MostPush, MostPush), 0, Mathf.Clamp(_lean.y, -MostBend, MostBend));

        private Vector3 _was;
        private Vector2 _lean;

        /// <summary>How fast to play the Run clip: backwards when backing away.</summary>
        public static float Pace(Vector3 velocity, Vector3 facing)
        {
            float pace = Mathf.LerpUnclamped(SlowStride, 1, Mathf.Min(velocity.magnitude / ClipSpeed, 1.8f));
            return Vector3.Dot(velocity, facing) < -0.5f ? -pace : pace;
        }

        public void Draw(Vector3 velocity, Vector3 forward, bool running, float dt)
        {
            if (dt <= 0) return;
            var push = (velocity - _was) / dt;
            _was = velocity;
            var goal = running ? new Vector2(Vector3.Dot(push, forward) * PushTip, -Vector3.Dot(push, Vector3.Cross(Vector3.up, forward)) * BendTip) : Vector2.zero;
            // Speed changes in ticks, not frames, so even it out before limiting it.
            _lean = Vector2.Lerp(_lean, goal, 1 - Mathf.Exp(-Ease * dt));
        }

        public void Clear()
        {
            _was = Vector3.zero;
            _lean = Vector2.zero;
        }
    }
}
