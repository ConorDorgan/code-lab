using System;
using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A party game to pick on the arena screen.</summary>
    public sealed class ArenaCard : MonoBehaviour
    {
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.Image Icon, IconBack, Face;
        public TMP_Text Name, Rule;
        public GameObject Chosen;
        public Color Usual, Picked, IconUsual, IconPicked;

        /// <summary>A mode's id, or ArenaSetup.Party.</summary>
        public string Id { get; private set; }

        public void Set(string id, string title, string rule, Sprite icon, Action<string> picked)
        {
            Id = id;
            name = Name.text = title;
            Rule.text = rule;
            Icon.sprite = icon;
            Button.onClick.AddListener(() => picked(id));
            gameObject.SetActive(true);
        }

        public void Light(bool on)
        {
            Chosen.SetActive(on);
            Face.color = on ? Picked : Usual;
            IconBack.color = on ? IconPicked : IconUsual;
        }
    }
}
