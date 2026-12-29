using System;
using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A rule, a pick-up's chance or one of the player's settings: a slider, a switch for something that's on or off, or a stepper for one of a few.</summary>
    public sealed class SettingRow : MonoBehaviour
    {
        public TMP_Text Label, Value;
        public UnityEngine.UI.RawImage Icon;
        public UnityEngine.UI.Slider Slider;
        public UnityEngine.UI.Button Switch;
        public UnityEngine.UI.Image SwitchBack;
        public RectTransform Knob;
        [Header("Only in Settings")]
        public Stepper Stepper;
        public TMP_Text Choice;
        public CanvasGroup Shade;
        [Tooltip("Shown when it isn't at its usual value.")]
        public GameObject Mark;
        public Color Usual, Changed, On, Off;

        /// <summary>The part that's selected and changed.</summary>
        public UnityEngine.UI.Selectable Main => Stepper && Stepper.gameObject.activeSelf ? Stepper : Switch.gameObject.activeSelf ? Switch : (UnityEngine.UI.Selectable)Slider;

        private const float KnobWay = 26, Unusable = 0.4f;
        private float _step = 1, _knob;

        public void Set(string label, float low, float high, float step, bool isSwitch, Texture icon, Action<float> changed)
        {
            name = Label.text = label;
            _step = step;
            Slider.minValue = low / step;
            Slider.maxValue = high / step;
            Slider.wholeNumbers = true;
            Slider.onValueChanged.AddListener(v => { changed(v * _step); MenuButton.Heard("menu_tally"); });
            Switch.onClick.AddListener(() => changed(Slider.value > 0 ? 0 : 1));
            Slider.gameObject.SetActive(!isSwitch);
            Switch.gameObject.SetActive(isSwitch);
            if (Stepper) Stepper.gameObject.SetActive(false);
            if (Icon && icon) Icon.texture = icon;
            gameObject.SetActive(true);
        }

        /// <summary>moved is given -1 or 1.</summary>
        public void SetChoice(string label, Texture icon, Action<int> moved)
        {
            name = Label.text = label;
            Slider.gameObject.SetActive(false);
            Switch.gameObject.SetActive(false);
            Value.gameObject.SetActive(false);
            Stepper.Moved = moved;
            if (icon) Icon.texture = icon;
        }

        /// <summary>waiting is chosen but not used yet.</summary>
        public void ShowChoice(string words, bool waiting)
        {
            Choice.text = words;
            Label.color = Choice.color = waiting ? Changed : Usual;
            Mark.SetActive(waiting);
        }

        public void Usable(bool usable)
        {
            Main.interactable = usable;
            Shade.alpha = usable ? 1 : Unusable;
        }

        public void Show(float value, string words, bool custom)
        {
            Slider.SetValueWithoutNotify(Mathf.Round(value / _step));
            Value.text = words;
            Label.color = Value.color = custom ? Changed : Usual;
            Mark.SetActive(custom);
            SwitchBack.color = value > 0 ? On : Off;
        }

        private void Update()
        {
            if (!Switch.gameObject.activeSelf) return;
            _knob = Mathf.Lerp(_knob, Slider.value > 0 ? 1 : -1, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 24));
            Knob.anchoredPosition = new Vector2(_knob * KnobWay, Knob.anchoredPosition.y);
        }
    }
}
