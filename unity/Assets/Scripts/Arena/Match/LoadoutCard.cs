using System;
using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>One of the loadouts the player keeps.</summary>
    public sealed class LoadoutCard : MonoBehaviour
    {
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.Image Face;
        public UnityEngine.UI.RawImage Main, Side;
        public GameObject Worn;
        public TMP_Text MainName, SideName;
        public Color On, Off, InkOn, InkOff;

        public void Show(Loadout loadout, Func<GunDef, Texture> picture, bool inUse)
        {
            Main.texture = picture(loadout.Main);
            Side.texture = picture(loadout.Side);
            MainName.text = loadout.Main.Name;
            SideName.text = "+ " + loadout.Side.Name;
            Worn.SetActive(inUse);
            Face.color = inUse ? On : Off;
            MainName.color = SideName.color = inUse ? InkOn : InkOff;
        }
    }
}
