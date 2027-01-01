using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    // The guns the player brings to an arena, on the last tab of the screen where they dress their runner. Whatever gun is pointed at turns
    // about beside the board, over what it's good and bad at.
    public sealed partial class Menus
    {
        [Header("Loadouts")]
        public GameObject LookBoard;
        public GameObject LoadoutBoard, GunBoard;
        public LoadoutCard[] LoadoutCards = new LoadoutCard[0];
        public GunTile GunOriginal;
        public RectTransform GunGrid;
        public TMP_Text GunTitle, GunWords, GunBlurb, GunRounds, GunReload, GunTime;
        public StatBar StatDamage, StatRate, StatRange, StatHip, StatControl, StatSpeed;
        public Button ArenaLoadouts; // on the arena screen

        private const float GunTall = 0.43f; // what fits between the tabs and the numbers

        private static int GunRack => Racks.Length; // the tab after the clothes
        private bool OnGuns => _rack == GunRack;

        private readonly List<GunTile> _guns = new List<GunTile>();
        private GunDef _seenGun;
        private Loadout _comparedTo;

        private void FillLoadouts()
        {
            foreach (var gun in Loadout.Mains.Concat(Loadout.Sides))
            {
                var tile = Instantiate(GunOriginal, GunGrid);
                tile.Set(gun, GunPicture(gun));
                tile.Button.onClick.AddListener(() => KeepLoadout(ArenaPrefs.Loadout.With(gun)));
                _guns.Add(tile);
            }
            for (int i = 0; i < LoadoutCards.Length; i++)
            {
                int at = i;
                LoadoutCards[i].Button.onClick.AddListener(() =>
                {
                    UseLoadout(at);
                    ShowLoadouts();
                    See(ArenaPrefs.Loadout.Main);
                });
            }
            ArenaLoadouts.onClick.AddListener(() => OpenWardrobe(GunRack));
        }

        /// <summary>The player comes with this one of those they keep from now on.</summary>
        public void UseLoadout(int at)
        {
            ArenaPrefs.InUse = at;
            TellLoadout();
        }

        private void KeepLoadout(Loadout loadout)
        {
            ArenaPrefs.Keep(ArenaPrefs.InUse, loadout);
            TellLoadout();
            ShowLoadouts();
        }

        private void TellLoadout()
        {
            PlayerPrefs.Save();
            if (Lobby != null) Lobby.Loadout = ArenaPrefs.Loadout;
        }

        private void RandomLoadout()
        {
            KeepLoadout(Loadout.Any(new Core.Rng((ulong)System.DateTime.Now.Ticks)));
            See(ArenaPrefs.Loadout.Main);
        }

        private void UsualLoadout()
        {
            KeepLoadout(Loadout.Usual[ArenaPrefs.InUse]);
            See(ArenaPrefs.Loadout.Main);
        }

        private void ShowGuns()
        {
            PutGunAway();
            WireLoadouts();
            ShowLoadouts();
            See(ArenaPrefs.Loadout.Main);
        }

        /// <summary>And the runner stands there again.</summary>
        private void PutGunAway()
        {
            if (_seenGun == null) return;
            _seenGun = null;
            Stage.ShowModels(null);
        }

        private GameObject FirstGun => _guns.Find(g => g.Gun == ArenaPrefs.Loadout.Main).gameObject;

        private void ShowLoadouts()
        {
            for (int i = 0; i < LoadoutCards.Length; i++) LoadoutCards[i].Show(ArenaPrefs.LoadoutAt(i), GunPicture, i == ArenaPrefs.InUse);
            foreach (var tile in _guns) tile.Show(ArenaPrefs.Loadout);
            if (_seenGun != null) See(_seenGun);
        }

        private void UpdateLoadouts()
        {
            var on = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (on && on.TryGetComponent(out GunTile tile)) See(tile.Gun);
        }

        /// <summary>Shows a gun and its numbers, against the one it would take the place of.</summary>
        private void See(GunDef gun)
        {
            var mine = ArenaPrefs.Loadout;
            if (gun == _seenGun && mine.Equals(_comparedTo)) return;
            if (gun != _seenGun)
            {
                var model = ModelsHere.Put(gun.Model, Stage.transform, Vector3.zero);
                Stage.ShowModels(new List<(Transform, Bounds)> { (model, WorkshopModels.Box(model.gameObject)) }, tallest: GunTall);
            }
            _seenGun = gun;
            _comparedTo = mine;

            GunTitle.text = gun.Name;
            GunWords.text = $"{KindOf(gun)}  •  {(gun.Kind == GunKind.Melee ? "Up close" : FireOf(gun))}  •  {(Loadout.IsSmall(gun) ? "Side gun" : "Main gun")}";
            GunBlurb.text = gun.Blurb;
            GunStats s = new GunStats(gun), now = new GunStats(Loadout.IsSmall(gun) ? mine.Side : mine.Main);
            StatDamage.Show(s.DamageBar, now.DamageBar, gun.Pellets > 1 ? $"{Number(gun.Damage)} × {gun.Pellets}" : Number(s.Damage));
            StatRate.Show(s.RateBar, now.RateBar, Number(s.Rate) + " a second");
            StatRange.Show(s.RangeBar, now.RangeBar, Number(Mathf.Round(s.Range)) + " m");
            StatHip.Show(s.Hip, now.Hip, Part(s.Hip));
            StatControl.Show(s.Control, now.Control, Part(s.Control));
            StatSpeed.Show(s.SpeedBar, now.SpeedBar, Part(s.Speed));
            GunRounds.text = gun.Endless ? "Endless" : gun.Magazine.ToString();
            GunReload.text = gun.Endless ? "None" : Number(s.Reload) + " s";
            GunTime.text = s.Hits == 1 ? "One hit" : $"{Number(s.Time, "0.00")} s";
        }

        private static string Number(float n, string how = "0.#") => n.ToString(how, CultureInfo.InvariantCulture);
        private static string Part(float share) => Mathf.RoundToInt(share * 100) + "%";

        private static string KindOf(GunDef gun) => gun.Kind switch
        {
            GunKind.Smg => "SMG", GunKind.Sniper => "Long range", GunKind.Odd => "Oddity", _ => gun.Kind.ToString()
        };

        private static string FireOf(GunDef gun) => gun.Mode switch
        {
            FireMode.Single => "A shot a press", FireMode.Burst => $"Bursts of {gun.BurstCount}", FireMode.Charge => "Hold to charge", _ => "Automatic"
        };

        private void WireLoadouts()
        {
            var feet = new[] { LookBack, LookUsual, LookSurprise };
            int cards = LoadoutCards.Length;
            Button Nearest(Button[] row, float part) => row[Mathf.Clamp(Mathf.RoundToInt(part * (row.Length - 1)), 0, row.Length - 1)];
            var tops = LoadoutCards.Select(c => c.Button).ToArray();
            for (int i = 0; i < LookTabs.Length; i++) Go(LookTabs[i], left: i > 0 ? LookTabs[i - 1] : null, right: i + 1 < LookTabs.Length ? LookTabs[i + 1] : null, down: Nearest(tops, i / (LookTabs.Length - 1f)));
            for (int i = 0; i < cards; i++)
                Go(tops[i], up: LookTabs[GunRack], down: _guns[Mathf.RoundToInt(i / (cards - 1f) * (TilesAcross - 1))].Button, left: i > 0 ? tops[i - 1] : null, right: i + 1 < cards ? tops[i + 1] : null);
            for (int i = 0; i < _guns.Count; i++)
            {
                int column = i % TilesAcross;
                float part = column / (TilesAcross - 1f);
                bool last = i / TilesAcross == (_guns.Count - 1) / TilesAcross;
                Go(_guns[i].Button, up: i < TilesAcross ? Nearest(tops, part) : _guns[i - TilesAcross].Button, down: last ? Nearest(feet, part) : _guns[Mathf.Min(i + TilesAcross, _guns.Count - 1)].Button,
                    left: column > 0 ? _guns[i - 1].Button : null, right: column + 1 < TilesAcross && i + 1 < _guns.Count ? _guns[i + 1].Button : null);
            }
            int lowest = (_guns.Count - 1) / TilesAcross * TilesAcross;
            for (int i = 0; i < feet.Length; i++) Go(feet[i], up: _guns[Mathf.Min(lowest + i * 3, _guns.Count - 1)].Button, left: i > 0 ? feet[i - 1] : null, right: i < 2 ? feet[i + 1] : null);
        }
    }
}
