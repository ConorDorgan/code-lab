using System.Collections.Generic;
using FootRace.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootRace
{
    /// <summary>Draws someone in an arena: their runner, the gun in their hands, their name, and a bubble while nothing can hurt them.</summary>
    public sealed class FighterView
    {
        private const float TurnSpeed = 18, GetUpTime = 0.5f, FadeTime = 0.45f;
        private const float NameUp = 1.95f, NameSize = 2.4f, NameGrows = 0.05f, NameNear = 3, NameFar = 32, NameWithin = 5; // the last is degrees from the crosshair

        public readonly Fighter Fighter;
        /// <summary>Where they're drawn, at their feet.</summary>
        public Vector3 Shown { get; private set; }
        public Animator Animator { get; }
        public GunInHand Gun { get; }
        /// <summary>They've won, and are pleased about it.</summary>
        public bool Cheers;

        private readonly Transform _body;
        private readonly TextMeshPro _name;
        private readonly Renderer _bubble;
        private readonly HitFlash _flash;
        private readonly Sounds _sounds;
        private readonly bool _isYou;
        private readonly BodyMotion _motion;
        private readonly List<Renderer> _parts = new List<Renderer>();
        private readonly OwnHat _hat;
        private Quaternion _turned = Quaternion.identity;
        private Vector3 _before;
        private int _hits, _respawns, _changes = -1;
        private float _gettingUp;
        private bool _wasLimp, _hidden, _fading, _outlined;

        public FighterView(Fighter fighter, bool isYou, ModelLibrary library, Transform parent, TMP_Text label, Sounds sounds)
        {
            Fighter = fighter;
            _isYou = isYou;
            _sounds = sounds;
            _before = Shown = CourseView.ToUnity(fighter.Position);
            _body = library.Put("runner", parent, Shown);
            var model = _body.GetChild(0).gameObject;
            Dresser.Dress(model.transform, StyleOf(fighter, isYou), ShirtOf(fighter, isYou), forGood: !isYou);
            if (isYou) (_hat = new OwnHat(model.transform)).Wear(StyleOf(fighter, true));
            if (!model.TryGetComponent(out Animator animator)) animator = model.AddComponent<Animator>();
            Animator = animator;
            animator.runtimeAnimatorController = library.Runner;
            animator.applyRootMotion = false;
            animator.cullingMode = isYou ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
            _motion = BodyMotion.On(animator);
            _flash = new HitFlash(_body, library.HitRim, library.Dissolve);
            Gun = _body.gameObject.AddComponent<GunInHand>();
            Gun.Animator = animator;
            Gun.Library = library;
            Gun.Style = StyleOf(fighter, isYou);
            Gun.Shirt = ShirtOf(fighter, isYou);

            _bubble = library.Shape(PrimitiveType.Sphere, library.Faint, ModelLibrary.Colour("#7fe3ff", 0.2f), parent, Vector3.zero, new Vector3(1.35f, 1.95f, 1.35f));
            _bubble.gameObject.SetActive(false);

            _name = new GameObject("Name").AddComponent<TextMeshPro>();
            _name.transform.SetParent(parent, false);
            _name.text = fighter.Name;
            _name.fontSize = NameSize;
            _name.font = label.font;
            _name.fontSharedMaterial = label.fontSharedMaterial;
            _name.alignment = TextAlignmentOptions.Bottom;
            _name.textWrappingMode = TextWrappingModes.NoWrap;
            _name.rectTransform.sizeDelta = new Vector2(6, 0.5f);
            _name.rectTransform.pivot = new Vector2(0.5f, 0);
            _name.color = Color.Lerp(ColourOf(fighter), Color.white, 0.55f);
            _name.gameObject.SetActive(false);
        }

        /// <summary>You wear what you've picked even before anyone else is told.</summary>
        public static Style StyleOf(Fighter f, bool isYou) => isYou ? Comfort.Style : f.Style;
        /// <summary>Their team's shirt if there are teams. Bots wear their seat's colour, and people the one they picked.</summary>
        public static Color ShirtOf(Fighter f, bool isYou) => f.Team > 0 || !isYou && f.Bot != null ? ColourOf(f) : Dresser.Shirt(StyleOf(f, isYou), f.Colour) ?? Dresser.Colour(StyleOf(f, isYou), StylePart.Main);
        /// <summary>Their name's colour: their team's if there are teams, or their seat's.</summary>
        public static Color ColourOf(Fighter f) => f.Team > 0 ? TeamColour(f.Team) : RunnerColours.Get(f.Colour);
        public static Color TeamColour(int team) => ModelLibrary.Colour(team == 1 ? "#ff6b1a" : "#2f7bff");

        /// <summary>For the player seen through their own eyes: how many steps they've taken by the way the view moves.</summary>
        public int? InHead;
        private readonly Footsteps _feet = new Footsteps();

        /// <summary>The round hasn't begun, so nobody needs to see who's safe.</summary>
        public bool Waits;
        private float _faded; // how long they've been fading away

        /// <summary>A shot of this much went into them, going this way.</summary>
        public void Flinch(Vector3 way, float amount, bool head)
        {
            if (Fighter.IsAlive && !Fighter.Body.IsLimp) _motion.Flinch(way, Mathf.InverseLerp(5, 55, amount), head);
        }

        /// <summary>Call before each tick.</summary>
        public void Remember() => _before = CourseView.ToUnity(Fighter.Position);

        /// <summary>hidden leaves only their shadow, for seeing through their eyes.</summary>
        public void Draw(float part, float dt, Camera camera, bool hidden, bool outlined, bool friend)
        {
            var body = Fighter.Body;
            var now = CourseView.ToUnity(Fighter.Position);
            bool back = _respawns != body.Respawns;
            _respawns = body.Respawns;
            if (back)
            {
                _before = now;
                _motion.Clear();
                _wasLimp = _fading = false;
                _gettingUp = 0;
                _flash.DissolveIn(0.35f, HitFlash.SpawnEdge);
            }
            Shown = Vector3.Lerp(_before, now, part);
            if (_hits != body.Hits && Fighter.IsAlive) _flash.Start();
            _hits = body.Hits;
            if (body.IsDown && !_fading && body.BackIn < FadeTime) { _fading = true; _flash.DissolveOut(FadeTime, HitFlash.KoEdge); }
            _faded = _fading ? _faded + dt : 0;
            _flash.Draw(dt);
            Animate(dt);

            float pitch = Fighter.Pitch * Mathf.Rad2Deg;
            var state = body.Motor.State;
            Gun.Busy = Cheers || body.IsLimp || body.IsDown || state != RunnerState.Normal && state != RunnerState.WallRunning; // hands are full
            Gun.Draw(_faded > FadeTime * 0.6f ? null : Fighter.Held, Fighter.Aimed > 0.5f, pitch, Fighter.Smacks, dt);
            Hide(hidden);
            if (_outlined != outlined) Outlines.Set(_body, (_outlined = outlined) ? Outlines.Target : null);

            bool safe = Fighter.IsAlive && Fighter.Safe && !hidden && !Waits;
            if (_bubble.gameObject.activeSelf != safe) _bubble.gameObject.SetActive(safe);
            if (safe) _bubble.transform.position = Shown + Vector3.up * 0.8f;
            DrawName(camera, hidden, friend);
        }

        private void DrawName(Camera camera, bool hidden, bool friend)
        {
            var from = camera.transform.position;
            var away = Shown + Vector3.up - from;
            float far = away.magnitude;
            // Someone's name shows when they're looked at. Walls hide it, as they do everything else.
            bool shown = !hidden && Fighter.IsAlive && far > NameNear && (friend || far < NameFar && Vector3.Angle(camera.transform.forward, away) < NameWithin);
            if (_name.gameObject.activeSelf != shown) _name.gameObject.SetActive(shown);
            if (!shown) return;
            _name.transform.SetPositionAndRotation(Shown + Vector3.up * NameUp, Quaternion.LookRotation(away));
            _name.transform.localScale = Vector3.one * Mathf.Max(1, far * NameGrows);
        }

        private void Animate(float dt)
        {
            var body = Fighter.Body;
            var facing = new Vector3(body.Motor.Facing.X, 0, body.Motor.Facing.Y);
            _body.position = Shown;
            _body.rotation = _turned = Quaternion.Slerp(_turned, Quaternion.LookRotation(facing), Mathf.Min(1, dt * TurnSpeed));
            var v = body.Velocity;
            var velocity = new Vector3(v.X, 0, v.Z);
            float speed = velocity.magnitude;
            Animator.speed = 1;
            if (_wasLimp && !body.IsLimp) _gettingUp = GetUpTime;
            _wasLimp = body.IsLimp;
            _gettingUp = Mathf.Max(0, _gettingUp - dt);
            string clip = Cheers && body.Standing != null ? "Victory" : Runner.PickAnimation(body, speed, _gettingUp > 0);
            _motion.Draw(clip, CourseView.ToUnity(v), facing, body.Standing != null, dt);
            _body.rotation *= _motion.Tip;

            if (Fighter.IsAlive) _feet.Hear(_sounds, _motion, Shown, speed, _isYou, InHead);
        }

        /// <summary>Their gun is made when it's first held, so this looks again whenever that changes.</summary>
        private void Hide(bool hide)
        {
            if (hide == _hidden && _changes == Fighter.Changes) return;
            _hidden = hide;
            _changes = Fighter.Changes;
            _body.GetComponentsInChildren(true, _parts);
            foreach (var p in _parts) p.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        /// <summary>Once the camera's in place, for the player's own runner.</summary>
        public void KeepClear(Vector3 eye) => _hat?.Look(Shown, eye, _hidden);

        /// <summary>Holds still while the game's paused.</summary>
        public void Freeze() => Animator.speed = 0;
    }
}
