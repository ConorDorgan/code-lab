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
        private const float StartPitch = 0.3f;
        private const float LowestPitch = -0.6f, HighestPitch = 1.2f;
        private const float Settle = 0.1f, Jolt = 600; // the mouse can jump just after it's captured

        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = StartPitch;
        public bool Playing { get; private set; }

        /// <summary>Right and forward, relative to the camera.</summary>
        public Vector2 Stick { get; private set; }
        public bool JumpHeld { get; private set; }

        private bool _jump, _dive, _shove, _restart;
        private float _capturedAt;

        /// <summary>Where the camera points, along the ground.</summary>
        public Vector3 Ahead => new Vector3(Mathf.Sin(Yaw), 0, Mathf.Cos(Yaw));

        private void OnDisable() => Capture(false);
        private void OnApplicationFocus(bool focused) { if (!focused) Capture(false); }

        /// <summary>Looks along the course again.</summary>
        public void LookAhead()
        {
            Yaw = 0;
            Pitch = StartPitch;
        }

        public void Capture(bool on)
        {
            Playing = on;
            _capturedAt = Time.unscaledTime;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
            Stick = Vector2.zero;
            JumpHeld = false;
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
                _jump |= keys.spaceKey.wasPressedThisFrame;
                _dive |= keys.eKey.wasPressedThisFrame;
                _shove |= keys.fKey.wasPressedThisFrame;
                _restart |= keys.rKey.wasPressedThisFrame;
            }
            if (mouse == null || Time.unscaledTime - _capturedAt < Settle) return;
            var moved = mouse.delta.ReadValue();
            if (Mathf.Abs(moved.x) + Mathf.Abs(moved.y) >= Jolt) return;
            Yaw += moved.x * Turn;
            Pitch = Mathf.Clamp(Pitch - moved.y * Turn, LowestPitch, HighestPitch);
        }

        // A press counts until a tick uses it, since a frame can have no tick.
        public bool TakeJump() => Take(ref _jump);
        public bool TakeDive() => Take(ref _dive);
        public bool TakeShove() => Take(ref _shove);
        public bool TakeRestart() => Take(ref _restart);
        public void Forget() => _jump = _dive = _shove = _restart = false;

        private static bool Take(ref bool pressed)
        {
            bool was = pressed;
            pressed = false;
            return was;
        }
    }
}
