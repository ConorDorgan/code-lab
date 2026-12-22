using System.Globalization;
using System.Numerics;
using FootRace.Core;
using Xunit;

public class StormTests
{
    const double Dt = 1 / 60.0;
    static Course Build(ulong seed) => CourseBuilder.Build(seed, 1, 6, SectionText.Parse(File.ReadAllText(Repo.At("core", "Runtime", "Resources", "sections.txt"))));

    [Fact]
    public void StormStartsLateBehindEveryoneAndNeverGoesBack()
    {
        var course = Build(1);
        var storm = new Storm(course);
        Assert.Equal(course.Start.Z - Storm.StartBehind, storm.Front(0), 3);
        Assert.Equal(storm.Front(0), storm.Front(Storm.StartDelay));
        Assert.Equal(storm.Front(0) + 10 * Storm.Speed, storm.Front(Storm.StartDelay + 10), 6);
        for (int t = 0; t < 600; t++) Assert.True(storm.Front(t + 1) >= storm.Front(t));
        Assert.True(storm.Front(10000) < course.Finish.Z - Storm.HeadStart);
    }

    [Fact]
    public void DeeperInHurtsMoreButABrushCanBeOutrun()
    {
        var storm = new Storm(new double[] { 0, 500, 1000 });
        double time = 60, front = storm.Front(time);
        Assert.Equal(0, storm.DamageRate(front + 0.1, time));
        Assert.True(storm.DamageRate(front - 10, time) > storm.DamageRate(front - 1, time));
        Assert.Equal(Storm.MostDamage, storm.DamageRate(front - 200, time));

        // Starts this deep and runs for it, slowing down as it hurts. Returns the health left, 0 if it's too late.
        float Escape(double depth, float speed)
        {
            var health = new Health();
            double z = front - depth, now = time;
            while (!health.IsGone && z < storm.Front(now))
            {
                health.Hurt((float)(storm.DamageRate(z, now) * Dt));
                z += speed * health.SpeedFactor * Dt;
                now += Dt;
            }
            return health.Current;
        }
        Assert.InRange(Escape(3, 8), 50, 95);
        Assert.Equal(0, Escape(25, 8));
        Assert.Equal(0, Escape(0.1, 0)); // can't stand in it
    }

    // The trap: respawning in the storm over and over. Someone who never moves is thrown ahead of it each time.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SomeoneWhoStandsStillIsAlwaysGivenAHeadStart(ulong seed)
    {
        var course = Build(seed);
        var storm = new Storm(course);
        var checkpoints = course.Platforms.Where(p => p.IsCheckpoint).Select(p => (double)p.Top.Z).ToList();
        var health = new Health();
        double z = checkpoints[0], since = 0, shortest = 1000;
        int deaths = 0;
        for (double time = 0; time < 600; time += Dt, since += Dt)
        {
            if (!health.Hurt((float)(storm.DamageRate(z, time) * Dt))) continue;
            shortest = Math.Min(shortest, since);
            double to = storm.RespawnAt(z, time);
            Assert.True(to > z && checkpoints.Contains(to) && to < checkpoints.Max(), "moves on to a checkpoint, but never the finish");
            z = to;
            since = 0;
            deaths++;
            health.Reset();
        }
        Assert.True(shortest > 6, $"only {shortest} s between deaths");
        Assert.InRange(deaths, 2, checkpoints.Count - 2);
        Assert.Equal(0, storm.DamageRate(z, 600)); // the last one is safe for good
    }

    [Fact]
    public void RespawningWellAheadOfTheStormChangesNothing()
    {
        var storm = new Storm(new double[] { 0, 100, 200, 300, 400 });
        Assert.Equal(200, storm.RespawnAt(200, 20));
        double passing = Storm.StartDelay + (Storm.StartBehind + 198) / Storm.Speed;
        Assert.Equal(300, storm.RespawnAt(200, passing));
        Assert.Equal(300, storm.RespawnAt(0, passing));
        Assert.Equal(300, storm.RespawnAt(300, 9999));
    }
}

public class EventsTests
{
    const double Dt = 1 / 60.0;
    static readonly PlacedPlatform[] Field = { Platform(0, 0, 200, 60, 400) };
    static PlacedPlatform Platform(float x, float y, float z, float w, float l, PlatformKind kind = PlatformKind.Solid) =>
        new() { Top = new Vector3(x, y, z), Width = w, Length = l, Kind = kind };
    static EventRunner At(float x, float y, float z, string id = "a") => new() { Id = id, Position = new Vector3(x, y, z) };

    // Stands at these places for three seconds, sets something off, and carries on for some more.
    static List<EventHit> Stand(RaceEvents events, EventKind kind, double seconds, params EventRunner[] runners)
    {
        for (int i = 0; i < 180; i++) events.Tick(Dt, runners, Field);
        events.Trigger(kind);
        return Enumerable.Range(0, (int)(seconds * 60)).SelectMany(_ => events.Tick(Dt, runners, Field).Hits).ToList();
    }

    [Fact]
    public void LightningKillsWhoeverRunsOnRegardlessAndCanBeDodged()
    {
        // Runs forward at 8 m/s. `steer` says what to do 0.35 seconds after a circle appears.
        int Hits(ulong seed, Func<Vector3, Mark, Vector3> steer)
        {
            var events = new RaceEvents(seed, 1, false);
            var pos = new Vector3(0, 0, 10);
            int hits = 0;
            for (int i = 0; i < 360; i++)
            {
                if (i == 180) events.Trigger(EventKind.Lightning);
                var mark = events.Marks.FirstOrDefault(m => events.Warning - m.TimeLeft >= 0.35);
                pos += (mark != null && steer != null ? steer(pos, mark) : new Vector3(0, 0, 8)) * (float)Dt;
                foreach (var h in events.Tick(Dt, new[] { At(pos.X, pos.Y, pos.Z) }, Field).Hits)
                {
                    Assert.Equal(Health.Max, h.Damage);
                    hits++;
                }
            }
            return hits;
        }
        int straight = 0, braking = 0, sideways = 0;
        for (ulong seed = 0; seed < 100; seed++)
        {
            straight += Hits(seed, null);
            braking += Hits(seed, (_, _) => Vector3.Zero);
            sideways += Hits(seed, (p, m) => new Vector3(p.X < m.Position.X ? -5.6f : 5.6f, 0, 5.6f));
        }
        Assert.Equal((100, 0, 0), (straight, braking, sideways));
    }

    [Fact]
    public void NothingHappensAtTheStartOrToSomeoneWhoJustRespawned()
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            var events = new RaceEvents(seed, 6);
            for (int i = 0; i < 60 * 8; i++) { events.Tick(Dt, new[] { At(0, 0, 10) }, Field); Assert.Null(events.Current); }
        }
        var strike = new RaceEvents(1, 1, false);
        Stand(strike, EventKind.Lightning, 0.1, At(0, 0, 10));
        var mark = Assert.Single(strike.Marks);
        // Someone else respawns right under it. Only the first runner is hit.
        var both = new[] { At(0, 0, 10), At(mark.Position.X, 0, mark.Position.Z, "new") };
        var hits = Enumerable.Range(0, 120).SelectMany(_ => strike.Tick(Dt, both, Field).Hits).ToList();
        Assert.Equal("a", Assert.Single(hits).RunnerId);
        // Nobody left on the course, so nothing is aimed anywhere.
        strike.Trigger(EventKind.Meteors);
        for (int i = 0; i < 300; i++) Assert.Empty(strike.Tick(Dt, Array.Empty<EventRunner>(), Field).Marked);
    }

    [Fact]
    public void BystandersAreHitButNotAimedAt()
    {
        var b = new EventRunner { Id = "b", Position = new Vector3(0.5f, 0, 10), Bystander = true };
        Assert.Equal(2, Stand(new RaceEvents(3, 1, false), EventKind.Lightning, 2, At(0, 0, 10), b).Count);
        Assert.Empty(Stand(new RaceEvents(3, 1, false), EventKind.Lightning, 2, b));
    }

    [Fact]
    public void MeteorsHurtAndPushButDontKill()
    {
        int total = 0;
        for (ulong seed = 0; seed < 40; seed++)
        {
            var hits = Stand(new RaceEvents(seed, 1, false), EventKind.Meteors, 5, At(0, 0, 10));
            Assert.All(hits, h => { Assert.Equal(RaceEvents.MeteorDamage, h.Damage); Assert.InRange(h.Knockback.Length(), 4.9f, 9); });
            Assert.True(hits.Sum(h => h.Damage) < Health.Max);
            total += hits.Count;
        }
        Assert.InRange(total, 60, 130); // standing still costs a couple of hits
    }

    [Fact]
    public void CirclesFitThePlatformSoThereIsRoomToDodge()
    {
        // Small platforms with gaps, one well overhead and a wall. Nothing lands on the wall or in thin air.
        var ground = Enumerable.Range(0, 60).Select(i => Platform(i % 2, 0, i * 8, 6, 6, PlatformKind.Crumbling))
            .Append(Platform(0, 9, 100, 40, 200)).Append(Platform(3, 3, 200, 1, 400, PlatformKind.Wall)).ToArray();
        for (ulong seed = 0; seed < 50; seed++)
        {
            var events = new RaceEvents(seed, 6, false);
            for (int i = 0; i < 360; i++)
            {
                if (i == 180) events.Trigger(seed % 2 == 0 ? EventKind.Lightning : EventKind.Meteors);
                foreach (var m in events.Tick(Dt, new[] { At(0, 0, i * 8 / 60f) }, ground).Marked)
                {
                    Assert.Equal(0, m.Position.Y);
                    Assert.Contains(ground, p => p.Width == 6 && Math.Abs(m.Position.X - p.Top.X) <= 3.001 && Math.Abs(m.Position.Z - p.Top.Z) <= 3.001);
                    if (m.Kind == EventKind.Lightning) Assert.Equal(6 * RaceEvents.RadiusShare, m.Radius, 6);
                }
            }
        }
    }

    [Fact]
    public void CrowdsDontGetOverlappingBolts()
    {
        var events = new RaceEvents(5, 6, false);
        var crowd = Enumerable.Range(0, 8).Select(i => At(i * 1.5f, 0, 50, "p" + i)).ToArray();
        for (int i = 0; i < 180; i++) events.Tick(Dt, crowd, Field);
        events.Trigger(EventKind.Lightning);
        for (int i = 0; i < 240; i++)
        {
            events.Tick(Dt, crowd, Field);
            foreach (var a in events.Marks) foreach (var b in events.Marks)
                if (a != b) Assert.True((a.Position - b.Position).Length() >= a.Radius + b.Radius + RaceEvents.Between - 0.001);
        }
    }

    [Fact]
    public void LaterRacesAreBusierAndTheTimetableOnlyDependsOnTheSeed()
    {
        List<string> Timetable(ulong seed, int race, int runners)
        {
            var events = new RaceEvents(seed, race);
            var crowd = Enumerable.Range(0, runners).Select(i => At(i * 6, 0, 50, "p" + i)).ToArray();
            var seen = new List<string>();
            EventKind? was = null;
            for (int i = 0; i < 60 * 180; i++)
            {
                events.Tick(Dt, crowd, Field);
                if (events.Current != null && was == null) seen.Add($"{i} {events.Current} {events.WindDirection}");
                was = events.Current;
            }
            return seen;
        }
        for (ulong seed = 0; seed < 10; seed++)
        {
            Assert.Equal(Timetable(seed, 3, 1), Timetable(seed, 3, 5));
            Assert.InRange(Timetable(seed, 1, 1).Count, 9, 14);
            Assert.True(Timetable(seed, 6, 1).Count >= Timetable(seed, 1, 1).Count + 2);
        }
        Assert.NotEqual(Timetable(1, 3, 1), Timetable(2, 3, 1));
        foreach (EventKind kind in Enum.GetValues(typeof(EventKind))) Assert.Contains(Timetable(1, 1, 1), t => t.Contains(kind.ToString()));
    }

    [Fact]
    public void TimedEventsWarnFirstAndWearOff()
    {
        var events = new RaceEvents(1, 1, false);
        void For(double seconds) { for (int i = 0; i < seconds * 60; i++) events.Tick(Dt, Array.Empty<EventRunner>(), Field); }
        void Calm() => Assert.Equal((1f, 1f, 0.0), (events.GravityFactor, events.Traction, events.WindPush(false, false)));
        foreach (var kind in new[] { EventKind.Gust, EventKind.MoonGravity, EventKind.ButterRain })
        {
            events.Trigger(kind);
            For(1);
            Calm();
            For(1);
            Assert.Equal(kind == EventKind.MoonGravity, events.GravityFactor < 1);
            Assert.Equal(kind == EventKind.ButterRain, events.Traction < 1);
            Assert.Equal(kind == EventKind.Gust, events.WindPush(false, false) != 0);
            Assert.Equal(0, events.WindPush(false, true));
            Assert.True(Math.Abs(events.WindPush(false, false)) >= Math.Abs(events.WindPush(true, false)));
            For(9);
            Assert.Null(events.Current);
            Calm();
        }
    }

    // Moon gravity only makes jumps longer and higher. Butter still leaves room for a run-up on the smallest platform.
    [Fact]
    public void JumpsStillWorkDuringEveryEvent()
    {
        (float far, float high) Jump(float gravity, float traction, float runUp)
        {
            var motor = new RunnerMotor(CharacterStats.From(Array.Empty<UpgradeDef>())) { GravityFactor = gravity, Traction = traction };
            var pos = Vector3.Zero;
            var input = new RunnerInput { Move = Vector2.UnitY, Grounded = true, JumpHeld = true };
            while (pos.Z < runUp) pos += motor.Step(input, 1 / 60f);
            float from = pos.Z, high = 0;
            input.JumpPressed = true;
            do { pos += motor.Step(input, 1 / 60f); input.Grounded = input.JumpPressed = false; high = Math.Max(high, pos.Y); } while (pos.Y > 0);
            return (pos.Z - from, high);
        }
        var normal = Jump(1, 1, 5);
        var moon = Jump(RaceEvents.MoonGravity, 1, 5);
        Assert.True(moon.far > normal.far * 1.8f && moon.high > normal.high * 1.8f);
        Assert.InRange(Jump(1, RaceEvents.ButterTraction, 2.5f).far, normal.far * 0.95f, normal.far * 1.02f);
        // Leaning into a gust to go straight leaves enough speed for any gap the finish check allows.
        Assert.True(Math.Sqrt(64 - RaceEvents.GustAir * RaceEvents.GustAir) / 8 > SectionValidator.SafetyMargin);
    }

    // editor/rules-storm.js is checked against the same file by editor/test.mjs.
    [Fact]
    public void EventsMatchTheRecording()
    {
        var path = Repo.At("editor", "events-recording.txt");
        var lines = Record();
        if (Environment.GetEnvironmentVariable("UPDATE_RECORDING") == "1") File.WriteAllLines(path, lines);
        Assert.Equal(File.ReadAllLines(path), lines);
    }

    // Three runners wander over a few platforms for two minutes of race 5, and respawn now and then. Each line is where they
    // are (64ths, so the text is exact), what's happening, the storm, new circles, then who was hit.
    static List<string> Record()
    {
        var events = new RaceEvents(2033, 5);
        var storm = new Storm(new double[] { 0, 40, 90, 130, 200 }, 5);
        var rng = new Rng(9);
        var ground = new[] { Platform(0, 0, 0, 40, 30), Platform(4, 2, 30, 8, 8, PlatformKind.Crumbling), Platform(-6, 5, 0, 10, 12), Platform(0, -3, 60, 30, 34), Platform(0, 9, 20, 1, 20, PlatformKind.Wall) };
        var lines = new List<string>();
        var pos = new[] { new Vector3(0, 0, -4), new Vector3(8, 0, -10), new Vector3(-8, 5, 2) };
        var move = new Vector3[3];
        string Num(double v) => (Math.Round(v, 3) + 0.0).ToString("0.###", CultureInfo.InvariantCulture);
        string List(IEnumerable<string> items) => string.Join(",", items) is { Length: > 0 } text ? text : "-";
        for (int i = 0; i < 60 * 120; i++)
        {
            var words = new List<string>();
            for (int k = 0; k < 3; k++)
            {
                if (i % 128 == 0) move[k] = new Vector3(rng.NextInt(17) - 8, 0, rng.NextInt(17) - 8) / 64;
                pos[k] += move[k];
                if (Math.Abs(pos[k].X) > 18 || pos[k].Z < -14 || pos[k].Z > 70) pos[k] = new Vector3(k * 4, 0, 0);
                words.Add(FormattableString.Invariant($"{pos[k].X} {pos[k].Y} {pos[k].Z}"));
            }
            var third = new EventRunner { Id = "c", Position = pos[2], Bystander = i > 5000 };
            var tick = events.Tick(Dt, new[] { At(pos[0].X, pos[0].Y, pos[0].Z), At(pos[1].X, pos[1].Y, pos[1].Z, "b"), third }, ground);
            double time = i / 60.0;
            words.Add(events.Current?.ToString() ?? "-");
            words.Add($"{Num(events.GravityFactor)}:{Num(events.Traction)}:{Num(events.WindPush(false, false))}");
            words.Add(i % 10 > 0 ? "-" : $"{Num(storm.Front(time))}:{Num(storm.DamageRate(pos[0].Z, time))}:{Num(storm.RespawnAt(40, time))}");
            words.Add(List(tick.Marked.Select(m => $"{Num(m.Position.X)}:{Num(m.Position.Y)}:{Num(m.Position.Z)}:{Num(m.Radius)}")));
            words.Add(List(tick.Hits.Select(h => $"{h.RunnerId}:{h.Damage}:{Num(h.Knockback.X)}:{Num(h.Knockback.Z)}")));
            lines.Add(string.Join(" ", words));
        }
        return lines;
    }
}
