using System;
using System.Collections.Generic;

namespace FootRace
{
    /// <summary>
    /// One end of the line between the host and someone else, made for bad connections. What can be lost is packed together and goes once a frame.
    /// What has to arrive goes the sure way, which is slow when something is lost, and is also repeated in the next packs. Whichever copy comes first
    /// counts, and they're still taken in the order they were sent.
    /// </summary>
    internal sealed class Link
    {
        /// <summary>The first byte of what this writes. No Say has these numbers.</summary>
        private const byte Sure = 250, Pack = 251;
        private const int MostInPack = 900;   // more might not fit in one packet on the way
        private const int MostRepeated = 300; // bytes: anything bigger isn't urgent
        private const int MostEarly = 256;
        private const int IsSure = 0x8000;    // in a part's length
        /// <summary>Added to a message on its way, at most.</summary>
        public const int Extra = 5;
        private static readonly double[] Again = { 0.02, 0.06, 0.13 }; // seconds after it was sent. Apart, since packets tend to get lost together

        private struct Repeat
        {
            public uint Number;
            public byte[] Bytes;
            public double Since;
            public int Times;
        }

        private readonly Action<byte[], bool> _send;
        private readonly List<byte[]> _waiting = new List<byte[]>();
        private readonly List<Repeat> _repeats = new List<Repeat>();
        private readonly Dictionary<uint, byte[]> _early = new Dictionary<uint, byte[]>();
        private readonly byte[] _pack = new byte[Message.MostBytes + 16];
        private uint _sent, _taken;
        private int _length;

        /// <summary>send is given bytes, and whether they can be lost.</summary>
        public Link(Action<byte[], bool> send) => _send = send;

        public void Send(byte[] bytes, bool canBeLost, double now)
        {
            if (canBeLost) { _waiting.Add(bytes); return; }
            var sure = new byte[bytes.Length + Extra];
            sure[0] = Sure;
            Write(sure, 1, ++_sent);
            bytes.CopyTo(sure, Extra);
            _send(sure, false);
            if (bytes.Length <= MostRepeated) _repeats.Add(new Repeat { Number = _sent, Bytes = bytes, Since = now });
        }

        /// <summary>At the end of every frame.</summary>
        public void Flush(double now)
        {
            _length = 0;
            for (int i = 0; i < _repeats.Count; i++)
            {
                var r = _repeats[i];
                if (now - r.Since < Again[r.Times]) continue;
                Add(r.Bytes, r.Number);
                r.Times++;
                if (r.Times < Again.Length) _repeats[i] = r; else _repeats.RemoveAt(i--);
            }
            foreach (var bytes in _waiting) Add(bytes, 0);
            _waiting.Clear();
            SendPack();
        }

        private void Add(byte[] bytes, uint number)
        {
            int size = bytes.Length + (number > 0 ? 6 : 2);
            if (_length > 0 && _length + size > MostInPack) SendPack();
            if (_length == 0) _pack[_length++] = Pack;
            int head = bytes.Length | (number > 0 ? IsSure : 0);
            _pack[_length++] = (byte)head;
            _pack[_length++] = (byte)(head >> 8);
            if (number > 0)
            {
                Write(_pack, _length, number);
                _length += 4;
            }
            bytes.CopyTo(_pack, _length);
            _length += bytes.Length;
        }

        private void SendPack()
        {
            if (_length == 0) return;
            var bytes = new byte[_length];
            Array.Copy(_pack, bytes, _length);
            _length = 0;
            _send(bytes, true);
        }

        /// <summary>Hands on the messages in what came, each once. Whatever is malformed is left out.</summary>
        public void Hear(byte[] bytes, Action<byte[]> take)
        {
            if (bytes.Length > 0 && bytes[0] == Sure)
            {
                if (bytes.Length > Extra) Take(Read(bytes, 1), Part(bytes, Extra, bytes.Length - Extra), take);
                return;
            }
            if (bytes.Length == 0 || bytes[0] != Pack) { take(bytes); return; } // hello, before there's a line
            for (int at = 1; at + 2 <= bytes.Length;)
            {
                int head = bytes[at] | bytes[at + 1] << 8, length = head & ~IsSure;
                bool sure = (head & IsSure) != 0;
                int from = at + (sure ? 6 : 2);
                if (length == 0 || from + length > bytes.Length) return;
                var part = Part(bytes, from, length);
                if (sure) Take(Read(bytes, at + 2), part, take);
                else take(part);
                at = from + length;
            }
        }

        private void Take(uint number, byte[] bytes, Action<byte[]> take)
        {
            if (number <= _taken || number - _taken > MostEarly) return;
            _early[number] = bytes;
            while (_early.TryGetValue(_taken + 1, out var next))
            {
                _early.Remove(++_taken);
                take(next);
            }
        }

        private static byte[] Part(byte[] bytes, int from, int length)
        {
            var part = new byte[length];
            Array.Copy(bytes, from, part, 0, length);
            return part;
        }

        private static void Write(byte[] to, int at, uint n)
        {
            for (int i = 0; i < 4; i++) to[at + i] = (byte)(n >> 8 * i);
        }

        private static uint Read(byte[] from, int at) => (uint)(from[at] | from[at + 1] << 8 | from[at + 2] << 16 | from[at + 3] << 24);
    }
}
