using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using FootRace.Core;
using Xunit;

public class WeaponsTests
{
    const float Dt = 1 / 60f;
    static ShoveBody Body(string id, float x, float y, float z) =>
        new() { PlayerId = id, Position = new Vector3(x, y, z), Stats = CharacterStats.From(Array.Empty<UpgradeDef>()) };
    static readonly Func<Vector3, Vector3, bool> Open = (_, _) => true;

    static ShoveHit? Shoot(string weapon, ShoveBody shooter, Vector3 aimAt, bool aimed, Rng rng, double now, params ShoveBody[] others)
    {
        var shot = WeaponRules.Fire(shooter, WeaponCatalog.Get(weapon), aimAt, aimed, others, rng, now);
        if (shot.Instant) return WeaponRules.FindHit(shot, others, now, now);
        for (double t = now; t < shot.EndsAt; t += Dt)
            if (WeaponRules.FindHit(shot, others, t, t + Dt) is { } hit) return hit;
        return null;
    }

    [Fact]
    public void EveryWeaponIsAPickUpAndMakesSense() => Assert.All(WeaponCatalog.All, w =>
    {
        Assert.Contains(ItemCatalog.All, i => i.Id == w.Id);
        Assert.True(w.Ammo > 0 && w.Cooldown > 0 && w.Damage > 0 && w.Range > 0 && w.Zoom >= 1, w.Id);
        Assert.InRange(w.AimSpeed, 0.1f, 1);
        Assert.True(w.AimedSpread <= w.HipSpread, w.Id);
        Assert.True(w.Immunity <= w.Cooldown || !w.Rapid, w.Id); // or its own shots would be wasted
    });

    [Fact]
    public void ShotsRunOutAndNeedTimeBetweenThem()
    {
        var pistol = new HeldWeapon(WeaponCatalog.Get("pistol"));
        Assert.True(pistol.TryUse(0));
        Assert.False(pistol.TryUse(0.1));
        for (int i = 1; i < 8; i++) Assert.True(pistol.TryUse(i));
        Assert.False(pistol.TryUse(99));
    }

    [Theory]
    [InlineData("pistol", 25)]
    [InlineData("sniper", 60)]
    public void AimingIsFarMoreAccurateThanTheHip(string weapon, float distance)
    {
        var rng = new Rng(5);
        int Hits(bool aimed) => Enumerable.Range(0, 400).Count(_ =>
            Shoot(weapon, Body("me", 0, 0, 0), new Vector3(0, 0.75f, distance), aimed, rng, 0, Body("you", 0, 0, distance)) != null);
        Assert.Equal(400, Hits(true));
        Assert.InRange(Hits(false), 1, 200);
    }

    [Fact]
    public void PistolShotsAllHurtButOnlySomePush()
    {
        var target = Body("you", 0, 0, 10);
        var hits = Enumerable.Range(0, 8).Select(i => Shoot("pistol", Body("me", 0, 0, 0), new Vector3(0, 0.75f, 10), true, new Rng(1), i * 0.25, target)).ToList();
        Assert.All(hits, h => Assert.Equal(12, h!.Value.Damage));
        Assert.Equal(2, hits.Count(h => h!.Value.Knockback.Length() > 0)); // over two seconds
        Assert.True(hits.Sum(h => h!.Value.Damage) < Health.Max); // one pistol can't finish someone on full health
    }

    [Fact]
    public void ABigHitKeepsYouSafeFromEverythingForAMoment()
    {
        var target = Body("you", 0, 0, 10);
        var aim = new Vector3(0, 0.75f, 10);
        var hit = Shoot("sniper", Body("me", 0, 0, 0), aim, true, new Rng(1), 0, target);
        Assert.Equal(60, hit!.Value.Damage);
        Assert.True(hit.Value.Knockback.Z > 15);
        Assert.Null(Shoot("pistol", Body("other", 0, 0, 0), aim, true, new Rng(1), 1, target));
        Assert.NotNull(Shoot("pistol", Body("other", 0, 0, 0), aim, true, new Rng(1), 1.6, target));
    }

    [Fact]
    public void PlatformsStopShots()
    {
        var from = new Vector3(0, 1, 0);
        var step = new Vector3(0, 0, 20);
        Assert.Equal(0.25f, WeaponRules.Cover(from, step, new Vector3(-3, -5, 5), new Vector3(3, 3, 6)), 4);
        Assert.Equal(1, WeaponRules.Cover(from, step, new Vector3(-3, -5, 5), new Vector3(3, 0.9f, 6)));
        var shot = WeaponRules.Fire(Body("me", 0, 0, 0), WeaponCatalog.Get("sniper"), new Vector3(0, 0.75f, 10), true, new ShoveBody[0], new Rng(1), 0);
        Assert.Null(WeaponRules.FindHit(shot, new[] { Body("you", 0, 0, 10) }, 0, 0, 0.02f));
        Assert.NotNull(WeaponRules.FindHit(shot, new[] { Body("you", 0, 0, 10) }, 0, 0, 0.1f));
    }

    [Fact]
    public void LocksOnToTheRunnerNearestTheCrosshairInRangeAndSight()
    {
        var w = WeaponCatalog.Get("rope_spear");
        var me = Body("me", 0, 0, 0);
        ShoveBody near = Body("near", 0.5f, 0, 15), side = Body("side", 2, 0, 15), far = Body("far", 0, 0, 40);
        var eye = new Vector3(0, 1.1f, -2);
        ShoveBody Lock(Vector3 way, ShoveBody current = null, Func<Vector3, Vector3, bool> clear = null) =>
            WeaponRules.FindLock(w, me, eye, way, new[] { side, far, near, me }, current, 5, clear ?? Open);
        Assert.Same(near, Lock(Vector3.UnitZ));
        Assert.Same(side, Lock(Vector3.UnitZ, side)); // keeps the one it has
        Assert.Null(Lock(Vector3.UnitX));
        Assert.Null(Lock(Vector3.UnitZ, side, (_, _) => false));
        near.ImmuneUntil = side.ImmuneUntil = 6;
        Assert.Null(Lock(Vector3.UnitZ));
    }

    [Fact]
    public void TheRopeDropsThemJustInFrontOfARunningThrower()
    {
        ShoveBody me = Body("me", 0, 0, 0), you = Body("you", 4, 2, 25);
        var spear = new RopeSpear(me, you);
        ShoveHit? landed = null;
        int ticks = 0;
        for (; !spear.Over && ticks < 600; ticks++)
        {
            me.Position += new Vector3(0, 0, 8 * Dt);
            landed = spear.Step(Dt, ticks * Dt, Open) ?? landed;
            if (spear.Pull is { } v) you.Position += v * Dt;
        }
        Assert.Equal(8, landed!.Value.Damage);
        Assert.Equal(RopeSpear.Phase.Arrived, spear.State);
        Assert.InRange(ticks * Dt, 1, 3);
        Assert.InRange(you.Position.Z - me.Position.Z, 1, 2.2f);
        Assert.InRange(you.Position.X, -0.5f, 0.5f);
        Assert.True(you.ImmuneUntil > ticks * Dt + 1); // can't be speared again straight away
    }

    [Fact]
    public void WallsStopTheSpearAndSnapTheRope()
    {
        ShoveBody me = Body("me", 0, 0, 0), you = Body("you", 0, 0, 25);
        bool wall = true;
        Func<Vector3, Vector3, bool> clear = (a, b) => !wall || WeaponRules.Cover(a, b - a, new Vector3(-2, -5, 10), new Vector3(2, 9, 11)) >= 1;
        var spear = new RopeSpear(me, you);
        for (int i = 0; i < 60; i++) Assert.Null(spear.Step(Dt, i * Dt, clear));
        Assert.Equal(RopeSpear.Phase.Snapped, spear.State);
        Assert.InRange(spear.Position.Z, 9, 10);

        // The wall gets in the way after it has stuck, like a sliding platform.
        spear = new RopeSpear(me, you);
        wall = false;
        for (int i = 0; i < 600 && !spear.Over; i++)
        {
            spear.Step(Dt, i * Dt, clear);
            if (spear.Pull is { } v) { wall = true; you.Position += v * Dt; }
        }
        Assert.Equal(RopeSpear.Phase.Snapped, spear.State);
        Assert.InRange(you.Position.Z, 11, 11.6f);
        Assert.Null(spear.Pull);
    }

    [Fact]
    public void AShieldTakesAShotAShoveOrASpear()
    {
        ShoveBody me = Body("me", 0, 0, 0), you = Body("you", 0, 0, 1.5f);
        var aim = new Vector3(0, 0.75f, 1.5f);
        you.Effects.Shield();
        Assert.Empty(ShoveRules.TryShove(me, new[] { you }, 0));
        Assert.Equal(0, you.Effects.Shielded);
        you.Effects.Reset();
        you.Effects.Shield();
        var hit = Shoot("sniper", me, aim, true, new Rng(1), 0, you);
        Assert.True(hit!.Value.Blocked && hit.Value.Damage == 0);
        you.Effects.Reset();
        Assert.Equal(60, Shoot("sniper", me, aim, true, new Rng(1), 0.1, you)!.Value.Damage);
        you.Effects.Shield();
        you.ImmuneUntil = 0;
        var spear = new RopeSpear(me, you);
        for (int i = 0; i < 60; i++) spear.Step(Dt, i * Dt, Open);
        Assert.Equal(RopeSpear.Phase.Snapped, spear.State);
        Assert.Equal(0, you.ImmuneUntil);
    }

    [Fact]
    public void TheRopeSnapsAfterATimeLimit()
    {
        var spear = new RopeSpear(Body("me", 0, 0, 0), Body("stuck", 0, 0, 20));
        double now = 0;
        for (; !spear.Over && now < 10; now += Dt) spear.Step(Dt, now, Open);
        Assert.Equal(RopeSpear.Phase.Snapped, spear.State);
        Assert.InRange(now, 2.5, 3.2);
    }

    // The playtest's copy, editor/rules-weapons.js, is checked against this in editor/test.mjs.
    [Fact]
    public void WeaponsMatchTheRecording()
    {
        var path = Repo.At("editor", "weapons-recording.txt");
        var lines = Record();
        if (Environment.GetEnvironmentVariable("UPDATE_RECORDING") == "1") File.WriteAllLines(path, lines);
        Assert.Equal(File.ReadAllLines(path), lines);
    }

    static List<string> Record()
    {
        string N(double v) => FormattableString.Invariant($"{(Math.Abs(v) < 0.0005 ? 0 : v):0.###}");
        string V(Vector3 v) => $"{N(v.X)} {N(v.Y)} {N(v.Z)}";
        var lines = new List<string>();
        foreach (var w in WeaponCatalog.All)
            lines.Add("weapon " + string.Join(" ", typeof(WeaponDef).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f =>
                char.ToLowerInvariant(f.Name[0]) + f.Name[1..] + "=" + f.GetValue(w) switch { float x => N(x), bool b => b ? "true" : "false", null => "null", var x => x })));

        // Shots at a runner who is roughly where they're aimed. Rolls are written down so both use the same ones.
        var rng = new Rng(99);
        float At(float lo, float hi) => (float)Math.Round(lo + rng.NextDouble() * (hi - lo), 2);
        for (int i = 0; i < 300; i++)
        {
            var w = WeaponCatalog.All[i % 3];
            var target = Body("you", At(-10, 10), At(-5, 5), At(3, 45));
            var aim = target.Position + new Vector3(At(-1, 1), At(0, 1.5f), 0);
            bool aimed = i % 2 == 0;
            ulong seed = rng.NextULong();
            var rolls = new Rng(seed);
            double a = rolls.NextDouble(), b = rolls.NextDouble();
            var shot = WeaponRules.Fire(Body("me", 0, 0, 0), w, aim, aimed, new[] { target }, new Rng(seed), 0);
            string hit = "miss";
            for (double t = 0; hit == "miss" && t <= shot.EndsAt; t += 1 / 60.0)
                if (WeaponRules.FindHit(shot, new[] { target }, t, t + 1 / 60.0) is { } h) hit = $"{N(h.Damage)} {V(h.Knockback)}";
            lines.Add(FormattableString.Invariant($"shot {w.Id} {V(target.Position)} {V(aim)} {(aimed ? 1 : 0)} {a:0.000000} {b:0.000000} {V(shot.Velocity)} {hit}"));
        }

        ShoveBody me = Body("me", 0, 0, 0), you = Body("you", -6, 3, 24);
        me.Facing = new Vector3(0.6f, 0, 0.8f);
        var spear = new RopeSpear(me, you);
        for (int i = 0; !spear.Over; i++)
        {
            me.Position += me.Facing * (6 * Dt);
            spear.Step(Dt, i * Dt, Open);
            if (spear.Pull is { } v) you.Position += v * Dt;
            lines.Add($"rope {V(me.Position)} {V(you.Position)} {V(spear.Position)} {spear.State}");
        }
        return lines;
    }
}
