using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FootRace.Core;
using Xunit;

public class RivalsTests
{
    static readonly RivalSkill[] Skills = { RivalSkill.Easy, RivalSkill.Normal, RivalSkill.Hard };
    static readonly string[] Choices = { "banana", "swap", "energy_drink", "giant_fist", "first_aid_kit", "shield_bubble", "smoke_bomb", "balloons", "air_horn", "anything_else" };
    static RivalTarget Someone(double distance, double sinceHit = 99, bool ahead = false, bool last = false) =>
        new RivalTarget { Distance = distance, SinceHit = sinceHit, Ahead = ahead, Last = last };

    [Fact]
    public void BetterRivalsAreBetterAtEverything()
    {
        for (int i = 1; i < Skills.Length; i++)
        {
            var (a, b) = (Skills[i - 1], Skills[i]);
            Assert.True(b.Reaction < a.Reaction && b.Pace > a.Pace && b.Mistake < a.Mistake && b.Judge > a.Judge && b.Aim < a.Aim && b.Aggression > a.Aggression && b.Mercy < a.Mercy);
            Assert.True(b.Mistake > 0 && b.Judge < 1 && b.Pace <= 1);
        }
    }

    [Fact]
    public void LeavesPeopleAloneWhoAreTooFarOrWereJustHit()
    {
        var rng = new Rng(1);
        foreach (var skill in Skills)
        {
            Assert.Equal(-1, RivalRules.PickTarget(skill, new[] { Someone(41), Someone(5, skill.Mercy - 0.1) }, 40, rng));
            Assert.Equal(1, RivalRules.PickTarget(skill, new[] { Someone(41), Someone(5, skill.Mercy + 0.1) }, 40, rng));
            Assert.Equal(-1, RivalRules.PickTarget(skill, new RivalTarget[0], 40, rng));
        }
    }

    [Fact]
    public void SharesTheirAttentionOut()
    {
        // Three runners at the same distance, and nobody goes for the same one twice in a row for long.
        var rng = new Rng(5);
        var picked = new int[3];
        int last = -1, repeats = 0;
        for (int i = 0; i < 3000; i++)
        {
            int k = RivalRules.PickTarget(RivalSkill.Normal, Enumerable.Range(0, 3).Select(n => Someone(20, last: n == last)).ToList(), 40, rng);
            picked[k]++;
            if (k == last) repeats++;
            last = k;
        }
        Assert.All(picked, n => Assert.InRange(n, 850, 1150));
        Assert.True(repeats < 150);
    }

    [Fact]
    public void UsesPickUpsWhenTheyHelp()
    {
        var alone = new RivalSituation { Health = 100, Ahead = double.PositiveInfinity, Behind = double.PositiveInfinity, InFront = double.PositiveInfinity, Grounded = true, Clear = true };
        foreach (var id in new[] { "banana", "swap", "giant_fist", "first_aid_kit", "shield_bubble", "smoke_bomb", "balloons", "air_horn" }) Assert.False(RivalRules.WantsItem(id, alone), id);
        Assert.True(RivalRules.WantsItem("energy_drink", alone));
        var s = alone; s.Behind = 5; Assert.True(RivalRules.WantsItem("banana", s) && RivalRules.WantsItem("smoke_bomb", s));
        s = alone; s.Ahead = 60; Assert.True(RivalRules.WantsItem("swap", s));
        s.Ahead = 3; Assert.False(RivalRules.WantsItem("swap", s)); // nothing to gain
        s = alone; s.Health = 30; Assert.True(RivalRules.WantsItem("first_aid_kit", s));
        s = alone; s.Falling = true; Assert.True(RivalRules.WantsItem("balloons", s));
        s = alone; s.Behind = 25; Assert.False(RivalRules.WantsItem("banana", s));
        s.Held = 20; Assert.True(RivalRules.WantsItem("banana", s)); // tired of holding it
    }

    [Fact]
    public void ShotsMissByAboutTheirSkill()
    {
        foreach (var skill in Skills)
        {
            var rng = new Rng(9);
            var still = Enumerable.Range(0, 2000).Select(_ => Math.Abs(RivalRules.AimError(skill, 0, rng))).ToList();
            var running = Enumerable.Range(0, 2000).Select(_ => Math.Abs(RivalRules.AimError(skill, 8, rng))).ToList();
            Assert.True(running.Max() <= skill.Aim && still.Average() > skill.Aim * 0.15 && running.Average() > still.Average() * 1.4);
        }
    }

    // editor/rules-rivals.js is checked against the same file by editor/test.mjs.
    [Fact]
    public void RivalsMatchTheRecording()
    {
        var path = Repo.At("editor", "rivals-recording.txt");
        var lines = Record();
        if (Environment.GetEnvironmentVariable("UPDATE_RECORDING") == "1") File.WriteAllLines(path, lines);
        Assert.Equal(File.ReadAllLines(path), lines);
    }

    // Each line is a situation and the pick-ups they'd use in it, then four runners, who they'd pick, and how far off they'd aim.
    static List<string> Record()
    {
        var rng = new Rng(2025);
        var choose = new Rng(31);
        var lines = new List<string>();
        double Far() => rng.NextInt(6) == 0 ? double.PositiveInfinity : rng.NextInt(rng.NextInt(2) == 0 ? 30 : 160);
        string Text(double d) => double.IsInfinity(d) ? "-" : d.ToString(CultureInfo.InvariantCulture);
        for (int i = 0; i < 300; i++)
        {
            var s = new RivalSituation { Health = rng.NextInt(101), Ahead = Far(), Behind = Far(), InFront = Far(), Near = rng.NextInt(4), Grounded = rng.NextInt(3) > 0, Clear = rng.NextInt(2) == 0, Falling = rng.NextInt(3) == 0, Danger = rng.NextInt(4) == 0, Held = rng.NextInt(30) };
            var wanted = Choices.Where(id => RivalRules.WantsItem(id, s));
            var others = Enumerable.Range(0, 4).Select(_ => Someone(rng.NextInt(60), rng.NextInt(12), rng.NextInt(2) == 0, rng.NextInt(4) == 0)).ToList();
            var skill = Skills[i % 3];
            int speed = rng.NextInt(12);
            lines.Add(string.Join(" ", new[] { Text(s.Health), Text(s.Ahead), Text(s.Behind), Text(s.InFront), $"{s.Near}", Bit(s.Grounded), Bit(s.Clear), Bit(s.Falling), Bit(s.Danger), Text(s.Held), string.Join(",", wanted),
                string.Join(",", others.Select(o => $"{o.Distance}:{o.SinceHit}:{Bit(o.Ahead)}:{Bit(o.Last)}")), $"{RivalRules.PickTarget(skill, others, 45, choose)}", $"{speed}", RivalRules.AimError(skill, speed, choose).ToString("0.000000", CultureInfo.InvariantCulture) }));
        }
        return lines;
    }
    static string Bit(bool b) => b ? "1" : "0";
}
