using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using FootRace;
using Xunit;

public class InspectTests
{
    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path);

    [Fact]
    public void EveryGunHasItsOwn() => Assert.All(GunCatalog.All, g => Assert.True(Inspect.HasOwn(g.Id), g.Id));

    [Fact]
    public void TheyGoInOrderAndFinishInTime()
    {
        foreach (var gun in GunCatalog.All.Select(g => g.Id).Append(null))
        {
            var look = Inspect.Of(gun);
            Assert.InRange(look.Time, 2.5f, 5);
            for (int i = 1; i < look.Keys.Length; i++) Assert.True(look.Keys[i].When > look.Keys[i - 1].When, gun);
            Assert.True(look.Keys.Last().When < look.Time, gun);
            foreach (var t in look.Toys) Assert.True(t.From < t.To && t.To < look.Time, $"{gun} {t.Part}");
            foreach (var t in look.Touches) Assert.True(t.From < t.To && t.To < look.Time, gun);
            if (look.Throw < 99) Assert.True(look.Throw < look.Catch && look.Catch < look.Time - 0.3f, gun);
            // A two-handed gun's left hand can't be in two places.
            if (gun != null && GunCatalog.Get(gun).TwoHanded) Assert.All(look.Touches, t => Assert.True(t.From >= look.Free && t.To <= look.Holds, gun));
        }
    }

    [Fact]
    public void WhateverSpinsEndsUpWhereItBegan()
    {
        foreach (var gun in GunCatalog.All)
            foreach (var t in Inspect.Of(gun.Id).Toys.Where(t => t.How == Inspect.Way.Spin))
                Assert.True((t.Turn.X + t.Turn.Y + t.Turn.Z) % 360 == 0 && t.By == default, $"{gun.Id} {t.Part}");
    }

    [Fact]
    public void ThePartsAreOnTheGuns()
    {
        string made = File.ReadAllText(Path.Combine(Here(), "../../../art/scripts/guns.py"));
        foreach (var gun in GunCatalog.All)
        {
            string line = Regex.Match(made, $"return gun\\(\"{gun.Model}\".*").Value;
            var look = Inspect.Of(gun.Id);
            foreach (string part in look.Toys.Select(t => t.Part).Concat(look.Touches.Select(t => t.Part)).Where(p => p != null)) Assert.Contains($" {part}=(", line);
        }
    }

    [Fact]
    public void TheirSoundsAreInTheMix()
    {
        string mix = File.ReadAllText(Path.Combine(Here(), "../../../unity/Assets/Scripts/Arena/Guns/GunSounds.cs"));
        Assert.All(GunCatalog.All.SelectMany(g => Inspect.Of(g.Id).Toys).Where(t => t.Sound != null), t => Assert.Contains($"\"{t.Sound}\"", mix));
    }
}
