using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A line of the scorecard: a course and its time, or a player and how they did.</summary>
    public sealed class ScoreRow : MonoBehaviour
    {
        public TMP_Text Place, Name, Time;
        public UnityEngine.UI.Image Back, Badge;
        public Arrive Arrive;

        public void Show(int place, string who, string time, Color back, Color badge, float wait)
        {
            Place.text = place.ToString();
            Name.text = who;
            Time.text = time;
            Back.color = back;
            Badge.color = badge;
            Arrive.Delay = wait;
            gameObject.SetActive(true);
        }
    }
}
