using System;
using System.Collections.Generic;
using FootRace.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FootRace
{
    /// <summary>The clock, health, course list and finish. The layout is made by Editor/HudBuilder.cs.</summary>
    public sealed class Hud : MonoBehaviour
    {
        public GameObject Race, Menu, Finish, Hint;
        public TMP_Text Course, Clock, Health, Result;
        public RectTransform HealthBar;
        public UnityEngine.UI.Button Resume, Again, Next, Back, CourseButton;
        public Transform[] Columns = new Transform[0]; // easy, medium, hard

        private int _tenths = -1, _health = -1;

        public void Fill(IReadOnlyList<SectionDef> courses, Action<int> play, Action resume, Action again, Action next)
        {
            for (int i = 0; i < courses.Count; i++)
            {
                int index = i;
                var button = Instantiate(CourseButton, Columns[Mathf.Clamp(courses[i].Difficulty, 1, Columns.Length) - 1]);
                button.name = courses[i].Id;
                button.GetComponentInChildren<TMP_Text>().text = courses[i].Name;
                button.onClick.AddListener(() => play(index));
                button.gameObject.SetActive(true);
            }
            Resume.onClick.AddListener(() => resume());
            Again.onClick.AddListener(() => again());
            Next.onClick.AddListener(() => next());
            Back.onClick.AddListener(() => { Only(Menu); Resume.gameObject.SetActive(false); });
        }

        public void ShowCourse(string title, bool last)
        {
            Course.text = title;
            Next.GetComponentInChildren<TMP_Text>().text = last ? "First course" : "Next course";
        }

        public void ShowMenu(bool canResume)
        {
            Only(Menu);
            Resume.gameObject.SetActive(canResume);
        }

        public void ShowRace() => Only(Race);

        public void ShowFinish(float seconds)
        {
            Result.text = $"Finished in {Seconds(seconds)} seconds";
            Only(Finish);
        }

        public void Show(float seconds, float health, float most, bool hint)
        {
            int tenths = Mathf.RoundToInt(seconds * 10), whole = Mathf.CeilToInt(health);
            if (tenths != _tenths) Clock.text = Seconds(seconds);
            if (whole != _health) Health.text = $"Health {whole}";
            _tenths = tenths;
            _health = whole;
            HealthBar.anchorMax = new Vector2(health / most, 1);
            Hint.SetActive(hint);
        }

        private static string Seconds(float s) => s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        private void Only(GameObject shown)
        {
            if (shown.activeSelf) return;
            foreach (var screen in new[] { Race, Menu, Finish }) screen.SetActive(screen == shown);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null); // or Space presses the last button again
        }
    }
}
