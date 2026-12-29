using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>Someone's place in a room, or an empty one.</summary>
    public sealed class LobbySlot : MonoBehaviour
    {
        public GameObject Taken, Empty, Host, You;
        public TMP_Text Name, Ping;
        public UnityEngine.UI.Image Colour, Signal;

        public void Show(LobbyPlayer player)
        {
            Taken.SetActive(player != null);
            Empty.SetActive(player == null);
            if (player == null) return;
            Name.text = player.Name;
            Colour.color = RunnerColours.Get(player.Colour);
            Host.SetActive(player.IsHost);
            You.SetActive(player.IsYou);
            bool shown = !player.IsYou && player.PingMs > 0;
            Ping.text = shown ? $"{player.PingMs} ms" : "";
            Signal.gameObject.SetActive(shown);
            Signal.color = Ping.color = ColorUtility.TryParseHtmlString(player.PingMs < 120 ? "#3ecf5a" : player.PingMs < 250 ? "#ffd11f" : "#ff5a4d", out var c) ? c : Color.white;
        }
    }

    /// <summary>What someone's shirt, place in the room and mark on the course are coloured. The same ones as the browser version.</summary>
    public static class RunnerColours
    {
        private static readonly string[] All = { "#e6194b", "#3cb44b", "#ffe119", "#4363d8", "#f58231", "#911eb4", "#46f0f0", "#f032e6" };

        public static int Count => All.Length;
        public static Color Get(int which) => ColorUtility.TryParseHtmlString(All[((which % All.Length) + All.Length) % All.Length], out var c) ? c : Color.white;
    }

    /// <summary>How someone did in a race. Seconds is null if they didn't finish.</summary>
    public sealed class Standing
    {
        public string Name;
        public int Colour;
        public float? Seconds;
        public bool IsYou;
    }
}
