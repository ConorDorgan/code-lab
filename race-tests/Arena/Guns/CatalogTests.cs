using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using FootRace;
using Xunit;

namespace GunTests
{
    public class CatalogTests
    {
        private static string Root([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", ".."));
        private static string Assets => Path.Combine(Root(), "unity", "Assets");
        private static readonly string[] OtherSounds =
            { "gun_dry", "gun_charge", "gun_spin_up", "gun_bounce", "gun_thunk", "gun_blast", "gun_blast_small", "gun_bubble_pop", "smack_squeak" };

        [Fact]
        public void Every_gun_has_its_own_id_and_name_and_everything_it_needs()
        {
            Assert.Equal(GunCatalog.Everything.Count, GunCatalog.Everything.Select(g => g.Id).Distinct().Count());
            Assert.Equal(GunCatalog.Everything.Count, GunCatalog.Everything.Select(g => g.Name).Distinct().Count());
            foreach (var g in GunCatalog.Everything)
            {
                Assert.Matches("^[a-z]+(_[a-z]+)*$", g.Id);
                Assert.False(string.IsNullOrEmpty(g.Blurb));
                Assert.Same(g, GunCatalog.Get(g.Id));
                foreach (var model in new[] { g.Model, g.Bolt }.Where(m => m != null))
                    Assert.True(File.Exists(Path.Combine(Assets, "models", "guns", model + ".fbx")), $"No model for {model}");
            }
            Assert.True(GunCatalog.All.Count(g => g.Kind == GunKind.Pistol) >= 4);
        }

        [Fact]
        public void Every_sound_exists_and_is_in_the_mix()
        {
            string table = File.ReadAllText(Path.Combine(Assets, "Scripts", "Arena", "Guns", "GunSounds.cs"));
            var sounds = GunCatalog.Everything.SelectMany(g => new[] { g.ShotSound, g.ReloadSound, g.ReadySound }).Where(s => s != null).Concat(OtherSounds).Distinct();
            foreach (string s in sounds)
            {
                Assert.True(File.Exists(Path.Combine(Assets, "sounds", s + ".wav")), $"No sound called {s}");
                Assert.Contains($"[\"{s}\"]", table);
            }
        }

        [Fact]
        public void Everything_to_hit_people_with_has_a_model_a_sound_and_a_picture()
        {
            string table = File.ReadAllText(Path.Combine(Assets, "Scripts", "Arena", "Guns", "GunSounds.cs"));
            var picks = Style.All(StylePart.Melee);
            Assert.Equal(picks.Count, Club.All.Count);
            Assert.Equal(picks.Count, Club.All.Select(c => c.Name).Distinct().Count());
            for (int i = 0; i < picks.Count; i++)
            {
                var club = Club.Of(default(Style).With(StylePart.Melee, i));
                Assert.Contains(picks[i].Name, club.Name);
                Assert.True(File.Exists(Path.Combine(Assets, "models", "guns", club.Gun.Model + ".fbx")), $"No model for {club.Name}");
                Assert.True(File.Exists(Path.Combine(Assets, "sounds", club.Hit + ".wav")), $"No sound for {club.Name}");
                Assert.True(File.Exists(Path.Combine(Assets, "icons", "looks", picks[i].Piece + ".png")), $"No picture of {club.Name}");
                Assert.Contains($"[\"{club.Hit}\"]", table);
                Assert.Equal(GunCatalog.Smacker.Damage, club.Gun.Damage);
            }
            Assert.Equal("rubber_chicken", GunCatalog.Smacker.Model); // still the chicken's own
        }

        [Fact]
        public void The_ladder_ends_with_the_fish_and_has_no_repeats()
        {
            Assert.Equal("wet_kipper", GunCatalog.Ladder.Last());
            Assert.Equal(GunCatalog.Ladder.Count, GunCatalog.Ladder.Distinct().Count());
            foreach (string id in GunCatalog.Ladder) GunCatalog.Get(id);
        }

        /// <summary>Seconds from pulling the trigger until 100 health is gone, over many tries: steady aim, sights up, at the middle of the body or head.</summary>
        private static double TimeToKill(GunDef gun, float metres, bool head)
        {
            const int tries = 40;
            var times = new List<double>();
            for (int n = 0; n < tries; n++)
            {
                var range = new GunRange((ulong)n + 1);
                range.Stand("them", new Vector3(0, 0, metres));
                var held = new HeldGun(gun);
                var eye = new Vector3(0, 1.35f, 0);
                var barrel = eye + new Vector3(0.15f, -0.15f, 0.5f);
                double start = -1, done = double.PositiveInfinity;
                for (int i = 0; i < 60 * 8; i++)
                {
                    range.Ticks++;
                    // Kettles are let go when full. Guns that spin up count from pulling the trigger.
                    bool held_ = gun.Mode != FireMode.Charge || held.Charge < 1;
                    var trigger = new Trigger { Held = held_, Pressed = i % 3 == 0 && gun.Mode != FireMode.Charge, Aimed = true };
                    if (start < 0) start = range.Time;
                    var at = new Vector3(0, head ? 1.27f : 0.75f, metres);
                    if (gun.Speed > 0) { float t = metres / gun.Speed; at.Y += gun.Gravity * t * t / 2; } // allowing for the drop
                    int shots = held.Step(trigger, range.Time);
                    for (int s = 0; s < shots; s++) range.Bullets.Fire("me", held, eye, at - eye, barrel, true);
                    range.Bullets.Step();
                    if (range.DamageTo("them") >= 99.9f) { done = range.Time - start; break; }
                }
                times.Add(done);
            }
            times.Sort();
            return times[tries / 2];
        }

        private static string Seconds(double t) => t > 6 ? "-" : t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        [Fact]
        public void Ordinary_guns_win_in_about_half_a_second_to_just_over_one()
        {
            var table = new StringBuilder("| Gun | 2 m | 8 m | 16 m | 30 m | Head shots, 8 m |\n|---|---|---|---|---|---|\n");
            var wrong = new List<string>();
            foreach (var g in GunCatalog.All)
            {
                var body = new[] { 2f, 8, 16, 30 }.Select(d => TimeToKill(g, d, false)).ToArray();
                table.Append($"| {g.Name} | {string.Join(" | ", body.Select(Seconds))} | {Seconds(TimeToKill(g, 8, true))} |\n");
                bool special = g.Kind == GunKind.Sniper && g.Scope || g.Kind == GunKind.Launcher || g.Kind == GunKind.Heavy || g.Mode == FireMode.Charge || g.Id == "terrible_twins" || g.Id == "captains_hook";
                double best = body.Min();
                if (!special && (best < 0.45 || best > 1.2)) wrong.Add($"{g.Id} {best:0.00}");
            }
            string doc = Path.Combine(Root(), "docs", "ARENA_GUNS.md"), text = File.ReadAllText(doc).Replace("\r\n", "\n");
            string now = Regex.Replace(text, "(?<=<!-- times -->\n).*?(?=<!-- end -->)", table.ToString(), RegexOptions.Singleline);
            if (Environment.GetEnvironmentVariable("UPDATE_GUN_TIMES") == "1") File.WriteAllText(doc, now);
            else Assert.True(text == now, "docs/ARENA_GUNS.md is out of date. Run this test with UPDATE_GUN_TIMES=1.");
            Assert.True(wrong.Count == 0, string.Join(", ", wrong));
        }
    }
}
