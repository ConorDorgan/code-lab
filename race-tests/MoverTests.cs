using System;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    public class MoverTests
    {
        private const float Tick = 1 / 60f;
        private static readonly Vector2 North = Vector2.UnitY;

        private readonly ITestOutputHelper _say;
        public MoverTests(ITestOutputHelper say) => _say = say;

        private static CharacterStats Stats(params (Stat, float)[] more) =>
            CharacterStats.From(new[] { new UpgradeDef("test", "", "", Rarity.Common, 1, Ability.None, more) });

        /// <summary>Flat ground at a height of 0, with a drop after `edge` metres.</summary>
        private sealed class Field
        {
            public readonly Mover Motor;
            public Vector3 At;
            public bool Grounded = true;
            public float Edge = float.MaxValue, Ground;
            public Vector3 Carried;

            public Field(CharacterStats stats = null)
            {
                Motor = new Mover(stats ?? Stats());
                Step(default); // standing
            }

            public void Step(Vector2 move, bool press = false, bool held = false, bool dive = false, bool slide = false)
            {
                Motor.WantsSlide = slide;
                At += Motor.Step(new RunnerInput { Move = move, JumpPressed = press, JumpHeld = held, DivePressed = dive, Grounded = Grounded }, Tick, Carried);
                float floor = At.Z > Edge ? Ground : 0;
                Grounded = Motor.Velocity.Y <= 0 && At.Y <= floor && At.Y > floor - 0.6f;
                if (Grounded) At.Y = floor;
            }

            public float Speed => new Vector2(Motor.Velocity.X, Motor.Velocity.Z).Length();
            public int Until(Func<bool> done, Vector2 move, bool held = false, int most = 600)
            {
                int n = 0;
                while (!done() && n < most) { Step(move, false, held); n++; }
                return n;
            }
        }

        [Fact]
        public void RunningBuildsUpAndStopsShort()
        {
            var f = new Field();
            int up = f.Until(() => f.Speed >= 7.9f, North);
            float from = f.At.Z;
            int down = f.Until(() => f.Speed <= 0.01f, Vector2.Zero);
            _say.WriteLine($"full speed in {up * Tick:0.00} s, stops in {down * Tick:0.00} s and {f.At.Z - from:0.00} m");
            Assert.InRange(up, 8, 20);
            Assert.InRange(f.At.Z - from, 0.4f, 1.1f);
        }

        [Fact]
        public void TurningKeepsSpeedButTurningBackSkids()
        {
            var f = new Field();
            f.Until(() => f.Speed >= 7.9f, North);
            float slowest = 9;
            for (int i = 0; i < 20; i++) { f.Step(Vector2.UnitX); slowest = Math.Min(slowest, f.Speed); }
            Assert.True(slowest > 7, $"slowed to {slowest}");
            Assert.True(f.Motor.Velocity.X > 7.9f);
            slowest = 9;
            for (int i = 0; i < 20; i++) { f.Step(-Vector2.UnitX); slowest = Math.Min(slowest, f.Speed); }
            Assert.True(slowest < 1.5f);
        }

        [Fact]
        public void HoldingJumpGoesHigherAndReachesWhatTheCoursesNeed()
        {
            float Height(bool held)
            {
                var f = new Field();
                f.Step(Vector2.Zero, true, true);
                float top = 0;
                for (int i = 0; i < 120; i++) { f.Step(Vector2.Zero, false, held); top = Math.Max(top, f.At.Y); }
                return top;
            }
            _say.WriteLine($"held {Height(true):0.00} m, tapped {Height(false):0.00} m");
            Assert.InRange(Height(true), 1.78f, 2f);
            Assert.InRange(Height(false), 0.6f, 1f);
            // The checker allows 85% of core's jump.
            foreach (float rise in new[] { 1.5f, 1, 0, -2, -5, -10, -20 })
            {
                var f = new Field { Edge = 20, Ground = rise };
                f.Until(() => f.At.Z >= 19.85f, North);
                f.Step(North, true, true);
                float start = f.At.Z;
                bool above = false;
                for (int i = 0; i < 400 && !(above && f.At.Y <= rise); i++) { f.Edge = 0; f.Ground = -999; f.Step(North, false, true); above |= f.At.Y > rise; }
                float reach = f.At.Z - start, need = JumpMath.MaxGap(Stats(), rise) * SectionValidator.SafetyMargin;
                _say.WriteLine($"rise {rise}: {reach:0.0} m, courses need up to {need:0.0}");
                Assert.True(reach > need * 1.08f, $"rise {rise}: {reach} against {need}");
            }
        }

        [Fact]
        public void JumpStillWorksJustAfterAnEdgeAndJustBeforeLanding()
        {
            var f = new Field { Edge = 3, Ground = -50 };
            f.Until(() => !f.Grounded, North);
            for (int i = 0; i < 5; i++) f.Step(North);
            f.Step(North, true, true);
            Assert.True(f.Motor.Velocity.Y > 8);

            f = new Field();
            f.Step(default, true, true);
            f.Until(() => f.Motor.Velocity.Y < 0 && f.At.Y < 0.9f, default, true);
            f.Step(default, true, true);
            f.Until(() => f.Motor.Velocity.Y > 8, default, true, 12);
            Assert.True(f.Motor.Velocity.Y > 8);
        }

        [Fact]
        public void FastPlatformsThrowRunners()
        {
            var f = new Field { Carried = Vector3.UnitX * 4 };
            f.Step(default);
            f.Step(default, true, true);
            Assert.InRange(f.Motor.Velocity.X, 3.5f, 4);
        }

        [Fact]
        public void HostsSlidersAndUpgradesCount()
        {
            var f = new Field(Stats((Stat.MoveSpeed, 0.5f), (Stat.JumpHeight, 1f)));
            f.Until(() => f.Speed >= 11.95f, North);
            Assert.InRange(f.Speed, 11.9f, 12.1f);
            float top = 0;
            f.Step(North, true, true);
            for (int i = 0; i < 120; i++) { f.Step(North, false, true); top = Math.Max(top, f.At.Y); }
            Assert.InRange(top, 3.55f, 3.8f);
            f = new Field(Stats((Stat.AirJumps, 1)));
            f.Step(default, true, true);
            for (int i = 0; i < 30; i++) f.Step(default, false, true);
            f.Step(default, true, true);
            Assert.True(f.Motor.Velocity.Y > 8, "double jump");
        }

        /// <summary>Runs up to full speed.</summary>
        private static Field Running()
        {
            var f = new Field();
            f.Until(() => f.Speed >= 7.95f, North);
            return f;
        }

        /// <summary>Jumps, comes down, waits, and says how fast they left the ground.</summary>
        private static void Hop(Field f, int late = 0)
        {
            f.Step(North, true, true);
            f.Until(() => f.Grounded, North, true);
            for (int i = 0; i < late; i++) f.Step(North);
        }

        [Fact]
        public void ASlideStartsWithABurstAndWearsOff()
        {
            var f = Running();
            f.Step(North, slide: true);
            Assert.True(f.Motor.IsSliding && f.Motor.CanAct);
            Assert.InRange(f.Speed, 10, 11.4f);
            int n = 0;
            while (f.Motor.IsSliding && n < 300) { f.Step(North, slide: true); n++; }
            _say.WriteLine($"slid for {n * Tick:0.00} s");
            Assert.InRange(n * Tick, 1, 1.6f);
            for (int i = 0; i < 60; i++) f.Step(North, slide: true);
            Assert.False(f.Motor.IsSliding); // holding on doesn't start another, but keeps them low
            Assert.True(f.Motor.IsCrouching);
            Assert.InRange(f.Speed, 3.5f, 3.7f);
            for (int i = 0; i < 60; i++) f.Step(North);
            Assert.False(f.Motor.IsCrouching);
            Assert.InRange(f.Speed, 7.9f, 8.1f);
        }

        [Fact]
        public void TheSlideKeyCrouchesWhenTheyreTooSlowToSlide()
        {
            var f = new Field();
            f.Step(default, slide: true);
            Assert.True(f.Motor.IsCrouching && !f.Motor.IsSliding && f.Motor.CanAct);
            for (int i = 0; i < 120; i++) { f.Step(North, slide: true); Assert.False(f.Motor.IsSliding); }
            Assert.InRange(f.Speed, 3.5f, 3.7f);
            f.Step(North, true, true, false, true);
            Assert.False(f.Motor.IsCrouching);
            Assert.True(f.Motor.Velocity.Y > 8); // a full jump out of it
            f.Until(() => f.Grounded, North, true);
            f.Step(North);
            Assert.False(f.Motor.IsCrouching);
        }

        [Fact]
        public void LettingGoOfASlideKeepsItsSpeed()
        {
            var f = Running();
            for (int i = 0; i < 6; i++) f.Step(North, slide: true);
            float was = f.Speed;
            f.Step(North);
            Assert.False(f.Motor.IsSliding);
            Assert.True(f.Speed > was - 0.2f, $"{was} to {f.Speed}");
            for (int i = 0; i < 12; i++) f.Step(North);
            Assert.True(f.Speed > 8.8f, $"{f.Speed}");
        }

        [Fact]
        public void JumpingOutOfASlideCarriesItsSpeed()
        {
            var f = Running();
            for (int i = 0; i < 4; i++) f.Step(North, slide: true);
            f.Step(North, true, true, false, true);
            Assert.True(f.Motor.Velocity.Y > 8);
            f.Until(() => f.Grounded, North, true);
            Assert.True(f.Speed > 9.3f, $"{f.Speed}");
        }

        [Fact]
        public void TimedHopsBuildSpeedAndLateOnesDont()
        {
            Field good = Running(), late = Running();
            for (int i = 0; i < 12; i++) { Hop(good, 2); Hop(late, 9); }
            _say.WriteLine($"12 timed hops {good.Speed:0.0} m/s, late ones {late.Speed:0.0}");
            Assert.InRange(good.Speed, 10.5f, 8 * Mover.HopMost + 0.1f);
            Assert.True(good.Motor.Hops >= 10);
            Assert.InRange(late.Speed, 7.9f, 8.4f);
        }

        [Fact]
        public void FastTurnsInTheAirKeepTheirSpeed()
        {
            var f = Running();
            f.Step(North, slide: true);
            f.Step(North, true, true, false, true);
            float was = f.Speed;
            for (int i = 0; i < 24; i++) f.Step(Vector2.Normalize(new Vector2(1, 1)), false, true);
            Assert.True(f.Speed > was - 0.4f, $"{was} to {f.Speed}");
            Assert.True(f.Motor.Velocity.X > 6);
        }

        [Fact]
        public void SlidingOutOfADropTurnsItIntoSpeed()
        {
            float After(bool slide)
            {
                var f = new Field { Edge = 3, Ground = -14 };
                f.Until(() => !f.Grounded, North);
                while (!f.Grounded) f.Step(North, slide: slide);
                for (int i = 0; i < 6; i++) f.Step(North, slide: slide);
                return f.Speed;
            }
            _say.WriteLine($"slid {After(true):0.0} m/s, landed {After(false):0.0}");
            Assert.True(After(true) > 10.5f && After(false) < 6.5f);
        }

        [Fact]
        public void NothingGoesPastTheMostSpeed()
        {
            // Every trick at once, badly and well timed.
            for (int each = 7; each < 70; each += 5)
            {
                var f = Running();
                float most = 0;
                for (int i = 0; i < 1200; i++)
                {
                    f.Step(North, i % 7 == 0, i % 14 < 10, i % each == 0, i % each > each / 2);
                    most = Math.Max(most, f.Speed);
                }
                Assert.True(most <= 8 * Mover.MostSpeed + 0.01f, $"{most} at {each}");
            }
        }

        [Fact]
        public void MovingWellBeatsRunning()
        {
            Field run = Running(), good = Running();
            float from = run.At.Z, start = good.At.Z;
            for (int i = 0; i < 600; i++) run.Step(North);
            for (int i = 0; i < 600; i++) good.Step(North, good.Motor.IsSliding && i % 5 == 0 || good.Grounded && !good.Motor.IsSliding, true, false, !good.Grounded || good.Motor.IsSliding);
            _say.WriteLine($"ran {run.At.Z - from:0} m, slid and hopped {good.At.Z - start:0} m");
            Assert.InRange((good.At.Z - start) / (run.At.Z - from), 1.2f, 1.55f);
        }

        [Fact]
        public void DivingOverAndOverIsSlowerThanRunning()
        {
            var run = new Field();
            var dive = new Field();
            for (int i = 0; i < 600; i++)
            {
                run.Step(North);
                dive.Step(North, true, false, true);
            }
            _say.WriteLine($"ran {run.At.Z:0} m, dived {dive.At.Z:0} m");
            Assert.True(dive.At.Z < run.At.Z);
        }

        [Fact]
        public void BigDropsStagger()
        {
            var f = new Field { Edge = 3, Ground = -14 };
            f.Until(() => !f.Grounded, North);
            f.Until(() => f.Grounded, North);
            for (int i = 0; i < 6; i++) f.Step(North);
            Assert.True(f.Speed < 6.5f, $"{f.Speed}");
            f.Until(() => false, North, false, 40);
            Assert.True(f.Speed > 7.9f);
        }
    }

    public class LimpTests
    {
        private static CharacterStats Usual => CharacterStats.From(Array.Empty<UpgradeDef>());
        private static readonly Vector3 Shove = new Vector3(11, 5, 0);

        private static Race New(string course = "meadow_mile")
        {
            var race = new Race(CourseBuilder.Build(1, 1, 1, new[] { CourseBot.Library.First(s => s.Id == course) }), Usual, new Show(), 3);
            Go(race, 130); // past the start's immunity
            return race;
        }

        private static void Go(Race race, int ticks, Orders orders = default) { for (int i = 0; i < ticks; i++) race.Step(orders); }
        private static int Limp(Race race, Orders orders = default)
        {
            int n = 0;
            while (race.You.IsLimp && n < 600) { race.Step(orders); n++; }
            return n;
        }

        [Fact]
        public void AShoveKnocksThemOverForAMoment()
        {
            var race = New();
            race.You.Take(new ShoveHit { Knockback = Shove, Damage = 5 });
            Assert.True(race.You.IsLimp && !race.You.CanShove && !race.You.Motor.CanAct);
            int ticks = Limp(race);
            Assert.InRange(ticks / 60f, 0.8f, 1.3f);
            Assert.InRange(race.You.X, 3, 8);
            Go(race, 30, new Orders { Move = Vector2.UnitY });
            Assert.True(race.You.Velocity.Z > 6, "back in control");
        }

        [Fact]
        public void SmallHitsOnlyStagger()
        {
            var race = New();
            race.You.Take(new ShoveHit { Knockback = new Vector3(4, 0, 0), Damage = 12 });
            Assert.False(race.You.IsLimp);
            Assert.True(race.You.Motor.IsStunned);
        }

        [Fact]
        public void NobodyIsKeptDown()
        {
            var race = New();
            int down = 0;
            for (int i = 0; i < 180; i++)
            {
                if (i % 12 == 0) race.You.Take(new ShoveHit { Knockback = new Vector3(6, 5, 0) });
                race.Step(default);
                if (race.You.IsLimp) down++; else break;
            }
            Assert.InRange(down / 60f, 1, 3);
            race.You.Take(new ShoveHit { Knockback = Shove, Damage = 1 });
            Assert.False(race.You.IsLimp); // not again straight away
            Go(race, 110);
            race.You.Take(new ShoveHit { Knockback = Shove, Damage = 1 });
            Assert.True(race.You.IsLimp);
        }

        [Fact]
        public void StrugglingGetsThemUpSooner()
        {
            Race calm = New(), keen = New();
            calm.You.Take(new ShoveHit { Knockback = Shove, Stun = 1.4f });
            keen.You.Take(new ShoveHit { Knockback = Shove, Stun = 1.4f });
            Assert.True(Limp(keen, new Orders { Jump = true }) < Limp(calm) - 10);
        }

        [Fact]
        public void FallingOffLimpStillCounts()
        {
            var race = New();
            race.You.Take(new ShoveHit { Knockback = new Vector3(60, 5, 0) });
            for (int i = 0; i < 400 && !race.You.IsDown; i++) race.Step(default);
            Assert.True(race.You.IsDown);
            for (int i = 0; i < 400 && race.You.IsDown; i++) race.Step(default);
            Assert.False(race.You.IsLimp);
            Assert.Equal(race.You.Checkpoint.Z, race.You.Z, 3);
        }

        [Fact]
        public void SwappedOrRespawnedMeansBackOnTheirFeet()
        {
            var race = New();
            race.You.Take(new ShoveHit { Knockback = Shove });
            race.You.Place(new Vector3(0, 0, 20), Vector3.Zero);
            Assert.False(race.You.IsLimp);
        }

        [Fact]
        public void ALimpRunnerPassesACheckpoint()
        {
            var race = New();
            var gate = race.Run.Blocks.Skip(1).First(b => b.Plan.IsCheckpoint);
            race.You.Place(new Vector3((float)gate.X, (float)gate.Y + 1, (float)gate.Z), default);
            race.You.Take(new ShoveHit { Knockback = Vector3.UnitY * 6 });
            Assert.True(race.You.IsLimp);
            Go(race, 90);
            Assert.Same(gate, race.You.Checkpoint);
        }

        /// <summary>Stands them in front of a dummy, swings, and says how many ticks it took to land, or -1.</summary>
        private static int Swing(Race race, Action<int> each = null)
        {
            var dummy = race.Dummies[0];
            Go(race, 150); // nobody is safe any more
            race.You.Place(dummy.Position - Vector3.UnitZ * 1.4f, Vector3.Zero);
            Go(race, 2);
            for (int i = 0; i < 30; i++)
            {
                race.Step(new Orders { Shove = i == 0 });
                each?.Invoke(i);
                if (dummy.Hits > 0) return i;
            }
            return -1;
        }

        [Fact]
        public void TheChickenLandsAMomentAfterTheButton()
        {
            var race = New();
            Assert.InRange(Swing(race), 6, 8);
            Assert.Equal(1, race.You.Swings);
            Assert.True(race.Dummies[0].IsLimp);
            Go(race, 1, new Orders { Shove = true });
            Assert.Equal(2, race.You.Swings); // there's no cooldown
            Go(race, 2, new Orders { Shove = true });
            Assert.Equal(2, race.You.Swings); // but one has to land before the next
            Go(race, 60, new Orders { Shove = true });
            Assert.InRange(race.You.Swings, 8, 12);
        }

        [Fact]
        public void BeingKnockedOverStopsASwing()
        {
            var race = New();
            Assert.Equal(-1, Swing(race, i => { if (i == 2) race.You.Take(new ShoveHit { Knockback = Shove }); }));
            Assert.Equal(1, race.You.Swings);
        }

        [Fact]
        public void DummiesTumbleAndComeBack()
        {
            var race = New();
            var dummy = race.Dummies[0];
            dummy.Take(new ShoveHit { Knockback = Shove, Damage = 5 });
            Assert.True(dummy.IsLimp);
            Go(race, 200);
            Assert.False(dummy.IsLimp || dummy.IsDown);
        }
    }
}
