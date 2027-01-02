using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Pooled, prioritized, bus-mixed audio engine with perceptual dB volume mapping,
    /// anti-fatigue pitch/volume variation, per-sound cooldowns, distance/pan/low-pass
    /// spatialization, dynamic ducking, and a subtle speed-linked wind bed.
    /// </summary>
    public sealed class Sounds : MonoBehaviour
    {
        private const int PoolSize = 32;         // Real gunshots ring on for a second or more
        private const float MasterHeadroomDb = -1.5f;   // Keep dense overlaps comfortably below -1 dBTP
        private const float DuckAttack = 18f;           // Fast dip on hero stingers / big hits
        private const float DuckRelease = 3.2f;         // Gentle ~350 ms recovery (no pumping)
        private const float CrispCutoff = 22000f;
        private const float DistantCutoff = 900f;
        private const float MenuAmbienceCutoff = 600f;
        private const float WindIdleDb = -36f;
        private const float WindFastDb = -19f;

        public AudioClip[] Clips = new AudioClip[0];

        private sealed class Voice
        {
            public AudioSource Source;
            public AudioLowPassFilter Filter;
            public AudioMix.Entry Entry;
            public string ClipName;
            public float BaseGain;       // Before master & duck
            public float DistanceCutoff; // Max cutoff for this voice
            public float StartedAt;
            public float EndsAt;
            public bool Active;
        }

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        // Different recordings of the same thing, called name, name-2, name-3: any of them is played for name.
        private readonly Dictionary<string, List<AudioClip>> _takes = new Dictionary<string, List<AudioClip>>();
        private readonly Dictionary<string, int> _lastTake = new Dictionary<string, int>();
        private readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        private readonly List<Voice> _pool = new List<Voice>(PoolSize);

        /// <summary>Something that goes on for as long as it's near, like a saw. There's one of each, heard from wherever it's loudest.</summary>
        private sealed class Bed
        {
            public AudioSource Source;
            public AudioLowPassFilter Filter;
            public float Level, Loudest, Pan, Far; // Loudest, Pan and Far are for the last place it was heard from this frame
        }
        private readonly Dictionary<string, Bed> _beds = new Dictionary<string, Bed>();
        private const float BedSpeed = 9; // how fast one comes and goes

        private AudioSource _windSource;
        private AudioLowPassFilter _windFilter;

        private float _masterSlider = Comfort.UsualVolume;
        private float _masterLinear;
        private float _duckDb;
        private float _duckTargetDb;
        private float _duckHoldUntil;
        private float _menuBlend = 1f; // 0 = active race, 1 = menu/paused

        private Vector3 _listenerPos;
        private Vector3 _listenerRight = Vector3.right;
        private float _windIntensity;
        private bool _focused = true;

        /// <summary>Exposes current effective master linear gain (after squared perceptual curve).</summary>
        public float MasterGain => _masterLinear;
        public int ActiveVoices
        {
            get
            {
                int n = 0;
                foreach (var v in _pool) if (v.Active) n++;
                return n;
            }
        }
        public float CurrentDuckDb => _duckDb;

        /// <summary>The music under it all, if the scene has any.</summary>
        public Music Music;

        private void Awake()
        {
            foreach (var clip in Clips)
            {
                if (!clip) continue;
                clip.LoadAudioData(); // Preload so first triggers never hitch
                _clips[clip.name] = clip;
                int dash = clip.name.LastIndexOf('-');
                string name = dash > 0 ? clip.name.Substring(0, dash) : clip.name;
                if (!_takes.TryGetValue(name, out var takes)) _takes[name] = takes = new List<AudioClip>();
                takes.Add(clip);
            }

            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject($"Voice_{i}");
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f; // Manual stereo pan & distance curve for crisp 2D/3D consistency
                var filter = go.AddComponent<AudioLowPassFilter>();
                filter.cutoffFrequency = CrispCutoff;
                filter.lowpassResonanceQ = 1f;
                filter.enabled = false;
                _pool.Add(new Voice { Source = source, Filter = filter, DistanceCutoff = CrispCutoff });
            }

            if (_clips.TryGetValue("wind", out var windClip))
            {
                var go = new GameObject("Ambience_Wind");
                go.transform.SetParent(transform, false);
                _windSource = go.AddComponent<AudioSource>();
                _windSource.clip = windClip;
                _windSource.loop = true;
                _windSource.playOnAwake = false;
                _windSource.volume = 0f;
                _windFilter = go.AddComponent<AudioLowPassFilter>();
                _windFilter.cutoffFrequency = MenuAmbienceCutoff;
                _windFilter.lowpassResonanceQ = 1f;
                _windSource.Play();
            }

            SetVolume(Comfort.Volume);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;

            if (now >= _duckHoldUntil) _duckTargetDb = 0f;
            float rate = _duckTargetDb < _duckDb ? DuckAttack : DuckRelease;
            _duckDb = Mathf.Lerp(_duckDb, _duckTargetDb, 1f - Mathf.Exp(-rate * dt));

            foreach (var voice in _pool)
            {
                if (!voice.Active) continue;
                if (!voice.Source.isPlaying || now >= voice.EndsAt + 0.05f)
                {
                    voice.Active = false;
                    voice.Source.Stop();
                    voice.Filter.enabled = false;
                    continue;
                }
                ApplyVoiceMix(voice);
            }

            UpdateWind(dt);
            UpdateBeds(dt);
            if (Music) Music.Mix(_masterLinear * AudioMix.DbToLinear(_duckDb), Voices.Here && Voices.Here.AnyTalking, dt);
        }

        /// <summary>Updates spatial listener, speed-linked wind bed, and menu muffling each frame.</summary>
        public void SetContext(Vector3 cameraPos, Vector3 cameraRight, float playerSpeed, float fallSpeed, bool inMenuOrPaused)
        {
            _listenerPos = cameraPos;
            _listenerRight = cameraRight.sqrMagnitude > 1e-4f ? cameraRight.normalized : Vector3.right;
            float speed01 = Mathf.Clamp01((playerSpeed - 6f) / 18f);
            float fall01 = Mathf.Clamp01((fallSpeed - 8f) / 22f);
            float targetWind = inMenuOrPaused ? 0f : Mathf.Max(speed01 * 0.65f, fall01);
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f);
            _windIntensity = Mathf.Lerp(_windIntensity, targetWind, k);
            _menuBlend = Mathf.Lerp(_menuBlend, inMenuOrPaused ? 1f : 0f, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f));
        }

        /// <summary>Plays a 2D sound (UI, milestones, player's own cues).</summary>
        public void Play(string sound) => Play(sound, 1f);

        /// <summary>Plays a 2D sound scaled by normalized intensity (0..1).</summary>
        public void Play(string sound, float intensity) => PlayInternal(sound, intensity, 0f, 0f, 1f);

        /// <summary>Plays a world-positioned sound with smooth distance attenuation, stereo pan, and low-pass rolloff.</summary>
        public void PlayAt(string sound, Vector3 worldPos, float range, float intensity = 1f)
        {
            float dist = Vector3.Distance(_listenerPos, worldPos);
            if (dist >= range) return;
            float t = Mathf.Clamp01(dist / Mathf.Max(range, 1f));
            // Perceptual falloff: full near player, smoothly drops off toward range edge.
            float atten = (1f - t) * (1f - t);
            float pan = Mathf.Clamp(Vector3.Dot((worldPos - _listenerPos).normalized, _listenerRight) * Mathf.Lerp(0.15f, 0.72f, t), -0.8f, 0.8f);
            float cutoff = Mathf.Lerp(CrispCutoff, DistantCutoff, Mathf.Pow(t, 0.85f));
            PlayInternal(sound, intensity * atten, pan, t, cutoff / CrispCutoff);
        }

        /// <summary>Call every frame for each place something that never stops can be heard from. It fades once nobody does.</summary>
        public void Near(string loop, Vector3 worldPos, float range)
        {
            float t = Vector3.Distance(_listenerPos, worldPos) / range;
            if (t >= 1) return;
            if (!_beds.TryGetValue(loop, out var bed))
            {
                if (!_clips.TryGetValue(loop, out var clip))
                {
                    Debug.LogError($"There's no sound called {loop}. Rebuild the courses scene if it's new.");
                    return;
                }
                var go = new GameObject(loop);
                go.transform.SetParent(transform, false);
                _beds[loop] = bed = new Bed { Source = go.AddComponent<AudioSource>(), Filter = go.AddComponent<AudioLowPassFilter>() };
                (bed.Source.clip, bed.Source.loop, bed.Source.playOnAwake, bed.Source.volume) = (clip, true, false, 0);
            }
            float loud = (1 - t) * (1 - t);
            if (loud <= bed.Loudest) return;
            bed.Loudest = loud;
            bed.Far = t;
            bed.Pan = Mathf.Clamp(Vector3.Dot((worldPos - _listenerPos).normalized, _listenerRight) * 0.6f, -0.6f, 0.6f);
        }

        private void UpdateBeds(float dt)
        {
            float k = 1 - Mathf.Exp(-dt * BedSpeed);
            foreach (var pair in _beds)
            {
                var bed = pair.Value;
                bed.Level = Mathf.Lerp(bed.Level, bed.Loudest * (1 - _menuBlend), k);
                if (bed.Level < 0.002f)
                {
                    if (bed.Source.isPlaying) bed.Source.Pause();
                }
                else
                {
                    var entry = AudioMix.Get(pair.Key);
                    if (!bed.Source.isPlaying) bed.Source.Play();
                    bed.Source.volume = bed.Level * _masterLinear * AudioMix.DbToLinear(AudioMix.BusTrimDb(entry.Bus) + entry.GainDb + _duckDb);
                    bed.Source.panStereo = Mathf.Lerp(bed.Source.panStereo, bed.Pan, k);
                    bed.Filter.cutoffFrequency = Mathf.Lerp(CrispCutoff, DistantCutoff, Mathf.Pow(bed.Far, 0.6f));
                }
                bed.Loudest = 0;
            }
        }

        private void PlayInternal(string sound, float intensity, float pan, float dist01, float cutoffShare)
        {
            if (intensity <= 0.01f) return;
            if (!_clips.TryGetValue(sound, out var clip))
            {
                Debug.LogError($"There's no sound called {sound}. Rebuild the courses scene if it's new.");
                return;
            }

            var entry = AudioMix.Get(sound);
            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(sound, out float last) && now - last < entry.Cooldown) return;

            var voice = PickVoice(sound, entry.Priority, now);
            if (voice == null) return;

            _lastPlayed[sound] = now;
            clip = Take(sound, clip);
            float volJitterDb = entry.VolJitterDb > 0f ? Random.Range(-entry.VolJitterDb, entry.VolJitterDb) : 0f;
            float pitch = entry.PitchJitter > 0f ? 1f + Random.Range(-entry.PitchJitter, entry.PitchJitter) : 1f;
            // Subtle velocity pitch drop for softer landings / louder hits feels more tactile.
            if (sound == "land") pitch *= Mathf.Lerp(0.86f, 1.04f, Mathf.Clamp01(intensity));

            float db = AudioMix.BusTrimDb(entry.Bus) + entry.GainDb + volJitterDb;
            voice.Entry = entry;
            voice.ClipName = sound;
            voice.BaseGain = AudioMix.DbToLinear(db) * Mathf.Clamp01(intensity);
            voice.DistanceCutoff = Mathf.Lerp(DistantCutoff, CrispCutoff, Mathf.Clamp01(cutoffShare));
            voice.StartedAt = now;
            voice.EndsAt = now + clip.length / Mathf.Max(0.1f, pitch);
            voice.Active = true;

            voice.Source.clip = clip;
            voice.Source.pitch = pitch;
            voice.Source.panStereo = pan;
            voice.Source.priority = Mathf.Clamp(256 - entry.Priority * 2, 0, 255);

            bool needFilter = dist01 > 0.12f || (entry.MuffleInMenu && _menuBlend > 0.05f);
            voice.Filter.enabled = needFilter;
            if (needFilter) voice.Filter.cutoffFrequency = voice.DistanceCutoff;

            if (entry.Ducks && intensity > 0.25f)
            {
                float target = entry.DuckDb * Mathf.Clamp01(intensity);
                if (target < _duckTargetDb) _duckTargetDb = target;
                float hold = Mathf.Min(0.45f, clip.length * 0.55f);
                _duckHoldUntil = Mathf.Max(_duckHoldUntil, now + hold);
            }

            ApplyVoiceMix(voice);
            voice.Source.Play();
        }

        /// <summary>One of the recordings of a sound, but never the one that was played last.</summary>
        private AudioClip Take(string sound, AudioClip only)
        {
            if (!_takes.TryGetValue(sound, out var takes) || takes.Count < 2) return only;
            int i = _lastTake.TryGetValue(sound, out int last) ? (last + Random.Range(1, takes.Count)) % takes.Count : Random.Range(0, takes.Count);
            _lastTake[sound] = i;
            return takes[i];
        }

        private Voice PickVoice(string sound, int priority, float now)
        {
            // Prefer replacing an already-playing copy of the exact same low-priority sound to prevent stacking.
            Voice same = null;
            Voice free = null;
            Voice lowest = null;
            foreach (var v in _pool)
            {
                if (!v.Active) { free ??= v; continue; }
                if (v.ClipName == sound && (same == null || v.StartedAt < same.StartedAt)) same = v;
                if (lowest == null || v.Entry.Priority < lowest.Entry.Priority ||
                    (v.Entry.Priority == lowest.Entry.Priority && v.StartedAt < lowest.StartedAt))
                    lowest = v;
            }
            if (same != null && now - same.StartedAt < 0.06f && priority < 80 && same.Entry.Cooldown > 0) return null;
            if (free != null) return free;
            if (lowest != null && priority >= lowest.Entry.Priority)
            {
                lowest.Source.Stop();
                return lowest;
            }
            return null;
        }

        private void ApplyVoiceMix(Voice voice)
        {
            float gain = voice.BaseGain * _masterLinear;
            if (voice.Entry.Bus == AudioBus.Foley)
            {
                gain *= AudioMix.DbToLinear(_duckDb * 0.7f);
                if (voice.Entry.MuffleInMenu) gain *= Mathf.Lerp(1f, 0.45f, _menuBlend);
            }
            else if (voice.Entry.Bus == AudioBus.Action && voice.Entry.MuffleInMenu)
            {
                gain *= Mathf.Lerp(1f, 0.6f, _menuBlend);
            }
            voice.Source.volume = Mathf.Clamp01(gain);

            if (voice.Filter.enabled)
            {
                float cutoff = voice.DistanceCutoff;
                if (voice.Entry.MuffleInMenu && _menuBlend > 0.05f)
                    cutoff = Mathf.Min(cutoff, Mathf.Lerp(CrispCutoff, 1400f, _menuBlend));
                voice.Filter.cutoffFrequency = cutoff;
            }
        }

        private void UpdateWind(float dt)
        {
            if (!_windSource) return;
            float baseDb = Mathf.Lerp(WindIdleDb, WindFastDb, _windIntensity);
            float duckFactor = AudioMix.DbToLinear(_duckDb);
            float menuFactor = Mathf.Lerp(1f, 0.12f, _menuBlend);
            float targetVol = AudioMix.DbToLinear(baseDb) * _masterLinear * duckFactor * menuFactor;
            _windSource.volume = Mathf.Lerp(_windSource.volume, targetVol, 1f - Mathf.Exp(-dt * 5f));
            _windFilter.cutoffFrequency = Mathf.Lerp(MenuAmbienceCutoff, 3600f, _windIntensity * (1f - _menuBlend));
            _windSource.pitch = Mathf.Lerp(0.82f, 1.22f, _windIntensity);
        }

        private void OnApplicationFocus(bool here)
        {
            _focused = here;
            AudioListener.volume = _focused || Comfort.SoundAway || Application.isEditor ? 1f : 0f;
        }

        /// <summary>Maps 0..1 slider perceptually (squared curve -> dB headroom), true silence at 0.</summary>
        public void SetVolume(float volume)
        {
            _masterSlider = Mathf.Clamp01(volume);
            _masterLinear = _masterSlider <= 0.001f ? 0f : _masterSlider * _masterSlider * AudioMix.DbToLinear(MasterHeadroomDb);
            foreach (var voice in _pool)
                if (voice.Active) ApplyVoiceMix(voice);
        }

        /// <summary>Stops active one-shot SFX (used when restarting a course so old sounds don't bleed).</summary>
        public void ClearRaceAudio()
        {
            foreach (var v in _pool)
            {
                if (!v.Active || v.Entry.Bus == AudioBus.UI) continue;
                v.Active = false;
                v.Source.Stop();
                v.Filter.enabled = false;
            }
            _duckDb = _duckTargetDb = 0f;
            _duckHoldUntil = 0f;
        }
    }
}
