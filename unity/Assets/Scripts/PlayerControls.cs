using UnityEngine;
using UnityEngine.InputSystem;

namespace FootRace
{
    /// <summary>
    /// The player's mouse and keyboard, with the same keys and mouse speed as the browser version (editor/app.js and editor/mouse.js).
    /// The game waits while the mouse is free: Esc frees it, and Game takes it back from a menu button.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class PlayerControls : MonoBehaviour
    {
        private const float Turn = 0.0022f; // radians per pixel
        private const float Settle = 0.1f, Jolt = 600; // the mouse can jump just after it's captured

        public bool Playing { get; private set; }

        /// <summary>Right and forward, relative to the camera.</summary>
        public Vector2 Stick { get; private set; }
        public bool JumpHeld { get; private set; }
        /// <summary>Ctrl or C is held.</summary>
        public bool SlideHeld { get; private set; }
        /// <summary>Right click is held.</summary>
        public bool AimHeld { get; private set; }

        private Vector2 _turn;
        private bool _jump, _dive, _shove, _use, _switch, _hook, _restart;
        private float _capturedAt;

        private void OnDisable() => Capture(false);
        private void OnApplicationFocus(bool focused) { if (!focused) Capture(false); }

        public void Capture(bool on)
        {
            Playing = on;
            _capturedAt = Time.unscaledTime;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
            Stick = Vector2.zero;
            JumpHeld = AimHeld = SlideHeld = false;
            _turn = Vector2.zero;
            Forget();
        }

        private void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (!Playing) return;
            if (keys != null)
            {
                if (keys.escapeKey.wasPressedThisFrame) { Capture(false); return; }
                float Axis(bool plus, bool minus) => (plus ? 1 : 0) - (minus ? 1 : 0);
                Stick = Vector2.ClampMagnitude(new Vector2(
                    Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed),
                    Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed)), 1);
                JumpHeld = keys.spaceKey.isPressed;
                SlideHeld = keys.leftCtrlKey.isPressed || keys.cKey.isPressed;
                _jump |= keys.spaceKey.wasPressedThisFrame;
                _dive |= keys.eKey.wasPressedThisFrame;
                _shove |= keys.fKey.wasPressedThisFrame;
                _switch |= keys.qKey.wasPressedThisFrame;
                _hook |= keys.gKey.wasPressedThisFrame;
                _restart |= keys.rKey.wasPressedThisFrame;
            }
            if (mouse == null) return;
            AimHeld = mouse.rightButton.isPressed;
            if (Time.unscaledTime - _capturedAt < Settle) return;
            var moved = mouse.delta.ReadValue();
            if (Mathf.Abs(moved.x) + Mathf.Abs(moved.y) >= Jolt) return;
            _use |= mouse.leftButton.wasPressedThisFrame;
            _turn += new Vector2(moved.x, -moved.y) * (Turn * Comfort.MouseSpeed);
        }

        // A press counts until a tick uses it, since a frame can have no tick.
        public bool TakeJump() => Take(ref _jump);
        public bool TakeDive() => Take(ref _dive);
        public bool TakeShove() => Take(ref _shove);
        public bool TakeUse() => Take(ref _use);
        public bool TakeSwitch() => Take(ref _switch);
        public bool TakeHook() => Take(ref _hook);
        public bool TakeRestart() => Take(ref _restart);
        public void Forget() => _jump = _dive = _shove = _use = _switch = _hook = _restart = false;

        /// <summary>How far the mouse has turned the view since last asked, right and down.</summary>
        public Vector2 TakeTurn()
        {
            var turn = _turn;
            _turn = Vector2.zero;
            return turn;
        }

        private static bool Take(ref bool pressed)
        {
            bool was = pressed;
            pressed = false;
            return was;
        }
    }
}
