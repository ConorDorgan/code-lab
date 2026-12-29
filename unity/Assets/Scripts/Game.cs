using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using IngameDebugConsole;
using UnityEngine;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>Runs the matches the player sets up: one course after another, 60 ticks a second.</summary>
    [DefaultExecutionOrder(-5)] // after the controls
    public sealed class Game : MonoBehaviour
    {
        private const float Tick = (float)CourseRun.Tick;
        private const float LongestFrame = 0.1f;
        private const float FieldOfView = 60;
        private const string SavedSetup = "Match Setup";

        public PlayerControls Controls;
        public Runner Runner;
        public HandsView Hands;
        public CourseView View;
        public Sounds Sounds;
        public Hud Hud;
        public Menus Menus;
        public Camera Camera;

        public IReadOnlyList<SectionDef> Courses { get; private set; }
        public int Current { get; private set; } = -1;
        public Race Race { get; private set; }
        public MatchSetup Setup { get; private set; }
        /// <summary>The match being played, or null when trying out one course.</summary>
        public MatchRun Match { get; private set; }

        /// <summary>What's shaking the camera.</summary>
        public Shake Shake { get; } = new Shake();

        private RaceShow _show;
        private RaceView _things;
        private bool _finished;
        private float _around; // how far the camera has swung round after the finish, 0 to 1
        private float _left;
        private int _cuts;

        private void Start()
        {
            Courses = SectionText.Parse(Resources.Load<TextAsset>("sections").text);
            Setup = Saved();
            Menus.Fill(Courses, Setup, Hud.Icons, new Menus.Actions
            {
                Begin = BeginMatch,
                Try = id => { Match = null; Menus.Trying(id); Play(Index(id)); },
                CarryOn = () => { Menus.Close(); Controls.Capture(true); },
                Again = Again,
                Next = () => { Match.Next(); Play(Index(Match.Current.Id)); },
                Leave = () => { Match = null; _finished = false; Load(Current); Menus.ShowSetup(); },
                Changed = () => PlayerPrefs.SetString(SavedSetup, JsonUtility.ToJson(Setup))
            });
            // The ` key opens the console, and the mouse has to be free to use it.
            if (DebugLogManager.Instance)
            {
                DebugLogManager.Instance.OnLogWindowShown += () => Controls.Capture(false);
                // Or the arrow keys wander off the menus into its hidden buttons.
                foreach (var s in DebugLogManager.Instance.GetComponentsInChildren<UnityEngine.UI.Selectable>(true)) s.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            }
            Load(0); // something to look at behind the menu
            Menus.ShowFront();
        }

        private int Index(string id) => Courses.ToList().FindIndex(c => c.Id == id);

        /// <summary>The setup from last time.</summary>
        private MatchSetup Saved()
        {
            string saved = PlayerPrefs.GetString(SavedSetup, "");
            var setup = saved.Length > 0 ? JsonUtility.FromJson<MatchSetup>(saved) : MatchSetup.Usual(Courses);
            setup.Tidy(Courses);
            return setup;
        }

        private void BeginMatch()
        {
            Match = new MatchRun(Setup, Courses, new Rng((ulong)DateTime.Now.Ticks));
            Play(Index(Match.Current.Id));
        }

        /// <summary>The same course again, or the whole match once it's over.</summary>
        private void Again()
        {
            if (Match != null && Match.IsOver) BeginMatch();
            else Play(Current);
        }

        /// <summary>Starts a course from the beginning.</summary>
        public void Play(int index)
        {
            Load(index);
            Menus.Close();
            Controls.Capture(true);
        }

        public void Load(int index)
        {
            Current = index;
            var section = Courses[index];
            var course = CourseBuilder.Build(1, 1, 1, new[] { section });
            _show = new RaceShow(Sounds, Hud, Hands, View.Library, () => View.Root, Runner, Shake);
            Shake.Clear();
            Race = new Race(course, Setup.Stats(), _show, (ulong)DateTime.Now.Ticks, Setup.Rules());
            _finished = false;
            _left = 0;
            View.Show(course, Race.Run, Race.Dogs);
            _things = new RaceView(Race, View.Library, View.Root, _show);
            Runner.Follow(Race.You, View.Library.Glow);
            _things.Add(Race.You, Runner.Animator);
            Hands.Follow(Race);
            Hud.Begin(section, Match);
            Draw(1, 0);
        }

        private void Update()
        {
            Camera.enabled = !Menus.Stage.IsOn; // the menus have their own
            bool playing = Controls.Playing || _finished; // the course carries on behind the finish
            Runner.Animator.speed = playing && Race.You.Effects.Frozen <= 0 ? 1 : 0;
            if (!playing)
            {
                Hud.Race.SetActive(false);
                if (!Menus.IsOpen) Menus.ShowPause(Courses[Current].Name, Match);
                return;
            }
            if (Controls.TakeRestart()) { Play(Current); return; }
            Hud.Race.SetActive(!_finished);
            var turn = Controls.TakeTurn();
            Race.Aim.Turn(turn.x, turn.y);
            _left = Mathf.Min(_left + Time.deltaTime, LongestFrame);
            for (; _left >= Tick; _left -= Tick) Step(ReadControls());
            Draw(_left / Tick, Time.deltaTime);
            if (!Race.You.Done || _finished) return;
            _finished = true;
            Controls.Capture(false);
            Match?.Finish(Race.Clock);
            Menus.ShowFinish(Race.Clock, Match);
        }

        private Orders ReadControls()
        {
            var ahead = Race.Looking;
            return new Orders
            {
                Move = new Flat(ahead.Y, -ahead.X) * Controls.Stick.x + ahead * Controls.Stick.y,
                Jump = Controls.TakeJump(), JumpHeld = Controls.JumpHeld, Dive = Controls.TakeDive(), Shove = Controls.TakeShove(),
                Use = Controls.TakeUse(), Switch = Controls.TakeSwitch(), Aim = Controls.AimHeld
            };
        }

        /// <summary>Moves everything on by one tick.</summary>
        public void Step(Orders orders)
        {
            View.Remember();
            Runner.Remember();
            _things.Remember();
            Race.Step(orders);
            _things.Step();
        }

        /// <summary>part is how far it is from the last tick to the next, 0 to 1.</summary>
        public void Draw(float part, float dt)
        {
            var camera = Camera.transform.position;
            View.Draw(part, dt, camera);
            Runner.Draw(part, dt);
            Hands.Draw(dt);
            _things.Draw(part, dt, Runner.Shown, camera, Hands.Barrel);
            _show.Draw(dt);
            Hud.Show(Race.Clock, Race.You.Health.Current, Race.You.Health.Most, !Race.Started);
        }

        /// <summary>After the finish, swings the camera round to the runner's face with the course they've just run behind them.</summary>
        private void LookBack(Vector3 runner)
        {
            _around = _finished ? Mathf.Min(1, _around + Time.deltaTime / 1.2f) : 0;
            if (_around <= 0) return;
            float k = Mathf.SmoothStep(0, 1, _around);
            var eye = Quaternion.AngleAxis(158 * k, Vector3.up) * (Camera.transform.position - runner);
            eye = Vector3.Lerp(eye, new Vector3(eye.x, 0, eye.z).normalized * 5.2f + Vector3.up * 1.7f, k);
            Camera.transform.position = runner + eye;
            Camera.transform.rotation = Quaternion.Slerp(Camera.transform.rotation, Quaternion.LookRotation(Vector3.up * 1.6f - eye), k);
        }

        /// <summary>The camera, once the runner has been drawn.</summary>
        private void LateUpdate()
        {
            var at = Runner.Shown;
            var runner = new System.Numerics.Vector3(at.x, at.y, at.z);
            Race.Aim.Follow(runner, Time.deltaTime, _cuts != Runner.Cuts);
            _cuts = Runner.Cuts;
            var (eye, way) = Race.Aim.View(runner);
            Camera.transform.SetPositionAndRotation(CourseView.ToUnity(eye), Quaternion.LookRotation(CourseView.ToUnity(way)));
            Camera.fieldOfView = Mathf.Atan(Mathf.Tan(FieldOfView * Mathf.Deg2Rad / 2) / Race.Aim.Zoom) * 2 * Mathf.Rad2Deg;
            float steady = Mathf.Lerp(1, 0.3f, Race.Aim.Blend) / Race.Aim.Zoom; // less while aiming, when it would look far bigger
            Camera.transform.rotation *= Shake.Turn(Time.deltaTime, steady);
            LookBack(at);
            Hud.DrawRace(Race, Camera, Time.deltaTime);
            _things.Late();
        }
    }
}
