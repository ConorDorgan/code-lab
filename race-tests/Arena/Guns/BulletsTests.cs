using System;
using System.Linq;
using System.Numerics;
using FootRace;
using Xunit;

namespace GunTests
{
    public class BulletsTests
    {
        private static readonly Vector3 Eye = new Vector3(0, 0.8f, 0), Ahead = Vector3.UnitZ;

        [Fact]
        public void Damage_falls_off_with_distance()
        {
            var gun = GunCatalog.Get("foreman");
            Assert.Equal(16, gun.DamageAt(10));
            Assert.Equal(16 * 0.65f, gun.DamageAt(80), 3);
            Assert.InRange(gun.DamageAt(40), 16 * 0.65f, 16);

            var near = new GunRange();
            near.Stand("them", new Vector3(0, 0, 10));
            near.Shoot("foreman", Eye, Ahead);
            var far = new GunRange();
            far.Stand("them", new Vector3(0, 0, 70));
            far.Shoot("foreman", Eye, new Vector3(0, 0, 1));
            Assert.Equal(16, near.Hits.Single().Damage, 3);
            Assert.InRange(far.DamageTo("them"), 0, 10.5f);
        }

        [Fact]
        public void Head_shots_go_by_height()
        {
            var body = new GunRange();
            body.Stand("them", new Vector3(0, 0, 8));
            body.Shoot("woodpecker", Eye, Ahead);
            var head = new GunRange();
            head.Stand("them", new Vector3(0, 0, 8));
            head.Shoot("woodpecker", new Vector3(0, 1.25f, 0), Ahead);
            Assert.False(body.Hits.Single().Head);
            Assert.True(head.Hits.Single().Head);
            Assert.Equal(35 * 1.6f, head.Hits.Single().Damage, 2);
            var over = new GunRange();
            over.Stand("them", new Vector3(0, 0, 8));
            over.Shoot("woodpecker", new Vector3(0, 1.6f, 0), Ahead);
            Assert.Empty(over.Hits);
        }

        [Fact]
        public void The_first_in_line_is_hit_and_safe_people_and_yourself_arent()
        {
            var range = new GunRange();
            range.Stand("me", Vector3.Zero);
            range.Stand("far", new Vector3(0, 0, 12));
            range.Stand("safe", new Vector3(0, 0, 4)).Safe = true;
            range.Stand("near", new Vector3(0, 0, 8));
            range.Shoot("woodpecker", Eye, Ahead);
            Assert.Equal("near", range.Hits.Single().Target);
        }

        [Fact]
        public void Cover_stops_shots_even_when_only_the_camera_sees_past_it()
        {
            var wall = new GunRange().Box(new Vector3(-5, 0, 5), new Vector3(5, 3, 6));
            wall.Stand("them", new Vector3(0, 0, 8));
            wall.Shoot("woodpecker", Eye, Ahead);
            Assert.Empty(wall.Hits);

            // The camera over their shoulder sees past the post, and they, to the right of it, don't.
            var post = new GunRange().Box(new Vector3(0.15f, 0, 1.5f), new Vector3(0.6f, 3, 2));
            post.Stand("them", new Vector3(0, 0, 10));
            post.Shoot("woodpecker", Eye, Ahead, new Vector3(0.5f, 0.9f, 0.5f));
            Assert.Empty(post.Hits);
            post.Shoot("woodpecker", Eye, Ahead, new Vector3(-0.3f, 0.9f, 0.5f));
            Assert.Single(post.Hits);
        }

        /// <summary>The barrel is under the sights and to the right of them, but that's only for show.</summary>
        [Theory]
        [InlineData("woodpecker")]
        [InlineData("stapler")]
        [InlineData("special_delivery")]
        public void Shots_go_exactly_where_the_sights_say_past_cover_that_hides_the_barrel(string gun)
        {
            foreach (var (from, to) in new[] { (new Vector3(-5, 0, 0.6f), new Vector3(5, Eye.Y - 0.02f, 1.2f)), (new Vector3(0.02f, 0, 0.6f), new Vector3(5, 3, 1.2f)) })
            {
                var range = new GunRange().Box(from, to); // a low wall, then the edge of a tall one
                range.Stand("them", new Vector3(-0.3f, 0, 8));
                range.Shoot(gun, Eye, Ahead);
                if (range.Bullets.Flying.Count > 0) Assert.Equal(Ahead, Vector3.Normalize(range.Bullets.Flying[0].Way));
                range.Run(1);
                Assert.Contains(range.Hits, h => h.Target == "them" && h.Damage > 0);
            }
        }

        [Fact]
        public void A_barrel_poking_through_a_wall_still_hits_the_wall()
        {
            var range = new GunRange().Box(new Vector3(-5, 0, 0.3f), new Vector3(5, 3, 0.5f));
            range.Stand("them", new Vector3(0, 0, 3));
            foreach (var gun in new[] { "woodpecker", "stapler", "disc_jockey" })
                range.Shoot(gun, Eye, Ahead, Eye);
            range.Run(0.5);
            Assert.Empty(range.Hits);
        }

        [Fact]
        public void From_behind_the_camera_shoots_past_the_runner()
        {
            var range = new GunRange().Box(new Vector3(-1, 0, -3), new Vector3(1, 3, -2.5f));
            range.Stand("them", new Vector3(0, 0, 10));
            range.Shoot("woodpecker", new Vector3(0, 0.9f, -4), Ahead, new Vector3(0.3f, 0.8f, 0.5f));
            Assert.Single(range.Hits);
        }

        [Fact]
        public void A_shotgun_reports_one_hit_for_all_its_pellets()
        {
            var range = new GunRange();
            range.Stand("them", new Vector3(0, 0, 2));
            range.Shoot("pipe_dream", Eye, Ahead);
            var hit = Assert.Single(range.Hits);
            Assert.Equal(81, hit.Damage, 2);
            Assert.Equal(4, new Vector2(hit.Push.X, hit.Push.Z).Length(), 2);

            var far = new GunRange();
            far.Stand("them", new Vector3(0, 0, 16));
            far.Shoot("pipe_dream", Eye, Ahead);
            Assert.True(far.Hits.Count <= 1);
            Assert.True(far.DamageTo("them") < 45);
        }

        [Fact]
        public void The_twins_push_whoever_fires_them()
        {
            var range = new GunRange();
            range.Shoot("terrible_twins", Eye, -Vector3.UnitY);
            var hit = Assert.Single(range.Hits);
            Assert.Equal("me", hit.Target);
            Assert.Equal(0, hit.Damage);
            Assert.True(hit.Push.Y > 4);
        }

        [Fact]
        public void Pellets_spread_over_a_disc_not_a_square()
        {
            var range = new GunRange().Box(new Vector3(-50, -50, 10), new Vector3(50, 50, 11));
            var held = new HeldGun(GunCatalog.Get("terrible_twins"));
            held.Step(default, 0);
            for (int i = 0; i < 10; i++) range.Bullets.Fire("me", held, Vector3.Zero, Ahead, new Vector3(0, 0, 0.1f), true);
            var ends = range.Bullets.Marks.Where(m => m.Kind == MarkKind.Trail).Select(m => new Vector2(m.To.X, m.To.Y).Length()).ToList();
            float most = 10 * (float)Math.Tan(held.Spread * Math.PI / 180);
            Assert.True(ends.Count > 100);
            Assert.All(ends, e => Assert.True(e <= most * 1.01f));
            Assert.InRange(ends.Count(e => e < most * 0.7071f) / (float)ends.Count, 0.38f, 0.62f); // half the area, half the pellets
        }

        [Fact]
        public void Blasts_fade_with_distance_and_need_a_clear_line()
        {
            var range = new GunRange().Floor().Box(new Vector3(-3, 0, 11.2f), new Vector3(3, 3, 11.4f)).Box(new Vector3(-10, 0, 10), new Vector3(-1.9f, 0.01f, 10.01f));
            range.Stand("near", new Vector3(0.9f, 0, 9));
            range.Stand("edge", new Vector3(3.6f, 0, 9.4f));
            range.Stand("hidden", new Vector3(0, 0, 12.2f));
            range.Stand("far", new Vector3(0, 0, 2));
            range.Shoot("special_delivery", new Vector3(0, 2.2f, 5), new Vector3(0, -2.2f, 5));
            range.Run(1);
            Assert.True(range.DamageTo("near") > range.DamageTo("edge") && range.DamageTo("edge") > 20);
            Assert.Equal(0, range.DamageTo("hidden"));
            Assert.Equal(0, range.DamageTo("far"));
            Assert.All(range.Hits, h => Assert.True(h.Blast));
        }

        [Fact]
        public void A_rocket_at_your_feet_throws_you_up_and_hurts_less()
        {
            var range = new GunRange().Floor();
            range.Stand("me", Vector3.Zero);
            range.Shoot("special_delivery", new Vector3(0, 1.35f, 0), new Vector3(0, -1, 0.05f));
            range.Run(0.5);
            var hit = Assert.Single(range.Hits);
            Assert.InRange(hit.Damage, 15, 32);
            Assert.True(hit.Push.Y > 11);
        }

        [Fact]
        public void Rockets_hit_someone_once_for_everything()
        {
            var range = new GunRange().Floor();
            range.Stand("them", new Vector3(0, 0, 15));
            range.Shoot("special_delivery", Eye, Ahead);
            range.Run(1);
            Assert.Equal(85, Assert.Single(range.Hits).Damage);
            Assert.Empty(range.Bullets.Flying);
        }

        [Fact]
        public void Bank_shots_bounce_and_hit_harder()
        {
            var range = new GunRange().Box(new Vector3(-50, -10, 10), new Vector3(50, 10, 11));
            range.Stand("behind", new Vector3(0, 0, -4));
            range.Shoot("bank_shot", new Vector3(0, 0.9f, 0), Ahead);
            range.Run(1);
            Assert.Equal(30 * 1.35f, Assert.Single(range.Hits).Damage, 2);
            Assert.Contains("gun_bounce", range.Heard);
        }

        [Fact]
        public void Discs_stop_bouncing_in_the_end_and_never_leave_the_room()
        {
            var range = new GunRange().Box(new Vector3(-6, 0, 5), new Vector3(6, 3, 6)).Box(new Vector3(-6, 0, -6), new Vector3(6, 3, -5))
                .Box(new Vector3(5, 0, -6), new Vector3(6, 3, 6)).Box(new Vector3(-6, 0, -6), new Vector3(-5, 3, 6));
            range.Shoot("disc_jockey", Eye, new Vector3(0.7f, 0, 1));
            for (int i = 0; i < 200; i++)
            {
                range.Run(1 / 60.0);
                foreach (var b in range.Bullets.Flying) Assert.True(Math.Abs(b.At.X) <= 5 && Math.Abs(b.At.Z) <= 5);
            }
            Assert.Empty(range.Bullets.Flying);
            Assert.Equal(6, range.Bullets.Marks.Count(m => m.Kind == MarkKind.Bounce));
        }

        [Fact]
        public void Pinballs_drop_bounce_and_go_off()
        {
            var range = new GunRange().Floor();
            range.Shoot("pinball", Eye, new Vector3(0, 0.3f, 1));
            range.Run(3);
            Assert.Contains(range.Bullets.Marks, m => m.Kind == MarkKind.Bounce);
            Assert.Single(range.Bullets.Marks, m => m.Kind == MarkKind.Blast);
            Assert.Empty(range.Bullets.Flying);
        }

        [Fact]
        public void Staples_stick_harmlessly_for_a_while()
        {
            var range = new GunRange().Box(new Vector3(-5, 0, 5), new Vector3(5, 3, 6));
            range.Shoot("stapler", Eye, Ahead);
            range.Run(0.3);
            Assert.True(Assert.Single(range.Bullets.Flying).Stuck);
            range.Stand("them", new Vector3(0, 0, 4.8f));
            range.Run(0.5);
            Assert.Empty(range.Hits);
            range.Run(2);
            Assert.Empty(range.Bullets.Flying);
        }

        [Fact]
        public void The_hook_pulls_and_the_kipper_reaches_only_so_far()
        {
            var range = new GunRange();
            range.Stand("them", new Vector3(0, 0, 10));
            range.Shoot("captains_hook", Eye, Ahead);
            range.Run(0.5);
            Assert.True(Assert.Single(range.Hits).Push.Z < -5);
            range.Hits.Clear();
            range.Shoot("wet_kipper", Eye, Ahead);
            Assert.Empty(range.Hits);
            range.Stand("close", new Vector3(0.6f, 0, 1.8f));
            range.Shoot("wet_kipper", Eye, Ahead);
            Assert.Equal("close", Assert.Single(range.Hits).Target);
        }

        [Fact]
        public void Clearing_from_inside_a_hit_is_safe_and_bolts_are_used_again()
        {
            var range = new GunRange();
            for (int i = 0; i < 200; i++) range.Shoot("disc_jockey", Eye, Ahead);
            Assert.True(range.Bullets.Flying.Count <= 140);
            range.Bullets.Clear();
            Assert.Empty(range.Bullets.Flying);
            var held = new HeldGun(GunCatalog.Get("bubble_trouble"));
            for (int i = 0; i < 200; i++) { range.Bullets.Fire("me", held, Eye, Ahead, Eye, true); range.Run(0.05); range.Bullets.Marks.Clear(); }
            range.Heard.Capacity = 4000;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++) { range.Bullets.Fire("me", held, Eye, Ahead, Eye, true); for (int k = 0; k < 3; k++) { range.Ticks++; range.Bullets.Step(); } range.Bullets.Marks.Clear(); }
            Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 2000);
        }
    }
}
