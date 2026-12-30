using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>Plays sounds by file name, like editor/sound.js: the same sound again cuts the last one off.</summary>
    public sealed class Sounds : MonoBehaviour
    {
        private const float Loudest = 0.62f; // the usual setting of 80% gives half volume, as in the browser

        public AudioClip[] Clips = new AudioClip[0];

        private readonly Dictionary<string, AudioSource> _sources = new Dictionary<string, AudioSource>();

        private void Awake()
        {
            foreach (var clip in Clips)
            {
                clip.LoadAudioData(); // now, or the first time each one plays would hold the game up
                var source = gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                source.volume = Comfort.Volume * Loudest;
                source.playOnAwake = false;
                _sources[clip.name] = source;
            }
        }

        public void Play(string sound)
        {
            if (_sources.TryGetValue(sound, out var source)) source.Play();
            else Debug.LogError($"There's no sound called {sound}. Rebuild the courses scene if it's new.");
        }

        private void OnApplicationFocus(bool here) => AudioListener.volume = here || Comfort.SoundAway || Application.isEditor ? 1 : 0;

        /// <summary>volume is 0 to 1.</summary>
        public void SetVolume(float volume)
        {
            foreach (var source in _sources.Values) source.volume = volume * Loudest;
        }
    }
}
