using UnityEngine;

namespace FootRace
{
    /// <summary>Slides, grows or fades something into place each time it's shown. Nothing waits for it, so it never holds the player up.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class Arrive : MonoBehaviour
    {
        public Vector2 From;
        public float Size = 1, Delay, Lasts = 0.28f, Turn;
        [Tooltip("Go a little too far, then settle.")]
        public bool Bounce = true;

        private RectTransform _rect;
        private Vector2 _rest;
        private Quaternion _turn;
        private float _age;
        private bool _known;

        private void Awake() => Know();

        private void Know()
        {
            if (_known) return;
            _known = true;
            _rect = (RectTransform)transform;
            _rest = _rect.anchoredPosition;
            _turn = _rect.localRotation;
        }

        private void OnEnable() => Restart();

        public void Restart()
        {
            Know();
            _age = -Delay; // a delay below nothing starts it already there
            Put(Mathf.Clamp01(_age / Lasts));
        }

        private void OnDisable() => Put(1);

        private void Update()
        {
            if (_age >= Lasts) return;
            _age = Mathf.Min(Lasts, _age + Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            Put(Mathf.Clamp01(_age / Lasts));
        }

        private void Put(float k)
        {
            float m = k - 1, eased = Bounce ? 1 + 2.4f * m * m * m + 1.4f * m * m : 1 + m * m * m;
            if (k >= 1) eased = 1;
            _rect.anchoredPosition = _rest + From * (1 - eased);
            if (Size != 1) _rect.localScale = Vector3.one * Mathf.LerpUnclamped(Size, 1, eased);
            if (Turn != 0) _rect.localRotation = _turn * Quaternion.Euler(0, 0, Turn * (1 - eased));
        }
    }
}
