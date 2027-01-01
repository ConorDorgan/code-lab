using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

namespace FootRace.Editor
{
    /// <summary>Lays out the arenas' screens. Menus.Arena.cs makes them work.</summary>
    public static partial class HudBuilder
    {
        private static void ArenaScreens(Menus menus, Transform root)
        {
            var store = Child("Arena Originals", root);
            menus.ArenaModeCard = ArenaCard(store);
            menus.ArenaRow = ArenaRow(store);
            menus.ArenaIcons = ArenaIcons();
            menus.ArenaPictures = new[] { "Assets/UI/Arenas", "Assets/sprites/arenas" }.Where(AssetDatabase.IsValidFolder)
                .SelectMany(f => AssetDatabase.FindAssets("t:Texture2D", new[] { f })).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<Texture2D>).ToArray();
            WhatToPlay(menus, root);
            ArenaSetup(menus, root);
            ArenaResults(menus, root);
            Vote(menus, root);
        }

        private static void WhatToPlay(Menus menus, Transform root)
        {
            var screen = Fill("What to Play", root);
            menus.PlayScreen = screen.gameObject;
            Banner(screen, "PICK A GAME", out _);
            menus.PlayCourses = PlayCard(screen, "Courses", "Obstacle courses", "Run, leap and shove your way past\nhammers, dogs and lava.", "Courses/crystal_cavern", Yellow, -1);
            menus.PlayArena = PlayCard(screen, "Arena", "Arena", "Guns out. Eleven party games\nagainst a crew of rivals.", "Arenas/toy_box", Orange, 1);
            var foot = Foot(screen);
            menus.PlayBack = Button("Back", foot, "Back", Cream, Ink, Left, new Vector2(60, 0), new Vector2(220, 86), 36, "back");
            Help(foot, 40);

            void Down(Button from, Button left, Button right) => from.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = right, selectOnDown = menus.PlayBack };
            Down(menus.PlayCourses, null, menus.PlayArena);
            Down(menus.PlayArena, menus.PlayCourses, null);
            menus.PlayBack.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = menus.PlayCourses, selectOnRight = menus.PlayArena };
        }

        /// <summary>A big board to press, with a picture in a window.</summary>
        private static Button PlayCard(Transform screen, string name, string words, string about, string picture, Color colour, int side)
        {
            const float wide = 700, tall = 600;
            var holder = Pin(Child(name, screen), Middle, new Vector2(side * (wide / 2 + 28), 0), new Vector2(wide, tall));
            holder.Comes(new Vector2(side * 1100, 0), 0.03f);
            var card = Slab("Card", holder, Ink, 32);
            card.GetComponent<Image>().raycastTarget = true;
            Inset(Slab("Side", card, Darker(colour, 0.58f), 27), 6, 6, 6, 6);
            var face = Inset(Slab("Face", card, Plate, 27), 6, 20, 6, 6);
            Inset((RectTransform)Tiled("Grip", face, "Weave", 46, 0.045f).transform, 8, 8, 8, 8);
            var window = Pin(Slab("Window", face, colour, 20), Top, new Vector2(0, -20), new Vector2(wide - 54, 330));
            Pin(Raw("Picture", window, picture, Color.white).rectTransform, Middle, Vector2.zero, new Vector2(wide - 70, 314)).GetComponent<UnityEngine.UI.RawImage>().uvRect = new Rect(0, 0.06f, 1, 0.885f);
            TextAt("Name", face, words, 58, Yellow, Bottom, new Vector2(0, 124), new Vector2(wide - 70, 80), _sign).Fit(32);
            TextAt("About", face, about, 29, Cream, Bottom, new Vector2(0, 28), new Vector2(wide - 70, 92), _body);
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = face.GetComponent<Image>();
            button.transition = UnityEngine.UI.Selectable.Transition.None;
            Feel(card, face, Frame(card, 42, 0), 1.03f);
            return button;
        }

        private static ArenaCard ArenaCard(Transform store)
        {
            var body = Pin(Slab("Mode Card", store, Ink, 18), Middle, Vector2.zero, new Vector2(321, 142));
            body.GetComponent<Image>().raycastTarget = true;
            var card = body.gameObject.AddComponent<ArenaCard>();
            var face = Inset(Slab("Face", body, Plate, 14), 4, 10, 4, 4);
            card.Face = face.GetComponent<Image>();
            var tile = Pin(Slab("Tile", face, Deep, 11), TopLeft, new Vector2(10, -9), Vector2.one * 48);
            card.IconBack = tile.GetComponent<Image>();
            card.Icon = Icon("star", tile, Cream, Middle, Vector2.zero, 34);
            card.Name = TextAt("Name", face, "", 27, Cream, TopLeft, new Vector2(68, -9), new Vector2(218, 48), _heavy, TextAlignmentOptions.Left).Fit(18);
            card.Rule = TextAt("Rule", face, "", 21, Muted, BottomLeft, new Vector2(14, 6), new Vector2(288, 60), _body, TextAlignmentOptions.TopLeft).Fit(16);
            card.Rule.textWrappingMode = TextWrappingModes.Normal;
            card.Usual = Plate;
            card.Picked = Colour("#4a53b5");
            card.IconUsual = Deep;
            card.IconPicked = Orange;
            var tick = Pin(Child("Chosen", body), TopRight, new Vector2(4, 4), Vector2.one * 46);
            Slab("Edge", tick, Ink, 15);
            Inset(Slab("Face", tick, Green, 11), 4, 4, 4, 4);
            Icon("tick", tick, Cream, Middle, Vector2.zero, 28);
            card.Chosen = tick.gameObject;
            card.Button = body.gameObject.AddComponent<Button>();
            card.Button.transition = UnityEngine.UI.Selectable.Transition.None;
            card.Button.targetGraphic = body.GetComponent<Image>();
            Feel(body, face, Frame(body, 24, 0, 6), 1.03f).Depth = 5;
            body.gameObject.SetActive(false);
            return card;
        }

        /// <summary>A stepper row, for a narrower board than Settings has.</summary>
        private static SettingRow ArenaRow(Transform store)
        {
            var row = SettingLine(store);
            row.name = "Arena Row";
            var room = row.GetComponent<UnityEngine.UI.LayoutElement>();
            room.minHeight = room.preferredHeight = 62;
            row.Label.rectTransform.sizeDelta = new Vector2(190, 56);
            ((RectTransform)row.Stepper.transform).sizeDelta = new Vector2(322, 54);
            ((RectTransform)row.Icon.transform).sizeDelta = Vector2.one * 48;
            row.gameObject.SetActive(false);
            return row;
        }

        private static void ArenaSetup(Menus menus, Transform root)
        {
            var screen = Fill("Arena Setup", root);
            menus.ArenaScreen = screen.gameObject;
            Banner(screen, "ARENA", out _);
            var body = Body(screen);

            var modes = Column("Modes", body, 0, 1085, "Pick a party game", out _);
            menus.ArenaModeList = List(Inset(Tray("Tray", modes), 24, 26, 24, 88), ModesAcross, new Vector2(321, 142), 8);

            var game = Column("Game", body, 1112, 688, "", out _);
            var window = Slab("Window", game, Ink, 18);
            window.anchorMin = TopLeft;
            window.anchorMax = TopRight;
            window.pivot = Top;
            window.sizeDelta = new Vector2(-52, 244);
            window.anchoredPosition = new Vector2(0, -26);
            var none = Inset(Slab("No Picture", window, Colour("#4a53b5"), 14), 4, 4, 4, 4);
            Pin(Raw("Rays", none, "Rays", Color.white.With(0.3f)).rectTransform, Middle, Vector2.zero, Vector2.one * 230);
            Icon("flag", none, Cream, Middle, new Vector2(0, 14), 110);
            menus.ArenaNoPicture = none.gameObject;
            var frame = Fill("Picture Window", window, 4);
            frame.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var picture = Raw("Picture", frame, "Rays", Color.white);
            var fits = picture.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>(); // fills the window and is cut off above and below
            fits.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
            fits.aspectRatio = 16 / 9f;
            menus.ArenaPicture = picture;
            Pin(Tag("Name", window, "", 32, Yellow, Ink, out var called), BottomLeft, new Vector2(14, 12), new Vector2(380, 56));
            menus.ArenaMapName = called.Fit(20);
            menus.ArenaMapWords = TextAt("Words", game, "", 25, Cream, Top, new Vector2(0, -276), new Vector2(620, 66), _body).Fit(18);
            menus.ArenaMapWords.textWrappingMode = TextWrappingModes.Normal;
            var rows = Child("Rows", game);
            Inset(rows, 26, 26, 26, 348);
            var layout = rows.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 5;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            menus.ArenaRows = rows;

            var foot = Foot(screen);
            menus.ArenaBack = Button("Back", foot, "Back", Cream, Ink, Left, new Vector2(60, 0), new Vector2(220, 86), 36, "back");
            menus.ArenaLoadouts = Button("Loadouts", foot, "Loadouts", Cyan, Ink, Left, new Vector2(306, 0), new Vector2(290, 86), 34, "gun");
            menus.ArenaSummary = Text("Summary", foot, "", 30, Cream, _body).Fit(20);
            Inset(menus.ArenaSummary.rectTransform, 630, 0, 470, 0);
            menus.ArenaBegin = Button("Begin", foot, "Start", Green, Ink, Right, new Vector2(-60, 0), new Vector2(380, 94), 42, "play");
        }

        private const int ModesAcross = 3; // as Menus.Arena has it

        private static void ArenaResults(Menus menus, Transform root)
        {
            var screen = Fill("Arena Finish", root);
            menus.ArenaFinish = screen.gameObject;
            menus.ArenaResult = TextAt("Result", screen, "", 108, Yellow, Top, new Vector2(0, -34), new Vector2(1600, 140), _sign, TextAlignmentOptions.Center, true).Fit(56);
            menus.ArenaResult.Comes(Vector2.zero, 0, 2.2f, -8);
            menus.ArenaResultWords = TextAt("Words", screen, "", 34, Cream, Top, new Vector2(0, -172), new Vector2(1500, 50), _heavy, TextAlignmentOptions.Center, true).Fit(22);

            RectTransform Table(string name, string heading, Vector2 side, out TextMeshProUGUI title, out RectTransform board)
            {
                float way = side.x > 0.5f ? 1 : -1;
                board = Board(name, screen);
                Pin(board, side, new Vector2(-way * 56, 6), new Vector2(570, 610));
                board.Comes(new Vector2(way * 760, 0), 0.1f);
                title = TextAt("Heading", board, heading, 40, Cream, Top, new Vector2(0, -18), new Vector2(480, 62), _heavy);
                return List(Inset(Tray("Tray", board), 22, 18, 22, 84), 0, default, 6);
            }
            menus.ArenaRoundList = Table("Round Board", "This round", Left, out _, out var round);
            menus.ArenaRoundBoard = round;
            menus.ArenaPartyList = Table("Party Board", "Party points", Right, out var party, out var points);
            menus.ArenaPartyTitle = party;
            menus.ArenaPartyBoard = points;

            menus.ArenaNext = Button("Next", screen, "Play again", Green, Ink, BottomRight, new Vector2(-60, 50), new Vector2(440, 112), 44, "play");
            menus.ArenaAgain = Button("Again", screen, "Same arena", Yellow, Ink, BottomRight, new Vector2(-524, 58), new Vector2(340, 96), 34, "flag");
            menus.ArenaChange = Button("Change", screen, "Change mode", Cyan, Ink, BottomLeft, new Vector2(330, 58), new Vector2(360, 96), 34, "sliders");
            menus.ArenaMenu = Button("Menu", screen, "Menu", Cream, Ink, BottomLeft, new Vector2(60, 58), new Vector2(246, 96), 34, "leave");
            foreach (var b in new[] { menus.ArenaNext, menus.ArenaAgain, menus.ArenaChange, menus.ArenaMenu }) b.Comes(new Vector2(0, -260), 0.18f);
        }
    }
}
