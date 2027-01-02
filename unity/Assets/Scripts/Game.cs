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
        private const string SavedSetup = "Match Setup";

        public PlayerControls Controls;
        public Runner Runner;
        public HandsView Hands;
        public CourseView View;
        public Sounds Sounds;
        public Hud Hud;
        public Menus Menus;
        public Camera Camera;
        /// <summary>The shooter. While it's on, it runs instead of the race.</summary>
        public ArenaPlay Arena;

        public IReadOnlyList<SectionDef> Courses { get; private set; }
        public int Current { get; private set; } = -1;
        private int[] _places; // of each course, from the gentlest to the hardest
        public Race Race { get; private set; }
        public MatchSetup Setup { get; private set; }
        /// <summary>The match being played, or null when trying out one course.</summary>
        public MatchRun Match { get; private set; }

        /// <summary>What's shaking the camera.</summary>
        public Shake Shake { get; } = new Shake();

        /// <summary>Racing friends.</summary>
        public Online Online { get; private set; }

        private readonly List<Standing> _racers = new List<Standing>();
        private RaceShow _show;
        private RaceView _things;
        private bool _finished;
        private float _around; // how far the camera has swung round after the finish, 0 to 1
        private float _left;
        private int _cuts;

        private void Start()
        {
            Arena.Gun.Heard += sound => Arena.Sounds.Play(sound, 0.5f);
            string sections = Resources.Load<TextAsset>("sections").text;
            Courses = SectionText.Parse(sections);
            var byHardness = MatchSetup.InOrder(Courses).ToList();
            _places = Courses.Select(c => byHardness.IndexOf(c)).ToArray();
            Setup = Saved();
            Menus.Fill(Courses, Setup, Hud.Icons, Hud.UpgradeIcons, new Menus.Actions
            {
                Begin = BeginMatch,
                Try = id => { Match = null; Menus.Trying(id); Play(Index(id)); },
                CarryOn = () => { Menus.Close(); Controls.Capture(true); },
                BeginArena = BeginArena, NextRound = () => { if (Online.Arena != null) Online.ToRoom(); else Arena.Next(); },
                Again = () => { if (Arena.IsOn) Arena.Next(again: true); else Again(); },
                Next = () => { if (Online.IsOn) { Online.ToRoom(); return; } Match.Next(); Play(Index(Match.Current.Id)); },
                Vote = Arena.Vote,
                Pick = index => { if (Arena.IsOn) Arena.Pick(index); else if (Online.IsOn) Online.Match.PickHere(index); else if (Match.Kit.Take(index)) Menus.Picked(); },
                Leave = () => { if (Arena.IsOn) { LeaveArena(); return; } Match = null; _finished = false; Load(Current); Menus.ShowSetup(); },
                Changed = () => PlayerPrefs.SetString(SavedSetup, JsonUtility.ToJson(Setup))
            });
            // The ` key opens the console, and the mouse has to be free to use it.
            if (DebugLogManager.Instance)
            {
                DebugLogManager.Instance.OnLogWindowShown += () => { if (this) Controls.Capture(false); }; // it outlives the scene
                // Or the arrow keys wander off the menus into its hidden buttons.
                foreach (var s in DebugLogManager.Instance.GetComponentsInChildren<UnityEngine.UI.Selectable>(true)) s.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            }
            Online = new Online(this, sections);
            Menus.Lobby = Online.Room;
            gameObject.AddComponent<Voices>().Begin(this);
            Load(0); // something to look at behind the menu
            WarmUp();
            Menus.ShowFront();
        }

        /// <summary>
        /// Does everything a race does once, out of sight while the game opens. The first time anything is drawn or run it takes far longer, and that
        /// would be a stutter in the middle of the first race.
        /// </summary>
        private void WarmUp()
        {
            var race = new Race(CourseBuilder.Build(1, 1, 1, new[] { Courses[0] }), Setup.Stats(), new Show(), 1);
            foreach (var item in Loot.All)
            {
                race.Hands.Give(item);
                if (DrawRules.Draws(race.Hands.Weapon)) for (int i = 0; i < 20; i++) race.Step(new Orders { Move = Flat.UnitY, UseHeld = i < 16 });
                for (int i = 0; i < 8; i++) race.Step(new Orders { Move = Flat.UnitY, Jump = i == 0, JumpHeld = true, Aim = true, Use = i == 6, Shove = i == 7 });
            }
            race.You.Hurt(1, new System.Numerics.Vector3(3, 7, 5));
            for (int i = 0; i < 60; i++) race.Step(new Orders { Move = Flat.UnitY, Dive = i == 50, Lasso = i == 0 });

            _show.ShowAll(Race.You.Position);
            _things.Powers.WarmUp(Runner.Shown);
            Outlines.Set(Runner.Animator.transform, Outlines.Pickup);
            LateUpdate();
            var small = RenderTexture.GetTemporary(64, 36, 24);
            var usual = Camera.targetTexture;
            Camera.targetTexture = small;
            Camera.Render();
            Camera.targetTexture = usual;
            RenderTexture.ReleaseTemporary(small);
            Outlines.Set(Runner.Animator.transform, null);
            _show.Clear();
        }

        private void BeginArena(ArenaSetup setup)
        {
            ShowCourse(false);
            Arena.Begin(setup);
        }

        private void LeaveArena()
        {
            PutArenaAway();
            Menus.ShowArena();
        }

        private void ShowCourse(bool on)
        {
            View.Root.gameObject.SetActive(on);
            Runner.Animator.gameObject.SetActive(on);
        }

        private void PutArenaAway()
        {
            Arena.Stop();
            ShowCourse(true);
        }

        private int Index(string id) => Courses.ToList().FindIndex(c => c.Id == id);

        /// <summary>The setup from last time.</summary>
        private MatchSetup Saved()
        {
            string saved = PlayerPrefs.GetString(SavedSetup, "");
            var setup = saved.Length > 0 ? JsonUtility.FromJson<MatchSetup>(saved) : MatchSetup.Usual(Courses);
            setup.CatchUp(Courses);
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
            Runner.Wear(Comfort.Style);
            Load(index, Setup, null, (ulong)DateTime.Now.Ticks, Match?.Kit.Has);
        }

        /// <summary>Plays instead of the player, and carries on whatever they do. Only for measuring: see Bench.</summary>
        internal Func<Orders> Driver;

        internal void PlayAgain(string course, ulong seed)
        {
            Match = null;
            Runner.Wear(Comfort.Style);
            Load(Index(course), MatchSetup.Usual(Courses), null, seed);
            Menus.Close();
        }

        /// <summary>Plays with friends over this instead of the internet, or over the internet again if it's null.</summary>
        internal void PlayOver(IWire wire)
        {
            Online = new Online(this, Resources.Load<TextAsset>("sections").text, wire);
            Menus.Lobby = Online.Room;
        }

        private void Load(int index, MatchSetup setup, OnlineRace net, ulong seed, IReadOnlyList<UpgradeDef> upgrades = null)
        {
            Current = index;
            _view = setup.View;
            var section = Courses[index];
            var course = CourseBuilder.Build(net?.Seed ?? seed, 1, 1, new[] { section }); // which panes of glass hold depends on it, so online it's the same for everyone
            _show = new RaceShow(Sounds, Hud, Hands, View.Library, () => View.Root, Runner, Shake, Arena.Gun) { Course = View };
            Sounds.ClearRaceAudio();
            Shake.Clear();
            Race = new Race(course, setup.Stats(upgrades), _show, seed, setup.Rules(), net);
            Race.Club = Club.Of(Comfort.Style);
            _finished = false;
            _left = 0;
            View.Show(course, Race.Run, Race.Dogs);
            _things = new RaceView(Race, View.Library, View.Root, _show, Arena.Gun);
            Runner.Follow(Race.You, View.Library.HitRim, View.Library.Dissolve);
            _things.Add(Race.You, Runner.Animator);
            _things.Ready();
            Hands.Follow(Race, Runner.Hands);
            Arena.Gun.Hide();
            Arena.Gun.Wear(Runner.Shirt, Runner.Hands, Race.Club);
            Hud.Begin(section, Match);
            Draw(1, 0);
        }

        // ---------- With friends ----------

        /// <summary>A round in an arena is about to be loaded, and drawn instead of a course.</summary>
        public void PlayArenaOnline(OnlineArena match)
        {
            Match = null;
            ShowCourse(false);
            Arena.Join(match);
        }

        public void PlayOnline(OnlineMatch match, OnlineRace net, ulong seed)
        {
            Match = null;
            Runner.Wear(Comfort.Style, Dresser.Shirt(Comfort.Style, match.You.Colour));
            Load(Index(match.Course.Id), match.Setup, net, seed, match.You.Kit.Has);
            Hud.Begin(match.Course, match.Race + 1, match.Courses.Count);
            Menus.Close();
            Controls.Capture(true);
        }

        /// <summary>What to show when this player finishes, when someone else does after that, and when the race is over.</summary>
        public void ShowResults(OnlineMatch match)
        {
            bool isNew = !_finished || match.Now != OnlineMatch.Phase.Racing;
            _finished = true;
            Controls.Capture(false);
            Menus.ShowFriendsFinish(match, Race.You.Done ? Race.Clock : (float?)null, isNew);
        }

        public void BackToRoom()
        {
            _finished = false;
            if (Arena.IsOn) PutArenaAway();
            else Load(Current);
            Menus.ShowLobby();
        }

        /// <summary>This player left, or the room closed.</summary>
        public void OnlineOver()
        {
            _finished = false;
            Controls.Capture(false);
            if (Arena.IsOn) PutArenaAway();
            else Load(Current);
            Menus.ShowFriends();
        }

        /// <summary>The race goes on whatever this player is doing. Their runner just stands still behind a menu.</summary>
        private void UpdateOnline()
        {
            Controls.TakeRestart();
            Hud.Race.SetActive(Controls.Playing || Driver != null);
            if (!Controls.Playing && !_finished && !Menus.IsOpen && Driver == null) Menus.ShowPause(Courses[Current].Name, null, Online.Match);
            if (!Controls.Playing && Driver == null) Race.Hands.Relax();
            var turn = Controls.TakeTurn();
            Race.Aim.Turn(turn.x, turn.y);
            _turned += turn * Mathf.Rad2Deg;
            Runner.Animator.speed = Race.You.Effects.Frozen <= 0 ? 1 : 0;
            Draw(Online.Run(() => Driver != null ? Driver() : Controls.Playing ? ReadControls() : default), Time.deltaTime);
            if (Online.IsOn) Menus.WaitingFor(Online.Match, Online.Waiting);
        }

        private void Update()
        {
            Online.Step();
            Camera.enabled = !Menus.Stage.IsOn; // the menus have their own
            if (Arena.IsOn) { Hud.Race.SetActive(false); Arena.Run(); return; }
            if (Online.IsOn) { UpdateOnline(); return; }
            bool playing = Controls.Playing || _finished || Driver != null; // the course carries on behind the finish
            Runner.Animator.speed = playing && Race.You.Effects.Frozen <= 0 ? 1 : 0;
            if (!playing)
            {
                Race.Hands.Relax();
                Hud.Race.SetActive(false);
                if (!Menus.IsOpen) Menus.ShowPause(Courses[Current].Name, Match);
                return;
            }
            if (Controls.TakeRestart()) { Play(Current); return; }
            Hud.Race.SetActive(!_finished);
            var turn = Controls.TakeTurn();
            Race.Aim.Turn(turn.x, turn.y);
            _turned += turn * Mathf.Rad2Deg;
            _left = Mathf.Min(_left + Time.deltaTime, LongestFrame);
            for (; _left >= Tick; _left -= Tick) Step(Driver != null ? Driver() : ReadControls());
            Draw(_left / Tick, Time.deltaTime);
            if (!Race.You.Done || _finished || Driver != null) return;
            _finished = true;
            Controls.Capture(false);
            Match?.Finish(Race.Clock);
            Menus.ShowFinish(Race.Clock, Match);
        }

        /// <summary>Tells the HUD where everyone in the race is.</summary>
        private void ShowRacers()
        {
            _racers.Clear();
            _racers.Add(new Standing { Id = ushort.MaxValue, IsYou = true, Z = Race.You.Z, Time = Race.You.Done ? Race.Clock : (float?)null, Out = Race.You.Gone });
            if (Online.IsOn && Online.Match != null)
                foreach (var g in Race.Ghosts)
                    if (!g.HasLeft) _racers.Add(new Standing { Id = g.Id, Name = g.Name, Colour = g.Colour, Z = g.Position.Z, Time = Online.Match.TimeOf(g.Id), Out = g.Gone });
            Hud.ShowRacers(Race, _racers, Time.deltaTime);
        }

        private Orders ReadControls()
        {
            var ahead = Race.Looking;
            return new Orders
            {
                Move = new Flat(ahead.Y, -ahead.X) * Controls.Stick.x + ahead * Controls.Stick.y,
                Jump = Controls.TakeJump(), JumpHeld = Controls.JumpHeld, Dive = Controls.TakeDive(), Shove = Controls.TakeShove(),
                Use = Controls.TakeUse(), Switch = Controls.TakeSwitch(), UseHeld = Controls.FireHeld, Aim = Controls.AimHeld, Slide = Controls.SlideHeld, Hook = Controls.TakeHook(), Lasso = Controls.TakeLasso()
            };
        }

        private ViewRule _view; // of the match being played
        private const float Rush = 13; // most degrees the view widens by
        private float _rush, _dust;
        private Vector2 _turned; // degrees the view has turned since the arms were last drawn, right and down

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
            Runner.Hear(Sounds, Race.Aim.FirstPerson ? Race.Aim.Head.Steps : (int?)null);
            Hands.Draw(dt);
            _things.Draw(part, dt, Runner.Shown, camera, Race.Aim.FirstPerson ? Arena.Gun.RopeFrom : Hands.Barrel);
            SlideDust(dt);
            _show.Draw(dt);
            Hud.Show(Race.Clock, Race.You.Health.Current, Race.You.Health.Most, !Race.Started);
        }

        /// <summary>Dust from under their feet while they slide.</summary>
        private void SlideDust(float dt)
        {
            if (!Race.You.Motor.IsSliding || (_dust -= dt) > 0) return;
            _dust = 0.05f;
            var v = Race.You.Velocity;
            _show.Dust(Race.You.Position + new System.Numerics.Vector3(v.X, 0, v.Z) * 0.04f + System.Numerics.Vector3.UnitY * 0.08f);
        }

        /// <summary>After the finish, swings the camera round to the runner's face with the course they've just run behind them.</summary>
        private void LookBack(Vector3 runner)
        {
            _around = _finished ? Mathf.Min(1, _around + Time.deltaTime / 1.2f) : 0;
            if (_around <= 0) return;
            float k = Mathf.SmoothStep(0, 1, _around);
            var eye = Quaternion.AngleAxis(158 * k, Vector3.up) * (Camera.transform.position - runner);
            eye = Vector3.Lerp(eye, new Vector3(eye.x, 0, eye.z).normalized * 4.2f + Vector3.up * 1.55f, k);
            Camera.transform.position = runner + eye;
            Camera.transform.rotation = Quaternion.Slerp(Camera.transform.rotation, Quaternion.LookRotation(Vector3.up * 1.6f - eye), k);
        }

        /// <summary>The player's own arms, seen through their eyes.</summary>
        private void DrawArms(float dt)
        {
            var you = Race.You;
            var motor = you.Motor;
            var v = you.Velocity;
            bool climbs = motor.State == RunnerState.Hanging || motor.State == RunnerState.Climbing;
            var wall = motor.WallNormal; // away from it
            var right = new Vector2(Race.Aim.Ahead.Z, -Race.Aim.Ahead.X);
            Arena.Gun.DrawArms(new ArmsPose
            {
                Body = new GunPose
                {
                    Smacks = you.Swings, Climbs = climbs && !motor.IsVaulting, Vaults = climbs && motor.IsVaulting,
                    Ledge = CourseView.ToUnity(you.LedgeAt), Along = new Vector3(motor.LedgeDirection.Y, 0, -motor.LedgeDirection.X),
                    Stride = Race.Aim.Head.Stride, Running = Race.Aim.Head.Running, Speed = Mathf.Sqrt(v.X * v.X + v.Z * v.Z), Rising = v.Y,
                    Grounded = you.Standing != null, Sliding = motor.IsSliding, Turned = _turned
                },
                Dives = motor.State == RunnerState.Diving, Belly = motor.State == RunnerState.Sliding,
                Wall = motor.State != RunnerState.WallRunning ? 0 : wall.X * right.x + wall.Y * right.y > 0 ? -1 : 1,
                Item = Race.Hands.InHand?.Item, Weapon = Race.Hands.Weapon, Aimed = Race.Aim.Blend, Lasso = Race.Lassos.Yours?.State ?? Hauling(),
                Drawn = Race.Hands.Drawn, Loaded = Race.Hands.IsLoaded
            }, dt);
            _turned = Vector2.zero;
        }

        /// <summary>The arm follows a thrown spear and hauls on its rope just as it does with the lasso.</summary>
        private LassoThrow.Phase? Hauling()
        {
            var rope = Race.Shots.RopeOf(Race.You);
            return rope == null ? (LassoThrow.Phase?)null : rope.To == null ? LassoThrow.Phase.Flying : LassoThrow.Phase.Caught;
        }

        /// <summary>The camera, once the runner has been drawn.</summary>
        private void LateUpdate()
        {
            Online.Flush(); // before the drawing, which can take a while
            if (Arena.IsOn) { Arena.Look(); return; }
            var at = Runner.Shown;
            var runner = new System.Numerics.Vector3(at.x, at.y, at.z);
            if (Controls.TakeView())
            {
                if (_view == ViewRule.Either) ArenaPrefs.FirstPersonCourses = !ArenaPrefs.FirstPersonCourses;
                else _show.Note(_view.Only(), "It's in the match's rules.");
            }
            bool first = _view.IsFirst(ArenaPrefs.FirstPersonCourses) && !_finished && !Race.You.IsLimp;
            if (Race.Aim.FirstPerson != first) Race.Aim.FirstPerson = first;
            Race.Aim.Head.Calm = !ArenaPrefs.HeadBob;
            Runner.Hide(first);
            Race.Aim.Follow(runner, Time.deltaTime, _cuts != Runner.Cuts);
            _cuts = Runner.Cuts;
            var (eye, way) = Race.Aim.View(runner);
            Camera.transform.SetPositionAndRotation(CourseView.ToUnity(eye), Quaternion.LookRotation(CourseView.ToUnity(way)));
            if (first) Camera.transform.rotation *= Quaternion.Euler(0, 0, -Race.Aim.Head.Lean);
            // The view widens past running speed, so slides and hops feel as fast as they are.
            var going = Race.You.Velocity;
            float over = Mathf.InverseLerp(1.08f, Mover.MostSpeed, Mathf.Sqrt(going.X * going.X + going.Z * going.Z) / Race.You.Motor.Stats.MoveSpeed);
            _rush = Mathf.Lerp(_rush, over * (1 - Race.Aim.Blend) * Comfort.Shake, 1 - Mathf.Exp(-Time.deltaTime * 6));
            Camera.fieldOfView = Mathf.Atan(Mathf.Tan(((first ? Eyes.Vertical(ArenaPrefs.View) : Picture.Now.View) + Rush * _rush) * Mathf.Deg2Rad / 2) / Race.Aim.Zoom) * 2 * Mathf.Rad2Deg;
            float steady = Mathf.Lerp(1, 0.3f, Race.Aim.Blend) / Race.Aim.Zoom; // less while aiming, when it would look far bigger
            Camera.transform.rotation *= Shake.Turn(Time.deltaTime, steady);
            bool looks = Controls.TakeInspect();
            if (first && !Race.You.Gone)
            {
                if (looks) Arena.Gun.Inspect();
                DrawArms(Time.deltaTime);
            }
            else Arena.Gun.Hide();
            LookBack(at);
            Hud.DrawRace(Race, Camera, Time.deltaTime);
            ShowRacers();
            _things.Late();
            _things.Powers.Draw(Time.deltaTime, Camera);
            Outlines.Look(Camera);
            Insides.Look(Camera.transform.position);
            if (Sounds && Race != null)
            {
                var v = Race.You.Velocity;
                float flatSpeed = Mathf.Sqrt(v.X * v.X + v.Z * v.Z);
                float fallSpeed = Mathf.Max(0f, -v.Y);
                bool muffled = Menus.IsOpen || _finished || (!Controls.Playing && Driver == null);
                Sounds.SetContext(Camera.transform.position, Camera.transform.right, flatSpeed, fallSpeed, muffled);
                HazardLoops.Hear(Sounds, Race.Run, Camera.transform.position);
                if (Sounds.Music) Sounds.Music.Play(Music.TrackFor(_places[Current], Courses.Count, Sounds.Music.Tracks.Length), Race, muffled);
            }
        }
    }
}
