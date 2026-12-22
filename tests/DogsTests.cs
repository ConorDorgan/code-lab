using System.Globalization;
using System.Numerics;
using FootRace.Core;
using Xunit;

public class DogsTests
{
    const double Dt = 1 / 60.0;
    static DogPack Pack(ulong seed = 1, float w = 30, float l = 40) => new(new Vector3(0, 2, 20), w, l, new Rng(seed));
    static DogTarget At(float x, float y, float z, string id = "a") => new() { Id = id, Position = new Vector3(x, y, z) };
    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    // Stands still at a height above the platform and counts bites.
    static List<DogBite> Stand(DogPack pack, float height, double seconds) =>
        Enumerable.Range(0, (int)(seconds * 60)).SelectMany(_ => pack.Tick(Dt, new[] { At(0, 2 + height, 20) })).ToList();

    [Theory]
    [InlineData(30, 40, 12)]
    [InlineData(6, 6, DogPack.MinDogs)]
    [InlineData(60, 80, DogPack.MaxDogs)]
    public void BiggerPlatformsHaveMoreDogs(float w, float l, int dogs)
    {
        var pack = Pack(1, w, l);
        Assert.Equal(dogs, pack.Dogs.Count);
        Assert.All(pack.Dogs, d => Assert.True(Math.Abs(d.Position.X) <= w / 2 && Math.Abs(d.Position.Z - 20) <= l / 2));
    }

    [Fact]
    public void DogsStartSpreadOutAndStayPutWhenNobodyIsOnThePlatform()
    {
        var pack = Pack();
        var before = pack.Dogs.Select(d => d.Position).ToList();
        for (int i = 0; i < 300; i++) Assert.Empty(pack.Tick(Dt, new[] { At(0, 2, -1) })); // just short of the edge
        Assert.Equal(before, pack.Dogs.Select(d => d.Position));
        for (int i = 0; i < before.Count; i++) for (int j = 0; j < i; j++) Assert.True(Flat(before[i], before[j]) > 2);
    }

    [Fact]
    public void StandingStillIsFatalWithinSeconds()
    {
        var health = new Health();
        foreach (var bite in Stand(Pack(), 0, 8)) health.Hurt(bite.Damage);
        Assert.True(health.IsGone);
    }

    [Fact]
    public void BitesOnOneRunnerAreSpacedOut()
    {
        var pack = Pack();
        double last = -9;
        for (int i = 0; i < 600; i++)
            foreach (var _ in pack.Tick(Dt, new[] { At(0, 2, 20) }))
            {
                Assert.True(i * Dt - last > DogPack.BiteGap - 0.02);
                last = i * Dt;
            }
        Assert.True(last > 0);
    }

    [Fact]
    public void JumpingClearsALunge() => Assert.Empty(Stand(Pack(), (float)DogPack.HighBite + 0.1f, 8));

    // 1.4 m up is over a normal lunge, but not over one at someone who was already in the air when the dog ducked.
    [Fact]
    public void DogsLeapHigherAtSomeoneAlreadyInTheAir()
    {
        int Bites(bool hopping)
        {
            var pack = Pack(1, 12, 12);
            return Enumerable.Range(0, 1200).Sum(_ => pack.Tick(Dt, new[] { At(0, 2 + (hopping || pack.Dogs.Any(d => d.State == DogState.Lunge) ? 1.4f : 0), 20) }).Count);
        }
        Assert.True(Bites(true) > 5);
        Assert.Equal(0, Bites(false));
    }

    [Fact]
    public void ALungeIsWarnedOfAndItsDirectionIsFixed()
    {
        // Runs sideways as soon as a dog has jumped. No bite should land from that dog.
        var pack = Pack(1, 12, 12); // two dogs
        var pos = new Vector3(0, 2, 20);
        int crouched = 0;
        for (int i = 0; i < 600; i++)
        {
            var bites = pack.Tick(Dt, new[] { At(pos.X, pos.Y, pos.Z) });
            if (pack.Dogs.Any(d => d.State == DogState.Crouch)) crouched++;
            var leaping = pack.Dogs.FirstOrDefault(d => d.State == DogState.Lunge);
            if (leaping == null) { Assert.Empty(bites); continue; }
            Assert.True(crouched >= (int)(DogPack.CrouchTime * 60) - 1);
            Assert.Empty(bites);
            // Sideways to the leap, at full running speed.
            var side = new Vector3(-leaping.Facing.Z, 0, leaping.Facing.X) * 8;
            for (int k = 0; k < 24; k++)
            {
                pos += side / 60;
                var facing = leaping.Facing;
                bites = pack.Tick(Dt, new[] { At(pos.X, pos.Y, pos.Z) });
                Assert.DoesNotContain(bites, b => pack.Dogs[b.Dog] == leaping);
                if (leaping.State == DogState.Lunge) Assert.True(Vector3.Distance(facing, leaping.Facing) < 0.001f);
            }
            return;
        }
        Assert.Fail("No dog ever lunged");
    }

    [Fact]
    public void DogsKeepApartAndNeverLeaveThePlatform()
    {
        var pack = Pack(5);
        var rng = new Rng(9);
        float x = 0, z = 20;
        for (int i = 0; i < 3600; i++)
        {
            if (i % 60 == 0) { x = (float)rng.NextDouble() * 30 - 15; z = (float)rng.NextDouble() * 40; }
            if (i % 500 == 0) pack.ScareNear(new Vector3(x, 2, z), 8);
            pack.Tick(Dt, new[] { At(x, 2, z) });
            for (int a = 0; a < pack.Dogs.Count; a++)
            {
                var p = pack.Dogs[a].Position;
                Assert.True(Math.Abs(p.X) <= 15 && p.Z >= 0 && p.Z <= 40);
                for (int b = 0; b < a; b++) Assert.True(Flat(p, pack.Dogs[b].Position) > 0.35f, $"tick {i}");
            }
        }
    }

    [Fact]
    public void DogsGoHomeWhenEveryoneHasLeft()
    {
        var pack = Pack();
        var homes = pack.Dogs.Select(d => d.Position).ToList();
        Stand(pack, 0, 4);
        for (int i = 0; i < 60 * 12; i++) pack.Tick(Dt, Array.Empty<DogTarget>());
        Assert.All(pack.Dogs, d => Assert.Equal(DogState.Idle, d.State));
        for (int i = 0; i < homes.Count; i++) Assert.True(Flat(homes[i], pack.Dogs[i].Position) < 0.7f);
    }

    [Fact]
    public void ScaredDogsRunAwayThenComeBack()
    {
        var pack = Pack();
        Stand(pack, 0, 1.5);
        var from = new Vector3(0, 2, 20);
        pack.ScareNear(from, 100);
        var before = pack.Dogs.Select(d => Flat(d.Position, from)).ToList();
        Assert.Empty(Stand(pack, 0, DogPack.ScareTime - 0.1));
        Assert.True(pack.Dogs.Select(d => Flat(d.Position, from)).Average() > before.Average() + 4);
        Assert.NotEmpty(Stand(pack, 0, 5));
    }

    [Fact]
    public void EveryRunnerCanBeBittenAndDogsPickTheNearest()
    {
        var pack = Pack();
        var bitten = new HashSet<string>();
        for (int i = 0; i < 600; i++)
            foreach (var b in pack.Tick(Dt, new[] { At(-12, 2, 5, "a"), At(12, 2, 35, "b") }))
            {
                bitten.Add(b.TargetId);
                Assert.True(Flat(pack.Dogs[b.Dog].Position, b.TargetId == "a" ? new Vector3(-12, 0, 5) : new Vector3(12, 0, 35)) < 1);
            }
        Assert.Equal(2, bitten.Count);
    }

    [Fact]
    public void ADogsPlatformIsAFloorButNotACheckpoint()
    {
        var section = SectionText.Parse("section kennels 3 Kennels\npiece dogs 0 0 23 30 40\nexit 0 0 46").Single();
        Assert.Equal(PlatformKind.Dogs, section.Pieces[0].Kind);
        Assert.True(SectionValidator.IsFinishable(section));
        var placed = CourseBuilder.Build(1, 1, 1, new[] { section }).Platforms.Single(p => p.Kind == PlatformKind.Dogs);
        Assert.False(placed.IsCheckpoint);
        section.Pieces.Clear();
        Assert.False(SectionValidator.IsFinishable(section));
    }

    // editor/rules-dogs.js is checked against the same file by editor/test.mjs.
    [Fact]
    public void DogsMatchTheRecording()
    {
        var path = Repo.At("editor", "dogs-recording.txt");
        var lines = Record();
        if (Environment.GetEnvironmentVariable("UPDATE_RECORDING") == "1") File.WriteAllLines(path, lines);
        Assert.Equal(File.ReadAllLines(path), lines);
    }

    // Two runners wander about, and now and then something scares the dogs. Each line is both runners, the
    // blast if there was one, who was bitten, then every tenth tick where each dog is and what it's doing.
    static List<string> Record()
    {
        var pack = new DogPack(new Vector3(3, 2, 20), 30, 40, new Rng(2024));
        var rng = new Rng(77);
        var lines = new List<string>();
        var pos = new[] { new Vector3(0, 2, -4), new Vector3(8, 2, -10) };
        var move = new Vector3[2];
        for (int i = 0; i < 1800; i++)
        {
            var words = new List<string>();
            for (int k = 0; k < 2; k++)
            {
                if (i % 40 == 0) move[k] = new Vector3(rng.NextInt(17) - 8, 0, rng.NextInt(17) - (i < 600 ? 4 : 8)) / 64;
                pos[k] += move[k];
                pos[k].Y = i % 90 < 30 ? 2 + (i % 90) * (30 - i % 90) / 128f : 2; // a hop
                // Eighths and the like, so the text is exact.
                words.Add(FormattableString.Invariant($"{pos[k].X} {pos[k].Y} {pos[k].Z}"));
            }
            bool bang = i % 450 == 449;
            words.Add(bang ? "bang" : "-");
            if (bang) pack.ScareNear(pos[0], 9);
            var bites = pack.Tick(Dt, new[] { At(pos[0].X, pos[0].Y, pos[0].Z, "a"), At(pos[1].X, pos[1].Y, pos[1].Z, "b") });
            words.Add(bites.Count == 0 ? "-" : string.Join(",", bites.Select(b => FormattableString.Invariant($"{b.TargetId}:{b.Dog}:{b.Knockback.X:0.000}:{b.Knockback.Z:0.000}"))));
            if (i % 10 == 9) words.AddRange(pack.Dogs.Select(d => string.Format(CultureInfo.InvariantCulture, "{0}:{1:0.000}:{2:0.000}:{3:0.000}", d.State, d.Position.X, d.Position.Y, d.Position.Z)));
            lines.Add(string.Join(" ", words));
        }
        return lines;
    }
}
