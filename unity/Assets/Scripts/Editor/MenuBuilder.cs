using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

namespace FootRace.Editor
{
    /// <summary>Lays out the front page, Match Setup, pause and finish. Menus.cs makes them work.</summary>
    public static partial class HudBuilder
    {
        private static readonly Color Tray = Colour("#d5e6f3"), Orange = Colour("#d9540b");
        private static readonly Vector2 Top = new Vector2(0.5f, 1), Bottom = new Vector2(0.5f, 0), TopLeft = new Vector2(0, 1), Middle = Vector2.one / 2;

        private static void Menus(GameObject root)
        {
            var menus = root.AddComponent<Menus>();
            menus.TabOn = Gold;
            menus.TabOff = Soft;
            Front(menus, root.transform);
            Setup(menus, root.transform);
            Pause(menus, root.transform);
            Finish(menus, root.transform);
            menus.Setup.SetActive(false);
            menus.Pause.SetActive(false);
            menus.Finish.SetActive(false);
        }

        private static void Front(Menus menus, Transform root)
        {
            var front = Fill("Front", root);
            menus.Front = front.gameObject;
            var panel = Panel("Panel", front, Color.white);
            Pin(panel, Middle, Vector2.zero, new Vector2(640, 790));
            Pin(Text("Title", panel, "Rigger Run", 84, Ink).rectTransform, Top, new Vector2(0, -44), new Vector2(600, 110));
            menus.Host = Button("Host", panel, "Host game", Gold, GoldInk, Top, new Vector2(0, -190), new Vector2(460, 100), 40);
            var join = Button("Join", panel, "Join game", Soft, Ink, Top, new Vector2(0, -310), new Vector2(460, 100), 40);
            join.interactable = false;
            Pin(Text("Note", panel, "Playing online with friends isn’t built yet.", 24, Ink).rectTransform, Top, new Vector2(0, -416), new Vector2(600, 40));
            var sound = Button("Sound", panel, "Sound on", Soft, Ink, Top, new Vector2(0, -480), new Vector2(460, 76), 32);
            menus.Quit = Button("Quit", panel, "Quit", Soft, Ink, Top, new Vector2(0, -664), new Vector2(460, 76), 32);
            menus.Mutes = new[] { sound };
            menus.Shakes = new[] { Button("Shake", panel, "", Soft, Ink, Top, new Vector2(-117, -572), new Vector2(226, 76), 28) };
            menus.Flashes = new[] { Button("Flashes", panel, "", Soft, Ink, Top, new Vector2(117, -572), new Vector2(226, 76), 28) };
        }

        private static void Setup(Menus menus, Transform root)
        {
            var setup = Fill("Match Setup", root);
            menus.Setup = setup.gameObject;
            var panel = Panel("Panel", setup, Color.white);
            Pin(panel, Middle, Vector2.zero, new Vector2(1500, 880));
            var title = Text("Title", panel, "Match Setup", 56, Ink);
            title.alignment = TextAlignmentOptions.Left;
            Pin(title.rectTransform, TopLeft, new Vector2(40, -24), new Vector2(500, 80));
            menus.CoursesTab = Button("Courses Tab", panel, "Courses", Soft, Ink, Vector2.one, new Vector2(-280, -28), new Vector2(230, 72), 34);
            menus.RulesTab = Button("Rules Tab", panel, "Rules", Soft, Ink, Vector2.one, new Vector2(-40, -28), new Vector2(230, 72), 34);

            Courses(menus, panel);
            Rules(menus, panel);

            menus.Leave = Button("Leave", panel, "Back", Soft, Ink, Vector2.zero, new Vector2(40, 28), new Vector2(200, 80), 32);
            menus.Summary = Text("Summary", panel, "", 25, Ink);
            Pin(menus.Summary.rectTransform, Bottom, new Vector2(-50, 28), new Vector2(860, 80));
            menus.Begin = Button("Begin", panel, "Start match", Gold, GoldInk, new Vector2(1, 0), new Vector2(-40, 28), new Vector2(300, 80), 36);
        }

        private static RectTransform Page(string name, Transform panel)
        {
            var page = Fill(name, panel);
            page.offsetMin = new Vector2(40, 124);
            page.offsetMax = new Vector2(-40, -116);
            return page;
        }

        private static void Courses(Menus menus, Transform panel)
        {
            var page = Page("Courses", panel);
            menus.CoursesPage = page.gameObject;
            Heading("Not playing", page, 0);
            menus.PlayingTitle = Heading("Playing", page, 720);
            menus.AddAll = Button("Add All", page, "Add all", Soft, Ink, TopLeft, new Vector2(550, 0), new Vector2(150, 50), 25);
            menus.RandomOrder = Button("Random Order", page, "Random order: off", Soft, Ink, TopLeft, new Vector2(975, 0), new Vector2(265, 50), 25);
            menus.RemoveAll = Button("Remove All", page, "Remove all", Soft, Ink, TopLeft, new Vector2(1250, 0), new Vector2(170, 50), 25);
            menus.Waiting = List("Not Playing List", page, 0, 60);
            menus.Playing = List("Playing List", page, 720, 60);
            menus.Difficulties = new[] { Green, Gold, Colour("#e23b32") };

            menus.Gap = Child("Gap", page);
            Tall(menus.Gap, 58);
            menus.Gap.gameObject.AddComponent<Image>().color = new Color(1, 0.79f, 0.24f, 0.55f);
            menus.Gap.GetComponent<Image>().raycastTarget = false;
            menus.Gap.gameObject.SetActive(false);

            var body = Panel("Course Row", page, Color.white);
            body.GetComponent<Image>().raycastTarget = true; // to drag it by
            body.sizeDelta = new Vector2(660, 58);
            Tall(body, 58);
            var row = body.gameObject.AddComponent<CourseRow>();
            row.Group = body.gameObject.AddComponent<CanvasGroup>();
            var tag = Panel("Difficulty", body, Green);
            Pin(tag, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(22, 34));
            row.Tag = tag.GetComponent<Image>();
            row.Label = Label("Name", body, 50, 380, 28);
            row.Try = Button("Try", body, "Try it", Soft, Ink, new Vector2(1, 0.5f), new Vector2(-146, 0), new Vector2(100, 44), 23);
            row.Move = Button("Move", body, "Add", Gold, GoldInk, new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(128, 44), 23);
            row.gameObject.SetActive(false);
            menus.CourseRow = row;
        }

        private static void Rules(Menus menus, Transform panel)
        {
            var page = Page("Rules", panel);
            menus.RulesPage = page.gameObject;
            Heading("Rules", page, 0);
            menus.Reset = Button("Reset", page, "Reset to usual", Soft, Ink, TopLeft, new Vector2(480, 0), new Vector2(220, 50), 25);
            Heading("Pick-up chances", page, 720);
            menus.FirstPlace = Button("First Place", page, "In first place", Soft, Ink, TopLeft, new Vector2(1010, 0), new Vector2(200, 50), 25);
            menus.LastPlace = Button("Last Place", page, "In last place", Soft, Ink, TopLeft, new Vector2(1220, 0), new Vector2(200, 50), 25);
            menus.RuleList = List("Rule List", page, 0, 60);
            menus.ItemList = List("Pick-up List", page, 720, 60);
            menus.RuleRow = Row("Rule Row", page, false);
            menus.ItemRow = Row("Pick-up Row", page, true);
            page.gameObject.SetActive(false);
        }

        private static SettingRow Row(string name, Transform page, bool icon)
        {
            var body = Panel(name, page, Color.white);
            body.sizeDelta = new Vector2(660, 58);
            Tall(body, 58);
            var row = body.gameObject.AddComponent<SettingRow>();
            row.Usual = Ink;
            row.Changed = Orange;
            if (icon)
            {
                var picture = Child("Icon", body);
                Pin(picture, new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(46, 46));
                row.Icon = picture.gameObject.AddComponent<UnityEngine.UI.RawImage>();
                row.Icon.raycastTarget = false;
            }
            row.Label = Label("Name", body, icon ? 68 : 18, icon ? 220 : 290, 25);
            row.Slider = Slider(body);
            row.Switch = Button("Switch", body, "On", Soft, Ink, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(110, 44), 25);
            row.Value = Text("Value", body, "", 25, Ink);
            Pin(row.Value.rectTransform, new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(106, 44));
            row.gameObject.SetActive(false);
            return row;
        }

        private static UnityEngine.UI.Slider Slider(Transform parent)
        {
            var rect = Child("Slider", parent);
            Pin(rect, new Vector2(1, 0.5f), new Vector2(-128, 0), new Vector2(220, 40));
            var slider = rect.gameObject.AddComponent<UnityEngine.UI.Slider>();
            var track = Panel("Track", rect, Tray);
            track.anchorMin = new Vector2(0, 0.5f);
            track.anchorMax = new Vector2(1, 0.5f);
            track.sizeDelta = new Vector2(0, 16);
            track.GetComponent<Image>().raycastTarget = true;
            track.GetComponent<Image>().pixelsPerUnitMultiplier = 6;
            var fill = Panel("Fill", track, Gold);
            fill.sizeDelta = Vector2.zero;
            fill.GetComponent<Image>().pixelsPerUnitMultiplier = 6;
            var run = Fill("Handle Area", rect);
            run.offsetMin = new Vector2(14, 0);
            run.offsetMax = new Vector2(-14, 0);
            var handle = Panel("Handle", run, Ink);
            handle.sizeDelta = new Vector2(28, -6);
            var image = handle.GetComponent<Image>();
            image.raycastTarget = true;
            image.pixelsPerUnitMultiplier = 3;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = image;
            var still = slider.navigation;
            still.mode = UnityEngine.UI.Navigation.Mode.None;
            slider.navigation = still;
            return slider;
        }

        /// <summary>A list that scrolls when it's too long. Returns where its rows go.</summary>
        private static RectTransform List(string name, Transform page, float x, float down)
        {
            var tray = Panel(name, page, Tray);
            tray.anchorMin = new Vector2(0, 0);
            tray.anchorMax = new Vector2(0, 1);
            tray.pivot = TopLeft;
            tray.offsetMin = new Vector2(x, 0);
            tray.offsetMax = new Vector2(x + 700, -down);
            tray.GetComponent<Image>().raycastTarget = true; // for the wheel
            var view = Fill("View", tray);
            view.offsetMin = new Vector2(10, 10);
            view.offsetMax = new Vector2(-30, -10);
            view.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var rows = Child("Rows", view);
            rows.anchorMin = new Vector2(0, 1);
            rows.anchorMax = Vector2.one;
            rows.pivot = Top;
            rows.sizeDelta = Vector2.zero;
            var layout = rows.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 6;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            rows.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            var track = Child("Scrollbar", tray);
            track.anchorMin = new Vector2(1, 0);
            track.anchorMax = Vector2.one;
            track.pivot = new Vector2(1, 0.5f);
            track.sizeDelta = new Vector2(14, -24);
            track.anchoredPosition = new Vector2(-8, 0);
            var handle = Panel("Handle", track, Ink);
            handle.sizeDelta = Vector2.zero;
            handle.GetComponent<Image>().raycastTarget = true;
            handle.GetComponent<Image>().pixelsPerUnitMultiplier = 6;
            var bar = track.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = handle.GetComponent<Image>();
            bar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;

            var scroll = tray.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            scroll.viewport = view;
            scroll.content = rows;
            scroll.horizontal = false;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.AutoHide;
            return rows;
        }

        private static void Pause(Menus menus, Transform root)
        {
            var pause = Fill("Pause", root);
            menus.Pause = pause.gameObject;
            var panel = Panel("Panel", pause, Color.white);
            Pin(panel, Middle, Vector2.zero, new Vector2(1100, 736));
            menus.PauseTitle = Text("Title", panel, "", 46, Ink);
            Pin(menus.PauseTitle.rectTransform, Top, new Vector2(0, -32), new Vector2(1040, 80));
            menus.CarryOn = Button("Carry On", panel, "Carry on", Gold, GoldInk, TopLeft, new Vector2(48, -148), new Vector2(420, 92), 36);
            menus.PauseAgain = Button("Again", panel, "Start course again", Soft, Ink, TopLeft, new Vector2(48, -260), new Vector2(420, 92), 32);
            menus.End = Button("End", panel, "End match", Soft, Ink, TopLeft, new Vector2(48, -372), new Vector2(420, 92), 32);
            var sound = Button("Sound", panel, "Sound on", Soft, Ink, TopLeft, new Vector2(48, -484), new Vector2(420, 92), 32);
            menus.Mutes = new[] { menus.Mutes[0], sound };
            menus.Shakes = new[] { menus.Shakes[0], Button("Shake", panel, "", Soft, Ink, TopLeft, new Vector2(48, -596), new Vector2(204, 92), 26) };
            menus.Flashes = new[] { menus.Flashes[0], Button("Flashes", panel, "", Soft, Ink, TopLeft, new Vector2(264, -596), new Vector2(204, 92), 26) };
            var rules = Panel("Rules", panel, Soft);
            Pin(rules, Vector2.one, new Vector2(-48, -148), new Vector2(540, 540));
            menus.PauseRules = Text("Text", rules, "", 26, Ink);
        }

        private static void Finish(Menus menus, Transform root)
        {
            var finish = Fill("Finish", root);
            menus.Finish = finish.gameObject;
            var panel = Panel("Panel", finish, Color.white);
            Pin(panel, Top, new Vector2(0, -60), new Vector2(720, 230)); // clear of the runner's victory dance
            menus.Result = Text("Result", panel, "", 46, Ink);
            Pin(menus.Result.rectTransform, Top, new Vector2(0, -24), new Vector2(690, 76));
            menus.Back = Button("Back", panel, "Match Setup", Soft, Ink, Vector2.zero, new Vector2(36, 28), new Vector2(310, 80), 32);
            menus.Next = Button("Next", panel, "Next course", Gold, GoldInk, new Vector2(1, 0), new Vector2(-36, 28), new Vector2(310, 80), 32);
            menus.Again = Button("Again", panel, "Run it again", Gold, GoldInk, new Vector2(1, 0), new Vector2(-36, 28), new Vector2(310, 80), 32);

            var card = Panel("Scorecard", finish, Color.white);
            Pin(card, TopLeft, new Vector2(32, -60), new Vector2(480, 660));
            menus.Scorecard = card.gameObject;
            Pin(Text("Title", card, "Scorecard", 38, Ink).rectTransform, Top, new Vector2(0, -18), new Vector2(440, 56));
            menus.Scores = Text("Scores", card, "", 26, Ink);
            menus.Scores.alignment = TextAlignmentOptions.TopLeft;
            menus.Scores.rectTransform.offsetMin = new Vector2(32, 16);
            menus.Scores.rectTransform.offsetMax = new Vector2(-16, -86);
        }

        // ---------- Pieces ----------

        private static TMP_Text Heading(string words, Transform page, float x)
        {
            var text = Label(words, page, x + 6, 440, 32);
            Pin(text.rectTransform, TopLeft, new Vector2(x + 6, 0), new Vector2(440, 50));
            text.text = words;
            return text;
        }

        private static TMP_Text Label(string name, Transform parent, float x, float wide, float size)
        {
            var text = Text(name, parent, "", size, Ink);
            text.alignment = TextAlignmentOptions.Left;
            Pin(text.rectTransform, new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(wide, 50));
            return text;
        }

        private static Button Button(string name, Transform parent, string words, Color colour, Color ink, Vector2 corner, Vector2 at, Vector2 size, float letters)
        {
            var button = MakeButton(name, parent, words, colour, ink);
            Pin((RectTransform)button.transform, corner, at, size);
            button.GetComponentInChildren<TMP_Text>().fontSize = letters;
            var fade = button.colors;
            fade.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.5f);
            button.colors = fade;
            return button;
        }
    }
}
