using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using FootRace;
using Xunit;

public class ReloadTests
{
    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path);
    private static string Read(string path) => File.ReadAllText(Path.Combine(Here(), "../../..", path));
    private static readonly GunDef[] Guns = GunCatalog.All.Where(g => !g.Endless).ToArray();

    [Fact]
    public void EveryGunHasItsOwnAndItTakesAsLongAsTheRulesSay() => Assert.All(Guns, g =>
    {
        var script = Reload.Of(g.Id);
        Assert.True(script != null, g.Id);
        Assert.Equal(g.ReloadTime, script.Time, 3);
        Assert.InRange(script.After, 0.3f, 1.2f);
    });

    [Fact]
    public void TheyGoInOrderAndFinishInTime() => Assert.All(Guns, g =>
    {
        var s = Reload.Of(g.Id);
        void InOrder(float[] times, string what)
        {
            for (int i = 1; i < times.Length; i++) Assert.True(times[i] > times[i - 1], $"{g.Id} {what} {times[i]}");
            Assert.True(times[^1] <= s.End + 1e-4, $"{g.Id} {what} ends at {times[^1]}");
        }
        InOrder(s.Keys.Select(k => k.When).ToArray(), "gun");
        InOrder(s.Hands.Select(k => k.When).ToArray(), "hand");
        foreach (var t in s.Tracks) InOrder(t.Keys.Select(k => k.When).ToArray(), t.Part);
        foreach (var p in s.Props.Where(p => p.Keys.Length > 0)) InOrder(p.Keys.Select(k => k.When).ToArray(), p.Model);
        Assert.Equal(default, s.Keys[^1].At);
        Assert.Equal(default, s.Keys[^1].Turn);
        Assert.All(s.Cues, c => Assert.InRange(c.When, 0, s.End));
        Assert.All(s.Toys, t => Assert.True(t.From < t.To && t.To <= s.End, $"{g.Id} {t.Part}"));
        if (s.TwirlFrom < 99) Assert.True(s.TwirlFrom >= s.Time - 0.05f && s.TwirlTo < s.End, g.Id); // it's all shown off after the work is done
    });

    [Fact]
    public void EveryPartEndsUpWhereItBelongs() => Assert.All(Guns, g =>
    {
        var s = Reload.Of(g.Id);
        foreach (var t in s.Tracks)
        {
            var last = t.Keys[^1];
            Assert.True(last.At == default && last.Turn.X % 360 == 0 && last.Turn.Y % 360 == 0 && last.Turn.Z % 360 == 0, $"{g.Id} {t.Part}");
        }
        foreach (var t in s.Toys.Where(t => t.How == Inspect.Way.Spin)) Assert.True((t.Turn.X + t.Turn.Y + t.Turn.Z) % 360 == 0 && t.By == default, $"{g.Id} {t.Part}");
        Assert.All(s.Gone, x => Assert.True(x.From < x.To && x.To <= s.Time, g.Id));
    });

    [Fact]
    public void GunsForTwoHandsGetTheirLeftHandBack() =>
        Assert.All(Guns, g => Assert.Equal(g.TwoHanded ? Reload.On.Hold : Reload.On.View, Reload.Of(g.Id).Hands[^1].What));

    [Fact]
    public void WhatTheyUseIsThere()
    {
        string made = Read("art/scripts/guns.py"), mix = Read("unity/Assets/Scripts/Arena/Guns/GunSounds.cs");
        foreach (var gun in Guns)
        {
            var s = Reload.Of(gun.Id);
            string line = Regex.Match(made, $"return gun\\(\"{gun.Model}\".*").Value;
            var parts = s.Tracks.Select(t => t.Part).Concat(s.Toys.Select(t => t.Part)).Concat(s.Hands.Select(h => h.Part)).Concat(s.Drops.Select(d => d.Part)).Concat(s.Drops.Select(d => d.From)).Concat(s.Gone.Select(x => x.Part));
            foreach (string part in parts.Where(p => p != null)) Assert.Contains($" {part}=(", line);
            foreach (string model in s.Props.Select(p => p.Model).Concat(s.Drops.Select(d => d.Model)).Where(m => m != null)) Assert.True(File.Exists(Path.Combine(Here(), "../../../unity/Assets/models/guns", model + ".fbx")), model);
            foreach (string sound in s.Cues.Select(c => c.Sound)) Assert.Contains($"\"{sound}\"", mix);
        }
    }

    [Fact]
    public void HearingTheHandsInsteadChangesNothingElse()
    {
        HeldGun loud = new HeldGun(GunCatalog.Get("foreman")), quiet = new HeldGun(GunCatalog.Get("foreman")) { QuietReload = true };
        loud.Load(3);
        quiet.Load(3);
        bool heard = false;
        for (int i = 0; i < 200; i++)
        {
            var trigger = new Trigger { Reload = i == 0 };
            loud.Step(trigger, i * CourseRun.Tick);
            quiet.Step(trigger, i * CourseRun.Tick);
            heard |= loud.Sound != null;
            Assert.Null(quiet.Sound);
            Assert.Equal(loud.Reloading, quiet.Reloading);
            Assert.Equal(loud.Rounds, quiet.Rounds);
        }
        Assert.True(heard);
        Assert.Equal(30, quiet.Rounds);
    }
}
