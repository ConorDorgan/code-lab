using FootRace.Core;
using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>One of the upgrades to pick from.</summary>
    public sealed class UpgradeCard : MonoBehaviour
    {
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.RawImage Icon;
        public UnityEngine.UI.Image[] Tinted; // in the colour of how rare it is
        public TMP_Text Name, Words, Rarity, Have;
        public GameObject HaveTag, Stamp, Cover;

        public UpgradeDef Upgrade { get; private set; }
        public bool IsTaken => Stamp.activeSelf;

        /// <summary>have is how many of it they've got already.</summary>
        public void Show(UpgradeDef upgrade, Texture2D icon, Color colour, int have)
        {
            Upgrade = upgrade;
            Icon.texture = icon;
            Name.text = upgrade.Name;
            Words.text = upgrade.Description;
            Rarity.text = upgrade.Rarity.ToString();
            Have.text = $"You have {have}";
            HaveTag.SetActive(have > 0);
            foreach (var part in Tinted) part.color = colour;
            Stamp.SetActive(false);
            Cover.SetActive(false);
            Button.interactable = true;
        }

        /// <summary>The choice has been made: it was this one, or it wasn't and this fades.</summary>
        public void Settle(bool taken)
        {
            Stamp.SetActive(taken);
            Cover.SetActive(!taken);
            Button.interactable = taken;
        }
    }
}
