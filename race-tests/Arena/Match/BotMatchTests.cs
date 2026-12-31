using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    /// <summary>Whole matches with nobody but bots, as fast as they'll go: every mode on every map.</summary>
    public class BotMatchTests
    {
        private readonly ITestOutputHelper _out;
        public BotMatchTests(ITestOutputHelper output) => _out = output;

        public static IEnumerable<object[]> Everything() => from mode in ArenaModes.All from map in ArenaMaps.All select new object[] { mode.Id, map.Id };

        [Theory, MemberData(nameof(Everything))]
        public void Every_mode_can_be_finished_on_every_map(string mode, string map)
        {
            var arena = new Arena(ArenaMaps.All.First(m => m.Id == map), ArenaModes.Get(mode), 6, 1, new Show(), 11, player: false);
            int kills = 0, falls = 0, stuck = 0;
            var places = new List<string>();
            arena.Killed += k => { if (k.By == null) falls++; else kills++; };
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int most = (int)((Arena.CountIn + arena.Rules.Minutes * 60 + Arena.SuddenTime + 1) * 60), ticks = 0;
            for (; ticks < most && arena.Now != Arena.Stage.Over; ticks++)
            {
                arena.Step();
                foreach (var f in arena.Fighters)
                {
                    Assert.False(float.IsNaN(f.Position.X + f.Position.Y + f.Yaw + f.Pitch), $"{f.Name} is nowhere");
                    if (f.Bot.StuckFor < 5 || f.Bot.StuckFor > 5 + 1.5f * Arena.Tick) continue;
                    stuck++;
                    places.Add($"{f.Position:0.0} going to {f.Bot.Goal:0.0}");
                }
            }
            _out.WriteLine($"{mode} on {map}: {ticks / 60} s, {kills} knockouts, {falls} falls, best {arena.ScoreOf(arena.Table[0])}/{arena.Mode.Limit}, {clock.Elapsed.TotalMilliseconds * 1000 / ticks:0} us a tick, stuck {stuck}");
            Assert.Equal(Arena.Stage.Over, arena.Now);
            Assert.True(kills >= 10, $"only {kills} knockouts");
            Assert.True(falls <= Math.Max(4, kills / 3), $"{falls} falls and {kills} knockouts");
            Assert.True(stuck <= 1, "stuck at " + string.Join(", ", places));
        }
    }
}
