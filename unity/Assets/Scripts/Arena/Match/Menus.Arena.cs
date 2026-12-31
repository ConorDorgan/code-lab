using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

namespace FootRace
{
    // The arenas: choosing between them and the courses, setting a game up, and how a round went.
    public sealed partial class Menus
    {
        private const int LeastBots = 3, MostBots = Arena.Most - 1, LeastRounds = 3, MostRounds = 10, ModesAcross = 3;

        [Header("Courses or arenas")]
        public GameObject PlayScreen;
        public Button PlayCourses, PlayArena, PlayBack;

        [Header("Setting up an arena game")]
        public GameObject ArenaScreen;
        public RectTransform ArenaModeList, ArenaRows;
        public ArenaCard ArenaModeCard;
        public SettingRow ArenaRow;
        public UnityEngine.UI.RawImage ArenaPicture;
        public GameObject ArenaNoPicture;
        public TMP_Text ArenaMapName, ArenaMapWords, ArenaSummary;
        public Button ArenaBack, ArenaBegin;
        public Texture2D[] ArenaPictures = new Texture2D[0]; // by the map's id, and any can be missing
        public Sprite[] ArenaIcons = new Sprite[0];

        [Header("How a round went")]
        public GameObject ArenaFinish;
        public TMP_Text ArenaResult, ArenaResultWords, ArenaPartyTitle;
        public RectTransform ArenaRoundBoard, ArenaRoundList, ArenaPartyBoard, ArenaPartyList;
        public Button ArenaNext, ArenaAgain, ArenaChange, ArenaMenu;

        private static readonly string[] Skills = { "Easy", "Normal", "Hard" };

        private readonly List<ArenaCard> _modes = new List<ArenaCard>();
        private readonly List<ScoreRow> _standings = new List<ScoreRow>();
        private ArenaSetup _arena;
        private SettingRow _mapRow, _botsRow, _skillRow, _roundsRow, _viewRow;
        private bool _lastArena;

        private Button FirstInArenaFinish => ArenaNext;

        private void FillArena()
        {
            _arena = ArenaPrefs.Setup;
            PlayCourses.onClick.AddListener(() => { _lastArena = false; ShowSetup(); });
            PlayArena.onClick.AddListener(() => { _lastArena = true; Open(ArenaScreen); });
            PlayBack.onClick.AddListener(GoBack);
            ArenaBack.onClick.AddListener(GoBack);
            ArenaBegin.onClick.AddListener(() => _do.BeginArena(_arena));
            ArenaNext.onClick.AddListener(() => _do.NextRound());
            ArenaAgain.onClick.AddListener(() => _do.Again());
            ArenaChange.onClick.AddListener(() => _do.Leave());
            ArenaMenu.onClick.AddListener(() => { _do.Leave(); ShowFront(); });

            void Card(string id, string title, string rule, string icon)
            {
                var card = Instantiate(ArenaModeCard, ArenaModeList);
                card.Set(id, title, rule, Array.Find(ArenaIcons, i => i.name == icon), picked => ChangeArena(() => _arena.Mode = picked));
                _modes.Add(card);
            }
            Card(ArenaSetup.Party, "Party Mix", "A different game every round. Points for your place add up.", "play");
            foreach (var mode in ArenaModes.All) Card(mode.Id, mode.Name, mode.Rule, mode.Icon);

            SettingRow Row(string words, string icon, Action<int> moved)
            {
                var row = Instantiate(ArenaRow, ArenaRows);
                row.gameObject.SetActive(true);
                row.SetChoice(words, Array.Find(ArenaIcons, i => i.name == icon)?.texture, way => ChangeArena(() => moved(way)));
                return row;
            }
            _mapRow = Row("Arena", "flag", way =>
            {
                int count = ArenaMaps.All.Count + 1; // and any of them
                int at = (MapAt() + 1 + way + count) % count;
                _arena.Map = at == 0 ? "" : ArenaMaps.All[at - 1].Id;
            });
            _botsRow = Row("Opponents", "friends", way => _arena.Bots = Around(_arena.Bots + way, LeastBots, MostBots));
            _skillRow = Row("Difficulty", "star", way => _arena.Skill = Around(_arena.Skill + way, 0, Skills.Length - 1));
            _roundsRow = Row("Rounds", "clock", way => _arena.Rounds = Around(_arena.Rounds + way, LeastRounds, MostRounds));
            _viewRow = Row("View", "screen", way => ArenaPrefs.FirstPerson = !ArenaPrefs.FirstPerson);
            RefreshArena();
        }

        private static int Around(int value, int low, int high) => value < low ? high : value > high ? low : value;

        /// <summary>-1 for any of them.</summary>
        private int MapAt()
        {
            for (int i = 0; i < ArenaMaps.All.Count; i++) if (ArenaMaps.All[i].Id == _arena.Map) return i;
            return -1;
        }

        private void ChangeArena(Action change)
        {
            change();
            ArenaPrefs.Setup = _arena;
            RefreshArena();
        }

        private void RefreshArena()
        {
            bool party = _arena.Mode == ArenaSetup.Party;
            foreach (var card in _modes) card.Light(card.Id == _arena.Mode);
            int at = MapAt();
            var map = at < 0 ? null : ArenaMaps.All[at];
            string called = map == null ? "Any arena" : map.Name;
            _mapRow.ShowChoice(called, false);
            _botsRow.ShowChoice(_arena.Bots.ToString(), false);
            _skillRow.ShowChoice(Skills[Mathf.Clamp(_arena.Skill, 0, Skills.Length - 1)], false);
            _roundsRow.ShowChoice(party ? _arena.Rounds.ToString() : "One at a time", false);
            _roundsRow.Usable(party);
            _viewRow.ShowChoice(ArenaPrefs.FirstPerson ? "First person" : "Third person", false);

            var picture = map == null ? null : Array.Find(ArenaPictures, p => p.name == map.Id);
            ArenaPicture.gameObject.SetActive(picture);
            if (picture) ArenaPicture.texture = picture;
            ArenaNoPicture.SetActive(!picture);
            ArenaMapName.text = called;
            ArenaMapWords.text = map == null ? "A different one each round." : map.Blurb;
            string mode = party ? $"{_arena.Rounds} rounds of anything" : ArenaModes.Get(_arena.Mode).Name;
            ArenaSummary.text = $"{mode}  •  {called}  •  {_arena.Bots} opponents";
            WireArena();
        }

        private void WireArena()
        {
            var rows = Parts(new[] { _mapRow, _botsRow, _skillRow, _roundsRow, _viewRow }).Where(r => r.interactable).ToList();
            for (int i = 0; i < _modes.Count; i++)
                Go(_modes[i].Button, up: i < ModesAcross ? null : _modes[i - ModesAcross].Button, down: i + ModesAcross < _modes.Count ? _modes[i + ModesAcross].Button : ArenaBack,
                    left: i % ModesAcross > 0 ? _modes[i - 1].Button : null, right: i % ModesAcross < ModesAcross - 1 && i + 1 < _modes.Count ? (UnityEngine.UI.Selectable)_modes[i + 1].Button : rows[Mathf.Min(i / ModesAcross, rows.Count - 1)]);
            // Left and right change a row, so up from the first one goes back to the cards.
            Column(rows, _modes[ModesAcross - 1].Button, ArenaBegin);
            Go(ArenaBack, up: _modes[_modes.Count - 1].Button, right: ArenaBegin);
            Go(ArenaBegin, up: rows[rows.Count - 1], left: ArenaBack);
        }

        /// <summary>Back from an arena, with the way there behind it.</summary>
        public void ShowArena()
        {
            _open.Clear();
            _open.Add(Front);
            _open.Add(PlayScreen);
            _lastArena = true;
            RefreshArena();
            Open(ArenaScreen);
        }

        // ---------- During and after a round ----------

        public void ShowArenaPause(Arena arena, ArenaGame game)
        {
            PauseTitle.text = arena.Rules.Name;
            PausePlace.text = RoundOf(arena, game, false);
            PauseRulesPanel.SetActive(false);
            ShowOwned(null);
            Words(End, "Leave arena");
            PauseAgain.gameObject.SetActive(true);
            StartWith(Pause);
        }

        private static string RoundOf(Arena arena, ArenaGame game, bool counted) =>
            game.IsParty ? $"Round {game.Played + (counted ? 0 : 1)} of {game.Setup.Rounds}" : arena.Map.Name;

        /// <summary>After game.Count().</summary>
        public void ShowArenaFinish(ArenaGame game)
        {
            var arena = game.Arena;
            var you = arena.You;
            int place = arena.PlaceOf(you);
            if (game.IsOver) place = game.Table.FindIndex(g => g.IsYou) + 1;
            bool teams = you.Team > 0 && !game.IsOver;
            ArenaResult.text = place == 1 ? game.IsOver ? "Party champion!" : teams ? "Your team wins!" : "You win!" : teams ? "Your team lost" : $"{Online.Place(place)} {(game.IsOver ? "overall" : "place")}";
            ArenaResultWords.text = $"{arena.Rules.Name}  •  {arena.Map.Name}{(game.IsParty ? "  •  " + RoundOf(arena, game, true) : "")}";

            foreach (var row in _standings) Destroy(row.gameObject);
            _standings.Clear();
            foreach (var f in arena.Table)
                Standing(ArenaRoundList, arena.PlaceOf(f), f.Name, $"{f.Score}   <size=75%><color=#b9c0ea>{f.Kills} / {f.Deaths}</color></size>", f == you, FighterView.ColourOf(f));
            ArenaPartyBoard.gameObject.SetActive(game.IsParty);
            ArenaPartyTitle.text = game.IsOver ? "Final points" : "Party points";
            if (game.IsParty)
                for (int i = 0; i < game.Table.Count; i++)
                {
                    var guest = game.Table[i];
                    Standing(ArenaPartyList, i + 1, guest.Name, $"<size=75%><color=#3ecf5a>+{guest.Last}</color></size>   {guest.Points}", guest.IsYou, RunnerColours.Get(guest.Colour));
                }

            Words(ArenaNext, !game.IsParty ? "Play again" : game.IsOver ? "New party" : "Next round");
            ArenaAgain.gameObject.SetActive(!game.IsParty && string.IsNullOrEmpty(game.Setup.Map)); // for the same arena, when it's a different one each time
            Go(ArenaNext, left: Any(ArenaAgain, ArenaChange));
            Go(ArenaAgain, left: ArenaChange, right: ArenaNext);
            Go(ArenaChange, left: ArenaMenu, right: Any(ArenaAgain, ArenaNext));
            Go(ArenaMenu, right: ArenaChange);
            StartWith(ArenaFinish);
            MenuButton.Heard("menu_slam");
        }

        private void Standing(RectTransform list, int place, string who, string score, bool you, Color badge)
        {
            var row = Instantiate(ScoreRow, list);
            row.Show(place, who, score, you ? RowNow : RowColour, badge, 0.15f + list.childCount * 0.05f);
            _standings.Add(row);
        }
    }
}
