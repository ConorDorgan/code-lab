using System;
using System.Collections.Generic;

namespace FootRace
{
    public enum LobbyStatus { Offline, Connecting, Waiting, Racing, Failed,
        /// <summary>The connection to the host broke, and it's trying to get back in.</summary>
        Rejoining }

    public sealed class LobbyPlayer
    {
        public string Id, Name;
        /// <summary>Which of the runner colours they have, from 0.</summary>
        public int Colour;
        /// <summary>What their runner wears.</summary>
        public Style Style;
        /// <summary>The guns they bring to an arena.</summary>
        public Loadout Loadout;
        public bool IsHost, IsYou;
        public int PingMs;
    }

    /// <summary>A room of friends before and during a match. The menus show it, and the online code makes it work.</summary>
    public interface ILobby
    {
        LobbyStatus Status { get; }
        /// <summary>What went wrong, in words for the player, when Status is Failed.</summary>
        string Problem { get; }
        /// <summary>What friends type to join.</summary>
        string Code { get; }
        bool IsHost { get; }
        int MostPlayers { get; }
        IReadOnlyList<LobbyPlayer> Players { get; }
        /// <summary>Any of the above is different.</summary>
        event Action Changed;

        /// <summary>What this player's runner wears. It can change at any time, and the others see it from the next match.</summary>
        Style Style { get; set; }
        /// <summary>The guns you bring to an arena.</summary>
        Loadout Loadout { get; set; }

        void Host(string name);
        void Join(string code, string name);
        /// <summary>The host starts the match with the setup they chose.</summary>
        void Begin();
        void Leave();
    }
}
