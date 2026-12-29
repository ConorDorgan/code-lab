using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FootRace
{
    /// <summary>
    /// The front page, Match Setup, pause and finish. Match Setup follows Super Battle Golf's: a Courses tab with two lists to drag
    /// between, and a Rules tab with item chances. The layout is made by Editor/MenuBuilder.cs.
    /// </summary>
    public sealed class Menus : MonoBehaviour
    {
        [Header("Front page")]
        public GameObject Front;
        public UnityEngine.UI.Button Host, Quit;

        [Header("Match Setup")]
        public GameObject Setup;
        public GameObject CoursesPage, RulesPage;
        public UnityEngine.UI.Button CoursesTab, RulesTab, Begin, Leave;
        public TMP_Text Summary;

        [Header("Courses tab")]
        public RectTransform Waiting;
        public RectTransform Playing, Gap;
        public CourseRow CourseRow;
        public TMP_Text PlayingTitle;
        public UnityEngine.UI.Button AddAll, RemoveAll, RandomOrder;
        public Color[] Difficulties = new Color[0]; // easy, medium, hard

        [Header("Rules tab")]
        public RectTransform RuleList;
        public RectTransform ItemList;
        public SettingRow RuleRow, ItemRow;
        public UnityEngine.UI.Button FirstPlace, LastPlace, Reset;

        [Header("Pause")]
        public GameObject Pause;
        public TMP_Text PauseTitle, PauseRules;
        public UnityEngine.UI.Button CarryOn, PauseAgain, End;

        [Header("Finish")]
        public GameObject Finish;
        public GameObject Scorecard;
        public TMP_Text Result, Scores;
        public UnityEngine.UI.Button Again, Next, Back;

        [Header("All of them")]
        public UnityEngine.UI.Button[] Mutes = new UnityEngine.UI.Button[0], Shakes = new UnityEngine.UI.Button[0], Flashes = new UnityEngine.UI.Button[0];
        public Color TabOn, TabOff;

        /// <summary>What the buttons do. Game fills these in.</summary>
        public sealed class Actions
        {
            public Action Begin, CarryOn, Again, Next, Leave, Changed;
            public Action<string> Try;
            public Func<bool> Mute;
            /// <summary>Gives the button's words, after changing the setting if told to.</summary>
            public Func<bool, string> Shake, Flashes;
        }

        public bool IsOpen => Front.activeSelf || Setup.activeSelf || Pause.activeSelf || Finish.activeSelf;

        private readonly List<(SettingRow Row, Dial Dial)> _rules = new List<(SettingRow, Dial)>();
        private readonly List<(SettingRow Row, ItemDef Item)> _items = new List<(SettingRow, ItemDef)>();
        private readonly List<CourseRow> _rows = new List<CourseRow>();
        private IReadOnlyList<SectionDef> _library;
        private MatchSetup _setup;
        private Actions _do;
        private bool _last;      // showing chances for last place
        private bool _overPlaying;

        public void Fill(IReadOnlyList<SectionDef> library, MatchSetup setup, IReadOnlyList<Texture2D> icons, Actions actions)
        {
            _library = library;
            _setup = setup;
            _do = actions;

            Host.onClick.AddListener(ShowSetup);
            Quit.onClick.AddListener(Application.Quit);
            Leave.onClick.AddListener(ShowFront);
            Begin.onClick.AddListener(() => _do.Begin());
            CoursesTab.onClick.AddListener(() => Tab(false));
            RulesTab.onClick.AddListener(() => Tab(true));
            CarryOn.onClick.AddListener(() => _do.CarryOn());
            PauseAgain.onClick.AddListener(() => _do.Again());
            Again.onClick.AddListener(() => _do.Again());
            Next.onClick.AddListener(() => _do.Next());
            End.onClick.AddListener(() => _do.Leave());
            Back.onClick.AddListener(() => _do.Leave());
            foreach (var mute in Mutes)
                mute.onClick.AddListener(() =>
                {
                    string words = _do.Mute() ? "Sound off" : "Sound on";
                    foreach (var m in Mutes) Words(m, words);
                });

            Cycle(Shakes, _do.Shake);
            Cycle(Flashes, _do.Flashes);

            AddAll.onClick.AddListener(() => Change(() => _setup.Courses.AddRange(_library.Select(s => s.Id).Except(_setup.Courses).ToList())));
            RemoveAll.onClick.AddListener(() => Change(() => _setup.Courses.Clear()));
            RandomOrder.onClick.AddListener(() => Change(() => _setup.RandomOrder = !_setup.RandomOrder));
            Reset.onClick.AddListener(() => Change(() => _setup.Changes.Clear(), false));
            FirstPlace.onClick.AddListener(() => { _last = false; Refresh(); });
            LastPlace.onClick.AddListener(() => { _last = true; Refresh(); });

            foreach (var dial in MatchSetup.Dials)
            {
                var row = Instantiate(RuleRow, RuleList);
                row.Set(dial.Name, dial.Low, dial.High, dial.Step, dial.IsSwitch, null, v => Change(() => _setup[dial] = v, false));
                _rules.Add((row, dial));
            }
            foreach (var item in ItemCatalog.All)
            {
                var row = Instantiate(ItemRow, ItemList);
                row.Set(item.Name, 0, MatchSetup.MostWeight, 1, false, icons.FirstOrDefault(i => i.name == item.Id), v => Change(() => _setup.SetWeight(item, _last, v), false));
                _items.Add((row, item));
            }
            Tab(false);
            ListCourses();
            Refresh();
        }

        private static void Cycle(UnityEngine.UI.Button[] buttons, Func<bool, string> words)
        {
            void Show(bool next)
            {
                string now = words(next);
                foreach (var b in buttons) Words(b, now);
            }
            foreach (var b in buttons) b.onClick.AddListener(() => Show(true));
            Show(false);
        }

        // ---------- Screens ----------

        public void Close() => Only(null);
        public void ShowFront() => Only(Front);
        public void ShowSetup() => Only(Setup);

        /// <summary>match is null when trying a course on its own.</summary>
        public void ShowPause(string course, MatchRun match)
        {
            PauseTitle.text = match == null ? course : $"Course {match.At + 1} of {match.Courses.Count}: {course}";
            var rules = _setup.CustomRules();
            PauseRules.text = rules.Count == 0 ? "Usual rules" : "Custom rules\n" + string.Join("\n", rules);
            Words(End, match == null ? "Back to setup" : "End match");
            Only(Pause);
        }

        public void ShowFinish(float seconds, MatchRun match)
        {
            bool over = match != null && match.IsOver;
            Result.text = over ? $"Match finished in {Clock(match.Total)}" : $"Finished in {Clock(seconds)}";
            Scorecard.SetActive(match != null);
            if (match != null) ((RectTransform)Scorecard.transform).sizeDelta = new Vector2(480, 120 + match.Courses.Count * 34);
            if (match != null) Scores.text = string.Join("\n", match.Courses.Select((c, i) => $"{i + 1}. {c.Name}<pos=78%>{(i < match.Times.Count ? Clock(match.Times[i]) : "-")}"));
            Next.gameObject.SetActive(match != null && !over);
            Again.gameObject.SetActive(match == null || over);
            Words(Again, over ? "Play again" : "Run it again");
            Only(Finish);
        }

        private void Only(GameObject shown)
        {
            foreach (var screen in new[] { Front, Setup, Pause, Finish }) screen.SetActive(screen == shown);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null); // or Space presses the last button again
        }

        private static string Clock(float seconds) => seconds < 60 ? $"{Hud.Seconds(seconds)} s" : $"{(int)(seconds / 60)}:{(Mathf.Floor(seconds % 60 * 10) / 10).ToString("00.0", System.Globalization.CultureInfo.InvariantCulture)}";
        private static void Words(UnityEngine.UI.Button button, string words) => button.GetComponentInChildren<TMP_Text>(true).text = words;

        // ---------- Match Setup ----------

        private void Tab(bool rules)
        {
            CoursesPage.SetActive(!rules);
            RulesPage.SetActive(rules);
            Light(CoursesTab, !rules);
            Light(RulesTab, rules);
        }

        private void Light(UnityEngine.UI.Button button, bool on) => button.targetGraphic.color = on ? TabOn : TabOff;

        private void Change(Action change, bool courses = true)
        {
            change();
            if (courses) ListCourses();
            Refresh();
            _do.Changed();
        }

        private void Refresh()
        {
            foreach (var (row, dial) in _rules) row.Show(_setup[dial], dial.Describe(_setup[dial]), _setup.IsCustom(dial));
            foreach (var (row, item) in _items) row.Show(_setup.Weight(item, _last), $"{_setup.Chance(item, _last) * 100:0.0}%", _setup.IsCustom(item, _last));
            Light(FirstPlace, !_last);
            Light(LastPlace, _last);
            Light(RandomOrder, _setup.RandomOrder);
            Words(RandomOrder, _setup.RandomOrder ? "Random order: on" : "Random order: off");
            Reset.interactable = _setup.HasCustomRules;
            int count = _setup.Courses.Count;
            PlayingTitle.text = $"Playing ({count})";
            Begin.interactable = count > 0;
            Summary.text = count == 0 ? "Add a course to start." : $"{count} {(count == 1 ? "course" : "courses")}, {(_setup.HasCustomRules ? "custom rules" : "usual rules")}. Playing solo for now.";
        }

        // ---------- Courses ----------

        private void ListCourses()
        {
            Gap.gameObject.SetActive(false);
            Gap.SetParent(CoursesPage.transform, false);
            foreach (var row in _rows)
            {
                row.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(row.gameObject);
            }
            _rows.Clear();
            for (int i = 0; i < _setup.Courses.Count; i++) AddRow(_library.First(s => s.Id == _setup.Courses[i]), i + 1);
            foreach (var course in _library)
                if (!_setup.Courses.Contains(course.Id)) AddRow(course, 0);
        }

        private void AddRow(SectionDef course, int place)
        {
            var row = Instantiate(CourseRow, place > 0 ? Playing : Waiting);
            _rows.Add(row);
            row.Show(course, place, Difficulties[Mathf.Clamp(course.Difficulty, 1, Difficulties.Length) - 1],
                id => Change(() => { if (!_setup.Courses.Remove(id)) _setup.Courses.Add(id); }), id => _do.Try(id), Dragged, Dropped);
        }

        private void Dragged(CourseRow row, Vector2 at)
        {
            var body = (RectTransform)row.transform;
            if (body.parent != CoursesPage.transform)
            {
                Gap.gameObject.SetActive(true);
                body.SetParent(CoursesPage.transform, true);
                body.SetAsLastSibling();
            }
            body.position = at;
            var view = (RectTransform)Playing.parent;
            _overPlaying = RectTransformUtility.ScreenPointToLocalPointInRectangle(view, at, null, out var spot) && spot.x > view.rect.xMin && spot.x < view.rect.xMax;
            // A gap opens where it would land. The other list is always in the usual order.
            Gap.SetParent(_overPlaying ? Playing : Waiting, false);
            Gap.SetAsLastSibling();
            if (!_overPlaying) return;
            int place = Rows().Count(r => r.position.y > at.y);
            Gap.SetSiblingIndex(place);
        }

        private IEnumerable<Transform> Rows() => Playing.Cast<Transform>().Where(r => r != Gap && r.gameObject.activeSelf);

        private void Dropped(CourseRow row)
        {
            int place = _overPlaying ? Gap.GetSiblingIndex() : 0;
            string id = row.Id;
            Change(() => { if (_overPlaying) _setup.Put(id, place); else _setup.Courses.Remove(id); });
        }
    }
}
