using System;
using System.Numerics;
using FootRace.Core;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    /// <summary>What the arenas' sizes are based on, measured by driving a real RunnerBody. The numbers are written down in docs/ARENA_MAPS.md.</summary>
    public sealed class MeasureTests
    {
        private readonly ITestOutputHelper _out;
        public MeasureTests(ITestOutputHelper output) { _out = output; }

        private static (CourseRun Run, RunnerBody You) On(params ArenaBox[] boxes)
        {
            var map = new ArenaMap { LavaLevel = -30, HalfWidth = 200, HalfLength = 200 };
            map.Boxes.Add(new ArenaBox { Top = Vector3.Zero, Width = 100, Length = 100, Height = 2 });
            map.Boxes.AddRange(boxes);
            var run = map.Build();
            return (run, new RunnerBody(run, new CharacterStats(), new Show()));
        }

        private static ArenaBox Block(float x, float z, float width, float length, float top, bool wall = false) =>
            new ArenaBox { Top = new Vector3(x, top, z), Width = width, Length = length, Height = top, WallRun = wall };

        /// <summary>From a run, or a slide, straight ahead: how far and how high one jump goes, and how long it lasts.</summary>
        private static (double Far, double High, double Long) Jump(int runTicks, int slideFor)
        {
            var (run, you) = On();
            you.Place(new Vector3(0, 0, -40), Vector3.Zero);
            var go = new Orders { Move = Vector2.UnitY };
            void Do(Orders o) { run.Step(you.Standing); you.Step(o); }
            for (int i = 0; i < 10; i++) Do(default);
            for (int i = 0; i < runTicks; i++) Do(go);
            go.Slide = true;
            for (int i = 0; i < slideFor; i++) Do(go);
            go.Slide = false;
            double from = you.Z, high = 0;
            go.Jump = go.JumpHeld = true;
            Do(go);
            go.Jump = false;
            int ticks = 1;
            for (; you.Standing == null && ticks < 200; ticks++) { Do(go); high = Math.Max(high, you.Y); }
            return (you.Z - from, high, ticks / 60.0);
        }

        /// <summary>Can they get on top of a block this high, jumping at it from a standstill close by?</summary>
        private static bool Climbs(float high)
        {
            var (run, you) = On(Block(0, 12, 6, 20, high));
            you.Place(new Vector3(0, 0, 0), Vector3.Zero);
            for (int i = 0; i < 240; i++)
            {
                run.Step(you.Standing);
                you.Step(new Orders { Move = Vector2.UnitY, Jump = i % 70 == 14, JumpHeld = i % 70 >= 14 && i % 70 < 60 });
                if (you.Standing != null && you.Y > high - 0.01) return true;
            }
            return false;
        }

        private static double WallRun(float high)
        {
            var (run, you) = On(Block(2, 0, 1, 90, high, true));
            you.Place(new Vector3(0.9f, 0, -44), Vector3.Zero);
            double from = double.NaN, to = 0;
            for (int i = 0; i < 300; i++)
            {
                run.Step(you.Standing);
                you.Step(new Orders { Move = Vector2.Normalize(new Vector2(0.15f, 1)), Jump = i == 40, JumpHeld = i >= 40 });
                if (you.Motor.State == RunnerState.WallRunning) { if (double.IsNaN(from)) from = you.Z; to = you.Z; }
            }
            return to - from;
        }

        [Fact]
        public void Measured()
        {
            var stand = Jump(0, 0);
            var ran = Jump(60, 0);
            var slid = Jump(60, 12);
            float ledge = 0, step = 0;
            for (float h = 0.35f; h < 5; h += 0.05f) if (Climbs(h)) ledge = h; else break;
            for (float h = 0.05f; h < 1; h += 0.05f)
            {
                var (run, you) = On(Block(0, 5, 6, 6, h));
                you.Place(Vector3.Zero, Vector3.Zero);
                for (int i = 0; i < 60; i++) { run.Step(you.Standing); you.Step(new Orders { Move = Vector2.UnitY }); }
                if (you.Y < h - 0.01) break;
                step = h;
            }
            double slide, top = 0;
            {
                var (run, you) = On();
                you.Place(new Vector3(0, 0, -40), Vector3.Zero);
                for (int i = 0; i < 60; i++) you.Step(new Orders { Move = Vector2.UnitY });
                double from = you.Z;
                you.Step(new Orders { Move = Vector2.UnitY, Slide = true });
                for (int i = 0; i < 200 && you.Motor.IsSliding; i++) { top = Math.Max(top, you.Motor.Velocity.Length()); you.Step(new Orders { Move = Vector2.UnitY, Slide = true }); }
                slide = you.Z - from;
            }
            _out.WriteLine($"standing jump {stand}\nrunning jump {ran}\nslide jump {slid}\nledge {ledge:0.00}\nstep {step:0.00}\nslide {slide:0.0} m at up to {top:0.0} m/s\nwall run {WallRun(4):0.0} {WallRun(6):0.0}");
            // What the maps rely on.
            Assert.InRange(ran.High, 1.8, 1.9);
            Assert.True(ran.Far > 5.5 && slid.Far > ran.Far && ledge > 2.7f && step > 0.24f && slide > 6 && WallRun(4) > 10);
        }
    }
}
