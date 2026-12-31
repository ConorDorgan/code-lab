using System;
using System.Linq;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>What the player sees between ticks: on a 240 Hz screen, four pictures to a tick, nothing may stand still and then jump.</summary>
    public class SmoothTests
    {
        private const int Pictures = 4;

        private static Arena Begin(string gun, string other = null)
        {
            var arena = new Arena(ArenaMaps.All[0], ArenaModes.Get("free_for_all"), 1, 1, new Show(), 5);
            while (!arena.IsOn) arena.Step();
            arena.You.Arm(GunCatalog.Get(gun), other == null ? null : GunCatalog.Get(other));
            return arena;
        }

        /// <summary>Runs a tick and gives the view at each picture up to the next: how high it looks in degrees, and the zoom.</summary>
        private static (float Up, float Zoom)[] Seen(Arena arena, Orders orders, Trigger trigger)
        {
            arena.Step(orders, trigger);
            return Enumerable.Range(1, Pictures).Select(i =>
            {
                arena.Aim.Follow(arena.You.Position, Arena.Tick / Pictures, false, (float)i / Pictures);
                return (Eyes.Towards(arena.Aim.View(arena.You.Position).Way).Pitch / Eyes.Rad, arena.Aim.Zoom);
            }).ToArray();
        }

        [Fact]
        public void Recoil_moves_in_every_picture_while_firing()
        {
            var arena = Begin("foreman");
            var up = Enumerable.Range(0, 60).SelectMany(_ => Seen(arena, default, new Trigger { Held = true })).Select(s => s.Up).Skip(20).ToArray();
            float whole = up.Zip(up.Skip(Pictures), (a, b) => Math.Abs(b - a)).Max(), most = up.Zip(up.Skip(1), (a, b) => Math.Abs(b - a)).Max();
            Assert.True(whole > 0.1f, "it never kicked");
            Assert.True(most < whole * 0.5f, $"{most} degrees in one picture, and {whole} in a whole tick");
        }

        [Fact]
        public void Sights_come_up_in_even_steps()
        {
            var arena = Begin("long_goodbye");
            var zoom = Enumerable.Range(0, 30).SelectMany(_ => Seen(arena, new Orders { Aim = true }, default)).Select(s => s.Zoom).ToArray();
            Assert.Equal(arena.You.Held.Gun.Zoom, zoom[^1], 2);
            Assert.True(zoom.Zip(zoom.Skip(1), (a, b) => b / a).Max() < 1.06f);
        }

        [Fact]
        public void Changing_guns_never_jumps_the_view()
        {
            var arena = Begin("long_goodbye", "grandad");
            for (int i = 0; i < 30; i++) Seen(arena, new Orders { Aim = true }, default);
            (float Up, float Zoom) before = default;
            for (int i = 0; i < 4; i++) before = Seen(arena, new Orders { Aim = true }, new Trigger { Pressed = i == 0, Held = i == 0 })[^1];
            Assert.True(before.Up > 1 && before.Zoom > 4);
            for (int i = 0; i < 40; i++)
                foreach (var now in Seen(arena, new Orders { Switch = i == 0 }, default))
                {
                    Assert.True(Math.Abs(now.Up - before.Up) < 1, $"jumped {now.Up - before.Up} degrees");
                    Assert.True(Math.Abs(now.Zoom / before.Zoom - 1) < 0.12f, $"zoom went from {before.Zoom} to {now.Zoom}");
                    before = now;
                }
            Assert.Equal("grandad", arena.You.Held.Gun.Id);
            Assert.Equal(1, before.Zoom, 2);
        }

        [Fact]
        public void Shots_still_go_where_the_match_says_not_where_its_drawn()
        {
            var arena = Begin("foreman");
            for (int i = 0; i < 20; i++) Seen(arena, default, new Trigger { Held = true });
            arena.Aim.Follow(arena.You.Position, 0.001f, false, 0);
            Assert.Equal(arena.You.Way, arena.Aim.Ray().Way);
        }
    }
}
