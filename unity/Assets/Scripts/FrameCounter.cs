using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>How many frames are being drawn a second, in the corner, when it's asked for.</summary>
    public sealed class FrameCounter : MonoBehaviour
    {
        private const float Every = 0.5f;

        public GameObject Plate;
        public TMP_Text Words;

        private float _time;
        private int _frames;

        private void Update()
        {
            bool on = Picture.Now.ShowRate;
            if (Plate.activeSelf != on) Plate.SetActive(on);
            if (!on) return;
            _frames++;
            _time += Time.unscaledDeltaTime;
            if (_time < Every) return;
            Words.SetText("{0:0} fps", _frames / _time);
            _time = _frames = 0;
        }
    }
}
