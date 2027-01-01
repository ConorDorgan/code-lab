using System;

namespace FootRace
{
    /// <summary>
    /// What a microphone hears, made ready to send: brought to one speed and one loudness, without rumble, and only while they're talking.
    /// </summary>
    public sealed class VoiceIn
    {
        private const float Level = 0.11f, MostGain = 10, LeastGain = 0.3f;
        private const float OpenAt = 0.012f, OverRoom = 3.2f;  // how loud counts as talking, at least, and how many times louder than the room
        private const int Hold = 20, Tail = 6;                 // frames it stays open after the last word, and after the key is let go

        private readonly VoiceCodec.Packer _packer = new VoiceCodec.Packer();
        private readonly float[] _frame = new float[VoiceCodec.Frame], _was = new float[VoiceCodec.Frame];
        private readonly Action<bool, byte[]> _send;
        private int _at, _open;
        private double _due;
        private float _before, _smoothA, _smoothB, _rumble, _rumbleWas, _gain = 2, _room = 0.004f;

        public bool Talking { get; private set; }
        /// <summary>How loud they are, 0 to 1.</summary>
        public float Loudness { get; private set; }

        /// <summary>send is told whether it's the first of a run, and 20 ms of it.</summary>
        public VoiceIn(Action<bool, byte[]> send) => _send = send;

        /// <summary>wanted: with a key to hold, whether it's held. By itself, always.</summary>
        public void Hear(float[] heard, int count, int channels, int rate, bool byKey, bool wanted)
        {
            double step = (double)VoiceCodec.Rate / rate;
            float soft = 1 - (float)Math.Exp(-2 * Math.PI * Math.Min(10500, rate * 0.45) / rate); // what's too high for the slower speed would come back as whistles
            for (int i = 0; i + channels <= count; i += channels)
            {
                float s = 0;
                for (int c = 0; c < channels; c++) s += heard[i + c];
                s /= channels;
                if (float.IsNaN(s) || float.IsInfinity(s)) s = 0;
                _smoothA += (s - _smoothA) * soft;
                _smoothB += (_smoothA - _smoothB) * soft;
                for (_due += step; _due >= 1; _due -= 1) Add(_before + (_smoothB - _before) * (float)(1 - (_due - 1) / step), byKey, wanted);
                _before = _smoothB;
            }
        }

        private void Add(float s, bool byKey, bool wanted)
        {
            _rumble = 0.978f * (_rumble + s - _rumbleWas); // below about 85 Hz
            _rumbleWas = s;
            _frame[_at++] = _rumble;
            if (_at < _frame.Length) return;
            _at = 0;

            float power = 0;
            foreach (float x in _frame) power += x * x;
            float loud = (float)Math.Sqrt(power / _frame.Length);
            _room += (loud - _room) * (loud < _room ? 0.2f : 0.0012f); // falls quickly and rises slowly, so it's the quiet between words
            _room = Math.Min(_room, 0.03f);
            bool speaks = loud > Math.Max(OpenAt, _room * OverRoom);
            if (byKey) _open = wanted ? Tail : Math.Max(0, _open - 1);
            else _open = !wanted ? 0 : speaks ? Hold : Math.Max(0, _open - 1);

            if (speaks)
            {
                float want = Math.Clamp(Level / loud, LeastGain, MostGain);
                _gain += (want - _gain) * (want < _gain ? 0.25f : 0.04f);
            }
            for (int i = 0; i < _frame.Length; i++) _frame[i] = Squash(_frame[i] * _gain);
            Loudness = _open > 0 ? Math.Min(1, loud * _gain * 5) : 0;

            if (_open > 0)
            {
                bool starts = !Talking;
                Talking = true;
                if (starts)
                {
                    _packer.Reset();
                    _send(true, _packer.Pack(_was)); // the start of a word is often too quiet to have been noticed
                }
                _send(false, _packer.Pack(_frame));
            }
            else Talking = false;
            Array.Copy(_frame, _was, _frame.Length);
        }

        /// <summary>Nothing above 1, and no hard edge.</summary>
        private static float Squash(float x) => Math.Abs(x) < 0.6f ? x : Math.Sign(x) * (0.6f + 0.4f * (float)Math.Tanh((Math.Abs(x) - 0.6f) / 0.4f));

        /// <summary>The microphone has been let go of.</summary>
        public void Stop()
        {
            Talking = false;
            Loudness = 0;
            _open = _at = 0;
        }
    }
}
