using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>Who's talking, down the side of the screen, while they play. In the room it's on their cards instead, and this says how to talk.</summary>
    public sealed class VoiceList : MonoBehaviour
    {
        private const float Gap = 46, Stays = 0.35f, Quick = 16;

        public CanvasGroup[] Rows = new CanvasGroup[0];
        public TMP_Text[] Names = new TMP_Text[0];
        public UnityEngine.UI.Image[] Marks = new UnityEngine.UI.Image[0];
        public GameObject Hint, NoMic;
        public Color Yours;

        private float[] _shown;
        private ushort[] _who; // 0 is nobody, and 65535 is this player
        private Menus _menus;

        private void Awake()
        {
            _shown = new float[Rows.Length];
            _who = new ushort[Rows.Length];
            _menus = GetComponentInParent<Menus>(true);
            foreach (var r in Rows) r.alpha = 0;
        }

        private void Update()
        {
            var voices = Voices.Here;
            if (!voices) return;
            bool plays = !_menus || !_menus.IsOpen;
            if (plays && voices.Talking) Show(ushort.MaxValue, "You", Yours);
            if (plays) foreach (var t in voices.Talkers) if (t.IsTalking) Show(t.Id, t.Name, RunnerColours.Get(t.Colour));
            float dt = Time.unscaledDeltaTime, at = 0;
            for (int i = 0; i < Rows.Length; i++)
            {
                _shown[i] -= dt;
                bool on = _shown[i] > 0;
                Rows[i].alpha = Mathf.MoveTowards(Rows[i].alpha, on ? 1 : 0, dt * 8);
                if (!on && Rows[i].alpha <= 0) { _who[i] = 0; continue; }
                var rect = (RectTransform)Rows[i].transform;
                rect.anchoredPosition = new Vector2(0, Mathf.Lerp(rect.anchoredPosition.y, -at, 1 - Mathf.Exp(-dt * Quick)));
                at += Gap;
                float size = _who[i] == ushort.MaxValue ? 0.9f + voices.Loudness * 0.35f : 1.05f;
                Marks[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(Marks[i].rectTransform.localScale.x, size, 1 - Mathf.Exp(-dt * Quick));
            }
            bool waits = voices.HasCompany && _menus && _menus.LobbyScreen.activeInHierarchy;
            Set(Hint, waits && !Comfort.VoiceOpen && !voices.NoMicrophone);
            Set(NoMic, waits && voices.NoMicrophone);
        }

        private static void Set(GameObject what, bool on) { if (what.activeSelf != on) what.SetActive(on); }

        private void Show(ushort id, string name, Color colour)
        {
            int to = -1;
            for (int i = 0; i < _who.Length; i++) if (_who[i] == id) to = i;
            for (int i = 0; to < 0 && i < _who.Length; i++) if (_who[i] == 0) to = i;
            if (to < 0) return;
            if (_who[to] != id)
            {
                _who[to] = id;
                int above = 0;
                for (int i = 0; i < to; i++) if (_who[i] != 0) above++;
                ((RectTransform)Rows[to].transform).anchoredPosition = new Vector2(0, -above * Gap);
            }
            _shown[to] = Stays;
            Names[to].text = name;
            Marks[to].color = colour;
        }
    }
}
