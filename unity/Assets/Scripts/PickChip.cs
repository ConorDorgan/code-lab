using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A friend's name, and the upgrade they've picked once they have.</summary>
    public sealed class PickChip : MonoBehaviour
    {
        public TMP_Text Name, Dots;
        public UnityEngine.UI.Image Badge;
        public UnityEngine.UI.RawImage Icon;
        public GameObject Window;

        public void Show(string who, Color colour, Texture2D picked, bool picking)
        {
            Name.text = who;
            Badge.color = colour;
            Icon.texture = picked;
            Window.SetActive(picked);
            Dots.text = !picked && picking ? "..." : "";
            gameObject.SetActive(true);
        }
    }
}
