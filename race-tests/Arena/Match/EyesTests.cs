using System;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>First person: where the eyes are, what's under the crosshair, sensitivity, and what bots can see.</summary>
    public class EyesTests
    {
        private static void Near(Vector3 want, Vector3 got, float within = 1e-3f) => Assert.True(Vector3.Distance(want, got) < within, $"wanted {want}, got {got}");

        [Fact]
        public void Yaw_and_pitch_point_the_right_way()
        {
            Near(Vector3.UnitZ, Eyes.Way(0, 0));
            Near(Vector3.UnitX, Eyes.Way(MathF.PI / 2, 0));
            Near(Vector3.UnitY, Eyes.Way(0.7f, MathF.PI / 2));
            var (yaw, pitch) = Eyes.Towards(Eyes.Way(-2.1f, 0.6f));
            Assert.Equal(-2.1f, yaw, 3);
            Assert.Equal(0.6f, pitch, 3);
            Assert.True(Eyes.Way(0, 0, new Vector2(2, 3)).Y > 0 && Eyes.Way(0, 0, new Vector2(2, 3)).X > 0, "recoil goes up and to the right");
        }

        [Fact]
        public void The_view_setting_goes_across_a_wide_screen()
        {
            float up = Eyes.Vertical(95);
            Assert.InRange(up, 62.5f, 64.5f);
            double across = 2 * Math.Atan(Math.Tan(up * Math.PI / 360) * 16 / 9) * 180 / Math.PI;
            Assert.Equal(95, across, 2);
        }

        [Fact]
        public void The_crosshair_crosses_the_screen_as_fast_with_sights_up()
        {
            float view = Eyes.Vertical(95), zoomed = Eyes.Zoomed(view, 4);
            float share = Eyes.TurnShare(view, zoomed);
            Assert.Equal(0.25f, share, 4);
            // The same small turn of the mouse moves something in the middle by the same share of the screen.
            double hip = Math.Tan(0.01) / Math.Tan(view * Math.PI / 360), up = Math.Tan(0.01 * share) / Math.Tan(zoomed * Math.PI / 360);
            Assert.Equal(1, up / hip, 2);
        }

        [Fact]
        public void The_player_can_look_nearly_straight_up_and_down_and_no_further()
        {
            var arena = MatchTests.Begun("pistols");
            arena.Aim.Turn(0, -10);
            Assert.Equal(Eyes.MostPitch, arena.You.Pitch, 4);
            arena.Aim.Turn(0, 20);
            Assert.Equal(-Eyes.MostPitch, arena.You.Pitch, 4);
            arena.Aim.FirstPerson = false;
            Assert.True(arena.You.Pitch > -1.3f);
        }

        [Fact]
        public void The_eyes_are_never_in_a_wall_or_a_ceiling()
        {
            foreach (var map in ArenaMaps.All)
            {
                var arena = new Arena(map, ArenaModes.Get("teams"), 7, 1, new Show(), 21);
                var you = arena.You;
                you.Bot = null;
                var bots = arena.Fighters.Skip(1).ToList();
                for (int i = 0; i < 3600; i++)
                {
                    arena.Step();
                    foreach (var f in bots)
                    {
                        if (!f.IsAlive) continue;
                        var eye = f.Eye;
                        foreach (var b in map.Boxes)
                            Assert.False(eye.X > b.Low.X && eye.X < b.High.X && eye.Y > b.Low.Y && eye.Y < b.High.Y && eye.Z > b.Low.Z && eye.Z < b.High.Z, $"{map.Id}: eyes at {eye} are inside a {b.Look}");
                    }
                }
            }
        }

        [Fact]
        public void What_is_under_the_crosshair_is_what_gets_hit_in_both_views()
        {
            foreach (bool first in new[] { true, false })
            {
                var arena = MatchTests.Begun("snipers", 1);
                var (you, bot) = (arena.You, arena.Fighters[1]);
                arena.Aim.FirstPerson = first;
                you.Body.Place(new Vector3(-3, 0, -12), Vector3.Zero);
                bot.Body.Place(new Vector3(4, 0, 8), Vector3.Zero);
                for (int i = 0; i < 60; i++)
                {
                    arena.Aim.Follow(you.Position, 1 / 60f, i == 0);
                    var (eye, _) = arena.Aim.Ray();
                    (you.Yaw, you.Pitch) = Eyes.Towards(bot.Middle - eye);
                    arena.Step(new Orders { Aim = true });
                }
                var ray = arena.Aim.Ray();
                float far = Vector3.Dot(bot.Middle - ray.Eye, ray.Way);
                Near(bot.Middle, ray.Eye + ray.Way * far, 0.05f);
                for (int i = 0; i < 80 && you.Held.Shots == 0; i++) arena.Step(new Orders { Aim = true }, new Trigger { Pressed = i == 0, Held = i < 50 });
                MatchTests.Run(arena, 0.5);
                Assert.True(!bot.IsAlive || bot.Health < 100, first ? "missed in first person" : "missed in third person");
            }
        }

        [Fact]
        public void The_view_glides_over_steps_dips_in_slides_and_settles()
        {
            var arena = MatchTests.Begun("pistols", 1);
            var head = new Head();
            var body = arena.You.Body;
            head.Follow(body, body.Position, 0, 1 / 60f, true);
            head.Follow(body, body.Position + Vector3.UnitY * 0.28f, 0, 1 / 60f, false);
            Assert.InRange(head.Up, Eyes.Up - 0.28f, Eyes.Up - 0.18f); // the eyes haven't jumped with the feet
            for (int i = 0; i < 90; i++) head.Follow(body, body.Position + Vector3.UnitY * 0.28f, 0, 1 / 60f, false);
            Assert.Equal(Eyes.Up, head.Up, 2);

            for (int i = 0; i < 60; i++) arena.Step(new Orders { Move = -Vector2.Normalize(new Vector2(body.Position.X, body.Position.Z)) });
            float least = 9;
            for (int i = 0; i < 40; i++)
            {
                arena.Step(new Orders { Move = Vector2.Normalize(new Vector2(body.Velocity.X, body.Velocity.Z)), Slide = true });
                head.Follow(body, body.Position, 0, 1 / 60f, i == 0);
                least = Math.Min(least, head.Up);
            }
            Assert.InRange(least, 0.7f, 1);
        }

        [Fact]
        public void The_same_dip_at_any_frame_rate()
        {
            float Lowest(int rate)
            {
                var arena = MatchTests.Begun("pistols", 1);
                var body = arena.You.Body;
                body.Place(new Vector3(0, 7, 0), Vector3.Zero);
                var head = new Head();
                head.Follow(body, body.Position, 0, 1f / rate, true);
                float least = 9;
                for (int i = 0; i < 180; i++)
                {
                    arena.Step();
                    for (int j = 0; j < rate / 60; j++) head.Follow(body, body.Position, 0, 1f / rate, false);
                    least = Math.Min(least, head.Up);
                }
                return least;
            }
            Assert.True(Lowest(60) < Eyes.Up - 0.02f);
            Assert.Equal(Lowest(60), Lowest(240), 1);
        }

        [Fact]
        public void The_courses_can_be_run_in_first_person_too()
        {
            var race = new Race(CourseBuilder.Build(1, 1, 1, new[] { SectionText.Parse(System.IO.File.ReadAllText("sections.txt"))[0] }), CharacterStats.From(Array.Empty<UpgradeDef>()), new Show(), 1);
            var aim = race.Aim;
            aim.Turn(0.3f, 0.1f);
            aim.Follow(race.You.Position, 1 / 60f, true);
            var before = aim.View(race.You.Position).Way;
            aim.FirstPerson = true;
            var (eye, way) = aim.View(race.You.Position);
            Near(before, way);
            Near(race.You.Position + Vector3.UnitY * Eyes.Up, eye, 0.05f);
            aim.Turn(0, 9);
            Assert.True(aim.View(race.You.Position).Way.Y < -0.99f);
            aim.FirstPerson = false;
            Assert.True(aim.Pitch < 1.3f);
        }

        // ---------- What bots can see ----------

        private static Arena Facing(Action<ArenaMap> with)
        {
            var arena = new Arena(MatchTests.Flat(with), ArenaModes.Get("pistols"), 1, 2, new Show(), 5);
            var (you, bot) = (arena.You, arena.Fighters[1]);
            you.Body.Place(new Vector3(0, 0, 6), Vector3.Zero);
            bot.Body.Place(new Vector3(0, 0, -6), Vector3.Zero);
            bot.Yaw = bot.Pitch = 0;
            return arena;
        }

        [Fact]
        public void A_bot_cannot_see_through_a_wall_or_behind_itself()
        {
            var open = Facing(null);
            var bot = open.Fighters[1];
            Assert.True(bot.Bot.CanSee(open.You));
            bot.Yaw = MathF.PI;
            Assert.False(bot.Bot.CanSee(open.You));
            var walled = Facing(m => m.Boxes.Add(new ArenaBox { Top = new Vector3(0, 6, 0), Width = 40, Length = 0.5f, Height = 6, Look = "wall" }));
            Assert.False(walled.Fighters[1].Bot.CanSee(walled.You));
        }

        [Fact]
        public void A_bot_with_a_wall_in_the_way_never_fires()
        {
            var arena = Facing(m => m.Boxes.Add(new ArenaBox { Top = new Vector3(0, 9, 0), Width = 40, Length = 0.5f, Height = 9, Look = "wall" }));
            MatchTests.Run(arena, 30);
            if (Vector3.Distance(arena.You.Position, new Vector3(0, 0, 6)) > 1) return;
            Assert.Equal(0, arena.Fighters[1].Held.Shots);
        }

        [Fact]
        public void A_bot_takes_a_moment_before_its_first_shot_and_then_hits()
        {
            for (int skill = 0; skill < 3; skill++)
            {
                double least = 99;
                for (ulong seed = 1; seed < 12; seed++)
                {
                    var arena = new Arena(MatchTests.Flat(), ArenaModes.Get("pistols"), 1, skill, new Show(), seed);
                    var (you, bot) = (arena.You, arena.Fighters[1]);
                    MatchTests.Run(arena, Arena.CountIn + 0.05);
                    you.SafeUntil = 0;
                    you.Body.Place(new Vector3(0, 0, 5), Vector3.Zero);
                    bot.Body.Place(new Vector3(0, 0, -5), Vector3.Zero);
                    bot.Bot.Reset();
                    bot.Yaw = bot.Pitch = 0;
                    double from = arena.Time;
                    while (bot.Held.Shots == 0 && arena.Time < from + 6) arena.Step();
                    least = Math.Min(least, arena.Time - from);
                    MatchTests.Run(arena, 12);
                    Assert.True(you.Deaths > 0 || you.Health < 100, $"skill {skill} never hit someone standing still");
                }
                Assert.InRange(least, 0.24, 1.2);
            }
        }
    }
}
