using System;
using System.Collections.Generic;
using FootRace.Core;
using UnityEngine;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>Runs the player round the courses in sections.txt, one at a time, 60 ticks a second.</summary>
    [DefaultExecutionOrder(-5)] // after the controls, before the camera
    public sealed class Game : MonoBehaviour
    {
        private const float Tick = (float)CourseRun.Tick;
        private const float LongestFrame = 0.1f;

        public PlayerControls Controls;
        public Runner Runner;
        public CourseView View;
        public Hud Hud;
        public Camera Camera;

        public IReadOnlyList<SectionDef> Courses { get; private set; }
        public int Current { get; private set; } = -1;
        public CourseRun Run { get; private set; }
        public RunnerBody Body { get; private set; }
        /// <summary>Seconds since the runner first moved.</summary>
        public float Clock { get; private set; }

        private DogYard _dogs;
        private bool _started, _finished;
        private float _left;

        private void Start()
        {
            Courses = SectionText.Parse(Resources.Load<TextAsset>("sections").text);
            Hud.Fill(Courses, Play, () => Controls.Capture(true), () => Play(Current), () => Play((Current + 1) % Courses.Count));
            Load(0); // something to look at behind the menu
            Hud.ShowMenu(false);
        }

        /// <summary>Starts a course from the beginning.</summary>
        public void Play(int index)
        {
            Load(index);
            Controls.LookAhead();
            Controls.Capture(true);
        }

        public void Load(int index)
        {
            Current = index;
            var section = Courses[index];
            var course = CourseBuilder.Build(1, 1, 1, new[] { section });
            Run = new CourseRun(course);
            Body = new RunnerBody(Run, CharacterStats.From(Array.Empty<UpgradeDef>()));
            _dogs = new DogYard(Run);
            _started = _finished = false;
            Clock = _left = 0;
            View.Show(course, Run, _dogs);
            Runner.Follow(Body);
            Hud.ShowCourse(section.Name, index == Courses.Count - 1);
            Draw(1, 0);
        }

        private void Update()
        {
            bool playing = Controls.Playing || _finished; // the course carries on behind the finish
            Runner.Animator.speed = playing ? 1 : 0;
            if (!playing)
            {
                Hud.ShowMenu(_started);
                return;
            }
            if (Controls.TakeRestart()) { Play(Current); return; }
            if (!_finished) Hud.ShowRace();
            _left = Mathf.Min(_left + Time.deltaTime, LongestFrame);
            for (; _left >= Tick; _left -= Tick) Step(ReadControls());
            Draw(_left / Tick, Time.deltaTime);
            if (!Body.Done || _finished) return;
            _finished = true;
            Controls.Capture(false);
            Hud.ShowFinish(Clock);
        }

        private Orders ReadControls()
        {
            var ahead = Controls.Ahead;
            var move = new Vector3(ahead.z, 0, -ahead.x) * Controls.Stick.x + ahead * Controls.Stick.y;
            var orders = new Orders
            {
                Move = new Flat(move.x, move.z), Jump = Controls.TakeJump(), JumpHeld = Controls.JumpHeld,
                Dive = Controls.TakeDive(), Shove = Controls.TakeShove()
            };
            if (orders.Shove) Runner.ShoveTowards(ahead);
            return orders;
        }

        /// <summary>Moves everything on by one tick.</summary>
        public void Step(Orders orders)
        {
            View.Remember();
            Runner.Remember();
            if (_started && !Body.Done) Clock += Tick;
            _started |= orders.Move != Flat.Zero;
            Run.Step(Body.Standing);
            _dogs.Step(Body);
            Body.Step(orders);
        }

        /// <summary>part is how far it is from the last tick to the next, 0 to 1.</summary>
        public void Draw(float part, float dt)
        {
            View.Draw(part, dt, Camera.transform.position);
            Runner.Draw(part, dt);
            Hud.Show(Clock, Body.Health.Current, Body.Health.Most, !_started);
        }
    }
}
