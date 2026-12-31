using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A line of the kill feed. It's as wide as its words.</summary>
    public sealed class KillRow : MonoBehaviour
    {
        private const float Shown = 5, Fade = 0.4f, Come = 0.18f, Room = 44, Way = 220;

        public TMP_Text Words;
        public CanvasGroup Group;
        public GameObject Mine; // marks the ones the player is part of

        private RectTransform _rect;
        private float _age = 99;

        public void Show(string words, bool mine)
        {
            _rect = (RectTransform)transform;
            Words.text = words;
            Mine.SetActive(mine);
            _rect.sizeDelta = new Vector2(Words.GetPreferredValues(words).x + Room, _rect.sizeDelta.y);
            _rect.SetAsFirstSibling();
            _age = 0;
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            _age = 99;
            gameObject.SetActive(false);
        }

        /// <summary>down is how far below the top of the feed it belongs.</summary>
        public void Draw(float down, float dt)
        {
            if (!gameObject.activeSelf) return;
            _age += dt;
            if (_age > Shown) { gameObject.SetActive(false); return; }
            Group.alpha = Mathf.Clamp01((Shown - _age) / Fade);
            float y = _age <= dt ? -down : Mathf.Lerp(_rect.anchoredPosition.y, -down, 1 - Mathf.Exp(-dt * 18));
            _rect.anchoredPosition = new Vector2(Way * (1 - Hud.Pop(_age / Come)), y);
        }
    }
}
