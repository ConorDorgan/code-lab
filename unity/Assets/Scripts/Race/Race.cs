using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>
    /// One run of a course: the player, the dogs, dummies to practise on, pick-ups and weapons. Ticks 60 times a second in the same
    /// order as editor/play.js. Nothing in this folder uses Unity, so a host can run it and it can be checked against the browser.
    /// </summary>
    public sealed class Race
    {
        private const double BoxReach = 1;

        public readonly Course Course;
        public readonly CourseRun Run;
        public readonly RunnerBody You;
        public readonly DogYard Dogs;
        public readonly List<Dummy> Dummies;
        public readonly Aim Aim;
        public readonly Hands Hands;
        public readonly Pickups Pickups;
        public readonly Shots Shots;
        public readonly Show Show;
        public readonly Rng Rng;
        public readonly RaceRules Rules;

        /// <summary>Everyone else who can be hit, and with the player.</summary>
        public readonly List<Racer> Everyone, All;

        /// <summary>Seconds since the runner first moved.</summary>
        public float Clock { get; private set; }
        public bool Started { get; private set; }

        public Race(Course course, CharacterStats stats, Show show, ulong seed, RaceRules rules = null)
        {
            Rules = rules ?? new RaceRules();
            Course = course;
            Show = show;
            Rng = new Rng(seed);
            Run = new CourseRun(course);
            Run.Crumbled += () => Show.Sound("platform_crumble");
            if (!Rules.Boxes)
                foreach (var b in Run.Blocks) b.BoxBack = double.PositiveInfinity;
            You = new RunnerBody(Run, stats, show);
            Dogs = new DogYard(Run, Rules.Dogs);
            Dummies = Run.Blocks.Skip(1).Where(b => b.Plan.IsCheckpoint && Rules.Dummies).Select((b, i) => new Dummy($"dummy {i}", b)).ToList();
            Everyone = Dummies.Concat<Racer>(Dogs.Bodies).ToList();
            All = Everyone.Prepend(You).ToList();
            Hands = new Hands(this);
            Pickups = new Pickups(this);
            Shots = new Shots(this);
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

        /// <summary>Things far away from the player are silent.</summary>
        public void SoundAt(string name, Vector3 where, double range = 50)
        {
            if (Apart(where, You.Position) < range) Show.Sound(name);
        }

        public void Step(Orders orders)
        {
            if (orders.Switch) Hands.Switch();
            if (orders.Use) Hands.Use();
            if (Started && !You.Done) Clock += (float)CourseRun.Tick;
            Run.Step(You.Standing);
            Aim.Step(orders.Aim);
            Hands.Step();
            foreach (var d in Dummies) d.Step();
            Dogs.Step(You, Show);
            Pickups.Step();
            Shots.Step();

            You.AimSpeed = Aim.Speed;
            You.Sight = Aim.Active ? Looking : (Flat?)null;
            if (orders.Shove && You.CanShove)
            {
                You.Face(Looking);
                Shots.Shove(You);
            }
            if (!You.Done) Started |= orders.Move != Flat.Zero;
            You.Step(orders);
            if (!You.Gone) OpenBoxes();
        }

        private void OpenBoxes()
        {
            int place = Dummies.Count(d => d.Position.Z > You.Z) + 1, racers = Dummies.Count + 1;
            foreach (var b in Run.Blocks)
            {
                if (!b.HasBox) continue;
                double x = You.X - b.X, y = You.Y - b.Y, z = You.Z - b.Z;
                if (x * x + y * y + z * z >= BoxReach * BoxReach) continue;
                // The host can leave nothing to give, or only a kit that a healthy runner couldn't use.
                if (!Rules.Items.Any(i => ItemBox.WeightFor(i, place, racers, You.Health.Current) > 0)) continue;
                b.BoxBack = Rules.BoxGap;
                Show.Sound("pickup");
                Hands.Give(ItemBox.Roll(Rng, place, racers, You.Health.Current, Rules.Items));
            }
        }
    }
}
