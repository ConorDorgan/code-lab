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
        public SettingRow RuleRow, ChoiceRow, ItemRow;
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
            Begin.onClick.AddListener(() => { if (IsOnline) ShowLobby(); else _do.Begin(); });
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
                var row = Instantiate(dial.Choices != null ? ChoiceRow : RuleRow, RuleList);
                if (dial.Choices is string[] choices) row.SetChoice(dial.Name, null, way => Change(() => _setup[dial] = Around((int)_setup[dial] + way, 0, choices.Length - 1), false));
                else row.Set(dial.Name, dial.Low, dial.High, dial.Step, dial.IsSwitch, null, v => Change(() => _setup[dial] = v, false));
                row.gameObject.SetActive(true);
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
            Tab(false);
            ListCourses();
            Refresh();
        }

        // ---------- Keys and gamepads ----------

        /// <summary>
        /// Says where each direction goes from everything here. Left to itself, Unity misses the switches between sliders and the buttons inside cards.
        /// </summary>
        private void Wire()
        {
            if (!EventSystemReady) return;
            var cards = Waiting.GetComponentsInChildren<CourseRow>();
            var playing = Playing.GetComponentsInChildren<CourseRow>();
            bool rules = RulesPage.activeSelf;
            var (ruleParts, itemParts) = (Parts(_rules.Select(r => r.Row)), Parts(_items.Select(r => r.Row)));
            CourseRow card = cards.FirstOrDefault(), first = playing.FirstOrDefault(), last = playing.LastOrDefault();

            if (rules)
            {
                Go(CoursesTab, right: Any(RulesTab), down: Any(Reset, ruleParts[0]));
                Go(RulesTab, left: Any(CoursesTab), down: Any(LastPlace));
                Go(Reset, up: Any(CoursesTab), right: Any(FirstPlace), down: ruleParts[0]);
                Go(FirstPlace, up: Any(CoursesTab), left: Any(Reset, ruleParts[0]), right: Any(LastPlace), down: itemParts[0]);
                Go(LastPlace, up: Any(RulesTab), left: Any(FirstPlace), down: itemParts[0]);
                Column(ruleParts, Any(Reset, CoursesTab), Leave);
                Column(itemParts, Any(FirstPlace), Any(Begin, Leave));
                Go(Leave, up: ruleParts[ruleParts.Count - 1], right: Any(Begin));
                Go(Begin, up: itemParts[itemParts.Count - 1], left: Leave);
                return;
            }
            Go(CoursesTab, right: Any(RulesTab), down: Any(AddAll, RandomOrder));
            Go(RulesTab, left: Any(CoursesTab), down: Any(RandomOrder));
            Go(AddAll, up: Any(CoursesTab), right: Any(RandomOrder), down: Any(card?.Move, Leave));
            Go(RandomOrder, up: Any(CoursesTab), left: Any(AddAll, card?.Move), right: Any(RemoveAll), down: Any(first?.Try, first?.Move, Begin, Leave));
            Go(RemoveAll, up: Any(RulesTab), left: Any(RandomOrder), down: Any(first?.Move, Leave));
            for (int i = 0; i < cards.Length; i++)
            {
                Go(cards[i].Move, up: i < CardsAcross ? Any(AddAll, CoursesTab) : cards[i - CardsAcross].Move, down: i + CardsAcross < cards.Length ? cards[i + CardsAcross].Move : Leave,
                    left: i % CardsAcross > 0 ? Any(cards[i - 1].Try, cards[i - 1].Move) : null, right: Any(cards[i].Try, Next(i)));
                Go(cards[i].Try, up: i < CardsAcross ? Any(AddAll, CoursesTab) : cards[i - CardsAcross].Try, down: i + CardsAcross < cards.Length ? cards[i + CardsAcross].Try : Leave,
                    left: cards[i].Move, right: Next(i));
            }
            UnityEngine.UI.Selectable Next(int i) => (i + 1) % CardsAcross > 0 && i + 1 < cards.Length ? cards[i + 1].Move : Any(first?.Try, first?.Move, RandomOrder);
            for (int i = 0; i < playing.Length; i++)
            {
                CourseRow row = playing[i], above = i > 0 ? playing[i - 1] : null, below = i + 1 < playing.Length ? playing[i + 1] : null;
                Go(row.Try, up: Any(above?.Try, RandomOrder), down: Any(below?.Try, Begin), left: Any(card?.Move), right: Any(row.Sooner, row.Move));
                Go(row.Sooner, up: Any(above?.Sooner, above?.Move, RandomOrder), down: Any(below?.Sooner, Begin), left: Any(row.Try, card?.Move), right: row.Move);
                Go(row.Move, up: Any(above?.Move, RemoveAll), down: Any(below?.Move, Begin), left: Any(row.Sooner, row.Try, card?.Move));
            }
            Go(Leave, up: Any(cards.LastOrDefault()?.Move, first?.Move, CoursesTab), right: Any(Begin));
            Go(Begin, up: Any(last?.Move, RandomOrder), left: Leave);
        }

        private const int CardsAcross = 3; // as MenuBuilder lays them out
        private static bool EventSystemReady => UnityEngine.EventSystems.EventSystem.current;

        private static List<UnityEngine.UI.Selectable> Parts(IEnumerable<SettingRow> rows) =>
            rows.Select(r => r.Main).ToList();

        private static void Column(List<UnityEngine.UI.Selectable> parts, UnityEngine.UI.Selectable above, UnityEngine.UI.Selectable below)
        {
            for (int i = 0; i < parts.Count; i++) Go(parts[i], i > 0 ? parts[i - 1] : above, i + 1 < parts.Count ? parts[i + 1] : below);
        }

        /// <summary>The first of these that's there and can be pressed.</summary>
        private static UnityEngine.UI.Selectable Any(params UnityEngine.UI.Selectable[] choices) => choices.FirstOrDefault(c => c && c.gameObject.activeSelf && c.interactable);

        private static void Go(UnityEngine.UI.Selectable from, UnityEngine.UI.Selectable up = null, UnityEngine.UI.Selectable down = null, UnityEngine.UI.Selectable left = null, UnityEngine.UI.Selectable right = null) =>
            from.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };

        /// <summary>Match Setup with the title behind it, so Back always leads somewhere.</summary>
        public void ShowSetup()
        {
            if (!_open.Contains(Front) || _open.Contains(Pause) || _open.Contains(Finish))
            {
                _open.Clear();
                _open.Add(Front);
                if (IsOnline) _open.Add(LobbyScreen);
                _open.Add(PlayScreen);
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
            if (_rows.Count > 0) Wire();
        }

        private void Light(Button button, bool on)
        {
            var (face, ink) = on ? (TabOn, TabInkOn) : (TabOff, TabInkOff);
            button.targetGraphic.color = face;
            button.transform.Find("Edge").GetComponent<UnityEngine.UI.Image>().color = new Color(face.r * 0.58f, face.g * 0.58f, face.b * 0.58f);
            foreach (Transform part in button.targetGraphic.transform)
                if (part.name != "Shine" && part.TryGetComponent(out UnityEngine.UI.Image icon)) icon.color = ink;
            foreach (var text in button.GetComponentsInChildren<TMP_Text>(true)) text.color = ink;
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
            foreach (var (row, dial) in _rules)
            {
                if (dial.Choices != null) row.ShowChoice(dial.Describe(_setup[dial]), _setup.IsCustom(dial));
                else row.Show(_setup[dial], dial.Describe(_setup[dial]), _setup.IsCustom(dial));
            }
            foreach (var (row, item) in _items) row.Show(_setup.Weight(item, _last), $"{_setup.Chance(item, _last) * 100:0.0}%", _setup.IsCustom(item, _last));
            Light(FirstPlace, !_last);
            Light(LastPlace, _last);
            Light(RandomOrder, _setup.RandomOrder);
            Words(RandomOrder, _setup.RandomOrder ? "Shuffled" : "Shuffle");
            Reset.interactable = _setup.HasCustomRules;
            int count = _setup.Courses.Count;
            PlayingTitle.text = count == 0 ? "Running order" : $"Running order <color=#ffd11f>{count}</color>";
            PlayingEmpty.SetActive(count == 0);
            Begin.interactable = count > 0;
            RemoveAll.interactable = count > 0;
            AddAll.interactable = count < _library.Count;
            Summary.text = count == 0 ? "Pick at least one course to race on." : $"{count} {(count == 1 ? "course" : "courses")}{(_setup.RandomOrder ? ", shuffled" : "")}  •  {(_setup.HasCustomRules ? "Your own rules" : "Usual rules")}";
            Wire();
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
