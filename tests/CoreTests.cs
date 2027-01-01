using System.Numerics;
using FootRace.Core;
using Xunit;

public class DraftTests
{
    [Fact]
    public void LastPlaceSeesFarMoreRareUpgradesThanFirst()
    {
        double Share(int place)
        {
            var rng = new Rng(1);
            var all = Enumerable.Range(0, 5000)
                .SelectMany(_ => UpgradeDraft.Roll(rng, place, 8, Array.Empty<UpgradeDef>())).ToList();
            return all.Count(u => u.Rarity >= Rarity.Rare) / (double)all.Count;
        }
        double first = Share(1), middle = Share(4), last = Share(8);
        Assert.InRange(first, 0.03, 0.08);
        Assert.InRange(last, 0.38, 0.50);
        Assert.InRange(middle, first, last);
    }

    [Fact]
    public void FirstPlaceNeverSeesLegendaries()
    {
        var rng = new Rng(2);
        for (int i = 0; i < 5000; i++)
            Assert.DoesNotContain(UpgradeDraft.Roll(rng, 1, 4, Array.Empty<UpgradeDef>()), u => u.Rarity == Rarity.Legendary);
    }

    [Fact]
    public void OffersAreThreeDifferentUpgradesAndRespectMaxStacks()
    {
        var rng = new Rng(3);
        var maxed = UpgradeCatalog.All.Where(u => u.Rarity >= Rarity.Rare)
            .SelectMany(u => Enumerable.Repeat(u, u.MaxStacks)).ToList();
        for (int i = 0; i < 2000; i++)
        {
            var offer = UpgradeDraft.Roll(rng, 8, 8, maxed);
            Assert.Equal(3, offer.Select(u => u.Id).Distinct().Count());
            Assert.All(offer, u => Assert.True(u.Rarity < Rarity.Rare));
        }
    }

    [Fact]
    public void CatalogIdsAreUniqueAndMaxedStatsStaySane()
    {
        Assert.Equal(UpgradeCatalog.All.Count, UpgradeCatalog.All.Select(u => u.Id).Distinct().Count());
        var s = CharacterStats.From(UpgradeCatalog.All.SelectMany(u => Enumerable.Repeat(u, u.MaxStacks)));
        Assert.True(s.ShoveCooldown > 0.5f);
        Assert.True(s.RespawnTime > 0.5f);
        Assert.InRange(s.ShoveResist, 0f, 0.8f);
    }
}

public static class Repo
{
    public static string Root
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (!Directory.Exists(Path.Combine(dir.FullName, "art", "models"))) dir = dir.Parent!;
            return dir.FullName;
        }
    }
    public static string At(params string[] parts) => Path.Combine(new[] { Root }.Concat(parts).ToArray());
    public static readonly List<SectionDef> Sections = SectionText.Parse(File.ReadAllText(At("core", "Runtime", "Resources", "sections.txt")));
}

public class CourseTests
{
    public static IEnumerable<object[]> Ids => Repo.Sections.Select(s => new object[] { s.Id });

    [Theory, MemberData(nameof(Ids))]
    public void EverySectionIsFinishableWithNoUpgrades(string id) =>
        Assert.True(SectionValidator.IsFinishable(Repo.Sections.Single(s => s.Id == id)));

    static SectionDef Section(float exitX, float exitY, float exitZ, params Piece[] pieces) =>
        new() { Id = "t", Pieces = pieces.ToList(), Exit = new Vector3(exitX, exitY, exitZ) };

    [Fact]
    public void ValidatorCatchesImpossibleJumps()
    {
        Assert.True(SectionValidator.IsFinishable(Section(0, 0, 5)));
        Assert.False(SectionValidator.IsFinishable(Section(0, 0, 5.5f)));
        Assert.True(SectionValidator.IsFinishable(Section(0, 1.5f, 1)));
        Assert.False(SectionValidator.IsFinishable(Section(0, 1.6f, 1)));
        Assert.False(SectionValidator.IsFinishable(Section(30, 0, 1)));
    }

    [Fact]
    public void ABonusPlatformOutOfReachDoesNotFailTheSection()
    {
        var s = Section(0, 0, 4, new Piece { Top = new Vector3(0, 9, 2), Width = 3, Length = 3 });
        Assert.True(SectionValidator.IsFinishable(s));
        Assert.DoesNotContain(0, SectionValidator.Reachable(s));
    }

    static Piece Wall(float x, float z, float length) =>
        new() { Kind = PlatformKind.Wall, Top = new Vector3(x, 7, z), Width = 1, Length = length, Height = 10 };

    [Fact]
    public void WallRunsCarryYouAcrossGapsTooLongToJump()
    {
        Assert.False(SectionValidator.IsFinishable(Section(0, 0, 16)));
        Assert.True(SectionValidator.IsFinishable(Section(0, 0, 16, Wall(3, 8, 14))));
        // One run isn't enough for this, but swapping sides is. Two walls facing the same way aren't.
        Assert.False(SectionValidator.IsFinishable(Section(0, 0, 36, Wall(3, 18, 34))));
        Assert.True(SectionValidator.IsFinishable(Section(0, 0, 36, Wall(3, 9, 16), Wall(-1.5f, 26, 16))));
        Assert.False(SectionValidator.IsFinishable(Section(0, 0, 36, Wall(3, 9, 16), Wall(3, 26, 16))));
    }

    [Fact]
    public void AWallJumpNeedsRoomToLand()
    {
        // The left face of a wall whose jump would throw you past a narrow landing.
        var narrow = new Piece { Top = new Vector3(2, 0, 20), Width = 3, Length = 4 };
        Assert.DoesNotContain(1, SectionValidator.Reachable(Section(0, 40, 200, Wall(4, 8, 14), narrow)));
        narrow.Width = 12;
        Assert.Contains(1, SectionValidator.Reachable(Section(0, 40, 200, Wall(4, 8, 14), narrow)));
    }

    [Fact]
    public void WallsTooHighOrLowDoNotHelp()
    {
        var w = Wall(3, 8, 14);
        w.Top.Y = 15;
        Assert.False(SectionValidator.IsFinishable(Section(0, 0, 16, w)));
    }

    // Each is a race of its own: most of a minute at 8 m/s for someone who never falls, which nobody is. The final ones are about twice that.
    [Fact]
    public void RacesAreLongEnough() =>
        Assert.All(Repo.Sections, s => Assert.InRange(CourseBuilder.Build(1, 1, 1, new[] { s }).Finish.Z, 340, 1000));

    [Fact]
    public void MapFileMistakesNameTheLine()
    {
        var e = Assert.Throws<FormatException>(() => SectionText.Parse("section a 1 A\npiece solid 0 0"));
        Assert.StartsWith("Line 2", e.Message);
        Assert.Throws<FormatException>(() => SectionText.Parse("piece solid 0 0 0 3 3"));
        Assert.Throws<FormatException>(() => SectionText.Parse("section a 1 A\nsection a 1 A"));
    }

    [Fact]
    public void EveryUpgradeAndItemHasAnIcon()
    {
        var wanted = UpgradeCatalog.All.Select(u => $"upgrades/{u.Id}.png").Concat(ItemCatalog.All.Select(i => $"items/{i.Id}.png"));
        var missing = wanted.Where(f => !File.Exists(Repo.At("art", "icons", f))).ToList();
        Assert.Empty(missing);
    }

    // If this fails after changing maps, run: python art/scripts/props.py platforms
    [Fact]
    public void EveryPlatformAndDecorHasAModel()
    {
        string Model(Piece p, bool cave) => "platforms/" + (p.Traps.FirstOrDefault(t => t.IsPlatform)?.Kind.ToString().ToLowerInvariant() ?? p.Kind switch
            {
                PlatformKind.Crumbling => "crumbling",
                PlatformKind.Sliding => "sliding",
                PlatformKind.Wall => "wall",
                PlatformKind.Dogs => cave ? "den" : "dogs",
                _ => cave ? "rock" : "grass"
            }) + $"_{p.Width}x{p.Length}" + (p.Kind == PlatformKind.Wall ? $"x{p.Height}.fbx" : ".fbx");
        var platforms = Repo.Sections.SelectMany(s => s.Pieces.Append(CourseBuilder.CheckpointAt(Vector3.Zero)).Select(p => Model(p, s.Cave)));
        var decor = Repo.Sections.SelectMany(s => s.Decor).Select(d => $"scenery/{d.Model}.fbx");
        var spikes = Repo.Sections.SelectMany(s => s.Pieces).SelectMany(p => p.Traps).Where(t => t.Kind == TrapKind.Spikes).SelectMany(t => new[] { $"hazards/spikes_{t.A}x{t.B}.fbx", $"hazards/spike_plate_{t.A}x{t.B}.fbx" });
        var missing = platforms.Concat(decor).Concat(spikes).Distinct().Where(f => !File.Exists(Repo.At("art", "models", f))).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void SameSeedGivesSameCourse()
    {
        var a = CourseBuilder.Build(42, 3, 6, Repo.Sections);
        var b = CourseBuilder.Build(42, 3, 6, Repo.Sections);
        Assert.Equal(a.Platforms, b.Platforms);
        Assert.Equal(CourseBuilder.SectionsPerCourse, a.Sections.Distinct().Count());
    }

    [Fact]
    public void SectionsJoinEndToEnd()
    {
        var c = CourseBuilder.Build(5, 6, 6, Repo.Sections);
        var expected = c.Sections.Aggregate(Vector3.Zero, (sum, s) => sum + s.Exit + new Vector3(0, 0, CourseBuilder.CheckpointLength));
        var end = c.Finish + new Vector3(0, 0, CourseBuilder.CheckpointLength / 2);
        Assert.True((expected - end).Length() < 0.01f);
    }

    [Fact]
    public void LaterRacesAreHarder()
    {
        double Avg(int race) => Enumerable.Range(0, 500)
            .Average(s => CourseBuilder.Build((ulong)s, race, 6, Repo.Sections).Sections.Average(x => x.Difficulty));
        Assert.True(Avg(6) > Avg(1) + 0.4);
    }
}

/// <summary>
/// RunnerMotor is checked against a recording, so nothing changes by accident. After changing movement on purpose,
/// record it again with UPDATE_RECORDING=1 dotnet test tests.
/// </summary>
public class RecordedMotorTests
{
    [Fact]
    public void MovementMatchesTheRecording()
    {
        var path = Repo.At("tests", "recordings", "motor-recording.txt");
        var lines = Record();
        if (Environment.GetEnvironmentVariable("UPDATE_RECORDING") == "1") File.WriteAllLines(path, lines);
        Assert.Equal(File.ReadAllLines(path), lines);
    }

    // Random maps with the pieces each can reach, so the editor's check can be compared with this one.
    [Fact]
    public void FinishCheckMatchesTheRecording()
    {
        var path = Repo.At("tests", "recordings", "reach-recording.txt");
        var rng = new Rng(7);
        float At(int from, int steps) => from + rng.NextInt(steps * 2 + 1) * 0.5f;
        var lines = new List<string>();
        for (int i = 0; i < 300; i++)
        {
            var text = new List<string> { $"section m{i} 1 M" };
            for (int k = 0; k < 8; k++)
            {
                float x = At(-9, 18), y = At(-3, 6), z = k * 6 + At(0, 6);
                bool sideways = rng.NextInt(4) == 0;
                text.Add(rng.NextInt(2) == 0
                    ? FormattableString.Invariant($"piece solid {x} {y} {z} {2 + rng.NextInt(6)} {2 + rng.NextInt(6)}")
                    : FormattableString.Invariant($"wall {x} {y + 6} {z} {(sideways ? 12 : 1)} {(sideways ? 1 : 6 + rng.NextInt(12))} {6 + rng.NextInt(5)}"));
            }
            text.Add(FormattableString.Invariant($"exit {At(-4, 8)} {At(-2, 4)} {At(30, 20)}"));
            var reached = SectionValidator.Reachable(SectionText.Parse(string.Join("\n", text)).Single());
            lines.AddRange(text);
            lines.Add("# reach " + string.Join(" ", reached.OrderBy(r => r)));
        }
        if (Environment.GetEnvironmentVariable("UPDATE_RECORDING") == "1") File.WriteAllLines(path, lines);
        Assert.Equal(File.ReadAllLines(path), lines);
    }

    // Each line: inputs, then position and state after the tick.
    static List<string> Record()
    {
        var rng = new Rng(2024);
        var m = new RunnerMotor(CharacterStats.From(UpgradeCatalog.All.Where(u => u.Id is "double_jump" or "quick_feet")));
        var pos = Vector3.Zero;
        var move = Vector2.Zero;
        bool held = false;
        int wall = 0;
        var lines = new List<string>();
        for (int i = 0; i < 2500; i++)
        {
            if (i % 20 == 0) move = new Vector2(rng.NextInt(3) - 1, rng.NextInt(4) == 0 ? -1 : 1);
            bool jump = rng.NextInt(25) == 0, dive = rng.NextInt(70) == 0;
            held = jump || (held && rng.NextInt(15) != 0);
            bool ledge = pos.Y > 0.2f && rng.NextInt(60) == 0, knock = rng.NextInt(200) == 0;
            if (i % 25 == 0) wall = rng.NextInt(3) - 1; // which way the wall faces, 0 for no wall
            bool grounded = pos.Y <= 0;
            if (knock) m.Knockback(new Vector3(6, 5, -4));
            pos += m.Step(new RunnerInput
            {
                Move = move, JumpPressed = jump, JumpHeld = held, DivePressed = dive, Grounded = grounded,
                LedgeInReach = ledge, LedgeHeight = 1, LedgeDirection = Vector2.UnitY,
                WallInReach = wall != 0, WallNormal = new Vector2(wall, 0)
            }, 1f / 60);
            pos.Y = Math.Max(0, pos.Y);
            string B(bool b) => b ? "1" : "0";
            lines.Add(FormattableString.Invariant(
                $"{move.X} {move.Y} {B(jump)} {B(held)} {B(dive)} {B(ledge)} {B(knock)} {wall} {pos.X:0.000} {pos.Y:0.000} {pos.Z:0.000} {m.State}"));
        }
        return lines;
    }
}

public class MovementTests
{
    const float Dt = 1f / 60;
    static CharacterStats Base => CharacterStats.From(Array.Empty<UpgradeDef>());

    // Runs until full speed, jumps, and returns (distance, peak height) on landing level.
    static (float distance, float peak) RunningJump(CharacterStats stats, bool hold, bool airJump = false)
    {
        var m = new RunnerMotor(stats);
        for (int i = 0; i < 60; i++) m.Step(new RunnerInput { Move = Vector2.UnitY, Grounded = true }, Dt);
        var pos = m.Step(new RunnerInput { Move = Vector2.UnitY, Grounded = true, JumpPressed = true, JumpHeld = true }, Dt);
        float peak = pos.Y;
        for (int i = 0; i < 600 && pos.Y > 0; i++)
        {
            pos += m.Step(new RunnerInput { Move = Vector2.UnitY, JumpHeld = hold, JumpPressed = airJump && i == 20 }, Dt);
            peak = Math.Max(peak, pos.Y);
        }
        return (pos.Z, peak);
    }

    [Fact]
    public void RealJumpsMatchTheMathTheCourseValidatorUses()
    {
        var (distance, peak) = RunningJump(Base, hold: true);
        Assert.InRange(distance, JumpMath.MaxGap(Base, 0) - 0.2f, JumpMath.MaxGap(Base, 0) + 0.2f);
        Assert.InRange(peak, Base.JumpHeight - 0.05f, Base.JumpHeight + 0.05f);
    }

    [Fact]
    public void TappingJumpGivesAShorterHop() =>
        Assert.True(RunningJump(Base, false).peak < RunningJump(Base, true).peak * 0.6f);

    [Fact]
    public void AirJumpOnlyWorksWithTheUpgrade()
    {
        var dj = CharacterStats.From(UpgradeCatalog.All.Where(u => u.Id == "double_jump"));
        Assert.Equal(RunningJump(Base, true).peak, RunningJump(Base, true, true).peak, 3);
        Assert.True(RunningJump(dj, true, true).peak > Base.JumpHeight + 1);
    }

    [Theory]
    [InlineData(4, true)]   // ~0.07s after leaving the ledge
    [InlineData(12, false)] // 0.2s after
    public void CoyoteTimeForgivesSlightlyLateJumps(int ticksLate, bool jumps)
    {
        var m = new RunnerMotor(Base);
        m.Step(new RunnerInput { Grounded = true }, Dt);
        for (int i = 0; i < ticksLate; i++) m.Step(new RunnerInput(), Dt);
        m.Step(new RunnerInput { JumpPressed = true, JumpHeld = true }, Dt);
        Assert.Equal(jumps, m.Velocity.Y > 0);
    }

    [Fact]
    public void JumpPressedJustBeforeLandingStillCounts()
    {
        var m = new RunnerMotor(Base);
        m.SetVelocity(new Vector3(0, -5, 0));
        m.Step(new RunnerInput { JumpPressed = true, JumpHeld = true }, Dt);
        for (int i = 0; i < 4; i++) m.Step(new RunnerInput { JumpHeld = true }, Dt);
        m.Step(new RunnerInput { Grounded = true, JumpHeld = true }, Dt);
        Assert.True(m.Velocity.Y > 0);
    }

    [Fact]
    public void KnockbackCannotBeSteeredOutOfStraightAway()
    {
        var m = new RunnerMotor(Base);
        m.Knockback(new Vector3(10, 4, 0));
        m.Step(new RunnerInput { Move = -Vector2.UnitX, Grounded = true }, Dt);
        Assert.Equal(10, m.Velocity.X, 3);
        Assert.True(m.IsStunned);
    }
}

public class DiveAndLedgeTests
{
    const float Dt = 1f / 60;
    static readonly RunnerInput Forward = new() { Move = Vector2.UnitY };

    static CharacterStats Stats(params string[] ids) => CharacterStats.From(UpgradeCatalog.All.Where(u => ids.Contains(u.Id)));

    // A flat world: y = 0 is ground, or nothing at all past the edge.
    static Vector3 Tick(RunnerMotor m, Vector3 pos, RunnerInput input, float edge = float.MaxValue)
    {
        input.Grounded = pos.Y <= 0 && pos.Z < edge;
        pos += m.Step(input, Dt);
        if (pos.Z < edge) pos.Y = Math.Max(0, pos.Y);
        return pos;
    }

    static RunnerMotor Running(CharacterStats stats)
    {
        var m = new RunnerMotor(stats);
        for (int i = 0; i < 60; i++) m.Step(new RunnerInput { Move = Vector2.UnitY, Grounded = true }, Dt);
        return m;
    }

    [Theory]
    [InlineData()]
    [InlineData("quick_feet", "racing_shoes", "rocket_legs")]
    public void DivingOverAndOverIsSlowerThanRunning(params string[] upgrades)
    {
        var stats = Stats(upgrades);
        var m = Running(stats);
        var pos = Vector3.Zero;
        for (int i = 0; i < 600; i++) pos = Tick(m, pos, new RunnerInput { Move = Vector2.UnitY, DivePressed = true });
        Assert.InRange(pos.Z, 0.6f * stats.MoveSpeed * 10, 0.97f * stats.MoveSpeed * 10);
    }

    [Fact]
    public void DivingLateInAJumpReachesFurtherButNotAbsurdlyFar()
    {
        float Reach(int diveTick)
        {
            var m = Running(Stats());
            var pos = Tick(m, Vector3.Zero, new RunnerInput { Move = Vector2.UnitY, JumpPressed = true, JumpHeld = true });
            for (int i = 0; pos.Y > 0; i++)
                pos = Tick(m, pos, new RunnerInput { Move = Vector2.UnitY, JumpHeld = true, DivePressed = i == diveTick });
            return pos.Z;
        }
        float plain = Reach(-1);
        float best = Enumerable.Range(0, 45).Max(Reach);
        Assert.InRange(best / plain, 1.2f, 1.7f);
    }

    [Fact]
    public void OnlyOneDivePerJump()
    {
        var m = new RunnerMotor(Stats());
        m.SetVelocity(new Vector3(0, 5, 0));
        m.Step(new RunnerInput { DivePressed = true }, Dt);
        Assert.Equal(RunnerState.Diving, m.State);
        for (int i = 0; i < 20; i++) m.Step(new RunnerInput(), Dt);
        float falling = m.Velocity.Y;
        m.Step(new RunnerInput { DivePressed = true }, Dt);
        Assert.True(m.Velocity.Y < falling);
    }

    [Fact]
    public void SlidingCannotBeSteeredOrJumpedOutOfAndThenEnds()
    {
        var m = Running(Stats());
        var pos = Tick(m, Vector3.Zero, new RunnerInput { Move = Vector2.UnitY, DivePressed = true });
        while (m.State == RunnerState.Diving) pos = Tick(m, pos, Forward);
        Assert.Equal(RunnerState.Sliding, m.State);
        Assert.False(m.CanAct);
        float x = pos.X;
        pos = Tick(m, pos, new RunnerInput { Move = Vector2.UnitX, JumpPressed = true });
        Assert.Equal(x, pos.X, 3);
        Assert.Equal(0, pos.Y, 3);
        for (int i = 0; i < 45; i++) pos = Tick(m, pos, new RunnerInput());
        Assert.Equal(RunnerState.Normal, m.State);
    }

    [Fact]
    public void YouCanSlideOffAnEdge()
    {
        var m = Running(Stats());
        var pos = Tick(m, Vector3.Zero, new RunnerInput { Move = Vector2.UnitY, DivePressed = true });
        for (int i = 0; i < 60; i++) pos = Tick(m, pos, Forward, edge: 6);
        Assert.True(pos.Y < -1);
        Assert.Equal(RunnerState.Diving, m.State);
    }

    static RunnerInput AtLedge(float height, Vector2 move = default, bool jump = false) => new()
    {
        Move = move, JumpPressed = jump, LedgeInReach = true, LedgeHeight = height, LedgeDirection = Vector2.UnitY
    };

    [Fact]
    public void HoldingForwardGrabsAndClimbsOntoTheLedge()
    {
        var m = new RunnerMotor(Stats());
        m.SetVelocity(new Vector3(0, -3, 6));
        var pos = m.Step(AtLedge(1.0f, Vector2.UnitY), Dt);
        Assert.Equal(RunnerState.Hanging, m.State);
        for (int i = 0; i < 60 && m.State != RunnerState.Normal; i++) pos += m.Step(AtLedge(1.3f, Vector2.UnitY), Dt);
        Assert.Equal(RunnerState.Normal, m.State);
        Assert.Equal(1.0f, pos.Y, 2);
        Assert.Equal(RunnerMotor.ClimbForward, pos.Z, 2);
    }

    [Fact]
    public void HangingWaitsUntilYouClimbOrLetGo()
    {
        var m = new RunnerMotor(Stats());
        m.Step(AtLedge(1), Dt);
        for (int i = 0; i < 120; i++) m.Step(AtLedge(1.3f), Dt);
        Assert.Equal(RunnerState.Hanging, m.State);
        m.Step(AtLedge(1.3f, -Vector2.UnitY), Dt);
        m.Step(AtLedge(1.3f), Dt);
        Assert.Equal(RunnerState.Normal, m.State); // no instant re-grab
        Assert.True(m.Velocity.Y < 0);
    }

    [Fact]
    public void AShoveKnocksYouOffALedge()
    {
        var m = new RunnerMotor(Stats());
        m.Step(AtLedge(1), Dt);
        m.Knockback(new Vector3(0, 3, -9));
        m.Step(AtLedge(1.3f), Dt);
        Assert.Equal(RunnerState.Normal, m.State);
        Assert.True(m.Velocity.Z < -8);
    }

    [Fact]
    public void ADiveCanCatchALedgeButARisingJumpDoesNot()
    {
        var m = new RunnerMotor(Stats());
        m.SetVelocity(new Vector3(0, 6, 8));
        m.Step(AtLedge(1), Dt);
        Assert.Equal(RunnerState.Normal, m.State);
        m.Step(new RunnerInput { DivePressed = true }, Dt);
        for (int i = 0; i < 20; i++) m.Step(new RunnerInput(), Dt);
        m.Step(AtLedge(1), Dt);
        Assert.Equal(RunnerState.Hanging, m.State);
    }
}

public class WallRunTests
{
    const float Dt = 1f / 60;
    static CharacterStats Base => CharacterStats.From(Array.Empty<UpgradeDef>());
    // A wall on the runner's right, so it faces left.
    static RunnerInput Beside(bool jump = false, bool wall = true, Vector2? move = null) =>
        new() { Move = move ?? Vector2.UnitY, JumpPressed = jump, JumpHeld = true, WallInReach = wall, WallNormal = -Vector2.UnitX };

    static (RunnerMotor, Vector3) OnWall()
    {
        var m = new RunnerMotor(Base);
        m.SetVelocity(new Vector3(0, 0, 8));
        var pos = m.Step(Beside(), Dt);
        Assert.Equal(RunnerState.WallRunning, m.State);
        return (m, pos);
    }

    [Fact]
    public void AWallRunCoversTheDistanceTheFinishCheckAssumes()
    {
        var (m, pos) = OnWall();
        float counted = 8 * RunnerMotor.WallRunSpeed * RunnerMotor.WallRunTime * SectionValidator.SafetyMargin, peak = 0;
        while (pos.Z < counted) { pos += m.Step(Beside(), Dt); peak = Math.Max(peak, pos.Y); Assert.Equal(RunnerState.WallRunning, m.State); }
        Assert.InRange(pos.Y, -0.3f, 0.3f);
        Assert.InRange(peak, 0.8f, 1.5f);
        for (int i = 0; i < 40; i++) m.Step(Beside(), Dt);
        Assert.Equal(RunnerState.Normal, m.State);
    }

    [Fact]
    public void AWallJumpGoesAtLeastAsFarAsTheFinishCheckAssumes()
    {
        var (m, _) = OnWall();
        var pos = m.Step(Beside(jump: true), Dt);
        float time = Dt;
        while (pos.Y > 0) { pos += m.Step(Beside(wall: false, move: Vector2.Normalize(new Vector2(-1, 1))), Dt); time += Dt; }
        Assert.True(-pos.X > 7 * time * SectionValidator.SafetyMargin);
        Assert.True(pos.Z > 7 * time * SectionValidator.SafetyMargin);
    }

    [Fact]
    public void YouCannotClimbForeverOnOneWallButCanSwapSides()
    {
        var (m, _) = OnWall();
        m.Step(Beside(jump: true), Dt);
        for (int i = 0; i < 40; i++) m.Step(Beside(), Dt);
        Assert.Equal(RunnerState.Normal, m.State);
        var other = Beside();
        other.WallNormal = Vector2.UnitX;
        m.Step(other, Dt);
        Assert.Equal(RunnerState.WallRunning, m.State);
    }

    [Fact]
    public void JumpingJustAfterTheWallEndsStillWallJumps()
    {
        var (m, _) = OnWall();
        for (int i = 0; i < 5; i++) m.Step(Beside(wall: false), Dt);
        m.Step(Beside(jump: true, wall: false), Dt);
        Assert.True(m.Velocity.Y > 5 && m.Velocity.X < -5);
    }

    [Fact]
    public void StandingStillOrOnTheGroundDoesNotStartARun()
    {
        var m = new RunnerMotor(Base);
        m.Step(Beside(), Dt);
        Assert.Equal(RunnerState.Normal, m.State);
        m.SetVelocity(new Vector3(0, 0, 8));
        var onGround = Beside();
        onGround.Grounded = true;
        m.Step(onGround, Dt);
        Assert.Equal(RunnerState.Normal, m.State);
    }

    [Fact]
    public void AShoveKnocksYouOffAWall()
    {
        var (m, _) = OnWall();
        m.Knockback(new Vector3(-9, 3, 0));
        m.Step(Beside(), Dt);
        Assert.Equal(RunnerState.Normal, m.State);
    }
}

public class ShoveTests
{
    static ShoveBody Body(string id, float x, float z, params string[] upgrades) => new()
    {
        PlayerId = id, Position = new Vector3(x, 0, z),
        Stats = CharacterStats.From(UpgradeCatalog.All.Where(u => upgrades.Contains(u.Id)))
    };

    [Fact]
    public void HitsInFrontButNotBehindOrOutOfRange()
    {
        var hits = ShoveRules.TryShove(Body("a", 0, 0), new[] { Body("front", 0, 1), Body("behind", 0, -1), Body("far", 0, 5) }, 0);
        Assert.Equal("front", Assert.Single(hits).TargetId);
        Assert.True(hits[0].Knockback.Z > 0 && hits[0].Knockback.Y > 0);
    }

    [Fact]
    public void ShockwaveHitsAllAround() =>
        Assert.Equal(2, ShoveRules.TryShove(Body("a", 0, 0, "shockwave"), new[] { Body("b", 0, 1), Body("c", 0, -1) }, 0).Count);

    [Fact]
    public void CooldownAndImmunityStopChainShoving()
    {
        var a = Body("a", 0, 0); var b = Body("b", 0, 0); var t = Body("t", 0, 1);
        Assert.Single(ShoveRules.TryShove(a, new[] { t }, 0));
        Assert.Null(ShoveRules.TryShove(a, new[] { t }, 1));
        Assert.Empty(ShoveRules.TryShove(b, new[] { t }, 1));
        Assert.Single(ShoveRules.TryShove(a, new[] { t }, 3));
    }

    [Fact]
    public void RespawnedRunnersAreSafeAndHeavyBootsReduceKnockback()
    {
        var t = Body("t", 0, 1);
        ShoveRules.OnRespawn(t, 10);
        Assert.Empty(ShoveRules.TryShove(Body("a", 0, 0), new[] { t }, 11));
        float normal = ShoveRules.TryShove(Body("a", 0, 0), new[] { Body("n", 0, 1) }, 0)[0].Knockback.Z;
        float heavy = ShoveRules.TryShove(Body("a", 0, 0), new[] { Body("h", 0, 1, "heavy_boots") }, 0)[0].Knockback.Z;
        Assert.Equal(normal * 0.7f, heavy, 3);
    }
}

public class BowTests
{
    static ShoveBody Body(string id, float x, float y, float z) =>
        new() { PlayerId = id, Position = new Vector3(x, y, z), Stats = CharacterStats.From(Array.Empty<UpgradeDef>()) };

    static ShoveHit? Shoot(ShoveBody shooter, Vector3 direction, params ShoveBody[] others)
    {
        var arrow = BowRules.Fire(shooter, direction, others, 10);
        for (double t = 10; t < 10 + BowRules.FlightTime; t += 1 / 60.0)
            if (BowRules.FindHit(arrow, others.Append(shooter), t, t + 1 / 60.0) is { } hit) return hit;
        return null;
    }

    [Theory]
    [InlineData(0, 0, 5)]
    [InlineData(2, 3, 40)]   // slightly off target, uphill and far away
    [InlineData(-1, -6, 30)]
    public void AimHelpHitsRunnersNearTheMiddleOfTheView(float x, float y, float z)
    {
        var hit = Shoot(Body("me", 0, 0, 0), new Vector3(0, y * 0.8f, z), Body("you", x, y, z));
        Assert.Equal("you", hit!.Value.TargetId);
        Assert.True(hit.Value.Knockback.Z > 8 && hit.Value.Knockback.Y > 3);
    }

    [Fact]
    public void MissesRunnersWellOffToTheSideOrTooFarAway()
    {
        Assert.Null(Shoot(Body("me", 0, 0, 0), Vector3.UnitZ, Body("side", 8, 0, 20)));
        Assert.Null(Shoot(Body("me", 0, 0, 0), Vector3.UnitZ, Body("far", 0, 0, 90)));
    }

    [Fact]
    public void HitsTheNearestRunnerAndRespectsImmunity()
    {
        var near = Body("near", 0, 0, 10);
        var far = Body("far", 0, 0, 11);
        Assert.Equal("near", Shoot(Body("me", 0, 0, 0), Vector3.UnitZ, far, near)!.Value.TargetId);
        Assert.Equal("far", Shoot(Body("me", 0, 0, 0), Vector3.UnitZ, far, near)!.Value.TargetId); // near was just hit
    }
}

public class MatchTests
{
    static RaceResult Done(string id, double t) => new() { PlayerId = id, FinishTime = t };

    [Fact]
    public void FullMatchRunsToAWinner()
    {
        var m = new Match(new[] { "a", "b", "c" }, 7, Repo.Sections);
        for (int race = 1; race <= 6; race++)
        {
            Assert.Equal(race, m.RaceNumber);
            m.StartRace();
            m.EndRace(new[] { Done("a", 60), Done("b", 61), Done("c", 62) });
            if (race < 6) m.PickForStragglers();
        }
        Assert.Equal(MatchPhase.Finished, m.Phase);
        Assert.Equal(new[] { "a", "b", "c" }, m.Standings().Select(p => p.Id));
        Assert.Equal(70, m.Player("a").Points); // 5 x 10, then 20 for the final
        Assert.All(m.Players, p => Assert.Equal(5, p.Upgrades.Count));
    }

    [Fact]
    public void UnfinishedRunnersRankByProgressAndScoreNothing()
    {
        var m = new Match(new[] { "gone", "slow", "ahead", "winner" }, 1, Repo.Sections);
        m.StartRace();
        m.EndRace(new[] { new RaceResult { PlayerId = "slow", Progress = 10 }, new RaceResult { PlayerId = "ahead", Progress = 50 }, Done("winner", 70) });
        Assert.Equal(new[] { 4, 3, 2, 1 }, m.Players.Select(p => p.LastPlace));
        Assert.Equal(new[] { 0, 0, 0, 10 }, m.Players.Select(p => p.Points));
    }

    [Fact]
    public void DraftWaitsForEveryoneButNotForPlayersWhoLeft()
    {
        var m = new Match(new[] { "a", "b" }, 1, Repo.Sections);
        m.StartRace();
        m.EndRace(new[] { Done("a", 1), Done("b", 2) });
        m.Pick("a", 0);
        Assert.Throws<InvalidOperationException>(() => m.Pick("a", 0));
        Assert.Equal(MatchPhase.Drafting, m.Phase);
        m.RemovePlayer("b");
        Assert.Equal(MatchPhase.ReadyToRace, m.Phase);
        Assert.Equal(2, m.RaceNumber);
    }
}
