using System;

namespace FootRace
{
    /// <summary>
    /// Puts a voice through whatever is happening to its owner, and then the cave. Runs on the sound's own thread, so it makes no garbage.
    /// Mood can be changed from another thread at any time: it glides there.
    /// </summary>
    public sealed class VoiceFx
    {
        private const int Block = 32;
        private const float GlideTime = 0.09f, ShiftWindow = 0.045f;
        private static readonly int[] Combs = { 1116, 1188, 1277, 1356, 1422, 1491 }, Passes = { 556, 441, 341, 225 }; // at 44.1 kHz. None share a factor, so they never line up
        private const int Spread = 23;

        public volatile VoiceMood Mood = VoiceMoods.Cave;
        /// <summary>1 is right here. Less is further off: quieter, with more of the cave in it.</summary>
        public volatile float Near = 1;
        /// <summary>-1 left to 1 right.</summary>
        public volatile float Pan;
        public volatile float Volume = 1;

        private readonly int _rate;
        private readonly VoiceMood _now = VoiceMoods.Cave.Copy();
        private readonly float[] _shift, _echo, _bowl, _early;
        private readonly float[][] _combs = new float[Combs.Length * 2][], _passes = new float[Passes.Length * 2][];
        private readonly int[] _combAt = new int[Combs.Length * 2], _passAt = new int[Passes.Length * 2];
        private readonly float[] _combLow = new float[Combs.Length * 2];
        private int _shiftAt, _echoAt, _bowlAt, _earlyAt, _left;
        private float _phase, _wobble, _shiver, _ring, _near = 1, _pan, _volume = 1;
        private float _highA, _highB, _lowA, _lowB, _echoLow;
        private float _ratio = 1, _shifted, _above, _below, _bowlGap, _echoGap, _kept, _damp, _drop = 1, _dropTo = 1, _left2, _right2;
        private uint _dice = 22222;

        public VoiceFx(int rate)
        {
            _rate = rate;
            _shift = new float[Pow2((int)(rate * ShiftWindow) + 8)];
            _echo = new float[Pow2((int)(rate * 0.7f))];
            _bowl = new float[Pow2(rate / 60)];
            _early = new float[Pow2(rate / 20)];
            for (int i = 0; i < _combs.Length; i++) _combs[i] = new float[(Combs[i / 2] + i % 2 * Spread) * rate / 44100];
            for (int i = 0; i < _passes.Length; i++) _passes[i] = new float[(Passes[i / 2] + i % 2 * Spread) * rate / 44100];
        }

        private static int Pow2(int least)
        {
            int n = 1;
            while (n < least) n *= 2;
            return n;
        }

        private float Roll() => (_dice = _dice * 1664525 + 1013904223) / (float)uint.MaxValue;

        private void Settle()
        {
            float k = 1 - (float)Math.Exp(-Block / (GlideTime * _rate));
            var m = _now;
            m.Toward(Mood, k);
            _near += (Near - _near) * k;
            _pan += (Pan - _pan) * k;
            _volume += (Volume - _volume) * k;
            float turn = (float)(2 * Math.PI) * Block / _rate;
            _wobble = (_wobble + turn * m.WobbleRate) % (float)(2 * Math.PI);
            float pitch = m.Pitch + m.Wobble * (float)Math.Sin(_wobble);
            _ratio = (float)Math.Pow(2, pitch / 12);
            _shifted = Math.Min(1, Math.Abs(m.Pitch) * 1.5f + m.Wobble * 4);
            _above = 1 - (float)Math.Exp(-2 * Math.PI * m.Above / _rate);
            _below = 1 - (float)Math.Exp(-2 * Math.PI * Math.Min(m.Below, _rate * 0.45f) / _rate);
            _bowlGap = Math.Min(_bowl.Length - 2, _rate / Math.Max(70, m.BowlRate));
            _echoGap = Math.Min(_echo.Length - 2, m.EchoGap * _rate);
            _kept = 0.70f + 0.28f * Math.Min(1, Math.Max(0, m.Size));
            _damp = 0.1f + 0.7f * m.Dull;
            _dropTo = Roll() < m.Crackle * 0.045f * Block / 32 ? 0.05f : Roll() < 0.06f ? 1 : _dropTo;
            float angle = (_pan + 1) * (float)Math.PI / 4;
            _left2 = (float)Math.Cos(angle) * 1.414f;
            _right2 = (float)Math.Sin(angle) * 1.414f;
        }

        private static float Tap(float[] line, int at, float back)
        {
            int whole = (int)back, mask = line.Length - 1;
            float a = line[(at - whole) & mask], b = line[(at - whole - 1) & mask];
            return a + (b - a) * (back - whole);
        }

        /// <summary>voice is one channel. It's added to sound, which has any number of channels side by side.</summary>
        public void Run(float[] voice, int count, float[] sound, int channels)
        {
            var m = _now;
            float window = _rate * ShiftWindow, tau = (float)(2 * Math.PI);
            for (int i = 0; i < count; i++)
            {
                if (_left-- <= 0) { Settle(); _left = Block - 1; }
                float s = voice[i];

                // Higher or lower: two readers run along the last moment at another speed, and take turns while the other jumps back.
                _shiftAt = (_shiftAt + 1) & (_shift.Length - 1);
                _shift[_shiftAt] = s;
                if (_shifted > 0.01f)
                {
                    _phase += (1 - _ratio) / window;
                    _phase -= (float)Math.Floor(_phase);
                    float other = _phase < 0.5f ? _phase + 0.5f : _phase - 0.5f, share = 1 - Math.Abs(2 * _phase - 1);
                    float moved = Tap(_shift, _shiftAt, _phase * window + 1) * share + Tap(_shift, _shiftAt, other * window + 1) * (1 - share);
                    s += (moved * 1.15f - s) * _shifted;
                }

                _highA += (s - _highA) * _above;
                s -= _highA;
                _highB += (s - _highB) * _above;
                s -= _highB;
                if (m.Drive > 0.01f) s += ((float)Math.Tanh(s * (1 + 9 * m.Drive)) * 0.42f - s) * Math.Min(1, m.Drive * 1.5f);
                _lowA += (s - _lowA) * _below;
                _lowB += (_lowA - _lowB) * _below;
                s = _lowB;

                if (m.Ring > 0.01f)
                {
                    _ring += tau * m.RingRate / _rate;
                    if (_ring > tau) _ring -= tau;
                    s += (s * (float)Math.Sin(_ring) * 1.6f - s) * m.Ring;
                }
                if (m.Shiver > 0.01f)
                {
                    _shiver += tau * m.ShiverRate / _rate;
                    if (_shiver > tau) _shiver -= tau;
                    s *= 1 - m.Shiver * (0.5f + 0.5f * (float)Math.Sin(_shiver));
                }
                _drop += ((m.Crackle > 0.01f ? _dropTo : 1) - _drop) * 0.02f;
                s *= _drop;
                if (m.Crackle > 0.01f && Math.Abs(voice[i]) > 0.002f && Roll() < m.Crackle * 0.0016f) s += (Roll() - 0.5f) * 0.5f * m.Crackle;

                _bowlAt = (_bowlAt + 1) & (_bowl.Length - 1);
                float around = Tap(_bowl, _bowlAt, _bowlGap);
                _bowl[_bowlAt] = s + around * 0.72f * Math.Min(1, m.Bowl * 3) + 1e-18f;
                s = s * (1 - 0.4f * m.Bowl) + around * m.Bowl * 0.7f;

                _echoAt = (_echoAt + 1) & (_echo.Length - 1);
                float again = Tap(_echo, _echoAt, _echoGap);
                _echoLow += (again - _echoLow) * 0.35f; // duller each time
                _echo[_echoAt] = s + _echoLow * m.EchoKept + 1e-18f;
                float said = s;
                s += _echoLow * m.Echo;

                // The cave: many short loops that never line up, then a few that blur them together.
                _earlyAt = (_earlyAt + 1) & (_early.Length - 1);
                _early[_earlyAt] = s;
                float into = Tap(_early, _earlyAt, _rate * 0.022f) * 0.055f + 1e-18f, wetL = 0, wetR = 0;
                for (int c = 0; c < _combs.Length; c++)
                {
                    var line = _combs[c];
                    int p = _combAt[c];
                    float o = line[p];
                    _combLow[c] = o + (_combLow[c] - o) * _damp;
                    line[p] = into + _combLow[c] * _kept;
                    _combAt[c] = ++p == line.Length ? 0 : p;
                    if ((c & 1) == 0) wetL += o; else wetR += o;
                }
                for (int c = 0; c < _passes.Length; c++)
                {
                    var line = _passes[c];
                    int p = _passAt[c];
                    float o = line[p], x = (c & 1) == 0 ? wetL : wetR;
                    line[p] = x + o * 0.5f;
                    _passAt[c] = ++p == line.Length ? 0 : p;
                    if ((c & 1) == 0) wetL = o - x; else wetR = o - x;
                }

                float dry = (0.35f + 0.65f * _near) * (1 - 0.35f * m.Space), wet = m.Space * (1.6f - 0.6f * _near) * 3.2f, loud = _volume * m.Gain;
                float body = said * dry + (s - said);
                float l = Soft((body * _left2 + wetL * wet) * loud), r = Soft((body * _right2 + wetR * wet) * loud);
                int to = i * channels;
                if (channels == 1) sound[to] += (l + r) * 0.5f;
                else { sound[to] += l; sound[to + 1] += r; }
            }
        }

        /// <summary>However loud they shout, it never clips.</summary>
        private static float Soft(float x) => Math.Abs(x) < 0.5f ? x : Math.Sign(x) * (0.5f + 0.45f * (float)Math.Tanh((Math.Abs(x) - 0.5f) / 0.45f));
    }
}
