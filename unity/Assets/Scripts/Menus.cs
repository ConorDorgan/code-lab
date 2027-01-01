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
    /// This file has the title and pause; the others have settings, Match Setup, playing with friends and the finish.
    /// The layout is made by Editor/MenuBuilder.cs, and only ILobby is needed to make the friends screens work.
    /// </summary>
    public sealed partial class Menus : MonoBehaviour
    {
        [Header("Title")]
        public GameObject Front;
        public Button Solo, Friends, Settings, Quit;
        public TMP_Text FriendsNote;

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
            public Action Begin, CarryOn, Again, Next, Leave, Changed, NextRound;
            public Action<ArenaSetup> BeginArena;
            public Action<string> Try;
            /// <summary>Takes one of the upgrades on offer, or votes for one of the guns.</summary>
            public Action<int> Pick, Vote;
        }

        public bool IsOpen => _open.Count > 0;

        private const float Settle = 0.12f; // so the press that opened a screen can't also close it

        private readonly List<GameObject> _open = new List<GameObject>();
        private readonly Dictionary<GameObject, GameObject> _chosen = new Dictionary<GameObject, GameObject>();
        private IReadOnlyList<SectionDef> _library;
        private MatchSetup _setup;
        private Actions _do;
        private float _openedAt;

        private GameObject Top => _open.Count > 0 ? _open[_open.Count - 1] : null;
        private IEnumerable<GameObject> Screens => new[] { Front, Setup, FriendsScreen, LobbyScreen, SettingsScreen, KeepScreen, SuggestScreen, Pause, Finish, DraftScreen, PlayScreen, ArenaScreen, ArenaFinish, VoteScreen, WardrobeScreen, WorkshopScreen };

        public void Fill(IReadOnlyList<SectionDef> library, MatchSetup setup, IReadOnlyList<Texture2D> icons, IReadOnlyList<Texture2D> upgradeIcons, Actions actions)
        {
            _library = library;
            _setup = setup;
            _do = actions;
            MenuButton.Heard = Sounds.Play;

            Solo.onClick.AddListener(() => { Stage.Cheer(); Open(PlayScreen); });
            Friends.onClick.AddListener(ShowFriends);
            Settings.onClick.AddListener(OpenSettings);
            Quit.onClick.AddListener(Application.Quit);
            CarryOn.onClick.AddListener(() => _do.CarryOn());
            PauseAgain.onClick.AddListener(() => _do.Again());
            PauseSettings.onClick.AddListener(OpenSettings);
            End.onClick.AddListener(LeaveRace);

            FillSettings();
            FillSetup(icons);
            FillFriends();
            FillFinish();
            FillDraft(upgradeIcons);
            FillArena();
            FillVote();
            FillWardrobe();
            FillWorkshop();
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
            ShowOwned((friends?.You.Kit ?? match?.Kit)?.Has);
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
            if (Top == Finish || Top == ArenaFinish || _open.Count < 2) return;
            var left = Top;
            _chosen.Remove(left);
            _open.RemoveAt(_open.Count - 1);
            if (left == KeepScreen) LeaveKeep();
            if (left == WorkshopScreen) LeaveWorkshop();
            if (left == WardrobeScreen)
            {
                Stage.Turn = 0;
                Stage.Armed = false;
                Stage.Wear(Comfort.Style);
            }
            Shown();
        }

        private void Shown()
        {
            var top = Top;
            MenuButton.QuietUntil = Time.unscaledTime + 0.1f;
            foreach (var screen in Screens) screen.SetActive(screen == top);
            _openedAt = Time.unscaledTime;
            Picture.InMenu = top;
            if (top != WardrobeScreen) PutGunAway();
            bool racing = top == null || _open.Contains(Pause) || _open.Contains(Finish) || _open.Contains(ArenaFinish) || top == DraftScreen || top == VoteScreen;
            if (racing) Stage.Hide();
            else if (top == WardrobeScreen) Stage.Show(LookShot);
            else if (top == WorkshopScreen) Stage.Show("Workshop");
            else Stage.Show(top == Front || top == SettingsScreen || top == KeepScreen || top == SuggestScreen ? "Title" : top == LobbyScreen || top == FriendsScreen ? "Friends" : "Aside");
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
                : screen == DraftScreen ? FirstInDraft : screen == LobbyScreen ? (Ready.gameObject.activeSelf && Ready.interactable ? Ready : CopyCode) : null;
            if (screen == PlayScreen) return (_lastArena ? PlayArena : PlayCourses).gameObject;
            if (screen == ArenaScreen) return ArenaBegin.gameObject;
            if (screen == VoteScreen) return FirstInVote;
            if (screen == ArenaFinish) return FirstInArenaFinish.gameObject;
            if (screen == SettingsScreen) return FirstSetting;
            if (screen == WardrobeScreen) return OnGuns || _tiles.Count > 0 ? FirstLook : LookBack.gameObject;
            if (screen == WorkshopScreen) return ModelUpload.gameObject;
            if (screen == KeepScreen) return PutBack.gameObject; // so pressing the same button twice can't keep a screen that can't be read
            if (screen == SuggestScreen) return LeaveSuggested.gameObject;
            if (screen == FriendsScreen) return NameBox.text.Length == 0 ? NameBox.gameObject : HostRoom.interactable ? HostRoom.gameObject : FriendsBack.gameObject;
            return first ? first.gameObject : null;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float dark = Top == null || Top == Front || Top == Finish || Top == SettingsScreen || Top == WardrobeScreen || Top == WorkshopScreen ? 0 : Top == Pause || Top == ArenaFinish || Top == VoteScreen ? 0.35f : 1;
            Curtain.alpha = Mathf.MoveTowards(Curtain.alpha, dark, dt * 5);
            if (!Top) return;
            if (Top == LobbyScreen) UpdateLobby();
            if (Top == Finish) UpdateFinish(dt);
            if (Top == DraftScreen) UpdateDraft();
            if (Top == VoteScreen) UpdateVote();
            if (Top == SettingsScreen) UpdateSettings();
            if (Top == KeepScreen) UpdateKeep();
            if (Top == WardrobeScreen) UpdateWardrobe(dt);
            if (Top == WorkshopScreen) UpdateWorkshop(dt);
            UpdateTried();
            if (!Top) return;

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

        private void LeaveRace()
        {
            if (IsOnline) Lobby.Leave(); // which ends the race and comes back here
            else _do.Leave();
        }
    }
}
