using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using FootRace;
using FootRace.Core;
using Xunit;

namespace SoundTests
{
    public class SoundTests
    {
        private static string Root([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), ".."));
        private static string Assets => Path.Combine(Root(), "unity", "Assets");

        private static HashSet<string> Mixed()
        {
            string scripts = Path.Combine(Assets, "Scripts");
            string tables = File.ReadAllText(Path.Combine(scripts, "AudioMix.cs")) + File.ReadAllText(Path.Combine(scripts, "Arena", "Guns", "GunSounds.cs"));
            return Regex.Matches(tables, "\\[\"(\\w+)\"\\]\\s*=").Select(m => m.Groups[1].Value).ToHashSet();
        }

        private static HashSet<string> Files() => Directory.GetFiles(Path.Combine(Assets, "sounds"), "*.wav").Select(Path.GetFileNameWithoutExtension).ToHashSet();

        [Fact]
        public void Every_sound_the_game_asks_for_is_there_and_in_the_mix()
        {
            var files = Files();
            var mixed = Mixed();
            var asked = Directory.GetFiles(Path.Combine(Assets, "Scripts"), "*.cs", SearchOption.AllDirectories)
                .SelectMany(f => File.ReadLines(f).Where(l => Regex.IsMatch(l, "Sound|Near\\(|Heard\\(|Play\\(|PlayAt\\("))
                    .SelectMany(l => Regex.Matches(l, "(?:Sound|SoundAt|Near|Heard|Play|PlayAt|GoDown)\\((?:sounds, )?\"([a-z_0-9]+)\"").Select(m => m.Groups[1].Value))).Distinct().ToList();
            Assert.True(asked.Count > 50, $"Only found {asked.Count}");
            Assert.Equal(new string[0], asked.Where(s => !files.Contains(s)));
            Assert.Equal(new string[0], asked.Where(s => !mixed.Contains(s)));
        }

        [Fact]
        public void Every_file_is_a_take_of_something_in_the_mix()
        {
            var files = Files();
            var mixed = Mixed();
            Assert.Equal(new string[0], files.Where(f => !mixed.Contains(f.Split('-')[0])));
            Assert.Equal(new string[0], mixed.Where(m => !files.Contains(m)));
            foreach (string step in new[] { "footstep", "footstep_hard" })
                Assert.True(files.Count(f => f.Split('-')[0] == step) >= 6, step + " needs plenty of takes, as steps are heard the most");
        }

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        public void Steps_come_with_the_distance_whatever_the_frame_rate(int frames)
        {
            var arena = FootRace.Tests.MatchTests.Begun("pistols", 1);
            var body = arena.You.Body;
            var head = new Head();
            head.Follow(body, body.Position, 0, 1 / 60f, true);
            for (int i = 0; i < 60; i++) head.Follow(body, body.Position, 0, 1 / 60f, false);
            Assert.Equal(0, head.Steps);
            double far = 0;
            for (int i = 0; i < 360; i++)
            {
                arena.Step(new Orders { Move = new Vector2(MathF.Cos(i / 20f), MathF.Sin(i / 20f)) });
                var v = body.Velocity;
                if (body.Standing != null) far += Math.Sqrt(v.X * v.X + v.Z * v.Z) / 60;
                for (int j = 0; j < frames; j++) head.Follow(body, body.Position, 0, 1f / 60 / frames, false);
            }
            Assert.True(far > 15, $"only went {far:0.0} m");
            Assert.InRange(head.Steps, far / 2.513 - 2, far / 2.513 + 2);
        }
    }
}
