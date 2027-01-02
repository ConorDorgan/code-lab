using System;
using System.Collections.Generic;
using FootRace.Core;
using UnityEngine;
using Flat = System.Numerics.Vector2;
using Point = System.Numerics.Vector3;

namespace FootRace
{
    /// <summary>
    /// Plays rounds in the arenas: the player's controls go in, 60 ticks a second go by, and everyone is drawn. Game hands over to it, and it hands
    /// back when they leave.
    /// </summary>
    public sealed class ArenaPlay : MonoBehaviour
    {
        private const float Tick = Arena.Tick, LongestFrame = 0.1f;
        private const float NearEye = 0.05f;                        // the near plane, so the gun in view stays out of walls
        private const float ThumpIn = 26, ThumpRound = 0.12f;       // degrees narrower for each metre the gun goes back, and the share of its roll
        private const float TipSpring = 14;
        private const float Rush = 11;                              // most degrees the view widens by
        private const float ResultsAfter = 2.6f, FallTime = 0.45f;  // seconds until the results, and for the camera to leave a beaten player's eyes
        private const float SqueakHeard = 28, BodyHeard = 32;       // metres
        private const float Outlined = 14;                          // metres: further off, or behind something, outlines would be clutter
        private const float RoundTheWinner = 14, WinnerAway = 3.6f, VoterAway = 6.5f; // degrees a second, and metres
        private const float VotedLook = 1.5f;                       // seconds to see which gun won
        private const float WatchAfter = 2.2f, WatchedOut = 1.2f, WatchTurn = 7;       // seconds after going out for good until they watch someone else, the same once that one is out too, and how quickly the camera comes round

        public PlayerControls Controls;
        public ModelLibrary Library;
        public Sounds Sounds;
        public Menus Menus;
        public Hud CourseHud;
        public ArenaHud Hud;
        public Camera Camera;
        public ArenaMapView Map;
        public BulletsView Shots;
        public GunView Gun;

        /// <summary>The round being played, or null.</summary>
        public Arena Arena { get; private set; }
        public ArenaGame Game { get; private set; }
        public bool IsOn => Arena != null;
        /// <summary>Set while it's with friends. Then nothing waits for this player, and the host's computer says when each round starts.</summary>
        private OnlineArena _friends;
        public Shake Shake { get; } = new Shake();

        /// <summary>
        /// Plays instead of the player, and carries on whatever they do. Only for trying things out: it's asked every tick, and can turn
        /// Arena.You by setting Yaw and Pitch. For a bot in the player's place, see AutoPlay.
        /// </summary>
        internal Func<Arena, (Orders, Trigger)> Driver;
        /// <summary>A bot plays for the player.</summary>
        internal bool AutoPlay;

        private readonly List<FighterView> _views = new List<FighterView>();
        private readonly List<(ArenaItem Item, Transform Model, GunDef Gun, bool Outlined)> _items = new List<(ArenaItem, Transform, GunDef, bool)>();
        private Transform _root;
        private Tumbles _tumbles;
        private ArenaShow _show;
        private FighterView _you;
        private LineRenderer _hill;
        private float _near, _left, _part, _rush, _dead, _over, _round, _dust, _voted, _watchYaw, _watchedOut;
        private int _cuts, _second;
        private bool _results, _paused;
        private bool _voting;      // in a showdown, until everyone knows what they're fighting with
        private Fighter _watched;  // by someone who's out until the next bout
        private bool _watchNext;
        private Fighter _beatYou;
        private Vector2 _turned;
        private Vector3 _lastEye;
        private Quaternion _lastTurn = Quaternion.identity;

        private bool Plays => Controls.Playing || Driver != null || AutoPlay || _results;

        public void Begin(ArenaSetup setup)
        {
            _friends = null;
            Game = new ArenaGame(setup, (ulong)DateTime.Now.Ticks);
            Prepare();
            Next();
        }

        /// <summary>The next round with friends, or the first.</summary>
        public void Join(OnlineArena friends)
        {
            if (_friends != friends) Prepare();
            _friends = friends;
            Game = friends.Game;
            TakeAway();
            SetUp();
            Play(friends.Load(_show));
            friends.Loaded();
            Hud.Tell("Waiting for everyone", "");
        }

        private void Prepare()
        {
            Gun.Prepare(GunCatalog.All);
            if (_near <= 0) _near = Camera.nearClipPlane;
            Camera.nearClipPlane = NearEye;
        }

        /// <summary>Starts the next round, or this one from the beginning.</summary>
        public void Next(bool again = false)
        {
            TakeAway();
            if (!again && Game.IsOver) Game = new ArenaGame(Game.Setup, (ulong)DateTime.Now.Ticks);
            SetUp();
            Game.Yours = ArenaPrefs.Loadout;
            Play(Game.Next(_show, again));
        }

        private void SetUp()
        {
            _root = new GameObject("Round").transform;
            var root = _root;
            _show = new ArenaShow(Sounds, CourseHud, Hud, Library, () => root, Shake);
            Sounds.ClearRaceAudio();
            Shake.Clear();
        }

        private void Play(Arena arena)
        {
            Arena = arena;
            if (AutoPlay) Arena.AutoPlay();
            Arena.Aim.FirstPerson = Game.Setup.View.IsFirst(ArenaPrefs.FirstPerson);
            Map.Show(Arena.Map, Arena.Run);
            _tumbles = Tumbles.On(_root, Arena.Run, Library);
            foreach (var f in Arena.Fighters)
            {
                var view = new FighterView(f, f == Arena.You, Library, _root, CourseHud.Course, Sounds);
                _views.Add(view);
                _tumbles.Add(f.Body, view.Animator);
                if (f == Arena.You) _you = view;
            }
            _tumbles.Ready();
            foreach (var item in Arena.Items) _items.Add((item, null, null, false));
            _hill = Arena.Mode is Hill ? Ring(Arena.Map) : null;
            var shirt = FighterView.ShirtOf(Arena.You, true);
            Gun.Wear(shirt, Dresser.Hands(Comfort.Style, shirt), Club.Of(Comfort.Style));
            Arena.Killed += Fell;
            Arena.Wounded += Hurt;
            Arena.Ended += () => { _over = 0; Sounds.Play("finish"); };
            _left = _part = _dead = _over = _rush = _voted = 0;
            _watched = null;
            _watchNext = false;
            _second = Mathf.CeilToInt(Arena.CountIn) + 1;
            _results = _paused = false;
            _cuts = -1;
            Hud.gameObject.SetActive(true);
            Hud.Begin(Arena, Game, CourseHud.UpgradeIcons);
            Menus.Close();
            Controls.Pad = true;
            Controls.Capture(true);
            _voting = Game.IsShowdown && (_friends != null || Game.Vote.IsOpen);
            if (_voting && _friends == null) OpenVote();
        }

        // ---------- Around a showdown's rounds ----------

        /// <summary>The choice of guns. Online it's when the host says so, once everyone has the map.</summary>
        public void OpenVote()
        {
            Controls.Capture(false);
            Menus.ShowVote(Game, _friends);
        }

        /// <summary>The player votes, or takes one of their cards.</summary>
        public void Vote(int choice)
        {
            if (_friends != null) _friends.VoteHere(choice);
            else if (Game.Cast(Arena.You.Index, choice)) Menus.Voted();
        }

        public void Pick(int index)
        {
            if (_friends != null) _friends.PickHere(index);
            else if (Game.Take(Arena.You.Index, index)) Menus.Picked();
        }

        /// <summary>Someone online has voted or picked, or has left and a bot did it for them.</summary>
        public void Chose()
        {
            Menus.Voted();
            Menus.Picked();
        }

        /// <summary>Instead of Run while there's a vote. Everyone stands about, and the camera goes round the player.</summary>
        private void RunVote()
        {
            bool waits = _friends != null && _friends.Now == OnlineArena.Phase.Loading;
            if (waits && !Plays && !Menus.IsOpen) Menus.ShowArenaPause(Arena, Game, true);
            Hud.gameObject.SetActive(waits && !Menus.IsOpen);
            Controls.TakeTurn();
            _paused = false;
            _part = 1;
            Draw(Time.deltaTime);
            if (_friends != null ? !_friends.IsGoing : Game.Vote.IsOpen || (_voted += Time.deltaTime) < VotedLook) return;
            _voting = false;
            Menus.Close();
            Controls.Capture(true);
            Hud.gameObject.SetActive(true);
            Hud.Introduce();
            Hud.Tell(Game.Vote.Gun.Name, Game.Vote.Gun.Blurb);
        }

        /// <summary>Puts everything away, for Game to go back to the courses.</summary>
        public void Stop()
        {
            TakeAway();
            _friends = null;
            Map.Clear();
            Camera.nearClipPlane = _near;
            Controls.Pad = false;
            Controls.Capture(false);
            Hud.gameObject.SetActive(false);
        }

        private void TakeAway()
        {
            Shots.Clear();
            Gun.Hide();
            _views.Clear();
            _items.Clear();
            Arena = null;
            if (!_root) return;
            _root.gameObject.SetActive(false); // Destroy waits until the end of the frame
            Destroy(_root.gameObject);
        }

        // ---------- Every frame ----------

        /// <summary>Instead of the race's Update.</summary>
        public void Run()
        {
            if (_voting) { RunVote(); return; }
            _paused = !Plays && _friends == null;
            Hud.gameObject.SetActive(Plays && !_results);
            if (!Plays && !Menus.IsOpen) Menus.ShowArenaPause(Arena, Game, _friends != null);
            if (_paused)
            {
                foreach (var v in _views) v.Freeze();
                return;
            }
            if (Controls.TakeView())
            {
                if (Game.Setup.View == ViewRule.Either) Arena.Aim.FirstPerson = ArenaPrefs.FirstPerson = !Arena.Aim.FirstPerson;
                else Hud.Tell(Game.Setup.View.Only(), "It's in the game's rules.");
            }
            var turn = Controls.TakeTurn();
            var you = Arena.You;
            if (you.IsAlive && Arena.Now != Arena.Stage.Over) Arena.Aim.Turn(turn.x, turn.y);
            _turned += turn * (Mathf.Rad2Deg / Arena.Aim.Zoom);

            if (_friends != null) _part = _friends.Run(Step);
            else
            {
                _left = Mathf.Min(_left + Time.deltaTime, LongestFrame);
                for (; _left >= Tick; _left -= Tick) Step();
                _part = _left / Tick;
            }
            if (_friends == null || _friends.IsGoing) Count();
            Draw(Time.deltaTime);
            if (_results && _friends != null) Menus.ArenaWaiting(_friends);
            if (Arena.Now != Arena.Stage.Over || _results || (_over += Time.deltaTime) < ResultsAfter) return;
            _results = true;
            Controls.Capture(false);
            Game.Count();
            Menus.ShowArenaFinish(Game, _friends);
        }

        private void Step()
        {
            foreach (var v in _views) v.Remember();
            var (orders, trigger) = Driver != null ? Driver(Arena) : Plays ? ReadControls() : default;
            Arena.Step(orders, trigger);
            _tumbles.Step();
        }

        private (Orders, Trigger) ReadControls()
        {
            var ahead = Arena.You.Ahead;
            bool wheel = Controls.TakeWheel();
            bool fires = Controls.TakeUse();
            _watchNext |= fires && !Arena.You.IsAlive;
            bool other = Controls.TakeSwitch();
            if (other && !Arena.You.IsAlive && Arena.Rules.Brings) NextLoadout();
            return (new Orders
            {
                Move = new Flat(ahead.Y, -ahead.X) * Controls.Stick.x + ahead * Controls.Stick.y,
                Jump = Controls.TakeJump(), JumpHeld = Controls.JumpHeld, Dive = Controls.TakeDive(), Slide = Controls.SlideHeld,
                Switch = other || wheel, Aim = Controls.AimHeld
            }, new Trigger { Pressed = fires, Held = Controls.FireHeld, Reload = Controls.TakeReload(), Smack = Controls.TakeShove() });
        }

        /// <summary>While they're out: the next of the loadouts they keep, to come back with.</summary>
        internal void NextLoadout()
        {
            Menus.UseLoadout((ArenaPrefs.InUse + 1) % Loadout.Kept);
            Arena.Swap(ArenaPrefs.Loadout);
            Sounds.Play("menu_press");
        }

        /// <summary>Three, two, one.</summary>
        private void Count()
        {
            if (_second < 0)
            {
                if (Arena.Now != Arena.Stage.CountIn) return;
                _second = Mathf.CeilToInt(Arena.CountIn) + 1; // another bout
                if (Arena.Mode is Showdown showdown) Hud.Tell(showdown.Bout == Showdown.Bouts ? "Last bout!" : $"Bout {showdown.Bout}", "");
            }
            int now = Arena.Now == Arena.Stage.CountIn ? Mathf.CeilToInt(Arena.Left) : 0;
            if (now >= _second) return;
            _second = now;
            Sounds.Play(now > 0 ? "countdown" : "go");
            Hud.Count(now);
            if (now == 0) _second = -1;
        }

        /// <summary>Each hit of theirs that lands is heard as a dull thud, however far off: a bullet going into someone.</summary>
        private void Hurt(GunHit hit, Fighter by, Fighter to, float health)
        {
            bool smack = hit.Gun == GunCatalog.Smacker;
            if (smack) Sounds.PlayAt(Club.Of(FighterView.StyleOf(by, by == Arena.You)).Hit, CourseView.ToUnity(hit.At), SqueakHeard);
            if (to != by) _views[to.Index].Flinch(CourseView.ToUnity(hit.At - hit.From), health, hit.Head);
            if (to == Arena.You && by != to)
            {
                // The head tips away from where it came from. Only round the middle of the view, so the aim stays true.
                var from = CourseView.ToUnity(by.Position) - Camera.transform.position;
                _tipping = Mathf.Clamp(_tipping + Vector3.Dot(from.normalized, Camera.transform.right) * Mathf.Lerp(18, 55, health / 50), -60, 60);
            }
            if (by != Arena.You || to == by) return;
            if (!smack) { Sounds.Play("flesh_hit", hit.Head ? 1 : 0.6f); return; }
            Gun.Smacked();
            Shake.Raise(0.4f);
        }

        private float _tip, _tipping; // degrees to the left, and how fast

        private float Tip(float dt)
        {
            for (float left = Mathf.Min(dt, 0.1f); left > 0; left -= 0.005f)
            {
                float t = Mathf.Min(left, 0.005f);
                _tipping += (-TipSpring * TipSpring * _tip - 1.2f * TipSpring * _tipping) * t;
                _tip += _tipping * t;
            }
            return _tip * Comfort.Shake;
        }

        private void Fell(Kill kill)
        {
            var at = kill.Who.Position;
            if (kill.Lava && kill.Who != Arena.You && Arena.Map.HasLava) _show.Splash(new Point(at.X, Arena.Map.LavaLevel, at.Z));
            if (kill.Who == Arena.You) _beatYou = kill.By;
            // No fanfare for anyone: only a body going down, where it does.
            if (kill.Who != Arena.You) Sounds.PlayAt(kill.Lava && Arena.Map.HasLava ? "lava" : "body_fall", CourseView.ToUnity(at), BodyHeard);
        }

        private void Draw(float dt)
        {
            var you = Arena.You;
            bool over = Arena.Now == Arena.Stage.Over;
            var standing = over && Arena.Mode.OneLife ? Standing() : null;
            foreach (var v in _views)
            {
                v.Cheers = over && v.Fighter.IsAlive && (v.Fighter == standing || Arena.PlaceOf(v.Fighter) == 1);
                v.Waits = _voting;
                bool mine = v == _you;
                if (mine) v.InHead = Arena.Aim.FirstPerson ? Arena.Aim.Head.Steps : (int?)null;
                v.Draw(_part, dt, Camera, mine && you.IsAlive && !over && !_voting && (Arena.Aim.FirstPerson || you.Scoped), !mine && v.Fighter.IsAlive && v.Fighter == Arena.Mode.Star, !mine && you.Team > 0 && v.Fighter.Team == you.Team);
            }
            DrawItems(dt);
            if (_hill) ModelLibrary.Paint(_hill, Arena.Mode.IsFought ? ModelLibrary.Colour("#f23d3d") : Arena.Mode.Star is Fighter king ? FighterView.ColourOf(king) : ModelLibrary.Colour("#ffd11f"));
            SlideDust(dt);
            _show.Draw(dt);
        }

        /// <summary>Guns and health lying about turn slowly, and go while someone has them.</summary>
        private void DrawItems(float dt)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                var (item, model, gun, outlined) = _items[i];
                if (!model || gun != item.Gun)
                {
                    if (model) Destroy(model.gameObject);
                    gun = item.Gun;
                    model = item.Gun != null ? Library.Put(item.Gun.Model, _root, CourseView.ToUnity(item.At), 0, 1.5f) : Kit(item);
                    _items[i] = (item, model, item.Gun, outlined = false);
                }
                if (model.gameObject.activeSelf != item.IsHere) model.gameObject.SetActive(item.IsHere);
                if (!item.IsHere) continue;
                model.position = CourseView.ToUnity(item.At) + Vector3.up * (0.75f + 0.08f * Mathf.Sin(Time.time * 2.4f + i));
                model.Rotate(0, 70 * dt, 0);
                Point eye = Rules(Camera.transform.position), at = Rules(model.position);
                bool near = Point.Distance(eye, at) < Outlined && Arena.Run.Clear(eye, at);
                if (near == outlined) continue;
                Outlines.Set(model, near ? Outlines.Pickup : null);
                _items[i] = (item, model, gun, near);
            }
        }

        /// <summary>A white box with a red cross on every side.</summary>
        private Transform Kit(ArenaItem item)
        {
            var kit = new GameObject("Health").transform;
            kit.SetParent(_root, false);
            kit.position = CourseView.ToUnity(item.At);
            Library.Shape(PrimitiveType.Cube, Library.Solid, ModelLibrary.Colour("#fff3da"), kit, Vector3.zero, new Vector3(0.52f, 0.4f, 0.52f));
            foreach (var size in new[] { new Vector3(0.3f, 0.1f, 0.55f), new Vector3(0.1f, 0.3f, 0.55f), new Vector3(0.55f, 0.1f, 0.3f), new Vector3(0.55f, 0.3f, 0.1f) })
                Library.Shape(PrimitiveType.Cube, Library.Solid, ModelLibrary.Colour("#f23d3d"), kit, Vector3.zero, size);
            return kit;
        }

        /// <summary>Where the hill ends, a little above its floor.</summary>
        private LineRenderer Ring(ArenaMap map)
        {
            const int points = 48;
            var line = Library.Line(Color.white, 0.14f, _root, points, true);
            for (int i = 0; i < points; i++)
            {
                float turn = i * Mathf.PI * 2 / points;
                line.SetPosition(i, CourseView.ToUnity(map.Hill) + new Vector3(Mathf.Sin(turn) * map.HillRadius, 0.12f, Mathf.Cos(turn) * map.HillRadius));
            }
            return line;
        }

        private void SlideDust(float dt)
        {
            if ((_dust -= dt) > 0) return;
            _dust = 0.06f;
            foreach (var f in Arena.Fighters)
            {
                if (!f.Body.Motor.IsSliding && !f.Body.Motor.IsDashing) continue;
                _show.Dust(f.Position + new Point(f.Velocity.X, 0, f.Velocity.Z) * 0.04f + Point.UnitY * 0.08f);
            }
        }

        // ---------- The camera ----------

        /// <summary>Instead of the race's LateUpdate, once everyone has been drawn.</summary>
        public void Look()
        {
            float dt = _paused ? 0 : Time.deltaTime;
            var you = Arena.You;
            var aim = Arena.Aim;
            var feet = Rules(_you.Shown);
            aim.Head.Calm = !ArenaPrefs.HeadBob;
            aim.Follow(feet, dt, _cuts != you.Body.Respawns, _part);
            _cuts = you.Body.Respawns;
            bool over = Arena.Now == Arena.Stage.Over;
            float view = Place(aim, feet, over, dt);

            // The view widens past running speed, so slides and hops feel as fast as they are.
            var going = you.Velocity;
            float fast = Mathf.InverseLerp(1.08f, Mover.MostSpeed, Mathf.Sqrt(going.X * going.X + going.Z * going.Z) / you.Body.Motor.Stats.MoveSpeed);
            _rush = Mathf.Lerp(_rush, fast * (1 - aim.Aimed) * Comfort.Shake, 1 - Mathf.Exp(-dt * 6));
            // Each shot thumps the whole view a little: in and round, about the middle, so the crosshair stays on what it's on.
            float thump = aim.FirstPerson && you.IsAlive && !over ? Comfort.Shake : 0;
            Camera.fieldOfView = Eyes.Zoomed(view + Rush * _rush - Gun.Thump * ThumpIn * thump, you.IsAlive && !over ? aim.Zoom : 1);
            Camera.transform.rotation *= Quaternion.Euler(0, 0, Gun.Twist * ThumpRound * thump + (you.IsAlive && !over ? Tip(dt) : 0)) * Shake.Turn(dt, Mathf.Lerp(1, aim.FirstPerson ? 0 : 0.3f, aim.Aimed) / aim.Zoom);

            _you.KeepClear(Camera.transform.position);
            _tumbles.Late(_part, dt);
            DrawGun(you, aim, over, dt);
            Map.Draw(dt, Camera.transform.position);
            if (!_paused && !_results && Hud.gameObject.activeSelf)
            {
                Hud.ScopeKick = Gun.Thump * Comfort.Shake;
                Hud.Draw(Camera, dt, Controls.ScoresHeld);
            }
            Outlines.Look(Camera);
            Insides.Look(Camera.transform.position);
            Sounds.SetContext(Camera.transform.position, Camera.transform.right, Mathf.Sqrt(going.X * going.X + going.Z * going.Z), Mathf.Max(0, -going.Y), _paused || _results);
        }

        /// <summary>Puts the camera in place, and returns how wide it sees, up and down.</summary>
        private float Place(ArenaAim aim, Point feet, bool over, float dt)
        {
            float outside = Picture.Now.View;
            if (over || _voting)
            {
                _round += RoundTheWinner * dt;
                if (over) Circle(Standing(), WinnerAway, 0.75f);
                else Circle(Arena.You, VoterAway, 2.6f);
                return outside;
            }
            var (eye, way) = aim.View(feet);
            if (Arena.You.IsAlive)
            {
                _dead = 0;
                _watched = null;
                _watchNext = false;
                var turn = Quaternion.LookRotation(CourseView.ToUnity(way));
                if (aim.FirstPerson) turn *= Quaternion.Euler(0, 0, -aim.Head.Lean);
                Camera.transform.SetPositionAndRotation(_lastEye = CourseView.ToUnity(eye), _lastTurn = turn);
                return aim.FirstPerson ? Eyes.Vertical(ArenaPrefs.View) : outside;
            }
            // Out of their eyes and back, to see them fall.
            _dead += dt;
            if (Arena.Mode.OneLife && _dead > WatchAfter && Watch(dt)) return outside;
            float k = Mathf.SmoothStep(0, 1, _dead / FallTime);
            var from = CourseView.ToUnity(Aim.Behind(Arena.Run, feet, Arena.You.Yaw, 0.55f, 0));
            var to = Vector3.Lerp(_lastEye, from, k);
            var towards = Quaternion.LookRotation(_you.Shown + Vector3.up * 0.7f - from);
            Camera.transform.SetPositionAndRotation(to, Quaternion.Slerp(_lastTurn, towards, k));
            return Mathf.Lerp(aim.FirstPerson ? Eyes.Vertical(ArenaPrefs.View) : outside, outside, k);
        }

        /// <summary>Over the shoulder of someone who's still in: whoever beat them to begin with, and someone else with each click. False if nobody is.</summary>
        private bool Watch(float dt)
        {
            bool cut = false;
            _watchedOut = _watched == null || _watched.IsAlive ? 0 : _watchedOut + dt;
            if (_watched == null || _watchNext || _watchedOut > WatchedOut)
            {
                var beat = _watched == null ? _beatYou : null;
                int from = (_watched ?? Arena.You).Index, count = Arena.Fighters.Count;
                for (int i = 1; i <= count && (beat == null || !beat.IsAlive); i++) beat = Arena.Fighters[(from + i) % count];
                if (beat.IsAlive && beat != _watched) { _watched = beat; cut = true; }
                _watchNext = false;
            }
            Hud.Watched = _watched;
            if (_watched == null) return false;
            _watchYaw = cut ? _watched.Yaw : Mathf.LerpAngle(_watchYaw * Mathf.Rad2Deg, _watched.Yaw * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * WatchTurn)) * Mathf.Deg2Rad;
            var feet = _views[_watched.Index].Shown;
            var eye = CourseView.ToUnity(Aim.Behind(Arena.Run, Rules(feet), _watchYaw, 0.22f, 0));
            var ahead = new Vector3(Mathf.Sin(_watchYaw), 0, Mathf.Cos(_watchYaw));
            Camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(feet + Vector3.up * 1.25f + ahead * 6 - eye));
            return true;
        }

        /// <summary>Whoever won, or the best of those on their feet if the winner was out for the last bout.</summary>
        private Fighter Standing()
        {
            if (!Arena.Mode.OneLife || Arena.Winner.IsAlive) return Arena.Winner;
            foreach (var f in Arena.Table) if (f.IsAlive) return f;
            return Arena.Winner;
        }

        /// <summary>Slowly round whoever won.</summary>
        private void Circle(Fighter winner, float away, float above)
        {
            var at = _views[winner.Index].Shown + Vector3.up * 1.05f;
            float turn = (winner.Yaw * Mathf.Rad2Deg + 160 + _round) * Mathf.Deg2Rad;
            var step = new Vector3(Mathf.Sin(turn) * away, above, Mathf.Cos(turn) * away);
            float clear = Arena.Run.Cover(Rules(at), Rules(step)).Share;
            var eye = at + step * (clear < 1 ? Mathf.Max(0.2f, clear - 0.08f) : 1);
            Camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
        }

        private void DrawGun(Fighter you, ArenaAim aim, bool over, float dt)
        {
            bool inView = aim.FirstPerson && you.IsAlive && !over && !_voting && you.Held != null; // through a scope too, so its bolt and kick carry on
            if (Controls.TakeInspect() && inView && !you.Scoped) Gun.Inspect();
            if (inView)
            {
                var v = you.Velocity;
                var motor = you.Body.Motor;
                bool climbs = motor.State == RunnerState.Hanging || motor.State == RunnerState.Climbing;
                Gun.Draw(new GunPose
                {
                    Smacks = you.Smacks, Climbs = climbs && !motor.IsVaulting, Vaults = climbs && motor.IsVaulting,
                    Ledge = CourseView.ToUnity(you.Body.LedgeAt), Along = new Vector3(motor.LedgeDirection.Y, 0, -motor.LedgeDirection.X),
                    Held = you.Held, Aimed = aim.Aimed, Stride = aim.Head.Stride, Running = aim.Head.Running, Speed = Mathf.Sqrt(v.X * v.X + v.Z * v.Z), Rising = v.Y, Across = v.X * Mathf.Cos(you.Yaw) - v.Z * Mathf.Sin(you.Yaw),
                    Grounded = you.Body.Standing != null, Sliding = you.Body.Motor.IsSliding, Turned = _turned
                }, dt);
            }
            else Gun.Hide();
            _turned = Vector2.zero;
            Shots.YourBarrel = you.Scoped ? Camera.transform.TransformPoint(0.05f, -0.14f, 0.6f) : inView ? Gun.Barrel : _you.Gun.Barrel;
            if (!_paused) Shots.Draw(Arena.Bullets, _part, dt);
        }

        private static Point Rules(Vector3 v) => new Point(v.x, v.y, v.z);
    }
}
