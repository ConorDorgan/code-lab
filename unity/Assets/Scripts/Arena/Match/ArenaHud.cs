using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace FootRace
{
    /// <summary>
    /// What's shown during a round in an arena: the time and scores, health, the gun, the crosshair, hits both ways, who got whom, and the
    /// scoreboard. The layout is made by Arena/Match/Editor/ArenaHudBuilder.cs.
    /// </summary>
    public sealed class ArenaHud : MonoBehaviour
    {
        public CanvasGroup Panels; // everything but the aiming

        [Header("Time and scores")]
        public TMP_Text Clock;
        public TMP_Text YourScore, BestScore, BestName, Note, Mode, Goal;
        public Image YourPlate, BestPlate;
        public GameObject NoteTag;
        public Color ClockUsual, ClockLate;

        [Header("Health and gun")]
        public HealthMeter Health;
        public GameObject Gun, Spare, Endless;
        public TMP_Text GunName, GunSort, Rounds, Magazine, SpareName, ReloadWord;
        public RectTransform ReloadBar, GunPlate;
        public GameObject Reload;
        public Color RoundsUsual, RoundsLow;

        [Header("Power cards")]
        public UpgradeStrip Powers;
        public CanvasGroup Dash;
        public RectTransform DashWait;
        public TMP_Text DashText;

        [Header("Messages")]
        public KillRow[] Feed = new KillRow[0];
        public CanvasGroup Callout, Out, Told, Intro, CountIn;
        public TMP_Text CalloutText, OutText, ToldTitle, ToldText, IntroName, IntroRule, IntroPlace, CountText;
        public RectTransform ToldMove, IntroMove;
        public Image IntroIcon;
        public Sprite[] Icons = new Sprite[0];

        [Header("Being out")]
        public CanvasGroup Down;
        public TMP_Text DownWho, DownGun, DownWait, DownLoadout;
        public GameObject DownGuns;

        [Header("Scoreboard")]
        public CanvasGroup Board;
        public ArenaScoreRow[] Rows = new ArenaScoreRow[0];
        public TMP_Text BoardTitle, BoardTeams;

        [Header("Aiming and hits")]
        public CanvasGroup Hurt;
        public CanvasGroup HitMark;
        public Image[] Strokes = new Image[0];
        public RectTransform Cross;
        public CanvasGroup CrossSeen;
        public RectTransform[] Ticks = new RectTransform[0]; // up, down, left, right, as far out as shots from the hip land
        public GameObject Scope;
        public RectTransform ScopeLeft, ScopeRight;
        public CanvasGroup[] From = new CanvasGroup[0];      // arcs that point at whoever hurt you
        public TMP_Text[] Numbers = new TMP_Text[0];
        public Color HitBody, HitHead, HitOut;

        [Header("A place to be")]
        public RectTransform Spot;
        public Image SpotFace;
        public TMP_Text SpotFar;
        public Color SpotFree, SpotFought;

        private const float HurtTime = 0.35f, HurtGap = 0.34f, FromTime = 1.1f, NumberTime = 0.75f, NumberJoin = 0.12f, NumberRise = 0.7f;
        private const float CalloutTime = 1.5f, OutTime = 1.6f, ToldTime = 3, IntroTime = 3.4f, CountTime = 0.9f, FeedGap = 46, SpotEdge = 90;
        private const float CrossRate = 30, FoeWide = 0.4f;
        private const int LateFrom = 10; // seconds left

        private struct Blow { public float Age; public Vector3 At; }
        private struct Number { public float Age, Amount; public Vector3 At; public Fighter Who; public bool Head; }

        private Arena _arena;
        private Blow[] _blows;
        private Number[] _numbers;
        private Vector2 _toldRest, _introRest;
        private bool _placed;
        private float _wide;
        private float _flashed = -9, _mark = 9, _markTime = 1, _markSize = 1, _callout = 99, _out = 99, _told = 99, _intro = 99, _count = 99, _gunPop = 9;
        private int _seconds = -1, _yours = int.MinValue, _bests = int.MinValue, _rounds = -1, _changes = -1, _wait = -1, _far = -1, _shots = -1, _teams = -1, _nextBlow, _nextNumber;
        private Fighter _best;
        private string _note;
        private int _dashes = -1;
        private float _dashPop = 9;
        private Dictionary<string, Texture2D> _cards;
        private Fighter _seen;
        private Loadout _bringing;

        /// <summary>How far the last shot threw the gun back, in metres. The scope jumps with it.</summary>
        internal float ScopeKick;
        private Image[] _crossFaces;
        private Color _crossUsual;
        private bool _onFoe;
        private float _tilt; // the hit marker's, in degrees, so two in a row look like two

        /// <summary>Is there someone to shoot under the crosshair, near enough for this gun to hurt properly and with nothing in between?</summary>
        private bool OnFoe(Fighter you, GunDef gun)
        {
            var (eye, way) = _arena.Aim.Ray();
            float reach = gun.Speed > 0 ? Mathf.Min(gun.Range, gun.Speed * gun.Life) : Mathf.Min(gun.Range, gun.FallEnd);
            foreach (var f in _arena.Fighters)
            {
                if (!f.IsAlive || f.Safe || !_arena.AreFoes(you, f)) continue;
                var to = f.Middle - eye;
                float far = System.Numerics.Vector3.Dot(to, way);
                if (far < 0.5f || far > reach) continue;
                var off = way * far - to;
                if (Mathf.Abs(off.Y) < f.Tall / 2 && off.X * off.X + off.Z * off.Z < FoeWide * FoeWide && _arena.Run.Clear(eye, eye + way * (far - FoeWide))) return true;
            }
            return false;
        }

        /// <summary>Who someone is watching, now they're out for the rest of a bout.</summary>
        internal Fighter Watched;

        /// <summary>A new round. Listens to it until the next one.</summary>
        public void Begin(Arena arena, ArenaGame game, IReadOnlyList<Texture2D> cards)
        {
            _cards ??= System.Linq.Enumerable.ToDictionary(cards, c => c.name);
            _arena = arena;
            DownGuns.SetActive(arena.Rules.Brings);
            _blows = new Blow[From.Length];
            _numbers = new Number[Numbers.Length];
            for (int i = 0; i < _blows.Length; i++) { _blows[i].Age = 99; From[i].alpha = 0; }
            for (int i = 0; i < _numbers.Length; i++) { _numbers[i].Age = 99; Numbers[i].gameObject.SetActive(false); }
            foreach (var row in Feed) row.Hide();
            if (!_placed)
            {
                _placed = true;
                _toldRest = ToldMove.anchoredPosition;
                _introRest = IntroMove.anchoredPosition;
            }
            _mark = _callout = _out = _told = _count = 99;
            _flashed = -9;
            _seconds = _rounds = _changes = _wait = _far = _shots = _teams = -1;
            _yours = _bests = int.MinValue;
            _best = null;
            _note = "";
            NoteTag.SetActive(false);
            Health.Clear();
            Board.alpha = Down.alpha = 0;

            var rules = arena.Rules;
            Mode.text = BoardTitle.text = IntroName.text = rules.Name;
            Goal.text = rules.Goal ?? $"First to {arena.Mode.Limit} {rules.Point}";
            Powers.Show(arena.You.Powers, card => _cards.TryGetValue(card.Id, out var icon) ? icon : null);
            Dash.gameObject.SetActive(arena.You.Boosts.Dashes > 0);
            _dashes = -1;
            _dashPop = 9;
            Watched = _seen = null;
            IntroRule.text = rules.Rule;
            IntroPlace.text = game.IsParty ? $"Round {Mathf.Min(game.Played + 1, game.Setup.Rounds)} of {game.Setup.Rounds}  •  {arena.Map.Name}" : arena.Map.Name;
            foreach (var icon in Icons) if (icon.name == rules.Icon) IntroIcon.sprite = icon;
            _intro = 0;
            for (int i = 0; i < Rows.Length; i++) Rows[i].gameObject.SetActive(i < arena.Fighters.Count);
            BoardTeams.gameObject.SetActive(rules.Teams);
            YourPlate.color = Dim(FighterView.ColourOf(arena.You));

            arena.Wounded += Wounded;
            arena.Killed += Killed;
            arena.Called += (who, words) => { if (who == _arena.You) Call(words); };
            arena.Told += Tell;
        }

        /// <summary>What's being played slides in, once a vote is over.</summary>
        public void Introduce() => _intro = 0;

        private static Color Dim(Color c) => Color.Lerp(c, new Color(0.08f, 0.09f, 0.18f), 0.25f);
        private static string Hex(Fighter f) => ColorUtility.ToHtmlStringRGB(Color.Lerp(FighterView.ColourOf(f), Color.white, 0.4f));

        // ---------- What happens ----------

        private void Wounded(GunHit hit, Fighter by, Fighter to, float health)
        {
            if (to == _arena.You)
            {
                if (by == to) return;
                _blows[_nextBlow] = new Blow { At = CourseView.ToUnity(by.Position) };
                _nextBlow = (_nextBlow + 1) % _blows.Length;
                return;
            }
            if (by != _arena.You) return;
            if (to.IsAlive) Mark(hit.Head ? HitHead : HitBody, hit.Head ? 0.85f : 0.7f, 0.22f);
            if (ArenaPrefs.Numbers) Add(to, CourseView.ToUnity(hit.At), health, hit.Head);
        }

        private void Mark(Color colour, float size, float time)
        {
            if (_mark < 0.05f && size < _markSize) return; // a plain pellet doesn't hide the one that counted
            foreach (var s in Strokes) s.color = colour;
            _mark = 0;
            _markSize = size;
            _markTime = time;
            _tilt = Random.Range(-5f, 5);
        }

        /// <summary>Pellets that land together make one number.</summary>
        private void Add(Fighter who, Vector3 at, float amount, bool head)
        {
            int i = 0;
            while (i < _numbers.Length && !(_numbers[i].Who == who && _numbers[i].Age < NumberJoin)) i++;
            if (i == _numbers.Length)
            {
                i = _nextNumber;
                _nextNumber = (_nextNumber + 1) % _numbers.Length;
                _numbers[i] = new Number { Who = who, At = at };
            }
            _numbers[i].Amount += amount;
            _numbers[i].Head |= head;
            Numbers[i].SetText("{0}", Mathf.Max(1, Mathf.Round(_numbers[i].Amount)));
            Numbers[i].color = _numbers[i].Head ? HitHead : HitBody;
        }

        private void Killed(Kill kill)
        {
            var you = _arena.You;
            bool alone = kill.By == null || kill.By == kill.Who;
            string who = $"<color=#{Hex(kill.Who)}>{kill.Who.Name}</color>";
            string how = kill.Lava ? _arena.Map.HasLava ? "into the lava" : "off the edge" : kill.Gun == null ? "" : kill.Gun == GunCatalog.Smacker && !alone ? Club.Of(FighterView.StyleOf(kill.By, kill.By == you)).Name : kill.Head ? kill.Gun.Name + ", head shot" : kill.Gun.Name;
            string between = $"  <size=80%><color=#b9c0ea>{(alone && kill.Lava ? "fell " : "")}{how}</color></size>  ";
            var row = Feed[0];
            foreach (var r in Feed) if (r.transform.GetSiblingIndex() > row.transform.GetSiblingIndex()) row = r; // the oldest
            row.Show(alone ? who + between : $"<color=#{Hex(kill.By)}>{kill.By.Name}</color>{between}{who}", kill.By == you || kill.Who == you);

            if (kill.By == you && kill.Who != you)
            {
                Mark(HitOut, 1.15f, 0.45f);
                OutText.text = $"Knocked out {who}";
                _out = 0;
            }
            if (kill.Who != you) return;
            DownWho.text = alone ? kill.Lava ? _arena.Map.HasLava ? "The lava got you" : "You fell" : "You did that yourself" : $"<color=#{Hex(kill.By)}>{kill.By.Name}</color> got you";
            DownGun.text = alone ? "" : how;
            _wait = -1;
        }

        /// <summary>A word or two in big letters for the player.</summary>
        public void Call(string words)
        {
            CalloutText.text = words;
            _callout = 0;
        }

        /// <summary>News for everyone.</summary>
        public void Tell(string title, string text)
        {
            ToldTitle.text = title;
            ToldText.text = text;
            ToldText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(text));
            _told = 0;
        }

        /// <summary>Three, two, one, and 0 to go.</summary>
        public void Count(int left)
        {
            CountText.text = left > 0 ? left.ToString() : "GO!";
            _count = 0;
        }

        /// <summary>Reddens the edges of the screen, at most three times a second. Only faintly with flashes off.</summary>
        public void Flash()
        {
            if (Time.unscaledTime - _flashed >= HurtGap) _flashed = Time.unscaledTime;
        }

        // ---------- Every frame ----------

        /// <summary>Call after the camera has moved.</summary>
        public void Draw(Camera camera, float dt, bool scores)
        {
            var you = _arena.You;
            var size = ((RectTransform)transform).rect.size;
            bool over = _arena.Now == Arena.Stage.Over;
            Panels.alpha = Mathf.MoveTowards(Panels.alpha, over ? 0 : you.Scoped ? 0.35f : 1, dt * 8);
            DrawScores(you);
            Health.Show(you.Body.IsDown ? 0 : Mathf.Max(0, you.Health), you.Body.Health.Most, dt);
            DrawGun(you, dt);
            if (you.Boosts.Dashes > 0) DrawDash(you, dt);
            DrawAim(you, camera, size, over);
            DrawHits(you, camera, size, dt);
            DrawMessages(you, dt, over);
            DrawSpot(you, camera, size, over);
            Board.alpha = Mathf.MoveTowards(Board.alpha, scores || over ? 1 : 0, dt * 9);
            if (Board.alpha > 0) DrawBoard();
        }

        private void DrawScores(Fighter you)
        {
            int left = Mathf.CeilToInt(_arena.Now == Arena.Stage.CountIn ? _arena.Rules.Minutes * 60 : _arena.Left);
            if (left != _seconds)
            {
                _seconds = left;
                Clock.SetText(left % 60 < 10 ? "{0}:0{1}" : "{0}:{1}", left / 60, left % 60);
                Clock.color = _arena.Now == Arena.Stage.Sudden || left <= LateFrom ? ClockLate : ClockUsual;
            }
            Score(YourScore, ref _yours, _arena.ScoreOf(you));
            Fighter best = null; // whoever is ahead, or next behind if that's you
            foreach (var f in _arena.Table)
                if (f != you && (you.Team == 0 || f.Team != you.Team)) { best = f; break; }
            if (best == null) return;
            Score(BestScore, ref _bests, _arena.ScoreOf(best));
            if (best != _best && (you.Team == 0 || _best == null))
            {
                _best = best;
                BestName.text = you.Team > 0 ? best.Team == 1 ? "Orange" : "Blue" : best.Name;
                BestPlate.color = Dim(FighterView.ColourOf(best));
            }
            string note = _arena.IsOn ? _arena.Mode.Note(you) : null;
            if (ReferenceEquals(note, _note)) return;
            _note = note;
            NoteTag.SetActive(note != null);
            if (note != null) Note.text = note;
        }

        private static void Score(TMP_Text text, ref int shown, int now)
        {
            if (shown == now) return;
            text.SetText("{0}", shown = now);
        }

        /// <summary>How many are ready, and how long until the next.</summary>
        private void DrawDash(Fighter you, float dt)
        {
            if (_dashes != you.Dashes)
            {
                if (_dashes >= 0 && you.Dashes > _dashes) _dashPop = 0;
                _dashes = you.Dashes;
                if (you.Boosts.Dashes > 1) DashText.SetText("{0}", _dashes);
                else DashText.text = "";
            }
            DashWait.anchorMax = new Vector2(1, you.Dashes < you.Boosts.Dashes ? 1 - Mathf.Clamp01(you.DashReady) : 0);
            Dash.alpha = you.Dashes > 0 ? 1 : 0.75f;
            _dashPop += dt / 0.25f;
            Dash.transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.3f, 1, Hud.Pop(_dashPop));
        }

        private void DrawGun(Fighter you, float dt)
        {
            var held = you.Held;
            bool shown = held != null && you.IsAlive;
            if (Gun.activeSelf != shown) Gun.SetActive(shown);
            if (!shown) return;
            if (_changes != you.Changes)
            {
                _changes = you.Changes;
                GunName.text = held.Gun.Name;
                GunSort.text = held.Gun.Sort;
                Spare.SetActive(you.Spare != null);
                if (you.Spare != null) SpareName.text = you.Spare.Gun.Name;
                Endless.SetActive(held.Gun.Endless);
                Rounds.gameObject.SetActive(!held.Gun.Endless);
                Magazine.gameObject.SetActive(!held.Gun.Endless);
                if (held.NoReload) Magazine.text = "";
                else Magazine.SetText("/ {0}", held.Tuned.Magazine);
                _rounds = _shots = -1;
                _gunPop = 0;
            }
            if (_rounds != held.Rounds)
            {
                _rounds = held.Rounds;
                Rounds.SetText("{0}", _rounds);
                Rounds.color = _rounds <= Mathf.Max(held.Tuned.Magazine > 4 ? 1 : 0, held.Tuned.Magazine / 4) ? RoundsLow : RoundsUsual;
            }
            _gunPop += dt / 0.22f;
            if (_shots != held.Shots) { if (_shots >= 0) _gunPop = Mathf.Max(_gunPop, 0.55f); _shots = held.Shots; }
            GunPlate.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1, Hud.Pop(_gunPop));

            bool reloads = held.Reloading > 0;
            if (Reload.activeSelf != reloads) Reload.SetActive(reloads);
            if (reloads) ReloadBar.anchorMax = new Vector2(Mathf.Clamp01(held.Reloading), 1);
        }

        private void DrawAim(Fighter you, Camera camera, Vector2 size, bool over)
        {
            bool scoped = you.Scoped && you.IsAlive && !over;
            if (Scope.activeSelf != scoped) Scope.SetActive(scoped);
            if (scoped) Scope.transform.localScale = Vector3.one * (1 + Mathf.Max(0, ScopeKick) * 1.1f);
            if (scoped) ScopeLeft.sizeDelta = ScopeRight.sizeDelta = new Vector2(Mathf.Max(0, (size.x - size.y) / 2), 0);
            // With the sights up, the gun's own sights do the aiming.
            var held = you.Held;
            bool melee = held == null || held.Gun.Kind == GunKind.Melee;
            float seen = _arena.Aim.FirstPerson && !melee ? 1 - Mathf.Clamp01(_arena.Aim.Aimed * 1.6f) : 1;
            bool cross = you.IsAlive && !scoped && !over && seen > 0;
            if (Cross.gameObject.activeSelf != cross) Cross.gameObject.SetActive(cross);
            if (!cross) return;
            CrossSeen.alpha = seen;
            bool foe = held != null && !melee && OnFoe(you, held.Gun);
            if (_crossFaces == null)
            {
                _crossFaces = System.Array.FindAll(Cross.GetComponentsInChildren<Image>(true), i => i.name == "White");
                _crossUsual = _crossFaces[0].color;
            }
            if (foe != _onFoe) foreach (var face in _crossFaces) face.color = foe ? HitOut : _crossUsual;
            _onFoe = foe;
            float wide = held == null ? 0 : Mathf.Tan(held.Spread * Mathf.Deg2Rad) / Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2) * size.y / 2;
            _wide = Mathf.Lerp(_wide, wide, 1 - Mathf.Exp(-Time.deltaTime * CrossRate));
            float gap = _wide + 6 - 2 * _arena.Aim.Aimed;
            foreach (var tick in Ticks) if (tick.gameObject.activeSelf != (held != null)) tick.gameObject.SetActive(held != null);
            Ticks[0].anchoredPosition = new Vector2(0, gap + 12);
            Ticks[1].anchoredPosition = new Vector2(0, -gap - 12);
            Ticks[2].anchoredPosition = new Vector2(-gap - 12, 0);
            Ticks[3].anchoredPosition = new Vector2(gap + 12, 0);
        }

        private void DrawHits(Fighter you, Camera camera, Vector2 size, float dt)
        {
            Hurt.alpha = (Comfort.Flashes ? 0.55f : 0.2f) * Mathf.Clamp01(1 - (Time.unscaledTime - _flashed) / HurtTime);
            _mark += dt;
            HitMark.alpha = Mathf.Clamp01((1 - _mark / _markTime) * 1.6f);
            HitMark.transform.localRotation = Quaternion.Euler(0, 0, _tilt);
            HitMark.transform.localScale = Vector3.one * (_markSize * (1 + 0.35f * Mathf.Clamp01(1 - _mark / 0.09f)));

            var eye = camera.transform;
            for (int i = 0; i < _blows.Length; i++)
            {
                _blows[i].Age += dt;
                From[i].alpha = Mathf.Clamp01((1 - _blows[i].Age / FromTime) * 1.8f);
                if (From[i].alpha <= 0) continue;
                var way = eye.InverseTransformDirection(_blows[i].At - eye.position);
                From[i].transform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
            }

            for (int i = 0; i < _numbers.Length; i++)
            {
                float k = (_numbers[i].Age += dt) / NumberTime;
                bool shown = k < 1;
                var seen = shown ? camera.WorldToViewportPoint(_numbers[i].At + Vector3.up * (0.35f + NumberRise * k * (2 - k))) : Vector3.zero;
                shown &= seen.z > 0;
                if (Numbers[i].gameObject.activeSelf != shown) Numbers[i].gameObject.SetActive(shown);
                if (!shown) continue;
                var rect = Numbers[i].rectTransform;
                rect.anchoredPosition = new Vector2((seen.x - 0.5f) * size.x + 34, (seen.y - 0.5f) * size.y);
                rect.localScale = Vector3.one * (Mathf.LerpUnclamped(0.5f, 1, Hud.Pop(_numbers[i].Age / 0.14f)) * (_numbers[i].Head ? 1.25f : 1));
                Numbers[i].alpha = Mathf.Clamp01((1 - k) * 3);
            }
        }

        private void DrawMessages(Fighter you, float dt, bool over)
        {
            _callout += dt; _out += dt; _told += dt; _intro += dt; _count += dt;
            Callout.alpha = Mathf.Clamp01((CalloutTime - _callout) / 0.3f);
            Callout.transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.7f, 1, Hud.Pop(_callout / 0.2f));
            Out.alpha = Mathf.Clamp01((OutTime - _out) / 0.3f);
            Out.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1, Hud.Pop(_out / 0.16f));
            if (_intro < IntroTime && _told < ToldTime) _told = 0; // waits for the card to go
            Told.alpha = Mathf.Clamp01((ToldTime - _told) / 0.2f) * Mathf.Clamp01(_told / 0.05f);
            ToldMove.anchoredPosition = _toldRest + Vector2.up * (140 * (1 - Hud.Pop(_told / 0.2f)));
            Intro.alpha = Mathf.Clamp01((IntroTime - _intro) / 0.25f);
            IntroMove.anchoredPosition = _introRest + Vector2.left * (1100 * (1 - Hud.Pop(_intro / 0.3f)));
            CountIn.alpha = Mathf.Clamp01((CountTime - _count) / 0.25f);
            CountIn.transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.9f, 1, Hud.Pop(_count / 0.22f));
            for (int i = 0; i < Feed.Length; i++) Feed[i].Draw(Feed[i].transform.GetSiblingIndex() * FeedGap, dt);

            Down.alpha = Mathf.MoveTowards(Down.alpha, !you.IsAlive && !over ? 1 : 0, dt * 7);
            if (you.IsAlive) { Watched = _seen = null; return; }
            if (_arena.Mode.OneLife)
            {
                if (_wait == -1) { _wait = 0; DownWait.text = "Out until the next bout"; }
                if (Watched == _seen) return;
                _seen = Watched;
                DownWho.text = $"Watching <color=#{Hex(_seen)}>{_seen.Name}</color>";
                DownGun.text = "Fire to watch someone else";
                return;
            }
            if (_arena.Rules.Brings && !you.Loadout.Equals(_bringing)) DownLoadout.text = $"Next: {(_bringing = you.Loadout).Main.Name}  +  {_bringing.Side.Name}";
            int wait = Mathf.Max(0, Mathf.CeilToInt((float)you.Body.BackIn));
            if (wait == _wait) return;
            _wait = wait;
            DownWait.SetText("Back in {0}", wait);
        }

        /// <summary>Points the way to the hill, and stays at the screen's edge when it's out of view.</summary>
        private void DrawSpot(Fighter you, Camera camera, Vector2 size, bool over)
        {
            var place = over ? null : _arena.Mode.Spot;
            if (Spot.gameObject.activeSelf != place.HasValue) Spot.gameObject.SetActive(place.HasValue);
            if (!place.HasValue) return;
            var at = CourseView.ToUnity(place.Value);
            var way = camera.transform.InverseTransformPoint(at + Vector3.up * 3);
            float half = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2), scale = size.y / 2 / half;
            var edge = size / 2 - new Vector2(SpotEdge, SpotEdge + 60);
            var spot = way.z > 0.1f ? new Vector2(way.x, way.y) / way.z * scale : new Vector2(way.x, way.y).normalized * size.x;
            float past = Mathf.Max(Mathf.Abs(spot.x) / edge.x, Mathf.Abs(spot.y) / edge.y);
            Spot.anchoredPosition = past > 1 ? spot / past : spot;
            var star = _arena.Mode.Star;
            SpotFace.color = _arena.Mode.IsFought ? SpotFought : star != null ? FighterView.ColourOf(star) : SpotFree;
            int far = Mathf.RoundToInt((at - CourseView.ToUnity(you.Position)).magnitude);
            if (far == _far) return;
            _far = far;
            SpotFar.SetText("{0} m", far);
        }

        private void DrawBoard()
        {
            for (int i = 0; i < Rows.Length && i < _arena.Table.Count; i++)
                Rows[i].Show(_arena.Table[i], _arena.PlaceOf(_arena.Table[i]), _arena.Table[i] == _arena.You);
            int teams = _arena.TeamScores[1] * 1000 + _arena.TeamScores[2];
            if (!_arena.Rules.Teams || teams == _teams) return;
            _teams = teams;
            BoardTeams.SetText("<color=#ff8a4a>Orange {0}</color>   <color=#6aa5ff>Blue {1}</color>", _arena.TeamScores[1], _arena.TeamScores[2]);
        }
    }
}
