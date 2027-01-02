using System.Linq;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// The cave's music, under everything else on the courses: calm on the gentle ones and tenser as they get harder. It starts with the running, sinks
    /// behind a pause, and makes way for big hits and for friends talking. The arena has none, so that footsteps are heard.
    /// </summary>
    public sealed class Music : MonoBehaviour
    {
        private const float Muffled = 900, Clear = 22000, Comes = 2.5f, Goes = 1.2f, Loudest = -1f, Paused = 0.4f, Talking = 0.45f;

        /// <summary>From calm to tense.</summary>
        public AudioClip[] Tracks = new AudioClip[0];

        private AudioSource _source;
        private AudioLowPassFilter _filter;
        private AudioClip _wanted;
        private object _race;
        private int _askedAt = -9;
        private bool _muffled;
        private float _in, _open = 1, _room = 1;

        public string Playing => _source.isPlaying ? _source.clip.name : null;
        public float Level => _source.volume;

        private void Awake()
        {
            var go = new GameObject("Music");
            go.transform.SetParent(transform, false);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.volume = 0;
            _source.priority = 0; // never the one dropped when a lot is going on
            _filter = go.AddComponent<AudioLowPassFilter>();
            _filter.cutoffFrequency = Clear;
        }

        /// <summary>Which track suits a course, from how hard it is among them all.</summary>
        public static int TrackFor(int place, int courses, int tracks) => courses <= 1 || tracks <= 0 ? 0 : Mathf.Clamp(place * tracks / courses, 0, tracks - 1);

        /// <summary>Asked for every frame a course is on. A race has to have been run before it's heard, so there's none behind the menus.</summary>
        public void Play(int track, object race, bool muffled)
        {
            if (!muffled) _race = race;
            _muffled = muffled;
            if (_race != race || Tracks.Length == 0) return;
            _wanted = Tracks[Mathf.Clamp(track, 0, Tracks.Length - 1)];
            _askedAt = Time.frameCount;
        }

        /// <param name="game">The game's own loudness, with any dip for a big hit.</param>
        public void Mix(float game, bool talking, float dt)
        {
            bool on = Time.frameCount - _askedAt <= 2 && Comfort.Music > 0;
            if (on && _in <= 0 && _source.clip != _wanted) { _source.Stop(); _source.clip = _wanted; }
            bool right = on && _source.clip == _wanted;
            if (right && !_source.isPlaying) _source.Play();
            _in = Mathf.MoveTowards(_in, right ? 1 : 0, dt / (right ? Comes : Goes));
            if (_in <= 0 && !right && _source.isPlaying) _source.Pause(); // carries on from here next time
            _open = Mathf.Lerp(_open, _muffled ? 0 : 1, 1 - Mathf.Exp(-dt * 5));
            _room = Mathf.Lerp(_room, talking ? Talking : 1, 1 - Mathf.Exp(-dt * (talking ? 8 : 1.5f)));
            _filter.enabled = _open < 0.99f;
            _filter.cutoffFrequency = Muffled * Mathf.Pow(Clear / Muffled, _open);
            _source.volume = _in * _in * Comfort.Music * Comfort.Music * AudioMix.DbToLinear(Loudest) * Mathf.Lerp(Paused, 1, _open) * _room * game;
        }
    }
}
