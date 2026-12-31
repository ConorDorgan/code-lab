using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>One thing the player's runner could wear, or one colour for it.</summary>
    public sealed class LookTile : MonoBehaviour
    {
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.RawImage Picture;
        public UnityEngine.UI.Image Colour;
        public GameObject Worn, None;
        public TMP_Text Label;
        public Color On, Off;

        public StylePart Part { get; private set; }
        public int Which { get; private set; }

        public void Set(StylePart part, int which, Texture picture)
        {
            var option = Style.All(part)[which];
            (Part, Which) = (part, which);
            name = $"{part} {option.Name}";
            if (Label) Label.text = option.Name;
            if (Picture)
            {
                Picture.texture = picture;
                Picture.gameObject.SetActive(picture);
            }
            if (None) None.SetActive(!picture);
            if (option.Colour != null) Colour.color = ModelLibrary.Colour(option.Colour);
            gameObject.SetActive(true);
        }

        public void Show(Style style)
        {
            bool worn = style[Part] == Which;
            Worn.SetActive(worn);
            if (Style.All(Part)[Which].Colour == null) Colour.color = worn ? On : Off;
        }
    }
}
