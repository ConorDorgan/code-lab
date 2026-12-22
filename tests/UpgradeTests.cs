using System.Numerics;
using FootRace.Core;
using Xunit;

public class MatchScoringTests
{
    static Match Racing(params string[] ids)
    {
        var m = new Match(ids, 1, Repo.Sections);
        m.StartRace();
        return m;
    }

    [Fact]
    public void TheRaceEndsHalfAMinuteAfterTheFirstFinisher()
    {
        var m = Racing("a", "b", "c", "d");
        Assert.False(m.IsRaceOver(500));
        m.Finish("a", 100);
        m.Finish("b", 120);
        m.Finish("b", 125); // only the first counts
        m.Finish("c", 131); // too late
        Assert.Equal(130, m.RaceEndsAt);
        Assert.False(m.IsRaceOver(129.9));
        Assert.True(m.IsRaceOver(130));
        m.EndRace(id => id == "d" ? 900 : 800);
        Assert.Equal(new[] { 1, 2, 4, 3 }, m.Players.Select(p => p.LastPlace));
        Assert.Equal(new[] { 10, 8, 0, 0 }, m.Players.Select(p => p.LastPoints));
    }

    [Fact]
    public void TheRaceEndsAtOnceWhenEveryoneIsDone()
    {
        var m = Racing("a", "b");
        m.Finish("a", 100);
        m.Finish("b", 104);
        Assert.True(m.IsRaceOver(104));
        m.EndRace(_ => 0);
        Assert.Equal(1, m.Player("a").Wins);
        m.PickForStragglers();
        m.StartRace();
        Assert.Null(m.RaceEndsAt); // the next race starts afresh
        m.Finish("a", 90);
        m.RemovePlayer("b");
        Assert.True(m.IsRaceOver(90)); // nobody waits for someone who left
    }

    [Fact]
    public void TheStormsSecondsCountForPlacesButNotForTheTimeLeft()
    {
        var m = Racing("a", "b", "c");
        m.Finish("a", 100, 10);
        m.Finish("b", 105);
        Assert.Equal(130, m.RaceEndsAt);
        m.Finish("c", 129, 5);
        m.EndRace(_ => 0);
        Assert.Equal(new[] { 2, 1, 3 }, m.Players.Select(p => p.LastPlace));
        Assert.Equal(1, m.Player("b").Wins);
        Assert.Equal(6, m.Player("c").LastPoints); // over the line in time, so it's a finish
    }

    [Fact]
    public void TheTableSaysWhoMovedUpAndTheFinalCountsDouble()
    {
        var m = new Match(new[] { "a", "b", "c" }, 1, Repo.Sections, 2);
        m.StartRace();
        foreach (var id in new[] { "a", "b", "c" }) m.Finish(id, 60);
        m.EndRace(_ => 0);
        Assert.All(m.Players, p => Assert.Equal(0, p.LastMove));
        m.PickForStragglers();
        m.StartRace();
        m.Finish("c", 50);
        m.Finish("b", 60);
        m.EndRace(_ => 0);
        Assert.Equal(MatchPhase.Finished, m.Phase);
        Assert.Equal(new[] { "c", "b", "a" }, m.Standings().Select(p => p.Id)); // 6+20, 8+16, 10+0
        Assert.Equal(new[] { -2, 0, 2 }, m.Players.Select(p => p.LastMove));
        Assert.Equal(0, m.Player("a").LastPoints);
    }

    [Fact]
    public void RivalsPreferRareUpgradesButNotAlways()
    {
        var rng = new Rng(5);
        var offer = new[] { "quick_feet", "racing_shoes", "umbrella" }.Select(id => UpgradeCatalog.All.Single(u => u.Id == id)).ToList();
        var picks = Enumerable.Range(0, 3000).Select(_ => UpgradeDraft.Choose(rng, offer)).ToList();
        Assert.InRange(picks.Count(p => p == 2) / 3000.0, 0.52, 0.62);
        Assert.InRange(picks.Count(p => p == 0) / 3000.0, 0.11, 0.18);
    }
}

public class HealthUpgradeTests
{
    static CharacterStats With(params string[] ids) => CharacterStats.From(ids.Select(id => UpgradeCatalog.All.Single(u => u.Id == id)));

    [Fact]
    public void MoreHealthAndASmallerSlowdown()
    {
        var h = new Health(With("second_breakfast", "second_breakfast", "stiff_upper_lip"));
        Assert.Equal(150, h.Current);
        Assert.False(h.Hurt(120));
        Assert.Equal(1 - 0.35f * 0.5f * 0.8f, h.SpeedFactor, 4);
        Assert.True(PickupRules.Heal(h));
        Assert.Equal(90, h.Current);
        h.Heal(500);
        Assert.Equal(150, h.Current);
    }

    [Fact]
    public void FastHealerStartsSoonerAndHealsFaster()
    {
        Health After(double seconds, params string[] ids)
        {
            var h = new Health(With(ids));
            h.Hurt(90);
            for (int i = 0; i < seconds * 60; i++) h.Tick(1 / 60f);
            return h;
        }
        Assert.Equal(10, After(5.9).Current, 1);
        Assert.Equal(10, After(2.9, "fast_healer").Current, 1);
        Assert.Equal(40, After(6, "fast_healer").Current, 0);
    }

    [Fact]
    public void IronPantsAndLuckyClover()
    {
        Assert.Equal(DogPack.BiteDamage * 0.4f, DogPack.BiteDamage * With("iron_pants").BiteDamage, 3);
        var rng = new Rng(3);
        int Free(params string[] ids) => Enumerable.Range(0, 1000).Count(_ => With(ids).UseIsFree(rng));
        Assert.Equal(0, Free());
        Assert.InRange(Free("lucky_clover"), 280, 380);
        Assert.InRange(Free("lucky_clover", "lucky_clover"), 600, 720);
    }
}

public class AbilityTests
{
    const float Dt = 1f / 60;
    static CharacterStats With(params string[] ids) => CharacterStats.From(ids.Select(id => UpgradeCatalog.All.Single(u => u.Id == id)));

    /// <summary>Walks off a drop and returns (seconds in the air, metres gone, whether it bounced) at the first landing.</summary>
    static (float time, float along, bool bounced) Drop(CharacterStats stats, float height, bool hold, bool dive = false)
    {
        var m = new RunnerMotor(stats);
        var pos = new Vector3(0, height, 0);
        for (int i = 0; i < 1200; i++)
        {
            bool down = pos.Y <= 0;
            pos += m.Step(new RunnerInput { Move = Vector2.UnitY, JumpHeld = hold, DivePressed = dive && i == 5, Grounded = down }, Dt);
            if (down) return (i * Dt, pos.Z, m.TakeBounce());
            pos.Y = Math.Max(0, pos.Y);
        }
        throw new Exception("Never landed");
    }

    [Fact]
    public void TheUmbrellaSlowsAFallOnlyWhileJumpIsHeld()
    {
        var plain = Drop(With(), 10, true);
        var glide = Drop(With("umbrella"), 10, true);
        Assert.InRange(glide.time, 3.2, 3.5); // 10 metres at 3 a second
        Assert.InRange(plain.time, 0.85, 0.95);
        Assert.Equal(plain.time, Drop(With("umbrella"), 10, false).time);
        Assert.True(glide.along > plain.along * 3);
    }

    [Fact]
    public void LongFallsBounceButOrdinaryJumpsAndDivesDoNot()
    {
        Assert.True(Drop(With("trampoline_butt"), 5, false).bounced);
        Assert.False(Drop(With(), 5, false).bounced);
        Assert.False(Drop(With("trampoline_butt"), 1.8f, false).bounced);
        Assert.False(Drop(With("trampoline_butt"), 5, false, dive: true).bounced);
        Assert.True(SpringRules.BounceSpeed(30) * SpringRules.BounceShare <= SpringRules.MinFallSpeed); // two bounces at most
    }

    static ShoveBody Body(string id, float x, float y, float z, params string[] upgrades) =>
        new() { PlayerId = id, Position = new Vector3(x, y, z), Stats = With(upgrades) };

    [Fact]
    public void ABounceThrowsEveryoneNearby()
    {
        var shielded = Body("shielded", 0, 0, -1);
        shielded.Effects.Shield();
        var others = new[] { Body("near", 3, 0, 0), Body("heavy", 0, 0, 2, "heavy_boots"), Body("far", 5, 0, 0), Body("above", 1, 3, 0), shielded };
        var hits = SpringRules.Launch(Body("me", 0, 0, 0), others, 10);
        Assert.Equal(new[] { "near", "heavy" }, hits.Select(h => h.TargetId));
        Assert.Equal(new Vector3(5, 11, 0), hits[0].Knockback);
        Assert.Equal(7.7f, hits[1].Knockback.Y, 3);
        Assert.Empty(SpringRules.Launch(Body("me", 0, 0, 0), others.Take(2), 11)); // they can't be thrown again yet
    }

    static PlacedPlatform Top(float x, float y, float z, float size = 6) => new() { Top = new Vector3(x, y, z), Width = size, Length = size };

    [Fact]
    public void TheHookTakesTheFurthestEdgeInReachThatIsStraightAhead()
    {
        (int, Vector3)? Find(params PlacedPlatform[] all) => GrappleRules.FindLedge(Vector3.Zero, Vector3.UnitZ, all, (a, b) => true);
        var (i, point) = Find(Top(0, 0, 0), Top(0, 1, 12), Top(0, 2, 22), Top(0, 0, 40))!.Value;
        Assert.Equal(2, i);
        Assert.Equal(new Vector3(0, 2.1f, 18.4f), point);
        Assert.Equal(1, Find(Top(0, 0, 0), Top(5, 0, 18))!.Value.Item1); // a little to the side
        Assert.Null(Find(Top(0, 0, 0), Top(12, 0, 12)));                 // too far to the side
        Assert.Null(Find(Top(0, 0, 5)));                                  // too close
        Assert.Null(Find(Top(0, 10, 12)));                                // too high
        Assert.Null(GrappleRules.FindLedge(Vector3.Zero, Vector3.UnitZ, new[] { Top(0, 0, 12) }, (a, b) => false));
    }

    [Fact]
    public void TheHookPullsYouOntoTheLedge()
    {
        var m = new RunnerMotor(With("grappling_hook"));
        var ledge = new Vector3(0, 5.1f, 15);
        var pos = new Vector3(0, 0, 0);
        m.StartGrapple();
        int ticks = 0;
        while (m.State == RunnerState.Grappling)
        {
            pos += m.Step(new RunnerInput { ToLedge = ledge - pos }, Dt);
            Assert.True(++ticks < 60);
        }
        Assert.InRange(ticks * Dt, 0.6, 0.75);
        Assert.Equal(ledge, pos);
        Assert.InRange(m.Velocity.Z, 7.9, 8.1);
        for (int i = 0; i < 10; i++) pos += m.Step(new RunnerInput { Move = Vector2.UnitY }, Dt);
        Assert.True(pos.Y > 5 && pos.Z > 15 + GrappleRules.Short);
    }

    [Fact]
    public void AShoveOrAJumpLetsGoOfTheRope()
    {
        var m = new RunnerMotor(With("grappling_hook"));
        m.StartGrapple();
        m.Step(new RunnerInput { ToLedge = new Vector3(0, 0, 15), JumpPressed = true }, Dt);
        Assert.Equal(RunnerState.Normal, m.State);
        m.StartGrapple();
        m.Knockback(new Vector3(0, 5, -11));
        Assert.Equal(RunnerState.Normal, m.State);
    }
}

/// <summary>editor/rules-match.js and the abilities in editor/rules.js are copies. Both are checked against the same recordings.</summary>
public class MatchParityTests
{
    static void Check(string file, List<string> lines)
    {
        var path = Repo.At("editor", file);
        if (Environment.GetEnvironmentVariable("UPDATE_RECORDING") == "1") File.WriteAllLines(path, lines);
        Assert.Equal(File.ReadAllLines(path), lines);
    }

    [Fact]
    public void MatchesMatchTheRecording()
    {
        var lines = new List<string>();
        foreach (var u in UpgradeCatalog.All)
            lines.Add($"upgrade {u.Id}|{u.Name}|{u.Description}|{u.Rarity}|{u.MaxStacks}|{u.Ability}|"
                + string.Join(",", u.Effects.Select(e => FormattableString.Invariant($"{e.Key}:{e.Value}"))));
        var rng = new Rng(11);
        for (int i = 0; i < 40; i++)
        {
            var owned = Enumerable.Range(0, 1 + rng.NextInt(8)).Select(_ => UpgradeCatalog.All[rng.NextInt(UpgradeCatalog.All.Count)]).ToList();
            var s = CharacterStats.From(owned);
            lines.Add($"stats {string.Join(",", owned.Select(u => u.Id))}|" + string.Join(" ", new[] { s.MoveSpeed, s.JumpHeight, s.AirAcceleration, s.AirJumps, s.ShoveForce,
                s.ShoveRange, s.ShoveCooldown, s.ShoveResist, s.RespawnTime, s.ItemSlots, s.MaxHealth, s.HealRate, s.HurtSlowdown, s.BiteDamage, s.FreeUse }
                .Select(v => FormattableString.Invariant($"{v:0.0000}"))) + $"|{s.Abilities}");
        }
        // Made-up sections, so changing the real maps doesn't change this.
        var library = Enumerable.Range(0, 9).Select(i => new SectionDef { Id = $"s{i}", Difficulty = i % 3 + 1, Exit = new Vector3(0, 0, 20) }).ToList();
        for (ulong seed = 1; seed <= 12; seed++) Play(lines, seed, library);
        Check("match-recording.txt", lines);
    }

    static void Play(List<string> lines, ulong seed, List<SectionDef> library)
    {
        var luck = new Rng(seed + 1000);
        var ids = "abcdefgh".Take(1 + (int)(seed % 8)).Select(c => c.ToString()).ToList();
        var m = new Match(ids, seed, library);
        lines.Add($"match {seed} {string.Join("", ids)}");
        while (m.Phase != MatchPhase.Finished)
        {
            lines.Add("race " + string.Join(" ", m.StartRace().Sections.Select(s => s.Id)));
            var times = ids.ToDictionary(id => id, _ => luck.NextInt(5) == 0 ? 0 : 60 + luck.NextInt(45));
            var far = ids.ToDictionary(id => id, _ => luck.NextInt(900));
            foreach (var id in ids.Where(id => times[id] > 0).OrderBy(id => times[id])) m.Finish(id, times[id], luck.NextInt(4) == 0 ? 5 : 0);
            m.EndRace(id => far[id]);
            lines.Add("scores " + string.Join(" ", m.Players.Select(p => $"{p.Id}:{p.LastPlace}:{p.LastPoints}:{p.Points}:{p.LastMove}:{p.Wins}")));
            lines.Add("table " + string.Join("", m.Standings().Select(p => p.Id)));
            if (m.Phase != MatchPhase.Drafting) continue;
            foreach (var p in m.Players) lines.Add($"offer {p.Id} {string.Join(" ", p.Offer.Select(u => u.Id))}");
            foreach (var id in ids)
            {
                int how = luck.NextInt(3);
                if (how == 0) m.PickForRival(id);
                else if (how == 1) m.Pick(id, luck.NextInt(m.Player(id).Offer.Count));
            }
            if (m.Phase == MatchPhase.Drafting) m.PickForStragglers();
            lines.Add("owned " + string.Join(" ", m.Players.Select(p => $"{p.Id}:{string.Join(",", p.Upgrades.Select(u => u.Id))}")));
        }
    }

    [Fact]
    public void AbilitiesMatchTheRecording()
    {
        var rng = new Rng(77);
        var m = new RunnerMotor(With("umbrella", "trampoline_butt", "grappling_hook", "racing_shoes"));
        var pos = Vector3.Zero;
        var ledge = Vector3.Zero;
        var move = Vector2.Zero;
        bool held = false;
        string B(bool b) => b ? "1" : "0";
        var lines = new List<string>();
        for (int i = 0; i < 3000; i++)
        {
            if (i == 1500) m.Stats = With("trampoline_butt", "spring_socks"); // nothing to slow the falls
            if (i % 30 == 0) move = new Vector2(rng.NextInt(3) - 1, rng.NextInt(4) == 0 ? -1 : 1);
            bool jump = rng.NextInt(30) == 0, dive = rng.NextInt(120) == 0 && i < 1500, thrown = rng.NextInt(110) == 0, hook = rng.NextInt(200) == 0 && i < 1500;
            held = jump || (held && rng.NextInt(14) != 0);
            if (thrown) m.Knockback(new Vector3(4, 19, -3));
            if (hook) { ledge = pos + new Vector3(4, 6, 12); m.StartGrapple(); }
            pos += m.Step(new RunnerInput { Move = move, JumpPressed = jump, JumpHeld = held, DivePressed = dive, Grounded = pos.Y <= 0, ToLedge = ledge - pos }, 1f / 60);
            pos.Y = Math.Max(0, pos.Y);
            lines.Add(FormattableString.Invariant(
                $"{move.X} {move.Y} {B(jump)} {B(held)} {B(dive)} {B(thrown)} {B(hook)} {pos.X:0.000} {pos.Y:0.000} {pos.Z:0.000} {m.State} {B(m.IsGliding)} {B(m.TakeBounce())}"));
        }
        for (int i = 0; i < 200; i++)
        {
            int N(int from, int steps) => from + rng.NextInt(steps + 1);
            var tops = Enumerable.Range(0, 6).Select(_ => new PlacedPlatform { Top = new Vector3(N(-14, 28), N(-8, 20), N(-6, 34)), Width = N(2, 8), Length = N(2, 8), Kind = rng.NextInt(6) == 0 ? PlatformKind.Wall : PlatformKind.Solid }).ToList();
            var look = new Vector3(N(-2, 4), 0, 3);
            // Some of them are in the way, or would be.
            var found = GrappleRules.FindLedge(Vector3.Zero, look, tops, (a, b) => (int)Math.Floor(b.X + 100) % 4 != 0);
            lines.Add($"hook {look.X} {string.Join(" ", tops.Select(p => $"{p.Top.X},{p.Top.Y},{p.Top.Z},{p.Width},{p.Length},{(p.Kind == PlatformKind.Wall ? 1 : 0)}"))} = "
                + (found is { } f ? FormattableString.Invariant($"{f.Platform} {f.Point.X:0.000} {f.Point.Y:0.000} {f.Point.Z:0.000}") : "none"));
        }
        Check("abilities-recording.txt", lines);
    }

    static CharacterStats With(params string[] ids) => CharacterStats.From(ids.Select(id => UpgradeCatalog.All.Single(u => u.Id == id)));
}
