using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>The player's health as a bar. What they've just lost stays white for a moment, and the heart beats when there's little left.</summary>
    public sealed class HealthMeter : MonoBehaviour
    {
        private const float Low = 0.3f, LostWait = 0.4f, LostSpeed = 0.9f;

        public TMP_Text Number;
        public RectTransform Bar, Lost, Heart;
        public UnityEngine.UI.Image Colour;
        public Gradient Colours;

        private int _whole = -1;
        private float _share = 1, _lost = 1, _wait;

        /// <summary>Forgets what was lost before.</summary>
        public void Clear() => _share = _lost = 1;

        public void Show(float health, float most, float dt)
        {
            int whole = Mathf.CeilToInt(health);
            if (whole != _whole) Number.text = whole.ToString();
            _whole = whole;
            float share = Mathf.Clamp01(health / most);
            if (share < _share - 0.001f) _wait = LostWait;
            _share = share;
            if ((_wait -= dt) <= 0) _lost = Mathf.MoveTowards(_lost, share, dt * LostSpeed);
            _lost = Mathf.Max(_lost, share);
            Bar.anchorMax = new Vector2(share, 1);
            Lost.anchorMax = new Vector2(_lost, 1);
            Colour.color = Colours.Evaluate(share);
            float beat = share < Low && share > 0 ? Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5)), 6) * 0.22f : 0;
            Heart.localScale = Vector3.one * (1 + beat);
        }
    }
}
