using System;
using System.Numerics;
using FootRace.Core;
using Xunit;

public class HealthTests
{
    [Fact]
    public void BeingHurtSlowsYouAndRunningOutIsReportedOnce()
    {
        var h = new Health();
        Assert.Equal(1, h.SpeedFactor);
        Assert.False(h.Hurt(50));
        Assert.Equal(0.825f, h.SpeedFactor, 3);
        Assert.True(h.Hurt(80));
        Assert.False(h.Hurt(10));
        h.Heal(20);
        Assert.True(h.IsGone); // only a respawn brings you back
        h.Reset();
        Assert.Equal(Health.Max, h.Current);
    }

    [Fact]
    public void HealthComesBackAfterAWhile()
    {
        var h = new Health();
        h.Hurt(90);
        for (int i = 0; i < 5 * 60; i++) h.Tick(1 / 60f);
        Assert.Equal(10, h.Current, 2);
        for (int i = 0; i < 40 * 60; i++) h.Tick(1 / 60f);
        Assert.Equal(Health.Max, h.Current);
    }

    [Fact]
    public void SpeedFactorScalesRunning()
    {
        var motor = new RunnerMotor(CharacterStats.From(Array.Empty<UpgradeDef>())) { SpeedFactor = 0.65f };
        for (int i = 0; i < 60; i++) motor.Step(new RunnerInput { Move = Vector2.UnitY, Grounded = true }, 1 / 60f);
        Assert.Equal(8 * 0.65f, motor.Velocity.Z, 2);
    }
}
