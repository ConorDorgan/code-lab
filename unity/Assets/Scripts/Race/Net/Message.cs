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
        Ping = 1, Pong, Hello, Refused, Room, Start, Next, Ready, Go, At, Hit, Pull, Place, Effect, Show, Done, Finish, End, Left, Bye, Pick, Picked,
        // In an arena
        Poses, Fired, Claim, Fell, Hurt, Out, Back, Armed, Given, Item, Scores, Told,
        Wear,
        // In a Power-Up Showdown
        Poll, Vote, Voted,
        Swap,
        // Coming back to a match
        Key, Resume, Past, Return,
        Voice
    }

    public enum Refusal : byte { Full = 1, Started, Version }
    public enum Touch : byte { Shield = 1, Freeze, Drop }
    public enum Shown : byte { Use = 1, Banana, Slip, Shot, RopeOver, Shove, Hook, Bounce, Smack, Lasso, Caught, Strike, Reflected, Fizzled, Blew, Passed, Got, Finished }

    [Flags]
    public enum Looks : ushort
    {
        None = 0, Safe = 1, Gone = 2, Grounded = 4, Frozen = 8, Shielded = 16, Covered = 32, Floating = 64, Boosted = 128, Limp = 256, Aiming = 512, Gliding = 1024, Hooked = 2048, Drawing = 4096, Riding = 8192, Mirrored = 16384
    }

    /// <summary>Someone in a room, as it's sent.</summary>
    public struct Seat
    {
        public ushort Id;
        public string Name;
        public byte Colour;
        public Style Style;
        /// <summary>Null is the usual.</summary>
        public Loadout Loadout;
        public ushort Ping;
        /// <summary>In an End message: how far along the course they got, 0 to 1.</summary>
        public float Progress;
    }

    [Flags]
    public enum Marks : byte { None = 0, Head = 1, Blast = 2, Lift = 4, Lava = 8, Take = 16, Here = 32, Fought = 64, Call = 128 }

    /// <summary>How someone in an arena is doing, as it's sent.</summary>
    public struct Tally
    {
        public ushort Score, Kills, Deaths, Assists;
        public byte Rung;
    }

    /// <summary>
    /// Anything one computer tells another. docs/ONLINE_UNITY.md says how it fits together. Each kind uses only some of the fields.
    /// TryRead never throws: whatever is malformed, too big or out of range is refused whole.
    /// </summary>
    public sealed class Message
    {
        public const int Version = 15, MostBytes = 4096, MostPlayers = 8, LongestName = 16, LongestBuild = 64;
        public const byte Nobody = 255;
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
        /// <summary>Set if they're playing in the arenas, and then Setup doesn't matter.</summary>
        public ArenaSetup Arena;
        public Vector3 P, V;
        public float Facing, Health, Damage, Time;
        /// <summary>Seconds without steering, or below 0 for the usual.</summary>
        public float Stun = -1;
        public float Safe;
        public Looks Looks;
        /// <summary>What the sender's runner wears.</summary>
        public Style Style;
        /// <summary>The guns the sender brings to an arena.</summary>
        public Loadout Loadout;
        /// <summary>The sender's course clock, in ticks.</summary>
        public uint Tick;
        /// <summary>For a ping and its answer.</summary>
        public double Stamp;
        /// <summary>In a Past: an order the host gave earlier, as it was sent. In a Voice: 20 ms of it.</summary>
        public byte[] Bytes;

        // In an arena. People are their place in Arena.Fighters, or Nobody. Life is explained at Pose.
        public byte By, Who, Life, Stage;
        public Marks Marks;
        public Vector3 Q;
        public float Power, Spread;
        /// <summary>Null for none.</summary>
        public GunDef Gun, Second;
        public List<Pose> Poses;
        public List<float> Healths;
        public List<Tally> Tallies;

        public bool Is(Marks mark) => (Marks & mark) != 0;

        /// <summary>Positions and voices can go missing: another is on its way. Everything else has to arrive.</summary>
        public bool CanBeLost => Type == Say.At || Type == Say.Poses || Type == Say.Voice;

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
                case Say.Hello: f.Short(ref Number); f.Text(ref Build, LongestBuild); f.Text(ref Name, LongestName * 4); f.Style(ref Style); f.Loadout(ref Loadout); break; // Number is the version
                case Say.Refused: f.Kind(ref Why); break;
                case Say.Room: f.Seats(ref Seats, false); f.Short(ref You); break;
                case Say.Start: f.Long(ref Seed); f.Setup(ref Setup); f.Arena(ref Arena); f.Seats(ref Seats, false); break;
                case Say.Next: case Say.Ready: case Say.Go: case Say.Poll: f.Byte(ref Race); break;
                case Say.At:
                    f.Byte(ref Race); f.Int(ref Tick); f.Place(ref P, Far); f.Speed(ref V, Fast); f.Small(ref Facing, 10); f.Text(ref Animation, 24);
                    f.Small(ref Health, 1); f.Looks(ref Looks); f.Text(ref Item, 24);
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
                case Say.Vote: case Say.Pick: f.Byte(ref Race); f.Short(ref Number); break; // which of the guns or upgrades on offer
                case Say.Voted: case Say.Picked: f.Byte(ref Race); f.Short(ref You); f.Short(ref Number); break; // You is who picked
                case Say.Left: f.Short(ref You); break;
                case Say.Poses: f.Byte(ref Race); f.Int(ref Tick); f.Poses(ref Poses, Far, Fast); f.Healths(ref Healths); break; // healths only from the host
                case Say.Fired:
                    f.Byte(ref Race); f.Int(ref Tick); f.Byte(ref By); f.Gun(ref Gun); f.Place(ref P, Far); f.Place(ref V, 2); f.Place(ref Q, Far); // eye, way and barrel
                    f.Number(ref Power, 0, 1); f.Number(ref Spread, 0, 90); f.Short(ref Number);
                    break;
                case Say.Claim: case Say.Hurt:
                    f.Byte(ref Race); f.Byte(ref By); f.Byte(ref Who); f.Gun(ref Gun); f.Number(ref Damage, 0, 2000); f.Number(ref Health, 0, 1000); // what's left
                    f.Place(ref V, Hard); f.Place(ref P, Far); f.Place(ref Q, Far); f.Marks(ref Marks); // the push, where it hit, and where it came from
                    break;
                case Say.Fell: f.Byte(ref Race); f.Byte(ref Who); f.Byte(ref Life); break;
                case Say.Out: f.Byte(ref Race); f.Byte(ref By); f.Byte(ref Who); f.Gun(ref Gun); f.Place(ref V, Hard); f.Marks(ref Marks); break;
                case Say.Back: f.Byte(ref Race); f.Byte(ref Who); f.Byte(ref Life); f.Place(ref P, Far); f.Number(ref Facing, -10, 10); break;
                case Say.Armed: f.Byte(ref Race); f.Byte(ref Who); f.Gun(ref Gun); f.Gun(ref Second); f.Marks(ref Marks); break;
                case Say.Given: f.Byte(ref Race); f.Byte(ref Who); break;
                case Say.Item: f.Byte(ref Race); f.Short(ref Number); f.Byte(ref By); f.Gun(ref Gun); f.Marks(ref Marks); break; // which, who has it, and what it is now
                case Say.Scores:
                    f.Byte(ref Race); f.Byte(ref Stage); f.Number(ref Time, 0, 7200); f.Short(ref To); f.Short(ref Owner); // the two teams' scores
                    f.Byte(ref Who); f.Number(ref Power, 0, 600); f.Marks(ref Marks); f.Tallies(ref Tallies); // the star, and seconds until the next change
                    break;
                case Say.Told: f.Byte(ref Race); f.Byte(ref Who); f.Text(ref Name, 40); f.Text(ref Build, 160); f.Marks(ref Marks); break;
                case Say.Wear: f.Style(ref Style); f.Loadout(ref Loadout); break;
                case Say.Swap: f.Byte(ref Race); f.Byte(ref Who); f.Loadout(ref Loadout); break;
                case Say.Bye: break;
                case Say.Key: f.Long(ref Seed); break; // goes before a hello, whose fields can't change or other versions couldn't be told why they're refused
                case Say.Resume: // a Start, with who they are, where they were, and how many orders follow
                    f.Long(ref Seed); f.Setup(ref Setup); f.Arena(ref Arena); f.Seats(ref Seats, false); f.Short(ref You); f.Byte(ref Race); f.Place(ref P, Far); f.Short(ref Number);
                    break;
                case Say.Past: f.Number(ref Time, 0, 86400); f.Bytes(ref Bytes, 1024); break; // Time is seconds ago
                case Say.Return: f.Short(ref You); break;
                case Say.Voice: f.Short(ref Number); f.Byte(ref Stage); f.Bytes(ref Bytes, VoiceCodec.MostBytes); break; // Stage is 1 for the first of what they say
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
            /// <summary>Sent sixty times a second, so in two bytes each: a part in 32767 of the most.</summary>
            void Small(ref float v, float most);
            void Speed(ref Vector3 v, float most);
            void Text(ref string v, int most);
            void Bytes(ref byte[] v, int most);
            void Looks(ref Looks v);
            void Style(ref Style v);
            void Loadout(ref Loadout v);
            void Kind<T>(ref T v) where T : struct, Enum;
            void Seats(ref List<Seat> v, bool progress);
            void Setup(ref MatchSetup v);
            void Arena(ref ArenaSetup v);
            void Gun(ref GunDef v);
            void Marks(ref Marks v);
            void Poses(ref List<Pose> v, float far, float fast);
            void Healths(ref List<float> v);
            void Tallies(ref List<Tally> v);
        }

        private static byte GunAt(GunDef gun)
        {
            for (int i = 0; i < GunCatalog.Everything.Count; i++) if (GunCatalog.Everything[i] == gun) return (byte)i;
            return Nobody;
        }

        private const int StateBits = 7, OnGround = 8, Sliding = 16, Crouching = 32, Aiming = 64, WallLeft = 128;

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

            public void Bytes(ref byte[] v, int most)
            {
                if (v.Length > most) throw new InvalidOperationException($"{v.Length} bytes are too many to send.");
                _w.Write((ushort)v.Length);
                _w.Write(v);
            }

            public void Style(ref Style v) => _w.Write(v.Number);

            public void Loadout(ref Loadout v)
            {
                var guns = v ?? FootRace.Loadout.Usual[0];
                _w.Write(GunAt(guns.Main));
                _w.Write(GunAt(guns.Side));
            }

            public void Kind<T>(ref T v) where T : struct, Enum => _w.Write(Convert.ToByte(v));

            public void Place(ref Vector3 v, float most)
            {
                var safe = Within(v, most);
                _w.Write(safe.X);
                _w.Write(safe.Y);
                _w.Write(safe.Z);
            }

            public void Small(ref float v, float most) => _w.Write((short)Math.Round(Within(new Vector3(v, 0, 0), most).X / most * short.MaxValue));

            public void Speed(ref Vector3 v, float most)
            {
                float x = v.X, y = v.Y, z = v.Z;
                Small(ref x, most);
                Small(ref y, most);
                Small(ref z, most);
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
                    _w.Write(s.Style.Number);
                    var guns = s.Loadout;
                    Loadout(ref guns);
                    _w.Write(s.Ping);
                }
            }

            public void Setup(ref MatchSetup v)
            {
                _w.Write((byte)v.Courses.Count);
                foreach (string c in v.Courses) _w.Write(c);
                _w.Write((byte)v.Changes.Count);
                foreach (var c in v.Changes)
                {
                    _w.Write(c.Id);
                    _w.Write(c.Value);
                }
            }

            public void Arena(ref ArenaSetup v)
            {
                _w.Write(v != null);
                if (v == null) return;
                _w.Write(v.Mode ?? "");
                _w.Write(v.Map ?? "");
                _w.Write((byte)Math.Clamp(v.Fill, 0, FootRace.Arena.Most));
                _w.Write((byte)Math.Clamp(v.Rounds, 1, ArenaSetup.MostRounds));
                _w.Write((byte)Math.Clamp(v.Skill, 0, 2));
                _w.Write((byte)v.View);
                _w.Write((byte)v.Showdown);
                _w.Write(v.Loadouts);
            }

            public void Gun(ref GunDef v) => _w.Write(GunAt(v));
            public void Marks(ref Marks v) => _w.Write((byte)v);

            public void Poses(ref List<Pose> v, float far, float fast)
            {
                _w.Write((byte)(v?.Count ?? 0));
                if (v == null) return;
                foreach (var p in v)
                {
                    Vector3 at = p.At, velocity = p.Velocity;
                    _w.Write(p.Who);
                    _w.Write(p.Life);
                    Place(ref at, far);
                    float yaw = p.Yaw, pitch = p.Pitch;
                    Speed(ref velocity, fast);
                    Small(ref yaw, 10);
                    Small(ref pitch, 2);
                    _w.Write(p.Facing);
                    _w.Write((byte)((int)p.State | (p.Grounded ? OnGround : 0) | (p.Slides ? Sliding : 0) | (p.Crouches ? Crouching : 0) | (p.Aims ? Aiming : 0) | (p.WallOnLeft ? WallLeft : 0)));
                    _w.Write(GunAt(p.Gun));
                }
            }

            public void Healths(ref List<float> v)
            {
                _w.Write((byte)(v?.Count ?? 0));
                if (v != null) foreach (float h in v) _w.Write((ushort)Math.Clamp(h * 10, 0, ushort.MaxValue));
            }

            public void Tallies(ref List<Tally> v)
            {
                _w.Write((byte)(v?.Count ?? 0));
                if (v == null) return;
                foreach (var t in v)
                {
                    _w.Write(t.Score);
                    _w.Write(t.Kills);
                    _w.Write(t.Deaths);
                    _w.Write(t.Assists);
                    _w.Write(t.Rung);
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

            public void Small(ref float v, float most)
            {
                short raw = _r.ReadInt16();
                if (raw == short.MinValue) throw new FormatException();
                v = raw * most / short.MaxValue;
            }

            public void Speed(ref Vector3 v, float most)
            {
                Small(ref v.X, most);
                Small(ref v.Y, most);
                Small(ref v.Z, most);
            }

            public void Place(ref Vector3 v, float most) => v = new Vector3(One(-most, most), One(-most, most), One(-most, most));

            public void Bytes(ref byte[] v, int most)
            {
                int count = _r.ReadUInt16();
                if (count > most) throw new FormatException();
                v = _r.ReadBytes(count);
                if (v.Length != count) throw new FormatException();
            }

            public void Looks(ref Looks v)
            {
                ushort raw = _r.ReadUInt16();
                if (raw > 32767) throw new FormatException();
                v = (Looks)raw;
            }

            public void Style(ref Style v)
            {
                if (!FootRace.Style.TryRead(_r.ReadUInt64(), out v)) throw new FormatException();
            }

            public void Loadout(ref Loadout v)
            {
                GunDef main = null, side = null;
                Gun(ref main);
                Gun(ref side);
                v = FootRace.Loadout.Of(main, side) ?? throw new FormatException();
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
                        Style(ref seat.Style);
                        Loadout(ref seat.Loadout);
                        seat.Ping = _r.ReadUInt16();
                        if (seat.Colour >= MostPlayers) throw new FormatException();
                    }
                    v.Add(seat);
                }
                if (v.Select(s => s.Id).Distinct().Count() != v.Count) throw new FormatException();
            }

            public void Setup(ref MatchSetup v)
            {
                v = new MatchSetup();
                int courses = _r.ReadByte();
                if (courses > MostCourses) throw new FormatException();
                for (int i = 0; i < courses; i++) v.Courses.Add(Words(40));
                int changes = _r.ReadByte();
                if (changes > MostChanges) throw new FormatException();
                for (int i = 0; i < changes; i++) v.Changes.Add(new MatchSetup.Change { Id = Words(40), Value = One(-1000, 1000) });
            }

            public void Arena(ref ArenaSetup v)
            {
                v = null;
                if (!_r.ReadBoolean()) return;
                v = new ArenaSetup { Mode = Words(40), Map = Words(40), Fill = _r.ReadByte(), Rounds = _r.ReadByte(), Skill = _r.ReadByte(), View = (ViewRule)_r.ReadByte(), Showdown = (ShowdownKind)_r.ReadByte(), Loadouts = _r.ReadBoolean() };
                if (v.Fill > FootRace.Arena.Most || v.Rounds < 1 || v.Rounds > ArenaSetup.MostRounds || v.Skill > 2 || v.View > ViewRule.Third || v.Showdown > ShowdownKind.LastStanding) throw new FormatException();
            }

            public void Gun(ref GunDef v)
            {
                byte at = _r.ReadByte();
                if (at != Nobody && at >= GunCatalog.Everything.Count) throw new FormatException();
                v = at == Nobody ? null : GunCatalog.Everything[at];
            }

            public void Marks(ref Marks v) => v = (Marks)_r.ReadByte();

            private int Count()
            {
                int count = _r.ReadByte();
                return count <= FootRace.Arena.Most ? count : throw new FormatException();
            }

            public void Poses(ref List<Pose> v, float far, float fast)
            {
                int count = Count();
                v = new List<Pose>(count);
                for (int i = 0; i < count; i++)
                {
                    var p = new Pose { Who = _r.ReadByte(), Life = _r.ReadByte() };
                    Place(ref p.At, far);
                    Speed(ref p.Velocity, fast);
                    Small(ref p.Yaw, 10);
                    Small(ref p.Pitch, 2);
                    p.Facing = _r.ReadByte();
                    int doing = _r.ReadByte();
                    p.State = (Core.RunnerState)(doing & StateBits);
                    if (!Enum.IsDefined(typeof(Core.RunnerState), p.State)) throw new FormatException();
                    p.Grounded = (doing & OnGround) != 0;
                    p.Slides = (doing & Sliding) != 0;
                    p.Crouches = (doing & Crouching) != 0;
                    p.Aims = (doing & Aiming) != 0;
                    p.WallOnLeft = (doing & WallLeft) != 0;
                    Gun(ref p.Gun);
                    v.Add(p);
                }
            }

            public void Healths(ref List<float> v)
            {
                int count = Count();
                v = new List<float>(count);
                for (int i = 0; i < count; i++) v.Add(_r.ReadUInt16() / 10f);
            }

            public void Tallies(ref List<Tally> v)
            {
                int count = Count();
                v = new List<Tally>(count);
                for (int i = 0; i < count; i++) v.Add(new Tally { Score = _r.ReadUInt16(), Kills = _r.ReadUInt16(), Deaths = _r.ReadUInt16(), Assists = _r.ReadUInt16(), Rung = _r.ReadByte() });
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
