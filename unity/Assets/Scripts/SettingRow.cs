using System;
using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>A rule or pick-up chance in Match Setup: a slider, or a button for something that's on or off.</summary>
    public sealed class SettingRow : MonoBehaviour
    {
        public TMP_Text Label, Value;
        public UnityEngine.UI.RawImage Icon;
        public UnityEngine.UI.Slider Slider;
        public UnityEngine.UI.Button Switch;
        public Color Usual, Changed;

        private float _step = 1;

        public void Set(string label, float low, float high, float step, bool isSwitch, Texture icon, Action<float> changed)
        {
            name = Label.text = label;
            _step = step;
            Slider.minValue = low / step;
            Slider.maxValue = high / step;
            Slider.wholeNumbers = true;
            Slider.onValueChanged.AddListener(v => changed(v * _step));
            Switch.onClick.AddListener(() => changed(Slider.value > 0 ? 0 : 1));
            Slider.gameObject.SetActive(!isSwitch);
            Switch.gameObject.SetActive(isSwitch);
            Value.gameObject.SetActive(!isSwitch);
            if (Icon) Icon.texture = icon;
            gameObject.SetActive(true);
        }

        public void Show(float value, string words, bool custom)
        {
            Slider.SetValueWithoutNotify(Mathf.Round(value / _step));
            Value.text = Switch.GetComponentInChildren<TMP_Text>().text = words;
            Label.color = Value.color = custom ? Changed : Usual;
        }
    }
}
