using System;
using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A rule, a pick-up's chance or one of the player's settings: a slider, or a switch for something that's on or off.</summary>
    public sealed class SettingRow : MonoBehaviour
    {
        public TMP_Text Label, Value;
        public UnityEngine.UI.RawImage Icon;
        public UnityEngine.UI.Slider Slider;
        public UnityEngine.UI.Button Switch;
        public UnityEngine.UI.Image SwitchBack;
        public RectTransform Knob;
        [Tooltip("Shown when it isn't at its usual value.")]
        public GameObject Mark;
        public Color Usual, Changed, On, Off;

        private const float KnobWay = 26;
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
            if (Icon && icon) Icon.texture = icon;
            gameObject.SetActive(true);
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
