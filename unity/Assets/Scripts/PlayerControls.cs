using UnityEngine;
using UnityEngine.InputSystem;

namespace FootRace
{
    /// <summary>
    /// The player's mouse and keyboard.
    /// The game waits while the mouse is free: Esc frees it, and Game takes it back from a menu button.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class PlayerControls : MonoBehaviour
    {
        private const float Turn = 0.0022f; // radians per pixel
        private const float Settle = 0.1f, Settled = 0.5f, Jolt = 600; // the mouse can jump just after it's captured. Later, a big move is a real flick.

        public bool Playing { get; private set; }

        /// <summary>Right and forward, relative to the camera.</summary>
        public Vector2 Stick { get; private set; }
        public bool JumpHeld { get; private set; }
        /// <summary>Ctrl or C is held.</summary>
        public bool SlideHeld { get; private set; }
        /// <summary>Right click is held.</summary>
        public bool AimHeld { get; private set; }
        /// <summary>Left click is held.</summary>
        public bool FireHeld { get; private set; }
        /// <summary>Tab is held.</summary>
        public bool ScoresHeld { get; private set; }
        /// <summary>A gamepad works too: sticks to move and look, triggers to aim and fire. Only arenas ask for it.</summary>
        public bool Pad { get; set; }

        private const float PadAcross = 3.6f, PadDown = 2.3f, PadRest = 0.14f; // radians a second, and how far a stick can be off centre

        private readonly MouseSteady _mouse = new MouseSteady();
        private Vector2 _turn;
        private bool _jump, _dive, _shove, _use, _switch, _hook, _lasso, _restart, _reload, _view, _inspect, _wheel, _padFired;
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
            JumpHeld = AimHeld = SlideHeld = FireHeld = ScoresHeld = _padFired = false;
            _turn = Vector2.zero;
            _mouse.Clear();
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
                _lasso |= keys.tKey.wasPressedThisFrame;
                _restart |= keys.rKey.wasPressedThisFrame;
                _reload |= keys.rKey.wasPressedThisFrame;
                _view |= keys.vKey.wasPressedThisFrame;
                _inspect |= keys.xKey.wasPressedThisFrame;
                ScoresHeld = keys.tabKey.isPressed;
            }
            AimHeld = mouse != null && mouse.rightButton.isPressed;
            FireHeld = mouse != null && mouse.leftButton.isPressed && Time.unscaledTime - _capturedAt >= Settle;
            if (Pad && Gamepad.current != null && !ReadPad(Gamepad.current)) return;
            if (mouse == null) return;
            _wheel |= mouse.scroll.ReadValue().y != 0;
            if (Time.unscaledTime - _capturedAt < Settle) return;
            var moved = mouse.delta.ReadValue();
            if (Mathf.Abs(moved.x) + Mathf.Abs(moved.y) >= Jolt && Time.unscaledTime - _capturedAt < Settled) return;
            _use |= mouse.leftButton.wasPressedThisFrame;
            var steady = _mouse.Step(new System.Numerics.Vector2(moved.x, moved.y), Time.unscaledDeltaTime, Comfort.MouseSteady);
            _turn += new Vector2(steady.X, -steady.Y) * (Turn * Comfort.MouseSpeed);
        }

        /// <summary>False when it's opened the pause menu.</summary>
        private bool ReadPad(Gamepad pad)
        {
            if (pad.startButton.wasPressedThisFrame) { Capture(false); return false; }
            var move = Rested(pad.leftStick.ReadValue());
            if (move != Vector2.zero) Stick = move;
            JumpHeld |= pad.buttonSouth.isPressed;
            SlideHeld |= pad.buttonEast.isPressed;
            _shove |= pad.rightStickButton.wasPressedThisFrame;
            _jump |= pad.buttonSouth.wasPressedThisFrame;
            _dive |= pad.leftShoulder.wasPressedThisFrame;
            _lasso |= pad.rightShoulder.wasPressedThisFrame;
            _reload |= pad.buttonWest.wasPressedThisFrame;
            _switch |= pad.buttonNorth.wasPressedThisFrame;
            _view |= pad.dpad.down.wasPressedThisFrame;
            _inspect |= pad.dpad.up.wasPressedThisFrame;
            ScoresHeld |= pad.selectButton.isPressed;
            AimHeld |= pad.leftTrigger.ReadValue() > 0.4f;
            bool fires = pad.rightTrigger.ReadValue() > 0.4f;
            _use |= fires && !_padFired;
            _padFired = fires;
            FireHeld |= fires;
            // Gentle near the middle, for small corrections. A stick says how fast to turn, so unlike the mouse it depends on the time.
            var look = Rested(pad.rightStick.ReadValue());
            look *= look.magnitude;
            _turn += new Vector2(look.x * PadAcross, -look.y * PadDown) * Time.unscaledDeltaTime;
            return true;
        }

        private static Vector2 Rested(Vector2 stick)
        {
            float far = stick.magnitude;
            return far <= PadRest ? Vector2.zero : stick / far * Mathf.Min(1, (far - PadRest) / (0.95f - PadRest));
        }

        // A press counts until a tick uses it, since a frame can have no tick.
        public bool TakeJump() => Take(ref _jump);
        public bool TakeDive() => Take(ref _dive);
        public bool TakeShove() => Take(ref _shove);
        public bool TakeUse() => Take(ref _use);
        public bool TakeSwitch() => Take(ref _switch);
        public bool TakeHook() => Take(ref _hook);
        public bool TakeLasso() => Take(ref _lasso);
        public bool TakeRestart() => Take(ref _restart);
        public bool TakeReload() => Take(ref _reload);
        public bool TakeView() => Take(ref _view);
        /// <summary>A good look at the gun in hand.</summary>
        public bool TakeInspect() => Take(ref _inspect);
        /// <summary>The mouse wheel has turned.</summary>
        public bool TakeWheel() => Take(ref _wheel);
        public void Forget() => _jump = _dive = _shove = _use = _switch = _hook = _lasso = _restart = _reload = _view = _inspect = _wheel = false;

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
