using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>Plays sounds by file name, like editor/sound.js: the same sound again cuts the last one off.</summary>
    public sealed class Sounds : MonoBehaviour
    {
        private const float Volume = 0.5f;

        public AudioClip[] Clips = new AudioClip[0];

        public bool Muted { get; private set; }

        private readonly Dictionary<string, AudioSource> _sources = new Dictionary<string, AudioSource>();

        private void Awake()
        {
            foreach (var clip in Clips)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                source.volume = Volume;
                source.playOnAwake = false;
                _sources[clip.name] = source;
            }
        }

        public void Play(string sound)
        {
            if (Muted) return;
            if (_sources.TryGetValue(sound, out var source)) source.Play();
            else Debug.LogError($"There's no sound called {sound}. Rebuild the courses scene if it's new.");
        }

        public void ToggleMute()
        {
            Muted = !Muted;
            if (!Muted) return;
            foreach (var source in _sources.Values) source.Stop();
        }
    }
}
