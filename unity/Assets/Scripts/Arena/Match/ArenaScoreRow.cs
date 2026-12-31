using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>Someone's line on the arena's scoreboard.</summary>
    public sealed class ArenaScoreRow : MonoBehaviour
    {
        public TMP_Text Place, Name, Score, Kills, Deaths, Assists;
        public UnityEngine.UI.Image Back, Badge;
        public Color Usual, You;

        private Fighter _who;
        private int _place = -1, _score = int.MinValue, _kills = -1, _deaths = -1, _assists = -1;

        /// <summary>Can be called every frame: only what's changed is written again.</summary>
        public void Show(Fighter f, int place, bool isYou)
        {
            if (f != _who)
            {
                _who = f;
                Name.text = f.Name;
                Badge.color = FighterView.ColourOf(f);
                Back.color = isYou ? You : Usual;
            }
            Set(Place, ref _place, place);
            Set(Score, ref _score, f.Score);
            Set(Kills, ref _kills, f.Kills);
            Set(Deaths, ref _deaths, f.Deaths);
            Set(Assists, ref _assists, f.Assists);
        }

        private static void Set(TMP_Text text, ref int shown, int now)
        {
            if (shown == now) return;
            text.SetText("{0}", shown = now);
        }
    }
}
