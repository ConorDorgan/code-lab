using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    /// <summary>The limp body in Jolt itself. The library is only here for Windows.</summary>
    public class TumbleTests
    {
        private const float Tick = 1 / 60f;
        private readonly ITestOutputHelper _say;
        public TumbleTests(ITestOutputHelper say) => _say = say;

        // The runner's joints, from art/scripts/runner.py.
        private static readonly Dictionary<string, Vector3> Joints = new Dictionary<string, Vector3>
        {
            ["Hips"] = new Vector3(0, 0.5f, 0), ["Chest"] = new Vector3(0, 0.78f, 0), ["Head"] = new Vector3(0, 0.98f, 0),
            ["UpperArm.L"] = new Vector3(0.225f, 0.9f, 0), ["LowerArm.L"] = new Vector3(0.375f, 0.75f, 0), ["Hand.L"] = new Vector3(0.515f, 0.61f, 0),
            ["UpperLeg.L"] = new Vector3(0.115f, 0.5f, 0), ["LowerLeg.L"] = new Vector3(0.125f, 0.3f, 0.005f), ["Foot.L"] = new Vector3(0.13f, 0.1f, -0.01f)
        };

        private static Pose3 Rest(string bone)
        {
            var at = Joints[bone.Replace(".R", ".L")];
            return new Pose3(bone.EndsWith(".R") ? new Vector3(-at.X, at.Y, at.Z) : at, Quaternion.Identity);
        }

        private static int Bone(string name) => ((List<string>)new List<string>(LimpBody.Bones)).IndexOf(name);

        [Theory]
        [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5)]
        public void FallsOverHoldsTogetherAndBendsTheRightWay(int turn)
        {
            if (!OperatingSystem.IsWindows()) return;
            using var world = new JoltWorld(25);
            world.AddBox(new Vector3(0, -0.7f, 0), new Vector3(60, 1.4f, 60));
            var skeleton = new LimpBody.Skeleton(Rest);
            float angle = turn * (float)Math.PI / 3;
            var push = new Vector3((float)Math.Cos(angle) * 11, 5, (float)Math.Sin(angle) * 11);
            using var body = new LimpBody(world, skeleton, Rest, push, push, 0);
            var feet = Vector3.Zero;
            var v = push;
            float apart = 0, wrongKnee = 0, wrongElbow = 0, sideways = 0, away = 0, ms = 0, low = 9;
            for (int i = 0; i < 90; i++)
            {
                bool air = feet.Y > 0 || v.Y > 0;
                if (air) v.Y -= 25 * Tick;
                else v *= Math.Max(0, v.Length() - LimpRules.Drag * Tick) / Math.Max(0.01f, v.Length());
                feet += v * Tick;
                if (feet.Y <= 0 && v.Y <= 0) { feet.Y = 0; v = LimpRules.OffGround(v); }
                var clock = Stopwatch.StartNew();
                body.Follow(feet, v, air, Tick);
                world.Step(Tick);
                body.Read();
                ms += (float)clock.Elapsed.TotalMilliseconds;
                foreach (string side in new[] { ".L", ".R" })
                    foreach (var (parent, child) in new[] { ("UpperLeg", "LowerLeg"), ("UpperArm", "LowerArm") })
                    {
                        Pose3 a = body.Bone(Bone(parent + side), 1), b = body.Bone(Bone(child + side), 1);
                        var joint = Rest(child + side).Position;
                        apart = Math.Max(apart, (a.Out(joint - Rest(parent + side).Position) - b.Position).Length());
                        // The far end of the lower limb, seen from the upper one: knees go back, elbows forward.
                        string end = child == "LowerLeg" ? "Foot" : "Hand";
                        var seen = a.In(b.Out(Rest(end + side).Position - joint));
                        float z = seen.Z;
                        if (child == "LowerLeg") sideways = Math.Max(sideways, Math.Abs(seen.X - (Rest(end + side).Position - Rest(parent + side).Position).X));
                        if (child == "LowerLeg") wrongKnee = Math.Max(wrongKnee, z); else wrongElbow = Math.Max(wrongElbow, -z);
                    }
                var hips = body.Bone(0, 1).Position;
                away = Math.Max(away, new Vector2(hips.X - feet.X, hips.Z - feet.Z).Length());
                for (int j = 0; j < LimpBody.Bones.Count; j++) low = Math.Min(low, body.Bone(j, 1).Position.Y);
            }
            float height = body.Bone(0, 1).Position.Y, head = body.Bone(2, 1).Position.Y;
            _say.WriteLine($"hips {height:0.00} m up, head {head:0.00}, joints {apart * 100:0.0} cm apart, knee {wrongKnee * 100:0} cm and elbow {wrongElbow * 100:0} cm wrong, knee {sideways * 100:0} cm sideways, {away:0.00} m from the runner, lowest {low:0.00}, {ms / 90:0.00} ms a step");
            Assert.InRange(height, 0.05f, 0.4f);
            Assert.True(head < 0.6f && low > -0.05f);
            Assert.True(apart < 0.06f, $"{apart}");
            Assert.True(wrongKnee < 0.1f && wrongElbow < 0.1f, $"knee {wrongKnee}, elbow {wrongElbow}");
            Assert.True(sideways < 0.08f, $"{sideways}");
            Assert.True(away < 0.8f, $"{away}");
        }

        [Fact]
        public void FrozenBodiesHangInTheAir()
        {
            if (!OperatingSystem.IsWindows()) return;
            using var world = new JoltWorld(25);
            using var body = new LimpBody(world, new LimpBody.Skeleton(Rest), Rest, Vector3.UnitY * 5, Vector3.UnitX * 11, 0);
            for (int i = 0; i < 10; i++) { body.Follow(Vector3.UnitY, Vector3.Zero, true, Tick); world.Step(Tick); body.Read(); }
            var at = body.Bone(2, 1).Position;
            for (int i = 0; i < 60; i++) { body.Hold(); world.Step(Tick); }
            Assert.Equal(at, body.Bone(2, 1).Position);
            body.Follow(Vector3.UnitY, Vector3.Zero, true, Tick);
            world.Step(Tick);
            body.Read();
            Assert.True((at - body.Bone(2, 1).Position).Length() < 0.1f); // carries on from there
        }

        [Fact]
        public void BodiesComeAndGoWithoutLeaving()
        {
            if (!OperatingSystem.IsWindows()) return;
            for (int w = 0; w < 5; w++)
            {
                using var world = new JoltWorld(25);
                uint slab = world.AddBox(Vector3.Zero, Vector3.One);
                var skeleton = new LimpBody.Skeleton(Rest);
                for (int i = 0; i < 40; i++)
                {
                    using var body = new LimpBody(world, skeleton, Rest, Vector3.UnitY, Vector3.UnitX, (uint)i);
                    world.Move(slab, Vector3.UnitX * i * 0.1f, Tick);
                    world.Step(Tick);
                }
                Assert.Equal(1, world.Count);
            }
        }
    }
}
