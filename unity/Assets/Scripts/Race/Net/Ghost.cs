using System;
using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// Another person's runner, on this computer. Their own computer runs it and says where it is. Whatever this player does to it is sent to them,
    /// and they decide, so a shield or a jump they had just made still counts. A port of editor/ghost.js.
    /// </summary>
    public sealed class Ghost : Racer
    {
        private const double Delay = 0.1;          // drawn this far behind, so there's nearly always a later position to head for
        private const double Extrapolate = 0.25, Silent = 5, PullGap = 0.05, HitGap = 1;
        private const float Snap = 8;              // further than this between two positions is a respawn or a swap
        private const double Drift = 0.02;         // seconds a second that the guess at their clock can slip back
        private const int Kept = 30;

        public readonly ushort Id;
        public readonly string Name;
        public readonly int Colour;
        public readonly Health Health;

        /// <summary>Not here any more.</summary>
        public bool HasLeft { get; private set; }
        public Looks Looks { get; private set; }
        public string Animation { get; private set; } = "Idle";
        /// <summary>The pick-up in their hand, or null.</summary>
        public ItemDef Item { get; private set; }
        /// <summary>Knocked off their feet.</summary>
        public override bool IsLimp => !HasLeft && (Looks & Looks.Limp) != 0;
        public override bool IsGliding => !Gone && (Looks & Looks.Gliding) != 0;
        public override Vector3? HookedTo => !Gone && (Looks & Looks.Hooked) != 0 ? _hook : null;
        public bool IsAiming => (Looks & Looks.Aiming) != 0;
        /// <summary>The platform they're standing on.</summary>
        public Block Standing { get; private set; }

        public override bool Gone => HasLeft || (Looks & Looks.Gone) != 0;
        public override Vector3 Velocity => _velocity;

        private struct Seen
        {
            public double At;
            public Vector3 Place, Velocity;
            public float Facing;
        }

        private readonly CourseRun _run;
        private readonly Action<Message> _send;
        private readonly List<Seen> _seen = new List<Seen>();
        private Vector3 _velocity;
        private Vector3? _hook;
        private uint _last;
        private bool _heard;
        private double _clock, _heardAt, _pulledAt = double.NegativeInfinity, _hitAt = double.NegativeInfinity;
        private double _behind; // their clock to ours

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
            if (HasLeft || _heard && m.Tick <= _last) return; // late or repeated
            double at = m.Tick * CourseRun.Tick, behind = _clock - at;
            // The quickest message shows the difference between the clocks best. The rest were held up on the way.
            _behind = _heard ? Math.Min(_behind + Drift * (_clock - _heardAt), behind) : behind;
            if (Math.Abs(behind - _behind) > 2) _behind = behind; // their computer was asleep
            _heard = true;
            _last = m.Tick;
            _heardAt = _clock;
            _seen.Add(new Seen { At = at, Place = m.P, Velocity = m.V, Facing = m.Facing });
            if (_seen.Count > Kept) _seen.RemoveAt(0);

            Looks = m.Looks;
            Animation = m.Animation;
            if (Item?.Id != (m.Item.Length > 0 ? m.Item : null)) Item = Find(m.Item);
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

        private static ItemDef Find(string id)
        {
            foreach (var i in ItemCatalog.All)
                if (i.Id == id) return i;
            return null;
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

        // ---------- Moving ----------

        public void Step(double now)
        {
            _clock += CourseRun.Tick;
            if (HasLeft) return;
            var (at, velocity, facing) = Pose(0);
            Body.Position = at;
            Body.Facing = new Vector3((float)Math.Sin(facing), 0, (float)Math.Cos(facing));
            _velocity = velocity;
            Standing = Body.Grounded && !Gone ? Under() : null;
            // They can't be hit while they're safe on their own computer, or while nothing is heard from them.
            if ((Looks & Looks.Safe) != 0 || !_heard || _clock - _heardAt > Silent) Body.ImmuneUntil = Math.Max(Body.ImmuneUntil, now + 2 * CourseRun.Tick);
        }

        /// <summary>Where they were a moment ago, between the two positions either side of it. ahead is how far past the last tick to look, in seconds.</summary>
        public (Vector3 At, Vector3 Velocity, float Facing) Pose(double ahead)
        {
            double t = _clock + ahead - _behind - Delay;
            while (_seen.Count > 1 && _seen[1].At <= t) _seen.RemoveAt(0);
            if (_seen.Count == 0) return (Body.Position, Vector3.Zero, (float)Math.Atan2(Body.Facing.X, Body.Facing.Z));
            var a = _seen[0];
            if (t < a.At) return (a.Place, a.Velocity, a.Facing);
            if (_seen.Count > 1)
            {
                var b = _seen[1];
                float k = (float)((t - a.At) / (b.At - a.At));
                var place = Vector3.Distance(a.Place, b.Place) > Snap ? a.Place : Vector3.Lerp(a.Place, b.Place, k);
                return (place, a.Velocity, a.Facing + (float)Math.IEEERemainder(b.Facing - a.Facing, 2 * Math.PI) * k);
            }
            double on = Math.Min(t - a.At, Extrapolate);
            return (a.Place + a.Velocity * (float)on, on >= Extrapolate ? Vector3.Zero : a.Velocity, a.Facing);
        }

        private Block Under()
        {
            Block best = null;
            var p = Body.Position;
            foreach (var b in _run.Blocks)
            {
                if (b.IsGone || Math.Abs(b.Y - p.Y) > 0.3 || Math.Abs(p.X - b.X) > b.Width / 2 + 0.2 || Math.Abs(p.Z - b.Z) > b.Length / 2 + 0.2) continue;
                if (best == null || b.Y > best.Y) best = b;
            }
            return best;
        }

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
