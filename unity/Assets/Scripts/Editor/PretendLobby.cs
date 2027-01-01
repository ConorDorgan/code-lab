using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FootRace.Editor
{
    /// <summary>A room full of made-up friends, to see the friends screens without going online. Only in the editor, and only while playing.</summary>
    public sealed class PretendLobby : ILobby
    {
        private static readonly string[] Names = { "Priya", "Big Dave", "Mo", "Sock Puppet", "Wilhelmina", "Zed", "Kit" };

        public LobbyStatus Status { get; private set; }
        public string Problem { get; private set; } = "";
        public string Code { get; private set; } = "";
        public bool IsHost { get; private set; }
        public int MostPlayers => 8;
        public IReadOnlyList<LobbyPlayer> Players => _players;
        public event Action Changed;
        public Style Style { get; set; }
        public Loadout Loadout { get; set; }

        private readonly List<LobbyPlayer> _players = new List<LobbyPlayer>();
        private string _name;

        [MenuItem("Rigger Run/Pretend to Be Online", true)]
        private static bool CanUse() => Application.isPlaying;

        [MenuItem("Rigger Run/Pretend to Be Online")]
        private static void Use() => UnityEngine.Object.FindAnyObjectByType<Menus>().Lobby = new PretendLobby();

        public void Host(string name) => Connect(name, true, "KRTWP");
        public void Join(string code, string name) => Connect(name, false, code);

        private void Connect(string name, bool host, string code)
        {
            (_name, IsHost, Code) = (name, host, code);
            Set(LobbyStatus.Connecting);
        }

        /// <summary>The connection works, and this many are in the room.</summary>
        public void Arrive(int players)
        {
            _players.Clear();
            for (int i = 0; i < players; i++)
            {
                bool you = i == (IsHost ? 0 : 1);
                _players.Add(new LobbyPlayer { Id = i.ToString(), Name = you ? _name : Names[i % Names.Length], Colour = i, IsHost = i == 0, IsYou = you, PingMs = you ? 0 : 38 + i * 45, Style = you ? Style : Style.Of(Names[i % Names.Length]) });
            }
            Set(LobbyStatus.Waiting);
        }

        public void Fail(string why)
        {
            Problem = why;
            Set(LobbyStatus.Failed);
        }

        public void Begin() => Set(LobbyStatus.Racing);

        public void Leave()
        {
            _players.Clear();
            Set(LobbyStatus.Offline);
        }

        private void Set(LobbyStatus status)
        {
            Status = status;
            Changed?.Invoke();
        }
    }
}
