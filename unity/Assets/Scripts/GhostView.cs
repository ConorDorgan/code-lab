using System.Linq;
using FootRace.Core;
using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>Someone else's runner: their colour, name, animation, health, and what's in their hand.</summary>
    public sealed class GhostView
    {
        private const float Near = 160, TurnSpeed = 16, RaiseSpeed = 14;
        private const float BarWide = 0.9f, BarTall = 0.13f, BarUp = 1.75f, NameUp = 2.05f, NameSize = 2.6f, NameGrows = 0.05f, NameNear = 3.5f; // closer than this the name would only be in the way

        public Vector3 Shown { get; private set; }
        /// <summary>Where the rope they throw starts.</summary>
        public Vector3 Hand => _right.position;
        public readonly Ghost Ghost;
        public Animator Animator => _animator;

        private readonly ModelLibrary _library;
        private readonly Transform _body, _bar, _left, _right, _leftHand;
        private readonly Renderer _colour;
        private readonly Animator _animator;
        private readonly TextMeshPro _name;
        private readonly HitFlash _flash;
        private readonly BodyMotion _motion;
        private Quaternion _turned = Quaternion.identity; // before leaning
        private Vector3 _before;
        private readonly WeaponArms _arms;
        private BowModel _bow;
        private float _shooting;
        private Transform _held;
        private ItemDef _holding;
        private WeaponDef _weapon;
        private float _raised;
        private bool _outlined, _upright;
        private readonly ClubInHand _club;
        private readonly ItemInHand _item;
        private int _hits, _swings, _shots;

        private readonly Sounds _sounds;
        private readonly CourseRun _run;
        private readonly Footsteps _feet = new Footsteps();

        public GhostView(Ghost ghost, ModelLibrary library, Transform parent, TMP_Text label, Sounds sounds, CourseRun run)
        {
            _sounds = sounds;
            _run = run;
            Ghost = ghost;
            _library = library;
            _before = Shown = CourseView.ToUnity(ghost.Position);
            _body = library.Put("runner", parent, Shown);
            var model = _body.GetChild(0).gameObject;
            Dresser.Dress(model.transform, ghost.Style, Dresser.Shirt(ghost.Style, ghost.Colour), forGood: true);
            if (!model.TryGetComponent(out _animator)) _animator = model.AddComponent<Animator>();
            _animator.runtimeAnimatorController = library.Runner;
            _animator.applyRootMotion = false;
            _animator.keepAnimatorStateOnDisable = true;
            _motion = BodyMotion.On(_animator);
            _flash = new HitFlash(_body, library.HitRim, library.Dissolve);
            var bones = _animator.GetComponentsInChildren<Transform>();
            _right = bones.First(b => b.name == "Hand.R");
            _leftHand = bones.First(b => b.name == "Hand.L");

            _club = new ClubInHand(_animator, library, ghost.Style, Dresser.Shirt(ghost.Style, ghost.Colour));
            _item = new ItemInHand(library, _animator, _right, parent, Dresser.Hands(ghost.Style, Dresser.Shirt(ghost.Style, ghost.Colour) ?? Dresser.Colour(ghost.Style, StylePart.Main)));
            _swings = ghost.Swings;
            _shots = ghost.Shots;
            _arms = new WeaponArms(_animator);

            _bar = new GameObject("Health").transform;
            _bar.SetParent(parent, false);
            library.Shape(PrimitiveType.Cube, library.Glow, ModelLibrary.Colour("#14304a"), _bar, Vector3.zero, new Vector3(BarWide + 0.07f, BarTall + 0.07f, 0.01f));
            _colour = library.Shape(PrimitiveType.Cube, library.Glow, Color.green, _bar, Vector3.zero, Vector3.one);
            _left = _colour.transform;

            _name = new GameObject("Name").AddComponent<TextMeshPro>();
            _name.transform.SetParent(parent, false);
            _name.richText = false; // someone else chose it
            _name.text = ghost.Name;
            _name.fontSize = NameSize;
            _name.font = label.font;
            _name.fontSharedMaterial = label.fontSharedMaterial; // with a dark edge, to be read against anything
            _name.alignment = TextAlignmentOptions.Bottom;
            _name.textWrappingMode = TextWrappingModes.NoWrap;
            _name.rectTransform.sizeDelta = new Vector2(6, 0.5f);
            _name.rectTransform.pivot = new Vector2(0.5f, 0);
            _name.color = Color.Lerp(RunnerColours.Get(ghost.Colour), Color.white, 0.6f);
        }

        public void Remember() => _before = CourseView.ToUnity(Ghost.Position);

        public void Draw(float part, float dt, Vector3 camera, Racer target)
        {
            var now = CourseView.ToUnity(Ghost.Position);
            bool teleported = Vector3.Distance(_before, now) > 2;
            Shown = teleported ? now : Vector3.Lerp(_before, now, part); // cuts when they're put somewhere
            bool near = !Ghost.HasLeft && Mathf.Abs(Shown.z - camera.z) < Near;
            if (_body.gameObject.activeSelf != near) _body.gameObject.SetActive(near);
            _name.gameObject.SetActive(near && Vector3.Distance(Shown, camera) > NameNear);
            float health = Mathf.Max(0.001f, Ghost.Health.Current / Ghost.Health.Most);
            bool hurt = near && health < 1;
            if (_bar.gameObject.activeSelf != hurt) _bar.gameObject.SetActive(hurt);
            if (!near) { _club.End(); _swings = Ghost.Swings; _shots = Ghost.Shots; return; }

            if (_outlined != (target == Ghost)) Outlines.Set(_body, (_outlined = !_outlined) ? Outlines.Target : null);
            if (teleported) _motion.Clear();
            if (teleported) _flash.DissolveIn(0.38f, HitFlash.SpawnEdge);
            if (_hits != Ghost.Hits) _flash.Start();
            _hits = Ghost.Hits;
            _flash.Draw(dt);
            var facing = new Vector3(Ghost.Body.Facing.X, 0, Ghost.Body.Facing.Z);
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            _body.position = Shown;
            _body.rotation = _turned = Quaternion.Slerp(_turned, Quaternion.LookRotation(facing), Mathf.Min(1, dt * TurnSpeed));
            Animate(facing, dt);

            var away = Shown - camera;
            var turn = away.sqrMagnitude > 0.01f ? Quaternion.LookRotation(away) : Quaternion.identity;
            if (hurt)
            {
                _bar.SetPositionAndRotation(Shown + Vector3.up * BarUp, turn);
                _left.localScale = new Vector3(BarWide * health, BarTall, 0.01f);
                _left.localPosition = new Vector3(BarWide * (health - 1) / 2, 0, -0.02f); // shrinks towards its left end
                ModelLibrary.Paint(_colour, ModelLibrary.Colour(health > 0.5f ? "#5fd04a" : health > 0.25f ? "#ffc93c" : "#e23b32"));
            }
            _name.transform.SetPositionAndRotation(Shown + Vector3.up * NameUp, turn);
            _name.transform.localScale = Vector3.one * Mathf.Max(1, away.magnitude * NameGrows); // so it can be read from far away
        }

        private void Animate(Vector3 facing, float dt)
        {
            _animator.speed = Ghost.Effects.Frozen > 0 ? 0 : 1;
            var velocity = CourseView.ToUnity(Ghost.Velocity);
            string clip = Ghost.Animation;
            if (!_animator.HasState(0, UnityEngine.Animator.StringToHash(clip))) clip = "Idle"; // the name came over the network
            _motion.Draw(clip, velocity, facing, OnGround(clip), dt);
            _body.rotation *= _motion.Tip;
            _feet.Hear(_sounds, _motion, Shown, new Vector2(velocity.x, velocity.z).magnitude, false, _run.OnRock(Ghost.Position));

            // What they shot with stays out until the shot is over, even if it was the last.
            if (_shots != Ghost.Shots && _weapon != null) _shooting = _arms.Shoot(_weapon);
            _shots = Ghost.Shots;
            _shooting = Mathf.Max(0, _shooting - dt);
            if (_holding != Ghost.Item && _shooting <= 0) Hold(Ghost.Item);
            bool upright = clip == "Run" || clip == "Idle" || clip == "Jump" || clip == "Fall" || clip == "Slide" || clip == "Crouch" || clip == "CrouchWalk" || clip.StartsWith("WallRun", System.StringComparison.Ordinal);
            bool raise = _weapon != null && upright && !Ghost.IsLimp && (Ghost.IsAiming || Ghost.Drawn > 0 || _shooting > 0 || !HandsView.IsDrawn(_weapon));
            _raised += ((raise ? 1 : 0) - _raised) * Mathf.Min(1, dt * RaiseSpeed);
            if (_swings != Ghost.Swings) _club.Swing();
            _swings = Ghost.Swings;
            _upright = upright && !Ghost.IsLimp;
            if (!_upright) _club.End();
            _club.Step(dt);
            _animator.SetLayerWeight(HandsView.Arms, _raised);
            _arms.Hold(_shooting > 0 ? null : _weapon, Ghost.Drawn, _raised > 0.01f, dt);
        }

        private static bool OnGround(string clip) => clip != "Jump" && clip != "Fall" && clip != "Dive" && !clip.StartsWith("Ledge", System.StringComparison.Ordinal) && !clip.StartsWith("WallRun", System.StringComparison.Ordinal);

        private void Hold(ItemDef item)
        {
            _holding = item;
            if (_held) Object.Destroy(_held.gameObject);
            _held = null;
            _bow = null;
            _weapon = item == null ? null : DrawRules.Find(item.Id);
            if (_weapon != null) _held = HandsView.Hang(_animator, _library, _weapon, _weapon.Id == "bow" ? _leftHand : _right);
            if (_weapon?.Id == "bow") _bow = new BowModel(_held, _library);
        }

        /// <summary>After the animator has moved the arms: keeps a pick-up in the hand. throws is while that arm has the lasso, and ropes while their spear is out.</summary>
        public void Late(bool throws, bool ropes)
        {
            bool shown = _body.gameObject.activeSelf && !_club.IsOut && !throws; // the chicken or the lasso takes its place for a moment
            _item.Show(shown && _weapon == null ? _holding?.Id : null);
            _item.Late(_upright, Time.deltaTime);
            _club.Late(Time.deltaTime); // after the item has let go of that hand
            _bow?.Draw(Ghost.Drawn > 0 ? _right.position + _right.up * HandsView.Palm : (Vector3?)null, Ghost.Drawn, _shooting <= 0, Time.deltaTime);
            if (DrawRules.IsSpear(_weapon) && (ropes || _shooting > 0)) shown = false; // it has left the hand
            if (_held && _held.gameObject.activeSelf != shown) _held.gameObject.SetActive(shown);
        }
    }
}
