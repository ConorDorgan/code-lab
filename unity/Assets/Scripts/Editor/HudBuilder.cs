using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Image = UnityEngine.UI.Image;
using RawImage = UnityEngine.UI.RawImage;

namespace FootRace.Editor
{
    /// <summary>Lays out what's shown during a race. Hud.cs makes it work, MenuBuilder has the screens and UiKit the pieces.</summary>
    public static partial class HudBuilder
    {
        private const float Side = 40; // clear of the edges, which some televisions cut off

        public static Hud Build()
        {
            Fonts();
            var events = new GameObject("Event System");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            var root = new GameObject("HUD", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand; // never less room than this, whatever the screen's shape
            root.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var hud = root.AddComponent<Hud>();

            Race(hud, root.transform);
            Menus(root);
            Counter(root.transform);
            hud.Race.SetActive(false);
            ArenaHud(root.transform).gameObject.SetActive(false);
            Talkers(root.transform);
            return hud;
        }

        private static void Counter(Transform root)
        {
            var corner = Fill("Frame Counter", root);
            var counter = corner.gameObject.AddComponent<FrameCounter>();
            var plate = Slab("Plate", corner, Ink.With(0.8f), 10);
            Pin(plate, TopRight, new Vector2(-8, -4), new Vector2(104, 34));
            counter.Words = Text("Words", plate, "", 22, Cream, _body);
            counter.Plate = plate.gameObject;
            plate.gameObject.SetActive(false);
        }


        /// <summary>Who's talking. It's outside both HUDs, as they talk in courses and arenas alike.</summary>
        private static void Talkers(Transform root)
        {
            const float wide = 260, tall = 40;
            var all = Child("Talking", root);
            Pin(all, Left, new Vector2(Side, 60), new Vector2(wide, 10));
            var list = all.gameObject.AddComponent<VoiceList>();
            int most = FootRace.Message.MostPlayers;
            (list.Rows, list.Names, list.Marks, list.Yours) = (new CanvasGroup[most], new TMP_Text[most], new Image[most], Yellow);
            for (int i = 0; i < most; i++)
            {
                var row = Pin(Child("Talker " + (i + 1), all), TopLeft, Vector2.zero, new Vector2(wide, tall));
                list.Rows[i] = row.gameObject.AddComponent<CanvasGroup>();
                list.Rows[i].blocksRaycasts = list.Rows[i].interactable = false;
                Slab("Plate", row, Ink.With(0.85f), 12, Lean);
                list.Marks[i] = Icon("mic", row, Cream, Left, new Vector2(12, 0), 28);
                list.Names[i] = TextAt("Name", row, "", 24, Cream, Left, new Vector2(50, 0), new Vector2(wide - 62, tall), _heavy, TextAlignmentOptions.Left).Fit(14);
            }
            RectTransform Note(string name, params string[] parts)
            {
                var plate = Pin(Child(name, root), Bottom, new Vector2(0, 24), new Vector2(430, 62));
                Slab("Plate", plate, Ink.With(0.85f), 16, Lean);
                Pin(Keys("Words", plate, 42, Cream, parts), Middle, Vector2.zero, new Vector2(410, 46));
                plate.gameObject.SetActive(false);
                return plate;
            }
            list.Hint = Note("Talk Hint", "#B", "Hold to talk").gameObject;
            list.NoMic = Note("No Microphone", "@warning", "No microphone found").gameObject;
        }

        private static void Race(Hud hud, Transform root)
        {
            var race = Fill("Race", root);
            hud.Race = race.gameObject;
            Aiming(hud, race);
            var panels = Fill("Panels", race);
            hud.Panels = panels.gameObject.AddComponent<CanvasGroup>();

            Heading(hud, panels);
            Progress(hud, panels);
            Order(hud, panels);
            hud.Health = Vitals(panels);
            InHand(hud, panels);
            Abilities(hud, panels);
            Tips(hud, panels);
            Dangers(hud, panels);
            Messages(hud, panels);
        }

        private static void Heading(Hud hud, Transform race)
        {
            var name = Child("Course", race);
            Pin(name, TopLeft, new Vector2(Side + 6, -34), new Vector2(500, 60));
            var place = Pin(Tag("Place", name, "1/5", 32, Yellow, Ink, out var number), Left, Vector2.zero, new Vector2(104, 58));
            hud.Place = number;
            hud.Course = TextAt("Name", name, "", 38, Cream, Left, new Vector2(122, 0), new Vector2(415, 60), _heavy, TextAlignmentOptions.Left, true).Fit(26);
            place.SetAsLastSibling();

            var clock = Child("Clock", race);
            Pin(clock, TopRight, new Vector2(-Side, -28), new Vector2(270, 84));
            Slab("Edge", clock, Ink, 16, Lean);
            Inset(Slab("Plate", clock, Plate, 12, Lean), 5, 5, 5, 5);
            Icon("clock", clock, Yellow, Left, new Vector2(20, 0), 46);
            hud.Clock = Text("Time", clock, "0.0", 46, Cream, _sign, TextAlignmentOptions.Right);
            Inset(hud.Clock.rectTransform, 70, 0, 26, 0);
        }

        /// <summary>How far along everyone is, with a flag at each checkpoint.</summary>
        private static void Progress(Hud hud, Transform race)
        {
            var bar = Child("Progress", race);
            Pin(bar, Top, new Vector2(0, -50), new Vector2(720, 32));
            Slab("Edge", bar, Ink, 16);
            var track = Fill("Track", bar, 5);
            hud.Track = track;
            Slab("Groove", track, Plate, 8);
            hud.TrackDone = Slab("Done", track, Yellow, 8);
            hud.FlagWaiting = Muted;
            hud.FlagPassed = Green;

            var flag = Icon("flag", track, Muted, Left, Vector2.zero, 30);
            hud.Flag = flag.rectTransform;
            hud.Flag.pivot = new Vector2(0.2f, 0);
            hud.Flag.anchoredPosition = new Vector2(0, 4);
            Outline(flag);
            flag.gameObject.SetActive(false);
            var finish = Child("Finish", track);
            Pin(finish, Right, new Vector2(30, 0), new Vector2(46, 46));
            finish.pivot = Middle;
            Slab("Edge", finish, Ink, 14);
            Inset(Slab("Face", finish, Orange, 10), 4, 4, 4, 4);
            Icon("crown", finish, Cream, Middle, Vector2.zero, 28);

            hud.Racer = Mark("Racer", track, 38);
            Pin((RectTransform)hud.Racer.transform, Left, Vector2.zero, Vector2.one * 38).pivot = Middle;
            hud.Racer.gameObject.SetActive(false);
        }

        private static RacerMark Mark(string called, Transform parent, float size)
        {
            var rect = Child(called, parent);
            var mark = rect.gameObject.AddComponent<RacerMark>();
            mark.Group = rect.gameObject.AddComponent<CanvasGroup>();
            (mark.Yours, mark.Dark, mark.Light) = (Cream, Ink, Cream);
            var disc = Fill("Colour", rect).gameObject.AddComponent<Image>();
            disc.sprite = Picture("Disc");
            disc.raycastTarget = false;
            Outline(disc);
            mark.Disc = disc;
            mark.Letter = Text("Letter", rect, "", size * 0.62f, Ink, _heavy);
            mark.Arrow = Icon("play", rect, Red, Middle, new Vector2(1, 0), size * 0.58f).gameObject;
            return mark;
        }

        /// <summary>Everyone in order, with how far in front or behind they are. Only when there's someone to race.</summary>
        private static void Order(Hud hud, Transform race)
        {
            const float tall = 38, step = 42;
            var order = Child("Order", race);
            Pin(order, TopLeft, new Vector2(Side + 6, -108), new Vector2(350, step * FootRace.Message.MostPlayers));
            hud.Order = order.gameObject.AddComponent<CanvasGroup>();
            hud.Rows = new StandingRow[FootRace.Message.MostPlayers];
            for (int i = 0; i < hud.Rows.Length; i++)
            {
                var line = Child("Place " + (i + 1), order);
                Pin(line, TopLeft, new Vector2(0, -i * step), new Vector2(350, tall));
                var row = hud.Rows[i] = line.gameObject.AddComponent<StandingRow>();
                Slab("Edge", line, Ink, 11, Lean);
                row.Face = Inset(Slab("Face", line, Plate, 8, Lean), 4, 4, 4, 4).GetComponent<Image>();
                (row.Usual, row.Yours, row.Ink, row.InkYours, row.Ahead, row.Behind) = (Plate, Yellow, Cream, Ink, Yellow, Green);
                row.Place = TextAt("Place", line, (i + 1).ToString(), 25, Cream, Left, new Vector2(12, 0), new Vector2(26, tall), _heavy);
                row.Mark = Mark("Who", line, 28);
                Pin((RectTransform)row.Mark.transform, Left, new Vector2(44, 0), Vector2.one * 28);
                row.Name = TextAt("Name", line, "", 23, Cream, Left, new Vector2(82, 0), new Vector2(166, tall), _heavy, TextAlignmentOptions.Left).Fit(14);
                row.Name.overflowMode = TextOverflowModes.Ellipsis;
                row.Name.textWrappingMode = TextWrappingModes.NoWrap;
                row.Gap = TextAt("Gap", line, "", 23, Cream, Right, new Vector2(-16, 0), new Vector2(84, tall), _heavy, TextAlignmentOptions.Right).Fit(15);
                line.gameObject.SetActive(false);
            }
        }

        private static void Outline(Image image)
        {
            var edge = image.gameObject.AddComponent<UnityEngine.UI.Outline>();
            edge.effectColor = Ink;
            edge.effectDistance = Vector2.one * 3;
        }

        private static HealthMeter Vitals(Transform race)
        {
            var health = Child("Health", race);
            var meter = health.gameObject.AddComponent<HealthMeter>();
            Pin(health, BottomLeft, new Vector2(Side + 10, 36), new Vector2(470, 74));
            var bar = Slab("Edge", health, Ink, 14, Lean);
            Inset(bar, 46, 10, 0, 10);
            var track = Slab("Track", bar, Deep, 9, Lean);
            Inset(track, 6, 6, 6, 6);
            var room = Fill("Room", track);
            meter.Lost = Slab("Lost", room, Color.white, 9, Lean);
            meter.Bar = Slab("Left", room, Green, 9, Lean);
            meter.Colour = meter.Bar.GetComponent<Image>();
            meter.Colours = new Gradient
            {
                mode = GradientMode.Fixed,
                colorKeys = new[] { new GradientColorKey(Red, 0.3f), new GradientColorKey(Orange, 0.55f), new GradientColorKey(Green, 1) },
                alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) }
            };
            var shine = Slab("Shine", room, Color.white.With(0.2f), 6, Lean);
            shine.anchorMin = new Vector2(0, 0.55f);
            Inset2(shine, 4, 0, 4, 4);
            for (int i = 1; i < 4; i++) // a mark at each quarter
            {
                var notch = Child("Notch", room);
                notch.anchorMin = new Vector2(i / 4f, 0);
                notch.anchorMax = new Vector2(i / 4f, 1);
                notch.sizeDelta = new Vector2(4, 0);
                var look = notch.gameObject.AddComponent<Image>();
                look.color = Ink.With(0.55f);
                look.raycastTarget = false;
                notch.gameObject.AddComponent<Slant>().Lean = Lean;
            }
            meter.Number = Text("Number", bar, "100", 32, Cream, _heavy, TextAlignmentOptions.Right, true);
            Inset(meter.Number.rectTransform, 0, 0, 22, 0);

            var heart = Child("Heart", health);
            Pin(heart, Left, new Vector2(42, 0), Vector2.one * 92);
            heart.pivot = Middle;
            meter.Heart = heart;
            Icon("heart", heart, Ink, Middle, new Vector2(0, -3), 100);
            Icon("heart", heart, Red, Middle, Vector2.zero, 78);
            return meter;
        }

        private static void InHand(Hud hud, Transform race)
        {
            var item = Child("Item", race);
            Pin(item, BottomRight, new Vector2(-Side, 36), new Vector2(470, 150));
            hud.Item = item.gameObject;
            var plate = Slab("Edge", item, Ink, 18, Lean);
            Inset(plate, 0, 0, 74, 16);
            Inset(Slab("Plate", plate, Plate, 13, Lean), 5, 5, 5, 5);
            hud.ItemName = Text("Name", plate, "", 32, Yellow, _heavy, TextAlignmentOptions.Left).Fit(20);
            Inset(hud.ItemName.rectTransform, 34, 66, 84, 8);
            var keys = Keys("Keys", plate, 38, Cream, "@mouse_left", "Shoot", "@mouse_right", "Aim");
            Inset(keys, 24, 14, 80, 74);
            keys.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            hud.UseWord = keys.GetChild(1).GetComponent<TMP_Text>();
            // Aiming is one thing to show or hide, so it gets its own holder.
            var aim = Child("Aiming", keys);
            var layout = aim.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 7;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleLeft;
            var second = keys.GetChild(2);
            hud.AimWord = keys.GetChild(3).GetComponent<TMP_Text>();
            second.SetParent(aim, false);
            hud.AimWord.transform.SetParent(aim, false);
            hud.AimHint = aim.gameObject;

            var crate = Child("Crate", item);
            Pin(crate, Right, new Vector2(-78, 6), Vector2.one * 156);
            crate.pivot = Middle;
            crate.localRotation = Quaternion.Euler(0, 0, 5);
            hud.ItemCrate = crate;
            Slab("Edge", crate, Ink, 26);
            Inset(Slab("Side", crate, Darker(Yellow, 0.6f), 20), 6, 6, 6, 6);
            var front = Inset(Slab("Face", crate, Yellow, 20), 6, 16, 6, 6);
            Inset(Slab("Paper", front, Cream, 14), 10, 10, 10, 10);
            var icon = Fill("Icon", front, 6).gameObject.AddComponent<RawImage>();
            icon.raycastTarget = false;
            hud.ItemIcon = icon;
            var uses = Child("Uses", crate);
            Pin(uses, TopRight, new Vector2(16, 14), new Vector2(68, 60));
            Slab("Edge", uses, Ink, 18);
            Inset(Slab("Face", uses, Orange, 13), 5, 5, 5, 5);
            hud.Uses = Text("Number", uses, "8", 32, Cream, _sign);
            hud.UsesBadge = uses.gameObject;

            var pocket = Child("Pocket", item);
            Pin(pocket, TopLeft, new Vector2(30, 100), new Vector2(400, 78));
            hud.PocketHint = pocket.gameObject;
            Pin(KeyCap(pocket, "Q", 44), Left, Vector2.zero, Vector2.one * 44);
            hud.Pockets = new RawImage[4];
            for (int i = 0; i < hud.Pockets.Length; i++)
            {
                var spare = Child("Spare", pocket);
                Pin(spare, Left, new Vector2(58 + i * 84, 0), Vector2.one * 74);
                Slab("Edge", spare, Ink, 16);
                Inset(Slab("Face", spare, Cream, 12), 4, 4, 4, 4);
                var look = Fill("Icon", spare, 6).gameObject.AddComponent<RawImage>();
                look.raycastTarget = false;
                hud.Pockets[i] = look;
            }
        }

        /// <summary>Above the health: the lasso everyone has, and next to it the grappling hook for whoever has one.</summary>
        private static void Abilities(Hud hud, Transform race)
        {
            hud.Lasso = Ability("Lasso", race, 0, "items/lasso", "T", out hud.LassoWait, out hud.LassoText);
            hud.Hook = Ability("Hook", race, 164, "upgrades/grappling_hook", "G", out hud.HookWait, out hud.HookText);
            hud.Hook.gameObject.SetActive(false);
        }

        private static CanvasGroup Ability(string name, Transform race, float along, string picture, string key, out RectTransform wait, out TMP_Text seconds)
        {
            var whole = Child(name, race);
            Pin(whole, BottomLeft, new Vector2(Side + 16 + along, 128), new Vector2(150, 96));
            var tile = Child("Tile", whole);
            Pin(tile, Left, Vector2.zero, Vector2.one * 92);
            Slab("Edge", tile, Ink, 18);
            var face = Inset(Slab("Face", tile, Cream, 13), 5, 5, 5, 5);
            var look = Fill("Icon", face, 4).gameObject.AddComponent<RawImage>();
            look.texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/icons/{picture}.png");
            look.raycastTarget = false;
            wait = Slab("Wait", face, Ink.With(0.72f), 10);
            seconds = Text("Seconds", tile, "", 40, Cream, _sign, TextAlignmentOptions.Center, true);
            Pin(KeyCap(whole, key, 44), Right, new Vector2(0, 0), Vector2.one * 44);
            return whole.gameObject.AddComponent<CanvasGroup>();
        }

        private static CanvasGroup Tip(string name, Transform race, float up, float wide, params string[] parts)
        {
            var tip = Child(name, race);
            Pin(tip, Bottom, new Vector2(0, up), new Vector2(wide, 74));
            Slab("Edge", tip, Ink.With(0.88f), 20, Lean);
            Stretch(Keys("Keys", tip, 40, Cream, parts));
            var group = tip.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            return group;
        }

        private static void Tips(Hud hud, Transform race)
        {
            hud.Hint = Tip("Controls", race, 40, 1150, "#W", "#A", "#S", "#D", "Run", "#Space", "Jump", "#Ctrl", "Slide, crouch", "#E", "Dive", "#F", "Smack", "#T", "Lasso");
            hud.WallTip = Tip("Wall Tip", race, 150, 860, "#Space", "Jump at the wall to run along it, and again to leap off");
            hud.LimpTip = Tip("Limp Tip", race, 150, 420, "#Space", "Get up sooner");
            hud.LassoTip = Tip("Lasso Tip", race, 150, 520, "#T", "Lasso whoever is outlined");
            hud.BoxTip = Tip("Box Tip", race, 150, 640, "@box", "Run through a box to get a pick-up");
        }

        /// <summary>The warning when one of the big pick-ups is after the player, and how far behind the leader they are.</summary>
        private static void Dangers(Hud hud, Transform race)
        {
            var danger = Child("Danger", race);
            Pin(danger, Top, new Vector2(0, -104), new Vector2(760, 108));
            hud.Danger = danger.gameObject.AddComponent<CanvasGroup>();
            hud.Danger.alpha = 0;
            hud.DangerMove = danger;
            Slab("Edge", danger, Ink, 20, Lean);
            var face = Inset(Slab("Face", danger, Orange, 15, Lean), 6, 6, 6, 6);
            hud.DangerFace = face.GetComponent<Image>();
            (hud.DangerSoon, hud.DangerNow) = (Orange, Red);
            hud.DangerName = TextAt("Name", danger, "", 34, Cream, TopLeft, new Vector2(132, -12), new Vector2(600, 42), _heavy, TextAlignmentOptions.Left, true).Fit(22);
            hud.DangerText = TextAt("Words", danger, "", 25, Cream, TopLeft, new Vector2(132, -50), new Vector2(600, 32), null, TextAlignmentOptions.Left, true).Fit(17);
            var groove = Slab("Groove", danger, Ink.With(0.55f), 5, Lean);
            Pin(groove, BottomLeft, new Vector2(128, 14), new Vector2(604, 11));
            hud.DangerLeft = Slab("Left", groove, Yellow, 5, Lean);
            var tile = Child("Tile", danger);
            Pin(tile, Left, new Vector2(-8, 0), Vector2.one * 124);
            Slab("Edge", tile, Ink, 22);
            Inset(Slab("Paper", tile, Cream, 16), 6, 6, 6, 6);
            hud.DangerIcon = Fill("Icon", tile, 10).gameObject.AddComponent<RawImage>();
            hud.DangerIcon.raycastTarget = false;

            var gap = Child("Gap", race);
            Pin(gap, Top, new Vector2(530, -44), new Vector2(220, 44));
            hud.Gap = gap.gameObject;
            Slab("Edge", gap, Ink, 12, Lean);
            hud.GapFace = Inset(Slab("Face", gap, Plate, 9, Lean), 4, 4, 4, 4).GetComponent<Image>();
            (hud.GapUsual, hud.GapBig, hud.GapInk, hud.GapInkBig) = (Plate, Yellow, Cream, Ink);
            hud.GapText = Text("Words", gap, "", 25, Cream, _heavy).Fit(16);
            hud.Gap.SetActive(false);
        }

        private static void Messages(Hud hud, Transform race)
        {
            var note = Child("Note", race);
            Pin(note, Top, new Vector2(0, -116), new Vector2(760, 130));
            hud.NoteMove = note;
            hud.NotePanel = note.gameObject.AddComponent<CanvasGroup>();
            var text = Child("Says", note);
            Pin(text, Top, new Vector2(0, -58), new Vector2(720, 60));
            Slab("Edge", text, Ink, 14, Lean);
            hud.NoteText = Text("Words", text, "", 26, Cream).Fit(18);
            Inset(hud.NoteText.rectTransform, 26, 4, 26, 12);
            var title = Tag("Title", note, "", 38, Yellow, Ink, out var words);
            Pin(title, Top, Vector2.zero, new Vector2(430, 68));
            hud.NoteTitle = words.Fit(24);

            var intro = Child("Intro", race);
            Pin(intro, Left, new Vector2(-30, 130), new Vector2(980, 230));
            hud.IntroMove = intro;
            hud.Intro = intro.gameObject.AddComponent<CanvasGroup>();
            Inset(Slab("Shadow", intro, Ink, 20, Lean), 0, 40, 0, 40);
            var tape = Tape("Tape", intro, 26);
            tape.anchorMin = Vector2.zero;
            tape.anchorMax = BottomRight;
            tape.pivot = Bottom;
            tape.sizeDelta = new Vector2(-60, 26);
            tape.anchoredPosition = new Vector2(-16, 30);
            Pin(Tag("Place", intro, "", 34, Orange, Cream, out var place), TopLeft, new Vector2(80, -10), new Vector2(330, 62));
            hud.IntroPlace = place;
            hud.IntroName = TextAt("Name", intro, "", 78, Yellow, Left, new Vector2(80, 4), new Vector2(860, 110), _sign, TextAlignmentOptions.Left).Fit(40);

            var call = Child("Callout", race);
            Pin(call, Top, new Vector2(0, -230), new Vector2(1000, 120));
            call.pivot = Middle;
            hud.Callout = call.gameObject.AddComponent<CanvasGroup>();
            hud.CalloutText = Text("Words", call, "", 72, Green, _sign, TextAlignmentOptions.Center, true);
            hud.Callout.alpha = hud.NotePanel.alpha = hud.Intro.alpha = 0;
        }

        private static void Aiming(Hud hud, Transform race)
        {
            hud.Hurt = RedEdges(race);
            (hud.Scope, hud.ScopeLeft, hud.ScopeRight) = Glass(race);
            (hud.Cross, hud.Ticks) = Crosshair(race);
            hud.HitMark = HitMark(race);
        }

        private static CanvasGroup RedEdges(Transform race)
        {
            var hurt = Seen("Hurt", race, Drawn("Edges", 128, (x, y) =>
            {
                float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
                return Fade("#d3221a", Mathf.InverseLerp(0.6f, 1, edge));
            }));
            Stretch(hurt);
            var group = hurt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            return group;
        }

        /// <summary>The view through a scope. The two sides fill whatever the screen has beyond a square.</summary>
        private static (GameObject Scope, RectTransform Left, RectTransform Right) Glass(Transform race)
        {
            // Seen from the middle, in halves of the screen's height. A yellow ring with marks round it, like a site level.
            var scope = Fill("Scope", race);
            var glass = Seen("Glass", scope, Drawn("Scope", 1024, (x, y) =>
            {
                float away = Mathf.Sqrt(x * x + y * y), turn = Mathf.Repeat(Mathf.Atan2(y, x) * Mathf.Rad2Deg + 2, 30), near = Mathf.Min(Mathf.Abs(x), Mathf.Abs(y)), along = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
                if (away > 0.9f) return Fade("#14172e", 1);
                if (away > 0.872f) return Fade("#ffd11f", Mathf.InverseLerp(0.9f, 0.897f, away));
                if (away > 0.85f) return Fade("#14172e", Mathf.InverseLerp(0.85f, 0.854f, away));
                if (away > 0.79f && turn < 1.2f + 2) return Fade("#14172e", turn > 0.8f ? 1 : 0);
                bool notch = near < 0.018f && along > 0.05f && Mathf.Repeat(along + 0.004f, 0.1f) < 0.007f;
                if (notch || along > 0.05f && near < (along > 0.3f ? 0.006f : 0.0022f)) return Fade("#14172e", 1);
                return away < 0.009f ? Fade("#f23d3d", 1) : Fade("#14172e", 0);
            }));
            glass.anchorMin = new Vector2(0.5f, 0);
            glass.anchorMax = new Vector2(0.5f, 1);
            glass.offsetMin = glass.offsetMax = Vector2.zero;
            var square = glass.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            square.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.HeightControlsWidth;
            square.aspectRatio = 1;
            return (scope.gameObject, Blank("Left", scope, 0), Blank("Right", scope, 1));
        }

        private static (RectTransform Cross, RectTransform[] Ticks) Crosshair(Transform race)
        {
            var cross = Child("Crosshair", race);
            Pin(cross, Vector2.one / 2, Vector2.zero, Vector2.zero);
            Bar("Dot", cross, 10, 10, 0);
            return (cross, new[] { Bar("Up", cross, 7, 22, 0), Bar("Down", cross, 7, 22, 0), Bar("Left", cross, 22, 7, 0), Bar("Right", cross, 22, 7, 0) });
        }

        private static CanvasGroup HitMark(Transform race)
        {
            var mark = Child("Hit Mark", race);
            Pin(mark, Vector2.one / 2, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                float turn = 45 + 90 * i;
                var stroke = Bar("Stroke", mark, 8, 26, turn);
                stroke.anchoredPosition = Quaternion.Euler(0, 0, turn) * Vector2.up * 34;
                stroke.GetChild(0).GetComponent<Image>().color = Yellow;
            }
            var group = mark.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            return group;
        }

        private static RectTransform Blank(string name, Transform parent, float x)
        {
            var side = Child(name, parent);
            side.gameObject.AddComponent<Image>().color = Ink;
            side.GetComponent<Image>().raycastTarget = false;
            side.anchorMin = new Vector2(x, 0);
            side.anchorMax = new Vector2(x, 1);
            side.pivot = new Vector2(x, 0.5f);
            side.anchoredPosition = Vector2.zero;
            return side;
        }

        /// <summary>A white bar with round ends and a dark edge, so it shows on anything.</summary>
        private static RectTransform Bar(string name, Transform parent, float wide, float tall, float turn)
        {
            float round = Mathf.Min(wide, tall) / 2;
            var back = Slab(name, parent, Ink, round + 3);
            Pin(back, Vector2.one / 2, Vector2.zero, new Vector2(wide + 7, tall + 7));
            back.localRotation = Quaternion.Euler(0, 0, turn);
            Pin(Slab("White", back, Color.white, round), Vector2.one / 2, Vector2.zero, new Vector2(wide, tall));
            return back;
        }

        private static RectTransform Seen(string name, Transform parent, Texture2D texture)
        {
            var rect = Child(name, parent);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return rect;
        }

        private static Color Fade(string hex, float alpha) => Colour(hex).With(alpha);

        private static void Stretch(RectTransform rect) => Inset(rect, 0, 0, 0, 0);

        /// <summary>Makes a picture from a function of x and y, which go from -1 to 1.</summary>
        private static Texture2D Drawn(string name, int size, System.Func<float, float, Color> colour)
        {
            string path = $"{Folder}{name}.png";
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) picture.SetPixel(x, y, colour((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1));
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
