using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace;
using Xunit;

namespace GunTests
{
    public class HeldGunTests
    {
        private static readonly Trigger Holding = new Trigger { Held = true }, Pressing = new Trigger { Held = true, Pressed = true }, Nothing = new Trigger();
        private int _tick = 1000;

        private int Step(HeldGun gun, Trigger trigger) => gun.Step(trigger, _tick++ * CourseRun.Tick);

        private int Step(HeldGun gun, Trigger trigger, double seconds)
        {
            int fired = 0;
            for (int i = 0; i < (int)System.Math.Round(seconds * 60); i++) fired += Step(gun, trigger);
            return fired;
        }

        private static HeldGun New(string id) => new HeldGun(GunCatalog.Get(id));
        public static IEnumerable<object[]> Every => GunCatalog.All.Select(g => new object[] { g.Id });
        public static IEnumerable<object[]> Automatic => GunCatalog.All.Where(g => g.Mode == FireMode.Automatic).Select(g => new object[] { g.Id });

        [Theory, MemberData(nameof(Automatic))]
        public void Automatic_guns_fire_at_exactly_their_rate(string id)
        {
            var gun = New(id);
            gun.Load(1000);
            Step(gun, new Trigger { Aimed = true }, gun.Gun.SpinUp + 0.1);
            Assert.Equal((int)System.Math.Ceiling(gun.Gun.Rate * 10 - 1e-6), Step(gun, Holding, 10));
        }

        [Fact]
        public void Bursts_fire_three_for_one_press_and_keep_their_rate()
        {
            var gun = New("hopscotch");
            Assert.Equal(3, Step(gun, Pressing) + Step(gun, Nothing, 1));
            gun.Load(1000);
            Assert.Equal(22 * 3, Step(gun, Holding, 10));
        }

        [Fact]
        public void Holding_the_trigger_fires_a_single_shot_gun_once_and_an_early_press_counts()
        {
            var gun = New("grandad");
            Assert.Equal(1, Step(gun, Pressing) + Step(gun, Holding, 2));
            Step(gun, Pressing);
            Assert.Equal(0, Step(gun, Nothing, 0.45));
            Assert.Equal(0, Step(gun, Pressing));
            Assert.Equal(1, Step(gun, Nothing, 0.3));
        }

        [Fact]
        public void It_doesnt_save_up_shots_while_idle()
        {
            var gun = New("sewing_machine");
            Step(gun, Pressing);
            Step(gun, Nothing, 5);
            Assert.Equal(1, Step(gun, Holding));
        }

        [Theory, MemberData(nameof(Every))]
        public void It_empties_then_reloads_by_itself(string id)
        {
            var gun = New(id);
            if (gun.Gun.Endless) { Step(gun, Pressing); Assert.Equal(1, gun.Rounds); return; }
            int fired = 0;
            for (int i = 0; i < 60 * 40 && gun.Rounds > 0; i++) fired += Step(gun, i % 60 < 58 ? new Trigger { Held = true, Pressed = i % 4 == 0 } : Nothing);
            Assert.Equal(gun.Gun.Magazine, fired);
            Step(gun, Nothing, 1 / gun.Gun.Rate + 0.3);
            Assert.True(gun.Reloading > 0 || gun.Rounds > 0);
            Step(gun, Nothing, gun.Gun.ReloadTime * (gun.Gun.ReloadEach ? gun.Gun.Magazine : 1) + 0.2);
            Assert.Equal(gun.Gun.Magazine, gun.Rounds);
            Assert.Equal(0, gun.Reloading);
        }

        [Fact]
        public void Reloading_takes_its_time_and_blocks_firing()
        {
            var gun = New("foreman");
            Step(gun, Pressing);
            Step(gun, new Trigger { Reload = true });
            Assert.Equal(0, Step(gun, Holding, 1.8));
            Assert.True(gun.Reloading > 0.9f);
            Step(gun, Nothing, 0.15);
            Assert.Equal(30, gun.Rounds);
        }

        [Fact]
        public void Shells_go_in_one_by_one_and_firing_stops_it()
        {
            var gun = New("pipe_dream");
            gun.Load(1);
            Step(gun, new Trigger { Reload = true });
            Step(gun, Nothing, 0.9);
            Assert.Equal(3, gun.Rounds);
            Assert.True(gun.Reloading > 0);
            Assert.Equal(1, Step(gun, Pressing));
            Assert.Equal(2, gun.Rounds);
        }

        [Fact]
        public void No_reloading_when_the_mode_says_so()
        {
            var gun = New("peashooter");
            gun.NoReload = true;
            gun.Load(1);
            Assert.Equal(1, Step(gun, Pressing));
            Step(gun, Pressing);
            Assert.Equal("gun_dry", gun.Sound);
            Step(gun, new Trigger { Reload = true });
            Step(gun, Nothing, 5);
            Assert.Equal(0, gun.Rounds);
        }

        [Fact]
        public void The_kettle_fires_when_let_go_and_only_if_warm_enough()
        {
            var gun = New("kettle");
            Assert.Equal(0, Step(gun, Pressing, 0.1));
            Assert.Equal(0, Step(gun, Nothing));
            Step(gun, Holding, 0.5);
            Assert.InRange(gun.Charge, 0.5f, 0.65f);
            Assert.Equal(1, Step(gun, Nothing));
            Assert.InRange(gun.Power, 0.5f, 0.65f);
            Step(gun, Nothing, 1);
            Assert.Equal(0, Step(gun, Holding, 3));
            Assert.Equal(1, gun.Charge);
            Assert.Equal(1, Step(gun, Nothing));
            Assert.Equal(1, gun.Power);
        }

        [Fact]
        public void The_grinder_has_to_spin_up()
        {
            var gun = New("coffee_grinder");
            Assert.Equal(0, Step(gun, Holding, 0.65));
            Assert.True(Step(gun, Holding, 0.2) > 0);
            Step(gun, new Trigger { Aimed = true }, 1);
            Assert.Equal(1, gun.Spin);
            Step(gun, Nothing, 2);
            Assert.Equal(0, gun.Spin);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(0.5f)]
        [InlineData(1f)]
        [InlineData(1.5f)]
        public void Recoil_that_is_held_down_stays_down(float share)
        {
            var arena = FootRace.Tests.MatchTests.Begun("pistols", 1);
            var you = arena.You;
            you.Arm(GunCatalog.Get("foreman"));
            FootRace.Tests.MatchTests.Run(arena, 0.5);
            float start = you.Pitch = 0.2f;
            float Look() => you.Pitch + you.Held.Kick.X * Eyes.Rad;
            var was = you.Held.Kick;
            for (int i = 0; i < 90; i++)
            {
                arena.Step(default, new Trigger { Held = true });
                you.Turn((you.Held.Kick.Y - was.Y) * -share * Eyes.Rad, (you.Held.Kick.X - was.X) * share * Eyes.Rad);
                was = you.Held.Kick;
            }
            float held = Look(), last = held, most = 0, lowest = held;
            for (int i = 0; i < 90; i++)
            {
                arena.Step();
                most = System.Math.Max(most, System.Math.Abs(Look() - last));
                lowest = System.Math.Min(lowest, last = Look());
            }
            // Left alone it comes back to where it began, and held down it stays where it was held. It never sinks below that, or jumps.
            Assert.Equal(Vector2.Zero, you.Held.Kick);
            float right = System.Math.Min(start, held);
            Assert.InRange((last - right) / Eyes.Rad, -0.2f, 0.4f);
            Assert.True(lowest > right - 0.2f * Eyes.Rad);
            Assert.True(most < 1 * Eyes.Rad, $"{most / Eyes.Rad} degrees in one tick");
        }

        [Theory, MemberData(nameof(Every))]
        public void Recoil_and_spread_settle_back(string id)
        {
            var gun = New(id);
            Step(gun, Nothing);
            float still = gun.Spread;
            float most = 0;
            for (int i = 0; i < 130; i++)
            {
                Step(gun, new Trigger { Held = i % 80 < 75, Pressed = i % 5 == 0 });
                most = System.Math.Max(most, gun.Kick.Length());
            }
            Assert.True(most > 0.2f);
            Step(gun, Nothing, 2);
            Assert.Equal(Vector2.Zero, gun.Kick);
            Assert.Equal(still, gun.Spread, 4);
        }

        [Fact]
        public void The_recoil_pattern_is_the_same_every_time_and_aiming_calms_it()
        {
            Vector2[] Spray(bool aimed)
            {
                var gun = New("foreman");
                return Enumerable.Range(0, 90).Select(_ => { Step(gun, new Trigger { Held = true, Aimed = aimed }); return gun.Kick; }).ToArray();
            }
            var hip = Spray(false);
            Assert.Equal(hip, Spray(false));
            Assert.InRange(hip.Max(k => k.X), 4.5f, 5.3f);
            Assert.InRange(Spray(true).Max(k => k.X), 3.5f, 4.2f);
        }

        [Fact]
        public void Spraying_moving_and_jumping_widen_the_aim()
        {
            var gun = New("sewing_machine");
            Step(gun, new Trigger { Aimed = true });
            float aimed = gun.Spread;
            Step(gun, Nothing);
            float still = gun.Spread;
            Step(gun, new Trigger { Pace = 0.5f }, 1);
            float walking = gun.Spread;
            Step(gun, new Trigger { Pace = 1 }, 1);
            float running = gun.Spread;
            Step(gun, new Trigger { InAir = true }, 1);
            Assert.True(aimed < still && still < walking && walking < running && running < gun.Spread);
            Step(gun, new Trigger { Low = true }, 2);
            Assert.True(gun.Spread < still);
            Step(gun, Holding, 1);
            Assert.True(gun.Spread > still + 1);
        }

        [Fact]
        public void The_circle_shrinks_smoothly_when_they_stop()
        {
            var gun = New("foreman");
            Step(gun, new Trigger { Pace = 1 }, 1);
            float before = gun.Spread, running = before;
            for (int i = 0; i < 20; i++)
            {
                Step(gun, Nothing);
                Assert.InRange(before - gun.Spread, 0.001f, 0.5f);
                before = gun.Spread;
            }
            Assert.True(before < running - 2);
        }

        [Theory, MemberData(nameof(Every))]
        public void With_the_sights_up_every_shot_goes_dead_centre(string id)
        {
            var gun = New(id);
            for (int i = 0; i < 120; i++)
            {
                Step(gun, new Trigger { Held = i % 60 < 50, Pressed = i % 6 == 0, Aimed = true, Pace = 1, InAir = i % 3 == 0 });
                Assert.Equal(gun.Gun.Pellets > 1 ? gun.Gun.AimSpread : 0, gun.Spread);
            }
        }

        /// <summary>A good chance from the hip up close, a fair one across a room when standing still, and a poor one on the run.</summary>
        [Theory, InlineData("foreman"), InlineData("peashooter"), InlineData("sewing_machine")]
        public void Hip_fire_is_a_gamble_that_standing_still_improves(string id)
        {
            float Chance(Trigger how, float metres)
            {
                var range = new GunRange(3);
                range.Stand("them", new Vector3(0, 0, metres));
                var gun = New(id);
                Step(gun, how, 1);
                int hits = 0;
                for (int i = 0; i < 600; i++)
                {
                    range.Hits.Clear();
                    range.Bullets.Fire("me", gun, new Vector3(0, 0.85f, 0), Vector3.UnitZ, new Vector3(0, 0.85f, 0), true);
                    range.Bullets.Marks.Clear();
                    if (range.Hits.Any(h => h.Target == "them")) hits++;
                }
                return hits / 600f;
            }
            Trigger still = default, running = new Trigger { Pace = 1 }, aimed = new Trigger { Aimed = true, Pace = 1 }, low = new Trigger { Low = true };
            Assert.InRange(Chance(still, 5), 0.9f, 1);
            Assert.InRange(Chance(still, 16), 0.4f, 0.8f);
            Assert.InRange(Chance(running, 16), 0.14f, 0.5f);
            Assert.True(Chance(running, 16) < Chance(still, 16) - 0.15f);
            Assert.True(Chance(low, 16) > Chance(still, 16) + 0.05f);
            Assert.Equal(1, Chance(aimed, 16));
        }
    }
}
