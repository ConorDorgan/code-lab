using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>How good a gun is at something, with a mark where the one it would take the place of comes to.</summary>
    public sealed class StatBar : MonoBehaviour
    {
        public RectTransform Fill, Mark;
        public TMP_Text Value;
        public Color Same, Better, Worse;

        private const float Speed = 14, Least = 0.02f, Alike = 0.005f;
        private float _share, _shown;

        /// <summary>Both are 0 to 1.</summary>
        public void Show(float share, float now, string value)
        {
            _share = Mathf.Max(Least, share);
            Value.text = value;
            Value.color = share > now + Alike ? Better : share < now - Alike ? Worse : Same;
            Mark.anchorMin = new Vector2(now, 0);
            Mark.anchorMax = new Vector2(now, 1);
            Mark.gameObject.SetActive(Mathf.Abs(share - now) > Alike);
        }

        private void OnEnable() => _shown = 0;

        private void Update()
        {
            _shown = Mathf.Lerp(_shown, _share, 1 - Mathf.Exp(-Time.unscaledDeltaTime * Speed));
            Fill.anchorMax = new Vector2(_shown, 1);
        }
    }
}
