using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace FootRace.Editor
{
    /// <summary>Lays out what's shown during a round in an arena. ArenaHud.cs makes it work.</summary>
    public static partial class HudBuilder
    {
        private static ArenaHud ArenaHud(Transform root)
        {
            var whole = Fill("Arena", root);
            whole.SetAsFirstSibling(); // under the menus
            var hud = whole.gameObject.AddComponent<ArenaHud>();
            hud.Icons = ArenaIcons();
            ArenaAiming(hud, whole);
            var panels = Fill("Panels", whole);
            hud.Panels = panels.gameObject.AddComponent<CanvasGroup>();
            ArenaScores(hud, panels);
            hud.Health = Vitals(panels);
            ArenaPowers(hud, panels);
            ArenaGun(hud, panels);
            ArenaFeed(hud, panels);
            ArenaMessages(hud, whole);
            ArenaBoard(hud, whole);
            return hud;
        }

        private static Sprite[] ArenaIcons() =>
            ArenaModes.All.Select(m => m.Icon).Concat(new[] { "play", "flag", "friends", "star", "clock", "screen", "gun" }).Distinct().Select(n => Picture("Icons/" + n)).ToArray();

        /// <summary>The time in the middle, with the player's score on its left and whoever they're up against on its right.</summary>
        private static void ArenaScores(ArenaHud hud, Transform panels)
        {
            var top = Pin(Child("Scores", panels), Top, new Vector2(0, -26), new Vector2(760, 84));
            hud.YourPlate = ScorePlate("You", top, Left, "You", out hud.YourScore, out _);
            hud.BestPlate = ScorePlate("Best", top, Right, "", out hud.BestScore, out hud.BestName);
            var clock = Pin(Child("Clock", top), Middle, Vector2.zero, new Vector2(230, 84));
            Slab("Edge", clock, Ink, 16, Lean);
            Inset(Slab("Plate", clock, Plate, 12, Lean), 5, 5, 5, 5);
            hud.Clock = Text("Time", clock, "0:00", 48, Cream, _sign).Fit(30);
            Inset(hud.Clock.rectTransform, 16, 0, 16, 0);
            hud.ClockUsual = Cream;
            hud.ClockLate = Colour("#ff7a6b");

            var note = Tag("Note", panels, "", 25, Yellow, Ink, out var words);
            Pin(note, Top, new Vector2(0, -120), new Vector2(430, 48));
            hud.Note = words.Fit(17);
            hud.NoteTag = note.gameObject;

            hud.Mode = TextAt("Mode", panels, "", 36, Yellow, TopLeft, new Vector2(Side + 6, -28), new Vector2(480, 50), _heavy, TextAlignmentOptions.Left, true);
            hud.Goal = TextAt("Goal", panels, "", 25, Cream, TopLeft, new Vector2(Side + 6, -74), new Vector2(480, 38), _heavy, TextAlignmentOptions.Left, true);
        }

        /// <summary>The cards they've won in a showdown, under what's being played, and the dash above their health.</summary>
        private static void ArenaPowers(ArenaHud hud, Transform panels)
        {
            hud.Powers = Strip(panels, 5);
            Pin((RectTransform)hud.Powers.transform, TopLeft, new Vector2(Side + 6, -124), new Vector2(480, 180));
            hud.Powers.transform.localScale = Vector3.one * 0.75f;
            hud.Dash = Ability("Dash", panels, 0, "powers/dash", "E", out hud.DashWait, out hud.DashText);
            hud.DashText.fontSize = 34;
            Pin(hud.DashText.rectTransform, BottomRight, new Vector2(8, -10), new Vector2(50, 46));
            hud.Dash.gameObject.SetActive(false);
        }

        private static Image ScorePlate(string name, Transform top, Vector2 side, string who, out TMP_Text score, out TMP_Text label)
        {
            float way = side.x > 0.5f ? 1 : -1;
            var plate = Pin(Child(name, top), side, new Vector2(way * -8, 2), new Vector2(250, 72));
            Slab("Edge", plate, Ink, 14, Lean);
            var face = Inset(Slab("Face", plate, Plate, 10, Lean), 5, 5, 5, 5);
            score = TextAt("Score", plate, "0", 44, Cream, side, new Vector2(way * -24, 0), new Vector2(92, 60), _sign, way > 0 ? TextAlignmentOptions.Right : TextAlignmentOptions.Left).Fit(24);
            label = TextAt("Name", plate, who, 25, Cream, side, new Vector2(way * -118, 0), new Vector2(110, 50), _heavy, way > 0 ? TextAlignmentOptions.Right : TextAlignmentOptions.Left).Fit(15);
            return face.GetComponent<Image>();
        }

        private static void ArenaGun(ArenaHud hud, Transform panels)
        {
            var gun = Pin(Child("Gun", panels), BottomRight, new Vector2(-Side, 36), new Vector2(430, 236));
            hud.Gun = gun.gameObject;
            var plate = Pin(Child("Plate", gun), BottomRight, Vector2.zero, new Vector2(400, 164));
            plate.pivot = Middle;
            plate.anchoredPosition = new Vector2(-200, 82);
            hud.GunPlate = plate;
            Slab("Edge", plate, Ink, 18, Lean);
            Inset(Slab("Face", plate, Plate, 13, Lean), 5, 5, 5, 5);
            hud.GunName = TextAt("Name", plate, "", 29, Yellow, TopRight, new Vector2(-26, -10), new Vector2(330, 40), _heavy, TextAlignmentOptions.Right).Fit(18);
            hud.GunSort = TextAt("Sort", plate, "", 21, Cream, TopRight, new Vector2(-28, -48), new Vector2(330, 28), _heavy, TextAlignmentOptions.Right).Fit(15);
            hud.Rounds = TextAt("Rounds", plate, "", 66, Cream, BottomRight, new Vector2(-138, 12), new Vector2(200, 76), _sign, TextAlignmentOptions.Right).Fit(36);
            hud.Magazine = TextAt("Magazine", plate, "", 34, Muted, BottomRight, new Vector2(-26, 14), new Vector2(104, 50), _heavy, TextAlignmentOptions.Left);
            hud.RoundsUsual = Cream;
            hud.RoundsLow = Colour("#ff7a6b");
            // For guns that never run out.
            hud.Endless = TextAt("Endless", plate, "No limit", 38, Cream, BottomRight, new Vector2(-30, 24), new Vector2(280, 56), _heavy, TextAlignmentOptions.Right).gameObject;

            var reload = Pin(Child("Reload", plate), Bottom, new Vector2(-8, -26), new Vector2(360, 34));
            hud.Reload = reload.gameObject;
            Slab("Edge", reload, Ink, 11, Lean);
            var track = Inset(Slab("Track", reload, Deep, 8, Lean), 5, 5, 5, 5);
            hud.ReloadBar = Slab("Done", track, Yellow, 8, Lean);
            hud.ReloadWord = Text("Word", reload, "Reloading", 21, Cream, _heavy, TextAlignmentOptions.Center, true);

            var spare = Pin(Child("Spare", gun), TopRight, new Vector2(-8, 0), new Vector2(300, 48));
            hud.Spare = spare.gameObject;
            Pin(KeyCap(spare, "Q", 42), Right, Vector2.zero, Vector2.one * 42);
            hud.SpareName = TextAt("Name", spare, "", 26, Cream, Right, new Vector2(-54, 0), new Vector2(246, 44), _heavy, TextAlignmentOptions.Right, true).Fit(17);
        }

        private static void ArenaFeed(ArenaHud hud, Transform panels)
        {
            var feed = Pin(Child("Feed", panels), TopRight, new Vector2(-Side, -34), new Vector2(560, 240));
            hud.Feed = new KillRow[5];
            for (int i = 0; i < hud.Feed.Length; i++)
            {
                var row = Pin(Child("Row", feed), TopRight, Vector2.zero, new Vector2(400, 42));
                Slab("Back", row, Ink.With(0.82f), 11);
                var mine = Fill("Mine", row);
                var ring = mine.gameObject.AddComponent<Image>();
                ring.sprite = Picture("Ring", 50);
                ring.type = Image.Type.Sliced;
                ring.pixelsPerUnitMultiplier = 4;
                ring.color = Yellow;
                ring.raycastTarget = false;
                var line = row.gameObject.AddComponent<KillRow>();
                line.Mine = mine.gameObject;
                line.Words = Text("Words", row, "", 23, Cream, _heavy);
                line.Group = row.gameObject.AddComponent<CanvasGroup>();
                row.gameObject.SetActive(false);
                hud.Feed[i] = line;
            }
        }

        private static CanvasGroup Group(Component c)
        {
            var group = c.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = false;
            return group;
        }

        private static void ArenaMessages(ArenaHud hud, Transform whole)
        {
            var call = Pin(Child("Callout", whole), Top, new Vector2(0, -350), new Vector2(1200, 110));
            call.pivot = Middle;
            hud.Callout = Group(call);
            hud.CalloutText = Text("Words", call, "", 64, Yellow, _sign, TextAlignmentOptions.Center, true).Fit(36);

            var gone = Pin(Child("Out", whole), Middle, new Vector2(0, -190), new Vector2(900, 56));
            hud.Out = Group(gone);
            hud.OutText = Text("Words", gone, "", 34, Cream, _heavy, TextAlignmentOptions.Center, true);

            var told = Pin(Child("Told", whole), Top, new Vector2(0, -176), new Vector2(760, 122));
            hud.ToldMove = told;
            hud.Told = Group(told);
            var says = Pin(Child("Says", told), Top, new Vector2(0, -52), new Vector2(660, 56));
            Slab("Edge", says, Ink, 14, Lean);
            hud.ToldText = Text("Words", says, "", 25, Cream).Fit(17);
            Inset(hud.ToldText.rectTransform, 26, 2, 26, 10);
            Pin(Tag("Title", told, "", 34, Orange, Cream, out var title), Top, Vector2.zero, new Vector2(560, 62));
            hud.ToldTitle = title.Fit(21);

            var intro = Pin(Child("Intro", whole), Left, new Vector2(-30, 150), new Vector2(1060, 270));
            hud.IntroMove = intro;
            hud.Intro = Group(intro);
            Inset(Slab("Shadow", intro, Ink, 20, Lean), 0, 34, 0, 34);
            var tape = Tape("Tape", intro, 26);
            tape.anchorMin = Vector2.zero;
            tape.anchorMax = BottomRight;
            tape.pivot = Bottom;
            tape.sizeDelta = new Vector2(-60, 26);
            tape.anchoredPosition = new Vector2(-16, 24);
            var tile = Pin(Child("Tile", intro), Left, new Vector2(84, 6), Vector2.one * 128);
            Slab("Edge", tile, Ink, 26);
            Inset(Slab("Face", tile, Yellow, 20), 6, 6, 6, 6);
            hud.IntroIcon = Icon("star", tile, Ink, Middle, Vector2.zero, 84);
            Pin(Tag("Place", intro, "", 29, Orange, Cream, out var place), TopLeft, new Vector2(230, -6), new Vector2(520, 58));
            hud.IntroPlace = place.Fit(19);
            hud.IntroName = TextAt("Name", intro, "", 66, Yellow, Left, new Vector2(238, 20), new Vector2(770, 90), _sign, TextAlignmentOptions.Left).Fit(34);
            hud.IntroRule = TextAt("Rule", intro, "", 29, Cream, Left, new Vector2(240, -44), new Vector2(760, 44), _body, TextAlignmentOptions.Left).Fit(20);
            var keys = Tip("Controls", intro, 0, 1270, "#F", "Smack", "#R", "Reload", "#X", "Inspect", "#Ctrl", "Slide, crouch", "#Q", "Swap", "#V", "View", "#Tab", "Scores");
            keys.alpha = 1;
            Pin((RectTransform)keys.transform, BottomLeft, new Vector2(14, -62), new Vector2(1170, 66));

            var count = Pin(Child("Count", whole), Middle, new Vector2(0, 90), new Vector2(700, 260));
            hud.CountIn = Group(count);
            hud.CountText = Text("Number", count, "", 190, Yellow, _sign, TextAlignmentOptions.Center, true);

            var down = Pin(Child("Down", whole), Bottom, new Vector2(0, 40), new Vector2(780, 190));
            hud.Down = Group(down);
            Slab("Edge", down, Ink.With(0.92f), 22, Lean);
            hud.DownWho = TextAt("Who", down, "", 50, Cream, Top, new Vector2(0, -18), new Vector2(700, 66), _heavy).Fit(28);
            hud.DownGun = TextAt("Gun", down, "", 29, Yellow, Top, new Vector2(0, -80), new Vector2(700, 42), _body).Fit(20);
            hud.DownWait = TextAt("Wait", down, "", 30, Cyan, Bottom, new Vector2(0, 16), new Vector2(700, 44), _heavy);
            var guns = Pin(Child("Loadout", down), Top, new Vector2(0, 66), new Vector2(620, 58));
            Slab("Edge", guns, Ink.With(0.92f), 16, Lean);
            Pin(KeyCap(guns, "Q", 42), Left, new Vector2(24, 0), new Vector2(42, 42));
            hud.DownLoadout = TextAt("Words", guns, "", 27, Cream, Left, new Vector2(82, 0), new Vector2(510, 44), _body, TMPro.TextAlignmentOptions.Left).Fit(17);
            hud.DownGuns = guns.gameObject;
        }

        /// <summary>Held up with Tab, and again when it's over.</summary>
        private static void ArenaBoard(ArenaHud hud, Transform whole)
        {
            var board = Board("Scoreboard", whole);
            Pin(board, Middle, new Vector2(0, -10), new Vector2(1060, 700));
            hud.Board = Group(board);
            hud.BoardTitle = TextAt("Title", board, "", 46, Yellow, TopLeft, new Vector2(48, -20), new Vector2(560, 64), _sign, TextAlignmentOptions.Left).Fit(28);
            hud.BoardTeams = TextAt("Teams", board, "", 34, Cream, TopRight, new Vector2(-48, -24), new Vector2(420, 56), _heavy, TextAlignmentOptions.Right);
            var tray = Inset(Tray("Tray", board), 26, 28, 26, 96);
            TMP_Text Cell(Transform on, string name, string words, float right, float size, Color colour) =>
                TextAt(name, on, words, size, colour, Right, new Vector2(-right, 0), new Vector2(130, 48), _heavy);
            var head = Pin(Child("Head", tray), Top, new Vector2(0, -8), new Vector2(980, 40));
            Cell(head, "Score", "Score", 440, 22, Muted);
            Cell(head, "Kills", "Knockouts", 296, 22, Muted);
            Cell(head, "Deaths", "Out", 156, 22, Muted);
            Cell(head, "Assists", "Assists", 20, 22, Muted);
            hud.Rows = new ArenaScoreRow[Arena.Most];
            for (int i = 0; i < hud.Rows.Length; i++)
            {
                var line = Pin(Slab("Row", tray, Plate, 11, Lean), Top, new Vector2(0, -50 - i * 63), new Vector2(964, 57));
                var row = line.gameObject.AddComponent<ArenaScoreRow>();
                row.Usual = Plate;
                row.You = Colour("#4a53b5");
                row.Back = line.GetComponent<Image>();
                var badge = Pin(Slab("Badge", line, Yellow, 9, Lean), Left, new Vector2(8, 0), new Vector2(60, 45));
                row.Badge = badge.GetComponent<Image>();
                row.Place = Text("Place", badge, "", 27, Ink, _sign);
                row.Name = TextAt("Name", line, "", 30, Cream, Left, new Vector2(88, 0), new Vector2(320, 50), _body, TextAlignmentOptions.Left).Fit(19);
                row.Score = Cell(line, "Score", "0", 432, 34, Yellow);
                row.Kills = Cell(line, "Kills", "0", 288, 29, Cream);
                row.Deaths = Cell(line, "Deaths", "0", 148, 29, Cream);
                row.Assists = Cell(line, "Assists", "0", 12, 29, Cream);
                hud.Rows[i] = row;
            }
        }

        private static void ArenaAiming(ArenaHud hud, Transform whole)
        {
            hud.Hurt = RedEdges(whole);
            (hud.Scope, hud.ScopeLeft, hud.ScopeRight) = Glass(whole);
            hud.Scope.SetActive(false);
            var arc = Drawn("Arc", 512, (x, y) =>
            {
                float away = Mathf.Sqrt(x * x + y * y), turn = Mathf.Abs(Mathf.Atan2(x, y) * Mathf.Rad2Deg);
                if (turn > 24 || away < 0.8f || away > 0.97f) return Fade("#f23d3d", 0);
                bool inside = turn < 22.6f && away > 0.825f && away < 0.945f;
                return inside ? Fade("#f23d3d", 1) : Fade("#14172e", 0.9f);
            });
            hud.From = new CanvasGroup[4];
            for (int i = 0; i < hud.From.Length; i++) hud.From[i] = Group(Pin(Seen("Hurt From", whole, arc), Middle, Vector2.zero, Vector2.one * 520));
            (hud.Cross, hud.Ticks) = Crosshair(whole);
            hud.CrossSeen = Group(hud.Cross);
            hud.HitMark = HitMark(whole);
            hud.Strokes = hud.HitMark.GetComponentsInChildren<Image>().Where(i => i.name == "White").ToArray();
            hud.HitBody = Color.white;
            hud.HitHead = Yellow;
            hud.HitOut = Colour("#ff5a4d");

            hud.Numbers = new TMP_Text[10];
            for (int i = 0; i < hud.Numbers.Length; i++)
            {
                hud.Numbers[i] = TextAt("Damage", whole, "", 34, Cream, Middle, Vector2.zero, new Vector2(120, 50), _heavy, TextAlignmentOptions.Center, true);
                hud.Numbers[i].gameObject.SetActive(false);
            }

            var spot = Pin(Child("Spot", whole), Middle, Vector2.zero, new Vector2(64, 64));
            Slab("Edge", spot, Ink, 18);
            var face = Inset(Slab("Face", spot, Yellow, 13), 5, 5, 5, 5);
            hud.SpotFace = face.GetComponent<Image>();
            Icon("crown", spot, Ink, Middle, Vector2.zero, 42);
            hud.SpotFar = TextAt("Far", spot, "", 25, Cream, Top, new Vector2(0, -66), new Vector2(140, 34), _heavy, TextAlignmentOptions.Center, true);
            hud.Spot = spot;
            hud.SpotFree = Yellow;
            hud.SpotFought = Red;
            spot.gameObject.SetActive(false);
        }
    }
}
