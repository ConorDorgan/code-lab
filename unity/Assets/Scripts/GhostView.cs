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
        private const string Hair = "Hair_Spiky";
        private static readonly int RunSpeed = UnityEngine.Animator.StringToHash("RunSpeed");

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
        private readonly Gait _gait = new Gait();
        private Quaternion _turned = Quaternion.identity; // before leaning
        private Vector3 _before;
        private string _playing, _arms;
        private Transform _held;
        private ItemDef _holding;
        private WeaponDef _weapon;
        private float _raised;
        private bool _outlined;
        private readonly ClubInHand _club;
        private int _hits, _swings;

        public GhostView(Ghost ghost, ModelLibrary library, Transform parent, TMP_Text label)
        {
            Ghost = ghost;
            _library = library;
            _before = Shown = CourseView.ToUnity(ghost.Position);
            _body = library.Put("runner", parent, Shown);
            var model = _body.GetChild(0).gameObject;
            foreach (var part in model.GetComponentsInChildren<Transform>(true))
                if (part.name.StartsWith("Hair_")) part.gameObject.SetActive(part.name == Hair);
            var colour = RunnerColours.Get(ghost.Colour);
            Dress(model.transform, colour);
            if (!model.TryGetComponent(out _animator)) _animator = model.AddComponent<Animator>();
            _animator.runtimeAnimatorController = library.Runner;
            _animator.applyRootMotion = false;
            _animator.keepAnimatorStateOnDisable = true;
            _flash = new HitFlash(_body, library.HitRim, library.Dissolve);
            var bones = _animator.GetComponentsInChildren<Transform>();
            _right = bones.First(b => b.name == "Hand.R");
            _leftHand = bones.First(b => b.name == "Hand.L");

            _club = new ClubInHand(_animator, library);
            _swings = ghost.Swings;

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
            _name.color = Color.Lerp(colour, Color.white, 0.6f);
        }

        /// <summary>Someone's own shirt colour.</summary>
        public static void Dress(Transform model, Color shirt)
        {
            foreach (var part in model.GetComponentsInChildren<Renderer>())
                foreach (var m in part.materials)
                    if (m.name.StartsWith("Shirt")) m.color = shirt;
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
            if (!near) { _club.End(); _swings = Ghost.Swings; return; }

            if (_outlined != (target == Ghost)) Outlines.Set(_body, (_outlined = !_outlined) ? Outlines.Target : null);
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
            velocity.y = 0;
            _animator.SetFloat(RunSpeed, Gait.Pace(velocity, facing));
            string clip = Ghost.Animation;
            _gait.Draw(velocity, _body.forward, clip == "Run" || clip == "Idle", dt);
            _body.rotation *= _gait.Tip;
            if (!_animator.HasState(0, UnityEngine.Animator.StringToHash(clip))) clip = "Idle"; // the name came over the network
            if (clip != _playing) _animator.CrossFadeInFixedTime(_playing = clip, clip == "BellySlide" ? 0.04f : 0.1f, 0, 0);

            if (_holding != Ghost.Item) Hold(Ghost.Item);
            bool upright = clip == "Run" || clip == "Idle" || clip == "Jump" || clip == "Fall" || clip == "Slide" || clip == "Crouch" || clip == "CrouchWalk" || clip.StartsWith("WallRun", System.StringComparison.Ordinal);
            bool raise = _weapon != null && upright && !Ghost.IsLimp && (Ghost.IsAiming || !HandsView.IsDrawn(_weapon));
            _raised += ((raise ? 1 : 0) - _raised) * Mathf.Min(1, dt * RaiseSpeed);
            if (_swings != Ghost.Swings) _club.Swing();
            _swings = Ghost.Swings;
            if (!upright || Ghost.IsLimp) _club.End();
            _club.Step(dt);
            _animator.SetLayerWeight(HandsView.Arms, _raised);
            if (_weapon == null || _raised < 0.01f) { _arms = null; return; }
            string state = HandsView.AimState(_weapon);
            if (_arms != state) _animator.Play(_arms = state, HandsView.Arms, HandsView.IsDrawn(_weapon) ? HandsView.DrawnAt : 0);
        }

        private void Hold(ItemDef item)
        {
            _holding = item;
            if (_held) Object.Destroy(_held.gameObject);
            _held = null;
            _arms = null;
            _weapon = item == null ? null : WeaponCatalog.All.FirstOrDefault(w => w.Id == item.Id);
            if (_weapon != null) _held = HandsView.Hang(_animator, _library, _weapon, _weapon.Id == "bow" ? _leftHand : _right);
            else if (item != null) _held = _library.Put(HandsView.ModelOf(item.Id), _body.parent, Vector3.zero, 0, HandsView.Size(item.Id));
        }

        /// <summary>After the animator has moved the arms: keeps a pick-up in the hand.</summary>
        public void Late()
        {
            _club.Late(Time.deltaTime);
            if (!_held) return;
            bool shown = _body.gameObject.activeSelf && !_club.IsOut; // the chicken takes its place for a moment
            if (_held.gameObject.activeSelf != shown) _held.gameObject.SetActive(shown);
            if (_weapon == null) _held.SetPositionAndRotation(_right.position, _body.rotation);
        }
    }
}
