using System.Globalization;
using System.Numerics;
using FootRace.Core;
using Xunit;

public class GoblinTests
{
    const double Dt = 1 / 60.0;
    static readonly List<SectionDef> Roomy = SectionText.Parse(File.ReadAllText(Repo.At("race-tests", "practice.txt")));
    static readonly List<SectionDef> Library = SectionText.Parse(File.ReadAllText(Repo.At("core", "Runtime", "Resources", "sections.txt")));
    static PlacedPlatform Ground(float x, float y, float z, float w, float l, PlatformKind kind = PlatformKind.Solid, float h = 0) =>
        new PlacedPlatform { Top = new Vector3(x, y, z), Width = w, Length = l, Kind = kind, Height = h };
    static readonly PlacedPlatform[] Field = { Ground(0, 0, 500, 40, 1000) };

    sealed class Runner
    {
        public string Id = "a";
        public Vector3 Pos = new Vector3(0, 0, 30), Velocity = new Vector3(0, 0, 8);
        public bool Grounded = true, Open = true, Shielded, Bystander;
        public GoblinRunner Now => new GoblinRunner { Id = Id, Position = Pos, Grounded = Grounded, Open = Open, Shielded = Shielded, Bystander = Bystander };
    }

    // Runs until he turns up in front of the runner.
    static (GoblinRules rules, Goblin goblin) Meet(Runner r, ulong seed = 1, PlacedPlatform[]? ground = null)
    {
        var rules = new GoblinRules(seed, 1, 0, 1000);
        for (int i = 0; i < 60 * 110; i++)
        {
            if (Run(rules, r, ground).Any(e => e.Kind == GoblinEventKind.Appeared)) return (rules, rules.Goblins[0]);
        }
        throw new Exception("He never came.");
    }

    static List<GoblinEvent> Run(GoblinRules rules, Runner r, PlacedPlatform[]? ground = null)
    {
        r.Pos += r.Velocity * (float)Dt;
        return rules.Tick(Dt, new[] { r.Now }, ground ?? Field);
    }

    static List<GoblinEvent> Until(GoblinRules rules, Runner r, double seconds, Action<double>? each = null)
    {
        var all = new List<GoblinEvent>();
        for (int i = 0; i < seconds * 60; i++) { each?.Invoke(i * Dt); all.AddRange(Run(rules, r)); }
        return all;
    }

    [Fact]
    public void WarnsThenTripsWhoeverCarriesOn()
    {
        for (ulong seed = 1; seed < 20; seed++)
        {
            var r = new Runner();
            var (rules, goblin) = Meet(r, seed);
            Assert.Equal(GoblinState.Appear, goblin.State);
            Assert.Empty(Until(rules, r, GoblinRules.Warning - 0.05));
            var trip = Assert.Single(Until(rules, r, 0.4));
            Assert.Equal((GoblinEventKind.Tripped, "a"), (trip.Kind, trip.RunnerId));
            Assert.Equal(GoblinState.Laugh, goblin.State);
        }
    }

    [Fact]
    public void LaughsInFrontOfWhoeverFellThenGoes()
    {
        var r = new Runner();
        var (rules, goblin) = Meet(r);
        while (goblin.State != GoblinState.Laugh) Run(rules, r);
        r.Velocity = new Vector3(0, 0, 2.8f);
        r.Open = false;
        Until(rules, r, 0.8);
        Assert.False(goblin.Moving);
        var to = goblin.Position - r.Pos;
        Assert.InRange(to.Z, 1, 5);
        Assert.InRange(Math.Abs(to.X), 1, 2);
        Assert.True(Vector3.Dot(goblin.Facing, to) < 0, "he faces them");
        Until(rules, r, 1.5);
        Assert.Equal(GoblinState.Laugh, goblin.State);
        Until(rules, r, 1.3);
        Assert.Empty(rules.Goblins);
    }

    [Fact]
    public void JumpingSwervingAndStoppingAllWork()
    {
        var ways = new Action<Runner, double>[]
        {
            (r, t) => { double air = t - 0.65; r.Pos.Y = air > 0 && air < 0.76 ? (float)(9.49 * air - 12.5 * air * air) : 0; r.Grounded = r.Pos.Y <= 0; },
            (r, t) => { if (t > 0.3) r.Velocity = new Vector3(5.7f, 0, 5.7f); },
            (r, t) => { if (t > 0.4) r.Velocity = Vector3.Zero; }
        };
        foreach (var way in ways)
        {
            var r = new Runner();
            var (rules, goblin) = Meet(r);
            var events = Until(rules, r, 1.8, t => way(r, t));
            Assert.Equal(GoblinEventKind.Dodged, Assert.Single(events).Kind);
            Assert.True(goblin.State == GoblinState.ShakeFist || goblin.State == GoblinState.FallOver);
        }
    }

    [Fact]
    public void ShieldsHurtHisFootAndImmuneRunnersAreLeftAlone()
    {
        var r = new Runner();
        var (rules, goblin) = Meet(r);
        r.Shielded = true;
        Assert.Equal(GoblinEventKind.Blocked, Assert.Single(Until(rules, r, 1)).Kind);
        Assert.Equal(GoblinState.HurtFoot, goblin.State);

        r = new Runner();
        (rules, _) = Meet(r);
        r.Open = false;
        Assert.Equal(GoblinEventKind.Dodged, Assert.Single(Until(rules, r, 1.5)).Kind);
    }

    [Fact]
    public void HittingHimSendsHimOffAndSometimesPays()
    {
        int drops = 0;
        for (ulong seed = 1; seed <= 200; seed++)
        {
            var r = new Runner();
            var (rules, goblin) = Meet(r, seed);
            Assert.True(rules.Hit(goblin));
            Assert.False(rules.Hit(goblin));
            var taken = Until(rules, r, 0.6);
            Assert.Empty(rules.Goblins);
            Assert.DoesNotContain(taken, e => e.Kind == GoblinEventKind.Tripped);
            if (rules.Drops.Count == 0) continue;
            drops++;
            r.Pos = new Vector3((float)rules.Drops[0].X, 0, (float)rules.Drops[0].Z);
            Assert.Equal(GoblinEventKind.Collected, Assert.Single(Run(rules, r)).Kind);
            Assert.Empty(rules.Drops);
        }
        Assert.InRange(drops / 200.0, 0.25, 0.45);
    }

    [Theory]
    [InlineData("in the air")]
    [InlineData("immune")]
    [InlineData("slow")]
    [InlineData("a bystander")]
    [InlineData("near an edge")]
    [InlineData("just respawned")]
    public void NeverComesForSomeone(string who)
    {
        for (ulong seed = 1; seed < 6; seed++)
        {
            var rules = new GoblinRules(seed, 6, 0, 1000);
            var r = new Runner { Grounded = who != "in the air", Open = who != "immune", Bystander = who == "a bystander" };
            if (who == "slow") r.Velocity.Z = 3;
            // Platforms 9 m long: always less than the 4 m he leaves past him.
            var ground = who == "near an edge" ? Enumerable.Range(0, 100).Select(i => Ground(0, 0, i * 10, 40, 9)).ToArray() : Field;
            for (int i = 0; i < 60 * 100; i++)
            {
                if (who == "just respawned" && i % 170 == 0) r.Pos.X = r.Pos.X > 0 ? -4 : 4;
                Assert.Empty(Run(rules, r, ground));
            }
        }
    }

    [Fact]
    public void OnlyEverStandsOnClearSolidGround()
    {
        int visits = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            // The game's own courses leave him little room, so every other one is a roomy course kept for tests.
            var course = CourseBuilder.Build(seed, (int)(seed % 6) + 1, 6, seed % 2 == 0 ? Library : Roomy);
            var rules = new GoblinRules(seed, 6, course);
            var rng = new Rng(seed);
            // Runners pass straight over every piece in turn, on a random line. Nobody gets up, so he always gets them.
            foreach (var p in course.Platforms.Where(p => p.Kind != PlatformKind.Wall).Concat(course.Platforms.Where(p => p.IsCheckpoint)))
            {
                float across = (float)(rng.NextDouble() - 0.5) * p.Width;
                double turn = (rng.NextDouble() - 0.5) * 1.2;
                var v = new Vector3((float)Math.Sin(turn), 0, (float)Math.Cos(turn)) * 8;
                var pos = p.Top + new Vector3(across, 0, -p.Length / 2);
                for (; Math.Abs(pos.X - p.Top.X) <= p.Width / 2 && pos.Z <= p.Top.Z + p.Length / 2; pos += v * (float)Dt)
                {
                    foreach (var e in rules.Tick(Dt, new[] { new GoblinRunner { Id = "a", Position = pos, Grounded = true, Open = true } }, course.Platforms))
                    {
                        if (e.Kind != GoblinEventKind.Appeared) continue;
                        visits++;
                        Assert.InRange(e.Goblin.Position.Z, course.Start.Z + GoblinRules.FromStart, course.Finish.Z - GoblinRules.FromFinish);
                        Assert.Contains(course.Platforms, q => q.Kind == PlatformKind.Solid && Over(q, pos + v / 8 * 10, 0));
                    }
                    foreach (var g in rules.Goblins)
                    {
                        Assert.Contains(course.Platforms, q => q.Kind == PlatformKind.Solid && Over(q, g.Position, 0.001f));
                        Assert.DoesNotContain(course.Platforms, q => q.Kind != PlatformKind.Solid && q.Kind != PlatformKind.Wall && Over(q, g.Position, 0));
                    }
                }
            }
        }
        Assert.True(visits > 20, $"{visits} visits");
    }

    static bool Over(PlacedPlatform q, Vector3 at, float grow) =>
        Math.Abs(q.Top.Y - at.Y) < 0.31f && Math.Abs(q.Top.X - at.X) <= q.Width / 2 + grow && Math.Abs(q.Top.Z - at.Z) <= q.Length / 2 + grow;

    [Fact]
    public void LikesLeadersAndLaterRacesAndSharesHisTime()
    {
        double[] Visits(int race)
        {
            var count = new double[4];
            for (ulong seed = 1; seed <= 60; seed++)
            {
                var rules = new GoblinRules(seed, race, 0, 3000);
                var field = new[] { Ground(0, 0, 1500, 60, 3000) };
                var runners = Enumerable.Range(0, 4).Select(i => new Runner { Id = i.ToString(), Pos = new Vector3(i * 8 - 12, 0, 60 - i * 12) }).ToArray();
                for (int t = 0; t < 60 * 180; t++)
                {
                    foreach (var r in runners) r.Pos += r.Velocity * (float)Dt;
                    foreach (var e in rules.Tick(Dt, runners.Select(r => r.Now), field))
                        if (e.Kind == GoblinEventKind.Appeared) count[int.Parse(e.RunnerId)] += 1 / 60.0;
                    Assert.True(rules.Goblins.Count <= GoblinRules.Most);
                }
            }
            return count;
        }
        double[] first = Visits(1), last = Visits(6);
        Assert.True(first[0] > first[3] * 1.4, string.Join(" ", first));
        Assert.True(last.Sum() > first.Sum() * 1.2);
        Assert.InRange(first.Average(), 2, 5);
    }

    [Fact]
    public void KeepsOutOfTheStormAndOfTheWayOfLightning()
    {
        int marks = 0, visits = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var events = new RaceEvents(seed, 6);
            var rules = new GoblinRules(seed, 6, 0, 1000);
            var caught = new GoblinRules(seed, 6, 0, 1000);
            var r = new Runner();
            for (int i = 0; i < 60 * 110; i++)
            {
                r.Pos += r.Velocity * (float)Dt;
                events.Tick(Dt, new[] { new EventRunner { Id = "a", Position = r.Pos } }, Field);
                marks += events.Marks.Count;
                foreach (var e in rules.Tick(Dt, new[] { r.Now }, Field, events.Marks, r.Pos.Z - 20).Where(e => e.Kind == GoblinEventKind.Appeared))
                {
                    visits++;
                    foreach (var m in events.Marks) Assert.True((m.Position - rules.Goblins.Last().Position).Length() > m.Radius);
                }
                Assert.Empty(caught.Tick(Dt, new[] { r.Now }, Field, null, r.Pos.Z + 1));
            }
        }
        Assert.True(marks > 0 && visits > 10, $"{marks} {visits}");
    }

    [Fact]
    public void SameSeedSameGoblin()
    {
        Goblin a = Meet(new Runner(), 7).goblin, b = Meet(new Runner(), 7).goblin;
        Assert.Equal((a.Position, a.Mood, a.FromSide), (b.Position, b.Mood, b.FromSide));
    }

    [Fact]
    public void GoblinMatchesTheRecording()
    {
        var path = Repo.At("tests", "recordings", "goblin-recording.txt");
        var lines = Record();
        if (Environment.GetEnvironmentVariable("UPDATE_RECORDING") == "1") File.WriteAllLines(path, lines);
        Assert.Equal(File.ReadAllLines(path), lines);
        foreach (var kind in Enum.GetNames<GoblinEventKind>()) Assert.Contains(lines, l => l.Contains(kind));
        foreach (var state in Enum.GetNames<GoblinState>().Where(s => s != "Vanish")) Assert.Contains(lines, l => l.Contains(state));
    }

    // Three runners wander about for seven minutes at 30 ticks a second, jumping, shielded and immune now and then. Someone
    // hits every fourth goblin. Each line: the runners (in 64ths of a metre), a hit, every goblin (each fifth tick), then the events.
    static List<string> Record()
    {
        var rules = new GoblinRules(1, 9, -60, 500);
        var rng = new Rng(5);
        var ground = new[]
        {
            Ground(0, 0, 0, 60, 80), Ground(0, 0.25f, 60, 60, 40), Ground(8, 0, 10, 8, 8, PlatformKind.Crumbling), Ground(-20, 1, -10, 10, 10),
            Ground(-6, 4, 30, 1, 14, PlatformKind.Wall, 5)
        };
        var lines = new List<string>();
        var pos = new[] { new Vector3(0, 0, -30), new Vector3(8, 0, -20), new Vector3(-8, 0, -36) };
        var move = new Vector3[3];
        string Num(double v) => (Math.Round(v, 3) + 0.0).ToString("0.###", CultureInfo.InvariantCulture);
        string List(IEnumerable<string> items) => string.Join(",", items) is { Length: > 0 } text ? text : "-";
        for (int i = 0; i < 30 * 420; i++)
        {
            var words = new List<string>();
            var runners = new List<GoblinRunner>();
            for (int k = 0; k < 3; k++)
            {
                if (i % 150 == 0) move[k] = new Vector3(rng.NextInt(7) - 3, 0, rng.NextInt(5) + 4) / 32;
                pos[k] += move[k];
                if (Math.Abs(pos[k].X) > 29 || pos[k].Z > 79) pos[k] = new Vector3(k * 8 - 8, 0, -38);
                // Off to get what he dropped.
                var drop = rules.Drops.FirstOrDefault(d => d.TimeLeft < 13);
                if (k == 0 && drop != null) pos[k] = new Vector3((float)Math.Round(drop.X * 32) / 32, 0, (float)Math.Round(drop.Z * 32) / 32);
                pos[k].Y = pos[k].Z > 40 ? 0.25f : 0;
                int mode = (i / 30 + k * 3) % 13;
                bool air = mode == 1 || mode == 2;
                var at = pos[k] + new Vector3(0, air ? 1 : 0, 0);
                var r = new GoblinRunner { Id = "abc"[k].ToString(), Position = at, Grounded = !air, Open = mode != 3, Shielded = mode > 10, Bystander = k == 2 && i > 9000 };
                runners.Add(r);
                words.Add(FormattableString.Invariant($"{at.X * 64}:{at.Y * 64}:{at.Z * 64}:{(r.Grounded ? 1 : 0)}{(r.Open ? 1 : 0)}{(r.Shielded ? 1 : 0)}{(r.Bystander ? 1 : 0)}"));
            }
            var hit = rules.Goblins.FirstOrDefault(g => g.Id % 4 == 3 && g.Open && g.Time > 0.3);
            words.Add(hit == null ? "-" : $"hit{hit.Id}");
            if (hit != null) rules.Hit(hit);
            var events = rules.Tick(1 / 30.0, runners, ground);
            words.Add(i % 5 > 0 ? "" : List(rules.Goblins.Select(g => $"{g.Id}:{g.State}:{Num(g.Position.X)}:{Num(g.Position.Y)}:{Num(g.Position.Z)}:{Num(g.Facing.X)}:{Num(g.Facing.Z)}:{g.Mood}:{(g.Moving ? 1 : 0)}")));
            words.Add(List(events.Select(e => $"{e.Kind}:{e.Goblin?.Id ?? -1}:{e.RunnerId}")));
            lines.Add(string.Join(" ", words));
        }
        return lines;
    }
}
