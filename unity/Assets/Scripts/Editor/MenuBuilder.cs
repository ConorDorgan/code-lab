using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using RawImage = UnityEngine.UI.RawImage;

namespace FootRace.Editor
{
    /// <summary>Lays out the title, settings, Match Setup, friends, room, pause and finish. Menus.cs makes them work.</summary>
    public static partial class HudBuilder
    {
        private static void Menus(GameObject root)
        {
            var menus = root.AddComponent<Menus>();
            menus.TabOn = Yellow;
            menus.TabOff = Plate;
            menus.TabInkOn = Ink;
            menus.TabInkOff = Cream;
            menus.Difficulties = Levels;
            var curtain = Fill("Curtain", root.transform);
            var dark = curtain.gameObject.AddComponent<Image>();
            dark.color = Ink.With(0.62f);
            dark.raycastTarget = false;
            menus.Curtain = curtain.gameObject.AddComponent<CanvasGroup>();
            menus.Curtain.blocksRaycasts = false;

            Rows(menus, root.transform);
            Front(menus, root.transform);
            SettingsPage(menus, root.transform);
            Setup(menus, root.transform);
            FriendsPage(menus, root.transform);
            Room(menus, root.transform);
            Pause(menus, root.transform);
            Finish(menus, root.transform);
            Draft(menus, root.transform);
            ArenaScreens(menus, root.transform);
            Wardrobe(menus, root.transform);
            ModelWorkshop(menus, root.transform);
            foreach (var screen in new[] { menus.SettingsScreen, menus.KeepScreen, menus.SuggestScreen, menus.Setup, menus.FriendsScreen, menus.LobbyScreen, menus.Pause, menus.Finish, menus.DraftScreen, menus.PlayScreen, menus.ArenaScreen, menus.ArenaFinish, menus.WardrobeScreen, menus.WorkshopScreen }) screen.SetActive(false);
        }

        // ---------- Title ----------

        /// <summary>Big letters with a coloured side and a dark edge, like cut-out plastic.</summary>
        private static RectTransform Lettering(string name, Transform parent, string words, float size, Color face, Color side)
        {
            var whole = Child(name, parent);
            foreach (var (layer, colour, down) in new[] { ("Base 2", Ink, 0.085f), ("Base 1", Ink, 0f), ("Side 4", side, 0.085f), ("Side 3", side, 0.065f), ("Side 2", side, 0.045f), ("Side 1", side, 0.025f), ("Face", face, 0f) })
            {
                var text = Text(layer, whole, words, size, colour, _sign, TextAlignmentOptions.Left, colour == Ink);
                Inset(text.rectTransform, 0, -down * size, 0, down * size);
            }
            return whole;
        }

        private static void Front(Menus menus, Transform root)
        {
            var front = Fill("Title", root);
            menus.Front = front.gameObject;
            var shade = Raw("Shade", front, "Fade", Ink.With(0.72f)).rectTransform;
            shade.anchorMax = new Vector2(0, 1);
            shade.sizeDelta = new Vector2(1050, 0);
            shade.pivot = Left;
            shade.anchoredPosition = Vector2.zero;

            var logo = Child("Logo", front);
            Pin(logo, TopLeft, new Vector2(84, -46), new Vector2(980, 400));
            logo.Comes(new Vector2(-900, 0), 0, 1, 6);
            var sway = Fill("Sway", logo);
            sway.localRotation = Quaternion.Euler(0, 0, 4);
            sway.gameObject.AddComponent<Drift>().Rock = 0.7f;
            var run = Lettering("Run", sway, "RUN", 252, Orange, Colour("#a4310a"));
            Pin(run, TopLeft, new Vector2(172, -150), new Vector2(760, 270));
            var rigger = Lettering("Rigger", sway, "RIGGER", 186, Yellow, Colour("#c96a00"));
            Pin(rigger, TopLeft, new Vector2(4, 0), new Vector2(900, 220));

            Button Item(string name, string words, string icon, Color colour, Color ink, float up, Vector2 size, float letters, float delay)
            {
                var button = Button(name, front, words, colour, ink, BottomLeft, new Vector2(104, up), size, letters, icon);
                button.GetComponent<RectTransform>().pivot = Left; // grows to the right
                button.GetComponent<RectTransform>().anchoredPosition += Vector2.up * size.y / 2;
                button.Comes(new Vector2(-760, 0), delay);
                return button;
            }
            menus.Solo = Item("Solo", "Play solo", "play", Yellow, Ink, 464, new Vector2(560, 116), 52, 0.05f);
            menus.Friends = Item("Friends", "Play online", "friends", Orange, Cream, 354, new Vector2(520, 98), 44, 0.09f);
            menus.Wardrobe = Item("Wardrobe", "Your runner", "shirt", Green, Ink, 250, new Vector2(470, 92), 40, 0.13f);
            menus.Settings = Item("Settings", "Settings", "gear", Cyan, Ink, 152, new Vector2(400, 86), 37, 0.17f);
            menus.ModelWorkshop = Item("Model Workshop", "Models", "box", Plate, Cream, 152, new Vector2(330, 86), 37, 0.17f);
            ((RectTransform)menus.ModelWorkshop.transform).anchoredPosition += Vector2.right * 424;
            menus.Quit = Item("Quit", "Quit", "leave", Cream, Ink, 60, new Vector2(300, 80), 35, 0.21f);
            menus.FriendsNote = TextAt("Friends Note", menus.Friends.transform, "Not ready yet", 26, Cream, Right, new Vector2(230, 0), new Vector2(210, 60), _heavy, TextAlignmentOptions.Left, true);
            menus.FriendsNote.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;

            Help(front, 30, true);
        }

        /// <summary>Along the bottom of a screen: which keys do what.</summary>
        private static void Help(Transform screen, float up, bool backed = false)
        {
            // Comes in after the buttons, so it's never there without them.
            if (backed) Pin(Slab("Help Back", screen, Ink.With(0.85f), 18, Lean), BottomRight, new Vector2(-40, up - 10), new Vector2(520, 62)).Comes(new Vector2(0, -160), 0.2f);
            var help = Keys("Help", screen, 42, Cream, "#Enter", "Choose", "#Esc", "Back", "@pad", "A / B");
            Pin(help, BottomRight, new Vector2(-52, up), new Vector2(560, 44));
            help.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
            if (backed) help.Comes(new Vector2(0, -160), 0.2f);
        }

        /// <summary>What's at the top of every screen but the title.</summary>
        private static TextMeshProUGUI Banner(Transform screen, string words, out RectTransform bar)
        {
            bar = Child("Banner", screen);
            bar.anchorMin = TopLeft;
            bar.anchorMax = TopRight;
            bar.pivot = Top;
            bar.sizeDelta = new Vector2(0, 118);
            bar.anchoredPosition = Vector2.zero;
            var back = bar.gameObject.AddComponent<Image>();
            back.color = Ink;
            back.raycastTarget = false;
            Tiled("Grip", bar, "Weave", 46, 0.04f);
            var tape = Tape("Tape", bar, 22, true);
            tape.anchorMin = Vector2.zero;
            tape.anchorMax = BottomRight;
            tape.pivot = Top;
            tape.sizeDelta = new Vector2(0, 22);
            tape.anchoredPosition = new Vector2(0, 2);
            bar.Comes(new Vector2(0, 160)).Bouncy(false);
            var title = TextAt("Title", bar, words, 62, Yellow, Left, new Vector2(60, 0), new Vector2(900, 100), _sign, TextAlignmentOptions.Left);
            return title;
        }

        private static void Bouncy(this Component c, bool on) => c.GetComponent<Arrive>().Bounce = on;

        /// <summary>Along the bottom of a screen, for the buttons that leave it.</summary>
        private static RectTransform Foot(Transform screen)
        {
            var foot = Child("Foot", screen);
            foot.anchorMin = Vector2.zero;
            foot.anchorMax = BottomRight;
            foot.pivot = Bottom;
            foot.sizeDelta = new Vector2(0, 126);
            foot.anchoredPosition = Vector2.zero;
            var back = foot.gameObject.AddComponent<Image>();
            back.color = Ink;
            back.raycastTarget = false;
            foot.Comes(new Vector2(0, -160)).Bouncy(false);
            return foot;
        }

        /// <summary>The middle of a screen, kept to a sensible width on very wide ones.</summary>
        private static RectTransform Body(Transform screen, float wide = 1800)
        {
            var body = Child("Body", screen);
            body.anchorMin = Bottom;
            body.anchorMax = Top;
            body.offsetMin = new Vector2(-wide / 2, 150);
            body.offsetMax = new Vector2(wide / 2, -164);
            return body;
        }

        // ---------- Rows ----------

        /// <summary>What Menus copies for each thing in a list.</summary>
        private static void Rows(Menus menus, Transform root)
        {
            var store = Child("Row Originals", root);
            menus.RuleRow = Row("Rule Row", store);
            menus.ItemRow = Row("Pick-up Row", store);
            menus.SettingOriginal = SettingLine(store);
            menus.ChoiceRow = SettingLine(store);
            menus.ChoiceRow.name = "Choice Row";
            menus.CourseCard = CourseCard(store);
            menus.CourseRow = PlayingRow(store);
            menus.Slot = SlotRow(store);
            menus.ScoreRow = ScoreLine(store);
            menus.LookOriginal = PieceTile(store);
            menus.ColourOriginal = ColourTile(store);
            menus.Pictures = AssetDatabase.IsValidFolder("Assets/UI/Courses") ? AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/UI/Courses" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal).Select(AssetDatabase.LoadAssetAtPath<Texture2D>).ToArray() : new Texture2D[0];
        }

        private static SettingRow Row(string name, Transform store)
        {
            var body = Slab(name, store, Ink, 14);
            Pin(body, Middle, Vector2.zero, new Vector2(820, 76));
            Tall(body, 76);
            Inset(Slab("Face", body, Plate, 11), 3, 3, 3, 3);
            var row = body.gameObject.AddComponent<SettingRow>();
            row.Usual = Cream;
            row.Changed = Yellow;
            row.On = Green;
            row.Off = Colour("#565d95");
            var icon = Child("Icon", body);
            Pin(icon, Left, new Vector2(14, 0), Vector2.one * 58);
            row.Icon = icon.gameObject.AddComponent<RawImage>();
            row.Icon.raycastTarget = false;
            row.Label = TextAt("Name", body, "", 30, Cream, Left, new Vector2(84, 0), new Vector2(330, 60), _body, TextAlignmentOptions.Left).Fit(20);
            var frame = Frame(body, 20, 0, 5);
            row.Slider = Slider(body, frame);
            Pin((RectTransform)row.Slider.transform, Right, new Vector2(-138, 0), new Vector2(270, 56));

            var back = Slab("Switch", body, Ink, 22);
            Pin(back, Right, new Vector2(-138, 0), new Vector2(112, 52));
            back.GetComponent<Image>().raycastTarget = true;
            var colour = Inset(Slab("Colour", back, Green, 18), 5, 5, 5, 5);
            var knob = Child("Knob", back);
            Pin(knob, Middle, new Vector2(26, 0), new Vector2(52, 46));
            Slab("Edge", knob, Ink, 18);
            Inset(Slab("Side", knob, Colour("#c9b58c"), 14), 4, 4, 4, 4);
            Inset(Slab("Face", knob, Cream, 14), 4, 9, 4, 4);
            row.Knob = knob;
            row.SwitchBack = colour.GetComponent<Image>();
            row.Switch = back.gameObject.AddComponent<Button>();
            row.Switch.transition = UnityEngine.UI.Selectable.Transition.None;
            row.Switch.targetGraphic = back.GetComponent<Image>();
            Feel(back, null, frame, 1);

            row.Value = TextAt("Value", body, "", 30, Cream, Right, new Vector2(-24, 0), new Vector2(104, 50), _heavy, TextAlignmentOptions.Right).Fit(20);
            var mark = Slab("Changed", body, Yellow, 4);
            Pin(mark, Left, new Vector2(3, 0), new Vector2(8, 44));
            row.Mark = mark.gameObject;
            row.gameObject.SetActive(false);
            return row;
        }

        private static CourseRow CourseCard(Transform store)
        {
            var body = Slab("Course Card", store, Ink, 18);
            Pin(body, Middle, Vector2.zero, new Vector2(336, 262));
            body.GetComponent<Image>().raycastTarget = true; // to press it or drag it by
            var row = body.gameObject.AddComponent<CourseRow>();
            var face = Inset(Slab("Face", body, Plate, 14), 4, 10, 4, 4);
            var picture = Raw("Picture", face, "Rays", Color.white);
            Inset(picture.rectTransform, 6, 78, 6, 6);
            row.Picture = picture;
            row.Label = Text("Name", face, "", 27, Cream, _heavy, TextAlignmentOptions.Left).Fit(18);
            Inset(row.Label.rectTransform, 14, 34, 62, 0);
            row.Label.rectTransform.anchorMax = BottomRight;
            row.Label.rectTransform.sizeDelta = new Vector2(-124, 40);
            row.Label.rectTransform.anchoredPosition = new Vector2(-48, 54);
            row.Stars = Stars(face, BottomLeft, new Vector2(12, 7), 28);
            row.StarOff = Deep;
            row.Hardness = TextAt("Hardness", face, "", 23, Cream, BottomLeft, new Vector2(100, 4), new Vector2(130, 34), _heavy, TextAlignmentOptions.Left);
            row.Try = Button("Try", face, "Try it", Cream, Ink, BottomRight, new Vector2(-6, 6), new Vector2(100, 58), 23, null, 0, 12);
            row.Move = body.gameObject.AddComponent<Button>();
            row.Move.transition = UnityEngine.UI.Selectable.Transition.None;
            row.Move.targetGraphic = body.GetComponent<Image>();
            var frame = Frame(body, 24, 0, 6);
            var feel = Feel(body, face, frame, 1.03f);
            feel.Depth = 5;
            var add = Child("Add", frame.transform);
            Pin(add, TopRight, new Vector2(2, 2), new Vector2(66, 66));
            Slab("Edge", add, Ink, 20);
            Inset(Slab("Face", add, Green, 15), 5, 5, 5, 5);
            Icon("plus", add, Cream, Middle, Vector2.zero, 38);
            row.Group = body.gameObject.AddComponent<CanvasGroup>();
            row.gameObject.SetActive(false);
            return row;
        }

        private static CourseRow PlayingRow(Transform store)
        {
            var body = Slab("Playing Row", store, Ink, 16);
            Pin(body, Middle, Vector2.zero, new Vector2(620, 92));
            Tall(body, 92);
            body.GetComponent<Image>().raycastTarget = true;
            Inset(Slab("Face", body, Plate, 12), 4, 4, 4, 4);
            var row = body.gameObject.AddComponent<CourseRow>();
            row.Group = body.gameObject.AddComponent<CanvasGroup>();
            var number = Slab("Number", body, Yellow, 10);
            Pin(number, Left, new Vector2(10, 0), new Vector2(54, 70));
            row.Place = Text("Place", number, "1", 32, Ink, _sign).Fit(18);
            var picture = Raw("Picture", body, "Rays", Color.white);
            Pin(picture.rectTransform, Left, new Vector2(72, 0), new Vector2(112, 72));
            row.Picture = picture;
            row.Label = TextAt("Name", body, "", 29, Cream, Left, new Vector2(198, 15), new Vector2(176, 40), _heavy, TextAlignmentOptions.Left).Fit(18);
            row.Stars = Stars(body, Left, new Vector2(196, -21), 26);
            row.StarOff = Deep;
            row.Try = Button("Try", body, "Try", Cream, Ink, Right, new Vector2(-124, 0), new Vector2(66, 60), 23, null, 0, 12);
            row.Sooner = Button("Sooner", body, "", Cyan, Ink, Right, new Vector2(-66, 0), new Vector2(54, 60), 23, "back", 0, 12);
            row.Sooner.transform.Find("Face/back").localRotation = Quaternion.Euler(0, 0, -90);
            row.Move = Button("Move", body, "", Red, Cream, Right, new Vector2(-8, 0), new Vector2(54, 60), 23, "cross", 0, 12);
            row.gameObject.SetActive(false);
            return row;
        }

        private static LobbySlot SlotRow(Transform store)
        {
            var body = Child("Slot", store);
            Pin(body, Middle, Vector2.zero, new Vector2(500, 126));
            var slot = body.gameObject.AddComponent<LobbySlot>();
            var empty = Slab("Empty", body, Deep, 18);
            Inset(Slab("Inside", empty, Ink.With(0.55f), 14), 4, 4, 4, 4);
            Icon("plus", empty, Muted.With(0.5f), Left, new Vector2(34, 0), 46);
            TextAt("Words", empty, "Open spot", 28, Muted, Left, new Vector2(112, 0), new Vector2(320, 50), _body, TextAlignmentOptions.Left);
            slot.Empty = empty.gameObject;

            var taken = Slab("Taken", body, Ink, 18);
            Inset(Slab("Face", taken, Plate, 14), 4, 10, 4, 4);
            slot.Taken = taken.gameObject;
            var shirt = Slab("Shirt", taken, Red, 14);
            Pin(shirt, Left, new Vector2(12, 3), new Vector2(92, 92));
            slot.Colour = shirt.GetComponent<Image>();
            Icon("friends", shirt, Ink.With(0.8f), Middle, Vector2.zero, 62);
            slot.Name = TextAt("Name", taken, "", 34, Cream, Left, new Vector2(122, 22), new Vector2(290, 46), _heavy, TextAlignmentOptions.Left).Fit(20);
            var crown = Icon("crown", taken, Yellow, TopRight, new Vector2(-20, -14), 46);
            slot.Host = crown.gameObject;
            var you = Tag("You", taken, "You", 22, Cyan, Ink, out _);
            Pin(you, Left, new Vector2(124, -22), new Vector2(86, 38));
            slot.You = you.gameObject;
            slot.Signal = Icon("signal", taken, Green, Left, new Vector2(124, -22), 32);
            slot.Ping = TextAt("Ping", taken, "", 23, Green, Left, new Vector2(164, -22), new Vector2(140, 36), _body, TextAlignmentOptions.Left);
            slot.gameObject.SetActive(false);
            return slot;
        }

        private static ScoreRow ScoreLine(Transform store)
        {
            var holder = Child("Score Line", store);
            Tall(holder, 52);
            var body = Slab("Slide", holder, Plate, 10, Lean);
            var row = holder.gameObject.AddComponent<ScoreRow>();
            row.Arrive = body.Comes(new Vector2(700, 0)).GetComponent<Arrive>();
            row.Back = body.GetComponent<Image>();
            var badge = Slab("Badge", body, Yellow, 9, Lean);
            Pin(badge, Left, new Vector2(6, 0), new Vector2(52, 42));
            row.Badge = badge.GetComponent<Image>();
            row.Place = Text("Place", badge, "", 25, Ink, _sign);
            row.Name = Text("Name", body, "", 27, Cream, _body, TextAlignmentOptions.Left).Fit(18);
            Inset(row.Name.rectTransform, 76, 0, 150, 0);
            row.Time = Text("Time", body, "", 27, Yellow, _heavy, TextAlignmentOptions.Right).Fit(18);
            Inset(row.Time.rectTransform, 300, 0, 22, 0);
            row.gameObject.SetActive(false);
            return row;
        }

        // ---------- Settings ----------

        /// <summary>Pages of rows on the left, with the scene in view on the right and a card there that explains whatever's selected.</summary>
        private static void SettingsPage(Menus menus, Transform root)
        {
            var screen = Fill("Settings", root);
            menus.SettingsScreen = screen.gameObject;
            Banner(screen, "SETTINGS", out var bar);
            float right = -60;
            Button Tab(string words, string icon, float wide)
            {
                var tab = Button(words + " Tab", bar, words, Plate, Cream, Right, new Vector2(right, 0), new Vector2(wide, 82), 32, icon);
                right -= wide + 18;
                return tab;
            }
            var controls = Tab("Controls", "pointer", 250);
            var sound = Tab("Sound", "sound", 210);
            var graphics = Tab("Graphics", "star", 252);
            var display = Tab("Screen", "screen", 222);
            menus.SettingsTabs = new[] { display, graphics, sound, controls };
            Pin(Keys("Tab Keys", bar, 40, Cream, "#Q", "#E"), Right, new Vector2(right - 6, 0), new Vector2(100, 44));

            var board = Board("Board", screen);
            board.anchorMin = Vector2.zero;
            board.anchorMax = TopLeft;
            board.pivot = Left;
            board.offsetMin = new Vector2(48, 152);
            board.offsetMax = new Vector2(48 + 850, -164);
            board.Comes(new Vector2(-900, 0), 0.03f);
            menus.SettingsList = List(Inset(Tray("Tray", board), 24, 26, 24, 26), 0, default, 8);

            var card = Board("About", screen);
            Pin(card, BottomRight, new Vector2(-60, 152), new Vector2(720, 236));
            card.Comes(new Vector2(800, 0), 0.06f);
            menus.AboutName = TextAt("Name", card, "", 36, Yellow, TopLeft, new Vector2(40, -20), new Vector2(330, 50), _heavy, TextAlignmentOptions.Left).Fit(24);
            menus.AboutCost = TextAt("Cost", card, "", 26, Cyan, TopRight, new Vector2(-40, -22), new Vector2(320, 46), _body, TextAlignmentOptions.Right);
            menus.AboutWords = Text("Words", card, "", 27, Cream, _body, TextAlignmentOptions.TopLeft).Fit(20);
            menus.AboutWords.textWrappingMode = TextWrappingModes.Normal;
            Inset(menus.AboutWords.rectTransform, 40, 24, 40, 78);

            menus.SettingIcons = new[] { "screen", "clock", "sliders", "flash", "signal", "star", "shade", "corner", "flag", "sound", "pointer", "shake", "box", "copy", "dice", "play" }.Select(n => Picture("Icons/" + n).texture).ToArray();
            var foot = Foot(screen);
            menus.SettingsBack = Button("Back", foot, "Back", Cream, Ink, Left, new Vector2(60, 0), new Vector2(220, 86), 36, "back");
            menus.SettingsReset = Button("Reset", foot, "Reset page", Cyan, Ink, Left, new Vector2(306, 0), new Vector2(240, 86), 32);
            menus.SettingsApply = Button("Apply", foot, "Apply", Green, Ink, Left, new Vector2(572, 0), new Vector2(300, 94), 40, "tick");
            menus.SettingsSuggest = Button("Suggest", foot, "Suggest", Cream, Ink, Left, new Vector2(572, 0), new Vector2(260, 86), 32, "gear");
            Help(foot, 40);

            var ask = Fill("Keep Screen", root);
            menus.KeepScreen = ask.gameObject;
            var sign = Board("Board", ask);
            Pin(sign, Middle, Vector2.zero, new Vector2(900, 400));
            sign.Comes(new Vector2(0, -500));
            TextAt("Title", sign, "KEEP THESE SETTINGS?", 50, Yellow, Top, new Vector2(0, -48), new Vector2(820, 70), _sign).Fit(30);
            menus.KeepWords = TextAt("Words", sign, "", 34, Cream, Top, new Vector2(0, -138), new Vector2(820, 60), _body);
            menus.PutBack = Button("Put Back", sign, "Put back", Cream, Ink, Bottom, new Vector2(-200, 48), new Vector2(340, 100), 40, "back");
            menus.Keep = Button("Keep", sign, "Keep", Green, Ink, Bottom, new Vector2(200, 48), new Vector2(340, 100), 40, "tick");
            Go(menus.PutBack, menus.Keep);

            var idea = Fill("Suggest Screen", root);
            menus.SuggestScreen = idea.gameObject;
            var plan = Board("Board", idea);
            Pin(plan, Middle, Vector2.zero, new Vector2(900, 700));
            plan.Comes(new Vector2(0, -500));
            menus.SuggestTitle = TextAt("Title", plan, "", 50, Yellow, Top, new Vector2(0, -48), new Vector2(820, 70), _sign).Fit(30);
            menus.SuggestWords = TextAt("Words", plan, "", 30, Cream, Top, new Vector2(0, -130), new Vector2(760, 400), _body).Fit(20);
            menus.LeaveSuggested = Button("Leave", plan, "Leave it", Cream, Ink, Bottom, new Vector2(-200, 48), new Vector2(340, 100), 40, "back");
            menus.UseSuggested = Button("Use", plan, "Use it", Green, Ink, Bottom, new Vector2(200, 48), new Vector2(340, 100), 40, "tick");
            Go(menus.LeaveSuggested, menus.UseSuggested);
        }

        /// <summary>Two buttons side by side.</summary>
        private static void Go(Button left, Button right)
        {
            left.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnRight = right };
            right.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnLeft = left };
        }

        /// <summary>A row for Settings: the usual kind, with a stepper as well for choosing one of a few.</summary>
        private static SettingRow SettingLine(Transform store)
        {
            var row = Row("Setting Row", store);
            row.Shade = row.gameObject.AddComponent<CanvasGroup>();
            row.Label.rectTransform.sizeDelta = new Vector2(224, 60);
            var box = Slab("Stepper", row.transform, Ink, 14);
            Pin(box, Right, new Vector2(-14, 0), new Vector2(392, 58));
            box.GetComponent<Image>().raycastTarget = true;
            Inset(Slab("Middle", box, Deep, 11), 4, 4, 4, 4);
            foreach (bool next in new[] { false, true })
            {
                var arrow = Slab(next ? "Next" : "Previous", box, Cream, 10);
                Pin(arrow, next ? Right : Left, new Vector2(next ? -6 : 6, 0), new Vector2(50, 46));
                Icon(next ? "forward" : "back", arrow, Ink, Middle, Vector2.zero, 30);
            }
            row.Choice = Text("Choice", box, "", 28, Cream, _heavy).Fit(18);
            Inset(row.Choice.rectTransform, 62, 0, 62, 0);
            row.Stepper = box.gameObject.AddComponent<Stepper>();
            row.Stepper.transition = UnityEngine.UI.Selectable.Transition.None;
            row.Stepper.targetGraphic = box.GetComponent<Image>();
            Feel(box, null, row.Slider.GetComponent<MenuButton>().Frame, 1, "");
            return row;
        }

        // ---------- Match Setup ----------

        private static void Setup(Menus menus, Transform root)
        {
            var setup = Fill("Match Setup", root);
            menus.Setup = setup.gameObject;
            Banner(setup, "MATCH SETUP", out var bar);
            menus.RulesTab = Button("Rules Tab", bar, "Rules", Plate, Cream, Right, new Vector2(-60, 0), new Vector2(230, 82), 34, "sliders");
            menus.CoursesTab = Button("Courses Tab", bar, "Courses", Yellow, Ink, Right, new Vector2(-310, 0), new Vector2(260, 82), 34, "flag");

            var body = Body(setup);
            Courses(menus, body);
            Rules(menus, body);

            var foot = Foot(setup);
            menus.Leave = Button("Leave", foot, "Back", Cream, Ink, Left, new Vector2(60, 0), new Vector2(220, 86), 36, "back");
            menus.Summary = Text("Summary", foot, "", 30, Cream, _body);
            Inset(menus.Summary.rectTransform, 320, 0, 470, 0);
            menus.Begin = Button("Begin", foot, "Start match", Green, Ink, Right, new Vector2(-60, 0), new Vector2(380, 94), 42, "play");
        }

        /// <summary>A board filling part of a page, with a heading.</summary>
        private static RectTransform Column(string name, Transform page, float from, float wide, string heading, out TextMeshProUGUI title)
        {
            var board = Board(name, page, true);
            board.anchorMin = Vector2.zero;
            board.anchorMax = TopLeft;
            board.pivot = Left;
            board.offsetMin = new Vector2(from, 0);
            board.offsetMax = new Vector2(from + wide, 0);
            title = TextAt("Heading", board, heading, 38, Cream, TopLeft, new Vector2(46, -16), new Vector2(480, 60), _heavy, TextAlignmentOptions.Left);
            board.Comes(new Vector2(from > 0 ? 500 : -500, 0), 0.03f);
            return board;
        }

        private static void Courses(Menus menus, Transform body)
        {
            var page = Fill("Courses", body);
            menus.CoursesPage = page.gameObject;
            var all = Column("All Courses", page, 0, 1085, "Course yard", out _);
            menus.AddAll = Button("Add All", all, "Add all", Cyan, Ink, TopRight, new Vector2(-46, -14), new Vector2(160, 62), 26);
            TextAt("Tip", all, "Press a course to add it, or drag it across", 25, Muted, TopRight, new Vector2(-230, -22), new Vector2(560, 50), _body, TextAlignmentOptions.Right);
            menus.Waiting = List(Inset(Tray("Tray", all), 24, 26, 24, 88), 3, new Vector2(321, 262), 8);

            var playing = Column("Running Order", page, 1112, 688, "", out var title);
            menus.PlayingTitle = title;
            title.rectTransform.sizeDelta = new Vector2(330, 60);
            menus.RandomOrder = Button("Random Order", playing, "Shuffle", Plate, Cream, TopRight, new Vector2(-112, -14), new Vector2(178, 62), 25, "dice");
            menus.RemoveAll = Button("Remove All", playing, "", Red, Cream, TopRight, new Vector2(-34, -14), new Vector2(66, 62), 25, "cross", 0);
            var tray = Inset(Tray("Tray", playing), 24, 26, 24, 88);
            menus.Playing = List(tray, 0, default, 8);
            var empty = Text("Empty", tray, "Nothing here yet.\nAdd a course to race on.", 28, Muted, _body);
            menus.PlayingEmpty = empty.gameObject;

            menus.Gap = Slab("Gap", page, Yellow.With(0.5f), 16);
            Tall(menus.Gap, 92);
            menus.Gap.gameObject.SetActive(false);
        }

        private static void Rules(Menus menus, Transform body)
        {
            var page = Fill("Rules", body);
            menus.RulesPage = page.gameObject;
            var rules = Column("Rules Board", page, 0, 885, "House rules", out _);
            menus.Reset = Button("Reset", rules, "Reset to usual", Cyan, Ink, TopRight, new Vector2(-46, -14), new Vector2(250, 62), 26);
            menus.RuleList = List(Inset(Tray("Tray", rules), 24, 26, 24, 88), 0, default, 8);

            var items = Column("Pick-ups Board", page, 915, 885, "Pick-ups", out _);
            menus.LastPlace = Button("Last Place", items, "In last place", Plate, Cream, TopRight, new Vector2(-46, -14), new Vector2(230, 62), 26);
            menus.FirstPlace = Button("First Place", items, "In first place", Yellow, Ink, TopRight, new Vector2(-288, -14), new Vector2(230, 62), 26);
            menus.ItemList = List(Inset(Tray("Tray", items), 24, 26, 24, 88), 0, default, 8);
            page.gameObject.SetActive(false);
        }

        // ---------- Friends ----------

        private static void FriendsPage(Menus menus, Transform root)
        {
            var screen = Fill("Race Friends", root);
            menus.FriendsScreen = screen.gameObject;
            Banner(screen, "PLAY ONLINE", out _);
            var body = Body(screen, 1500);

            var name = Board("Name Board", body);
            Pin(name, Top, new Vector2(0, -10), new Vector2(1500, 150));
            name.Comes(new Vector2(0, 400), 0.02f);
            Icon("friends", name, Yellow, Left, new Vector2(56, 0), 78);
            TextAt("Heading", name, "Your name", 42, Cream, Left, new Vector2(166, 0), new Vector2(330, 60), _heavy, TextAlignmentOptions.Left);
            menus.NameBox = Box("Name", name, "What should friends call you?", Right, new Vector2(-60, 0), new Vector2(900, 88), 40, _body, TextAlignmentOptions.Left);

            var host = Board("Host Board", body);
            Pin(host, Bottom, new Vector2(-385, 90), new Vector2(730, 430));
            host.Comes(new Vector2(-900, 0), 0.06f);
            TextAt("Heading", host, "Start a room", 46, Yellow, Top, new Vector2(0, -36), new Vector2(660, 70), _heavy);
            TextAt("Words", host, "You choose the courses and the rules.\nFriends join with a code.", 29, Cream, Top, new Vector2(0, -122), new Vector2(660, 100), _body);
            menus.HostRoom = Button("Host Room", host, "Host a room", Orange, Cream, Bottom, new Vector2(0, 50), new Vector2(480, 116), 46, "crown");

            var join = Board("Join Board", body);
            Pin(join, Bottom, new Vector2(385, 90), new Vector2(730, 430));
            join.Comes(new Vector2(900, 0), 0.06f);
            TextAt("Heading", join, "Join a friend", 46, Yellow, Top, new Vector2(0, -36), new Vector2(660, 70), _heavy);
            menus.CodeBox = Box("Code", join, "CODE", Top, new Vector2(0, -122), new Vector2(520, 116), 72, _sign, TextAlignmentOptions.Center);
            menus.CodeBox.textComponent.characterSpacing = 14;
            menus.JoinRoom = Button("Join Room", join, "Join", Cyan, Ink, Bottom, new Vector2(0, 50), new Vector2(480, 116), 46, "forward");

            var trouble = Child("Trouble", body);
            Pin(trouble, Bottom, Vector2.zero, new Vector2(1200, 70));
            Slab("Edge", trouble, Red, 16, Lean);
            Icon("warning", trouble, Cream, Left, new Vector2(26, 0), 50);
            menus.TroubleText = Text("Words", trouble, "", 29, Cream, _body).Fit(20);
            Inset(menus.TroubleText.rectTransform, 90, 0, 30, 0);
            menus.Trouble = trouble.gameObject;
            trouble.Comes(new Vector2(0, -60));

            var working = Child("Working", body);
            Pin(working, Bottom, Vector2.zero, new Vector2(620, 74));
            Slab("Edge", working, Ink, 16, Lean);
            var gear = Icon("gear", working, Yellow, Left, new Vector2(56, 0), 52);
            gear.rectTransform.pivot = Middle;
            gear.gameObject.AddComponent<Drift>().Spin = -160;
            menus.WorkingText = Text("Words", working, "", 32, Cream, _heavy);
            menus.Working = working.gameObject;

            var foot = Foot(screen);
            menus.FriendsBack = Button("Back", foot, "Back", Cream, Ink, Left, new Vector2(60, 0), new Vector2(240, 86), 36, "back");
            Help(foot, 40);
        }

        private static void Room(Menus menus, Transform root)
        {
            var screen = Fill("Room", root);
            menus.LobbyScreen = screen.gameObject;
            Banner(screen, "THE CREW", out _);
            var body = Body(screen);

            var sign = Board("Code Board", body);
            sign.anchorMin = Vector2.zero;
            sign.anchorMax = TopLeft;
            sign.pivot = Left;
            sign.offsetMin = Vector2.zero;
            sign.offsetMax = new Vector2(660, 0);
            sign.Comes(new Vector2(-800, 0), 0.03f);
            TextAt("Heading", sign, "Room code", 42, Cream, Top, new Vector2(0, -34), new Vector2(600, 60), _heavy);
            var plate = Slab("Code Plate", sign, Ink, 24);
            Pin(plate, Top, new Vector2(0, -110), new Vector2(580, 190));
            var paper = Inset(Slab("Face", plate, Yellow, 18), 7, 14, 7, 7);
            menus.Code = Text("Code", paper, "", 118, Ink, _sign).Fit(60);
            menus.Code.characterSpacing = 6;
            Inset(menus.Code.rectTransform, 20, 0, 20, 0);
            menus.CopyCode = Button("Copy Code", sign, "Copy code", Cyan, Ink, Top, new Vector2(0, -326), new Vector2(400, 96), 38, "copy");
            menus.RoomNote = TextAt("Note", sign, "", 29, Muted, Top, new Vector2(0, -436), new Vector2(600, 50), _body);
            menus.ChangeSetup = Button("Change Setup", sign, "Change the game", Plate, Cream, Bottom, new Vector2(0, 98), new Vector2(500, 96), 36, "sliders");
            menus.RoomSetup = TextAt("Setup", sign, "", 27, Cream, Bottom, new Vector2(0, 36), new Vector2(600, 46), _body).Fit(18);

            var crew = Column("Crew Board", body, 690, 1110, "Runners", out _);
            var slots = Child("Slots", crew);
            Inset(slots, 36, 34, 36, 96);
            var grid = slots.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.cellSize = new Vector2(510, 142);
            grid.spacing = new Vector2(16, 12);
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            menus.SlotList = slots;

            var foot = Foot(screen);
            menus.LeaveRoom = Button("Leave Room", foot, "Leave", Cream, Ink, Left, new Vector2(60, 0), new Vector2(240, 86), 36, "leave");
            menus.RoomWardrobe = Button("Wardrobe", foot, "Your runner", Green, Ink, Left, new Vector2(326, 0), new Vector2(340, 86), 36, "shirt");
            menus.Ready = Button("Start Race", foot, "Start", Green, Ink, Right, new Vector2(-60, 0), new Vector2(380, 94), 42, "play");
            menus.HostWait = TextAt("Waiting", foot, "Waiting for the host to start", 34, Yellow, Right, new Vector2(-60, 0), new Vector2(700, 80), _heavy, TextAlignmentOptions.Right);
        }

        // ---------- Pause and finish ----------

        private static void Pause(Menus menus, Transform root)
        {
            var pause = Fill("Pause", root);
            menus.Pause = pause.gameObject;
            var side = Child("Side", pause);
            side.anchorMin = Vector2.zero;
            side.anchorMax = TopLeft;
            side.pivot = Left;
            side.sizeDelta = new Vector2(860, 140);
            side.anchoredPosition = new Vector2(-150, 0);
            side.Comes(new Vector2(-900, 0));
            var panel = Fill("Panel", side).gameObject.AddComponent<Image>();
            panel.color = Ink.With(0.95f);
            panel.gameObject.AddComponent<Slant>().Lean = 0.09f;
            var tape = Child("Tape", side);
            tape.anchorMin = BottomRight;
            tape.anchorMax = Vector2.one;
            tape.pivot = Middle;
            tape.sizeDelta = new Vector2(26, 0);
            tape.anchoredPosition = Vector2.zero;
            // Leans about its own middle, the same as the panel does.
            tape.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan(0.09f) * Mathf.Rad2Deg);
            tape.sizeDelta = new Vector2(26, 40);
            var stripes = Tiled("Stripes", tape, "Tape", 42, 1);
            Inset((RectTransform)stripes.transform, 0, 0, 0, 0);

            var column = Child("Column", side);
            Inset(column, 240, 70, 0, 70);
            var title = Lettering("Paused", column, "PAUSED", 104, Yellow, Colour("#c96a00"));
            Pin(title, TopLeft, new Vector2(0, -44), new Vector2(620, 130));
            Pin(Tag("Place", column, "", 28, Orange, Cream, out var place), TopLeft, new Vector2(6, -200), new Vector2(300, 52));
            menus.PausePlace = place;
            menus.PauseTitle = TextAt("Course", column, "", 48, Cream, TopLeft, new Vector2(6, -262), new Vector2(560, 64), _heavy, TextAlignmentOptions.Left).Fit(26);

            Button Item(string name, string words, string icon, Color colour, Color ink, float down, Vector2 size, float delay)
            {
                var button = Button(name, column, words, colour, ink, TopLeft, new Vector2(0, -down), size, 40, icon);
                var rect = (RectTransform)button.transform;
                rect.pivot = Left;
                rect.anchoredPosition += Vector2.down * size.y / 2;
                button.Comes(new Vector2(-700, 0), delay);
                return button;
            }
            menus.CarryOn = Item("Carry On", "Carry on", "play", Yellow, Ink, 362, new Vector2(500, 112), 0.04f);
            menus.PauseAgain = Item("Again", "Start again", "flag", Cyan, Ink, 490, new Vector2(450, 96), 0.08f);
            menus.PauseSettings = Item("Settings", "Settings", "gear", Cream, Ink, 602, new Vector2(400, 96), 0.12f);
            menus.End = Item("End", "End match", "leave", Red, Cream, 714, new Vector2(400, 96), 0.16f);

            var rules = Board("Rules", pause);
            Pin(rules, BottomRight, new Vector2(-50, 116), new Vector2(480, 420));
            rules.Comes(new Vector2(600, 0), 0.06f);
            TextAt("Heading", rules, "House rules", 36, Yellow, Top, new Vector2(0, -22), new Vector2(420, 56), _heavy);
            menus.PauseRules = Text("Words", rules, "", 28, Cream, _body).Fit(18);
            Inset(menus.PauseRules.rectTransform, 30, 26, 30, 84);
            menus.PauseRulesPanel = rules.gameObject;
            var owned = Board("Upgrades", pause);
            Pin(owned, TopRight, new Vector2(-50, -50), new Vector2(520, 208));
            owned.Comes(new Vector2(620, 0), 0.03f);
            TextAt("Heading", owned, "Your upgrades", 36, Yellow, Top, new Vector2(0, -20), new Vector2(460, 56), _heavy);
            menus.PauseOwned = Strip(owned, 5);
            Inset((RectTransform)menus.PauseOwned.transform, 26, 16, 20, 88);
            menus.PauseOwnedPanel = owned.gameObject;
            Help(pause, 30, true);
        }

        // ---------- Upgrades ----------

        /// <summary>Pictures of the upgrades someone has, this many in a row.</summary>
        private static UpgradeStrip Strip(Transform parent, int columns)
        {
            var rows = Fill("Owned", parent);
            var grid = rows.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.cellSize = Vector2.one * 80;
            grid.spacing = new Vector2(14, 12);
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            var strip = rows.gameObject.AddComponent<UpgradeStrip>();
            var one = strip.Store = Child("One", rows);
            Slab("Edge", one, Ink, 17);
            var face = Inset(Slab("Face", one, Cream, 13), 4, 4, 4, 4);
            Fill("Icon", face, 5).gameObject.AddComponent<RawImage>().raycastTarget = false;
            var many = Child("Count", one);
            Pin(many, BottomRight, new Vector2(10, -8), new Vector2(50, 36));
            Slab("Edge", many, Ink, 12);
            Inset(Slab("Face", many, Orange, 9), 3, 3, 3, 3);
            Text("Number", many, "", 24, Cream, _heavy);
            one.gameObject.SetActive(false);
            return strip;
        }

        private static void Draft(Menus menus, Transform root)
        {
            var draft = Fill("Pick an Upgrade", root);
            menus.DraftScreen = draft.gameObject;
            menus.RarityColours = new[] { Muted, Green, Cyan, Orange };
            TextAt("Title", draft, "Pick an upgrade", 92, Yellow, Top, new Vector2(0, -34), new Vector2(1500, 120), _sign, TextAlignmentOptions.Center, true).Comes(Vector2.zero, 0, 1.8f, -5);
            menus.DraftOdds = TextAt("Odds", draft, "", 32, Cream, Top, new Vector2(0, -156), new Vector2(1500, 48), _heavy, TextAlignmentOptions.Center, true).Fit(20);
            menus.Cards = new UpgradeCard[3];
            for (int i = 0; i < 3; i++) menus.Cards[i] = Card(draft, i);
            var others = Pin(Child("Friends", draft), Bottom, new Vector2(0, 172), new Vector2(1800, 60));
            var line = others.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            line.spacing = 14;
            line.childAlignment = TextAnchor.MiddleCenter;
            line.childControlWidth = line.childControlHeight = line.childForceExpandWidth = line.childForceExpandHeight = false;
            menus.Chip = FriendChip(others);
            menus.DraftNote = TextAt("Note", draft, "", 40, Yellow, BottomRight, new Vector2(-60, 84), new Vector2(620, 60), _heavy, TextAlignmentOptions.Right, true).Fit(24);
            menus.DraftOwned = Strip(draft, 9);
            Pin((RectTransform)menus.DraftOwned.transform, BottomLeft, new Vector2(60, 50), new Vector2(860, 80));
            menus.DraftOwned.GetComponent<UnityEngine.UI.GridLayoutGroup>().startCorner = UnityEngine.UI.GridLayoutGroup.Corner.LowerLeft; // a second row goes above
            menus.DraftOwned.GetComponent<UnityEngine.UI.GridLayoutGroup>().childAlignment = TextAnchor.LowerLeft;
            menus.DraftNext = Button("Next", draft, "Next course", Green, Ink, BottomRight, new Vector2(-60, 50), new Vector2(430, 112), 44, "forward");
            menus.DraftNext.Comes(new Vector2(0, -240));
        }

        private static PickChip FriendChip(Transform parent)
        {
            var root = Child("Friend", parent);
            root.sizeDelta = new Vector2(238, 60);
            Slab("Edge", root, Ink, 16);
            Inset(Slab("Face", root, Plate, 12), 4, 4, 4, 4);
            var chip = root.gameObject.AddComponent<PickChip>();
            var badge = Slab("Badge", root, Cream, 6);
            Pin(badge, Left, new Vector2(12, 0), new Vector2(14, 36));
            chip.Badge = badge.GetComponent<Image>();
            chip.Name = Text("Name", root, "", 25, Cream, _body, TextAlignmentOptions.Left).Fit(15);
            Inset(chip.Name.rectTransform, 36, 0, 66, 0);
            chip.Dots = TextAt("Dots", root, "", 34, Yellow, Right, new Vector2(-8, 6), new Vector2(50, 50), _heavy);
            var window = Slab("Window", root, Cream, 10);
            Pin(window, Right, new Vector2(-7, 0), Vector2.one * 46);
            chip.Icon = Fill("Icon", window, 2).gameObject.AddComponent<RawImage>();
            chip.Icon.raycastTarget = false;
            chip.Window = window.gameObject;
            root.gameObject.SetActive(false);
            return chip;
        }

        /// <summary>A signboard with the upgrade's picture in a window, in the colour of how rare it is.</summary>
        private static UpgradeCard Card(Transform draft, int index)
        {
            const float wide = 440, tall = 570;
            var holder = Child($"Card {index + 1}", draft);
            Pin(holder, Middle, new Vector2((index - 1) * (wide + 56), 6), new Vector2(wide, tall));
            holder.Comes(new Vector2(0, -900), 0.05f + index * 0.07f, 1, (1 - index) * 7);
            var root = Slab("Edge", holder, Ink, 30);
            root.GetComponent<Image>().raycastTarget = true;
            var card = holder.gameObject.AddComponent<UpgradeCard>();
            var side = Inset(Slab("Side", root, Muted, 25), 6, 6, 6, 6);
            Inset(Slab("Shade", side, Ink.With(0.4f), 25), 0, 0, 0, 0);
            var face = Inset(Slab("Face", root, Plate, 25), 6, 18, 6, 6);
            Inset((RectTransform)Tiled("Grip", face, "Weave", 46, 0.045f).transform, 8, 8, 8, 8);
            var window = Slab("Window", face, Muted, 20);
            Pin(window, Top, new Vector2(0, -16), new Vector2(wide - 44, 296));
            Inset(Slab("Paper", window, Cream, 14), 8, 8, 8, 8);
            var rays = Raw("Rays", window, "Rays", Muted);
            Pin(rays.rectTransform, Middle, Vector2.zero, Vector2.one * 276);
            var icon = Child("Icon", window).gameObject.AddComponent<RawImage>();
            Pin(icon.rectTransform, Middle, Vector2.zero, Vector2.one * 258);
            icon.raycastTarget = false;
            card.Icon = icon;
            var rarity = Tag("Rarity", face, "", 26, Muted, Ink, out var kind);
            Pin(rarity, Top, new Vector2(0, -288), new Vector2(230, 50));
            card.Rarity = kind;
            card.Name = TextAt("Name", face, "", 42, Yellow, Top, new Vector2(0, -344), new Vector2(wide - 50, 60), _heavy).Fit(26);
            card.Words = TextAt("Words", face, "", 29, Cream, Top, new Vector2(0, -404), new Vector2(wide - 64, 82), _body, TextAlignmentOptions.Top).Fit(22);
            card.Words.textWrappingMode = TextWrappingModes.Normal;
            var key = KeyCap(face, (index + 1).ToString(), 48);
            Pin(key, BottomLeft, new Vector2(18, 16), Vector2.one * 48);
            var have = Tag("Have", face, "", 24, Cream, Ink, out var many);
            Pin(have, BottomRight, new Vector2(-18, 16), new Vector2(190, 46));
            card.Have = many;
            card.HaveTag = have.gameObject;
            var stamp = Tag("Stamp", face, "Picked!", 52, Green, Ink, out _);
            Pin(stamp, Top, new Vector2(0, -118), new Vector2(330, 92));
            stamp.localRotation = Quaternion.Euler(0, 0, 9);
            stamp.Comes(Vector2.zero, 0, 2.6f, -24);
            stamp.gameObject.SetActive(false);
            card.Stamp = stamp.gameObject;
            card.Cover = Slab("Cover", root, Ink.With(0.72f), 30).gameObject; // over the ones that weren't picked
            card.Cover.SetActive(false);
            card.Tinted = new[] { side.GetComponent<Image>(), window.GetComponent<Image>(), rarity.GetChild(0).GetComponent<Image>() };

            card.Button = root.gameObject.AddComponent<Button>();
            card.Button.targetGraphic = face.GetComponent<Image>();
            card.Button.transition = UnityEngine.UI.Selectable.Transition.None;
            Feel(root, face, Frame(root, 40, 0), 1.05f);
            return card;
        }

        private static void Finish(Menus menus, Transform root)
        {
            var finish = Fill("Finish", root);
            menus.Finish = finish.gameObject;
            var rays = Raw("Rays", finish, "Rays", Colour("#fff1a8").With(0.5f));
            Pin(rays.rectTransform, Top, new Vector2(0, 760), new Vector2(800, 800));
            rays.rectTransform.pivot = Middle;
            rays.rectTransform.anchoredPosition = new Vector2(0, -190);
            rays.gameObject.AddComponent<Drift>().Spin = 7;

            menus.Result = TextAt("Result", finish, "", 118, Yellow, Top, new Vector2(0, -40), new Vector2(1500, 150), _sign, TextAlignmentOptions.Center, true).Fit(60);
            menus.Result.Comes(Vector2.zero, 0, 2.2f, -8);
            var time = Child("Time", finish);
            Pin(time, Top, new Vector2(0, -204), new Vector2(430, 112));
            Slab("Edge", time, Ink, 22, Lean);
            Inset(Slab("Face", time, Plate, 17, Lean), 6, 6, 6, 6);
            Icon("clock", time, Yellow, Left, new Vector2(34, 0), 62);
            menus.ResultTime = Text("Words", time, "", 66, Cream, _sign, TextAlignmentOptions.Right).Fit(36);
            Inset(menus.ResultTime.rectTransform, 110, 0, 40, 0);
            time.Comes(new Vector2(0, 0), 0.08f, 0.3f);
            menus.Best = TextAt("Best", finish, "", 32, Cream, Top, new Vector2(0, -326), new Vector2(700, 50), _heavy, TextAlignmentOptions.Center, true);
            var badge = Tag("New Best", finish, "New best!", 36, Green, Ink, out _);
            Pin(badge, Top, new Vector2(300, -186), new Vector2(230, 66));
            badge.localRotation = Quaternion.Euler(0, 0, -9);
            badge.Comes(Vector2.zero, 0, 2.4f, 20);
            menus.BestBadge = badge.gameObject;

            var card = Child("Card", finish);
            Pin(card, Left, new Vector2(56, -20), new Vector2(570, 700));
            card.Comes(new Vector2(-760, 0), 0.12f);
            menus.Card = card.gameObject;
            var board = Board("Board", card);
            Pin(board, TopLeft, Vector2.zero, new Vector2(570, 700));
            menus.CardBody = board;
            menus.CardTitle = TextAt("Heading", board, "Scorecard", 42, Cream, Top, new Vector2(0, -20), new Vector2(480, 64), _heavy);
            var tray = Inset(Tray("Tray", board), 22, 18, 22, 86);
            menus.ScoreList = List(tray, 0, default, 6);
            menus.RowColour = Plate;
            menus.RowNow = Colour("#4a53b5");
            menus.BadgeColour = Yellow;

            menus.Next = Button("Next", finish, "Next course", Green, Ink, BottomRight, new Vector2(-60, 60), new Vector2(430, 112), 44, "forward");
            menus.Again = Button("Again", finish, "Run it again", Yellow, Ink, BottomRight, new Vector2(-60, 60), new Vector2(430, 112), 44, "flag");
            menus.Back = Button("Back", finish, "Match setup", Cream, Ink, BottomRight, new Vector2(-520, 66), new Vector2(360, 96), 36, "back");
            foreach (var b in new[] { menus.Next, menus.Again, menus.Back }) b.Comes(new Vector2(0, -260), 0.2f);
        }
    }
}
