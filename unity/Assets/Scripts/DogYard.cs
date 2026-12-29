using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>Every pack of dogs on the course, as in editor/dogs.js.</summary>
    public sealed class DogYard
    {
        public readonly List<DogPack> Packs;

        public DogYard(CourseRun course)
        {
            Packs = course.Blocks.Where(b => b.Kind == PlatformKind.Dogs)
                .Select(b => new DogPack(b.Plan.Top, b.Plan.Width, b.Plan.Length, new Rng((ulong)b.Phase))).ToList();
        }

        public void Step(RunnerBody runner)
        {
            var targets = runner.IsDown || runner.Done ? new DogTarget[0] : new[] { new DogTarget { Id = "you", Position = runner.Position } };
            foreach (var pack in Packs)
                foreach (var bite in pack.Tick(CourseRun.Tick, targets))
                    runner.Hurt(bite.Damage * runner.Motor.Stats.BiteDamage, bite.Knockback);
        }
    }
}
