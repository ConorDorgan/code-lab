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
            bool over = match != null && match.IsOver;
            Result.text = over && match.Courses.Count > 1 ? "Match complete!" : "Finished!";
            _shownTime = over ? match.Total : seconds;
            _counted = _nextTick = 0;

            // Only the usual rules count, or fast runners would make every best time meaningless.
            string course = match?.Courses[match.At].Id ?? _trying;
            float? best = course == null ? null : Comfort.Best(course);
            _newBest = course != null && !_setup.HasCustomRules && (best == null || seconds < best);
            if (_newBest) Comfort.KeepBest(course, seconds);
            BestBadge.SetActive(false);
            Best.text = over && match.Courses.Count > 1 ? $"Last course {Clock(seconds)}" : best != null && !_newBest ? $"Your best {Clock(best.Value)}" : "";

            foreach (var row in _scores) Destroy(row.gameObject);
            _scores.Clear();
            if (standings != null)
                for (int i = 0; i < standings.Count; i++)
                    Score(i + 1, standings[i].Name, standings[i].Seconds is float s ? Clock(s) : "Still running", standings[i].IsYou, RunnerColours.Get(standings[i].Colour));
            else if (match != null)
                for (int i = 0; i < match.Courses.Count; i++)
                    Score(i + 1, match.Courses[i].Name, i < match.Times.Count ? Clock(match.Times[i]) : "", i == match.At, BadgeColour);
            CardTitle.text = standings != null ? "Results" : "Scorecard";
            Card.SetActive(_scores.Count > 0);
            CardBody.sizeDelta = new Vector2(CardBody.sizeDelta.x, Mathf.Min(900, 150 + _scores.Count * 58));

            Next.gameObject.SetActive(match != null && !over);
            Words(Next, "Next course");
            Again.gameObject.SetActive(!IsOnline && (match == null || over));
            Words(Again, over ? "Play again" : "Run it again");
            Words(Back, IsOnline ? "Leave race" : "Match setup");
            StartWith(Finish);
            ResultTime.text = Clock(0);
            MenuButton.Heard("menu_slam");
        }

        /// <summary>The same with friends. isNew is false when someone else has just finished, which only changes the card.</summary>
        public void ShowFriendsFinish(OnlineMatch match, float? seconds, bool isNew)
        {
            bool racing = match.Now == OnlineMatch.Phase.Racing, over = match.Now == OnlineMatch.Phase.Over;
            var rows = racing ? match.Players.Where(p => !p.HasLeft).OrderBy(p => match.TimeOf(p) ?? float.MaxValue).ToList() : match.Table.ToList();
            string Words(Entrant p) => racing ? match.TimeOf(p) is float t ? Clock(t) : "Still running" : $"{(p.LastPoints > 0 ? $"+{p.LastPoints}   " : "")}{p.Points} pts";
            CardTitle.text = racing ? "Results" : over ? "Final scores" : $"After course {match.Race + 1} of {match.Courses.Count}";
            if (!isNew && _scores.Count == rows.Count)
            {
                for (int i = 0; i < rows.Count; i++) _scores[i].Show(i + 1, rows[i].Name, Words(rows[i]), rows[i].IsYou ? RowNow : RowColour, RunnerColours.Get(rows[i].Colour), 0);
                return;
            }
            int place = racing ? rows.FindIndex(p => p.IsYou) + 1 : over ? match.Table.ToList().FindIndex(p => p.IsYou) + 1 : match.You.LastPlace;
            bool all = over && match.Courses.Count > 1;
            Result.text = !all && seconds == null ? "Out of time!" : all && place == 1 ? "You win!" : all ? $"{Online.Place(place)} overall" : $"{Online.Place(place)} place!";
            _newBest = racing && seconds is float now && !match.Setup.HasCustomRules && (Comfort.Best(match.Course.Id) is float best ? now < best : true);
            if (_newBest) Comfort.KeepBest(match.Course.Id, seconds.Value);
            BestBadge.SetActive(false);
            Best.text = "";
            _shownTime = seconds ?? 0;
            _counted = racing ? 0 : 1; // it has counted up once already
            _nextTick = 0;
            foreach (var row in _scores) Destroy(row.gameObject);
            _scores.Clear();
            for (int i = 0; i < rows.Count; i++) Score(i + 1, rows[i].Name, Words(rows[i]), rows[i].IsYou, RunnerColours.Get(rows[i].Colour));
            Card.SetActive(true);
            CardBody.sizeDelta = new Vector2(CardBody.sizeDelta.x, Mathf.Min(900, 150 + rows.Count * 58));
            Next.gameObject.SetActive(over);
            Again.gameObject.SetActive(false);
            Menus.Words(Next, "Back to the room");
            Menus.Words(Back, over ? "Leave room" : "Leave race");
            StartWith(Finish);
            ResultTime.text = seconds == null ? "" : Clock(racing ? 0 : seconds.Value);
            MenuButton.Heard("menu_slam");
        }

        /// <summary>What everyone is waiting for, under the time.</summary>
        public void FinishNote(string words)
        {
            if (Top == Finish && Best.text != words) Best.text = words;
        }

        /// <summary>The course being tried out on its own, for its best time.</summary>
        public void Trying(string course) => _trying = course;
        private string _trying;

        private void Score(int place, string who, string time, bool now, Color badge)
        {
            var row = Instantiate(ScoreRow, ScoreList);
            row.Show(place, who, time, now ? RowNow : RowColour, badge, FirstRow + _scores.Count * RowGap);
            _scores.Add(row);
        }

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
