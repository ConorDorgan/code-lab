using System;
using System.Collections.Generic;

namespace FootRace.Core
{
    /// <summary>What a computer rival is like.</summary>
    public sealed class RivalSkill
    {
        /// <summary>Seconds to notice something.</summary>
        public double Reaction;
        /// <summary>Share of full speed on open ground.</summary>
        public double Pace;
        /// <summary>Chance of getting a jump wrong.</summary>
        public double Mistake;
        /// <summary>Chance of timing a hammer or a dog right.</summary>
        public double Judge;
        /// <summary>Degrees a shot can be off.</summary>
        public double Aim;
        /// <summary>Chance of taking an opening to hit someone.</summary>
        public double Aggression;
        /// <summary>Seconds they leave someone alone after anyone hits them.</summary>
        public double Mercy;
        /// <summary>Chance of going out of the way for a box.</summary>
        public double Greed;

        public static readonly RivalSkill Easy = new RivalSkill { Reaction = 0.55, Pace = 0.86, Mistake = 0.12, Judge = 0.6, Aim = 9, Aggression = 0.25, Mercy = 8, Greed = 0.35 };
        public static readonly RivalSkill Normal = new RivalSkill { Reaction = 0.35, Pace = 0.94, Mistake = 0.07, Judge = 0.8, Aim = 5, Aggression = 0.5, Mercy = 5, Greed = 0.55 };
        public static readonly RivalSkill Hard = new RivalSkill { Reaction = 0.2, Pace = 1, Mistake = 0.02, Judge = 0.95, Aim = 2.5, Aggression = 0.8, Mercy = 3, Greed = 0.7 };
    }

    /// <summary>Someone a rival could aim at. Nothing here says who is a person and who is a computer.</summary>
    public struct RivalTarget
    {
        public double Distance;
        public bool Ahead;
        public double SinceHit;     // seconds since anyone hit them
        public bool Last;           // they aimed at this one before
    }

    /// <summary>What a rival knows when choosing whether to use a pick-up. Distances are in metres, and infinite for nobody.</summary>
    public struct RivalSituation
    {
        public double Health;
        public double Ahead;        // to the nearest runner ahead
        public double Behind;
        public double InFront;      // to someone they're facing
        public int Near;            // how many are within earshot
        public bool Grounded;
        public bool Clear;          // open ground to run on
        public bool Falling;        // with nowhere to land
        public bool Danger;         // something is about to hurt them
        public double Held;         // seconds they've had it
    }

    /// <summary>What computer rivals choose. The running itself is in editor/rivals.js for now. Run this on the host only.</summary>
    public static class RivalRules
    {
        /// <summary>Seconds without getting any further before a rival is put on the next checkpoint.</summary>
        public const double RescueAfter = 60;

        /// <summary>Who to aim at, or -1. Whoever was just hit or aimed at is left alone, so nobody gets picked on.</summary>
        public static int PickTarget(RivalSkill skill, IReadOnlyList<RivalTarget> targets, double range, Rng rng)
        {
            int best = -1;
            double most = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                double luck = rng.NextDouble() * 0.6;
                if (t.Distance > range || t.SinceHit < skill.Mercy) continue;
                double score = 1 - t.Distance / range + (t.Ahead ? 0.25 : 0) - (t.Last ? 0.5 : 0) + luck;
                if (score <= most) continue;
                most = score;
                best = i;
            }
            return best;
        }

        /// <summary>Is now a good time to use a pick-up that isn't a weapon? The longer they've had it, the less fussy they are.</summary>
        public static bool WantsItem(string id, RivalSituation s)
        {
            double urge = Math.Min(1, s.Held / 20);
            switch (id)
            {
                case "banana": return s.Grounded && s.Behind < 8 + 22 * urge;
                case "swap": return s.Grounded && s.Ahead > 15 - 10 * urge && s.Ahead < PickupRules.SwapRange;
                case "energy_drink": return s.Grounded && s.Clear;
                case "giant_fist": return s.InFront < 4;
                case "first_aid_kit": return s.Health < 45 + 30 * urge;
                case "shield_bubble": return s.Danger || Math.Min(s.Ahead, s.Behind) < 6 + 14 * urge;
                case "smoke_bomb": return s.Grounded && s.Behind < 12 + 13 * urge;
                case "balloons": return s.Falling;
                case "air_horn": return s.Near >= (urge < 0.5 ? 2 : 1);
                default: return true;
            }
        }

        /// <summary>How far a shot is off, in degrees. Small misses are likelier than big ones, and running targets are harder.</summary>
        public static double AimError(RivalSkill skill, double targetSpeed, Rng rng) =>
            (rng.NextDouble() - rng.NextDouble()) * skill.Aim * (0.6 + targetSpeed / 20);
    }
}
