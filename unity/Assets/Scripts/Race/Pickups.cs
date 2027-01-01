using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>A banana skin, which falls until it lands on something and then goes where that goes.</summary>
    public sealed class Peel
    {
        public Banana Rule;
        /// <summary>Not a peel at all but a trick box, which punches whoever opens it.</summary>
        public bool IsBox;
        internal Block On;
        internal float Fall;
        /// <summary>Online, which player's it is and their number for it.</summary>
        internal ushort Owner, Number;
    }

    /// <summary>What every pick-up except the weapons does. The rules are from PickupRules.</summary>
    public sealed class Pickups
    {
        private const float Tick = (float)CourseRun.Tick, LongestFall = 25;
        private const float BoxBehind = 2;
        private const float KnockSpot = 0.3f; // a peel is dropped from this high

        public readonly List<Peel> Peels = new List<Peel>();
        public readonly List<SmokeCloud> Clouds = new List<SmokeCloud>();

        private readonly Race _race;

        public Pickups(Race race) => _race = race;

        private double Now => _race.Run.Time;
        private RunnerBody You => _race.You;

        /// <summary>Smoke in the way?</summary>
        public bool Hides(Vector3 from, Vector3 to) => Clouds.Any(c => c.Hides(from, to, Now));
        /// <summary>Is someone here in the smoke?</summary>
        public bool Covers(Vector3 at) => Hides(at + Vector3.UnitY, at + Vector3.UnitY * 1.2f);

        /// <summary>Returns true if it was used up.</summary>
        public bool Use(string id)
        {
            switch (id)
            {
                case "banana": return Leave(false);
                case Loot.Trick: return Leave(true);
                case "freeze_ray": return Freeze();
                case "swap": return Swap();
                case "giant_fist": return Punch();
                case "first_aid_kit": return Heal();
                case "air_horn": return Honk();
                case "energy_drink": You.Effects.Boost(); return Used(id, "drink");
                case "shield_bubble": You.Effects.Shield(); return Used(id, "shield_up");
                case "balloons": You.Effects.Float(); return Used(id, "balloon_up");
                case "smoke_bomb": Clouds.Add(new SmokeCloud { Position = You.Position, MadeAt = Now }); return Used(id, "smoke");
                default: return Loot.Find(id) != null ? _race.Powers.Use(id) : throw new ArgumentException($"There's no pick-up called {id}.");
            }
        }

        private bool Used(string id, string sound, Racer target = null)
        {
            _race.Net?.Used(id, target);
            return Heard(sound);
        }

        private bool Heard(string sound)
        {
            _race.Show.Sound(sound);
            return true;
        }

        private bool Kept(string title, string text)
        {
            _race.Show.Note(title, text);
            return false;
        }

        private bool Leave(bool box)
        {
            var spot = You.Position - You.Body.Facing * (box ? BoxBehind : PickupRules.BananaBehind) + Vector3.UnitY * KnockSpot;
            var peel = new Peel { IsBox = box, Rule = new Banana { OwnerId = You.Body.PlayerId, Position = spot, DroppedAt = Now } };
            Peels.Add(peel);
            _race.Net?.Dropped(peel);
            _race.Show.Sound("shove_whoosh", 0.3f);
            return true;
        }

        private bool Freeze()
        {
            Vector3 from = You.Position + Vector3.UnitY * BowRules.ShootHeight, way = Vector3.Normalize(_race.Aim.Point() - from);
            var target = PickupRules.Freeze(You.Body, way, _race.Others.Where(d => !d.Gone).Select(d => d.Body), Now, (a, b) => !Hides(a, b) && _race.Run.Clear(a, b));
            _race.Show.Beam(from, target != null ? WeaponRules.Middle(target) : from + way * PickupRules.FreezeRange);
            var caught = target == null ? null : _race.Find(target.PlayerId);
            if (caught != null && caught.Effects.Frozen > 0) caught.Chill();
            return Used("freeze_ray", "freeze", caught);
        }

        private bool Swap()
        {
            var body = PickupRules.SwapTarget(You.Body, _race.Others.Where(d => !d.Gone).Select(d => d.Body), Now);
            if (body == null)
                return You.Body.Grounded ? Kept("Nobody to swap with", "The next runner ahead has to be within 150 metres.") : Kept("Land first", "You can’t swap in mid-air.");
            Racer target = _race.Others.First(d => d.Body == body);
            Vector3 yours = You.Velocity, theirs = target.Velocity;
            _race.Show.Sound("swap");
            if (!PickupRules.Swap(You.Body, body, Now))
            {
                _race.Show.Note("Their shield blocked it");
                return true;
            }
            _race.Net?.Used("swap", target);
            _race.Show.Puff(You.Position, "#b48cff");
            _race.Show.Puff(target.Position, "#b48cff");
            You.Place(You.Position, theirs);
            target.Place(target.Position, yours);
            return true;
        }

        private bool Punch()
        {
            You.Face(_race.Looking); // turn to where you're looking first
            var hits = PickupRules.Punch(You.Body, _race.Everyone.Where(r => !r.Gone).Select(r => r.Body), Now);
            if (hits.Count == 0) return Kept("Nobody in reach", "Get within 4.5 metres.");
            _race.Net?.Used("giant_fist");
            _race.Show.Fist(You.Position, You.Body.Facing);
            // Only play the impact hit when a punch connects (avoid double-stacking whoosh + hit).
            _race.Show.Sound("shove_hit");
            foreach (var hit in hits) _race.Find(hit.TargetId).Take(hit);
            return true;
        }

        private bool Heal()
        {
            if (!PickupRules.Heal(You.Health)) return Kept("You’re not hurt", "Keep the kit until you are.");
            _race.Show.Puff(You.Position, "#6be27a");
            return Used("first_aid_kit", "heal");
        }

        private bool Honk()
        {
            var hits = PickupRules.Honk(You.Body, _race.Others.Where(d => !d.Gone).Select(d => d.Body), Now);
            if (hits.Count == 0) return Kept("Nobody can hear you", "Get within 12 metres.");
            _race.Show.Ring(You.Position);
            foreach (var hit in hits)
            {
                var target = _race.Find(hit.TargetId);
                target.Take(hit);
                target.Drop();
            }
            return Used("air_horn", "air_horn");
        }

        public void Step()
        {
            You.Effects.Tick(Tick);
            foreach (var d in _race.Dummies) d.Effects.Tick(Tick);
            Peels.RemoveAll(StepPeel);
            Clouds.RemoveAll(c => Now > c.MadeAt + PickupRules.SmokeTime);
        }

        private bool Opens(Racer r, Peel box) => Now >= r.Body.ImmuneUntil && Now > box.Rule.DroppedAt + (r.Body.PlayerId == box.Rule.OwnerId ? PickupRules.BananaOwnerDelay : 0.3)
            && Vector3.Distance(r.Position, box.Rule.Position) < Powers.TrickReach;

        /// <summary>The glove jumps out at someone who was facing this way.</summary>
        internal void Spring(Peel box, Vector3 facing)
        {
            _race.SoundAt("trick_spring", box.Rule.Position, 60);
            _race.Show.Fist(box.Rule.Position, facing * -1);
            _race.Show.Puff(box.Rule.Position, "#9b5de5", 1.3f);
        }

        /// <summary>Returns true once it's gone.</summary>
        private bool StepPeel(Peel peel)
        {
            var at = peel.Rule.Position;
            if (peel.On != null)
            {
                at.X += (float)peel.On.Moved;
                at.Y += (float)peel.On.Rose;
                if (peel.On.IsGone) peel.On = null;
            }
            if (peel.On == null)
            {
                float was = at.Y;
                peel.Fall += CharacterStats.Gravity * Tick;
                at.Y -= peel.Fall * Tick;
                peel.On = _race.Run.Blocks.FirstOrDefault(b => !b.IsGone && was >= b.Y - 0.05 && at.Y <= b.Y && Math.Abs(at.X - b.X) < b.Width / 2 && Math.Abs(at.Z - b.Z) < b.Length / 2);
                if (peel.On != null)
                {
                    at.Y = (float)peel.On.Y;
                    peel.Fall = 0;
                }
            }
            peel.Rule.Position = at;
            // Online, everyone's own computer says when they slip.
            var victim = _race.Dummies.Prepend<Racer>(You).FirstOrDefault(r => !r.Gone && (peel.IsBox ? Opens(r, peel) : peel.Rule.Trips(r.Body, Now)));
            if (victim != null && peel.IsBox)
            {
                _race.Net?.Slipped(peel);
                Spring(peel, victim.Body.Facing);
                // Back the way they came.
                _race.Powers.Hit(victim, Loot.Trick, _race.All.Find(r => r.Body.PlayerId == peel.Rule.OwnerId),
                    new ShoveHit { Damage = Powers.TrickDamage, Knockback = victim.Body.Facing * -13 + Vector3.UnitY * 7, Stun = 1.1f });
            }
            else if (victim != null)
            {
                _race.SoundAt("banana_slip", at);
                _race.Net?.Slipped(peel);
                if (PickupRules.Slip(victim.Body, victim.Velocity, Now) is ShoveHit hit) victim.Take(hit);
            }
            return victim != null || peel.Fall > LongestFall || Now > peel.Rule.DroppedAt + PickupRules.BananaTime;
        }
    }
}
