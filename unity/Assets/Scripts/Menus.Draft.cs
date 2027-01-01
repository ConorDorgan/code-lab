using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    // Picking an upgrade between courses. Racing alone there's no hurry. With friends it opens by itself after a look at the results.
    public sealed partial class Menus
    {
        [Header("Picking an upgrade")]
        public GameObject DraftScreen;
        public UpgradeCard[] Cards = new UpgradeCard[0];
        public TMP_Text DraftTitle, DraftOdds, DraftNote;
        public PickChip Chip; // one to copy, hidden
        public UpgradeStrip DraftOwned, PauseOwned;
        public GameObject PauseOwnedPanel;
        public Button DraftNext;
        public Color[] RarityColours = new Color[0]; // in the order of Rarity

        private readonly List<PickChip> _chips = new List<PickChip>();
        private Kit _kit;
        private OnlineMatch _friends;
        private Dictionary<string, Texture2D> _upgradeIcons;
        private bool _opened; // since the race ended, so it only opens by itself once
        private bool _asked; // the host hasn't answered yet

        private Button FirstInDraft => _kit != null && _kit.CanChoose ? Cards[Mathf.Min(1, _kit.Offer.Count - 1)].Button : DraftNext.gameObject.activeSelf ? DraftNext : null;

        private void FillDraft(IReadOnlyList<Texture2D> icons)
        {
            _upgradeIcons = icons.ToDictionary(i => i.name);
            for (int i = 0; i < Cards.Length; i++)
            {
                int index = i;
                Cards[i].Button.onClick.AddListener(() => Pick(index));
            }
            DraftNext.onClick.AddListener(() => { if (_fight != null) _do.NextRound(); else _do.Next(); });
        }

        /// <summary>Whose upgrades to pick. friends is null when racing alone.</summary>
        private void Meet(Kit kit, OnlineMatch friends)
        {
            _kit = kit;
            _friends = friends;
            _fight = null;
            _fighters = null;
            _opened = false;
        }

        private Texture2D UpgradeIcon(UpgradeDef upgrade) => _upgradeIcons.TryGetValue(upgrade.Id, out var icon) ? icon : null;

        private void OpenDraft()
        {
            _asked = false;
            _opened = true;
            for (int i = 0; i < Cards.Length; i++)
            {
                bool any = i < _kit.Offer.Count;
                Cards[i].gameObject.SetActive(any);
                if (!any) continue;
                var upgrade = _kit.Offer[i];
                Cards[i].Show(upgrade, UpgradeIcon(upgrade), RarityColours[(int)upgrade.Rarity], _kit.Count(upgrade));
            }
            DraftTitle.text = _fight != null ? "Pick a power" : "Pick an upgrade";
            Words(DraftNext, _fight != null ? "Next round" : "Next course");
            DraftOdds.text = _fight != null ? $"You came {Online.Place(_fight.Arena.PlaceOf(_fight.Arena.You))} of {_fight.People.Count}. The further back you finish, the rarer they get." : _friends != null && _friends.Present.Count() > 1 ? $"You came {Online.Place(_friends.You.LastPlace)}. The further back you finish, the rarer they get." : "Keep it for the rest of the match.";
            DraftNote.text = "";
            DraftNext.gameObject.SetActive(false);
            DraftOwned.Show(_kit.Has, UpgradeIcon);
            Others();
            Open(DraftScreen);
            MenuButton.Heard("menu_slam");
        }

        private void Pick(int index)
        {
            if (_asked || Top != DraftScreen || !_kit.CanChoose || index >= _kit.Offer.Count) return;
            _asked = true;
            _do.Pick(index);
        }

        /// <summary>Someone has their upgrade: this player, or a friend.</summary>
        public void Picked()
        {
            if (_kit == null) return;
            if (Top == Finish && _friends != null && !_kit.CanChoose) Next.gameObject.SetActive(false); // the time ran out before they opened it
            if (Top == ArenaFinish && _fighters != null && !_kit.CanChoose && !_fight.IsOver) ArenaNext.gameObject.SetActive(false);
            if (Top != DraftScreen) return;
            Others();
            if (_kit.CanChoose || !Cards.Any(c => c.Button.interactable && !c.IsTaken)) return;
            foreach (var card in Cards) card.Settle(card.Upgrade == _kit.Took);
            DraftOwned.Show(_kit.Has, UpgradeIcon);
            MenuButton.Heard("upgrade_pick");
            if (_fight != null) { Words(ArenaNext, "Next round"); ArenaNext.gameObject.SetActive(_fighters == null); }
            else Words(Next, "Next course");
            if (_friends == null && _fighters == null)
            {
                DraftNext.gameObject.SetActive(true);
                if (UnityEngine.EventSystems.EventSystem.current) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(DraftNext.gameObject);
            }
            else if (_fight == null) Next.gameObject.SetActive(false); // everyone goes on together
        }

        /// <summary>What friends have picked so far.</summary>
        private void Others()
        {
            foreach (var chip in _chips) Destroy(chip.gameObject);
            _chips.Clear();
            if (_fight != null)
                for (int i = 0; i < _fight.People.Count; i++) { if (!_fight.People[i].IsYou) Other(_fight.People[i].Name, _fight.People[i].Colour, _fight.Kits[i]); }
            else if (_friends != null)
                foreach (var p in _friends.Present.Where(p => !p.IsYou)) Other(p.Name, p.Colour, p.Kit);
        }

        private void Other(string who, int colour, Kit kit)
        {
            var chip = Instantiate(Chip, Chip.transform.parent);
            chip.Show(who, RunnerColours.Get(colour), kit.Took == null ? null : UpgradeIcon(kit.Took), kit.CanChoose);
            _chips.Add(chip);
        }

        /// <summary>What everyone is waiting for, every frame.</summary>
        public void WaitingFor(OnlineMatch match, string words)
        {
            FinishNote(words);
            if (Top == DraftScreen && DraftNote.text != words) DraftNote.text = words;
            if (!_opened && Top == Finish && match.Now == OnlineMatch.Phase.Results && match.You.Kit.CanChoose && match.SinceOver >= OnlineMatch.ResultsLook) OpenDraft();
        }

        private void UpdateDraft()
        {
            int key = NumberPressed();
            if (key >= 0) Pick(key);
        }

        private void ShowOwned(IReadOnlyList<UpgradeDef> upgrades)
        {
            PauseOwnedPanel.SetActive(upgrades != null && upgrades.Count > 0);
            if (upgrades == null) return;
            var panel = (RectTransform)PauseOwnedPanel.transform;
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, 116 + 92 * Mathf.CeilToInt(PauseOwned.Show(upgrades, UpgradeIcon) / 5f));
        }
    }
}
