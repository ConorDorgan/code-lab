using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// Joins one race to the room: makes everyone else's runners, says where this player is, and does what the others send. Each player's own
    /// computer decides what happens to them. Give it to the Race, then call Flush after each frame's ticks.
    /// </summary>
    public sealed class OnlineRace
    {
        private const int TicksBetween = 3; // 20 times a second
        private const float Apart = 1.8f;
        private const double RopeTime = 5;  // longer than any rope lasts

        /// <summary>Someone else's rope, which is only drawn.</summary>
        public sealed class Rope
        {
            public Ghost From;
            public Racer To;
            internal double Until;
        }

        public readonly List<Rope> Ropes = new List<Rope>();

        private readonly Room _room;
        private readonly OnlineMatch _match;
        private readonly byte _number;
        private readonly List<Entrant> _players;
        private Race _race;
        private List<Ghost> _ghosts;
        private long _ticks, _sentAt = -TicksBetween;
        private ushort _peels;

        public OnlineRace(Room room, OnlineMatch match)
        {
            _room = room;
            _match = match;
            _number = (byte)match.Race;
            _players = match.Present.ToList();
            room.Heard += Hear;
            match.PlayerLeft += Left;
        }

        /// <summary>The course before the race starts is this long, in seconds, once everyone is ready.</summary>
        public double Countdown => OnlineMatch.Countdown;

        public void Dispose()
        {
            _room.Heard -= Hear;
            _match.PlayerLeft -= Left;
        }

        /// <summary>Lines everyone up at the start, each in the same place on every computer.</summary>
        internal List<Ghost> Enter(Race race)
        {
            _race = race;
            _ghosts = new List<Ghost>();
            var start = race.Course.Platforms[0].Top;
            for (int i = 0; i < _players.Count; i++)
            {
                var p = _players[i];
                var spot = start + Vector3.UnitX * ((i - (_players.Count - 1) / 2f) * Apart);
                if (p.IsYou) race.You.Place(spot, Vector3.Zero);
                else _ghosts.Add(new Ghost(p.Id, p.Name, p.Colour, _match.StatsOf(p), race.Run, spot, Send) { Style = p.Style });
            }
            return _ghosts;
        }

        internal void Before()
        {
            _ticks++;
            foreach (var g in _ghosts) g.Step(_race.Run.Time);
            Ropes.RemoveAll(r => r.From.Gone || r.To.Gone || _race.Run.Time > r.Until);
        }

        internal void After()
        {
            foreach (var g in _ghosts) g.TellPopped();
        }

        // ---------- What this player tells everyone ----------

        private void Send(Message m)
        {
            m.Race = _number;
            _room.Send(m);
        }

        /// <summary>Says where this player is, at most once a frame, so catching up after a stutter doesn't flood the others. animation is what's playing.</summary>
        public void Flush(string animation)
        {
            if (_ticks - _sentAt < TicksBetween) return;
            _sentAt = _ticks;
            var you = _race.You;
            var e = you.Effects;
            Looks If(bool on, Looks look) => on ? look : Looks.None;
            Send(new Message
            {
                Type = Say.At, Tick = (uint)Math.Round(_race.Run.Time / CourseRun.Tick), P = you.Position, V = you.Velocity,
                Facing = (float)Math.Atan2(you.Body.Facing.X, you.Body.Facing.Z), Animation = animation ?? "Idle", Health = you.Health.Current / you.Health.Most, Item = _race.Hands.InHand?.Item.Id ?? "",
                Looks = If(_race.Run.Time < you.Body.ImmuneUntil, Looks.Safe) | If(you.Gone, Looks.Gone) | If(you.Body.Grounded, Looks.Grounded) | If(e.Frozen > 0, Looks.Frozen) |
                    If(e.Shielded > 0, Looks.Shielded) | If(e.Covered > 0, Looks.Covered) | If(e.Floating > 0, Looks.Floating) | If(e.Boosted > 0, Looks.Boosted) |
                    If(you.IsLimp, Looks.Limp) | If(_race.Aim.Active, Looks.Aiming) | If(you.IsGliding, Looks.Gliding) | If(you.HookedTo != null, Looks.Hooked)
            });
        }

        /// <summary>A pick-up to see and hear. It does nothing to anyone: that's sent to them alone.</summary>
        internal void Used(string item, Racer target = null) =>
            Send(new Message { Type = Say.Show, Shown = Shown.Use, Item = item, P = _race.You.Position, V = _race.You.Body.Facing, To = IdOf(target) });

        internal void Dropped(Peel peel)
        {
            peel.Owner = _room.Me;
            peel.Number = ++_peels;
            Send(new Message { Type = Say.Show, Shown = Shown.Banana, Item = "", P = peel.Rule.Position, Number = peel.Number });
        }

        internal void Slipped(Peel peel) => Send(new Message { Type = Say.Show, Shown = Shown.Slip, Item = "", Owner = peel.Owner, Number = peel.Number });
        internal void Fired(WeaponDef w, Vector3 from, Vector3 velocity, Racer target = null) => Send(new Message { Type = Say.Show, Shown = Shown.Shot, Item = w.Id, P = from, V = velocity, To = IdOf(target) });
        internal void RopeOver() => Send(new Message { Type = Say.Show, Shown = Shown.RopeOver, Item = "" });
        internal void Swung() => Send(new Message { Type = Say.Show, Shown = Shown.Shove, Item = "", P = _race.You.Position });
        internal void Smacked(Vector3 at) => Send(new Message { Type = Say.Show, Shown = Shown.Smack, Item = "", P = at });

        /// <summary>The player threw their lasso at someone, or at nobody.</summary>
        internal void Lassoed(Racer target, Vector3 way) => Send(new Message { Type = Say.Show, Shown = Shown.Lasso, Item = "", P = _race.You.Position, V = way, To = IdOf(target) });
        internal void Caught(Racer target) => Send(new Message { Type = Say.Show, Shown = Shown.Caught, Item = "", P = target.Position, To = IdOf(target) });

        internal void Hooked(Vector3 to) => Send(new Message { Type = Say.Show, Shown = Shown.Hook, Item = "", P = to });
        internal void Bounced() => Send(new Message { Type = Say.Show, Shown = Shown.Bounce, Item = "", P = _race.You.Position });

        private static ushort IdOf(Racer racer) => (racer as Ghost)?.Id ?? 0;

        // ---------- What the others tell this player ----------

        private Racer Who(ushort id) => id == _room.Me ? _race.You : (Racer)_ghosts.Find(g => g.Id == id);

        private void Left(Entrant who) => _ghosts?.Find(g => g.Id == who.Id)?.Leave();

        private void Hear(Message m)
        {
            if (_race == null || m.Race != _number) return;
            var from = _ghosts.Find(g => g.Id == m.From);
            if (from == null) return;
            var you = _race.You;
            double now = _race.Run.Time;
            switch (m.Type)
            {
                case Say.At: from.Hear(m); break;
                case Say.Show: See(from, m); break;
                case Say.Hit:
                    if (you.Gone || now < you.Body.ImmuneUntil || !you.Effects.TakeHit()) break;
                    you.Body.ImmuneUntil = now + m.Safe;
                    you.Take(new ShoveHit { TargetId = you.Body.PlayerId, Knockback = m.V, Damage = m.Damage, Stun = m.Stun < 0 ? (float?)null : m.Stun });
                    break;
                case Say.Pull:
                    if (!you.Gone) you.Pull(m.V);
                    break;
                case Say.Place:
                    if (you.Gone || !you.Effects.TakeHit()) break;
                    you.Body.ImmuneUntil = Math.Max(you.Body.ImmuneUntil, now + ShoveRules.ImmunityAfterHit);
                    you.Place(m.P, m.V);
                    _race.Show.Note($"{from.Name} swapped places with you");
                    break;
                case Say.Effect:
                    if (you.Gone || m.Touch == Touch.Freeze && now < you.Body.ImmuneUntil || !you.Effects.TakeHit()) break;
                    if (m.Touch == Touch.Drop) you.Drop();
                    if (m.Touch != Touch.Freeze) break;
                    you.Effects.Freeze();
                    you.Body.ImmuneUntil = now + PickupRules.FreezeTime + ShoveRules.ImmunityAfterHit;
                    break;
            }
        }

        /// <summary>Something to see and hear, as in ONLINE.md. Only bananas and smoke stay and matter.</summary>
        private void See(Ghost from, Message m)
        {
            double now = _race.Run.Time;
            var ahead = new Vector3(m.V.X, 0, m.V.Z);
            ahead = ahead.LengthSquared() < 1e-6f ? Vector3.UnitZ : Vector3.Normalize(ahead);
            var target = Who(m.To);
            switch (m.Shown)
            {
                case Shown.Use: SeeUse(m.Item, from, m.P, ahead, target); break;
                case Shown.Banana:
                    if (_race.Pickups.Peels.Count(p => p.Owner == from.Id) >= 20 || _race.Pickups.Peels.Any(p => p.Owner == from.Id && p.Number == m.Number)) break;
                    _race.Pickups.Peels.Add(new Peel { Owner = from.Id, Number = m.Number, Rule = new Banana { OwnerId = from.Body.PlayerId, Position = m.P, DroppedAt = now } });
                    _race.SoundAt("shove_whoosh", m.P, 25);
                    break;
                case Shown.Slip:
                    if (_race.Pickups.Peels.RemoveAll(p => p.Owner == m.Owner && p.Number == m.Number && p.Number != 0) > 0) _race.SoundAt("banana_slip", from.Position);
                    break;
                case Shown.Shot:
                    var w = WeaponCatalog.All.FirstOrDefault(x => x.Id == m.Item);
                    if (w == null) break;
                    _race.SoundAt(w.ShootSound, m.P, 70);
                    if (w.LockDegrees > 0)
                    {
                        Ropes.RemoveAll(r => r.From == from);
                        if (target != null) Ropes.Add(new Rope { From = from, To = target, Until = now + RopeTime });
                    }
                    else _race.Shots.See(from, w, m.P, m.V);
                    break;
                case Shown.RopeOver: Ropes.RemoveAll(r => r.From == from); break;
                case Shown.Hook:
                    from.Hooks(m.P);
                    _race.SoundAt("rope_pull", from.Position);
                    break;
                case Shown.Bounce:
                    _race.Show.Ring(m.P, SpringRules.LaunchRadius);
                    _race.SoundAt("balloon_up", m.P);
                    break;
                case Shown.Shove:
                    from.Swings++;
                    _race.SoundAt("smack_whoosh", m.P, 25);
                    break;
                case Shown.Lasso: _race.Lassos.See(from, target, ahead); break;
                case Shown.Caught:
                    _race.Lassos.SeeCaught(from, target, m.P);
                    if (target == _race.You && _race.You.IsLimp) _race.Show.Note($"{from.Name} lassoed you!"); // unless a shield took it
                    break;
                case Shown.Smack: _race.SoundAt("smack_squeak", m.P, 28); break;
            }
        }

        private void SeeUse(string item, Ghost from, Vector3 at, Vector3 ahead, Racer target)
        {
            var show = _race.Show;
            var up = Vector3.UnitY * BowRules.ShootHeight;
            switch (item)
            {
                case "freeze_ray":
                    show.Beam(at + up, target != null ? WeaponRules.Middle(target.Body) : at + up + ahead * PickupRules.FreezeRange);
                    _race.SoundAt("freeze", at);
                    break;
                case "swap":
                    show.Puff(at, "#b48cff");
                    if (target != null) show.Puff(target.Position, "#b48cff");
                    _race.SoundAt("swap", at);
                    break;
                case "giant_fist":
                    show.Fist(at, ahead);
                    _race.SoundAt("shove_whoosh", at);
                    _race.SoundAt("shove_hit", at);
                    break;
                case "air_horn":
                    show.Ring(at);
                    _race.SoundAt("air_horn", at);
                    break;
                case "first_aid_kit":
                    show.Puff(at, "#6be27a");
                    _race.SoundAt("heal", at);
                    break;
                case "smoke_bomb":
                    if (_race.Pickups.Clouds.Count >= 16) break;
                    // The clouds are told apart by when they were made.
                    double made = _race.Run.Time;
                    while (_race.Pickups.Clouds.Any(c => c.MadeAt == made)) made -= 1e-6;
                    _race.Pickups.Clouds.Add(new SmokeCloud { Position = at, MadeAt = made });
                    _race.SoundAt("smoke", at);
                    break;
                case "energy_drink": _race.SoundAt("drink", at); break;
                case "shield_bubble": _race.SoundAt("shield_up", at); break;
                case "balloons": _race.SoundAt("balloon_up", at); break;
            }
        }
    }
}
