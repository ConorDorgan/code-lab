using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>Not a test: race-tests/rate.sh uses it to measure how hard the courses are. Without RATE set it does nothing.</summary>
    public class RateTests
    {
        private static string Ask(string name, string usual) => Environment.GetEnvironmentVariable(name) is string s && s.Length > 0 ? s : usual;

        [Fact]
        public void Rate()
        {
            string to = Ask("RATE", "");
            if (to == "") return;
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle; // someone may be playing
            var who = (Skill)typeof(Skill).GetField(Ask("SKILL", "Decent")).GetValue(null);
            int runs = int.Parse(Ask("RUNS", "4"));
            double limit = double.Parse(Ask("LIMIT", "400"));
            var only = Ask("ONLY", "");
            var sections = Maps.Library.Where(s => only == "" || only.Split(',').Contains(s.Id)).ToList();
            var all = new ConcurrentBag<(string Id, int Seed, Scout Bot, double Took)>();
            Parallel.ForEach(sections.SelectMany(s => Enumerable.Range(1, runs).Select(r => (s, r))), new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Ask("JOBS", "4")) }, job =>
            {
                var clock = Stopwatch.StartNew();
                var bot = new Scout(job.s, CharacterStats.From(Array.Empty<UpgradeDef>()), who, job.r);
                bot.Run(limit, null, double.Parse(Ask("PATIENCE", "120")));
                all.Add((job.s.Id, job.r, bot, clock.Elapsed.TotalSeconds));
            });
            using var file = new StreamWriter(to);
            foreach (var g in all.GroupBy(a => a.Id).OrderBy(g => g.Average(a => a.Bot.Falls.Count)))
            {
                file.WriteLine($"{g.Average(a => a.Bot.Falls.Count):0.00} {g.Key,-22} {g.Average(a => a.Bot.Race.Run.Time):0} s, {g.First().Bot.Race.Course.Finish.Z:0} m, finished {g.Count(a => a.Bot.Race.You.Done)}/{g.Count()}, {g.Average(a => a.Took):0.0} s to work out"
                    + string.Concat(g.Where(a => !a.Bot.Race.You.Done).Select(a => $", stuck at {a.Bot.Race.You.Z:0} ({a.Bot.Stuck})")));
                file.WriteLine("    from " + string.Join(", ", g.SelectMany(a => a.Bot.Falls).GroupBy(f => f.From).OrderBy(f => f.Key).Select(f => $"{f.Key:0}: {f.Count() / (double)g.Count():0.0}")));
                file.WriteLine("    " + string.Join(", ", g.SelectMany(a => a.Bot.Falls).GroupBy(f => f.Where).OrderByDescending(f => f.Count()).Take(14).Select(f => $"{f.Key} x{f.Count()}")));
            }
        }
    }
}
