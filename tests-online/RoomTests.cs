using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;

namespace FootRace.Online.Tests
{
    public class MessageTests
    {
        private static MatchSetup Setup() => new MatchSetup { Courses = { "a", "b" }, Changes = { new MatchSetup.Change { Id = "speed", Value = 150 } } };

        private static IEnumerable<Message> One()
        {
            var seats = new List<Seat> { new Seat { Id = 1, Name = "Player", Colour = 0, Ping = 40, Progress = 0.5f }, new Seat { Id = 7, Name = "Ænn 2", Colour = 7, Style = Style.Of("Ænn"), Loadout = Loadout.Usual[2] } };
            foreach (Say type in Enum.GetValues(typeof(Say)))
                yield return new Message
                {
                    Type = type, From = 3, To = 2, You = 7, Number = 9, Owner = 1, Race = 4, Name = "Player", Build = "b", Item = "bow", Animation = "Run", Why = Refusal.Full, Touch = Touch.Drop, Bytes = new byte[] { 1, 0, 255 },
                    Shown = Shown.Shot, Seats = seats, Seed = ulong.MaxValue, Setup = Setup(), P = new Vector3(1, 2, 3), V = new Vector3(-4, 5, 6), Facing = 1, Health = 0.5f, Damage = 5, Time = 60.5f,
                    Safe = 1.5f, Looks = Looks.Grounded | Looks.Limp, Tick = 123456, Stamp = 1.25, Style = Style.Of("Player"), Loadout = Loadout.Usual[1],
                    Arena = new ArenaSetup { Mode = "teams", Map = "toy_box", Fill = 4, Rounds = 3, Skill = 2, View = ViewRule.Third, Showdown = ShowdownKind.LastStanding, Loadouts = true }, By = 1, Who = 2, Life = 200, Stage = 1, Marks = Marks.Head | Marks.Call, Q = new Vector3(7, 8, 9),
                    Power = 0.5f, Spread = 3, Gun = GunCatalog.All[3], Healths = new List<float> { 100, 0.5f }, Tallies = new List<Tally> { new Tally { Score = 4, Kills = 3, Deaths = 2, Assists = 1, Rung = 5 } },
                    Poses = new List<Pose> { new Pose { Who = 1, Life = 2, At = new Vector3(1, 2, 3), Velocity = new Vector3(4, 5, 6), Yaw = 1, Pitch = -1, Facing = 90, State = Core.RunnerState.WallRunning, Grounded = true, Crouches = true, WallOnLeft = true, Gun = GunCatalog.All[2] } }
                };
        }

        [Fact]
        public void EveryKindComesBackTheSame()
        {
            foreach (var m in One())
            {
                Assert.True(Message.TryRead(m.Write(), out var back), m.Type.ToString());
                Assert.Equal(m.Type, back.Type);
                Assert.Equal(m.Write(), back.Write());
            }
        }

        [Fact]
        public void EveryLookCanBeSent()
        {
            foreach (Looks look in Enum.GetValues(typeof(Looks)))
            {
                Assert.True(Message.TryRead(new Message { Type = Say.At, Item = "", Animation = "Run", Looks = look }.Write(), out var back), look.ToString());
                Assert.Equal(look, back.Looks);
            }
        }

        [Fact]
        public void CutShortOrTooLongIsRefused()
        {
            foreach (var m in One())
            {
                var bytes = m.Write();
                for (int n = 0; n < bytes.Length; n++) Assert.False(Message.TryRead(bytes.Take(n).ToArray(), out _), $"{m.Type} cut to {n}");
                Assert.False(Message.TryRead(bytes.Append((byte)0).ToArray(), out _));
            }
            Assert.False(Message.TryRead(null, out _));
            Assert.False(Message.TryRead(new byte[Message.MostBytes + 1], out _));
        }

        [Fact]
        public void RubbishNeverThrows()
        {
            var random = new Random(3);
            var real = One().Select(m => m.Write()).ToList();
            for (int i = 0; i < 60000; i++)
            {
                byte[] bytes;
                if (i % 2 == 0) { bytes = new byte[random.Next(200)]; random.NextBytes(bytes); if (bytes.Length > 0) bytes[0] = (byte)random.Next(1, Enum.GetValues(typeof(Say)).Length + 1); }
                else { bytes = real[random.Next(real.Count)].ToArray(); for (int k = 0; k < 3; k++) bytes[random.Next(bytes.Length)] = (byte)random.Next(256); }
                if (!Message.TryRead(bytes, out var m)) continue;
                Assert.False(float.IsNaN(m.P.X + m.P.Y + m.P.Z + m.V.X + m.V.Y + m.V.Z + m.Health + m.Damage + m.Time + m.Facing + m.Stun + m.Safe));
            }
        }

        [Fact]
        public void NumbersOutOfRangeAreRefusedAndPulledInWhenSending()
        {
            var hit = new Message { Type = Say.Hit, V = new Vector3(float.NaN, 1e9f, float.NegativeInfinity), Damage = 1e9f };
            Assert.True(Message.TryRead(hit.Write(), out var back));
            Assert.Equal(new Vector3(0, 100, -100), back.V);
            Assert.Equal(200, back.Damage);
            var bytes = hit.Write();
            BitConverter.GetBytes(float.PositiveInfinity).CopyTo(bytes, 3 + 1 + 2);
            Assert.False(Message.TryRead(bytes, out _));
        }
    }

    public class RoomTests
    {
        [Fact]
        public void EightFriendsShareARoomWithTheirOwnNamesAndColours()
        {
            var party = new Party(8);
            foreach (var f in party.Friends)
            {
                Assert.Equal(LobbyStatus.Waiting, f.Room.Status);
                Assert.Equal(8, f.Room.Players.Count);
                Assert.Equal(8, f.Room.Players.Select(p => p.Name).Distinct().Count());
                Assert.Equal(8, f.Room.Players.Select(p => p.Colour).Distinct().Count());
                Assert.Single(f.Room.Players, p => p.IsYou);
                Assert.Single(f.Room.Players, p => p.IsHost);
                Assert.Equal(f == party.Host, f.Room.IsHost);
            }
            party.Run(5);
            Assert.All(party.Friends, f => Assert.All(f.Room.Players.Where(p => !p.IsHost), p => Assert.InRange(p.PingMs, 90, 250)));
        }

        [Fact]
        public void EveryWayOfNotGettingInIsExplained()
        {
            string Try(Party party, Friend f, string code)
            {
                party.Friends.Add(f);
                f.Room.Join(code, "Player");
                party.Run(1.5);
                party.Friends.Remove(f);
                Assert.Equal(LobbyStatus.Failed, f.Room.Status);
                return f.Room.Problem;
            }
            var full = new Party(8);
            Assert.Contains("full", Try(full, new Friend(full.Net), full.Host.Room.Code));
            Assert.Equal(8, full.Host.Room.Players.Count);

            var two = new Party(2);
            Assert.Contains("isn't a room code", Try(two, new Friend(two.Net), "ABC"));
            Assert.Contains("no room", Try(two, new Friend(two.Net), two.Host.Room.Code == "BBBBB" ? "CCCCC" : "BBBBB"));
            Assert.Contains("different versions", Try(two, new Friend(two.Net, "older"), two.Host.Room.Code));
            two.Begin();
            Assert.Contains("already started", Try(two, new Friend(two.Net), two.Host.Room.Code));
            two.Net.IsDown = true;
            Assert.Contains("internet", Try(two, new Friend(two.Net), two.Host.Room.Code));
        }

        [Fact]
        public void EveryoneSeesWhatTheOthersWear()
        {
            var party = new Party(3);
            Style[] Seen(Friend f) => f.Room.Players.Select(p => p.Style).ToArray();
            Assert.All(party.Friends, f => Assert.All(Seen(f), s => Assert.True(s.IsUsual)));

            var looks = new[] { "Winch", "Bolt", "Rivet" }.Select(Style.Of).ToArray();
            for (int i = 0; i < 3; i++) party.Friends[i].Room.Style = looks[i];
            party.Run(1);
            Assert.All(party.Friends, f => Assert.Equal(looks, Seen(f)));

            // Someone who has already picked brings it with them.
            var late = new Friend(party.Net);
            late.Room.Style = Style.Of("Davit");
            party.Friends.Add(late);
            late.Room.Join(party.Host.Room.Code, "Late");
            party.Run(1);
            Assert.All(party.Friends, f => Assert.Equal(looks.Append(Style.Of("Davit")), Seen(f)));

            party.Begin();
            Assert.All(party.Friends, f => Assert.Equal(looks.Append(Style.Of("Davit")), f.Match.Players.Select(p => p.Style)));
            Assert.Equal(looks[1], party.Host.Ghost(party.Friends[1]).Style);
        }

        [Fact]
        public void CodesCanBeTypedLoosely()
        {
            Assert.Equal("BCDFG", Room.CleanCode(" bcd-fg "));
            Assert.Null(Room.CleanCode("BCDFA"));
            Assert.Null(Room.CleanCode(null));
            Assert.Equal("Player", Room.CleanName("  \n"));
            Assert.Equal("b size=900", Room.CleanName("<b> size=900"));
            Assert.Equal(16, Room.CleanName(new string('x', 50)).Length);
        }

        [Fact]
        public void ATakenCodeIsTriedAgain()
        {
            var net = new PretendNet();
            var rolls = new Queue<int>(new[] { 0, 0, 0, 0, 0, 1, 1, 1, 1, 1 });
            var first = new Room(net.NewWire(), () => net.Now, () => new MatchSetup(), "t", n => 0);
            var second = new Room(net.NewWire(), () => net.Now, () => new MatchSetup(), "t", n => rolls.Dequeue());
            void Run() { for (int i = 0; i < 60; i++) { net.Now += 1 / 60.0; first.Step(); second.Step(); } }
            first.Host("Player");
            Run();
            second.Host("Player");
            Run();
            Assert.Equal(("BBBBB", LobbyStatus.Waiting), (first.Code, first.Status));
            Assert.Equal(("CCCCC", LobbyStatus.Waiting), (second.Code, second.Status));
        }

        [Fact]
        public void AHostWhoNeverAnswersTimesOut()
        {
            var party = new Party(1);
            var late = new Friend(party.Net);
            party.Friends.Add(late);
            party.Host.Asleep = true;
            late.Room.Join(party.Host.Room.Code, "Player");
            party.Run(14);
            Assert.Equal(LobbyStatus.Connecting, late.Room.Status);
            party.Run(2);
            Assert.Contains("didn't answer", late.Room.Problem);
        }

        [Fact]
        public void LeavingAndBeingCutOff()
        {
            var party = new Party(4);
            party.Friends[1].Room.Leave();
            party.Run(0.5);
            Assert.Equal(LobbyStatus.Offline, party.Friends[1].Room.Status);
            Assert.Equal(3, party.Host.Room.Players.Count);
            Assert.Equal(3, party.Friends[3].Room.Players.Count);

            party.Friends[2].Wire.Unplugged = true;
            party.Run(20);
            Assert.Equal(2, party.Host.Room.Players.Count);
            Assert.Equal(LobbyStatus.Rejoining, party.Friends[2].Room.Status); // still trying to get back

            party.Friends[1].Room.Join(party.Host.Room.Code, "Player"); // back again
            party.Run(1);
            Assert.Equal(3, party.Host.Room.Players.Count);

            party.Host.Room.Leave();
            party.Run(1);
            Assert.Equal("The host closed the room.", party.Friends[3].Room.Problem);
            Assert.Equal(LobbyStatus.Failed, party.Friends[3].Room.Status);
            party.Host.Room.Host("Player"); // and the host can open another
            party.Run(1);
            Assert.Equal(LobbyStatus.Waiting, party.Host.Room.Status);
            Assert.Single(party.Host.Room.Players);
        }

        [Fact]
        public void NobodyCanSpeakForSomeoneElseOrFloodTheRoom()
        {
            var party = new Party(3).Begin();
            var (host, liar, other) = (party.Host, party.Friends[1], party.Friends[2]);
            var heard = new List<Message>();
            other.Room.Heard += heard.Add;
            // Says it's the host, and orders the race to end. Then pretends a hit came from the host.
            liar.Wire.Send(0, new Message { Type = Say.End, From = Room.HostId, Race = 0, Seats = new List<Seat>() }.Write(), false);
            liar.Wire.Send(0, new Message { Type = Say.Left, From = Room.HostId, You = other.Room.Me }.Write(), false);
            liar.Wire.Send(0, new Message { Type = Say.Hit, From = Room.HostId, To = other.Room.Me }.Write(), false);
            liar.Wire.Send(0, new byte[] { 255, 1, 2, 3 }, false);
            liar.Wire.Send(0, new byte[100000], false);
            party.Run(0.5);
            Assert.All(party.Friends, f => Assert.Equal(OnlineMatch.Phase.Racing, f.Match.Now));
            Assert.Equal(liar.Room.Me, heard.Single(m => m.Type == Say.Hit).From);

            heard.Clear();
            for (int i = 0; i < 2000; i++) liar.Wire.Send(0, new Message { Type = Say.Show, Shown = Shown.Shove, Item = "" }.Write(), false);
            party.Run(0.5);
            Assert.InRange(heard.Count(m => m.Type == Say.Show), 1, 300);
        }
    }
}
