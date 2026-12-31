using System;
using System.Numerics;

namespace FootRace
{
    /// <summary>A gun in someone's hands: rounds left, reloading, how far the recoil has thrown it, and when it can fire again.</summary>
    public sealed class HeldGun
    {
        private const float Tick = (float)CourseRun.Tick;
        private const double Early = 0.15;                 // a press this long before it's ready still counts
        private const float Snap = 32;                     // how quickly the view follows a kick
        private const double PatternRest = 0.3;            // seconds without a shot before the pattern starts again
        private const float EmptyWait = 0.18f;             // before it reloads by itself
        private const double Never = double.NegativeInfinity;

        public readonly GunDef Gun;
        public int Rounds { get; private set; }
        /// <summary>0 when not reloading, then up to 1. With ReloadEach it goes round once for every round.</summary>
        public float Reloading { get; private set; }
        /// <summary>How far charged, 0 to 1.</summary>
        public float Charge { get; private set; }
        /// <summary>How fast a gun that spins up is turning, 0 to 1. It fires at 1.</summary>
        public float Spin { get; private set; }
        /// <summary>Goes up by one at each shot, so it can be drawn.</summary>
        public int Shots { get; private set; }
        /// <summary>Goes up by one at each click of an empty gun.</summary>
        public int Clicks { get; private set; }
        /// <summary>
        /// Degrees the view is thrown off, up (X) and to the right (Y). It settles by itself, so it's added to where the player looks and never written into it.
        /// </summary>
        public Vector2 Kick { get; private set; }
        private Vector2 _kickWas;
        /// <summary>The same part of the way from the last tick to this one, for drawing. Ticks are further apart than frames, so Kick itself moves in jumps.</summary>
        public Vector2 KickAt(float part) => Vector2.Lerp(_kickWas, Kick, part);
        /// <summary>Degrees either side of the aim right now: a shot lands anywhere in that circle. 0 with the sights up, except for guns with many pellets.</summary>
        public float Spread { get; private set; }
        /// <summary>How well charged the last shot was, 0 to 1. Always 1 for guns that don't charge.</summary>
        public float Power { get; private set; } = 1;
        /// <summary>A sound to play this tick apart from the shot itself, like a reload, or null. Bullets.Hear plays it.</summary>
        public string Sound { get; private set; }
        public bool NoReload;

        private const float Widens = 14, Narrows = 7;       // the share of the way a second, when they speed up and slow down
        private const float LowShare = 0.65f;               // of the spread, crouching
        private const float MostPace = 1.4f;

        private float _loose;      // degrees, from the hip
        private Vector2 _thrown;   // where the kick is heading
        private float _bloom;
        private int _inARow, _left; // shots since the pattern began, and still to come in this burst
        private double _next = Never, _burstNext, _lastShot = Never, _pressed = Never, _ready = Never;

        public HeldGun(GunDef gun)
        {
            Gun = gun;
            Rounds = gun.Magazine;
            Spread = _loose = gun.HipSpread;
        }

        private bool Ammo => Gun.Endless || Rounds > 0;
        private double Interval => 1.0 / Gun.Rate;

        /// <summary>Once a tick. Returns how many times it fires in this one.</summary>
        public int Step(Trigger trigger, double now)
        {
            Sound = null;
            _kickWas = Kick;
            Settle(now);
            Spread = SpreadFor(trigger);
            if (trigger.Pressed) _pressed = now;
            if (now >= _ready && _ready > Never) { Sound = Gun.ReadySound; _ready = Never; }

            Turn(trigger);
            if (trigger.Reload) StartReload();
            StepReload(trigger, now);
            if (Reloading > 0) { Charge = 0; return 0; }

            if (!Ammo && _left == 0)
            {
                if (trigger.Pressed) { Clicks++; Sound = "gun_dry"; }
                if (now >= _next && now - _lastShot >= EmptyWait) StartReload();
                return 0;
            }
            return Gun.Mode == FireMode.Charge ? StepCharge(trigger, now) : StepShots(trigger, now);
        }

        /// <summary>Shots are due at set times, not "long enough after the last one", so no part of a tick is lost and rates are exact.</summary>
        private int StepShots(Trigger trigger, double now)
        {
            int fired = 0;
            while (Ammo || _left > 0)
            {
                if (_left > 0)
                {
                    if (!Due(_burstNext, now)) break;
                    _left--;
                    Shoot(trigger, now);
                    fired++;
                    _burstNext += 1.0 / Gun.BurstRate;
                    if (!Ammo) _left = 0;
                    continue;
                }
                bool wanted = Gun.Holds && trigger.Held || now - _pressed <= Early;
                if (!wanted || Gun.SpinUp > 0 && Spin < 1 || !Due(_next, now)) break;
                _pressed = Never;
                if (_next < now - Tick) _next = now; // it was idle, and doesn't save shots up
                if (Gun.Mode == FireMode.Burst)
                {
                    _left = Gun.BurstCount;
                    _burstNext = _next;
                    _next += Interval;
                    continue;
                }
                _next += Interval;
                Shoot(trigger, now);
                fired++;
            }
            return fired;
        }

        private static bool Due(double when, double now) => when <= now + 1e-9;

        private int StepCharge(Trigger trigger, double now)
        {
            if (trigger.Held && Due(_next, now))
            {
                if (Charge == 0) Sound = "gun_charge";
                Charge = Math.Min(1, Charge + Tick / Gun.ChargeTime);
                return 0;
            }
            float charge = Charge;
            Charge = 0;
            if (trigger.Held || charge < Gun.LeastCharge) return 0;
            Power = charge;
            _next = now + Interval;
            Shoot(trigger, now);
            return 1;
        }

        private void Shoot(Trigger trigger, double now)
        {
            if (!Gun.Endless) Rounds--;
            Shots++;
            _lastShot = now;
            if (Gun.ReadySound != null) _ready = now + Interval * 0.4;
            _thrown = PatternAt(_inARow++) * (trigger.Aimed ? Gun.AimKick : 1);
            _bloom = Math.Clamp(_bloom + Gun.Bloom, -Gun.MostBloom, Gun.MostBloom);
        }

        /// <summary>Where the pattern is at a shot. Past its end it goes back and forth over the last few.</summary>
        private Vector2 PatternAt(int shot)
        {
            var path = Gun.Pattern;
            if (shot < path.Length) return path[shot];
            int loop = Math.Min(Gun.KickLoop, path.Length);
            if (loop < 2) return path[path.Length - 1];
            int over = (shot - path.Length + 1) % (2 * (loop - 1));
            return path[path.Length - 1 - (over < loop ? over : 2 * (loop - 1) - over)];
        }

        /// <summary>Recoil and bloom come back once it's been longer than usual since the last shot.</summary>
        private void Settle(double now)
        {
            double since = now - _lastShot, wait = Gun.Mode == FireMode.Automatic ? 1.25 / Gun.Rate : Gun.Mode == FireMode.Burst ? 1.25 / Gun.BurstRate : 0.06;
            if (since > wait)
            {
                _thrown *= (float)Math.Exp(-Gun.KickSettle * Tick);
                if (_thrown.LengthSquared() < 1e-4f) _thrown = Vector2.Zero;
                _bloom = _bloom > 0 ? Math.Max(0, _bloom - Gun.BloomSettle * Tick) : Math.Min(0, _bloom + Gun.BloomSettle * Tick);
            }
            if (since > PatternRest) _inARow = 0;
            Kick += (_thrown - Kick) * (1 - (float)Math.Exp(-Snap * Tick));
            if (_thrown == Vector2.Zero && Kick.LengthSquared() < 1e-4f) Kick = Vector2.Zero;
        }

        /// <summary>From the hip it's a circle that grows with how fast they go. With the sights up, shots go exactly where they point.</summary>
        private float SpreadFor(Trigger trigger)
        {
            float wants = (Gun.HipSpread + (trigger.InAir ? Gun.AirSpread : Gun.MoveSpread * Math.Min(trigger.Pace, MostPace))) * (trigger.Low && !trigger.InAir ? LowShare : 1);
            _loose += (wants - _loose) * (1 - (float)Math.Exp(-(wants > _loose ? Widens : Narrows) * Tick));
            if (Math.Abs(wants - _loose) < 1e-3f) _loose = wants;
            return trigger.Aimed ? Gun.AimSpread : Math.Max(0, _loose + _bloom);
        }

        /// <summary>Aiming keeps the barrels turning, so it's ready to fire.</summary>
        private void Turn(Trigger trigger)
        {
            if (Gun.SpinUp <= 0) return;
            bool on = (trigger.Held || trigger.Aimed) && Reloading == 0 && Ammo;
            if (on && Spin == 0) Sound = "gun_spin_up";
            Spin = Math.Clamp(Spin + (on ? Tick / Gun.SpinUp : -Tick / (Gun.SpinUp * 1.3f)), 0, 1);
            if (Spin > 0.9999f) Spin = 1;
        }

        private void StartReload()
        {
            if (NoReload || Gun.Endless || Reloading > 0 || Rounds >= Gun.Magazine || _left > 0) return;
            Reloading = 1e-4f;
            Charge = 0;
            _ready = Never;
            if (!Gun.ReloadEach) Sound = Gun.ReloadSound;
        }

        private void StepReload(Trigger trigger, double now)
        {
            if (Reloading <= 0) return;
            if (Gun.ReloadEach && Rounds > 0 && trigger.Pressed) { Reloading = 0; return; }
            Reloading += Tick / Gun.ReloadTime;
            if (Reloading < 0.9999f) return;
            if (!Gun.ReloadEach)
            {
                Rounds = Gun.Magazine;
                Reloading = 0;
                return;
            }
            Rounds++;
            Sound = Gun.ReloadSound;
            Reloading = Rounds < Gun.Magazine ? 1e-4f : 0;
        }

        /// <summary>Out of the way while the hand does something else: no reload, charge or press carries on.</summary>
        internal void Lower()
        {
            Reloading = Charge = 0;
            _pressed = _ready = Never;
            _left = 0;
        }

        /// <summary>Fired on another computer, so only the rounds and the look of it matter here.</summary>
        internal void Spend()
        {
            if (!Gun.Endless && Rounds > 0) Rounds--;
            Shots++;
        }

        /// <summary>Comes to hand in place of another, whose kick carries on from where it was, so the view doesn't jump.</summary>
        internal void TakeOver(HeldGun other)
        {
            if (other == null || other == this) return;
            Kick = other.Kick;
            _kickWas = other._kickWas;
            _thrown = other.Kick = other._kickWas = other._thrown = Vector2.Zero;
        }

        /// <summary>Full again, for modes that hand out bullets.</summary>
        public void Refill() => Load(Gun.Magazine);

        /// <summary>Exactly this many rounds and no reloading: One in the Chamber.</summary>
        public void Load(int rounds)
        {
            Rounds = rounds;
            Reloading = 0;
        }
    }
}
