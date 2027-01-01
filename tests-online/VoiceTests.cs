using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;
using Xunit;

namespace FootRace.Online.Tests
{
    public class VoiceTests
    {
        internal const int Out = 48000;

        /// <summary>Something like a voice: a buzz with the notes of a mouth in it, in words with gaps between them.</summary>
        internal static float[] Speech(double seconds, int rate, double note = 130, bool gaps = true)
        {
            var s = new float[(int)(seconds * rate)];
            for (int i = 0; i < s.Length; i++)
            {
                double t = i / (double)rate, v = 0;
                for (int h = 1; h * note < 4000; h++) v += Math.Sin(2 * Math.PI * h * note * t) * (Math.Exp(-Math.Pow((h * note - 600) / 250, 2)) + 0.5 * Math.Exp(-Math.Pow((h * note - 1500) / 300, 2)) + 0.05);
                s[i] = (float)(v * 0.1 * (gaps && t % 0.8 > 0.5 ? 0 : 1));
            }
            return s;
        }

        internal static float Loud(IReadOnlyList<float> s, int from, int count) => (float)Math.Sqrt(Enumerable.Range(from, count).Average(i => s[i] * s[i]));

        internal static bool Whole(float[] s) => s.All(x => x >= -1 && x <= 1); // and so not NaN either

        private static (List<(bool Starts, byte[] Bytes)> Sent, VoiceIn In) Talk(float[] heard, int rate, int channels = 1, bool byKey = false, Func<double, bool> wanted = null)
        {
            var sent = new List<(bool, byte[])>();
            var into = new VoiceIn((starts, bytes) => sent.Add((starts, bytes)));
            int some = rate / 100 * channels;
            for (int i = 0; i + some <= heard.Length; i += some) into.Hear(heard.Skip(i).Take(some).ToArray(), some, channels, rate, byKey, wanted?.Invoke(i / (double)rate / channels) ?? true);
            return (sent, into);
        }

        [Theory]
        [InlineData(48000, 1)]
        [InlineData(44100, 2)]
        [InlineData(16000, 1)]
        public void AnyMicrophoneIsSentAtTheSameSpeed(int rate, int channels)
        {
            var mono = Speech(4, rate, gaps: false);
            var (sent, _) = Talk(mono.SelectMany(s => Enumerable.Repeat(s, channels)).ToArray(), rate, channels);
            Assert.InRange(sent.Count, 196, 202);
            Assert.True(sent[0].Starts && sent.Count(s => s.Starts) == 1);
            Assert.True(sent.All(s => s.Bytes.Length > 0 && s.Bytes.Length <= VoiceCodec.MostBytes));
            Assert.InRange(sent.Sum(s => s.Bytes.Length) / 4.0, 1000, 4500); // bytes a second
        }

        [Fact]
        public void AnOpenMicrophoneSendsNothingInAQuietRoom()
        {
            var random = new Random(1);
            var hiss = Enumerable.Range(0, 48000 * 4).Select(_ => (float)(random.NextDouble() - 0.5) * 0.01f).ToArray();
            Assert.Empty(Talk(hiss, 48000).Sent);
            var words = Speech(4, 48000).Zip(hiss, (a, b) => a + b).ToArray();
            Assert.InRange(Talk(words, 48000).Sent.Count, 100, 205);
        }

        [Fact]
        public void WithAKeyNothingIsSentUntilItsHeld()
        {
            var words = Speech(3, 48000, gaps: false);
            Assert.Empty(Talk(words, 48000, 1, true, t => false).Sent);
            Assert.InRange(Talk(words, 48000, 1, true, t => t > 1 && t < 2).Sent.Count, 50, 60);
        }

        [Fact]
        public void QuietAndLoudMicrophonesComeOutAlike()
        {
            float After(float times)
            {
                var (sent, _) = Talk(Speech(5, 48000, gaps: false).Select(s => s * times).ToArray(), 48000);
                var heard = Play(sent, 0, 0, 0).Sound;
                return Loud(heard, Out * 3, Out);
            }
            float quiet = After(0.2f), loud = After(3);
            Assert.InRange(quiet / loud, 0.6f, 1.6f);
        }

        /// <summary>Sends it over a line that loses, delays and freezes, to a speaker that reads at its own steady speed.</summary>
        private static (List<float> Sound, VoiceLine Line, double Most) Play(List<(bool Starts, byte[] Bytes)> sent, double lost, double jitter, double freezeEach, int seed = 3)
        {
            var random = new Random(seed);
            var line = new VoiceLine();
            var due = new List<(double At, int N)>();
            for (int i = 0; i < sent.Count; i++)
            {
                double at = i * 0.02 + 0.05 + random.NextDouble() * jitter;
                if (freezeEach > 0 && at % freezeEach < 0.3) at += 0.3 - at % freezeEach;
                if (random.NextDouble() >= lost) due.Add((at, i));
            }
            due = due.OrderBy(d => d.At).ToList();
            var sound = new List<float>();
            var some = new float[800];
            double most = 0;
            int next = 0;
            for (double now = 0; now < sent.Count * 0.02 + 2; now += 1 / 60.0)
            {
                for (; next < due.Count && due[next].At <= now; next++) line.Hear((ushort)(65500 + due[next].N), sent[due[next].N].Starts, sent[due[next].N].Bytes, now);
                line.Step(now);
                line.Read(some, some.Length, Out);
                sound.AddRange(some);
                if (line.IsPlaying) most = Math.Max(most, line.Waiting);
            }
            return (sound, line, most);
        }

        /// <summary>The share of 20 ms pieces with nothing in them, once it's begun.</summary>
        private static double Holes(List<float> sound, double seconds)
        {
            int piece = Out / 50, from = (int)(0.5 * Out) / piece, to = (int)(seconds * Out) / piece;
            return Enumerable.Range(from, to - from).Count(p => Loud(sound, p * piece, piece) < 0.008f) / (double)(to - from);
        }

        [Fact]
        public void AGoodLineIsWholeAndQuick()
        {
            var (sent, _) = Talk(Speech(6, 48000, gaps: false), 48000);
            var (sound, line, most) = Play(sent, 0, 0.005, 0);
            Assert.Equal(0, Holes(sound, 5.8));
            Assert.Equal(0, line.Patched);
            Assert.InRange(most, 0, 0.13);
            Assert.Equal(VoiceLine.LeastWait, line.Wait, 3);
        }

        [Fact]
        public void ABadLineIsPatchedAndStaysInTime()
        {
            var (sent, _) = Talk(Speech(12, 48000, gaps: false), 48000);
            var (sound, line, _) = Play(sent, 0.1, 0.05, 0);
            Assert.True(line.Patched > 20);
            Assert.InRange(Holes(sound, 11.8), 0, 0.05);
            Assert.InRange(line.Wait, VoiceLine.LeastWait, VoiceLine.MostWait);
        }

        [Fact]
        public void FreezesDontLeaveItBehind()
        {
            var (sent, _) = Talk(Speech(12, 48000, gaps: false), 48000);
            var (sound, line, most) = Play(sent, 0.03, 0.03, 2);
            Assert.InRange(Holes(sound, 11.8), 0, 0.15);
            Assert.True(most < 0.75, $"{most} s waiting");
            Assert.True(Loud(sound, sound.Count - Out / 2, Out / 2) < 0.001f); // and it stopped when they did
        }

        [Fact]
        public void NonsenseIsSilentAndDoesNoHarm()
        {
            var random = new Random(9);
            var line = new VoiceLine();
            var to = new float[960];
            for (int i = 0; i < 3000; i++)
            {
                var bytes = new byte[random.Next(0, VoiceCodec.MostBytes)];
                random.NextBytes(bytes);
                line.Hear((ushort)random.Next(0, 65536), random.Next(8) == 0, bytes, i * 0.01);
                line.Read(to, to.Length, Out);
                Assert.True(to.All(x => Math.Abs(x) < 9)); // and so not NaN
            }
        }
    }

    public class VoiceFxTests
    {
        private const int Out = VoiceTests.Out;

        private static float[] Through(VoiceMood mood, float[] voice, int tail = 0, Action<VoiceFx> set = null)
        {
            var fx = new VoiceFx(Out) { Mood = mood };
            set?.Invoke(fx);
            var still = new float[Out / 2];
            fx.Run(still, still.Length, new float[still.Length * 2], 2); // it has glided there
            var all = voice.Concat(new float[tail]).ToArray();
            var sound = new float[all.Length * 2];
            fx.Run(all, all.Length, sound, 2);
            return sound;
        }

        private static float[] Left(float[] both) => both.Where((_, i) => i % 2 == 0).ToArray();

        private static double Power(float[] s, double hz)
        {
            double re = 0, im = 0;
            for (int i = 0; i < s.Length; i++) { double a = 2 * Math.PI * hz * i / Out; re += s[i] * Math.Cos(a); im += s[i] * Math.Sin(a); }
            return Math.Sqrt(re * re + im * im) / s.Length;
        }

        public static IEnumerable<object[]> Moods => VoiceMoods.All.Select(a => a.Mood).Concat(new[] { VoiceMoods.Cave, VoiceMoods.Hall, VoiceMoods.Helmet }).Select(m => new object[] { m.Name });
        private static VoiceMood Called(string name) => VoiceMoods.All.Select(a => a.Mood).Concat(new[] { VoiceMoods.Cave, VoiceMoods.Hall, VoiceMoods.Helmet }).First(m => m.Name == name);

        [Theory]
        [MemberData(nameof(Moods))]
        public void EveryOneIsLoudEnoughNeverClipsAndDiesAway(string name)
        {
            var sound = Through(Called(name), VoiceTests.Speech(3, Out), Out * 8);
            Assert.True(VoiceTests.Whole(sound));
            float loud = VoiceTests.Loud(sound, 0, Out * 6), usual = VoiceTests.Loud(Through(VoiceMoods.Cave, VoiceTests.Speech(3, Out)), 0, Out * 6);
            Assert.InRange(loud / usual, 0.4f, 1.9f);
            Assert.True(VoiceTests.Loud(sound, sound.Length - Out, Out) < 0.0008f, "it rings on");
            var shout = Through(Called(name), VoiceTests.Speech(2, Out).Select(x => x * 5).ToArray());
            Assert.True(VoiceTests.Whole(shout));
        }

        [Fact]
        public void TheCaveCarriesOnAfterTheyStop()
        {
            var word = VoiceTests.Speech(0.5, Out, gaps: false);
            var cave = Left(Through(VoiceMoods.Cave, word, Out * 3));
            float said = VoiceTests.Loud(cave, Out / 4, Out / 8), after = VoiceTests.Loud(cave, Out, Out / 8), later = VoiceTests.Loud(cave, Out * 3, Out / 8);
            Assert.InRange(after / said, 0.01f, 0.5f);
            Assert.True(later < after / 4);
        }

        [Fact]
        public void HeliumIsHigherAndFarBelowIsLower()
        {
            var tone = Enumerable.Range(0, Out * 2).Select(i => (float)Math.Sin(2 * Math.PI * 440 * i / Out) * 0.2f).ToArray();
            double Note(Plight p) => Enumerable.Range(0, 90).Select(k => 200 + k * 10.0).OrderByDescending(hz => Power(Left(Through(VoiceMoods.For(p, null), tone)), hz)).First();
            Assert.InRange(Note(Plight.Balloons), 440 * 1.45, 440 * 1.75);
            Assert.InRange(Note(Plight.Out), 440 * 0.68, 440 * 0.82);
        }

        [Fact]
        public void ChangingAllTheTimeNeverClicksOrBreaks()
        {
            var fx = new VoiceFx(Out);
            var tone = Enumerable.Range(0, 480).Select(i => 0f).ToArray();
            var random = new Random(4);
            float last = 0;
            for (int n = 0; n < 1500; n++)
            {
                fx.Mood = VoiceMoods.For((Plight)(1 << random.Next(16)), VoiceMoods.Cave);
                fx.Near = (float)random.NextDouble();
                for (int i = 0; i < tone.Length; i++) tone[i] = (float)Math.Sin(2 * Math.PI * 200 * (n * 480 + i) / Out) * 0.2f;
                var sound = new float[960];
                fx.Run(tone, 480, sound, 2);
                Assert.True(VoiceTests.Whole(sound));
                last = sound[958];
            }
            Assert.False(float.IsNaN(last));
        }

        [Fact]
        public void TheWorstThingIsWhatsHeard()
        {
            Assert.Equal("From beyond", VoiceMoods.For(Plight.Out | Plight.Balloons | Plight.Falling, VoiceMoods.Cave).Name);
            Assert.Equal("Helium", VoiceMoods.For(Plight.Balloons | Plight.Boosted, VoiceMoods.Cave).Name);
            Assert.Same(VoiceMoods.Hall, VoiceMoods.For(Plight.None, VoiceMoods.Hall));
        }
    }

    public class VoiceRoomTests
    {
        private static Dictionary<Friend, List<(ushort From, ushort Number)>> Listen(Party party)
        {
            var heard = party.Friends.ToDictionary(f => f, _ => new List<(ushort, ushort)>());
            foreach (var f in party.Friends) f.Room.Spoke += m => heard[f].Add((m.From, m.Number));
            return heard;
        }

        private static void Say(Party party, Friend who, int pieces)
        {
            for (int i = 0; i < pieces; i++)
            {
                who.Room.Speak((ushort)i, i == 0, new byte[] { 1, 2, 3 });
                party.Run(1 / 60.0);
            }
            party.Run(1);
        }

        [Fact]
        public void EveryoneElseHearsInTheRoomAndInAMatch()
        {
            var party = new Party(4);
            foreach (bool racing in new[] { false, true })
            {
                if (racing) party.Begin().Racing();
                foreach (var who in new[] { party.Host, party.Friends[2] })
                {
                    var heard = Listen(party);
                    Say(party, who, 40);
                    foreach (var f in party.Friends)
                        if (f == who) Assert.Empty(heard[f]);
                        else
                        {
                            Assert.Equal(40, heard[f].Count);
                            Assert.All(heard[f], h => Assert.Equal(who.Room.Me, h.From));
                        }
                }
            }
        }

        [Fact]
        public void NobodyCanFloodTheRoom()
        {
            var party = new Party(3);
            var heard = Listen(party);
            for (int i = 0; i < 300; i++) party.Friends[1].Room.Speak((ushort)i, false, new byte[VoiceCodec.MostBytes]);
            party.Run(0.9);
            Assert.InRange(heard[party.Friends[2]].Count, 1, 80);
        }

        [Fact]
        public void ALostPieceOfVoiceHoldsNothingUp()
        {
            var party = new Party(3, net => net.Lost = 0.2);
            var heard = Listen(party);
            Say(party, party.Friends[1], 200);
            Assert.InRange(heard[party.Host].Count, 130, 190); // never sent again
            Assert.InRange(heard[party.Friends[2]].Count, 95, 165);
        }

        [Fact]
        public void WhatHappensToAFriendIsHeardInTheirVoice()
        {
            var party = new Party(2).Begin().Racing();
            var guest = party.Friends[1];
            Plight Of() => VoiceMoods.Of(party.Host.Ghost(guest), party.Host.Race);
            Assert.Equal(Plight.None, Of());
            guest.Race.You.Effects.Float();
            party.Run(0.4);
            Assert.True((Of() & Plight.Balloons) != 0);
            guest.Race.You.Effects.Freeze();
            party.Run(0.4);
            Assert.Equal("Frozen", VoiceMoods.For(Of(), VoiceMoods.Cave).Name);
            party.Host.Race.Powers.Barrages.Add(new Barrage { Item = Loot.Storm, Over = party.Host.Ghost(guest), Ends = 1e9 });
            Assert.True((Of() & Plight.Storm) != 0);
        }
    }
}
