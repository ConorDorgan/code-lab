using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    // Hosting, joining and waiting in a room. Everything goes through ILobby; with none, the screens say online play isn't there.
    public sealed partial class Menus
    {
        private const int CodeLength = 5, LongestName = 16;
        private const float CopiedFor = 1.5f;

        [Header("Race friends")]
        public GameObject FriendsScreen;
        public TMP_InputField NameBox, CodeBox;
        public Button HostRoom, JoinRoom, FriendsBack;
        public GameObject Working, Trouble;
        public TMP_Text WorkingText, TroubleText;

        [Header("Room")]
        public GameObject LobbyScreen;
        public TMP_Text Code, RoomNote, RoomSetup, HostWait;
        public Button CopyCode, ChangeSetup, Ready, LeaveRoom;
        public RectTransform SlotList;
        public LobbySlot Slot;

        private ILobby _lobby;
        private readonly System.Collections.Generic.List<LobbySlot> _slots = new System.Collections.Generic.List<LobbySlot>();
        private float _copied;

        /// <summary>Set this once online play is ready, before or after Fill. Its Changed event has to come on the main thread.</summary>
        public ILobby Lobby
        {
            get => _lobby;
            set
            {
                if (_lobby != null) _lobby.Changed -= LobbyChanged;
                _lobby = value;
                if (_lobby != null) _lobby.Changed += LobbyChanged;
                if (_do != null) LobbyChanged();
            }
        }

        private bool IsOnline => _lobby != null && (_lobby.Status == LobbyStatus.Waiting || _lobby.Status == LobbyStatus.Racing);

        private void FillFriends()
        {
            NameBox.characterLimit = LongestName;
            NameBox.text = Comfort.PlayerName;
            NameBox.onValueChanged.AddListener(name => { Comfort.PlayerName = name.Trim(); LobbyChanged(); });
            CodeBox.characterLimit = CodeLength;
            CodeBox.onValidateInput = (text, at, c) => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';
            CodeBox.onValueChanged.AddListener(_ => LobbyChanged());
            CodeBox.onSubmit.AddListener(_ => { if (JoinRoom.interactable) JoinRoom.onClick.Invoke(); });
            HostRoom.onClick.AddListener(() => _lobby.Host(Comfort.PlayerName));
            JoinRoom.onClick.AddListener(() => _lobby.Join(CodeBox.text, Comfort.PlayerName));
            FriendsBack.onClick.AddListener(LeaveLobby);
            CopyCode.onClick.AddListener(() =>
            {
                GUIUtility.systemCopyBuffer = _lobby.Code;
                _copied = Time.unscaledTime + CopiedFor;
            });
            ChangeSetup.onClick.AddListener(() => Open(PlayScreen));
            Ready.onClick.AddListener(() => { Stage.Cheer(); _lobby.Begin(); });
            LeaveRoom.onClick.AddListener(LeaveLobby);
            LobbyChanged();
        }

        /// <summary>Hosting and joining, with why the last room closed if it wasn't this player's doing.</summary>
        public void ShowFriends()
        {
            _open.Clear();
            _open.Add(Front);
            Open(FriendsScreen);
            if (Comfort.LastRoom.Length == CodeLength)
            {
                CodeBox.text = Comfort.LastRoom; // they dropped out of a match there, and can go back
                if (_lobby?.Status != LobbyStatus.Rejoining) Comfort.LastRoom = ""; // offered once
            }
            LobbyChanged();
        }

        /// <summary>What the host has picked to play with friends in the arenas, or null if it's courses.</summary>
        public ArenaSetup ArenaForFriends => _lastArena ? _arena : null;

        /// <summary>The room again, once a match with friends is over.</summary>
        public void ShowLobby()
        {
            _open.Clear();
            _open.Add(Front);
            _open.Add(FriendsScreen);
            Open(LobbyScreen);
            LobbyChanged();
        }

        /// <summary>Gives up on connecting or leaves the room, or just goes back if there's neither.</summary>
        private void LeaveLobby()
        {
            bool was = _lobby != null && _lobby.Status != LobbyStatus.Offline;
            if (was) _lobby.Leave();
            if (Top == LobbyScreen || !was && Top == FriendsScreen)
            {
                _chosen.Remove(Top);
                _open.Remove(Top);
                Shown();
            }
        }

        private void LobbyChanged()
        {
            var status = _lobby?.Status ?? LobbyStatus.Offline;
            bool online = _lobby != null, again = status == LobbyStatus.Rejoining, busy = status == LobbyStatus.Connecting || again;
            Friends.interactable = online;
            FriendsNote.gameObject.SetActive(!online);
            NameBox.interactable = online && !busy;
            CodeBox.interactable = online && !busy;
            HostRoom.interactable = online && !busy; // without a name they're "Player"
            JoinRoom.interactable = HostRoom.interactable && CodeBox.text.Length == CodeLength;
            Working.SetActive(busy);
            WorkingText.text = again ? "Getting you back in" : _lobby != null && _lobby.IsHost ? "Opening a room" : "Looking for the room";
            Trouble.SetActive(status == LobbyStatus.Failed);
            TroubleText.text = _lobby?.Problem ?? "";

            if (status == LobbyStatus.Waiting && Top == FriendsScreen) Open(LobbyScreen);
            if (status == LobbyStatus.Offline && Top == LobbyScreen || status == LobbyStatus.Failed && _open.Count > 0 && Top != FriendsScreen && Top != Finish)
            {
                // The host left, or the connection broke. Say so where they can try again.
                _open.Clear();
                _open.Add(Front);
                Open(FriendsScreen);
            }
            if (!online || Top != LobbyScreen) return;

            Code.text = _lobby.Code;
            int players = _lobby.Players.Count;
            while (_slots.Count < _lobby.MostPlayers) _slots.Add(Instantiate(Slot, SlotList));
            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].gameObject.SetActive(i < _lobby.MostPlayers);
                _slots[i].Show(i < players ? _lobby.Players[i] : null);
            }
            bool host = _lobby.IsHost;
            Ready.gameObject.SetActive(host);
            Ready.interactable = _lastArena || _setup.Courses.Count > 0;
            ChangeSetup.gameObject.SetActive(host);
            HostWait.gameObject.SetActive(!host);
            RoomNote.text = players < 2 ? "Send the code to your friends" : $"{players} of {_lobby.MostPlayers} runners in";
            if (host && _lastArena) RefreshArena();
            RoomSetup.text = !host ? "The host picks the game" : _lastArena ? ArenaSummary.text : Summary.text;
            if (!UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(First(LobbyScreen));
        }

        private void UpdateLobby()
        {
            Words(CopyCode, Time.unscaledTime < _copied ? "Copied!" : "Copy code");
        }
    }
}
