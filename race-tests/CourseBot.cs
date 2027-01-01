using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using FootRace.Core;

namespace FootRace.Tests
{
    /// <summary>One step of a route: a platform to stand on or a stretch of wall to run along.</summary>
    public sealed class Spot
    {
        public int piece { get; set; }
        public int side { get; set; }
        public bool wall { get; set; }
        public double x0 { get; set; }
        public double x1 { get; set; }
        public double z0 { get; set; }
        public double z1 { get; set; }
        public double y { get; set; }
    }

    /// <summary>A careful player who follows the shortest route, from tools/playtest/bot.js.</summary>
    public sealed class CourseBot
    {
        public static readonly List<SectionDef> Library = SectionText.Parse(File.ReadAllText("sections.txt"));
        /// <summary>Somewhere gentle that isn't in the game.</summary>
        public static readonly SectionDef Practice = SectionText.Parse(File.ReadAllText("practice.txt"))[0];
        public static SectionDef Find(string course) => course == Practice.Id ? Practice : Library.First(s => s.Id == course);
        private static readonly Dictionary<string, List<Spot>> Routes = JsonSerializer.Deserialize<Dictionary<string, List<Spot>>>(File.ReadAllText("routes.json"));

        public readonly Race Race;
        public readonly List<string> Falls = new List<string>();
        public int WallRuns;
        /// <summary>After a bounce it comes back down in the same place. Once it has fallen it sometimes carries on instead, or dives so as not to bounce, as a player would try something else.</summary>
        private readonly Random _tries = new Random(1);

        private readonly List<Spot> _route;
        private int _at, _still;
        private double _onWall;
        private RunnerState _was;
        private double _rise;
        private int _plan; // 0 settles, 1 carries on, 2 dives
        private Block _under; // what a Trampoline Butt has just bounced it off

        public CourseBot(string course, CharacterStats stats, Show show = null, RaceRules rules = null)
        {
            _route = Routes[course];
            Race = new Race(CourseBuilder.Build(1, 1, 1, new[] { Library.First(s => s.Id == course) }), stats, show ?? new Show(), 1, rules);
        }

        /// <summary>Runs until the finish or for this many seconds.</summary>
        public bool Run(double limit, Action<Orders> each = null)
        {
            for (int i = 0; i < limit * 60 && !Race.You.Done; i++)
            {
                bool down = Race.You.IsDown;
                var orders = Think();
                Race.Step(orders);
                each?.Invoke(orders);
                if (Race.You.IsDown && !down) Falls.Add($"{_route[_at].piece}>{Next.piece}{(Next.wall ? "w" : "")} z{Race.You.Z:0}");
            }
            return Race.You.Done;
        }

        private Spot Next => _route[Math.Min(_at + 1, _route.Count - 1)];
        private Block Under(Spot s) => Race.Run.Blocks[s.piece + 1];
        private static double Between(double v, double a, double b) => a > b ? (a + b) / 2 : Math.Max(a, Math.Min(b, v));

        public Orders Think()
        {
            var you = Race.You;
            var m = you.Motor;
            var on = you.Standing;
            bool wall = m.State == RunnerState.WallRunning;
            if (on != null)
            {
                int j = _route.FindIndex(s => !s.wall && s.piece == on.Phase - 1);
                if (j < 0 && !Next.wall && you.Z > Next.z0 && you.Z < Next.z1 && you.X > Next.x0 && you.X < Next.x1) j = _at + 1; // on something standing on the next one
                if (j >= 0) _at = j;
            }
            else if (wall && _was != RunnerState.WallRunning)
            {
                WallRuns++;
                _onWall = 0;
                for (int j = _at; j < _route.Count; j++)
                    if (_route[j].wall && Math.Abs(_route[j].x0 - you.X) < 0.7 && you.Z >= _route[j].z0 - 1 && you.Z <= _route[j].z1 + 1) { _at = j; break; }
            }
            _was = m.State;
            _onWall += CourseRun.Tick;
            Spot next = Next, now = _route[_at];
            var to = Under(next);
            double time = Race.Run.Time, room = next.x1 - next.x0 > 9 ? 3.5 : 1.2, tx, tz;
            double slid = next.wall ? 0 : to.Kind == PlatformKind.Sliding
                ? Hazards.SlideOffset(time + (on != null ? 0.9 : Between((next.z0 + 2 - you.Z) / 8, 0, 0.9)), to.Phase, to.Plan.Width) : to.X - to.Plan.Top.X;
            if (next.wall)
            {
                tx = next.x0 + next.side * 0.3;
                tz = Math.Max(you.Z + 3, next.z0 + 2);
            }
            else
            {
                tx = Between(you.X + m.Velocity.X * 0.15, next.x0 + slid + room, next.x1 + slid - room);
                tz = Between(you.Z, next.z0 + 1.5, next.z1 - 1);
            }
            double dx = tx - you.X, dz = Math.Max(-1, Math.Min(1, tz - you.Z));
            if (to.Kind == PlatformKind.Fan || on?.Kind == PlatformKind.Fan) dx = Math.Max(-1, Math.Min(1, dx));
            else dz = tz - you.Z;
            if (on != null && next.wall)
            {
                double front = now.z1 - you.Z;
                if (front > 1) dx = Between(tx, now.x0 + slid + 0.8, now.x1 + slid - 0.8) - you.X;
                dz = Math.Abs(dx) > 0.6 && front < Math.Abs(dx) + 3 ? front < 1.5 ? -0.5 : 0 : 1;
            }
            double far = Math.Max(1, Math.Sqrt(dx * dx + dz * dz));
            var stick = new Vector2((float)(dx / far), (float)(dz / far));
            bool jump = false;
            if (next.wall && on == null) stick = new Vector2((float)Between(dx * 1.2, -0.7, 0.7), 0.7f);
            if (wall)
            {
                stick = Vector2.UnitY;
                double end = now.z1 - you.Z, ahead = next.z0 - you.Z;
                if (((next.wall ? ahead < 0.5 : ahead < 4) && _onWall > 0.25) || _onWall > 1.7 || end < 0.7)
                    jump = (next.wall ? 9 : now.side > 0 ? next.x1 - now.x0 : now.x0 - next.x0) >= 5;
            }
            if (on != null)
            {
                double nx = you.X + m.Velocity.X * 0.05, nz = you.Z + m.Velocity.Z * 0.05;
                bool step = !next.wall && next.y - on.Y > 0.3 && Math.Sqrt(Math.Pow(tx - you.X, 2) + Math.Pow(tz - you.Z, 2)) < 2.8;
                // Where the next one is right up against this one, it walks on.
                bool joined = !next.wall && next.z0 - now.z1 < 0.5 && next.y - on.Y < 0.25 && you.Z > now.z0 && Math.Abs(nx - on.X) < on.Width / 2;
                jump |= !joined && (Math.Abs(nx - on.X) > on.Width / 2 || Math.Abs(nz - on.Z) > on.Length / 2) || step;
                if (SwingAhead(on) || !next.wall && !joined && SwingAtLanding(on, to, now.z1))
                {
                    stick = Vector2.Zero;
                    jump = false;
                }
                else if (new Vector2(m.Velocity.X, m.Velocity.Z).Length() >= 3) _still = 0;
                else if (++_still > 12)
                {
                    jump = true;
                    _still = 0;
                }
            }
            jump |= m.State == RunnerState.Hanging;
            if (on == null && _rise < -9 && m.Velocity.Y > 4 && _plan == 0) _under = Race.Run.Blocks.Where(b => b.Y <= you.Y && Math.Abs(b.X - you.X) <= b.Width / 2 + 0.2 && Math.Abs(b.Z - you.Z) <= b.Length / 2 + 0.2).OrderByDescending(b => b.Y).FirstOrDefault();
            if (on != null && Falls.Count > 0) _plan = _tries.Next(3);
            bool dive = _plan == 2 && m.Stats.Has(Ability.SpringLanding) && on == null && m.Velocity.Y < -11 && you.Y - to.Y < 1.5 && you.Y > to.Y;
            if (on != null || m.State != RunnerState.Normal) _under = null;
            _rise = m.Velocity.Y;
            if (_under != null)
            {
                var back = new Vector2((float)(_under.X - you.X), (float)(_under.Z - you.Z)) - new Vector2(m.Velocity.X, m.Velocity.Z) * 0.2f;
                stick = back / Math.Max(1, back.Length());
                jump = false;
            }
            return new Orders { Move = stick, Jump = jump, JumpHeld = true, Dive = dive };
        }

        /// <summary>Whether to wait near the edge, because jumping now would mean being hit before there's time to stop on the other side.</summary>
        private bool SwingAtLanding(Block on, Block to, double edge)
        {
            double left = edge - Race.You.Z;
            if (to.Kind != PlatformKind.Hammer || on.Kind == PlatformKind.Crumbling || left < 0.5 || left > 2) return false;
            double size = Hazards.HammerScale(to.Plan.Width), reach = size + 0.6, rise = to.Y - on.Y, up = Race.You.Motor.Stats.JumpVelocity;
            double air = (up + Math.Sqrt(Math.Max(0, up * up - 2 * CharacterStats.Gravity * rise))) / CharacterStats.Gravity, speed = Race.You.Motor.Stats.MoveSpeed;
            double lands = edge + air * speed;
            if (lands < to.Z - reach - 1) return false; // room to stop and look
            for (double t = 0, z = Race.You.Z; z < to.Z + reach; t += 0.03)
            {
                z += 0.03 * Math.Min(speed, Race.You.Motor.Velocity.Z + 60 * t);
                double flying = Math.Max(0, t - left / speed), y = flying > air ? to.Y : on.Y + up * flying - CharacterStats.Gravity / 2 * flying * flying;
                var head = Hazards.HammerHead(Race.Run.Time + t, to.Phase, to.Plan.Width);
                double dx = head.X, dy = y + 0.75 - to.Y - head.Y, dz = z - to.Z;
                if (Math.Sqrt(dx * dx + dy * dy + dz * dz) < reach) return true;
            }
            return false;
        }

        /// <summary>Whether to wait just short of this platform's hammer, because running on would mean being hit.</summary>
        private bool SwingAhead(Block on)
        {
            double size = Hazards.HammerScale(on.Plan.Width), reach = size + 0.6, far = on.Z - Race.You.Z;
            if (on.Kind != PlatformKind.Hammer || far < reach + 0.1 || far > reach + 1.8) return false;
            double z = far;
            for (double t = 0; z > -reach; t += 0.03)
            {
                var head = Hazards.HammerHead(Race.Run.Time + t, on.Phase, on.Plan.Width);
                double x = Race.You.X - on.X - head.X, y = 0.75 - head.Y;
                if (Math.Sqrt(x * x + y * y + z * z) < reach) return true;
                z -= 0.03 * Math.Min(8, Race.You.Motor.Velocity.Z + 60 * t);
            }
            return false;
        }
    }
}
