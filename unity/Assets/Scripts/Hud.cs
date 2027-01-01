using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// What's shown during a race: the clock, how far along the course everyone is, health, what's in hand, messages, tips and the crosshair.
    /// Menus has the screens around a race. The layout is made by Editor/HudBuilder.cs.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public GameObject Race;
        public CanvasGroup Panels; // everything but the aiming, hidden in the scope

        [Header("Course")]
        public TMP_Text Course;
        public TMP_Text Place, Clock;
        public CanvasGroup Intro;
        public RectTransform IntroMove;
        public TMP_Text IntroName, IntroPlace;

        [Header("Progress")]
        public RectTransform Track;
        public RectTransform TrackDone, Flag;
        public RacerMark Racer; // one is made from this for everyone
        public CanvasGroup Order; // who's in front of whom, online
        public StandingRow[] Rows = new StandingRow[0];
        public Color FlagWaiting, FlagPassed;

        [Header("Health")]
        public HealthMeter Health;

        [Header("What's in hand")]
        public GameObject Item;
        public RectTransform ItemCrate;
        public TMP_Text ItemName, Uses, UseWord, AimWord;
        public GameObject UsesBadge, AimHint, PocketHint;
        public UnityEngine.UI.RawImage ItemIcon;
        public UnityEngine.UI.RawImage[] Pockets = new UnityEngine.UI.RawImage[0];
        public Texture2D[] Icons = new Texture2D[0], UpgradeIcons = new Texture2D[0];

        [Header("Grappling hook")]
        public CanvasGroup Hook;
        public RectTransform HookWait; // covers its picture until it's ready
        public TMP_Text HookText;

        [Header("Lasso")]
        public CanvasGroup Lasso;
        public RectTransform LassoWait;
        public TMP_Text LassoText;

        [Header("The big pick-ups")]
        public CanvasGroup Danger;
        public RectTransform DangerMove, DangerLeft; // how much longer it lasts
        public TMP_Text DangerName, DangerText;
        public UnityEngine.UI.RawImage DangerIcon;
        public UnityEngine.UI.Graphic DangerFace;
        public Color DangerSoon, DangerNow;
        public GameObject Gap;
        public TMP_Text GapText;
        public UnityEngine.UI.Graphic GapFace;
        public Color GapUsual, GapBig, GapInk, GapInkBig;

        [Header("Messages and hits")]
        public CanvasGroup NotePanel;
        public RectTransform NoteMove;
        public TMP_Text NoteTitle, NoteText;
        public CanvasGroup Hurt, HitMark, Callout;
        public TMP_Text CalloutText;

        [Header("Tips")]
        public CanvasGroup Hint;
        public CanvasGroup WallTip, LimpTip, BoxTip, LassoTip;

        [Header("Aiming")]
        public RectTransform Cross;
        public RectTransform[] Ticks = new RectTransform[0]; // up, down, left, right
        public GameObject Scope;
        public RectTransform ScopeLeft, ScopeRight;

        private const float NoteTime = 3.2f, NoteIn = 0.18f, NoteOut = 0.2f, HurtTime = 0.35f, HurtGap = 0.34f;
        private const float IntroTime = 2.4f, CalloutTime = 1.3f, TipAhead = 26, TipTime = 4;
        private const int TipsShown = 3; // on this computer, ever

        /// <summary>Is the view through a scope?</summary>
        public bool Scoped { get; private set; }

        private readonly List<RectTransform> _flags = new List<RectTransform>();
        private readonly List<RacerMark> _marks = new List<RacerMark>();
        private readonly Standings _standings = new Standings();
        private float[] _places = new float[8];
        private readonly Dictionary<CanvasGroup, float> _tips = new Dictionary<CanvasGroup, float>();
        private Dictionary<string, Texture2D> _icons;
        private readonly HashSet<CanvasGroup> _tipped = new HashSet<CanvasGroup>();
        private int _tenths = -1, _seenRespawns;
        private float _noteAge = 99, _flashed = -1, _markLeft, _markTime = 1, _itemPop, _introAge = 99, _calloutAge = 99;
        private string _held;
        private int _hookLeft = -1, _lassoLeft = -1;
        private float _hookPop = 9, _lassoPop = 9;
        private int _usesWere = -2;
        private FootRace.Race _race;
        private Block _checkpoint;
        private Vector3 _noteRest, _introRest;
        private Vector2 _calloutRest;

        private void Awake()
        {
            _noteRest = NoteMove.anchoredPosition;
            _calloutRest = ((RectTransform)Callout.transform).anchoredPosition;
            _introRest = IntroMove.anchoredPosition;
        }

        /// <summary>A new course: its name comes in, and messages from the last one go.</summary>
        public void Begin(SectionDef course, MatchRun match) => Begin(course, match == null ? 0 : match.At + 1, match?.Courses.Count ?? 0);

        /// <summary>number is 0 for a course on its own.</summary>
        public void Begin(SectionDef course, int number, int count)
        {
            Course.text = IntroName.text = course.Name;
            Place.text = number == 0 ? "" : $"{number}/{count}";
            Place.transform.parent.gameObject.SetActive(number > 0);
            IntroPlace.text = number == 0 ? "Trying it out" : number == count && count > 1 ? "Last course" : $"Course {number} of {count}";
            _introAge = 0;
            Clear();
        }

        /// <summary>Forgets messages from the last course.</summary>
        public void Clear()
        {
            _noteAge = _calloutAge = 99;
            _markLeft = 0;
            _race = null;
            Health.Clear();
            _held = null;
            foreach (var tip in _tips.Keys.ToList()) _tips[tip] = 0;
        }

        public void Show(float seconds, float health, float most, bool hint)
        {
            int tenths = Mathf.RoundToInt(seconds * 10);
            if (tenths != _tenths) Clock.text = seconds < 60 ? Seconds(seconds) : $"{tenths / 600}:{(tenths % 600 / 10f).ToString("00.0", System.Globalization.CultureInfo.InvariantCulture)}";
            _tenths = tenths;
            float dt = Time.unscaledDeltaTime;
            Health.Show(health, most, dt);
            Hint.alpha = Mathf.MoveTowards(Hint.alpha, hint ? 1 : 0, dt * 4);
        }

        // ---------- Messages and hits ----------

        public void Note(string title, string text)
        {
            NoteTitle.text = title;
            NoteText.text = text;
            NoteText.transform.parent.gameObject.SetActive(text.Length > 0);
            _noteAge = 0;
        }

        /// <summary>A word or two in big letters, like passing a checkpoint.</summary>
        public void Call(string words)
        {
            CalloutText.text = words;
            _calloutAge = 0;
        }

        /// <summary>Reddens the edges of the screen, at most three times a second. Only faintly with flashes off.</summary>
        public void Flash()
        {
            if (Time.unscaledTime - _flashed >= HurtGap) _flashed = Time.unscaledTime;
        }

        public void Mark(bool finished)
        {
            _markLeft = _markTime = finished ? 0.6f : 0.3f;
            HitMark.transform.localScale = Vector3.one * (finished ? 1.5f : 1);
        }

        /// <summary>From 0 to 1, going a little past it on the way.</summary>
        internal static float Pop(float k)
        {
            float m = Mathf.Clamp01(k) - 1;
            return 1 + 2.7f * m * m * m + 1.7f * m * m;
        }

        private void DrawMessages(float dt)
        {
            _noteAge += dt;
            _markLeft -= dt;
            _introAge += dt;
            _calloutAge += dt;
            float note = Pop(_noteAge / NoteIn);
            NotePanel.alpha = Scoped ? 0 : Mathf.Clamp01((NoteTime - _noteAge) / NoteOut);
            NoteMove.anchoredPosition = _noteRest + Vector3.up * (120 * (1 - note)) + Vector3.down * (DangerRoom * Danger.alpha);
            Hurt.alpha = _flashed < 0 ? 0 : (Comfort.Flashes ? 0.55f : 0.2f) * Mathf.Clamp01(1 - (Time.unscaledTime - _flashed) / HurtTime);
            HitMark.alpha = Mathf.Clamp01(_markLeft / _markTime * 1.4f);
            Intro.alpha = Mathf.Clamp01((IntroTime - _introAge) / 0.25f);
            IntroMove.anchoredPosition = _introRest + Vector3.left * (900 * (1 - Pop(_introAge / 0.3f)));
            Callout.alpha = Mathf.Clamp01((CalloutTime - _calloutAge) / 0.3f);
            ((RectTransform)Callout.transform).anchoredPosition = _calloutRest + Vector2.down * (DangerRoom * Danger.alpha);
            Callout.transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.7f, 1, Pop(_calloutAge / 0.2f));
        }

        // ---------- The race ----------

        /// <summary>Call after the camera has moved.</summary>
        public void DrawRace(FootRace.Race race, Camera camera, float dt)
        {
            Scoped = race.Aim.Scoped;
            Panels.alpha = Scoped ? 0 : 1;
            if (_race != race) Meet(race);
            DrawMessages(dt);
            DrawProgress(race);
            DrawTips(race, dt);
            DrawItem(race.Hands, dt);
            DrawTarget(race);
            DrawDanger(race.You.Done ? null : race.Powers.Danger, dt);
            DrawGap(race);
            DrawHook(race.You, dt);
            DrawWait(Lasso, LassoWait, LassoText, race.Lassos.Back, (float)LassoRules.Cooldown, ref _lassoLeft, ref _lassoPop, dt);
            DrawAim(race, camera);
        }

        private void Meet(FootRace.Race race)
        {
            _race = race;
            _checkpoint = race.You.Checkpoint;
            _seenRespawns = race.You.Respawns;
            foreach (var f in _flags) Destroy(f.gameObject);
            _flags.Clear();
            foreach (var b in race.Run.Blocks.Skip(1).Where(b => b.Plan.IsCheckpoint && !b.Finish))
            {
                var flag = Instantiate(Flag, Flag.parent);
                flag.gameObject.SetActive(true);
                Along(flag, Share(race, b.Z));
                flag.SetSiblingIndex(Flag.GetSiblingIndex());
                _flags.Add(flag);
            }
            _standings.Forget();
            foreach (var m in _marks) m.Forget();
        }

        /// <summary>How much of the course is behind this place, 0 to 1.</summary>
        private static float Share(FootRace.Race race, double z)
        {
            var blocks = race.Run.Blocks;
            double from = blocks[0].Z, to = blocks[blocks.Count - 1].Z;
            return Mathf.Clamp01((float)((z - from) / System.Math.Max(1, to - from)));
        }

        private static void Along(RectTransform mark, float share)
        {
            mark.anchorMin = new Vector2(share, mark.anchorMin.y);
            mark.anchorMax = new Vector2(share, mark.anchorMax.y);
        }

        private void DrawProgress(FootRace.Race race)
        {
            for (int i = 0; i < _flags.Count; i++) _flags[i].GetComponent<UnityEngine.UI.Image>().color = _flags[i].anchorMin.x <= Share(race, race.You.Checkpoint.Z) + 0.001f ? FlagPassed : FlagWaiting;
            bool sent = _seenRespawns != race.You.Respawns;
            _seenRespawns = race.You.Respawns;
            if (_checkpoint == race.You.Checkpoint) return;
            // Being sent back by the swapper also changes it, but that's nothing to celebrate.
            if (race.You.Checkpoint.Z > _checkpoint.Z && !race.You.Done && !sent) Call("Checkpoint!");
            _checkpoint = race.You.Checkpoint;
        }

        /// <summary>Puts everyone on the progress bar, and in order down the side if there's anyone to race. Call every frame.</summary>
        public void ShowRacers(FootRace.Race race, IReadOnlyList<Standing> racers, float dt)
        {
            if (_race != race) Meet(race);
            _standings.Update(racers);
            var order = _standings.Order;
            int count = order.Count;
            while (_marks.Count < count) _marks.Add(Instantiate(Racer, Racer.transform.parent));
            if (_places.Length < count) _places = new float[count];

            // Last place is the lowest on the bar.
            float length = Track.rect.width;
            for (int i = 0; i < count; i++) _places[i] = (order[count - 1 - i].Time != null ? 1 : Share(race, order[count - 1 - i].Z)) * length;
            Standings.Spread(_places, count, MarkGap, length);
            RacerMark you = null;
            for (int i = 0; i < _marks.Count; i++)
            {
                var mark = _marks[i];
                bool shown = i < racers.Count;
                if (mark.gameObject.activeSelf != shown) mark.gameObject.SetActive(shown);
                if (!shown) { mark.Forget(); continue; }
                var who = racers[i]; // in an order that only changes when someone leaves, so each keeps their own mark
                int at = count - 1;
                while (at > 0 && order[at].Id != who.Id) at--;
                float to = _places[count - 1 - at];
                bool isNew = mark.Id != who.Id;
                mark.Show(who);
                mark.At = isNew ? to : Mathf.Lerp(mark.At, to, 1 - Mathf.Exp(-MarkSpeed * dt));
                Along((RectTransform)mark.transform, mark.At / Mathf.Max(1, length));
                if (who.IsYou) you = mark;
            }
            if (you != null && you.transform.GetSiblingIndex() != you.transform.parent.childCount - 1) you.transform.SetAsLastSibling();
            TrackDone.anchorMax = new Vector2(race.You.Done ? 1 : Share(race, race.You.Z), 1); // really this far, even if their mark had to move over

            Order.alpha = 1 - Intro.alpha; // the course's name comes in over it
            double yours = 0;
            for (int i = 0; i < count; i++) if (order[i].IsYou) yours = order[i].Z;
            for (int i = 0; i < Rows.Length; i++)
            {
                bool shown = count > 1 && i < count;
                if (Rows[i].gameObject.activeSelf != shown) Rows[i].gameObject.SetActive(shown);
                if (shown) Rows[i].Show(order[i], yours);
            }
        }

        private const float MarkGap = 25, MarkSpeed = 14;

        // ---------- Tips ----------

        /// <summary>A few times ever, says what to do as the first wall or box comes up.</summary>
        private void DrawTips(FootRace.Race race, float dt)
        {
            // Jumping gets a floored runner up sooner, which nobody would guess.
            LimpTip.alpha = Mathf.MoveTowards(LimpTip.alpha, race.You.IsLimp && Hint.alpha <= 0 ? 1 : 0, dt * 6);
            Tip(WallTip, "Wall Tips", !_tipped.Contains(WallTip) && !race.You.IsLimp && Near(race, true), dt);
            Tip(LassoTip, "Lasso Tips", !_tipped.Contains(LassoTip) && WallTip.alpha <= 0 && BoxTip.alpha <= 0 && race.Lassos.Target != null && !(race.Lassos.Target is DogBody), dt);
            Tip(BoxTip, "Box Tips", !_tipped.Contains(BoxTip) && WallTip.alpha <= 0 && !race.You.IsLimp && race.Hands.InHand == null && Near(race, false), dt);
        }

        /// <summary>Is a wall, or else a box, coming up?</summary>
        private static bool Near(FootRace.Race race, bool wall)
        {
            if (!race.Started) return false;
            foreach (var b in race.Run.Blocks)
            {
                double ahead = b.Z - b.Length / 2 - race.You.Z;
                if (ahead > 0 && ahead < TipAhead && (wall ? b.Kind == PlatformKind.Wall : b.HasBox)) return true;
            }
            return false;
        }

        private void Tip(CanvasGroup tip, string saved, bool now, float dt)
        {
            _tips.TryGetValue(tip, out float left);
            if (left <= 0 && now)
            {
                _tipped.Add(tip); // once each time the game is run
                int shown = PlayerPrefs.GetInt(saved, 0);
                PlayerPrefs.SetInt(saved, shown + 1);
                if (shown < TipsShown) left = TipTime;
            }
            _tips[tip] = left -= dt;
            tip.alpha = Mathf.MoveTowards(tip.alpha, left > 0 && Hint.alpha <= 0 && LimpTip.alpha <= 0 ? 1 : 0, dt * 5);
        }

        // ---------- What's in hand, and aiming ----------

        private void DrawItem(Hands hands, float dt)
        {
            var held = hands.InHand;
            Item.SetActive(held != null);
            if (held == null) { _held = null; return; }
            int count = held.Weapon != null ? held.Uses : -1;
            if (_held != held.Item.Id)
            {
                _held = held.Item.Id;
                _itemPop = 0;
                ItemName.text = held.Item.Name;
                ItemIcon.texture = Icon(held.Item.Id);
                bool draws = DrawRules.Draws(held.Weapon?.Weapon);
                UsesBadge.SetActive(held.Weapon != null);
                AimHint.SetActive(held.Weapon != null);
                _target = null;
                UseWord.text = draws ? DrawRules.IsSpear(held.Weapon.Weapon) ? "Hold, throw" : "Hold, shoot" : held.Weapon != null ? "Shoot" : "Use";
            }
            else if (count != _usesWere) _itemPop = 0.45f;
            if (count != _usesWere) Uses.text = count < 0 ? "" : count.ToString();
            _usesWere = count;
            _itemPop += dt / 0.25f;
            ItemCrate.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1, Pop(_itemPop));
            PocketHint.SetActive(hands.Pocket.Count > 0);
            for (int i = 0; i < Pockets.Length; i++)
            {
                bool full = i < hands.Pocket.Count;
                Pockets[i].transform.parent.gameObject.SetActive(full);
                if (full) Pockets[i].texture = Icon(hands.Pocket[i].Item.Id);
            }
        }

        private const float DangerRoom = 108;
        private string _danger, _dangerWords;
        private bool _urgent;
        private float _dangerAge;
        private int _gap = -2;
        private Racer _target;

        /// <summary>What's after the player, what to do about it, and for how much longer.</summary>
        private void DrawDanger(Threat? threat, float dt)
        {
            Danger.alpha = Mathf.MoveTowards(Danger.alpha, threat == null || Scoped ? 0 : 1, dt * 8);
            _dangerAge += dt;
            if (!(threat is Threat t)) { _danger = null; return; }
            if (_danger != t.Item || _urgent != t.Urgent)
            {
                if (_danger != t.Item || t.Urgent) _dangerAge = 0;
                if (_danger != t.Item)
                {
                    DangerName.text = Loot.Find(t.Item).Name;
                    DangerIcon.texture = Icon(t.Item);
                }
                DangerFace.color = t.Urgent ? DangerNow : DangerSoon;
                (_danger, _urgent) = (t.Item, t.Urgent);
            }
            if (_dangerWords != t.Words) DangerText.text = _dangerWords = t.Words;
            DangerLeft.anchorMax = new Vector2(Mathf.Clamp01(t.Left), 1);
            DangerMove.localScale = Vector3.one * Mathf.LerpUnclamped(1.18f, 1, Pop(_dangerAge / 0.25f));
        }

        /// <summary>How far behind the leader they are. It turns gold once boxes can give the big things.</summary>
        private void DrawGap(FootRace.Race race)
        {
            int gap = race.Powers.Behind is float behind && race.Started && !race.You.Done ? Mathf.RoundToInt(behind) : -1;
            if (gap == _gap) return;
            _gap = gap;
            Gap.SetActive(gap >= 0);
            if (gap < 0) return;
            bool big = gap >= Loot.BigFrom;
            GapText.text = gap == 0 ? "In the lead" : gap + " m behind";
            GapFace.color = big ? GapBig : GapUsual;
            GapText.color = big ? GapInkBig : GapInk;
        }

        /// <summary>Says who a curse would go to.</summary>
        private void DrawTarget(FootRace.Race race)
        {
            var held = race.Hands.InHand;
            var target = held == null || held.Weapon != null ? null : race.Powers.Target(held.Item.Id);
            if (target == _target) return;
            _target = target;
            if (held != null && held.Weapon == null) UseWord.text = target == null ? "Use" : "Use on " + (target is Ghost g ? g.Name : "a dummy");
        }

        private void DrawHook(RunnerBody you, float dt)
        {
            if (Hook.gameObject.activeSelf != you.HasHook) Hook.gameObject.SetActive(you.HasHook);
            if (!you.HasHook) return;
            DrawWait(Hook, HookWait, HookText, you.HookBack, (float)GrappleRules.Cooldown, ref _hookLeft, ref _hookPop, dt);
        }

        /// <summary>Counts down over something's picture until it can be used again, and then it jumps.</summary>
        private static void DrawWait(CanvasGroup tile, RectTransform cover, TMP_Text seconds, double back, float most, ref int was, ref float pop, float dt)
        {
            int left = Mathf.CeilToInt((float)back);
            if (left != was)
            {
                seconds.text = left > 0 ? left.ToString() : "";
                if (left == 0 && was > 0) pop = 0;
                was = left;
            }
            cover.anchorMax = new Vector2(1, (float)back / most);
            pop += dt / 0.25f;
            tile.transform.localScale = Vector3.one * Mathf.LerpUnclamped(1.3f, 1, Pop(pop));
        }

        private Texture2D Icon(string item)
        {
            if (_icons == null) _icons = Icons.ToDictionary(i => i.name); // asking a picture its name makes a new string each time
            return _icons.TryGetValue(item, out var icon) ? icon : null;
        }

        private const float WideGap = 46, FullGap = 9;
        private UnityEngine.UI.Graphic[] _ticks;
        private float _drawn;

        private void DrawAim(FootRace.Race race, Camera camera)
        {
            var size = ((RectTransform)transform).rect.size;
            var w = race.Aim.Weapon ?? race.Hands.Weapon;
            Cross.gameObject.SetActive(!Scoped && !race.You.Gone);
            // The gap shows how far off a shot can go.
            float spread = w == null ? 0 : Mathf.Lerp(w.HipSpread, w.AimedSpread, race.Aim.Blend), view = Half(camera.fieldOfView);
            float gap = Half(spread * 2) / view * size.y / 2 + (w == null ? 0 : 9 - 5 * race.Aim.Blend) * 2;
            // And for what's held back they close in as it is, and turn gold when there's no more to come.
            float drawn = race.Hands.Drawn;
            _drawn = drawn > _drawn ? drawn : Mathf.MoveTowards(_drawn, drawn, Time.deltaTime * 6);
            if (DrawRules.Draws(race.Hands.Weapon)) gap = Mathf.Lerp(WideGap, FullGap, Mathf.SmoothStep(0, 1, _drawn));
            if (_ticks == null) _ticks = Ticks.SelectMany(t => t.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)).ToArray();
            var colour = drawn >= 1 ? ModelLibrary.Colour("#ffc93c") : Color.white;
            foreach (var part in _ticks) part.canvasRenderer.SetColor(colour);
            foreach (var tick in Ticks) tick.gameObject.SetActive(w != null);
            Ticks[0].anchoredPosition = Vector2.up * (gap + 12);
            Ticks[1].anchoredPosition = Vector2.down * (gap + 12);
            Ticks[2].anchoredPosition = Vector2.left * (gap + 12);
            Ticks[3].anchoredPosition = Vector2.right * (gap + 12);

            Scope.SetActive(Scoped);
            float side = Mathf.Max(0, (size.x - size.y) / 2);
            ScopeLeft.sizeDelta = ScopeRight.sizeDelta = new Vector2(side, 0);
        }

        private static float Half(float degrees) => Mathf.Tan(degrees * Mathf.PI / 360);

        public static string Seconds(float s) => s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
