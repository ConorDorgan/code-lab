using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FootRace
{
    /// <summary>The clock, health, what's in hand, crosshair, messages, course list and finish. The layout is made by Editor/HudBuilder.cs.</summary>
    public sealed class Hud : MonoBehaviour
    {
        public GameObject Race, Menu, Finish, Hint;
        public TMP_Text Course, Clock, Health, Result;
        public RectTransform HealthBar;
        public UnityEngine.UI.Button Resume, Again, Next, Back, Mute, CourseButton;

        [Header("What's in hand")]
        public GameObject Item;
        public TMP_Text ItemText;
        public UnityEngine.UI.RawImage ItemIcon;
        public Texture2D[] Icons = new Texture2D[0];

        [Header("Messages and hits")]
        public GameObject NotePanel;
        public TMP_Text NoteText;
        public CanvasGroup Hurt, HitMark;

        [Header("Aiming")]
        public RectTransform Cross;
        public RectTransform[] Ticks = new RectTransform[0]; // up, down, left, right
        public GameObject Scope;
        public RectTransform ScopeLeft, ScopeRight, Lock;

        private const float NoteTime = 3.5f, HurtTime = 0.35f, HurtGap = 0.34f, SmallestLock = 34;

        /// <summary>Is the view through a scope?</summary>
        public bool Scoped { get; private set; }

        public Transform[] Columns = new Transform[0]; // easy, medium, hard

        private int _tenths = -1, _health = -1;
        private float _noteLeft, _flashed = -1, _markLeft, _markTime = 1;
        private string _item;

        public void Fill(IReadOnlyList<SectionDef> courses, Action<int> play, Action resume, Action again, Action next, Func<bool> mute)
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
            Mute.onClick.AddListener(() => Mute.GetComponentInChildren<TMP_Text>().text = mute() ? "Sound off" : "Sound on");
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

        // ---------- Messages and hits ----------

        public void Note(string title, string text)
        {
            NoteText.text = text.Length > 0 ? $"<size=130%>{title}</size>\n{text}" : $"<size=130%>{title}</size>";
            _noteLeft = NoteTime;
        }

        /// <summary>Reddens the edges of the screen, at most three times a second.</summary>
        public void Flash()
        {
            if (Time.unscaledTime - _flashed >= HurtGap) _flashed = Time.unscaledTime;
        }

        public void Mark(bool finished)
        {
            _markLeft = _markTime = finished ? 0.6f : 0.3f;
            HitMark.transform.localScale = Vector3.one * (finished ? 1.5f : 1);
        }

        /// <summary>Forgets messages from the last course.</summary>
        public void Clear() => _noteLeft = _markLeft = 0;

        // ---------- What's in hand, and aiming ----------

        /// <summary>Call after the camera has moved.</summary>
        public void DrawRace(FootRace.Race race, Camera camera, float dt)
        {
            _noteLeft -= dt;
            _markLeft -= dt;
            Scoped = race.Aim.Scoped;
            NotePanel.SetActive(_noteLeft > 0 && !Scoped);
            Hurt.alpha = _flashed < 0 ? 0 : 0.55f * Mathf.Clamp01(1 - (Time.unscaledTime - _flashed) / HurtTime);
            HitMark.alpha = Mathf.Clamp01(_markLeft / _markTime * 1.4f);
            ShowItem(race.Hands);
            DrawAim(race, camera);
        }

        private void ShowItem(Hands hands)
        {
            var held = hands.InHand;
            Item.SetActive(held != null);
            string text = held == null ? null : Describe(held) + (hands.Pocket.Count > 0 ? " Q: " + string.Join(", ", hands.Pocket.Select(c => c.Item.Name)) : "");
            if (text == _item) return;
            _item = text;
            if (held == null) return;
            ItemText.text = text;
            ItemIcon.texture = Icons.FirstOrDefault(i => i.name == held.Item.Id);
        }

        private static string Describe(Carried held)
        {
            string Count(string one, string many) => $"{held.Uses} {(held.Uses == 1 ? one : many)}";
            switch (held.Item.Id)
            {
                case "bow": return Count("arrow", "arrows") + "\nLeft click to shoot, right click to aim.";
                case "pistol": return "Pistol, " + Count("shot", "shots") + "\nLeft click to shoot, right click to aim.";
                case "sniper": return "Sniper, " + Count("shot", "shots") + "\nLeft click to shoot, right click to aim.";
                case "rope_spear": return Count("rope spear", "rope spears") + "\nHold right click to lock on, left click to throw.";
                default: return held.Item.Name + "\nLeft click to use.";
            }
        }

        private void DrawAim(FootRace.Race race, Camera camera)
        {
            var size = ((RectTransform)transform).rect.size;
            var w = race.Aim.Weapon ?? race.Hands.Weapon;
            Cross.gameObject.SetActive(!Scoped && !race.You.Gone);
            // The gap shows how far off a shot can go.
            float spread = w == null ? 0 : Mathf.Lerp(w.HipSpread, w.AimedSpread, race.Aim.Blend), view = Half(camera.fieldOfView);
            float gap = Half(spread * 2) / view * size.y / 2 + (w == null ? 0 : 9 - 5 * race.Aim.Blend) * 2;
            foreach (var tick in Ticks) tick.gameObject.SetActive(w != null);
            Ticks[0].anchoredPosition = Vector2.up * (gap + 12);
            Ticks[1].anchoredPosition = Vector2.down * (gap + 12);
            Ticks[2].anchoredPosition = Vector2.left * (gap + 12);
            Ticks[3].anchoredPosition = Vector2.right * (gap + 12);

            Scope.SetActive(Scoped);
            float side = Mathf.Max(0, (size.x - size.y) / 2);
            ScopeLeft.sizeDelta = ScopeRight.sizeDelta = new Vector2(side, 0);

            var target = race.Hands.Lock;
            Lock.gameObject.SetActive(target != null);
            if (target == null) return;
            var at = CourseView.ToUnity(WeaponRules.Middle(target.Body));
            var seen = camera.WorldToViewportPoint(at);
            Lock.anchoredPosition = new Vector2((seen.x - 0.5f) * size.x, (seen.y - 0.5f) * size.y);
            Lock.sizeDelta = Vector2.one * (Mathf.Max(SmallestLock, 2 / (seen.z * view) * size.y / 2) * (1 + 0.06f * Mathf.Sin(Time.time * 6)));
        }

        private static float Half(float degrees) => Mathf.Tan(degrees * Mathf.PI / 360);

        private static string Seconds(float s) => s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        private void Only(GameObject shown)
        {
            if (shown.activeSelf) return;
            foreach (var screen in new[] { Race, Menu, Finish }) screen.SetActive(screen == shown);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null); // or Space presses the last button again
        }
    }
}
