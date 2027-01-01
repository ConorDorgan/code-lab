using System;
using Concentus;
using Concentus.Enums;

namespace FootRace
{
    /// <summary>Voices as they're sent: 20 ms at a time, in Opus. The only file that knows about Concentus.</summary>
    public static class VoiceCodec
    {
        public const int Rate = 24000, Frame = Rate / 50, MostBytes = 240;
        public const double FrameTime = 0.02;
        private const int BitsPerSecond = 24000;

        public sealed class Packer
        {
            private readonly IOpusEncoder _opus = OpusCodecFactory.CreateEncoder(Rate, 1, OpusApplication.OPUS_APPLICATION_VOIP);
            private readonly byte[] _to = new byte[MostBytes];

            public Packer()
            {
                _opus.Bitrate = BitsPerSecond;
                _opus.UseVBR = true;
                _opus.MaxBandwidth = OpusBandwidth.OPUS_BANDWIDTH_WIDEBAND; // wider than this, Concentus 2.2.2 comes out silent
                _opus.Complexity = 4;
                _opus.SignalType = OpusSignal.OPUS_SIGNAL_VOICE;
                _opus.UseInbandFEC = true;  // each carries a rough copy of the one before, for when that's lost
                _opus.PacketLossPercent = 15;
            }

            public byte[] Pack(float[] frame)
            {
                int length = _opus.Encode(new ReadOnlySpan<float>(frame, 0, Frame), Frame, new Span<byte>(_to), _to.Length);
                var bytes = new byte[length];
                Array.Copy(_to, bytes, length);
                return bytes;
            }

            public void Reset() => _opus.ResetState();
        }

        public sealed class Unpacker
        {
            private readonly IOpusDecoder _opus = OpusCodecFactory.CreateDecoder(Rate, 1);

            /// <summary>False if it's nonsense, and then to is silent.</summary>
            public bool Unpack(byte[] bytes, float[] to) => Do(bytes, to, false);
            /// <summary>The one before these bytes, which was lost, from the rough copy in them.</summary>
            public bool Before(byte[] bytes, float[] to) => Do(bytes, to, true);
            /// <summary>One that was lost altogether: carries on from the last, more quietly each time.</summary>
            public bool Guess(float[] to) => Do(null, to, false);

            private bool Do(byte[] bytes, float[] to, bool before)
            {
                try
                {
                    if (_opus.Decode(bytes == null ? ReadOnlySpan<byte>.Empty : new ReadOnlySpan<byte>(bytes), new Span<float>(to, 0, Frame), Frame, before) == Frame) return true;
                }
                catch (Exception e) when (e is OpusException || e is ArgumentException || e is IndexOutOfRangeException) { _opus.ResetState(); } // it came over the network
                Array.Clear(to, 0, Frame);
                return false;
            }

            public void Reset() => _opus.ResetState();
        }
    }
}
