using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    // The end of a course: the time counts up, then the scorecard comes in a line at a time. The buttons work straight away, so nobody has to wait for it.
    public sealed partial class Menus
    {
        private const float CountTime = 0.9f, RowGap = 0.09f, FirstRow = 0.35f;

        [Header("Finish")]
        public GameObject Finish;
        public TMP_Text Result, ResultTime, Best;
        public GameObject BestBadge, Card;
        public RectTransform CardBody, ScoreList;
        public TMP_Text CardTitle;
        public ScoreRow ScoreRow;
        public Button Again, Next, Back;
        public Color RowColour, RowNow, BadgeColour;

        private readonly List<ScoreRow> _scores = new List<ScoreRow>();
        private float _shownTime, _counted, _nextTick;
        private bool _newBest;

        private void FillFinish()
        {
            Again.onClick.AddListener(() => _do.Again());
            Next.onClick.AddListener(() => _do.Next());
            Back.onClick.AddListener(LeaveRace);
        }

        /// <summary>standings is everyone's result, best first, when racing friends. Otherwise the card lists the match's courses.</summary>
        public void ShowFinish(float seconds, MatchRun match, IReadOnlyList<Standing> standings = null)
        {
            if (standings != null && Top == Finish)
            {
                ListScores(null, standings, 0); // someone else has come in: only the list is different
                return;
            }
            bool over = match != null && match.IsOver;
            Result.text = over && match.Courses.Count > 1 ? "Match complete!" : "Finished!";
            _shownTime = over ? match.Total : seconds;
            _counted = _nextTick = 0;

            // Only the usual rules count, or fast runners would make every best time meaningless.
            string course = standings != null ? null : match?.Courses[match.At].Id ?? _trying;
            float? best = course == null ? null : Comfort.Best(course);
            _newBest = course != null && !_setup.HasCustomRules && (best == null || seconds < best);
            if (_newBest) Comfort.KeepBest(course, seconds);
            BestBadge.SetActive(false);
            Best.text = over && match.Courses.Count > 1 ? $"Last course {Clock(seconds)}" : best != null && !_newBest ? $"Your best {Clock(best.Value)}" : "";

            ListScores(match, standings, RowGap);
            Next.gameObject.SetActive(match != null && !over);
            Again.gameObject.SetActive(!IsOnline && (match == null || over));
            Words(Again, over ? "Play again" : "Run it again");
            Words(Back, IsOnline ? "Leave race" : "Match setup");
            StartWith(Finish);
            ResultTime.text = Clock(0);
            MenuButton.Heard("menu_slam");
        }

        private void ListScores(MatchRun match, IReadOnlyList<Standing> standings, float gap)
        {
            foreach (var row in _scores) Destroy(row.gameObject);
            _scores.Clear();
            void Add(string who, string time, bool now, Color badge)
            {
                var row = Instantiate(ScoreRow, ScoreList);
                row.Show(_scores.Count + 1, who, time, now ? RowNow : RowColour, badge, gap > 0 ? FirstRow + _scores.Count * gap : -1);
                _scores.Add(row);
            }
            if (standings != null)
                foreach (var s in standings) Add(s.Name, s.Seconds is float time ? Clock(time) : "Still running", s.IsYou, RunnerColours.Get(s.Colour));
            else if (match != null)
                for (int i = 0; i < match.Courses.Count; i++) Add(match.Courses[i].Name, i < match.Times.Count ? Clock(match.Times[i]) : "", i == match.At, BadgeColour);
            CardTitle.text = standings != null ? "Results" : "Scorecard";
            Card.SetActive(_scores.Count > 0);
            CardBody.sizeDelta = new Vector2(CardBody.sizeDelta.x, Mathf.Min(840, 164 + _scores.Count * 58));
        }

        /// <summary>The course being tried out on its own, for its best time.</summary>
        public void Trying(string course) => _trying = course;
        private string _trying;

        private void UpdateFinish(float dt)
        {
            if (_counted >= 1) return;
            _counted = Mathf.Min(1, _counted + Mathf.Min(dt, 0.05f) / CountTime);
            float k = 1 - _counted;
            ResultTime.text = Clock(_shownTime * (1 - k * k * k));
            if (_counted < 1)
            {
                if (_counted < _nextTick) return;
                _nextTick += 0.07f;
                MenuButton.Heard("menu_tally");
                return;
            }
            MenuButton.Heard(_newBest ? "upgrade_pick" : "menu_press");
            BestBadge.SetActive(_newBest);
        }
    }
}
