using System;
using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>The lasso every runner always has: how far it goes, and what it does to whoever it catches.</summary>
    public static class LassoRules
    {
        public const float Range = 12, HalfAngle = 40, MostHeight = 4;  // metres, degrees either side of where they look, and metres up or down
        public const float WindUp = 0.16f, Speed = 30;                  // seconds round their head, then metres a second
        public const float LetsGo = 1.5f;                               // times the range: further away than this and it falls short
        public const float Tight = 0.45f;                               // seconds the rope stays on them
        public const double Cooldown = 8, AfterMiss = 1.5;              // seconds until the next throw
        public const float Yank = 4.6f, Lift = 3.4f;                    // metres a second towards the thrower and up. Together they're enough to knock someone over
        public const float Stun = 1.1f, Damage = 5;                     // the goblin's trip
        public const float Knees = 0.45f, Hand = 1.5f;                  // metres above the feet: where it catches, and where it's thrown from
    }

    /// <summary>One throw, by the player or a friend.</summary>
    public sealed class LassoThrow
    {
        public enum Phase { Winding, Flying, Caught, Over }

        public Racer From;
        /// <summary>Who it's going for, or null if nobody was near.</summary>
        public Racer To;
        public Phase State { get; internal set; }
        /// <summary>Seconds in this phase.</summary>
        public float Age { get; internal set; }
        /// <summary>The middle of the loop, now and a tick ago.</summary>
        public Vector3 At, Before;
        /// <summary>It didn't catch anyone.</summary>
        public bool Missed { get; internal set; }

        internal Vector3 Way;    // along the ground
        internal float Flown;
        internal bool Harmless;  // a friend's: their computer says if it caught

        internal void Enter(Phase phase)
        {
            State = phase;
            Age = 0;
        }
    }

    /// <summary>Everyone's lassos in a race. The player's goes for whoever is nearest to where they look, so it only takes a button.</summary>
    public sealed class Lassos
    {
        private const float Tick = (float)CourseRun.Tick;
        private const float Waits = 0.5f; // seconds a friend's stays on someone before word comes that it caught

        public readonly List<LassoThrow> Throws = new List<LassoThrow>();
        /// <summary>Seconds until the player can throw again.</summary>
        public double Back { get; private set; }
        /// <summary>Who it would go for now, or null.</summary>
        public Racer Target { get; private set; }

        private readonly Race _race;

        public Lassos(Race race) => _race = race;

        /// <summary>The player's own throw, or null.</summary>
        public LassoThrow Yours => Of(_race.You);
        public LassoThrow Of(Racer who)
        {
            foreach (var t in Throws) if (t.From == who) return t;
            return null;
        }

        private bool Ready
        {
            get
            {
                var you = _race.You;
                var state = you.Motor.State;
                return Back <= 0 && !you.Gone && !you.Motor.IsStunned && you.Effects.Frozen <= 0 && (state == RunnerState.Normal || state == RunnerState.WallRunning);
            }
        }

        public void Step(bool pressed)
        {
            Back = Math.Max(0, Back - Tick);
            Target = Ready && _race.StartsIn <= 0 ? Nearest() : null;
            if (pressed && Ready) Throw();
            else if (pressed && Back > 0 && Yours == null && !_race.You.Gone) _race.Show.Sound("empty_click");
            foreach (var t in Throws) Step(t);
            Throws.RemoveAll(t => t.State == LassoThrow.Phase.Over);
        }

        /// <summary>People before dogs, then the closest to them and to where they look.</summary>
        private Racer Nearest()
        {
            var you = _race.You;
            Vector3 ahead = _race.Aim.Ahead, from = you.Position + Vector3.UnitY * LassoRules.Hand;
            Racer best = null;
            double least = double.PositiveInfinity;
            foreach (var r in _race.Seen())
            {
                var way = r.Position - you.Position;
                if (Math.Abs(way.Y) > LassoRules.MostHeight || r.IsLimp) continue;
                way.Y = 0;
                float far = way.Length();
                if (far > LassoRules.Range) continue;
                double off = far < 0.5f ? 0 : Math.Acos(Math.Clamp(Vector3.Dot(way / far, ahead), -1, 1)) * 180 / Math.PI;
                if (off > LassoRules.HalfAngle) continue;
                double cost = far * (1 + off / LassoRules.HalfAngle) + (r is DogBody ? 100 : 0);
                if (cost >= least || !_race.Run.Clear(from, WeaponRules.Middle(r.Body))) continue;
                (best, least) = (r, cost);
            }
            return best;
        }

        private void Throw()
        {
            var you = _race.You;
            Back = LassoRules.Cooldown;
            Vector3 ahead = _race.Aim.Ahead, way = Target == null ? ahead : Flat(Target.Position - you.Position, ahead);
            you.Face(new Vector2(way.X, way.Z));
            Throws.RemoveAll(t => t.From == you);
            Throws.Add(Start(you, Target, way, false));
            _race.SoundAt("lasso_throw", you.Position, 30);
            _race.Net?.Lassoed(Target, way);
        }

        private static LassoThrow Start(Racer from, Racer to, Vector3 way, bool harmless)
        {
            var at = from.Position + Vector3.UnitY * LassoRules.Hand;
            return new LassoThrow { From = from, To = to, Way = way, At = at, Before = at, Harmless = harmless };
        }

        /// <summary>A friend threw theirs.</summary>
        internal void See(Racer from, Racer to, Vector3 way)
        {
            Throws.RemoveAll(t => t.From == from);
            Throws.Add(Start(from, to, way, true));
            _race.SoundAt("lasso_throw", from.Position, 30);
        }

        /// <summary>And it caught someone, here.</summary>
        internal void SeeCaught(Racer from, Racer to, Vector3 at)
        {
            var thrown = Of(from);
            if (thrown == null) Throws.Add(thrown = Start(from, to, Vector3.UnitZ, true));
            thrown.To = to;
            thrown.At = at;
            thrown.Enter(LassoThrow.Phase.Caught);
            _race.SoundAt("lasso_catch", at, 35);
        }

        private void Step(LassoThrow t)
        {
            t.Age += Tick;
            t.Before = t.At;
            if (t.From.Gone || t.From.IsLimp && t.State != LassoThrow.Phase.Caught) { Miss(t); return; }
            switch (t.State)
            {
                case LassoThrow.Phase.Winding:
                    t.At = t.From.Position + Vector3.UnitY * LassoRules.Hand;
                    if (t.Age >= LassoRules.WindUp) t.Enter(LassoThrow.Phase.Flying);
                    break;
                case LassoThrow.Phase.Flying: Fly(t); break;
                case LassoThrow.Phase.Caught:
                    if (t.To != null) t.At = Knees(t.To);
                    if (t.Age >= LassoRules.Tight) t.Enter(LassoThrow.Phase.Over);
                    break;
            }
        }

        private static Vector3 Knees(Racer r) => r.Position + Vector3.UnitY * LassoRules.Knees;

        private void Fly(LassoThrow t)
        {
            float step = LassoRules.Speed * Tick;
            if (t.To == null)
            {
                // Out, and down to the ground at the end.
                float k = Math.Min(1, t.Flown / LassoRules.Range);
                var on = t.At + (t.Way * (1 - 0.4f * k) - Vector3.UnitY * k * 0.35f) * step;
                t.Flown += step;
                if (t.Flown >= LassoRules.Range || !_race.Run.Clear(t.At, on)) Miss(t); else t.At = on;
                return;
            }
            var goal = Knees(t.To);
            var way = goal - t.At;
            float far = way.Length();
            if (far <= step)
            {
                t.At = goal;
                if (!t.Harmless) Catch(t);
                else if ((t.Flown += Tick) > Waits) Miss(t);
                return;
            }
            var next = t.At + way / far * step;
            bool lost = !t.Harmless && (t.To.Gone || _race.Run.Time < t.To.Body.ImmuneUntil);
            if (lost || t.Age > 1 || Vector3.Distance(t.To.Position, t.From.Position) > LassoRules.Range * LassoRules.LetsGo || !_race.Run.Clear(t.At, next)) Miss(t);
            else t.At = next;
        }

        private void Miss(LassoThrow t)
        {
            t.Missed = t.State != LassoThrow.Phase.Caught;
            t.Enter(LassoThrow.Phase.Over);
            if (t.Missed && !t.Harmless) Back = Math.Min(Back, LassoRules.AfterMiss);
        }

        /// <summary>Round their legs, and pulled out from under them.</summary>
        private void Catch(LassoThrow t)
        {
            double now = _race.Run.Time;
            var to = t.To;
            // A shield takes it, as it would any other hit.
            if (to.Gone || now < to.Body.ImmuneUntil || !to.Effects.TakeHit()) { Miss(t); return; }
            to.Body.ImmuneUntil = now + ShoveRules.ImmunityAfterHit;
            var pull = Flat(t.From.Position - to.Position, -t.Way);
            to.Take(new ShoveHit { TargetId = to.Body.PlayerId, Knockback = pull * LassoRules.Yank + Vector3.UnitY * LassoRules.Lift, Damage = LassoRules.Damage, Stun = LassoRules.Stun });
            t.Enter(LassoThrow.Phase.Caught);
            _race.SoundAt("lasso_catch", to.Position, 35);
            _race.Show.Lassoed();
            _race.Net?.Caught(to);
        }

        private static Vector3 Flat(Vector3 v, Vector3 otherwise)
        {
            v.Y = 0;
            return v.LengthSquared() < 0.01f ? otherwise : Vector3.Normalize(v);
        }
    }
}
