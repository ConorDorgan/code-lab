using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    // Settings is four pages of rows. Whatever is selected explains itself on a card, and the scene stays in view beside the rows to see the change.
    // Changes happen straight away, except to the screen itself: those wait for Apply, then have to be kept within 15 seconds.
    public sealed partial class Menus
    {
        [Header("Settings")]
        public GameObject SettingsScreen;
        public RectTransform SettingsList;
        public Button[] SettingsTabs = new Button[0]; // screen, graphics, sound, controls
        public Button SettingsBack, SettingsReset, SettingsApply, SettingsSuggest;
        public SettingRow SettingOriginal;
        public TMP_Text AboutName, AboutWords, AboutCost;
        public Texture2D[] SettingIcons = new Texture2D[0];

        [Header("Keeping a new screen setting")]
        public GameObject KeepScreen;
        public TMP_Text KeepWords;
        public Button Keep, PutBack;

        [Header("Suggesting a quality")]
        public GameObject SuggestScreen;
        public TMP_Text SuggestTitle, SuggestWords;
        public Button UseSuggested, LeaveSuggested;

        private const float KeepTime = 15;

        private sealed class Option
        {
            public int Page;
            public string Name, About, Cost;
            public SettingRow Row;
            public Action Show;
            public Func<bool> There = () => true;
        }

        private readonly List<Option> _options = new List<Option>();
        private ScreenChoice _wanted; // chosen, but not applied yet
        private int _page;
        private float _keepLeft;
        private Option _told;

        private static readonly string[] SmoothingWords = { "Off", "FXAA", "SMAA", "TAA", "MSAA 2x", "MSAA 4x", "MSAA 8x" }, UpscalerWords = { "Simple", "FSR 1", "STP" };
        private static readonly string[] ScreenModeWords = { "Borderless", "Full screen", "Windowed" }, Steps = { "Off", "Low", "Medium", "High" }, Distances = { "Near", "Medium", "Far" }, CornerWords = { "Off", "Low", "High" };

        private void FillSettings()
        {
            for (int i = 0; i < SettingsTabs.Length; i++)
            {
                int page = i;
                SettingsTabs[i].onClick.AddListener(() => ShowPage(page));
            }
            SettingsBack.onClick.AddListener(GoBack);
            SettingsReset.onClick.AddListener(ResetPage);
            SettingsApply.onClick.AddListener(ApplyScreen);
            SettingsSuggest.onClick.AddListener(Suggest);
            LeaveSuggested.onClick.AddListener(GoBack);
            UseSuggested.onClick.AddListener(() => { Picture.Change(p => p.Use(PictureSettings.Suits())); GoBack(); ShowSettings(); });
            Keep.onClick.AddListener(() => { Picture.Change(p => p.Screen = _wanted.Copy()); GoBack(); });
            PutBack.onClick.AddListener(GoBack);
            _wanted = Picture.Now.Screen.Copy();

            ScreenPage();
            GraphicsPage();
            SoundPage();
            ControlsPage();
            ShowPage(0);
        }

        // ---------- The rows ----------

        private Option Add(int page, string name, string icon, string about, string cost)
        {
            var row = Instantiate(SettingOriginal, SettingsList);
            var option = new Option { Page = page, Name = name, About = about, Cost = cost, Row = row };
            row.gameObject.SetActive(true);
            _options.Add(option);
            return option;
        }

        private Texture IconCalled(string icon) => Array.Find(SettingIcons, i => i.name == icon);

        private Option Slide(int page, string name, string icon, float low, float high, float step, Func<float> value, Func<string> words, Action<float> change, string about, string cost = "None", Func<bool> usable = null)
        {
            var option = Add(page, name, icon, about, cost);
            option.Row.Set(name, low, high, step, false, IconCalled(icon), v => { change(v); ShowSettings(); });
            option.Show = () => { option.Row.Show(value(), words(), false); option.Row.Usable(usable == null || usable()); };
            return option;
        }

        private Option Turn(int page, string name, string icon, Func<bool> value, Action<bool> change, string about, string cost = "None")
        {
            var option = Add(page, name, icon, about, cost);
            option.Row.Set(name, 0, 1, 1, true, IconCalled(icon), v => { change(v > 0); ShowSettings(); });
            option.Show = () => option.Row.Show(value() ? 1 : 0, value() ? "On" : "Off", false);
            return option;
        }

        /// <summary>One of a list, which can be different each time.</summary>
        private Option Choose<T>(int page, string name, string icon, Func<IReadOnlyList<T>> all, Func<T> value, Func<T, string> words, Action<T> change, string about, string cost = "None", Func<bool> usable = null, Func<bool> waiting = null)
        {
            var option = Add(page, name, icon, about, cost);
            option.Row.SetChoice(name, IconCalled(icon), way =>
            {
                var choices = all();
                int at = -1;
                for (int i = 0; i < choices.Count; i++) if (EqualityComparer<T>.Default.Equals(choices[i], value())) at = i;
                // From something that isn't in the list, like Custom, go to the nearest end.
                change(choices[at < 0 ? (way > 0 ? 0 : choices.Count - 1) : (at + way + choices.Count) % choices.Count]);
                ShowSettings();
            });
            option.Show = () => { option.Row.ShowChoice(words(value()), waiting != null && waiting()); option.Row.Usable(usable == null || usable()); };
            return option;
        }

        private static void Tune(Action<PictureSettings> change) => Picture.Change(p => { change(p); p.Preset = Preset.Custom; });
        private static string Limited(int fps, string none) => fps == 0 ? none : $"{fps} fps";
        private static PictureSettings P => Picture.Now;
        private static int[] UpTo(int count) => Enumerable.Range(0, count).ToArray();

        private void ScreenPage()
        {
            bool Bare() => _wanted.Mode == ScreenMode.FullScreen;
            Choose(0, "Display mode", "screen", () => new[] { ScreenMode.Borderless, ScreenMode.FullScreen, ScreenMode.Windowed }, () => _wanted.Mode, m => ScreenModeWords[(int)m], m => _wanted.Mode = m,
                "Borderless fills the screen and lets you switch to other programs quickly. Full screen takes the monitor over, and can change its refresh rate.", waiting: () => _wanted.Mode != P.Screen.Mode);
            var monitors = Choose(0, "Monitor", "screen", () => ScreenControl.Monitors().Select(m => m.name).ToList(), () => _wanted.Monitor.Length > 0 ? _wanted.Monitor : Screen.mainWindowDisplayInfo.name, m => m, m => { _wanted.Monitor = m; _wanted.Width = _wanted.Height = 0; },
                "Which monitor the game is on.", waiting: () => _wanted.Monitor != P.Screen.Monitor);
            monitors.There = () => ScreenControl.Monitors().Count > 1;
            Choose(0, "Resolution", "screen", ScreenControl.Sizes, () => ScreenControl.Size(_wanted), r => $"{r.x} x {r.y}", r => (_wanted.Width, _wanted.Height) = (r.x, r.y),
                "How many dots the picture is made of. Your monitor's own is the sharpest. To go faster, try Render scale first: it keeps the menus sharp.", "High", waiting: () => ScreenControl.Size(_wanted) != ScreenControl.Size(P.Screen));
            Choose(0, "Refresh rate", "clock", () => ScreenControl.Rates(ScreenControl.Size(_wanted)), () => ScreenControl.Rate(_wanted), r => $"{r.value:0.##} Hz", r => (_wanted.HzTop, _wanted.HzBottom) = (r.numerator, r.denominator),
                "How often the monitor shows a new picture. Only Full screen can change it: the other modes use the one Windows is set to.", usable: Bare, waiting: () => Bare() && !ScreenControl.Rate(_wanted).Equals(ScreenControl.Rate(P.Screen)));
            Turn(0, "VSync", "clock", () => P.VSync, on => Picture.Change(p => p.VSync = on), "Waits for the monitor before showing each picture, so Full screen never tears. If the game can't keep up with your monitor, turning it on makes it slower.");
            Choose(0, "Frame rate limit", "clock", () => PictureSettings.Limits, () => P.Limit, l => Limited(l, "No limit"), l => Picture.Change(p => p.Limit = l), "The most pictures drawn each second. A limit keeps a computer cooler and quieter.");
            Choose(0, "Limit in menus", "clock", () => PictureSettings.MenuLimits, () => P.MenuLimit, l => Limited(l, "Same"), l => Picture.Change(p => p.MenuLimit = l), "The most pictures drawn each second while a menu is open.");
            Choose(0, "Limit when away", "clock", () => PictureSettings.AwayLimits, () => P.AwayLimit, l => Limited(l, "Same"), l => Picture.Change(p => p.AwayLimit = l), "The most pictures drawn each second while you're using another program.");
            Slide(0, "Field of view", "sliders", PictureSettings.LeastView, PictureSettings.MostView, 1, () => P.View, () => $"{P.View}\u00b0", v => Picture.Change(p => p.View = Mathf.RoundToInt(v)), "How much you see around your runner in a race. Wider shows more, but everything looks smaller.", "Low");
            Slide(0, "First-person view", "sliders", Eyes.LeastView, Eyes.MostView, 5, () => ArenaPrefs.View, () => $"{ArenaPrefs.View:0}\u00b0", v => ArenaPrefs.View = v, "How much you see from side to side in first person. Wider shows more and feels faster, but everything looks smaller.", "Low");
            Slide(0, "Brightness", "flash", PictureSettings.LeastBright, PictureSettings.MostBright, 5, () => P.Brightness, () => $"{P.Brightness}%", v => Picture.Change(p => p.Brightness = Mathf.RoundToInt(v)), "Makes the scene lighter or darker. The menus stay the same.");
            Turn(0, "Show frame rate", "signal", () => P.ShowRate, on => Picture.Change(p => p.ShowRate = on), "Shows how many pictures are being drawn each second, in the corner.");
        }

        private void GraphicsPage()
        {
            Choose(1, "Quality", "star", () => new[] { Preset.LowPoly, Preset.Low, Preset.Medium, Preset.High, Preset.Ultra }, () => P.Preset, q => q == Preset.LowPoly ? "Low poly" : q.ToString(), q => Picture.Change(p => p.Use(q)),
                "Sets everything below at once. High is the usual one, and Suggest finds what this computer runs smoothly. Low poly looks very plain but is by far the fastest. Changing anything yourself makes it Custom.", "High");
            Turn(1, "Low poly models", "star", () => P.Plain, on => Tune(p => p.Plain = on), "Very simple models in flat colours, with no patterns, sparks or colour effects. Brightness does nothing with it on.", "High");
            Slide(1, "Render scale", "screen", PictureSettings.LeastScale, PictureSettings.MostScale, 10, () => P.Scale, () => $"{P.Scale}%", v => Tune(p => p.Scale = Mathf.RoundToInt(v)), "How finely the scene is drawn before it's fitted to the screen. Lower is much faster but softer. Above 100% is the smoothest of all.", "High");
            Choose(1, "Upscaling", "screen", PictureSettings.Upscalers, () => P.Upscaler, u => UpscalerWords[(int)u], u => Tune(p => p.Upscaler = u), "How a smaller picture is made to fit. FSR 1 keeps edges crisp. STP also smooths them over several frames, in place of anti-aliasing.", "Medium", () => P.Scale < 100 || P.Upscaler == Upscaler.Stp);
            Slide(1, "Sharpness", "sliders", 0, 100, 10, () => P.Sharpness, () => $"{P.Sharpness}%", v => Tune(p => p.Sharpness = Mathf.RoundToInt(v)), "Brings back crisp edges after FSR 1 or TAA. It does nothing without one of them.", "None", () => Picture.CanSharpen);
            Choose(1, "Anti-aliasing", "sliders", PictureSettings.Smoothings, () => P.Smoothing, s => Picture.Stp ? "By STP" : SmoothingWords[(int)s], s => Tune(p => p.Smoothing = s), "Smooths jagged edges. MSAA is the cleanest in motion. FXAA is the cheapest, and TAA is smooth but a little soft.", "Medium", () => !Picture.Stp);
            Choose(1, "Shadows", "shade", () => UpTo(4), () => P.Shadows, s => Steps[s], s => Tune(p => p.Shadows = s), "How finely shadows are drawn. They show where you'll land, so Off makes jumps harder to judge.", "High");
            Choose(1, "Soft shadows", "shade", () => UpTo(4), () => P.Softness, s => Steps[s], s => Tune(p => p.Softness = s), "Blurs the edges of shadows, as real ones are.", "Medium", () => P.Shadows > 0);
            Choose(1, "Shadow distance", "shade", () => PictureSettings.ShadowReaches, () => P.ShadowReach, d => $"{d} m", d => Tune(p => p.ShadowReach = d), "How far ahead things have shadows.", "Low", () => P.Shadows > 0);
            Choose(1, "Corner shading", "corner", () => UpTo(3), () => P.Occlusion, s => CornerWords[s], s => Tune(p => p.Occlusion = s), "Darkens corners and where things touch the ground (ambient occlusion). Lovely, but heavy on laptops.", "High");
            Turn(1, "Bloom", "flash", () => P.Bloom, on => Tune(p => p.Bloom = on), "A soft glow around the brightest things.", "Medium");
            Choose(1, "View distance", "flag", () => UpTo(3), () => P.Distance, d => Distances[d], d => Tune(p => p.Distance = d), "How far ahead the course is drawn before it fades into the haze.");
        }

        private void SoundPage()
        {
            Slide(2, "Volume", "sound", 0, 10, 1, () => Comfort.Volume * 10, () => $"{Comfort.Volume * 100:0}%", v => Sounds.SetVolume(Comfort.Volume = v / 10), "How loud the game is. Your friends' voices have their own.");
            Slide(2, "Music", "sound", 0, 10, 1, () => Comfort.Music * 10, () => Comfort.Music > 0 ? $"{Comfort.Music * 100:0}%" : "Off", v => Comfort.Music = v / 10, "The cave's music, on the courses. Night Cave, Invariance and Chee Zee Caves V2, by Kevin MacLeod (incompetech.com), cut and levelled. Licensed under Creative Commons By Attribution 4.0.");
            Turn(2, "Play when away", "sound", () => Comfort.SoundAway, on => Comfort.SoundAway = on, "Keeps the sound on while you're using another program. Friends are always heard.");
            Turn(2, "Voice chat", "mic", () => Comfort.VoiceOn, on => Comfort.VoiceOn = on, "Talk to friends while you're in a room together. Off, you hear nobody and your microphone stays off.");
            Choose(2, "Talk", "mic", () => new[] { false, true }, () => Comfort.VoiceOpen, open => open ? "Just speak" : "Hold B", open => Comfort.VoiceOpen = open, "Hold B while you talk, or left on a gamepad's cross. Or just speak, and it listens for your voice: wear headphones for that, or everyone hears themselves.", usable: () => Comfort.VoiceOn);
            Choose(2, "Microphone", "mic", Microphones, () => Comfort.VoiceMic, m => m == "" ? "Usual one" : m, m => Comfort.VoiceMic = m, "Which microphone to use. Bluetooth headphones sound worse while theirs is on, so pick another if you have one.", usable: () => Comfort.VoiceOn);
            Slide(2, "Voices", "friends", 0, 20, 1, () => Comfort.VoiceVolume * 10, () => $"{Comfort.VoiceVolume * 100:0}%", v => Comfort.VoiceVolume = v / 10, "How loud your friends are.", usable: () => Comfort.VoiceOn);
            Choose(2, "Voice effects", "star", () => new[] { Voices.Effects.Off, Voices.Effects.JustTheCave, Voices.Effects.All }, () => Comfort.VoiceEffects, e => e == Voices.Effects.Off ? "Off" : e == Voices.Effects.All ? "Everything" : "Just the cave", e => Comfort.VoiceEffects = e, "Friends echo round the cave, and whatever happens to them changes their voice: balloons, ice, a storm, a rocket, falling and more. It only changes what you hear.", usable: () => Comfort.VoiceOn);
            Choose(2, "Hear yourself", "play", () => TryMoods, () => Voices.Here ? Voices.Here.Trying : null, m => m == null ? "Off" : m.Name, m => Voices.Here.Trying = m, "Plays your own voice back to you with each effect, to try them out. Nobody else hears it. Wear headphones, or it goes round and round.");
        }

        private static readonly VoiceMood[] TryMoods = new VoiceMood[] { null, VoiceMoods.Cave, VoiceMoods.Hall, VoiceMoods.Helmet }.Concat(VoiceMoods.All.Select(a => a.Mood)).ToArray();

        private static IReadOnlyList<string> Microphones() => new[] { "" }.Concat(Microphone.devices).Distinct().ToArray();

        private void ControlsPage()
        {
            Slide(3, "Mouse speed", "pointer", 2, 30, 1, () => Comfort.MouseSpeed * 10, () => $"{Comfort.MouseSpeed * 100:0}%", v => Comfort.MouseSpeed = v / 10, "How far the view turns when you move the mouse.");
            Choose(3, "Mouse smoothing", "pointer", () => new[] { MouseSteady.How.Off, MouseSteady.How.Auto, MouseSteady.How.Strong }, () => Comfort.MouseSteady, h => h.ToString(), h => Comfort.MouseSteady = h, "Evens out a mouse that reports unevenly, as Bluetooth ones do. Auto leaves a gaming mouse alone. Off is the quickest to answer.");
            Choose(3, "Screen shake", "shake", () => UpTo(3), () => Comfort.ShakeStep, s => Comfort.ShakeWords, s => Comfort.ShakeStep = s, "How much the view jolts when you're hit. Turn it down if it makes you feel ill.");
            Turn(3, "Head bob", "shake", () => ArenaPrefs.HeadBob, on => ArenaPrefs.HeadBob = on, "In first person, the view bobs as you run, dips as you land and leans in turns. Turn it off if it makes you feel ill.");
            Turn(3, "Damage numbers", "star", () => ArenaPrefs.Numbers, on => ArenaPrefs.Numbers = on, "Shows how much each of your hits took, in the arena.");
            Turn(3, "Bright flashes", "flash", () => Comfort.Flashes, on => Comfort.Flashes = on, "Flashes runners white and the edges of the screen red when someone's hurt.");
        }

        // ---------- The screen ----------

        private bool ScreenChanged => !_wanted.Same(P.Screen);

        private void OpenSettings()
        {
            _wanted = P.Screen.Copy(); // forgets anything that wasn't applied last time
            ShowPage(_page);
            Open(SettingsScreen);
        }

        private void ShowPage(int page)
        {
            _page = page;
            for (int i = 0; i < SettingsTabs.Length; i++) Light(SettingsTabs[i], i == page);
            foreach (var o in _options) o.Row.gameObject.SetActive(o.Page == page && o.There());
            SettingsList.anchoredPosition = new Vector2(SettingsList.anchoredPosition.x, 0);
            _told = null;
            ShowSettings();
            if (Top == SettingsScreen) EventSystem.current.SetSelectedGameObject(FirstSetting);
        }

        private GameObject FirstSetting => Showing.First().Row.Main.gameObject;
        private IEnumerable<Option> Showing => _options.Where(o => o.Row.gameObject.activeSelf);

        private void ShowSettings()
        {
            foreach (var o in _options) if (o.Page == _page) o.Show();
            SettingsApply.gameObject.SetActive(_page == 0 && ScreenChanged);
            SettingsSuggest.gameObject.SetActive(_page == 1);
            _told = null;
            WireSettings();
        }

        /// <summary>Which way each direction goes. Rows that can't be used just now are stepped over.</summary>
        private void WireSettings()
        {
            var parts = Showing.Select(o => o.Row.Main).Where(m => m.interactable).ToList();
            var tab = SettingsTabs[_page];
            Column(parts, tab, Any(SettingsApply, SettingsSuggest, SettingsReset, SettingsBack));
            for (int i = 0; i < SettingsTabs.Length; i++) Go(SettingsTabs[i], left: i > 0 ? SettingsTabs[i - 1] : null, right: i + 1 < SettingsTabs.Length ? SettingsTabs[i + 1] : null, down: parts[0]);
            var last = parts[parts.Count - 1];
            Go(SettingsBack, up: last, right: SettingsReset);
            Go(SettingsReset, up: last, left: SettingsBack, right: Any(SettingsApply, SettingsSuggest));
            Go(SettingsApply, up: last, left: SettingsReset);
            Go(SettingsSuggest, up: last, left: SettingsReset);
        }

        private void ResetPage()
        {
            var usual = new PictureSettings();
            if (_page == 0)
            {
                _wanted = new ScreenChoice();
                Picture.Change(p => (p.VSync, p.Limit, p.MenuLimit, p.AwayLimit, p.View, p.Brightness, p.ShowRate) = (usual.VSync, usual.Limit, usual.MenuLimit, usual.AwayLimit, usual.View, usual.Brightness, usual.ShowRate));
                ArenaPrefs.View = Eyes.UsualView;
            }
            else if (_page == 1) Picture.Change(p => p.Use(Preset.High));
            else if (_page == 2) { Sounds.SetVolume(Comfort.Volume = Comfort.UsualVolume); Comfort.Music = Comfort.UsualMusic; Comfort.SoundAway = false; (Comfort.VoiceOn, Comfort.VoiceOpen, Comfort.VoiceMic, Comfort.VoiceVolume, Comfort.VoiceEffects) = (true, false, "", 1, Voices.Effects.All); Voices.Here.Trying = null; }
            else (Comfort.MouseSpeed, Comfort.MouseSteady, Comfort.ShakeStep, Comfort.Flashes, ArenaPrefs.HeadBob, ArenaPrefs.Numbers) = (1, MouseSteady.How.Auto, 2, true, true, true);
            ShowSettings();
        }

        private void UpdateSettings()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            int way = keys != null && keys.qKey.wasPressedThisFrame || pad != null && pad.leftShoulder.wasPressedThisFrame ? -1 : keys != null && keys.eKey.wasPressedThisFrame || pad != null && pad.rightShoulder.wasPressedThisFrame ? 1 : 0;
            if (way != 0)
            {
                MenuButton.Heard("menu_press");
                ShowPage((_page + way + SettingsTabs.Length) % SettingsTabs.Length);
            }
            var chosen = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            var option = chosen ? _options.Find(o => o.Row.Main.gameObject == chosen) : null;
            if (option == null || option == _told) return;
            _told = option;
            AboutName.text = option.Name;
            AboutWords.text = option.About;
            AboutCost.text = option.Cost == "None" ? "" : $"Effect on speed: {option.Cost}";
        }

        // ---------- Suggest ----------

        /// <summary>Says what would change, and changes nothing unless the player agrees.</summary>
        private void Suggest()
        {
            var (now, then) = (P, P.Copy());
            then.Use(PictureSettings.Suits());
            then.Tidy();
            var changes = new List<string>();
            void Tell(string name, string from, string to) { if (from != to) changes.Add($"{name}: {from} to <color=#ffd11f>{to}</color>"); }
            string OnOff(bool on) => on ? "On" : "Off";
            Tell("Low poly models", OnOff(now.Plain), OnOff(then.Plain));
            Tell("Render scale", $"{now.Scale}%", $"{then.Scale}%");
            if (now.Scale < 100 && then.Scale < 100) Tell("Upscaling", UpscalerWords[(int)now.Upscaler], UpscalerWords[(int)then.Upscaler]);
            Tell("Anti-aliasing", SmoothingWords[(int)now.Smoothing], SmoothingWords[(int)then.Smoothing]);
            Tell("Shadows", Steps[now.Shadows], Steps[then.Shadows]);
            Tell("Soft shadows", Steps[now.Softness], Steps[then.Softness]);
            Tell("Shadow distance", $"{now.ShadowReach} m", $"{then.ShadowReach} m");
            Tell("Corner shading", CornerWords[now.Occlusion], CornerWords[then.Occlusion]);
            Tell("Bloom", OnOff(now.Bloom), OnOff(then.Bloom));
            Tell("View distance", Distances[now.Distance], Distances[then.Distance]);
            SuggestTitle.text = changes.Count == 0 ? "YOU'RE ALREADY SET" : $"USE {then.Preset.ToString().ToUpper()}?";
            SuggestWords.text = changes.Count == 0 ? $"{then.Preset} suits this computer, and that's what you have." : (then.Preset < Preset.High ? "It should run faster here, but look plainer:\n" : "This computer should manage it:\n") + string.Join("\n", changes);
            UseSuggested.gameObject.SetActive(changes.Count > 0);
            Open(SuggestScreen);
        }

        // ---------- Keep these settings? ----------

        private void ApplyScreen()
        {
            ScreenControl.Use(_wanted);
            _keepLeft = KeepTime;
            Open(KeepScreen);
        }

        private void UpdateKeep()
        {
            _keepLeft -= Time.unscaledDeltaTime;
            KeepWords.text = $"Everything goes back in {Mathf.CeilToInt(Mathf.Max(0, _keepLeft))}";
            if (_keepLeft <= 0) GoBack();
        }

        /// <summary>However the question was left, the screen ends up as what's kept.</summary>
        private void LeaveKeep()
        {
            if (ScreenChanged) ScreenControl.Use(P.Screen);
            _wanted = P.Screen.Copy();
            ShowSettings();
        }
    }
}
