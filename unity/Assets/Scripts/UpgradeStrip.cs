using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A row of upgrades someone has, with a number on any they have several of.</summary>
    public sealed class UpgradeStrip : MonoBehaviour
    {
        public RectTransform Store; // one to copy, hidden

        private readonly List<GameObject> _made = new List<GameObject>();

        /// <summary>Returns how many different ones there are.</summary>
        public int Show(IEnumerable<UpgradeDef> upgrades, Func<UpgradeDef, Texture2D> icon)
        {
            foreach (var old in _made) Destroy(old);
            _made.Clear();
            foreach (var same in upgrades.GroupBy(u => u.Id))
            {
                var one = Instantiate(Store, transform);
                one.GetComponentInChildren<UnityEngine.UI.RawImage>(true).texture = icon(same.First());
                var count = one.GetComponentInChildren<TMP_Text>(true);
                count.text = $"×{same.Count()}";
                count.transform.parent.gameObject.SetActive(same.Count() > 1);
                one.gameObject.SetActive(true);
                _made.Add(one.gameObject);
            }
            return _made.Count;
        }
    }
}
