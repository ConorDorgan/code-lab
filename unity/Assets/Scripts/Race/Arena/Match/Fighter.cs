using System;
using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>Someone in an arena, the player, a friend or a bot: their body, guns, where they look, and how they're doing.</summary>
    public sealed class Fighter : IGunTarget
    {
        private const float Tick = (float)CourseRun.Tick;
        private const float AimedSpeed = 0.75f; // running, with them up
        private const float LowerRate = 13;

        public readonly string Id;
        public readonly string Name;
        /// <summary>Their name's colour, as in RunnerColours.</summary>
        public readonly int Colour;
        /// <summary>What their runner wears.</summary>
        public Style Style;
        /// <summary>The guns they come back with next time, if the rules let them bring their own. Null for different ones each time.</summary>
        public Loadout Loadout { get; internal set; }
        /// <summary>Their place in Arena.Fighters.</summary>
        public readonly int Index;
        /// <summary>1 or 2, or 0 without teams.</summary>
        public int Team;
        public readonly RunnerBody Body;
        /// <summary>The power cards they have, and what they come to.</summary>
        public readonly IReadOnlyList<UpgradeDef> Powers;
        public readonly Boosts Boosts;
        /// <summary>It'll save them from one more knockout. Only the host knows.</summary>
        internal bool Hat;

        /// <summary>Seconds for each dash to come back.</summary>
        public const float DashWait = 4;
        /// <summary>How many they can do right now.</summary>
        public int Dashes { get; private set; }
        /// <summary>How far off the next one is, 0 to 1. 1 if they have them all.</summary>
        public float DashReady { get; private set; } = 1;
        /// <summary>Who plays for them, or null for a person.</summary>
        public Bot Bot;
        /// <summary>Set if another computer runs them.</summary>
        internal Puppet Puppet;
        public bool IsFar => Puppet != null;
        /// <summary>Goes up each time they come back, and round again after 255.</summary>
        public byte Life { get; internal set; }
        /// <summary>Where the host says they come back.</summary>
        internal (Vector3 At, float Yaw)? Sent;

        /// <summary>Radians. Up is more pitch.</summary>
        public float Yaw, Pitch;
        /// <summary>How far up the sights are, 0 to 1.</summary>
        public float Aimed { get; private set; }
        private float _aimedWas;
        /// <summary>The same part of the way from the last tick to this one, for drawing.</summary>
        public float AimedAt(float part) => _aimedWas + (Aimed - _aimedWas) * part;

        public readonly List<HeldGun> Guns = new List<HeldGun>(2);
        public HeldGun Held => Guns.Count > 0 ? Guns[_inHand] : null;
        /// <summary>The other one, or null.</summary>
        public HeldGun Spare => Guns.Count > 1 ? Guns[1 - _inHand] : null;
        /// <summary>Goes up when a different gun comes to hand.</summary>
        public int Changes { get; private set; }

        /// <summary>Seconds until the gun is back up after a smack, and how far into it the chicken lands. Another can start as soon as it has.</summary>
        public const float SmackTime = 0.7f, SmackLands = 0.12f;
        private const double SmackEarly = 0.15; // a press this long before they can still counts
        /// <summary>Goes up by one at each smack, so it can be drawn.</summary>
        public int Smacks { get; private set; }
        /// <summary>The gun is lowered for it.</summary>
        public bool IsSmacking => _arena.Time - _smackedAt < SmackTime;
        /// <summary>Both hands are on a ledge, so there's none for a gun. Hopping over something low only takes one.</summary>
        public bool HandsFull => Body.Motor.State == RunnerState.Hanging || Body.Motor.State == RunnerState.Climbing && !Body.Motor.IsVaulting;
        private double _smackedAt = double.NegativeInfinity, _smackWanted = double.NegativeInfinity;
        private bool _landing;

        // The score. What it counts depends on the mode.
        public int Score, Kills, Deaths, Assists, Streak, BestStreak;
        /// <summary>How far up Gun Game's ladder.</summary>
        public int Rung;

        /// <summary>Nothing hurts them until then, or until they fire.</summary>
        public double SafeUntil;
        public bool Safe => Body.Gone || _arena.Time < SafeUntil;
        public bool IsAlive => !Body.Gone;
        public float Health => Body.Health.Current;
        public Vector3 Position => Body.Position;
        public Vector3 Velocity => Body.Velocity;
        string IGunTarget.Id => Id;
        public float Tall => WeaponRules.RunnerHeight - (Slides ? Eyes.SlideDip : Body.Motor.IsCrouching ? Eyes.CrouchDip : 0);
        private bool Slides => Body.Motor.IsSliding || Body.Motor.State == RunnerState.Sliding;

        /// <summary>When they last fired, for whoever could hear it.</summary>
        public double FiredAt { get; internal set; } = double.NegativeInfinity;
        /// <summary>Who last got them, and with what.</summary>
        public Fighter LostTo { get; internal set; }
        public GunDef LostToGun { get; internal set; }

        /// <summary>Eyes above their feet. The player's own view sets it, so shots start where they look from.</summary>
        public float EyeUp = Eyes.Up;
        public Vector3 Eye => Eyes.At(_arena.Run, Position, EyeUp);
        /// <summary>Where they look, with recoil.</summary>
        public Vector3 Way => Eyes.Way(Yaw, Pitch, Held?.Kick ?? Flat.Zero);
        public Vector3 Middle => Position + Vector3.UnitY * (Tall / 2);
        public Flat Ahead => new Flat((float)Math.Sin(Yaw), (float)Math.Cos(Yaw));
        public float Zoom => ZoomAt(Aimed);
        public float ZoomAt(float aimed) => Held == null ? 1 : (float)Math.Pow(Held.Gun.Zoom, aimed * aimed * (3 - 2 * aimed));
        public bool Scoped => Held != null && Held.Gun.Scope && Aimed > 0.8f;

        // Who has hurt them lately, for assists and falls.
        internal readonly float[] HurtBy = new float[Arena.Most];
        internal readonly double[] HurtAt = new double[Arena.Most];
        internal Fighter LastHurtBy;
        internal GunDef LastHurtWith;
        internal double LastHurt = double.NegativeInfinity, LastKill = double.NegativeInfinity;
        internal int Quick;         // kills close together
        internal bool WasDown;
        internal float Pushed;      // by bullets this tick, metres a second

        private readonly Arena _arena;
        private int _inHand;

        internal Fighter(Arena arena, int index, string id, string name, int colour, Show show, IReadOnlyList<UpgradeDef> powers = null)
        {
            Powers = powers ?? Array.Empty<UpgradeDef>();
            Boosts = Boosts.From(Powers);
            Dashes = Boosts.Dashes;
            _arena = arena;
            Index = index;
            Id = id;
            Name = name;
            Colour = colour;
            Body = new RunnerBody(arena.Run, CharacterStats.From(Powers), show, id) { HurtSlows = false };
        }

        /// <summary>right and down in radians on the screen, before the sights slow it.</summary>
        public void Turn(float right, float down) => Turn(right, down, Zoom);

        internal void Turn(float right, float down, float zoom)
        {
            float share = 1 / zoom, was = Pitch;
            Yaw = (float)Math.IEEERemainder(Yaw + right * share, 2 * Math.PI);
            Pitch = Math.Clamp(Pitch - down * share, -Eyes.MostPitch, Eyes.MostPitch);
            Held?.Against(new Flat(Pitch - was, right * share) / Eyes.Rad);
        }

        /// <summary>The kick they held down is where they look from now on.</summary>
        internal void KeepKick()
        {
            var kept = Held.TakeGiven() * Eyes.Rad;
            if (kept == Flat.Zero) return;
            Pitch = Math.Clamp(Pitch + kept.X, -Eyes.MostPitch, Eyes.MostPitch);
            Yaw = (float)Math.IEEERemainder(Yaw + kept.Y, 2 * Math.PI);
        }

        /// <summary>Hands them these and nothing else.</summary>
        public void Arm(GunDef first, GunDef second = null)
        {
            var had = Held;
            Guns.Clear();
            if (first != null) Guns.Add(new HeldGun(first, Boosts));
            if (second != null) Guns.Add(new HeldGun(second, Boosts));
            _inHand = 0;
            Held?.TakeOver(had);
            Changes++;
            _arena.Handed(this, first, second, false);
        }

        /// <summary>Picks a gun up in place of the second one, and holds it.</summary>
        public void Take(GunDef gun)
        {
            var taken = new HeldGun(gun, Boosts);
            taken.TakeOver(Held);
            if (Guns.Count > 1) Guns[1] = taken;
            else Guns.Add(taken);
            _inHand = Guns.Count - 1;
            Changes++;
            _arena.Handed(this, gun, null, true);
        }

        /// <summary>Another computer says this one is in their hand.</summary>
        internal void Hold(GunDef gun)
        {
            if (Spare != null && Held.Gun != gun && Spare.Gun == gun) Switch();
        }

        public bool Has(GunDef gun)
        {
            foreach (var g in Guns) if (g.Gun == gun) return true;
            return false;
        }

        public void Switch()
        {
            if (Guns.Count < 2) return;
            Spare.TakeOver(Held);
            _inHand = 1 - _inHand;
            Aimed = _aimedWas = 0;
            Changes++;
        }

        /// <summary>The sights, and how they move and face because of them.</summary>
        internal void StepAim(bool wants)
        {
            var held = Held;
            bool up = wants && !IsSmacking && held != null && held.Gun.Zoom > 1 && held.Reloading <= 0 && IsAlive && (Body.Motor.State == RunnerState.Normal || Body.Motor.State == RunnerState.WallRunning);
            _aimedWas = Aimed;
            Aimed = Math.Clamp(Aimed + (up ? 1 : -1) * Tick / (held?.Gun.RaiseTime ?? 0.16f), 0, 1);
            Body.AimSpeed = (held?.Gun.MoveShare ?? 1) * (1 + (AimedSpeed - 1) * Aimed);
            Body.Sight = Ahead;
        }

        /// <summary>Once a tick. With the card, the dive button dashes instead. True when they do.</summary>
        internal bool StepDash(ref Orders orders)
        {
            if (Boosts.Dashes == 0) return false;
            if (Dashes < Boosts.Dashes && (DashReady += Tick / DashWait * Boosts.DashBack) >= 1)
            {
                Dashes++;
                DashReady = Dashes < Boosts.Dashes ? DashReady - 1 : 1;
            }
            bool wants = orders.Dive;
            orders.Dive = false;
            if (!wants || Dashes == 0 || !IsAlive || !Body.Motor.Dash(orders.Move)) return false;
            if (Dashes-- == Boosts.Dashes) DashReady = 0;
            return true;
        }

        /// <summary>Once a tick. True when it lands.</summary>
        internal bool StepSmack(bool pressed)
        {
            double now = _arena.Time;
            if (pressed) _smackWanted = now;
            var state = Body.Motor.State;
            bool can = !_landing && !Body.IsLimp && (state == RunnerState.Normal || state == RunnerState.WallRunning);
            if (can && now - _smackWanted <= SmackEarly)
            {
                Smacks++;
                _smackedAt = now;
                _smackWanted = double.NegativeInfinity;
                _landing = true;
                Held?.Lower();
            }
            if (!_landing || now - _smackedAt < SmackLands) return false;
            _landing = false;
            return !Body.IsLimp;
        }

        /// <summary>Another computer says they did, and it's landing now.</summary>
        internal void ShowSmack()
        {
            Smacks++;
            _smackedAt = _arena.Time - SmackLands;
            _landing = false;
        }

        /// <summary>A bot's eyes go down in a slide as the player's do.</summary>
        internal void StepEyes()
        {
            float low = WeaponRules.RunnerHeight - Tall;
            EyeUp += (Eyes.Up - low - EyeUp) * (1 - (float)Math.Exp(-LowerRate * Tick));
        }

        internal void Blame(Fighter by, GunDef gun, float damage, double now)
        {
            if (by == this) return;
            if (now - HurtAt[by.Index] > Arena.AssistTime) HurtBy[by.Index] = 0;
            HurtBy[by.Index] += damage;
            HurtAt[by.Index] = LastHurt = now;
            LastHurtBy = by;
            LastHurtWith = gun;
        }

        internal void Forget()
        {
            Array.Clear(HurtBy, 0, HurtBy.Length);
            LastHurtBy = null;
            LastHurtWith = null;
            LastHurt = double.NegativeInfinity;
            _smackedAt = _smackWanted = double.NegativeInfinity;
            _landing = false;
            Dashes = Boosts.Dashes;
            DashReady = 1;
        }
    }
}
