using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A racer's disc: their colour, with the first letter of their name. The player's own is cream with an arrow.</summary>
    public sealed class RacerMark : MonoBehaviour
    {
        public UnityEngine.UI.Graphic Disc;
        public TMP_Text Letter;
        public GameObject Arrow;
        public CanvasGroup Group;
        public Color Yours, Dark, Light;

        /// <summary>Who it's for, or -1.</summary>
        public int Id { get; private set; } = -1;
        /// <summary>Where it's drawn on the bar. Only the HUD uses it.</summary>
        internal float At;

        public void Show(Standing who)
        {
            Group.alpha = who.Out ? 0.45f : 1;
            if (Id == who.Id) return;
            Id = who.Id;
            var colour = who.IsYou ? Yours : RunnerColours.Get(who.Colour);
            Disc.color = colour;
            Arrow.SetActive(who.IsYou);
            Letter.gameObject.SetActive(!who.IsYou);
            Letter.richText = false; // someone else chose it
            Letter.text = string.IsNullOrEmpty(who.Name) ? "?" : who.Name.Substring(0, 1).ToUpperInvariant();
            Letter.color = colour.grayscale > 0.5f ? Dark : Light;
        }

        public void Forget() => Id = -1;
    }
}
