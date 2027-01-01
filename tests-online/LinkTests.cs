using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace FootRace.Online.Tests
{
    public class LinkTests
    {
        private static byte[] B(int n, int length = 4) => BitConverter.GetBytes(n).Concat(new byte[length - 4]).ToArray();

        /// <summary>The sure way is slow here, so most come in a repeat first.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(0.3)]
        [InlineData(1)]
        public void WhateverIsLostOrLateEverythingSureComesOnceAndInOrder(double lost)
        {
            var random = new Random(2);
            var way = new List<(double At, byte[] Bytes)>();
            double now = 0, sureAt = 0;
            var from = new Link((bytes, canBeLost) =>
            {
                if (!canBeLost) way.Add((sureAt = Math.Max(sureAt, now + random.NextDouble()), bytes));
                else if (random.NextDouble() >= lost) way.Add((now + random.NextDouble() * 0.1, bytes));
            });
            var to = new Link((bytes, canBeLost) => { });
            var got = new List<int>();
            for (int i = 0; i < 2000; i++, now += 1 / 60.0)
            {
                if (i < 1800) from.Send(B(i, 4 + random.Next(500)), false, now);
                from.Flush(now);
                foreach (var m in way.Where(w => w.At <= now).ToList()) { way.Remove(m); to.Hear(m.Bytes, b => got.Add(BitConverter.ToInt32(b, 0))); }
            }
            Assert.Equal(Enumerable.Range(0, 1800), got);
        }

        [Fact]
        public void PacksAreFewAndFitInAPacket()
        {
            var packs = new List<byte[]>();
            var link = new Link((bytes, canBeLost) => packs.Add(bytes));
            for (int i = 0; i < 40; i++) link.Send(B(i, 60), true, 0);
            link.Flush(0);
            Assert.InRange(packs.Count, 3, 4);
            Assert.All(packs, p => Assert.InRange(p.Length, 1, 900));
            var got = new List<int>();
            foreach (var p in packs) new Link((b, l) => { }).Hear(p, b => got.Add(BitConverter.ToInt32(b, 0)));
            Assert.Equal(Enumerable.Range(0, 40), got);
            packs.Clear();
            link.Flush(1);
            Assert.Empty(packs); // nothing to say
        }

        [Fact]
        public void RubbishNeverThrows()
        {
            var random = new Random(4);
            var link = new Link((b, l) => { });
            for (int i = 0; i < 50000; i++)
            {
                var bytes = new byte[random.Next(1, 60)];
                random.NextBytes(bytes);
                bytes[0] = (byte)(250 + i % 2);
                link.Hear(bytes, b => Assert.NotEmpty(b));
            }
        }
    }
}
