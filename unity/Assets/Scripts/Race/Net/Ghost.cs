using System;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// Another person's runner, on this computer. Their own computer runs it and says where it is. Whatever this player does to it is sent to them,
    /// and they decide, so a shield or a jump they had just made still counts.
    /// </summary>
    public sealed class Ghost : Racer
    {
        private const double Silent = 5, PullGap = 0.05, HitGap = 1;

        public readonly ushort Id;
        public readonly string Name;
        public readonly int Colour;
        public readonly Health Health;

        /// <summary>Not here any more.</summary>
        public bool HasLeft { get; private set; }
        public Looks Looks { get; private set; }
        public string Animation { get; private set; } = "Idle";
        /// <summary>How many times they've swung the rubber chicken.</summary>
        public int Swings { get; internal set; }
        /// <summary>The pick-up in their hand, or null.</summary>
        public ItemDef Item { get; private set; }
        /// <summary>Knocked off their feet.</summary>
        public override bool IsLimp => !HasLeft && (Looks & Looks.Limp) != 0;
        public override bool IsGliding => !Gone && (Looks & Looks.Gliding) != 0;
        public override Vector3? HookedTo => !Gone && (Looks & Looks.Hooked) != 0 ? _hook : null;
        /// <summary>How many times they've shot something.</summary>
        public int Shots { get; internal set; }
        /// <summary>How far back they're holding a bow or spear, 0 to 1. Only that they are is sent, and it takes everyone as long.</summary>
        public float Drawn { get; private set; }
        public bool IsAiming => (Looks & Looks.Aiming) != 0;
        /// <summary>The platform they're standing on.</summary>
        public Block Standing { get; private set; }

        public override bool Gone => HasLeft || (Looks & Looks.Gone) != 0;
        public override Vector3 Velocity => _velocity;
        public override bool IsRiding => !HasLeft && (Looks & Looks.Riding) != 0;
        public override bool HasMirror => !HasLeft && (Looks & Looks.Mirrored) != 0;

        private readonly CourseRun _run;
        private readonly Action<Message> _send;
        private Track _track = new Track();
        private Vector3 _velocity;
        private Vector3? _hook;
        private double _clock, _pulledAt = double.NegativeInfinity, _hitAt = double.NegativeInfinity;

        /// <summary>What their runner wears.</summary>
        public Style Style;

        public Ghost(ushort id, string name, int colour, CharacterStats stats, CourseRun run, Vector3 at, Action<Message> send) : base("p" + id, stats)
        {
            Id = id;
            Name = name;
            Colour = colour;
            Health = new Health(stats);
            _run = run;
            _send = send;
            Body.Position = at;
        }

        // ---------- What they say ----------

        public void Hear(Message m)
        {
            if (HasLeft || !_track.Hear(m.Tick, m.P, m.V, m.Facing)) return; // late or repeated
            Looks = m.Looks;
            Animation = m.Animation;
            if (Item?.Id != (m.Item.Length > 0 ? m.Item : null)) Item = Loot.Find(m.Item);
            float now = m.Health * Health.Most;
            if (now < Health.Current - 0.5f && _clock - _hitAt > HitGap) Hits++; // someone else hit them
            if (now < Health.Current) Health.Hurt(Health.Current - now);
            else if (Health.IsGone && now > 0) { Health.Reset(); Health.Hurt(Health.Most - now); }
            else Health.Heal(now - Health.Current);

            Body.Grounded = (Looks & Looks.Grounded) != 0;
            // Their times aren't sent, only what shows. Each lasts until the next message says otherwise.
            Effects.Reset();
            if ((Looks & Looks.Covered) != 0) { Effects.Shield(); Effects.TakeHit(); }
            if ((Looks & Looks.Shielded) != 0) Effects.Shield();
            if ((Looks & Looks.Frozen) != 0) Effects.Freeze();
            if ((Looks & Looks.Floating) != 0) Effects.Float();
            if ((Looks & Looks.Boosted) != 0) Effects.Boost();
        }

        /// <summary>They threw their grappling hook, and it caught here.</summary>
        public void Hooks(Vector3 at) => _hook = at;

        public void Leave()
        {
            HasLeft = true;
            Standing = null;
            _velocity = Vector3.Zero;
            Effects.Reset();
        }

        /// <summary>They're back, and somewhere else by now.</summary>
        public void Return()
        {
            HasLeft = false;
            _track = new Track();
            Looks = Looks.Safe; // until they say
        }

        // ---------- Moving ----------

        public void Step(double now)
        {
            _clock += CourseRun.Tick;
            _track.Step();
            if (HasLeft) return;
            var w = Item == null ? null : DrawRules.Find(Item.Id);
            Drawn = (Looks & Looks.Drawing) != 0 && !Gone && DrawRules.Draws(w) ? Math.Min(1, Drawn + (float)CourseRun.Tick / DrawRules.Time(w)) : 0;
            var (at, velocity, facing) = Pose(0);
            Body.Position = at;
            Body.Facing = new Vector3((float)Math.Sin(facing), 0, (float)Math.Cos(facing));
            _velocity = velocity;
            Standing = Body.Grounded && !Gone ? _run.Under(at) : null;
            // They can't be hit while they're safe on their own computer, or while nothing is heard from them.
            if ((Looks & Looks.Safe) != 0 || !_track.HasHeard || _track.Silence > Silent) Body.ImmuneUntil = Math.Max(Body.ImmuneUntil, now + 2 * CourseRun.Tick);
        }

        /// <summary>Where they were a moment ago, between the two positions either side of it. ahead is how far past the last tick to look, in seconds.</summary>
        public (Vector3 At, Vector3 Velocity, float Facing) Pose(double ahead) =>
            _track.At(ahead) is Track.Spot spot ? (spot.At, spot.Velocity, spot.Facing) : (Body.Position, Vector3.Zero, (float)Math.Atan2(Body.Facing.X, Body.Facing.Z));

        // ---------- What this player does to them ----------

        private double Now => _run.Time;

        public override void Take(ShoveHit hit)
        {
            _hitAt = _clock;
            Hits++; // flash at once: waiting for them to agree would feel slow
            _send(new Message { Type = Say.Hit, To = Id, V = Message.WithinPush(hit.Knockback), Damage = hit.Damage, Stun = hit.Stun ?? -1, Safe = (float)Math.Clamp(Body.ImmuneUntil - Now, 0, 5) });
        }

        public override void Pull(Vector3 velocity)
        {
            // The last one, which stops them, always goes, or they'd carry on past.
            if (velocity != Vector3.Zero && _clock - _pulledAt < PullGap - 1e-9) return;
            _pulledAt = _clock;
            _send(new Message { Type = Say.Pull, To = Id, V = velocity });
        }

        public override void Place(Vector3 at, Vector3 velocity) => _send(new Message { Type = Say.Place, To = Id, P = at, V = Message.WithinPush(velocity) });

        public override void Drop() => _send(new Message { Type = Say.Effect, To = Id, Touch = Touch.Drop });

        /// <summary>The freeze ray got them.</summary>
        public override void Chill() => _send(new Message { Type = Say.Effect, To = Id, Touch = Touch.Freeze });

        /// <summary>The rules pop shields themselves, without saying so. If that happened here, theirs has to pop too.</summary>
        public void TellPopped()
        {
            if ((Looks & Looks.Shielded) == 0 || Effects.Shielded > 0) return;
            Looks = Looks & ~Looks.Shielded | Looks.Covered;
            _send(new Message { Type = Say.Effect, To = Id, Touch = Touch.Shield });
        }
    }
}
