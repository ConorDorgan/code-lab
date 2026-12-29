using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>Every pack of dogs on the course, as in editor/dogs.js.</summary>
    public sealed class DogYard
    {
        private const double BarkGap = 0.5, BarkRange = 40;

        public readonly List<DogPack> Packs;
        /// <summary>The dogs as things to hit.</summary>
        public readonly List<DogBody> Bodies = new List<DogBody>();

        private double _quiet;

        public DogYard(CourseRun course, bool dogs = true)
        {
            Packs = course.Blocks.Where(b => dogs && b.Kind == PlatformKind.Dogs)
                .Select(b => new DogPack(b.Plan.Top, b.Plan.Width, b.Plan.Length, new Rng((ulong)b.Phase))).ToList();
            foreach (var pack in Packs)
                for (int i = 0; i < pack.Dogs.Count; i++) Bodies.Add(new DogBody($"dog {Bodies.Count}", pack, i));
        }

        public void Step(RunnerBody runner, Show show)
        {
            _quiet = Math.Max(0, _quiet - CourseRun.Tick);
            var targets = runner.Gone ? Array.Empty<DogTarget>() : new[] { new DogTarget { Id = runner.Body.PlayerId, Position = runner.Position } };
            foreach (var pack in Packs)
            {
                var calm = pack.Dogs.Select(d => d.State != DogState.Bark).ToArray();
                foreach (var bite in pack.Tick(CourseRun.Tick, targets))
                {
                    show.Sound("dog_bite");
                    show.Sound("hurt");
                    runner.Hurt(bite.Damage * runner.Motor.Stats.BiteDamage, bite.Knockback);
                }
                if (_quiet > 0 || !pack.Dogs.Where((d, i) => calm[i] && d.State == DogState.Bark && Race.Apart(d.Position, runner.Position) < BarkRange).Any()) continue;
                show.Sound("dog_bark");
                _quiet = BarkGap;
            }
            foreach (var body in Bodies) body.Follow();
        }
    }
}
