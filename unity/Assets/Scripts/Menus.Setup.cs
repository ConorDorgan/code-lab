using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    // Match Setup follows Super Battle Golf's: a Courses tab with two lists to drag between, and a Rules tab with pick-up chances.
    public sealed partial class Menus
    {
        [Header("Match Setup")]
        public GameObject Setup;
        public GameObject CoursesPage, RulesPage;
        public Button CoursesTab, RulesTab, Begin, Leave;
        public TMP_Text Summary;

        [Header("Courses tab")]
        public RectTransform Waiting;
        public RectTransform Playing, Gap;
        public CourseRow CourseCard, CourseRow;
        public TMP_Text PlayingTitle;
        public GameObject PlayingEmpty;
        public Button AddAll, RemoveAll, RandomOrder;
        public Texture2D[] Pictures = new Texture2D[0]; // of the courses, by id
        public Color[] Difficulties = new Color[0];     // easy, medium, hard

        [Header("Rules tab")]
        public RectTransform RuleList;
        public RectTransform ItemList;
        public SettingRow RuleRow, ItemRow;
        public Button FirstPlace, LastPlace, Reset;
        public Color TabOn, TabOff, TabInkOn, TabInkOff;

        private readonly List<(SettingRow Row, Dial Dial)> _rules = new List<(SettingRow, Dial)>();
        private readonly List<(SettingRow Row, ItemDef Item)> _items = new List<(SettingRow, ItemDef)>();
        private readonly List<CourseRow> _rows = new List<CourseRow>();
        private bool _last;      // showing chances for last place
        private bool _overPlaying;

        private void FillSetup(IReadOnlyList<Texture2D> icons)
        {
            Leave.onClick.AddListener(GoBack);
            Begin.onClick.AddListener(() => { if (IsOnline) GoBack(); else _do.Begin(); });
            CoursesTab.onClick.AddListener(() => Tab(false));
            RulesTab.onClick.AddListener(() => Tab(true));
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
                row.Icon.gameObject.SetActive(false);
                row.Label.rectTransform.anchoredPosition += Vector2.left * 52; // no picture to make room for
                _rules.Add((row, dial));
            }
            foreach (var item in ItemCatalog.All)
            {
                var row = Instantiate(ItemRow, ItemList);
                row.Set(item.Name, 0, MatchSetup.MostWeight, 1, false, icons.FirstOrDefault(i => i.name == item.Id), v => Change(() => _setup.SetWeight(item, _last, v), false));
                _items.Add((row, item));
            }
            Chain(_items.Select(r => r.Row), FirstPlace);
            Tab(false);
            ListCourses();
            Refresh();
        }

        /// <summary>Up and down go through the rows in order. Left to itself, Unity skips from one slider to the next and misses the switches.</summary>
        private void Chain(IEnumerable<SettingRow> rows, Button above)
        {
            var parts = rows.Select(r => r.Slider.gameObject.activeSelf ? (UnityEngine.UI.Selectable)r.Slider : r.Switch).ToList();
            for (int i = 0; i < parts.Count; i++)
                parts[i].navigation = new UnityEngine.UI.Navigation
                {
                    mode = UnityEngine.UI.Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? parts[i - 1] : above.interactable ? above : RulesTab,
                    selectOnDown = i + 1 < parts.Count ? parts[i + 1] : Begin
                };
        }

        /// <summary>Match Setup with the title behind it, so Back always leads somewhere.</summary>
        public void ShowSetup()
        {
            if (!_open.Contains(Front) || _open.Contains(Pause) || _open.Contains(Finish))
            {
                _open.Clear();
                _open.Add(Front);
            }
            Words(Begin, IsOnline ? "Done" : "Start match");
            Open(Setup);
            Refresh();
        }

        private void Tab(bool rules)
        {
            CoursesPage.SetActive(!rules);
            RulesPage.SetActive(rules);
            Light(CoursesTab, !rules);
            Light(RulesTab, rules);
        }

        private void Light(Button button, bool on)
        {
            button.targetGraphic.color = on ? TabOn : TabOff;
            foreach (var text in button.GetComponentsInChildren<TMP_Text>(true)) text.color = on ? TabInkOn : TabInkOff;
        }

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
            Words(RandomOrder, _setup.RandomOrder ? "Shuffled" : "Shuffle");
            Reset.interactable = _setup.HasCustomRules;
            if (_rules.Count > 0) Chain(_rules.Select(r => r.Row), Reset);
            int count = _setup.Courses.Count;
            PlayingTitle.text = count == 0 ? "Running order" : $"Running order <color=#ffd11f>{count}</color>";
            PlayingEmpty.SetActive(count == 0);
            Begin.interactable = count > 0;
            RemoveAll.interactable = count > 0;
            AddAll.interactable = count < _library.Count;
            Summary.text = count == 0 ? "Pick at least one course to race on." : $"{count} {(count == 1 ? "course" : "courses")}{(_setup.RandomOrder ? ", shuffled" : "")}  •  {(_setup.HasCustomRules ? "Your own rules" : "Usual rules")}";
        }

        // ---------- Courses ----------

        private void ListCourses()
        {
            // Rebuilding the lists loses the selected button, so find the same one again after.
            var events = UnityEngine.EventSystems.EventSystem.current;
            var chosen = events ? events.currentSelectedGameObject : null;
            var was = chosen ? chosen.GetComponentInParent<CourseRow>() : null;
            string id = was ? was.Id : null, button = chosen ? chosen.name : null;
            int place = was ? was.transform.GetSiblingIndex() : 0;
            var list = was ? was.transform.parent : null;

            Gap.gameObject.SetActive(false);
            Gap.SetParent(CoursesPage.transform, false);
            foreach (var row in _rows)
            {
                row.gameObject.SetActive(false); // Destroy waits until the end of the frame
                row.transform.SetParent(CoursesPage.transform, false);
                Destroy(row.gameObject);
            }
            _rows.Clear();
            for (int i = 0; i < _setup.Courses.Count; i++) AddRow(_library.First(s => s.Id == _setup.Courses[i]), i + 1);
            foreach (var course in _library)
                if (!_setup.Courses.Contains(course.Id)) AddRow(course, 0);

            if (id == null || Top != Setup) return;
            MenuButton.QuietUntil = Time.unscaledTime + 0.1f;
            var next = _rows.Find(r => r.Id == id && r.transform.parent == list); // moved up the order
            if (!next && list && list.childCount > 0) next = list.GetChild(Mathf.Min(place, list.childCount - 1)).GetComponent<CourseRow>(); // took its place
            var target = next ? next.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == button && b.interactable) ?? next.Move : null;
            events.SetSelectedGameObject(target ? target.gameObject : Begin.interactable ? Begin.gameObject : AddAll.gameObject);
        }

        private void AddRow(SectionDef course, int place)
        {
            var row = place > 0 ? Instantiate(CourseRow, Playing) : Instantiate(CourseCard, Waiting);
            _rows.Add(row);
            row.Show(course, place, Pictures.FirstOrDefault(p => p.name == course.Id), Difficulties, new CourseRow.Actions
            {
                Move = id => Change(() => { if (!_setup.Courses.Remove(id)) _setup.Courses.Add(id); }),
                Sooner = id => Change(() => _setup.Put(id, _setup.Courses.IndexOf(id) - 1)),
                Try = id => _do.Try(id),
                Dragged = Dragged,
                Dropped = Dropped
            });
            row.Try.gameObject.SetActive(!IsOnline);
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
            MenuButton.Heard("menu_press");
            Change(() => { if (_overPlaying) _setup.Put(id, place); else _setup.Courses.Remove(id); });
        }
    }
}
