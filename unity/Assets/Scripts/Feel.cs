using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>The player's own settings, kept on this computer. They aren't match rules, so a host can't change them.</summary>
    public static class Comfort
    {
        private static readonly string[] Shakes = { "Off", "Low", "Full" };

        /// <summary>0 to 1.</summary>
        public static float Shake => ShakeStep / 2f;
        /// <summary>0, 1 or 2.</summary>
        public static int ShakeStep { get => PlayerPrefs.GetInt("Screen Shake", 2); set => PlayerPrefs.SetInt("Screen Shake", value); }
        public static string ShakeWords => Shakes[ShakeStep];
        public static bool Flashes { get => PlayerPrefs.GetInt("Flashes", 1) > 0; set => PlayerPrefs.SetInt("Flashes", value ? 1 : 0); }
        public const float UsualVolume = 0.8f;
        /// <summary>Whether sounds carry on while another program is being used.</summary>
        public static bool SoundAway { get => PlayerPrefs.GetInt("Sound Away", 0) > 0; set => PlayerPrefs.SetInt("Sound Away", value ? 1 : 0); }
        /// <summary>0 to 1.</summary>
        public static float Volume { get => PlayerPrefs.GetInt("Volume", (int)(UsualVolume * 100)) / 100f; set => PlayerPrefs.SetInt("Volume", Mathf.RoundToInt(value * 100)); }
        /// <summary>1 is the usual speed.</summary>
        public static float MouseSpeed { get => PlayerPrefs.GetInt("Mouse Speed", 100) / 100f; set => PlayerPrefs.SetInt("Mouse Speed", Mathf.RoundToInt(value * 100)); }
        public static string PlayerName { get => PlayerPrefs.GetString("Player Name", ""); set => PlayerPrefs.SetString("Player Name", value); }

        /// <summary>The player's fastest time on a course with the usual rules, or null.</summary>
        public static float? Best(string course) => PlayerPrefs.HasKey("Best " + course) ? PlayerPrefs.GetFloat("Best " + course) : (float?)null;
        public static void KeepBest(string course, float seconds) => PlayerPrefs.SetFloat("Best " + course, seconds);
    }

    /// <summary>Shakes the picture after a knock. It only turns the camera, so aiming isn't affected.</summary>
    public sealed class Shake
    {
        private const float Fade = 1.6f;                    // a full shake is over in 1 / this seconds
        private const float Nod = 1.8f, Swing = 1.4f, Roll = 2.2f; // most degrees each way

        /// <summary>How shaken it is, 0 to 1. The turning goes by its square, so small knocks hardly show.</summary>
        public float Amount { get; private set; }

        private float _time;

        public void Add(float amount) => Amount = Mathf.Min(1, Amount + amount);
        public void Clear() => Amount = 0;

        public Quaternion Turn(float dt, float strength)
        {
            Amount = Mathf.Max(0, Amount - Fade * dt);
            _time += dt;
            float size = Amount * Amount * strength * Comfort.Shake;
            return size <= 0 ? Quaternion.identity : Quaternion.Euler(Nod * size * Wave(0), Swing * size * Wave(2), Roll * size * Wave(4));
        }

        // Smooth waves rather than a new random place each frame, which would buzz.
        private float Wave(float start) => 0.6f * Mathf.Sin(_time * 47 + start) + 0.4f * Mathf.Sin(_time * 79 + start * 2);
    }

    /// <summary>Turns someone white for a moment when they're hit, at most three times a second.</summary>
    public sealed class HitFlash
    {
        private const float Life = 0.09f, Gap = 0.34f;

        public bool IsOn { get; private set; }

        private readonly List<(Renderer Part, Material[] Usual, Material[] White)> _parts = new List<(Renderer, Material[], Material[])>();
        private float _age = Gap;

        public HitFlash(Transform body, Material glow)
        {
            foreach (var part in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var usual = part.sharedMaterials;
                var white = new Material[usual.Length];
                for (int i = 0; i < white.Length; i++) white[i] = glow;
                _parts.Add((part, usual, white));
            }
        }

        public void Start()
        {
            if (_age < Gap || !Comfort.Flashes) return;
            _age = 0;
            Set(true);
        }

        public void Draw(float dt)
        {
            _age += dt;
            if (IsOn && _age >= Life) Set(false);
        }

        public void Stop()
        {
            if (IsOn) Set(false);
            _age = Gap;
        }

        private void Set(bool on)
        {
            IsOn = on;
            foreach (var (part, usual, white) in _parts)
            {
                if (!part) continue;
                part.sharedMaterials = on ? white : usual;
                if (on) ModelLibrary.Paint(part, Color.white);
                else part.SetPropertyBlock(null);
            }
        }
    }
}
