using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    // Where the player dresses their runner, who stands beside the board wearing it. Whatever's pressed goes on straight away, and is kept.
    public sealed partial class Menus
    {
        [Header("Your runner")]
        public GameObject WardrobeScreen;
        public Button Wardrobe, RoomWardrobe; // on the title, and in the room
        public Button[] LookTabs = new Button[0]; // as Racks has them
        public RectTransform LookGrid, LookColours;
        public LookTile LookOriginal, ColourOriginal;
        public GameObject[] ColourRows = new GameObject[0];
        public Button LookSurprise, LookUsual, LookBack;
        public DragTurn LookTurn;
        public Texture2D[] LookPictures = new Texture2D[0];

        private const int TilesAcross = 7; // as MenuBuilder lays them out
        private const float SwatchRow = 950; // how wide a row of colours is
        private const float DragSpeed = 420, StickSpeed = 200; // degrees for a screen's height, and in a second

        private static readonly (StylePart Pieces, (string Name, StylePart Part)[] Colours, string Shot)[] Racks =
        {
            (StylePart.Outfit, new[] { ("Main", StylePart.Main), ("Second", StylePart.Second) }, "Look"),
            (StylePart.Bottoms, new[] { ("Colour", StylePart.Second) }, "Look"),
            (StylePart.Face, new[] { ("Skin", StylePart.Skin), ("Eyes", StylePart.Eyes) }, "Look Close"),
            (StylePart.Hair, new[] { ("Colour", StylePart.HairColour) }, "Look Close"),
            (StylePart.Hat, new (string, StylePart)[0], "Look Hat"),
            (StylePart.Extra, new[] { ("Beard", StylePart.HairColour) }, "Look Close"),
            (StylePart.Melee, new (string, StylePart)[0], "Look Melee"),
        };

        private readonly List<LookTile> _tiles = new List<LookTile>();
        private readonly List<List<LookTile>> _colours = new List<List<LookTile>>();
        private int _rack;

        private void FillWardrobe()
        {
            Wardrobe.onClick.AddListener(() => OpenWardrobe());
            RoomWardrobe.onClick.AddListener(() => OpenWardrobe());
            LookBack.onClick.AddListener(GoBack);
            LookSurprise.onClick.AddListener(() =>
            {
                if (OnGuns) { RandomLoadout(); return; }
                Wear(Style.Random(most => UnityEngine.Random.Range(0, most)));
                Refit();
                Stage.Cheer();
            });
            LookUsual.onClick.AddListener(() => { if (OnGuns) UsualLoadout(); else { Wear(default); Refit(); } });
            LookTurn.Turned = by => { if (OnGuns) Stage.TurnShown(-by * DragSpeed); else Stage.Turn -= by * DragSpeed; };
            for (int i = 0; i < LookTabs.Length; i++)
            {
                int rack = i;
                LookTabs[i].onClick.AddListener(() => ShowRack(rack));
            }
            FillLoadouts();
        }

        private void OpenWardrobe(int rack = 0)
        {
            Stage.Turn = 0;
            Open(WardrobeScreen);
            ShowRack(rack);
        }

        private void ShowRack(int rack)
        {
            _rack = rack;
            LookBoard.SetActive(!OnGuns);
            LoadoutBoard.SetActive(OnGuns);
            GunBoard.SetActive(OnGuns);
            Stage.Show(LookShot);
            if (OnGuns)
            {
                for (int i = 0; i < LookTabs.Length; i++) Light(LookTabs[i], i == rack);
                Stage.Armed = false;
                ShowGuns();
                if (Top == WardrobeScreen && EventSystemReady) EventSystem.current.SetSelectedGameObject(FirstGun);
                return;
            }
            PutGunAway();
            var (pieces, colours, _) = Racks[rack];
            for (int i = 0; i < LookTabs.Length; i++) Light(LookTabs[i], i == rack);
            foreach (var tile in _tiles.Concat(_colours.SelectMany(c => c)))
            {
                tile.gameObject.SetActive(false); // it's only gone at the end of the frame
                Destroy(tile.gameObject);
            }
            _tiles.Clear();
            _colours.Clear();
            int count = pieces == StylePart.Bottoms && Comfort.Style.IsOnePiece ? 1 : Style.All(pieces).Count; // nothing else goes under a spacesuit
            for (int i = 0; i < count; i++) _tiles.Add(Tile(LookOriginal, LookGrid, pieces, i));
            for (int i = 0; i < ColourRows.Length; i++)
            {
                ColourRows[i].SetActive(i < colours.Length);
                if (i >= colours.Length) continue;
                var (name, part) = colours[i];
                ColourRows[i].GetComponentInChildren<TMPro.TMP_Text>().text = name;
                var row = ColourRows[i].GetComponentInChildren<UnityEngine.UI.HorizontalLayoutGroup>().transform;
                _colours.Add(Enumerable.Range(0, Style.All(part).Count).Select(c => Tile(ColourOriginal, row, part, c)).ToList());
            }
            LookGrid.anchoredPosition = new Vector2(LookGrid.anchoredPosition.x, 0);
            Stage.Armed = pieces == StylePart.Melee;
            Stage.Wear(OnShow);
            WireWardrobe();
            ShowWorn();
            if (Top == WardrobeScreen && EventSystemReady) EventSystem.current.SetSelectedGameObject(FirstLook);
        }

        private LookTile Tile(LookTile original, Transform where, StylePart part, int which)
        {
            var tile = Instantiate(original, where);
            string piece = Style.All(part)[which].Piece;
            if (part == StylePart.Bottoms && which == 0) piece = Comfort.Style.LegsPiece ?? Comfort.Style.Get(StylePart.Outfit).Piece; // what the outfit comes with
            tile.Set(part, which, piece == null ? null : LookPictures.FirstOrDefault(p => p.name == piece));
            if (Style.All(part)[which].Colour != null) ((RectTransform)tile.transform).sizeDelta = new Vector2(Mathf.Min(61, SwatchRow / Style.All(part).Count - 6), 72);
            tile.Button.onClick.AddListener(() =>
            {
                Wear(Comfort.Style.With(part, which));
                if (part == StylePart.Melee) Stage.Swing();
            });
            return tile;
        }

        /// <summary>The bottoms on show depend on the outfit, which has just been changed from somewhere other than its own tab.</summary>
        private void Refit()
        {
            if (Racks[_rack].Pieces != StylePart.Bottoms) return;
            var chosen = EventSystemReady ? EventSystem.current.currentSelectedGameObject : null;
            ShowRack(_rack);
            if (chosen && EventSystemReady) EventSystem.current.SetSelectedGameObject(chosen);
        }

        private string LookShot => OnGuns ? "Look Guns" : Racks[_rack].Shot;
        private GameObject FirstLook => OnGuns ? FirstGun : (_tiles.Find(t => t.Which == Comfort.Style[t.Part]) ?? _tiles[0]).gameObject;

        private void Wear(Style style)
        {
            bool changed = style != Comfort.Style;
            Comfort.Style = style;
            PlayerPrefs.Save();
            if (Lobby != null) Lobby.Style = style;
            Stage.Wear(OnShow, changed);
            ShowWorn();
        }

        /// <summary>A hat would hide the hair they're choosing.</summary>
        private Style OnShow => !OnGuns && Racks[_rack].Pieces == StylePart.Hair ? Comfort.Style.With(StylePart.Hat, 0) : Comfort.Style;

        private void ShowWorn()
        {
            foreach (var tile in _tiles.Concat(_colours.SelectMany(c => c))) tile.Show(Comfort.Style);
        }

        private void UpdateWardrobe(float dt)
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            int way = keys != null && keys.qKey.wasPressedThisFrame || pad != null && pad.leftShoulder.wasPressedThisFrame ? -1 : keys != null && keys.eKey.wasPressedThisFrame || pad != null && pad.rightShoulder.wasPressedThisFrame ? 1 : 0;
            if (way != 0)
            {
                MenuButton.Heard("menu_press");
                ShowRack((_rack + way + LookTabs.Length) % LookTabs.Length);
            }
            if (OnGuns) UpdateLoadouts();
            if (pad == null) return;
            float turn = pad.rightStick.ReadValue().x * StickSpeed * dt;
            if (OnGuns) Stage.TurnShown(-turn);
            else Stage.Turn -= turn;
        }

        private void WireWardrobe()
        {
            var tiles = _tiles.Select(t => t.Button).ToArray();
            var rows = _colours.Select(c => c.Select(t => t.Button).ToArray()).ToArray();
            var feet = new[] { LookBack, LookUsual, LookSurprise };
            for (int i = 0; i < LookTabs.Length; i++) Go(LookTabs[i], left: i > 0 ? LookTabs[i - 1] : null, right: i + 1 < LookTabs.Length ? LookTabs[i + 1] : null, down: tiles[Mathf.Min(i, tiles.Length - 1)]);
            Button Nearest(Button[] row, float part) => row[Mathf.Clamp(Mathf.RoundToInt(part * (row.Length - 1)), 0, row.Length - 1)];
            Button Under(int row, float part) => row < rows.Length ? Nearest(rows[row], part) : Nearest(feet, part);
            for (int i = 0; i < tiles.Length; i++)
            {
                int column = i % TilesAcross;
                bool last = i / TilesAcross == (tiles.Length - 1) / TilesAcross;
                Go(tiles[i], up: i < TilesAcross ? Nearest(LookTabs, column / (TilesAcross - 1f)) : tiles[i - TilesAcross], down: last ? Under(0, column / (TilesAcross - 1f)) : tiles[Mathf.Min(i + TilesAcross, tiles.Length - 1)],
                    left: column > 0 ? tiles[i - 1] : null, right: column + 1 < TilesAcross && i + 1 < tiles.Length ? tiles[i + 1] : null);
            }
            int lowest = (tiles.Length - 1) / TilesAcross * TilesAcross;
            for (int r = 0; r < rows.Length; r++)
                for (int i = 0; i < rows[r].Length; i++)
                {
                    float part = i / Mathf.Max(1f, rows[r].Length - 1f);
                    Go(rows[r][i], up: r > 0 ? Nearest(rows[r - 1], part) : tiles[Mathf.Min(lowest + Mathf.RoundToInt(part * (TilesAcross - 1)), tiles.Length - 1)], down: Under(r + 1, part), left: i > 0 ? rows[r][i - 1] : null, right: i + 1 < rows[r].Length ? rows[r][i + 1] : null);
                }
            for (int i = 0; i < feet.Length; i++) Go(feet[i], up: rows.Length > 0 ? Nearest(rows[rows.Length - 1], i / 2f) : tiles[Mathf.Min(lowest + i * 2, tiles.Length - 1)], left: i > 0 ? feet[i - 1] : null, right: i < 2 ? feet[i + 1] : null);
        }
    }
}
