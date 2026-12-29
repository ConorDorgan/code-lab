using System;
using System.Collections.Generic;
using FootRace.Core;
using UnityEngine;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>Runs the player round the courses in sections.txt, one at a time, 60 ticks a second.</summary>
    [DefaultExecutionOrder(-5)] // after the controls
    public sealed class Game : MonoBehaviour
    {
        private const float Tick = (float)CourseRun.Tick;
        private const float LongestFrame = 0.1f;
        private const float FieldOfView = 60;

        public PlayerControls Controls;
        public Runner Runner;
        public HandsView Hands;
        public CourseView View;
        public Sounds Sounds;
        public Hud Hud;
        public Camera Camera;

        public IReadOnlyList<SectionDef> Courses { get; private set; }
        public int Current { get; private set; } = -1;
        public Race Race { get; private set; }

        private RaceShow _show;
        private RaceView _things;
        private bool _finished;
        private float _left;
        private int _cuts;

        private void Start()
        {
            Courses = SectionText.Parse(Resources.Load<TextAsset>("sections").text);
            Hud.Fill(Courses, Play, () => Controls.Capture(true), () => Play(Current), () => Play((Current + 1) % Courses.Count), () =>
            {
                Sounds.ToggleMute();
                return Sounds.Muted;
            });
            Load(0); // something to look at behind the menu
            Hud.ShowMenu(false);
        }

        /// <summary>Starts a course from the beginning.</summary>
        public void Play(int index)
        {
            Load(index);
            Controls.Capture(true);
        }

        public void Load(int index)
        {
            Current = index;
            var section = Courses[index];
            var course = CourseBuilder.Build(1, 1, 1, new[] { section });
            _show = new RaceShow(Sounds, Hud, Hands, View.Library, () => View.Root);
            Race = new Race(course, CharacterStats.From(Array.Empty<UpgradeDef>()), _show, (ulong)DateTime.Now.Ticks);
            _finished = false;
            _left = 0;
            View.Show(course, Race.Run, Race.Dogs);
            _things = new RaceView(Race, View.Library, View.Root, _show);
            Runner.Follow(Race.You);
            Hands.Follow(Race);
            Hud.ShowCourse(section.Name, index == Courses.Count - 1);
            Hud.Clear();
            Draw(1, 0);
        }

        private void Update()
        {
            bool playing = Controls.Playing || _finished; // the course carries on behind the finish
            Runner.Animator.speed = playing && Race.You.Effects.Frozen <= 0 ? 1 : 0;
            if (!playing)
            {
                Hud.ShowMenu(Race.Started);
                return;
            }
            if (Controls.TakeRestart()) { Play(Current); return; }
            if (!_finished) Hud.ShowRace();
            var turn = Controls.TakeTurn();
            Race.Aim.Turn(turn.x, turn.y);
            _left = Mathf.Min(_left + Time.deltaTime, LongestFrame);
            for (; _left >= Tick; _left -= Tick) Step(ReadControls());
            Draw(_left / Tick, Time.deltaTime);
            if (!Race.You.Done || _finished) return;
            _finished = true;
            Controls.Capture(false);
            Hud.ShowFinish(Race.Clock);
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
            Hud.DrawRace(Race, Camera, Time.deltaTime);
        }
    }
}
