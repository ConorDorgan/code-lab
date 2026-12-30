using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace FootRace
{
    public enum Say : byte
    {
        Ping = 1, Pong, Hello, Refused, Room, Start, Next, Ready, Go, At, Hit, Pull, Place, Effect, Show, Done, Finish, End, Left, Bye, Pick, Picked
    }

    public enum Refusal : byte { Full = 1, Started, Version }
    public enum Touch : byte { Shield = 1, Freeze, Drop }
    public enum Shown : byte { Use = 1, Banana, Slip, Shot, RopeOver, Shove, Hook, Bounce }

    [Flags]
    public enum Looks : ushort
    {
        None = 0, Safe = 1, Gone = 2, Grounded = 4, Frozen = 8, Shielded = 16, Covered = 32, Floating = 64, Boosted = 128, Limp = 256, Aiming = 512, Gliding = 1024, Hooked = 2048
    }

    /// <summary>Someone in a room, as it's sent.</summary>
    public struct Seat
    {
        public ushort Id;
        public string Name;
        public byte Colour;
        public ushort Ping;
        /// <summary>In an End message: how far along the course they got, 0 to 1.</summary>
        public float Progress;
    }

    /// <summary>
    /// Anything one computer tells another. docs/ONLINE.md says who sends which. Each kind uses only some of the fields.
    /// TryRead never throws: whatever is malformed, too big or out of range is refused whole.
    /// </summary>
    public sealed class Message
    {
        public const int Version = 2, MostBytes = 4096, MostPlayers = 8, LongestName = 16, LongestBuild = 64;
        private const float Far = 20000, Fast = 500, Hard = 100;

        public Say Type;
        /// <summary>Set by the host from the connection it came in on, never believed from the sender.</summary>
        public ushort From;
        public ushort To, You, Number, Owner;
        /// <summary>Which race of the match it belongs to, so nothing carries over to the next course.</summary>
        public byte Race;
        public string Name, Build, Item, Animation;
        public Refusal Why;
        public Touch Touch;
        public Shown Shown;
        public List<Seat> Seats;
        public ulong Seed;
        public MatchSetup Setup;
        public Vector3 P, V;
        public float Facing, Health, Damage, Time;
        /// <summary>Seconds without steering, or below 0 for the usual.</summary>
        public float Stun = -1;
        public float Safe;
        public Looks Looks;
        /// <summary>The sender's course clock, in ticks.</summary>
        public uint Tick;
        /// <summary>For a ping and its answer.</summary>
        public double Stamp;

        /// <summary>Positions can go missing: another is on its way. Everything else has to arrive.</summary>
        public bool CanBeLost => Type == Say.At;

        public byte[] Write()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, Encoding.UTF8))
            {
                w.Write((byte)Type);
                w.Write(From);
                Fields(new Out(w));
            }
            var bytes = stream.ToArray();
            if (bytes.Length > MostBytes) throw new InvalidOperationException($"A {Type} message is too big: {bytes.Length} bytes.");
            return bytes;
        }

        public static bool TryRead(byte[] bytes, out Message message)
        {
            message = null;
            if (bytes == null || bytes.Length < 3 || bytes.Length > MostBytes || !Enum.IsDefined(typeof(Say), bytes[0])) return false;
            try
            {
                using var r = new BinaryReader(new MemoryStream(bytes), new UTF8Encoding(false, true));
                var m = new Message { Type = (Say)r.ReadByte(), From = r.ReadUInt16() };
                m.Fields(new In(r));
                if (r.BaseStream.Position != bytes.Length) return false;
                message = m;
                return true;
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException)
            {
                return false;
            }
        }

        /// <summary>The same list writes and reads, so the two can't disagree.</summary>
        private void Fields(IField f)
        {
            switch (Type)
            {
                case Say.Ping: case Say.Pong: f.Double(ref Stamp); break;
                case Say.Hello: f.Short(ref Number); f.Text(ref Build, LongestBuild); f.Text(ref Name, LongestName * 4); break; // Number is the version
                case Say.Refused: f.Kind(ref Why); break;
                case Say.Room: f.Seats(ref Seats, false); f.Short(ref You); break;
                case Say.Start: f.Long(ref Seed); f.Setup(ref Setup); f.Seats(ref Seats, false); break;
                case Say.Next: case Say.Ready: case Say.Go: f.Byte(ref Race); break;
                case Say.At:
                    f.Byte(ref Race); f.Int(ref Tick); f.Place(ref P, Far); f.Place(ref V, Fast); f.Number(ref Facing, -10, 10); f.Text(ref Animation, 24);
                    f.Number(ref Health, 0, 1); f.Looks(ref Looks); f.Text(ref Item, 24);
                    break;
                case Say.Hit: f.Byte(ref Race); f.Short(ref To); f.Place(ref V, Hard); f.Number(ref Damage, 0, 200); f.Number(ref Stun, -1, 5); f.Number(ref Safe, 0, 5); break;
                case Say.Pull: f.Byte(ref Race); f.Short(ref To); f.Place(ref V, Hard); break;
                case Say.Place: f.Byte(ref Race); f.Short(ref To); f.Place(ref P, Far); f.Place(ref V, Hard); break;
                case Say.Effect: f.Byte(ref Race); f.Short(ref To); f.Kind(ref Touch); break;
                case Say.Show:
                    f.Byte(ref Race); f.Kind(ref Shown); f.Text(ref Item, 24); f.Place(ref P, Far); f.Place(ref V, Fast); f.Short(ref To); f.Short(ref Owner); f.Short(ref Number);
                    break;
                case Say.Done: f.Byte(ref Race); f.Number(ref Time, 0, 7200); break;
                case Say.Finish: f.Byte(ref Race); f.Short(ref You); f.Number(ref Time, 0, 7200); break; // You is who finished
                case Say.End: f.Byte(ref Race); f.Seats(ref Seats, true); break;
                case Say.Pick: f.Byte(ref Race); f.Short(ref Number); break; // which of the upgrades on offer
                case Say.Picked: f.Byte(ref Race); f.Short(ref You); f.Short(ref Number); break; // You is who picked
                case Say.Left: f.Short(ref You); break;
                case Say.Bye: break;
                default: throw new FormatException();
            }
        }

        /// <summary>Whatever the wire would refuse is pulled into range.</summary>
        public static Vector3 Within(Vector3 v, float most)
        {
            float One(float n) => float.IsNaN(n) ? 0 : Math.Clamp(n, -most, most);
            return new Vector3(One(v.X), One(v.Y), One(v.Z));
        }

        public static Vector3 WithinPush(Vector3 v) => Within(v, Hard);

        private interface IField
        {
            void Byte(ref byte v);
            void Short(ref ushort v);
            void Int(ref uint v);
            void Long(ref ulong v);
            void Double(ref double v);
            void Number(ref float v, float low, float high);
            void Place(ref Vector3 v, float most);
            void Text(ref string v, int most);
            void Looks(ref Looks v);
            void Kind<T>(ref T v) where T : struct, Enum;
            void Seats(ref List<Seat> v, bool progress);
            void Setup(ref MatchSetup v);
        }

        private sealed class Out : IField
        {
            private readonly BinaryWriter _w;
            public Out(BinaryWriter w) => _w = w;

            public void Byte(ref byte v) => _w.Write(v);
            public void Short(ref ushort v) => _w.Write(v);
            public void Int(ref uint v) => _w.Write(v);
            public void Long(ref ulong v) => _w.Write(v);
            public void Double(ref double v) => _w.Write(v);
            public void Number(ref float v, float low, float high) => _w.Write(float.IsNaN(v) ? low : Math.Clamp(v, low, high));
            public void Looks(ref Looks v) => _w.Write((ushort)v);
            public void Kind<T>(ref T v) where T : struct, Enum => _w.Write(Convert.ToByte(v));

            public void Place(ref Vector3 v, float most)
            {
                var safe = Within(v, most);
                _w.Write(safe.X);
                _w.Write(safe.Y);
                _w.Write(safe.Z);
            }

            public void Text(ref string v, int most)
            {
                string text = v ?? "";
                if (text.Length > most) throw new InvalidOperationException($"\"{text}\" is too long to send.");
                _w.Write(text);
            }

            public void Seats(ref List<Seat> v, bool progress)
            {
                _w.Write((byte)v.Count);
                foreach (var s in v)
                {
                    _w.Write(s.Id);
                    if (progress) { _w.Write(Math.Clamp(s.Progress, 0, 1)); continue; }
                    _w.Write(s.Name);
                    _w.Write(s.Colour);
                    _w.Write(s.Ping);
                }
            }

            public void Setup(ref MatchSetup v)
            {
                _w.Write(v.RandomOrder);
                _w.Write((byte)v.Courses.Count);
                foreach (string c in v.Courses) _w.Write(c);
                _w.Write((byte)v.Changes.Count);
                foreach (var c in v.Changes)
                {
                    _w.Write(c.Id);
                    _w.Write(c.Value);
                }
            }
        }

        private sealed class In : IField
        {
            private const int MostCourses = 64, MostChanges = 100;

            private readonly BinaryReader _r;
            public In(BinaryReader r) => _r = r;

            public void Byte(ref byte v) => v = _r.ReadByte();
            public void Short(ref ushort v) => v = _r.ReadUInt16();
            public void Int(ref uint v) => v = _r.ReadUInt32();
            public void Long(ref ulong v) => v = _r.ReadUInt64();
            public void Number(ref float v, float low, float high) => v = One(low, high);
            public void Text(ref string v, int most) => v = Words(most);

            public void Double(ref double v)
            {
                v = _r.ReadDouble();
                if (double.IsNaN(v) || double.IsInfinity(v)) throw new FormatException();
            }

            public void Place(ref Vector3 v, float most) => v = new Vector3(One(-most, most), One(-most, most), One(-most, most));

            public void Looks(ref Looks v)
            {
                ushort raw = _r.ReadUInt16();
                if (raw > 4095) throw new FormatException();
                v = (Looks)raw;
            }

            public void Kind<T>(ref T v) where T : struct, Enum
            {
                v = (T)Enum.ToObject(typeof(T), _r.ReadByte());
                if (!Enum.IsDefined(typeof(T), v)) throw new FormatException();
            }

            public void Seats(ref List<Seat> v, bool progress)
            {
                int count = _r.ReadByte();
                if (count > MostPlayers) throw new FormatException();
                v = new List<Seat>();
                for (int i = 0; i < count; i++)
                {
                    var seat = new Seat { Id = _r.ReadUInt16() };
                    if (progress) seat.Progress = One(0, 1);
                    else
                    {
                        seat.Name = Words(LongestName * 2);
                        seat.Colour = _r.ReadByte();
                        seat.Ping = _r.ReadUInt16();
                        if (seat.Colour >= MostPlayers) throw new FormatException();
                    }
                    v.Add(seat);
                }
                if (v.Select(s => s.Id).Distinct().Count() != v.Count) throw new FormatException();
            }

            public void Setup(ref MatchSetup v)
            {
                v = new MatchSetup { RandomOrder = _r.ReadBoolean() };
                int courses = _r.ReadByte();
                if (courses > MostCourses) throw new FormatException();
                for (int i = 0; i < courses; i++) v.Courses.Add(Words(40));
                int changes = _r.ReadByte();
                if (changes > MostChanges) throw new FormatException();
                for (int i = 0; i < changes; i++) v.Changes.Add(new MatchSetup.Change { Id = Words(40), Value = One(-1000, 1000) });
            }

            private float One(float low, float high)
            {
                float v = _r.ReadSingle();
                if (!(v >= low && v <= high)) throw new FormatException(); // also refuses NaN
                return v;
            }

            private string Words(int most)
            {
                // The length comes first. Check it before reading, so a made-up one can't ask for gigabytes.
                long at = _r.BaseStream.Position;
                int first = _r.ReadByte();
                if (first >= 128) first = (first & 127) | (_r.ReadByte() << 7);
                if (first > most * 4) throw new FormatException();
                _r.BaseStream.Position = at;
                string text = _r.ReadString();
                if (text.Length > most) throw new FormatException();
                return text;
            }
        }
    }
}
