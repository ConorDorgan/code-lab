using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>
    /// One run of a course: the player, the dogs, dummies to practise on, pick-ups and weapons. Ticks 60 times a second.
    /// Nothing in this folder uses Unity, so a host can run it and it can be tested without the editor.
    /// </summary>
    public sealed class Race
    {
        internal const double BoxReach = 1.6;

        public readonly Course Course;
        public readonly CourseRun Run;
        public readonly RunnerBody You;
        public readonly DogYard Dogs;
        public readonly List<Dummy> Dummies;
        public readonly Aim Aim;
        public readonly Hands Hands;
        public readonly Pickups Pickups;
        public readonly Powers Powers;
        public readonly Shots Shots;
        public readonly Lassos Lassos;
        public readonly Show Show;
        public readonly Rng Rng;
        public readonly RaceRules Rules;
        /// <summary>What the player swings, for how it sounds.</summary>
        public Club Club = Club.All[0];

        /// <summary>Everyone else's runners in an online race.</summary>
        public readonly List<Ghost> Ghosts;
        /// <summary>The link to them, or null when playing alone.</summary>
        public readonly OnlineRace Net;

        /// <summary>The other runners, everyone else who can be hit, and with the player.</summary>
        public readonly List<Racer> Others, Everyone, All;
        /// <summary>Online, seconds until the start.</summary>
        public double StartsIn => Net == null ? 0 : Math.Max(0, Net.Countdown - Run.Time);

        /// <summary>Seconds since the runner first moved.</summary>
        public float Clock { get; private set; }
        public bool Started { get; private set; }

        public Race(Course course, CharacterStats stats, Show show, ulong seed, RaceRules rules = null, OnlineRace net = null)
        {
            Rules = rules ?? new RaceRules();
            Course = course;
            Show = show;
            Rng = new Rng(seed);
            Run = new CourseRun(course);
            Run.Crumbled += b => SoundAt("platform_crumble", new Vector3((float)b.X, (float)b.Y, (float)b.Z), 32, 0.85f);
            Run.Shattered += b => SoundAt("glass_break", new Vector3((float)b.X, (float)b.Y, (float)b.Z), 45, 1);
            if (!Rules.Boxes)
                foreach (var b in Run.Blocks) b.BoxBack = double.PositiveInfinity;
            You = new RunnerBody(Run, stats, show);
            Dogs = new DogYard(Run, Rules.Dogs);
            Dummies = Run.Blocks.Skip(1).Where(b => b.Plan.IsCheckpoint && Rules.Dummies && net == null).Select((b, i) => new Dummy($"dummy {i}", b)).ToList();
            Net = net;
            Ghosts = net?.Enter(this) ?? new List<Ghost>();
            Others = Dummies.Concat<Racer>(Ghosts).ToList();
            Everyone = Others.Concat(Dogs.Bodies).ToList();
            All = Everyone.Prepend(You).ToList();
            Hands = new Hands(this);
            Pickups = new Pickups(this);
            Powers = new Powers(this);
            Shots = new Shots(this);
            Lassos = new Lassos(this);
            Aim = new Aim(this);
        }

        /// <summary>The way the player looks along the ground.</summary>
        public Flat Looking => new Flat(Aim.Ahead.X, Aim.Ahead.Z);

        public Racer Find(string id) => All.First(r => r.Body.PlayerId == id);

        /// <summary>Everyone the player could aim at, so not through smoke.</summary>
        public IEnumerable<Racer> Seen()
        {
            var eye = WeaponRules.Middle(You.Body);
            return Everyone.Where(r => !r.Gone && Run.Time >= r.Body.ImmuneUntil && !Pickups.Hides(eye, WeaponRules.Middle(r.Body)));
        }

        /// <summary>How far apart two places are along the ground.</summary>
        public static double Apart(Vector3 a, Vector3 b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        /// <summary>Things far away from the player attenuate smoothly, pan in stereo, and go silent past range.</summary>
        public void SoundAt(string name, Vector3 where, double range = 50, float intensity = 1f)
        {
            if (Apart(where, You.Position) < range) Show.SoundAt(name, where, (float)range, intensity);
        }

        private const double TrapsHeard = 18; // metres: near enough to need to know, as they never stop

        private const double PassLead = 0.12, SwingLead = 0.3; // seconds into their sounds that an arm or a hammer goes by

        /// <summary>Each of the traps near the player is heard as it strikes. The ones that never stop are in HazardLoops.</summary>
        private void TrapSounds()
        {
            foreach (var b in Run.Blocks)
            {
                if (b.Kind == PlatformKind.Hammer && Math.Abs(b.Z - You.Z) < TrapsHeard
                    && Hazards.HammerSwing(Run.Time + SwingLead, b.Phase, b.Plan.Width) * Hazards.HammerSwing(Run.Time + SwingLead - CourseRun.Tick, b.Phase, b.Plan.Width) <= 0) SoundAt("hammer_swing", b.Plan.Top + Vector3.UnitY * 2, TrapsHeard);
                if (b.Dangers.Count == 0 || Math.Abs(b.Z - You.Z) > b.Length / 2 + TrapsHeard) continue;
                foreach (var t in b.Dangers)
                {
                    if (t.Kind == TrapKind.Sweeper)
                    {
                        if (Passes(b, t) is Vector3 by) SoundAt("trap_sweep", by, 10);
                        continue;
                    }
                    string sound = t.Kind switch
                    {
                        TrapKind.Stomper => "trap_stomp", TrapKind.Spikes => "trap_spikes", TrapKind.Flame => "trap_flame", TrapKind.Cannon => "trap_cannon",
                        TrapKind.Geyser => "trap_geyser", TrapKind.Ram => "trap_ram", _ => null
                    };
                    double late = t.Kind == TrapKind.Stomper ? Traps.StompFalls : 0; // heard as it lands
                    if (sound != null && Traps.Phase(t, Run.Time - late) < Traps.Phase(t, Run.Time - late - CourseRun.Tick)) SoundAt(sound, b.Plan.Top + t.At, TrapsHeard);
                }
            }
        }

        /// <summary>Where a sweeper's arm is, at the moment it's about to go by the player.</summary>
        private Vector3? Passes(Block b, TrapDef t)
        {
            double x = You.X - b.X - t.At.X, z = You.Z - b.Z - t.At.Z, far = Math.Sqrt(x * x + z * z), to = Math.Atan2(z, x), now = Run.Time + PassLead;
            if (far > t.A + 5) return null;
            for (int i = 0; i < (int)t.B; i++)
            {
                double a = Math.IEEERemainder(Traps.ArmAngle(t, now, i) - to, 2 * Math.PI), before = Math.IEEERemainder(Traps.ArmAngle(t, now - CourseRun.Tick, i) - to, 2 * Math.PI);
                if (a * before > 0 || Math.Abs(a) > 1) continue;
                double reach = Math.Min(far, t.A) / Math.Max(far, 0.1);
                return new Vector3((float)(b.X + t.At.X + x * reach), (float)b.Y + t.At.Y, (float)(b.Z + t.At.Z + z * reach));
            }
            return null;
        }

        public void Step(Orders orders)
        {
            if (StartsIn > 0) orders = default;
            if (orders.Switch) Hands.Switch();
            // The use button throws the lasso when there's nothing in hand.
            bool lasso = orders.Lasso || orders.Use && Hands.IsEmpty;
            if (orders.Use && !lasso) Hands.Use();
            if (Net != null) Started = StartsIn <= 0;
            if (Started && !You.Done) Clock += (float)CourseRun.Tick;
            Net?.Before();
            Run.Step(You.Standing, Net == null ? null : Ghosts.Select(g => g.Standing).Where(b => b != null).ToList());
            TrapSounds();
            Aim.Step(orders.Aim);
            Hands.Step(orders.UseHeld);
            foreach (var d in Dummies) d.Step();
            Dogs.Step(You, Show);
            Pickups.Step();
            Powers.Step();
            Shots.Step();
            Lassos.Step(lasso);

            You.AimSpeed = Aim.Speed;
            You.Sight = Aim.Active || Hands.Drawn > 0 ? Looking : (Flat?)null;
            if (orders.Shove && You.CanShove)
            {
                You.Face(Looking);
                You.Swing();
                Net?.Swung();
                SoundAt("smack_whoosh", You.Position, 25);
            }
            if (You.Lands())
            {
                You.Face(Looking);
                Powers.Bat();
                Shots.Shove(You);
            }
            if (orders.Hook && You.HasHook) ThrowHook();
            if (!You.Done && Net == null) Started |= orders.Move != Flat.Zero || You.HookedTo != null || You.IsRiding;
            You.Step(orders);
            if (You.Motor.TakeBounce()) Bounce();
            if (!You.Gone && !You.IsRiding) Run.Tread(You.Position);
            foreach (var g in Ghosts)
                if (!g.Gone && !g.IsRiding) Run.Tread(g.Position);
            if (!You.Gone) OpenBoxes();
            Net?.After();
        }

        /// <summary>Joins the race this many seconds in, at the last checkpoint before where they were, or done if they'd finished.</summary>
        public void Rejoin(double time, Vector3? at, float? finished)
        {
            Run.Skip(time);
            Started = StartsIn <= 0;
            Clock = finished ?? (float)Math.Max(0, Run.Time - (Net?.Countdown ?? 0));
            if (at is Vector3 place)
            {
                You.Place(place, Vector3.Zero);
                You.Restart();
            }
            if (finished != null) You.EndHere();
        }

        private void ThrowHook()
        {
            if (You.ThrowHook(Looking)) Net?.Hooked(You.HookedTo.Value);
            else if (You.HookBack <= 0 && !You.Gone) Show.Sound("empty_click");
        }

        /// <summary>The player landed on their Trampoline Butt, which throws whoever is close.</summary>
        private void Bounce()
        {
            Show.Sound("balloon_up");
            Show.Ring(You.Position, SpringRules.LaunchRadius);
            Net?.Bounced();
            foreach (var hit in SpringRules.Launch(You.Body, Everyone.Where(r => !r.Gone).Select(r => r.Body), Run.Time)) Find(hit.TargetId).Take(hit);
        }

        private void OpenBoxes()
        {
            foreach (var b in Run.Blocks)
            {
                if (!b.HasBox) continue;
                double x = You.X - b.X, y = You.Y - b.Y, z = You.Z - b.Z;
                if (x * x + y * y + z * z >= BoxReach * BoxReach) continue;
                // The host can leave nothing to give, or only a kit that a healthy runner couldn't use.
                if (!(Loot.Roll(Rng, Powers.Behind, You.Health.Current, Rules.Items) is ItemDef item)) continue;
                b.BoxBack = Rules.BoxGap;
                Show.Sound("pickup");
                Hands.Give(item);
            }
        }
    }
}
