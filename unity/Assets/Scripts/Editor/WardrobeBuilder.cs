using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

namespace FootRace.Editor
{
    /// <summary>Lays out where the player dresses their runner. Menus.Wardrobe.cs makes it work.</summary>
    public static partial class HudBuilder
    {
        private static void Wardrobe(Menus menus, Transform root)
        {
            var screen = Fill("Wardrobe", root);
            menus.WardrobeScreen = screen.gameObject;

            var turn = Fill("Turn", screen).gameObject.AddComponent<Image>(); // under everything else
            turn.color = Clear;
            menus.LookTurn = turn.gameObject.AddComponent<DragTurn>();

            Banner(screen, "YOUR RUNNER", out var bar);
            float right = -44;
            Button Tab(string words, float wide)
            {
                var tab = Button(words + " Tab", bar, words, Plate, Cream, Right, new Vector2(right, 0), new Vector2(wide, 82), 32);
                right -= wide + 10;
                return tab;
            }
            var guns = Tab("Loadouts", 192);
            var melee = Tab("Melee", 134);
            var extras = Tab("Extras", 140);
            var hats = Tab("Hats", 120);
            var hair = Tab("Hair", 118);
            var face = Tab("Face", 118);
            var legs = Tab("Bottoms", 172);
            var outfit = Tab("Outfit", 140);
            menus.LookTabs = new[] { outfit, legs, face, hair, hats, extras, melee, guns };
            Pin(Keys("Tab Keys", bar, 40, Cream, "#Q", "#E"), Right, new Vector2(right - 6, 0), new Vector2(100, 44));

            var board = Board("Board", screen);
            menus.LookBoard = board.gameObject;
            board.anchorMin = Vector2.zero;
            board.anchorMax = TopLeft;
            board.pivot = Left;
            board.offsetMin = new Vector2(48, 152);
            board.offsetMax = new Vector2(48 + 1130, -164);
            board.Comes(new Vector2(-1200, 0), 0.03f);
            board.Find("Edge").GetComponent<Image>().raycastTarget = true; // so dragging on it doesn't turn the runner
            menus.LookGrid = List(Inset(Tray("Tray", board), 24, 208, 24, 26), 7, new Vector2(138, 208), 8);

            var rows = Inset(Child("Colours", board), 32, 24, 24, 0);
            rows.anchorMax = BottomRight;
            rows.sizeDelta = new Vector2(rows.sizeDelta.x, 172);
            rows.anchoredPosition = new Vector2(rows.anchoredPosition.x, 24 + 86);
            menus.LookColours = rows;
            menus.ColourRows = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                var row = Child("Colour Row", rows);
                row.anchorMin = TopLeft;
                row.anchorMax = TopRight;
                row.pivot = Top;
                row.sizeDelta = new Vector2(0, 80);
                row.anchoredPosition = new Vector2(0, -i * 90);
                TextAt("Name", row, "", 28, Cream, Left, Vector2.zero, new Vector2(116, 60), _heavy, TMPro.TextAlignmentOptions.Left).Fit(18);
                var line = Inset(Child("Swatches", row), 122, 0, 0, 0).gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                line.spacing = 6;
                line.childAlignment = TextAnchor.MiddleLeft;
                line.childControlWidth = line.childControlHeight = line.childForceExpandWidth = line.childForceExpandHeight = false;
                menus.ColourRows[i] = row.gameObject;
            }

            Loadouts(menus, screen);

            var foot = Foot(screen);
            menus.LookBack = Button("Back", foot, "Back", Cream, Ink, Left, new Vector2(60, 0), new Vector2(220, 86), 36, "back");
            menus.LookUsual = Button("Usual", foot, "Start again", Cyan, Ink, Left, new Vector2(306, 0), new Vector2(250, 86), 32);
            menus.LookSurprise = Button("Surprise", foot, "Surprise me", Yellow, Ink, Left, new Vector2(582, 0), new Vector2(350, 86), 36, "dice");
            var help = Keys("Help", foot, 42, Cream, "@mouse_left", "Drag to turn", "#Enter", "Choose", "#Esc", "Back");
            Pin(help, Right, new Vector2(-52, 0), new Vector2(700, 44));
            help.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
        }

        /// <summary>A picture of something to wear.</summary>
        private static LookTile PieceTile(Transform store)
        {
            var body = Slab("Look Tile", store, Ink, 18);
            Pin(body, Middle, Vector2.zero, new Vector2(138, 208));
            body.GetComponent<Image>().raycastTarget = true;
            var tile = body.gameObject.AddComponent<LookTile>();
            tile.On = Yellow;
            tile.Off = Plate;
            var face = Inset(Slab("Face", body, Plate, 14), 4, 10, 4, 4);
            tile.Colour = face.GetComponent<Image>();
            var glow = Inset(Slab("Back", face, Colour("#4a55ad"), 11), 6, 46, 6, 6);
            var picture = Raw("Picture", glow, "Rays", Color.white);
            Pin(picture.rectTransform, Middle, Vector2.zero, Vector2.one * 128);
            tile.Picture = picture;
            tile.None = Icon("cross", glow, Muted.With(0.6f), Middle, Vector2.zero, 64).gameObject;
            var strip = Slab("Strip", face, Ink, 9);
            strip.anchorMax = BottomRight;
            strip.pivot = Bottom;
            strip.offsetMin = new Vector2(6, 6);
            strip.offsetMax = new Vector2(-6, 42);
            tile.Label = Text("Name", strip, "", 24, Cream, _body).Fit(15);
            Inset(tile.Label.rectTransform, 6, 0, 6, 0);
            tile.Worn = Tick(body);
            tile.Button = Pressed(body, face, 1.04f, 24);
            tile.gameObject.SetActive(false);
            return tile;
        }

        /// <summary>On the corner of whatever's in use.</summary>
        private static GameObject Tick(Transform body)
        {
            var worn = Child("Worn", body);
            Pin(worn, TopRight, new Vector2(4, 4), Vector2.one * 48);
            Slab("Edge", worn, Ink, 16);
            Inset(Slab("Face", worn, Green, 12), 4, 4, 4, 4);
            Icon("tick", worn, Cream, Middle, Vector2.zero, 28);
            return worn.gameObject;
        }

        private static LookTile ColourTile(Transform store)
        {
            var body = Slab("Colour Tile", store, Ink, 16);
            Pin(body, Middle, Vector2.zero, new Vector2(61, 72));
            body.GetComponent<Image>().raycastTarget = true;
            var tile = body.gameObject.AddComponent<LookTile>();
            var face = Inset(Slab("Face", body, Color.white, 12), 4, 10, 4, 4);
            tile.Colour = face.GetComponent<Image>();
            var worn = Child("Worn", face);
            Pin(worn, Middle, Vector2.zero, Vector2.one * 38);
            Slab("Edge", worn, Ink, 13);
            Icon("tick", worn, Cream, Middle, Vector2.zero, 25);
            tile.Worn = worn.gameObject;
            tile.Button = Pressed(body, face, 1.08f, 20);
            tile.gameObject.SetActive(false);
            return tile;
        }

        private static Button Pressed(RectTransform body, RectTransform face, float grow, float round)
        {
            var button = body.gameObject.AddComponent<Button>();
            button.transition = UnityEngine.UI.Selectable.Transition.None;
            button.targetGraphic = body.GetComponent<Image>();
            Feel(body, face, Frame(body, round, 0, 5), grow).Depth = 5;
            return button;
        }
    }
}
