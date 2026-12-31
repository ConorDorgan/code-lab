using System;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Tests
{
    /// <summary>The rubber chicken everyone carries, and what it and a ledge do to the gun.</summary>
    public class SmackTests
    {
        private static readonly Trigger Smack = new Trigger { Smack = true };

        /// <summary>The player and one other, this far apart and looking at each other.</summary>
        private static (Arena, Fighter You, Fighter Other) FaceToFace(float apart, string mode = "free_for_all")
        {
            var arena = MatchTests.Begun(mode, 1);
            var (you, other) = (arena.You, arena.Fighters[1]);
            Meet(you, other, apart);
            return (arena, you, other);
        }

        private static void Meet(Fighter you, Fighter other, float apart)
        {
            you.Body.Place(new Vector3(0, 0, 0), Vector3.Zero);
            other.Body.Place(new Vector3(0, 0, apart), Vector3.Zero);
            other.SafeUntil = 0;
            (you.Yaw, you.Pitch) = Eyes.Towards(other.Middle - you.Eye);
        }

        [Fact]
        public void It_lands_a_moment_after_the_press_and_two_knock_someone_out()
        {
            var (arena, you, other) = FaceToFace(1.4f);
            arena.Step(default, Smack);
            Assert.Equal(1, you.Smacks);
            Assert.Equal(100, other.Health);
            MatchTests.Run(arena, 0.2);
            Assert.Equal(45, other.Health, 0);
            Assert.True(other.Position.Z > 1.6f, "it didn't push them");
            MatchTests.Run(arena, 0.6);
            Meet(you, other, 1.4f);
            arena.Step(default, Smack);
            MatchTests.Run(arena, 0.2);
            Assert.False(other.IsAlive);
            Assert.Same(GunCatalog.Smacker, other.LostToGun);
            Assert.Equal(1, you.Kills);
        }

        [Fact]
        public void It_only_reaches_so_far()
        {
            var (arena, _, other) = FaceToFace(5);
            arena.Step(default, Smack);
            MatchTests.Run(arena, 0.5);
            Assert.Equal(100, other.Health);
        }

        [Fact]
        public void Pressing_all_the_time_is_no_faster_than_the_swing()
        {
            var (arena, you, _) = FaceToFace(10);
            for (int i = 0; i < 120; i++) arena.Step(default, Smack);
            Assert.InRange(you.Smacks, 3, 4);
        }

        [Fact]
        public void The_gun_waits_for_it_and_a_reload_starts_again()
        {
            var (arena, you, _) = FaceToFace(10);
            you.Arm(GunCatalog.Get("foreman"));
            for (int i = 0; i < 30; i++) arena.Step(default, new Trigger { Held = true });
            arena.Step(default, new Trigger { Reload = true });
            Assert.True(you.Held.Reloading > 0);
            arena.Step(default, Smack);
            Assert.Equal(0, you.Held.Reloading);
            int shots = you.Held.Shots;
            for (int i = 0; i < 38; i++) arena.Step(new Orders { Aim = true }, new Trigger { Held = true, Pressed = true });
            Assert.Equal((shots, 0f), (you.Held.Shots, you.Aimed));
            for (int i = 0; i < 15; i++) arena.Step(default, new Trigger { Held = true });
            Assert.True(you.Held.Shots > shots);
        }

        [Fact]
        public void Nobody_shoots_with_both_hands_on_a_ledge()
        {
            var arena = MatchTests.Begun("free_for_all", 1, map => map.Boxes.Add(new ArenaBox { Top = new Vector3(0, 3.1f, 5), Width = 6, Length = 4, Height = 3.1f, Look = "crate" }));
            var you = arena.You;
            you.Arm(GunCatalog.Get("foreman"));
            you.Body.Place(new Vector3(0, 0, 2.3f), Vector3.Zero);
            you.Yaw = you.Pitch = 0;
            int held = 0;
            for (int i = 0; i < 180 && you.Position.Y < 3.05f; i++)
            {
                int shots = you.Held.Shots;
                arena.Step(new Orders { Move = Vector2.UnitY, Jump = i == 0, JumpHeld = true }, new Trigger { Held = true });
                if (!you.HandsFull) continue;
                held++;
                if (held > 1) Assert.Equal(shots, you.Held.Shots);
                Assert.Equal((3.1f, 3f), (you.Body.LedgeAt.Y, you.Body.LedgeAt.Z));
            }
            Assert.True(held > 20, $"only {held} ticks on the ledge");
            Assert.True(you.Position.Y >= 3.05f);
        }

        [Fact]
        public void It_costs_a_gun_in_gun_game_and_nobody_is_handed_one()
        {
            var (arena, you, other) = FaceToFace(1.4f, "gun_game");
            other.Score = other.Rung = 3;
            MatchTests.Hit(arena, you, other, gun: GunCatalog.Smacker);
            Assert.Equal((2, 1), (other.Rung, you.Rung));
            Assert.DoesNotContain(GunCatalog.Smacker, GunCatalog.All);
            Assert.DoesNotContain(GunCatalog.Smacker, ArenaGuns.Where(g => g.Kind == GunKind.Melee));
        }

        [Fact]
        public void Bots_use_it()
        {
            int smacks = 0;
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var arena = new Arena(ArenaMaps.All[0], ArenaModes.Get("free_for_all"), 6, 1, new Show(), seed, false);
                MatchTests.Run(arena, 90);
                smacks += arena.Fighters.Sum(f => f.Smacks);
            }
            Assert.InRange(smacks, 5, 400);
        }
    }
}
