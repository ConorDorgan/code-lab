using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A gun that could go in a loadout.</summary>
    public sealed class GunTile : MonoBehaviour
    {
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.RawImage Picture;
        public UnityEngine.UI.Image Face;
        public GameObject Worn, Side;
        public TMP_Text Label;
        public Color On, Off;

        public GunDef Gun { get; private set; }

        public void Set(GunDef gun, Texture picture)
        {
            Gun = gun;
            name = gun.Name;
            Label.text = gun.Name;
            Picture.texture = picture;
            Picture.gameObject.SetActive(picture);
            Side.SetActive(Loadout.IsSmall(gun));
            gameObject.SetActive(true);
        }

        public void Show(Loadout loadout)
        {
            bool worn = loadout.Has(Gun);
            Worn.SetActive(worn);
            Face.color = worn ? On : Off;
        }
    }
}
