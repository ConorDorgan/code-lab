using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace FootRace
{
    /// <summary>
    /// Talking to friends: listens to the microphone while they're in a room together, and plays everyone else, each with what's happening to them in their voice.
    /// The microphone is only on while there's someone to hear it, or while they're trying out their own voice in the settings.
    /// </summary>
    public sealed class Voices : MonoBehaviour
    {
        public enum Effects { Off, JustTheCave, All }

        private const int ClipSeconds = 1, UsualRate = 48000;
        private const float TryAgain = 3, TooFarBehind = 0.35f, NearBy = 5, FarOff = 70, Farthest = 0.35f;
        private static readonly VoiceMood Plain = new VoiceMood { Name = "Plain", Space = 0 };

        public static Voices Here { get; private set; }

        /// <summary>One person who can be heard.</summary>
        public sealed class Talker
        {
            public ushort Id;
            public string Name;
            public int Colour;
            internal VoiceSpeaker Speaker;
            public bool IsTalking => Speaker.Line.IsPlaying;
        }

        public IReadOnlyList<Talker> Talkers => _talkers;
        /// <summary>A friend is being heard just now.</summary>
        public bool AnyTalking { get { foreach (var t in _talkers) if (t.IsTalking) return true; return false; } }
        /// <summary>This player is being heard by the others.</summary>
        public bool Talking => _in.Talking && !IsTrying;
        public float Loudness => _in.Loudness;
        public bool IsTalking(ushort id, bool isYou) => isYou ? Talking : Find(id)?.IsTalking ?? false;
        /// <summary>They want to talk, but there's no microphone that works.</summary>
        public bool NoMicrophone { get; private set; }
        public bool HasCompany => _room != null && _room.HasCompany && Comfort.VoiceOn;

        /// <summary>Their own voice played back to them like this, from the settings. Null when they aren't trying it.</summary>
        public VoiceMood Trying;
        private bool IsTrying => Trying != null;

        /// <summary>Heard instead of the microphone, to test with: fills it with the next samples at 48 kHz.</summary>
        internal Action<float[]> Instead;
        internal bool KeyHeld;

        private readonly List<Talker> _talkers = new List<Talker>();
        private Game _game;
        private Room _room;
        private VoiceIn _in;
        private VoiceSpeaker _own;
        private ushort _number;
        private string _device;
        private AudioClip _clip;
        private float[] _some = new float[0];
        private int _read;
        private float _tryAt, _insteadDue;

        private static double Now => Time.realtimeSinceStartupAsDouble;

        internal void Begin(Game game)
        {
            Here = this;
            _game = game;
            _in = new VoiceIn(Said);
        }

        private void OnDestroy() => Close();

        private void Update()
        {
            if (_room != _game.Online.Room)
            {
                if (_room != null) _room.Spoke -= Heard;
                _room = _game.Online.Room;
                _room.Spoke += Heard;
            }
            if (IsTrying && !_game.Menus.SettingsScreen.activeInHierarchy) Trying = null;
            Forget();
            Listen();
            foreach (var t in _talkers) Place(t);
            if (_own)
            {
                _own.Fx.Mood = Trying ?? Plain;
                _own.Fx.Volume = Comfort.VoiceVolume;
            }
        }

        // ---------- The microphone ----------

        private void Listen()
        {
            if (!HasCompany && !IsTrying)
            {
                Close();
                NoMicrophone = false;
                return;
            }
            bool byKey = !Comfort.VoiceOpen && !IsTrying, wanted = !byKey || HoldsKey();
            if (Instead != null)
            {
                Size(UsualRate / 100);
                for (_insteadDue = Mathf.Min(_insteadDue + Time.unscaledDeltaTime, 0.2f); _insteadDue >= 0.01f; _insteadDue -= 0.01f)
                {
                    Instead(_some);
                    _in.Hear(_some, _some.Length, 1, UsualRate, byKey, wanted);
                }
                return;
            }
            if (_clip && (_device != Comfort.VoiceMic || !Microphone.IsRecording(Named(_device)))) Close(); // chosen another, or it's been unplugged
            if (!_clip && !Open()) return;

            int at = Microphone.GetPosition(Named(_device)), chunk = _clip.frequency / 100;
            int waiting = (at - _read + _clip.samples) % _clip.samples;
            if (waiting > _clip.frequency * TooFarBehind)
            {
                // The game stood still for a moment. What was said then is old news.
                _read = (at - chunk * 2 + _clip.samples) % _clip.samples;
                waiting = chunk * 2;
            }
            Size(chunk * _clip.channels);
            for (; waiting >= chunk; waiting -= chunk, _read = (_read + chunk) % _clip.samples)
            {
                _clip.GetData(_some, _read);
                _in.Hear(_some, _some.Length, _clip.channels, _clip.frequency, byKey, wanted);
            }
        }

        private void Size(int samples)
        {
            if (_some.Length != samples) _some = new float[samples];
        }

        private static string Named(string device) => device == "" ? null : device;

        private bool Open()
        {
            if (Time.unscaledTime < _tryAt) return false;
            _tryAt = Time.unscaledTime + TryAgain;
            var all = Microphone.devices;
            NoMicrophone = all.Length == 0;
            if (NoMicrophone) return false;
            _device = Comfort.VoiceMic;
            if (Array.IndexOf(all, _device) < 0) _device = Comfort.VoiceMic = ""; // the one they chose isn't plugged in
            Microphone.GetDeviceCaps(Named(_device), out int least, out int most);
            _clip = Microphone.Start(Named(_device), true, ClipSeconds, most == 0 ? UsualRate : Mathf.Clamp(UsualRate, least, most));
            NoMicrophone = !_clip;
            _read = 0;
            return _clip;
        }

        private void Close()
        {
            _in?.Stop();
            if (!_clip) return;
            Microphone.End(Named(_device));
            Destroy(_clip);
            _clip = null;
            _tryAt = 0;
        }

        /// <summary>B, or left on a gamepad's cross. Not while they're typing something with a B in it.</summary>
        private bool HoldsKey()
        {
            if (KeyHeld) return true;
            if (Gamepad.current != null && Gamepad.current.dpad.left.isPressed && _game.Controls.Playing) return true; // in the menus it moves the choice
            if (Keyboard.current == null || !Keyboard.current.bKey.isPressed) return false;
            var chosen = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            return !chosen || !chosen.TryGetComponent(out TMPro.TMP_InputField typing) || !typing.isFocused;
        }

        private void Said(bool starts, byte[] bytes)
        {
            _number++;
            if (!IsTrying) { _room.Speak(_number, starts, bytes); return; }
            if (!_own) _own = VoiceSpeaker.Make("Your Own Voice", transform);
            _own.Hear(_number, starts, bytes, Now);
        }

        // ---------- Everyone else ----------

        private void Heard(Message m)
        {
            if (!Comfort.VoiceOn) return;
            var t = Find(m.From);
            if (t == null)
            {
                string id = m.From.ToString();
                LobbyPlayer who = null;
                foreach (var p in _room.Players) if (p.Id == id) who = p;
                if (who == null) return;
                t = new Talker { Id = m.From, Name = who.Name, Colour = who.Colour, Speaker = VoiceSpeaker.Make("Voice of " + id, transform) };
                _talkers.Add(t);
                Place(t);
            }
            t.Speaker.Hear(m.Number, m.Stage == 1, m.Bytes, Now);
        }

        private Talker Find(ushort id)
        {
            foreach (var t in _talkers) if (t.Id == id) return t;
            return null;
        }

        /// <summary>Lets go of anyone who isn't in the room any more.</summary>
        private void Forget()
        {
            for (int i = _talkers.Count - 1; i >= 0; i--)
            {
                bool here = false;
                if (Comfort.VoiceOn && _room.HasCompany) foreach (var p in _room.Players) if (ushort.TryParse(p.Id, out ushort id) && id == _talkers[i].Id) here = true;
                if (here) continue;
                Destroy(_talkers[i].Speaker.gameObject);
                _talkers.RemoveAt(i);
            }
        }

        /// <summary>Where they are and what's happening to them, as this computer sees it.</summary>
        private void Place(Talker t)
        {
            var fx = t.Speaker.Fx;
            fx.Volume = Comfort.VoiceVolume;
            if (!t.Speaker.enabled) return;
            var mood = VoiceMoods.Cave;
            System.Numerics.Vector3? at = null;
            var online = _game.Online;
            if (online.Arena != null)
            {
                var arena = online.Arena.Arena;
                var fighter = arena?.Find("p" + t.Id);
                if (arena != null) mood = VoiceMoods.Place(arena.Map.Id);
                if (fighter != null && online.Arena.Now == OnlineArena.Phase.Playing)
                {
                    if (Comfort.VoiceEffects == Effects.All) mood = VoiceMoods.For(VoiceMoods.Of(fighter), mood);
                    at = fighter.Position;
                }
            }
            else if (online.IsOn && online.Match.Now == OnlineMatch.Phase.Racing && _game.Race != null)
            {
                var ghost = _game.Race.Ghosts.Find(g => g.Id == t.Id);
                if (ghost != null)
                {
                    if (Comfort.VoiceEffects == Effects.All) mood = VoiceMoods.For(VoiceMoods.Of(ghost, _game.Race), mood);
                    at = ghost.Position;
                }
            }
            fx.Mood = Comfort.VoiceEffects == Effects.Off ? Plain : mood;
            if (at is System.Numerics.Vector3 where && Comfort.VoiceEffects != Effects.Off)
            {
                var eye = _game.Camera.transform;
                var way = new Vector3(where.X, where.Y, where.Z) - eye.position;
                float far = way.magnitude;
                fx.Near = Mathf.Lerp(1, Farthest, Mathf.InverseLerp(NearBy, FarOff, far)); // never out of earshot: they're friends, and it's a party
                fx.Pan = far < 0.01f ? 0 : Vector3.Dot(way / far, eye.right) * 0.6f * Mathf.Clamp01(far / NearBy);
            }
            else (fx.Near, fx.Pan) = (1, 0);
        }
    }

    /// <summary>Plays one person. It has no clip: the sound is made as it's asked for, on the sound's own thread.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class VoiceSpeaker : MonoBehaviour
    {
        private const double Rings = 7; // seconds the cave can go on after they stop

        public readonly VoiceLine Line = new VoiceLine();
        public VoiceFx Fx { get; private set; }

        private AudioSource _source;
        private float[] _voice = new float[4096];
        private int _rate;
        private double _heardAt;

        public static VoiceSpeaker Make(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.ignoreListenerVolume = true; // friends are heard while another program is being used
            source.ignoreListenerPause = true;
            source.priority = 0;
            return go.AddComponent<VoiceSpeaker>();
        }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            Tune();
            enabled = false;
        }

        private void Tune()
        {
            var was = Fx;
            _rate = AudioSettings.outputSampleRate;
            Fx = new VoiceFx(_rate);
            if (was != null) (Fx.Mood, Fx.Near, Fx.Pan, Fx.Volume) = (was.Mood, was.Near, was.Pan, was.Volume);
        }

        public void Hear(ushort number, bool starts, byte[] bytes, double now)
        {
            Line.Hear(number, starts, bytes, now);
            _heardAt = now;
            enabled = true;
        }

        private void Update()
        {
            if (_rate != AudioSettings.outputSampleRate) Tune(); // they've plugged in other headphones
            if (!_source.isPlaying) _source.Play();
            double now = Time.realtimeSinceStartupAsDouble;
            Line.Step(now);
            if (now - _heardAt > Rings) enabled = false;
        }

        private void OnDisable()
        {
            if (_source) _source.Stop();
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            var fx = Fx;
            if (fx == null) return;
            int count = data.Length / channels;
            if (_voice.Length < count) _voice = new float[count];
            Line.Read(_voice, count, _rate);
            fx.Run(_voice, count, data, channels);
        }
    }
}
