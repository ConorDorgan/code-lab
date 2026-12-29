using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    /// <summary>
    /// Every screen around a race. They're a stack: opening one covers the last, and Back returns to it with the same button selected.
    /// This file has the title, settings and pause; the others have Match Setup, playing with friends and the finish.
    /// The layout is made by Editor/MenuBuilder.cs, and only ILobby is needed to make the friends screens work.
    /// </summary>
    public sealed partial class Menus : MonoBehaviour
    {
        [Header("Title")]
        public GameObject Front;
        public Button Solo, Friends, Settings, Quit;
        public TMP_Text FriendsNote;

        [Header("Settings")]
        public GameObject SettingsScreen;
        public RectTransform SettingsList;
        public Button SettingsBack;
        public Texture2D VolumeIcon, MouseIcon, ShakeIcon, FlashIcon, ScreenIcon;

        [Header("Pause")]
        public GameObject Pause;
        public TMP_Text PauseTitle, PausePlace, PauseRules;
        public GameObject PauseRulesPanel;
        public Button CarryOn, PauseAgain, PauseSettings, End;

        [Header("All of them")]
        public CanvasGroup Curtain; // darkens the set behind busy screens
        public TitleStage Stage;
        public Sounds Sounds;

        /// <summary>What the buttons do. Game fills these in.</summary>
        public sealed class Actions
        {
            public Action Begin, CarryOn, Again, Next, Leave, Changed;
            public Action<string> Try;
        }

        public bool IsOpen => _open.Count > 0;

        private const float Settle = 0.12f; // so the press that opened a screen can't also close it

        private readonly List<GameObject> _open = new List<GameObject>();
        private readonly Dictionary<GameObject, GameObject> _chosen = new Dictionary<GameObject, GameObject>();
        private readonly List<(SettingRow Row, Func<float> Value, Func<string> Words)> _settings = new List<(SettingRow, Func<float>, Func<string>)>();
        private IReadOnlyList<SectionDef> _library;
        private MatchSetup _setup;
        private Actions _do;
        private float _openedAt;

        private GameObject Top => _open.Count > 0 ? _open[_open.Count - 1] : null;
        private IEnumerable<GameObject> Screens => new[] { Front, Setup, FriendsScreen, LobbyScreen, SettingsScreen, Pause, Finish };

        public void Fill(IReadOnlyList<SectionDef> library, MatchSetup setup, IReadOnlyList<Texture2D> icons, Actions actions)
        {
            _library = library;
            _setup = setup;
            _do = actions;
            MenuButton.Heard = Sounds.Play;

            Solo.onClick.AddListener(() => { Stage.Cheer(); ShowSetup(); });
            Friends.onClick.AddListener(ShowFriends);
            Settings.onClick.AddListener(() => Open(SettingsScreen));
            Quit.onClick.AddListener(Application.Quit);
            CarryOn.onClick.AddListener(() => _do.CarryOn());
            PauseAgain.onClick.AddListener(() => _do.Again());
            PauseSettings.onClick.AddListener(() => Open(SettingsScreen));
            End.onClick.AddListener(LeaveRace);
            SettingsBack.onClick.AddListener(GoBack);

            FillSettings();
            FillSetup(icons);
            FillFriends();
            FillFinish();
            foreach (var screen in Screens) screen.SetActive(false);
            Curtain.alpha = 0;
        }

        // ---------- The stack ----------

        public void Close()
        {
            _open.Clear();
            Shown();
        }

        /// <summary>Back to the title, forgetting whatever was open.</summary>
        public void ShowFront() => StartWith(Front);

        /// <summary>match is null when trying a course on its own.</summary>
        public void ShowPause(string course, MatchRun match, OnlineMatch friends = null)
        {
            PauseTitle.text = course;
            PausePlace.text = friends != null ? $"Course {friends.Race + 1} of {friends.Courses.Count}. The race goes on!" : match == null ? "Trying it out" : $"Course {match.At + 1} of {match.Courses.Count}";
            var rules = (friends?.Setup ?? _setup).CustomRules();
            PauseRulesPanel.SetActive(rules.Count > 0);
            var panel = (RectTransform)PauseRulesPanel.transform;
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, 116 + 42 * Mathf.Min(rules.Count, 10));
            PauseRules.text = string.Join("\n", rules);
            Words(End, IsOnline ? "Leave race" : match == null ? "Back to setup" : "End match");
            PauseAgain.gameObject.SetActive(!IsOnline); // everyone else is still running
            StartWith(Pause);
        }

        private void StartWith(GameObject screen)
        {
            _open.Clear();
            _chosen.Remove(screen);
            Open(screen);
        }

        private void Open(GameObject screen)
        {
            if (Top) _chosen[Top] = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            _open.Remove(screen);
            _open.Add(screen);
            Shown();
        }

        /// <summary>What Esc or B does.</summary>
        private void GoBack()
        {
            if (Top == Pause) { _do.CarryOn(); return; }
            if (Top == LobbyScreen) { LeaveLobby(); return; }
            if (Top == Finish || _open.Count < 2) return;
            _chosen.Remove(Top);
            _open.RemoveAt(_open.Count - 1);
            Shown();
        }

        private void Shown()
        {
            var top = Top;
            MenuButton.QuietUntil = Time.unscaledTime + 0.1f;
            foreach (var screen in Screens) screen.SetActive(screen == top);
            _openedAt = Time.unscaledTime;
            bool racing = top == null || _open.Contains(Pause) || _open.Contains(Finish);
            if (racing) Stage.Hide();
            else Stage.Show(top == Front ? "Title" : top == LobbyScreen || top == FriendsScreen ? "Friends" : "Aside");
            var events = EventSystem.current;
            if (!events) return;
            events.SetSelectedGameObject(null); // or Space presses the last button again
            if (!top) return;
            _chosen.TryGetValue(top, out var chosen);
            if (!chosen || !chosen.activeInHierarchy) chosen = First(top);
            if (chosen) events.SetSelectedGameObject(chosen);
        }

        private GameObject First(GameObject screen)
        {
            Button first = screen == Front ? Solo : screen == Setup ? (Begin.interactable ? Begin : CoursesPage.activeSelf ? AddAll : RulesTab) : screen == Pause ? CarryOn : screen == Finish ? (Next.gameObject.activeSelf ? Next : Again.gameObject.activeSelf ? Again : Back)
                : screen == LobbyScreen ? (Ready.gameObject.activeSelf && Ready.interactable ? Ready : CopyCode) : null;
            if (screen == SettingsScreen) return _settings[0].Row.Slider.gameObject;
            if (screen == FriendsScreen) return NameBox.text.Length == 0 ? NameBox.gameObject : HostRoom.interactable ? HostRoom.gameObject : FriendsBack.gameObject;
            return first ? first.gameObject : null;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float dark = Top == null || Top == Front || Top == Finish ? 0 : Top == Pause ? 0.35f : 1;
            Curtain.alpha = Mathf.MoveTowards(Curtain.alpha, dark, dt * 5);
            if (!Top) return;
            if (Top == LobbyScreen) UpdateLobby();
            if (Top == Finish) UpdateFinish(dt);

            var events = EventSystem.current;
            if (!events) return;
            var chosen = events.currentSelectedGameObject;
            var typing = chosen ? chosen.GetComponent<TMP_InputField>() : null;
            var module = events.currentInputModule as InputSystemUIInputModule;
            if (!module || Time.unscaledTime - _openedAt < Settle) return;
            // Clicking on nothing, or a button that then goes grey, takes the selection away, and keys and gamepads would be stuck.
            var part = chosen ? chosen.GetComponent<UnityEngine.UI.Selectable>() : null;
            if (!chosen || !chosen.activeInHierarchy || part && !part.IsInteractable()) events.SetSelectedGameObject(First(Top));
            if (typing && typing.isFocused || !module.cancel || !module.cancel.action.WasPressedThisFrame()) return;
            MenuButton.Heard("menu_back");
            GoBack();
        }

        private static void Words(Button button, string words)
        {
            foreach (var text in button.GetComponentsInChildren<TMP_Text>(true)) text.text = words;
        }

        private static string Clock(float seconds) => seconds < 60 ? $"{Hud.Seconds(seconds)}" : $"{(int)(seconds / 60)}:{(Mathf.Floor(seconds % 60 * 10) / 10).ToString("00.0", System.Globalization.CultureInfo.InvariantCulture)}";

        // ---------- Settings ----------

        private void FillSettings()
        {
            void Add(string label, float low, float high, bool isSwitch, Texture icon, Func<float> value, Func<string> words, Action<float> change)
            {
                var row = Instantiate(RuleRow, SettingsList);
                row.Set(label, low, high, 1, isSwitch, icon, v => { change(v); ShowSettings(); });
                _settings.Add((row, value, words));
            }
            string OnOff(bool on) => on ? "On" : "Off";
            Add("Volume", 0, 10, false, VolumeIcon, () => Comfort.Volume * 10, () => $"{Comfort.Volume * 100:0}%", v => Sounds.SetVolume(Comfort.Volume = v / 10));
            Add("Mouse speed", 2, 30, false, MouseIcon, () => Comfort.MouseSpeed * 10, () => $"{Comfort.MouseSpeed * 100:0}%", v => Comfort.MouseSpeed = v / 10);
            Add("Screen shake", 0, 2, false, ShakeIcon, () => Comfort.ShakeStep, () => Comfort.ShakeWords, v => Comfort.ShakeStep = Mathf.RoundToInt(v));
            Add("Bright flashes", 0, 1, true, FlashIcon, () => Comfort.Flashes ? 1 : 0, () => OnOff(Comfort.Flashes), v => Comfort.Flashes = v > 0);
            Add("Full screen", 0, 1, true, ScreenIcon, () => Screen.fullScreen ? 1 : 0, () => OnOff(Screen.fullScreen), v => SetFullScreen(v > 0));
            ShowSettings();
        }

        private void SetFullScreen(bool full)
        {
            var screen = Screen.currentResolution;
            if (full) Screen.SetResolution(screen.width, screen.height, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(screen.width * 3 / 4, screen.height * 3 / 4, FullScreenMode.Windowed);
            CancelInvoke(nameof(ShowSettings));
            Invoke(nameof(ShowSettings), 0.3f); // it changes a moment later
        }

        private void ShowSettings()
        {
            foreach (var (row, value, words) in _settings) row.Show(value(), words(), false);
        }

        private void LeaveRace()
        {
            if (IsOnline) Lobby.Leave(); // which ends the race and comes back here
            else _do.Leave();
        }
    }
}
