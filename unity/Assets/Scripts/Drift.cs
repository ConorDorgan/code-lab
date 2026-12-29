using UnityEngine;

namespace FootRace
{
    /// <summary>Keeps a picture gently moving: rocking, turning round, or its pattern sliding along.</summary>
    public sealed class Drift : MonoBehaviour
    {
        public float Rock, RockTime = 4, Spin; // degrees, seconds, degrees a second
        public Vector2 Slide;                  // of a repeating picture, in pictures a second

        private UnityEngine.UI.RawImage _picture;
        private Quaternion _rest;

        private void Awake()
        {
            _picture = GetComponent<UnityEngine.UI.RawImage>();
            _rest = transform.localRotation;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (Rock != 0 || Spin != 0) transform.localRotation = _rest * Quaternion.Euler(0, 0, Rock * Mathf.Sin(now * 2 * Mathf.PI / RockTime) + Spin * now);
            if (!_picture || Slide == Vector2.zero) return;
            var part = _picture.uvRect;
            part.position = new Vector2(Mathf.Repeat(Slide.x * now, 1), Mathf.Repeat(Slide.y * now, 1));
            _picture.uvRect = part;
        }
    }
}
