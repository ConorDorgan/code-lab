using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>One line of the running order: place, who, and how far in front of or behind the player they are.</summary>
    public sealed class StandingRow : MonoBehaviour
    {
        public TMP_Text Place, Name, Gap;
        public RacerMark Mark;
        public UnityEngine.UI.Graphic Face;
        public Color Usual, Yours, Ink, InkYours, Ahead, Behind;

        private const int Nothing = int.MinValue;
        private int _id = -1, _gap = Nothing;
        private bool _done, _out;

        /// <summary>yours is how far along the course the player is.</summary>
        public void Show(Standing who, double yours)
        {
            Mark.Show(who);
            if (_id != who.Id)
            {
                _id = who.Id;
                _gap = Nothing;
                Name.richText = false; // someone else chose it
                Name.text = who.IsYou ? "You" : who.Name;
                Face.color = who.IsYou ? Yours : Usual;
                Place.color = Name.color = who.IsYou ? InkYours : Ink;
            }
            bool done = who.Time != null;
            int gap = done ? Mathf.RoundToInt(who.Time.Value * 10) : who.IsYou || who.Out ? 0 : Mathf.RoundToInt((float)(who.Z - yours));
            if (gap == _gap && done == _done && who.Out == _out) return;
            (_gap, _done, _out) = (gap, done, who.Out);
            Gap.text = done ? Hud.Seconds(who.Time.Value) + " s" : who.Out ? "Out" : who.IsYou ? "" : gap > 0 ? "+" + gap + " m" : gap < 0 ? "-" + -gap + " m" : "Level";
            Gap.color = who.IsYou ? InkYours : done || who.Out || gap == 0 ? Ink : gap > 0 ? Ahead : Behind;
        }
    }
}
