using System;
using System.Collections.Generic;

namespace FootRace
{
    /// <summary>
    /// One person's voice as it comes in, put back in order and evened out. It waits a little before it starts, and longer for someone whose connection
    /// stutters. What's lost is patched, and what piles up is caught up with by playing a little faster.
    /// Hear is for the game's thread and Read for the sound's.
    /// </summary>
    public sealed class VoiceLine
    {
        public const double LeastWait = 0.05, MostWait = 0.24;
        private const double Behind = 0.07, TooLate = 0.6; // more waiting than it should: speed up. Far more: skip
        private const float Quicker = 1.09f;
        private const int Ring = VoiceCodec.Rate * 2, MostGap = 25, MostKept = 60;

        private readonly VoiceCodec.Unpacker _unpacker = new VoiceCodec.Unpacker();
        private readonly Dictionary<ushort, byte[]> _early = new Dictionary<ushort, byte[]>();
        private readonly float[] _frame = new float[VoiceCodec.Frame], _ring = new float[Ring];
        private readonly object _lock = new object();
        private long _in, _out;
        private double _part;
        private ushort _next;
        private bool _going, _plays, _dry;
        private double _firstAt, _lastAt = -9, _smoothFor;

        /// <summary>Seconds it holds back.</summary>
        public double Wait { get; private set; } = LeastWait;
        /// <summary>Seconds waiting to be heard.</summary>
        public double Waiting { get { lock (_lock) return (_in - _out) / (double)VoiceCodec.Rate; } }
        /// <summary>Something can be heard.</summary>
        public bool IsPlaying { get { lock (_lock) return _plays; } }
        public int Patched { get; private set; }

        public void Hear(ushort number, bool starts, byte[] bytes, double now)
        {
            int ahead = (short)(number - _next);
            bool late = now - _lastAt > 1;
            if (!_going || starts && ahead >= 0 || ahead > MostGap || late)
            {
                if (_going && starts && ahead >= 0) Drain(true); // whatever was left of the last thing they said
                _early.Clear();
                _next = number;
                _going = true;
                if (Waiting <= 0) _firstAt = now;
            }
            else if (ahead < 0) return; // too late, or a second copy
            else
            {
                bool dry;
                lock (_lock) { dry = _dry; _dry = false; }
                if (dry)
                {
                    // It ran out in the middle of a word.
                    Wait = Math.Min(MostWait, Wait + 0.03);
                    _smoothFor = 0;
                    _firstAt = now;
                }
            }
            _lastAt = now;
            _smoothFor += VoiceCodec.FrameTime;
            if (_smoothFor > 8) { _smoothFor = 0; Wait = Math.Max(LeastWait, Wait - 0.01); }
            if (_early.Count < MostKept) _early[number] = bytes;
            Step(now);
        }

        /// <summary>Every frame.</summary>
        public void Step(double now)
        {
            if (!_going) return;
            Drain(false);
            lock (_lock)
            {
                if (!_plays && _in > _out && ((_in - _out) >= Wait * VoiceCodec.Rate || now - _firstAt >= Wait)) { _plays = true; _dry = false; }
            }
        }

        private void Drain(bool all)
        {
            while (_early.Count > 0)
            {
                if (_early.TryGetValue(_next, out var bytes))
                {
                    _early.Remove(_next);
                    _unpacker.Unpack(bytes, _frame);
                }
                else
                {
                    // It may still come, so it's only given up on when it's needed.
                    if (!all && Waiting > 0.03) return;
                    if (_early.TryGetValue((ushort)(_next + 1), out var after)) _unpacker.Before(after, _frame);
                    else _unpacker.Guess(_frame);
                    Patched++;
                }
                _next++;
                Put(_frame);
            }
        }

        private void Put(float[] frame)
        {
            lock (_lock)
            {
                if (_in - _out + frame.Length > Ring) _out = _in + frame.Length - Ring;
                foreach (float s in frame) _ring[(int)(_in++ % Ring)] = s;
            }
        }

        /// <summary>Fills to with the next count, for a speaker of this rate. Returns false once there's nothing to hear.</summary>
        public bool Read(float[] to, int count, int rate)
        {
            lock (_lock)
            {
                double waits = (_in - _out) / (double)VoiceCodec.Rate;
                if (!_plays) { Array.Clear(to, 0, count); return false; }
                if (waits > Wait + TooLate) _out = _in - (long)(Wait * VoiceCodec.Rate);
                double step = (double)VoiceCodec.Rate / rate * (waits > Wait + Behind ? Quicker : 1);
                int i = 0;
                for (; i < count && _out + 2 < _in; i++)
                {
                    // A curve through four of them: straight lines between would sound dull and buzzy.
                    float a = At(_out - 1), b = At(_out), c = At(_out + 1), d = At(_out + 2), x = (float)_part;
                    to[i] = b + 0.5f * x * (c - a + x * (2 * a - 5 * b + 4 * c - d + x * (3 * (b - c) + d - a)));
                    _part += step;
                    int whole = (int)_part;
                    _out += whole;
                    _part -= whole;
                }
                if (i < count)
                {
                    float last = i > 0 ? to[i - 1] : 0;
                    for (; i < count; i++) to[i] = last *= 0.97f; // no click
                    _out = _in;
                    _plays = false;
                    _dry = true;
                }
                return true;
            }
        }

        private float At(long i) => i < 0 ? 0 : _ring[(int)(i % Ring)];
    }
}
