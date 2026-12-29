using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FootRace
{
    /// <summary>
    /// How anything in the menus feels to choose: it grows and gets a frame when it's selected, and its face sinks on to its edge when pressed.
    /// Pointing at something selects it too, so there's only ever one highlight whether it's a mouse, keys or a gamepad.
    /// </summary>
    public sealed class MenuButton : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, ISubmitHandler
    {
        private const float Speed = 22, Dim = 0.42f, Sink = 0.09f; // seconds a key press keeps it down

        public RectTransform Face;
        public GameObject Frame;
        public CanvasGroup Shade;
        [Tooltip("How far the face sinks, and how much it grows when selected.")]
        public float Depth = 8, Grow = 1.05f;
        public string Pressed = "menu_press";

        /// <summary>Plays a sound by name.</summary>
        public static Action<string> Heard = _ => { };
        /// <summary>The last thing selected was pointed at, so lists shouldn't scroll to it.</summary>
        public static bool ByPointer { get; private set; }
        /// <summary>Selecting makes no sound until then: a screen selects its first button as it opens.</summary>
        public static float QuietUntil;

        private UnityEngine.UI.Selectable _what;
        private Vector2 _rest;
        private float _down, _size = 1, _sunk;
        private bool _held, _selected;

        private void Awake()
        {
            _what = GetComponent<UnityEngine.UI.Selectable>();
            if (Face) _rest = Face.anchoredPosition;
        }

        private void OnEnable()
        {
            _held = false;
            _selected = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
            _down = _sunk = 0;
            _size = 1;
            Draw();
        }

        private void Update()
        {
            float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * Speed);
            _sunk = Mathf.Max(0, _sunk - Time.unscaledDeltaTime);
            _down = Mathf.Lerp(_down, _held || _sunk > 0 ? 1 : 0, k * 1.6f);
            _size = Mathf.Lerp(_size, _selected && _what.IsInteractable() ? Grow : 1, k);
            Draw();
        }

        private void Draw()
        {
            if (Face) Face.anchoredPosition = _rest + Vector2.down * (Depth * _down);
            if (Grow != 1) transform.localScale = Vector3.one * _size;
            if (Frame && Frame.activeSelf != _selected) Frame.SetActive(_selected);
            if (Shade && _what) Shade.alpha = _what.IsInteractable() ? 1 : Dim;
        }

        public void OnSelect(BaseEventData e)
        {
            _selected = true;
            if (!(e is PointerEventData)) ByPointer = e is AxisEventData ? false : ByPointer;
            if (Time.unscaledTime > QuietUntil) Heard("menu_move");
        }

        public void OnDeselect(BaseEventData e) => _selected = false;

        public void OnPointerEnter(PointerEventData e)
        {
            var events = EventSystem.current;
            var now = events.currentSelectedGameObject;
            if (now == gameObject || e.dragging || !_what.IsInteractable()) return;
            if (now && now.TryGetComponent(out TMPro.TMP_InputField typing) && typing.isFocused) return;
            ByPointer = true;
            events.SetSelectedGameObject(gameObject);
        }

        public void OnPointerExit(PointerEventData e) => _held = false;
        public void OnPointerDown(PointerEventData e) => _held = _what.IsInteractable();
        public void OnPointerUp(PointerEventData e) => _held = false;
        public void OnPointerClick(PointerEventData e) => Press();
        public void OnSubmit(BaseEventData e) => Press();

        private void Press()
        {
            if (!_what.IsInteractable() || Pressed.Length == 0) return;
            _sunk = Sink;
            Heard(Pressed);
        }
    }
}
