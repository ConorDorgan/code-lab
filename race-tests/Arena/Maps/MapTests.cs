using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    /// <summary>Every arena can be stood on, seen across and got around, by a real RunnerBody.</summary>
    public sealed class MapTests
    {
        private const float Eye = 1.35f, LongestView = 47, LongestBigView = 52; // for a map for more than four
        private readonly ITestOutputHelper _out;
        public MapTests(ITestOutputHelper output) { _out = output; }

        public static IEnumerable<object[]> Ids => ArenaMaps.All.Select(m => new object[] { m.Id });

        private static IEnumerable<(string What, Vector3 At)> Spots(ArenaMap map)
        {
            for (int i = 0; i < map.Spawns.Count; i++) yield return ($"spawn {i}", map.Spawns[i].At);
            for (int i = 0; i < map.HealthSpots.Count; i++) yield return ($"health {i}", map.HealthSpots[i]);
            for (int i = 0; i < map.GunSpots.Count; i++) yield return ($"gun {i}", map.GunSpots[i]);
            yield return ("hill", map.Hill);
        }

        private static bool Stands(ArenaMap map, Vector3 at) =>
            map.Boxes.Any(b => Math.Abs(b.Top.Y - at.Y) < 0.02f && Math.Abs(at.X - b.Top.X) <= b.Width / 2 - 0.2f && Math.Abs(at.Z - b.Top.Z) <= b.Length / 2 - 0.2f)
            && !map.Boxes.Any(b => b.High.Y > at.Y + 0.05f && b.Low.Y < at.Y + 1.7f && Math.Abs(at.X - b.Top.X) < b.Width / 2 + 0.4f && Math.Abs(at.Z - b.Top.Z) < b.Length / 2 + 0.4f);

        [Theory, MemberData(nameof(Ids))]
        public void EverySpotIsOnOpenGround(string id)
        {
            var map = ArenaMaps.Get(id);
            var bad = Spots(map).Where(s => !Stands(map, s.At)).Select(s => $"{s.What} {s.At}").ToList();
            Assert.True(bad.Count == 0, string.Join("\n", bad));
        }

        [Theory, MemberData(nameof(Ids))]
        public void HasWhatModesNeed(string id)
        {
            var map = ArenaMaps.Get(id);
            _out.WriteLine($"{id}: {map.Boxes.Count} boxes, {map.Spawns.Count} spawns, {map.HealthSpots.Count} health, {map.GunSpots.Count} guns");
            Assert.True(map.Boxes.Count <= 150);
            Assert.True(map.Boxes.All(b => b.Width > 0 && b.Length > 0 && b.Height > 0 && b.Look != null));
            Assert.InRange(map.Spawns.Count(s => s.Team == 0), 6, 16);
            Assert.InRange(map.Spawns.Count, 10, 20);
            Assert.True(map.Spawns.Count(s => s.Team == 1) >= 4 && map.Spawns.Count(s => s.Team == 2) >= 4);
            Assert.True(map.HealthSpots.Count >= 3 && map.GunSpots.Count >= 4);
        }

        [Theory, MemberData(nameof(Ids))]
        public void TeamsStartApartAndUnseen(string id)
        {
            var map = ArenaMaps.Get(id);
            var run = map.Build();
            var seen = new List<string>();
            foreach (var a in map.Spawns.Where(s => s.Team == 1))
                foreach (var b in map.Spawns.Where(s => s.Team == 2))
                {
                    if (run.Clear(a.At + Vector3.UnitY * Eye, b.At + Vector3.UnitY * Eye) || run.Clear(a.At + Vector3.UnitY * Eye, b.At + Vector3.UnitY * 0.8f)) seen.Add($"{a.At} sees {b.At}");
                    Assert.True(Vector3.Distance(a.At, b.At) > 15);
                }
            Assert.True(seen.Count == 0, string.Join("\n", seen));
        }

        /// <summary>Somebody starting shouldn't have their nose to a wall.</summary>
        [Theory, MemberData(nameof(Ids))]
        public void SpawnsLookSomewhereUseful(string id)
        {
            var map = ArenaMaps.Get(id);
            var run = map.Build();
            var bad = map.Spawns.Where(s => run.Cover(s.At + Vector3.UnitY * Eye, new Vector3(MathF.Sin(s.Yaw), 0, MathF.Cos(s.Yaw)) * 5).Share < 1).Select(s => $"{s.At} {s.Yaw:0.0}").ToList();
            Assert.True(bad.Count == 0, string.Join("\n", bad));
        }

        [Theory, MemberData(nameof(Ids))]
        public void ViewsAreBroken(string id)
        {
            var map = ArenaMaps.Get(id);
            var run = map.Build();
            var places = new ArenaPaths(map, run).Places;
            var random = new Random(1);
            float longest = 0;
            Vector3 one = default, other = default;
            int seen = 0;
            const int tries = 60000;
            for (int i = 0; i < tries; i++)
            {
                Vector3 a = places[random.Next(places.Count)] + Vector3.UnitY * Eye, b = places[random.Next(places.Count)] + Vector3.UnitY * Eye;
                if (!run.Clear(a, b)) continue;
                seen++;
                if (Vector3.Distance(a, b) > longest) (longest, one, other) = (Vector3.Distance(a, b), a, b);
            }
            _out.WriteLine($"{id}: longest view {longest:0.0} m, {one} to {other}. {100.0 * seen / tries:0}% of places see each other");
            Assert.True(longest <= (map.Most > 4 ? LongestBigView : LongestView));
        }

        [Theory, MemberData(nameof(Ids))]
        public void PathsAreQuickToMake(string id)
        {
            var map = ArenaMaps.Get(id);
            var run = map.Build();
            new ArenaPaths(map, run);
            var watch = new Stopwatch();
            ArenaPaths paths = null;
            double built = double.MaxValue; // the best of a few, since other things run at the same time
            for (int i = 0; i < 5; i++)
            {
                watch.Restart();
                paths = new ArenaPaths(map, run);
                built = Math.Min(built, watch.Elapsed.TotalMilliseconds);
            }
            var way = new List<ArenaPaths.Step>(128);
            var spots = Spots(map).Select(s => s.At).ToArray();
            foreach (var a in spots) foreach (var b in spots) paths.Find(a, b, way);
            long before = GC.GetAllocatedBytesForCurrentThread();
            watch.Restart();
            foreach (var a in spots) foreach (var b in spots) paths.Find(a, b, way);
            double each = watch.Elapsed.TotalMilliseconds / (spots.Length * spots.Length);
            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            _out.WriteLine($"{id}: built in {built:0} ms, {paths.Places.Count} places, a search takes {each * 1000:0} microseconds and allocates {made} bytes");
            Assert.True(built < 200);
            Assert.True(made < 200);
        }

        [Theory, MemberData(nameof(Ids))]
        public void EverySpotReachesEveryOther(string id)
        {
            var map = ArenaMaps.Get(id);
            var paths = new ArenaPaths(map, map.Build());
            var way = new List<ArenaPaths.Step>();
            var bad = new List<string>();
            foreach (var (from, a) in Spots(map))
            {
                if (Vector3.Distance(paths.Nearest(a), a) > 1.2f) bad.Add($"{from} {a} is {Vector3.Distance(paths.Nearest(a), a):0.0} m from anywhere");
                foreach (var (to, b) in Spots(map))
                {
                    paths.Find(a, b, way);
                    if (way.Count == 0) bad.Add($"{from} to {to}");
                    else if (Vector3.Distance(way[way.Count - 1].At, b) > 1.3f) bad.Add($"{from} to {to} ends at {way[way.Count - 1].At}");
                }
            }
            Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
        }

        /// <summary>Jumps at it from below for a few seconds.</summary>
        private static bool GetsUp(ArenaMap map, float x, float z, int wayX, int wayZ, float top)
        {
            var under = map.Boxes.Where(o => o.High.Y < top - 0.4f && Math.Abs(x - o.Top.X) < o.Width / 2 && Math.Abs(z - o.Top.Z) < o.Length / 2).ToList();
            if (under.Count == 0) return true;
            var run = map.Build();
            var you = new RunnerBody(run, new CharacterStats(), new Show());
            you.Place(new Vector3(x, under.Max(o => o.High.Y), z), Vector3.Zero);
            for (int i = 0; i < 240; i++)
            {
                run.Step(you.Standing);
                you.Step(new Orders { Move = i % 80 > 14 ? new Vector2(wayX, wayZ) : Vector2.Zero, Jump = i % 80 == 8, JumpHeld = true });
                if (you.Standing != null && you.Y > top - 0.1f) return true;
            }
            return false;
        }

        /// <summary>
        /// A ledge that can be grabbed but has something on top of it leaves runners hanging and dropping, so there shouldn't be any:
        /// supports go up through what they hold, and stacks are one box.
        /// </summary>
        [Theory, MemberData(nameof(Ids))]
        public void NoLedgeIsATrap(string id)
        {
            var map = ArenaMaps.Get(id);
            var bad = new HashSet<string>();
            bool Solid(float x, float z, float low, float high, float wide) =>
                map.Boxes.Any(o => o.High.Y > low && o.Low.Y < high && Math.Abs(x - o.Top.X) < o.Width / 2 + wide && Math.Abs(z - o.Top.Z) < o.Length / 2 + wide);
            foreach (var b in map.Boxes)
                foreach (var (sx, sz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    for (float t = -0.45f; t <= 0.46f; t += 0.15f)
                    {
                        float x = b.Top.X + (sx != 0 ? sx * b.Width / 2 : t * b.Width), z = b.Top.Z + (sz != 0 ? sz * b.Length / 2 : t * b.Length), y = b.Top.Y;
                        if (Solid(x + sx * 0.35f, z + sz * 0.35f, y - 1.2f, y + 0.2f, 0.28f)) continue; // no room to hang there
                        if (!map.Boxes.Any(o => o.High.Y > map.LavaLevel && o.High.Y < y - 0.4f && o.High.Y > y - 3.2f && Math.Abs(x + sx * 0.5f - o.Top.X) < o.Width / 2 && Math.Abs(z + sz * 0.5f - o.Top.Z) < o.Length / 2)) continue;
                        if (Solid(x - sx * 0.35f, z - sz * 0.35f, y + 0.3f, y + 1.5f, 0.28f) && !GetsUp(map, x + sx * 0.9f, z + sz * 0.9f, -sx, -sz, y)) bad.Add($"{b.Look} {b.Top} at {x:0.0} {z:0.0}");
                    }
            Assert.True(bad.Count == 0, string.Join("\n", bad));
        }

        /// <summary>A climb can end on the strip between a rail and the edge, where the way on is over the rail.</summary>
        [Theory, InlineData(16.49f, -1.5f), InlineData(-16.3f, -3.5f), InlineData(-16.3f, 1.4f)]
        public void ABotHopsARailItIsOutsideOf(float x, float z)
        {
            var map = ArenaMaps.Get("crystal_hollow");
            var paths = new ArenaPaths(map, map.Build());
            var run = map.Build();
            var you = new RunnerBody(run, new CharacterStats(), new Show());
            you.Place(new Vector3(x, 3, z), Vector3.Zero);
            var walker = new ArenaWalker(paths, you);
            walker.Go(map.Hill);
            int ticks = 0;
            for (; ticks < 60 * 20 && !walker.Arrived; ticks++)
            {
                run.Step(you.Standing);
                you.Step(walker.Step());
            }
            _out.WriteLine($"{ticks / 60.0:0.0} s, ends at {you.Position}");
            Assert.True(Vector3.Distance(you.Position, map.Hill) < 1.5f, $"stuck at {you.Position}");
        }

        /// <summary>A bot walks from every spawn to every other spot.</summary>
        [Theory, MemberData(nameof(Ids))]
        public void ABotGetsEverywhere(string id)
        {
            var map = ArenaMaps.Get(id);
            var paths = new ArenaPaths(map, map.Build());
            var bad = new List<string>();
            double most = 0, sum = 0;
            int trips = 0, tries = 0;
            foreach (var spawn in map.Spawns)
                foreach (var (what, to) in Spots(map))
                {
                    if (Vector3.Distance(to, spawn.At) < 1) continue;
                    var run = map.Build();
                    var you = new RunnerBody(run, new CharacterStats(), new Show());
                    you.Place(spawn.At, Vector3.Zero);
                    var walker = new ArenaWalker(paths, you);
                    you.Step(default);
                    walker.Go(to);
                    int ticks = 0;
                    while (ticks < 60 * 25 && !walker.Arrived && !you.IsDown) { ticks++; run.Step(you.Standing); you.Step(walker.Step()); }
                    trips++;
                    tries += walker.Tries;
                    most = Math.Max(most, ticks / 60.0);
                    sum += ticks / 60.0;
                    if (you.IsDown || Vector3.Distance(you.Position, to) > 1.6f) bad.Add($"{spawn.At} to {what} {to}: {(you.IsDown ? "fell" : "stuck")} at {you.Position} after {ticks / 60.0:0.0} s, {walker.Tries} tries");
                }
            _out.WriteLine($"{id}: {trips} trips, {sum / trips:0.0} s on average and {most:0.0} at most, thought again {tries} times, {bad.Count} failed");
            Assert.True(bad.Count == 0, $"{bad.Count}\n" + string.Join("\n", bad.Take(25)));
            Assert.True(most < 20);
        }
    }
}
