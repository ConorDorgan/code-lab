using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>Someone's place in a room, or an empty one.</summary>
    public sealed class LobbySlot : MonoBehaviour
    {
        public GameObject Taken, Empty, Host, You;
        /// <summary>Lit while they talk.</summary>
        public CanvasGroup Mic;
        public TMP_Text Name, Ping;
        public UnityEngine.UI.Image Colour, Signal;

        private ushort _id;
        private bool _isYou;

        private void Update()
        {
            bool talks = _id != 0 && Voices.Here && Voices.Here.IsTalking(_id, _isYou);
            Mic.alpha = Mathf.MoveTowards(Mic.alpha, talks ? 1 : 0, Time.unscaledDeltaTime * 7);
        }

        public void Show(LobbyPlayer player)
        {
            _isYou = player != null && player.IsYou;
            if (player == null || !ushort.TryParse(player.Id, out _id)) _id = 0;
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
}
