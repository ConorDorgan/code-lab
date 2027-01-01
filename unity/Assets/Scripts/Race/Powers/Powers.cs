using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>A circle on the ground that something is about to land in.</summary>
    public sealed class Strike
    {
        /// <summary>Which pick-up it's from: a bolt of the storm's, or a meteor.</summary>
        public string Item;
        public Racer From;
        public Vector3 At;
        public float Radius;
        /// <summary>When it was aimed, and when it lands.</summary>
        public double Aimed, Lands;
        /// <summary>The platform it's marked on, and which it moves with.</summary>
        internal Block On;
        public bool IsBolt => Item == Loot.Storm;
    }

    /// <summary>Strikes that keep coming down on one runner: a storm cloud over them, or a shower of meteors.</summary>
    public sealed class Barrage
    {
        public string Item;
        public Racer From, Over;
        /// <summary>The middle of it, which lags a little behind them.</summary>
        public Vector3 At;
        public double Began, Ends;
        internal double Next;
        internal int Count;
    }

    /// <summary>A homing chicken. Once it dives it can't turn any more.</summary>
    public sealed class Hunter
    {
        public Racer From, To;
        public Vector3 At, Way;
        public double Began;
        public bool Dives;
        internal double DivedAt;
    }

    /// <summary>A hot potato on someone.</summary>
    public sealed class Spud
    {
        public Racer From, On;
        public double Blows, Stuck;
        /// <summary>Who it was just passed from, so it doesn't go straight back.</summary>
        internal Racer Before;
        internal Block Flag;
    }

    /// <summary>A shockwave rolling along the course.</summary>
    public sealed class Surge
    {
        public Racer From;
        public float Start, At;
        internal readonly HashSet<Racer> Met = new HashSet<Racer>();
    }

    /// <summary>The trouble the player is in, for the warning on the screen.</summary>
    public readonly struct Threat
    {
        public readonly string Item, Words;
        /// <summary>How much of it is left, 0 to 1.</summary>
        public readonly float Left;
        /// <summary>Right now, rather than soon.</summary>
        public readonly bool Urgent;
        public Threat(string item, string words, float left, bool urgent) => (Item, Words, Left, Urgent) = (item, words, left, urgent);
    }

    /// <summary>
    /// The big pick-ups. Each has a warning and a way out. Online, everyone's computer runs all of them to draw them, but what happens to a runner is decided
    /// by that runner's own: it aims the strikes at them, says when they're hit, and sends curses back off their mirror.
    /// </summary>
    public sealed class Powers
    {
        private const float Tick = (float)CourseRun.Tick;
        private const int MostStrikes = 60, MostOfEach = 8;

        // The storm gets quicker as it goes. A runner who carries on as they are is hit; stopping, turning or sliding gets them out.
        public const float StormTime = 6.5f, StormWarning = 0.9f, BoltRadius = 2;
        private const float StormArrives = 1.1f, StormSlow = 1.15f, StormQuick = 0.65f;
        public const float MeteorTime = 5.5f, MeteorWarning = 1.15f, MeteorRadius = 2, MeteorDamage = 40;
        private const float MeteorGap = 0.34f, MeteorSpread = 7, MeteorPush = 9, MeteorLift = 7;
        private const float SmallestShare = 0.32f; // of a narrow platform, so there's always room beside it

        public const float HunterSpeed = 21, HunterDive = 20, HunterDives = 10, HunterReach = 1.5f, BatReach = 4.5f;
        private const float HunterTurn = 3.2f, HunterUp = 3.2f, HunterTime = 14, HunterBlast = 2.6f, HunterDamage = 55;

        public const float PotatoTime = 9, PotatoReach = 2.3f, PotatoBlast = 4.5f, PotatoDamage = 75;
        private const float PotatoRest = 0.8f; // before it can be passed on again

        public const float WaveSpeed = 26, WaveReach = 130;
        private const float WaveDamage = 12;

        public const float RideSpeed = 27, RideFurthest = 95, RideLeast = 12, RideBehind = 4;
        private const float RideUp = 2.4f, RideKnock = 2.2f;

        public const float MirrorTime = 12;
        public const float TrickReach = 1.5f, TrickDamage = 25;
        private const float AimDegrees = 9, AimRange = 130;

        public readonly List<Strike> Strikes = new List<Strike>();
        public readonly List<Barrage> Barrages = new List<Barrage>();
        public readonly List<Hunter> Hunters = new List<Hunter>();
        public readonly List<Spud> Spuds = new List<Spud>();
        public readonly List<Surge> Surges = new List<Surge>();

        private readonly Race _race;
        private readonly HashSet<Racer> _ridden = new HashSet<Racer>();
        private double _grudge; // until a dummy next fights back

        public Powers(Race race)
        {
            _race = race;
            _grudge = 6;
        }

        private double Now => _race.Run.Time;
        private RunnerBody You => _race.You;
        private Show Show => _race.Show;

        /// <summary>Does this computer decide what happens to them?</summary>
        private bool IsMine(Racer racer) => !(racer is Ghost);

        // ---------- How far behind, and who to pick on ----------

        /// <summary>Metres behind the leader, 0 for the leader, or null when there's nobody else.</summary>
        public float? Behind
        {
            get
            {
                float? first = null;
                foreach (var r in _race.Others)
                    if (!HasLeft(r)) first = Math.Max(first ?? float.MinValue, r.Position.Z);
                return first is float z ? Math.Max(0, z - You.Position.Z) : (float?)null;
            }
        }

        private static bool HasLeft(Racer r) => r is Ghost g && g.HasLeft;

        private IEnumerable<Racer> Open => _race.Others.Where(r => !r.Gone);

        private Racer Front => Open.OrderByDescending(r => r.Position.Z).FirstOrDefault();

        /// <summary>Who to curse: whoever is in front. With only dummies, the closest one ahead, so the player sees what happens.</summary>
        private Racer Leader => Open.Any(r => r is Ghost) ? Front : Ahead ?? Front;

        private Racer Ahead => Open.Where(r => r.Position.Z > You.Position.Z).OrderBy(r => r.Position.Z).FirstOrDefault();

        /// <summary>The next one ahead, or for the leader whoever is closest behind.</summary>
        private Racer NextAhead => Ahead ?? Leader;

        /// <summary>Whoever is in the middle of the view, if anyone is.</summary>
        private Racer AimedAt()
        {
            Vector3 eye = WeaponRules.Middle(You.Body), way = Vector3.Normalize(_race.Aim.Point() - eye);
            float best = (float)Math.Cos(AimDegrees * Math.PI / 180);
            Racer found = null;
            foreach (var r in Open)
            {
                var to = WeaponRules.Middle(r.Body) - eye;
                float away = to.Length();
                if (away < 0.1f || away > AimRange || Vector3.Dot(to / away, way) < best) continue;
                best = Vector3.Dot(to / away, way);
                found = r;
            }
            return found;
        }

        /// <summary>Who one of these would be used on right now, or null if it isn't that kind of thing or there's nobody.</summary>
        public Racer Target(string item) =>
            item == Loot.Storm ? AimedAt() ?? Leader : item == Loot.Potato ? AimedAt() ?? NextAhead : item == Loot.Meteors || item == Loot.Chicken ? Leader : null;

        // ---------- Using them ----------

        /// <summary>Returns true if it was used up.</summary>
        public bool Use(string item)
        {
            switch (item)
            {
                case Loot.Mirror:
                    You.Mirror = MirrorTime;
                    _race.Net?.Used(item);
                    Show.Sound("mirror_up");
                    return true;
                case Loot.Wave:
                    _race.Net?.Used(item);
                    Cast(item, You, null);
                    return true;
                case Loot.Rocket: return Launch();
            }
            var target = Target(item);
            if (target == null)
            {
                Show.Note("Nobody to use it on", "Wait until someone is running.");
                return false;
            }
            _race.Net?.Used(item, target);
            Cast(item, You, target);
            return true;
        }

        /// <summary>Starts one, whoever it's from. Every computer does this for everyone's.</summary>
        internal void Cast(string item, Racer from, Racer target)
        {
            bool atYou = target == You;
            if (atYou && Reflects(item, from)) return;
            switch (item)
            {
                case Loot.Storm: case Loot.Meteors:
                    if (Barrages.Count >= MostOfEach) return;
                    bool storm = item == Loot.Storm;
                    Barrages.Add(new Barrage { Item = item, From = from, Over = target, At = target.Position, Began = Now, Ends = Now + (storm ? StormTime : MeteorTime), Next = Now + (storm ? StormArrives : 0.3) });
                    Heard("thunder", target, atYou || from == You);
                    break;
                case Loot.Chicken:
                    if (Hunters.Count >= MostOfEach) return;
                    var way = Flat(target.Position - from.Position);
                    Hunters.Add(new Hunter { From = from, To = target, At = from.Position + Vector3.UnitY * HunterUp / 2 + way, Way = Vector3.Normalize(way + Vector3.UnitY * 0.5f), Began = Now });
                    Heard("chicken_launch", from, atYou || from == You);
                    break;
                case Loot.Potato:
                    if (Spuds.Count >= MostOfEach) return;
                    Spuds.Add(new Spud { From = from, On = target, Blows = Now + PotatoTime, Stuck = Now, Flag = FlagOf(target) });
                    Heard("potato_stick", target, atYou || from == You);
                    break;
                case Loot.Wave:
                    if (Surges.Count >= MostOfEach) return;
                    Surges.Add(new Surge { From = from, Start = from.Position.Z, At = from.Position.Z });
                    Heard("wave_start", from, true);
                    break;
            }
        }

        private void Heard(string sound, Racer at, bool close)
        {
            if (close) Show.Sound(sound); else _race.SoundAt(sound, at.Position, 70);
        }

        /// <summary>The player's mirror sends a curse back to whoever it's from, once.</summary>
        private bool Reflects(string item, Racer from)
        {
            if (You.Mirror <= 0 || from == null || from == You || HasLeft(from)) return false;
            You.Mirror = 0;
            _race.Net?.Reflected(item, from);
            Show.Sound("mirror_back");
            Show.Puff(You.Position, "#dff6ff", 1.6f);
            Show.Note("Right back at them!", $"Your mirror returned the {Loot.Find(item).Name}.");
            Cast(item, You, from);
            return true;
        }

        /// <summary>Online, someone's mirror or chicken bat sent this back: it's gone from them and after whoever cast it.</summary>
        internal void SeeReflected(string item, Racer by, Racer to)
        {
            Forget(item, by);
            Show.Puff(by.Position, "#dff6ff", 1.6f);
            _race.SoundAt("mirror_back", by.Position);
            if (to == null) return;
            if (to == You) Show.Note("It’s coming back!", "They sent it straight back at you.");
            Cast(item, by, to);
        }

        /// <summary>Online, whatever this was on them is over: it blew up here, or it's gone without a bang.</summary>
        internal void SeeOver(string item, Racer on, Vector3 at, bool bang)
        {
            Forget(item, on);
            if (bang) Blow(item, at, on);
            else if (item == Loot.Potato) _race.SoundAt("potato_fizzle", at);
        }

        internal void SeeStrike(string item, Racer over, Vector3 at)
        {
            var barrage = Barrages.Find(b => b.Item == item && b.Over == over);
            if (barrage != null) Mark(barrage, at);
        }

        internal void SeePassed(Racer from, Racer to, float left)
        {
            var spud = Spuds.Find(s => s.On == from);
            if (spud == null || to == null) return;
            spud.Blows = Now + Math.Clamp(left, 0.5f, PotatoTime);
            Pass(spud, to);
        }

        private void Forget(string item, Racer on)
        {
            Barrages.RemoveAll(b => b.Item == item && b.Over == on);
            if (item == Loot.Chicken) Hunters.RemoveAll(h => h.To == on);
            if (item == Loot.Potato) Spuds.RemoveAll(s => s.On == on);
        }

        // ---------- Every tick ----------

        public void Step()
        {
            You.Mirror = Math.Max(0, You.Mirror - Tick);
            Barrages.RemoveAll(StepBarrage);
            Strikes.RemoveAll(StepStrike);
            Hunters.RemoveAll(StepHunter);
            for (int i = Spuds.Count - 1; i >= 0; i--) if (StepSpud(Spuds[i])) Spuds.RemoveAt(i);
            Surges.RemoveAll(StepSurge);
            if (You.IsRiding) KnockAside();
            if (_race.Rules.FightBack && _race.Net == null) FightBack();
        }

        /// <summary>Returns true once it's over. It has done its work when they're out, so nobody is struck twice by one.</summary>
        private bool StepBarrage(Barrage b)
        {
            if (Now >= b.Ends || b.Over.Gone && Now > b.Began + 0.5 || HasLeft(b.Over)) return true;
            var to = b.Over.Position;
            b.At = Vector3.Lerp(b.At, to, 1 - (float)Math.Exp(-Tick * 4));
            if (!IsMine(b.Over) || Now < b.Next) return false;
            bool storm = b.Item == Loot.Storm;
            float done = (float)((Now - b.Began) / (b.Ends - b.Began)), warning = storm ? StormWarning : MeteorWarning;
            if (Now + warning > b.Ends + 0.4) return false;
            b.Next = Now + (storm ? StormSlow + (StormQuick - StormSlow) * done : MeteorGap);
            // The storm aims at where they'll be. Every third meteor does too, and the rest land around them.
            bool aimed = storm || b.Count % 3 == 0;
            b.Count++;
            float spread = aimed ? 0.5f : MeteorSpread;
            var v = b.Over.Velocity;
            bool found = false;
            Vector3 at = default;
            // Nothing lands where there's no platform, so the ones that aren't aimed get a few tries.
            for (int tries = aimed ? 1 : 4; tries > 0 && !found; tries--)
                found = Ground(to + new Vector3(v.X, 0, v.Z) * warning + new Vector3(Luck(spread), 0, Luck(spread) + (aimed ? 0 : 3)), out at, out _);
            if (!found) return false;
            Mark(b, at);
            _race.Net?.Struck(b.Item, at);
            return false;
        }

        private float Luck(float most) => (float)(_race.Rng.NextDouble() * 2 - 1) * most;

        /// <summary>The nearest place on top of a platform, within a few metres.</summary>
        private bool Ground(Vector3 spot, out Vector3 at, out Block on)
        {
            const float reach = 3.5f, apart = 9;
            float best = reach * reach;
            (at, on) = (spot, null);
            foreach (var b in _race.Run.Blocks)
            {
                if (b.IsGone || b.Kind == PlatformKind.Wall || Math.Abs(b.Y - spot.Y) > apart) continue;
                float x = (float)Math.Clamp(spot.X, b.X - b.Width / 2, b.X + b.Width / 2), z = (float)Math.Clamp(spot.Z, b.Z - b.Length / 2, b.Z + b.Length / 2);
                float away = (x - spot.X) * (x - spot.X) + (z - spot.Z) * (z - spot.Z);
                if (away > best || on != null && away == best && b.Y < on.Y) continue;
                best = away;
                on = b;
                at = new Vector3(x, (float)b.Y, z);
            }
            return on != null;
        }

        private void Mark(Barrage b, Vector3 at)
        {
            if (Strikes.Count >= MostStrikes) return;
            bool storm = b.Item == Loot.Storm;
            float radius = storm ? BoltRadius : MeteorRadius;
            if (Ground(at, out at, out var on)) radius = Math.Max(1.1f, Math.Min(radius, SmallestShare * (float)Math.Min(on.Width, on.Length)));
            Strikes.Add(new Strike { Item = b.Item, From = b.From, At = at, On = on, Radius = radius, Aimed = Now, Lands = Now + (storm ? StormWarning : MeteorWarning) });
            _race.SoundAt(storm ? "storm_mark" : "meteor_fall", at, 45);
        }

        private bool StepStrike(Strike s)
        {
            if (s.On != null) s.At += new Vector3((float)s.On.Moved, (float)s.On.Rose, 0);
            if (Now < s.Lands) return false;
            _race.SoundAt(s.IsBolt ? "lightning_strike" : "meteor_hit", s.At, 80);
            Show.Struck(s);
            foreach (var r in Near(s.At, s.Radius, s.IsBolt ? 14 : 3.5f))
            {
                var away = Flat(r.Position - s.At);
                if (s.IsBolt) Hit(r, s.Item, s.From, new ShoveHit { Damage = 1000, Knockback = Vector3.UnitY * 5 });
                else Hit(r, s.Item, s.From, new ShoveHit { Damage = MeteorDamage, Knockback = away * MeteorPush + Vector3.UnitY * MeteorLift, Stun = 0.9f });
            }
            return true;
        }

        /// <summary>Those here that this computer decides about, dogs too.</summary>
        private List<Racer> Near(Vector3 at, float reach, float up) =>
            _race.All.Where(r => !r.Gone && IsMine(r) && Race.Apart(r.Position, at) < reach && r.Position.Y > at.Y - 1.5f && r.Position.Y < at.Y + up).ToList();

        /// <summary>Does something to one of them, unless they're safe or a shield takes it. True if it did.</summary>
        internal bool Hit(Racer r, string item, Racer from, ShoveHit hit)
        {
            if (r.Gone || Now < r.Body.ImmuneUntil || !r.Effects.TakeHit()) return false;
            r.Body.ImmuneUntil = Now + ShoveRules.ImmunityAfterHit;
            hit.TargetId = r.Body.PlayerId;
            r.Take(hit);
            if (r is DogBody) return true;
            if (r == You && from != null && from != You) _race.Net?.Got(item, from, You.Gone);
            if (from == You && r != You) Got(item, r, r.Gone);
            return true;
        }

        /// <summary>One of the player's got someone.</summary>
        internal void Got(string item, Racer who, bool finished)
        {
            string name = who is Ghost g ? g.Name : "a dummy";
            Show.Marker(finished);
            Show.Note($"Got {name}!", $"Your {Loot.Find(item)?.Name ?? "pick-up"} {(finished ? "finished them off." : "hit them.")}");
        }

        // ---------- The chicken ----------

        private bool StepHunter(Hunter h)
        {
            if (HasLeft(h.To)) return true;
            if (Now > h.Began + HunterTime) { Blow(Loot.Chicken, h.At, null); return true; }
            bool up = Now < h.Began + 0.35 || h.To.Gone;
            var middle = h.To.Position + Vector3.UnitY * 0.8f;
            float away = Vector3.Distance(h.At, middle);
            if (!h.Dives)
            {
                // Above the course until it's close. Then it picks where they're going to be, and that's that.
                if (!up && away < HunterDives)
                {
                    h.Dives = true;
                    h.DivedAt = Now;
                    var v = h.To.Velocity;
                    float time = away / Math.Max(6, HunterDive - 0.6f * v.Z);
                    h.Way = Vector3.Normalize(middle + new Vector3(v.X, 0, v.Z) * time - h.At);
                    Heard("chicken_dive", h.To, h.To == You);
                }
                else
                {
                    var aim = Vector3.Normalize(middle + Vector3.UnitY * HunterUp - h.At);
                    h.Way = Vector3.Normalize(Vector3.Lerp(h.Way, aim, Math.Min(1, HunterTurn * Tick * 2)));
                }
            }
            var step = h.Way * ((h.Dives ? HunterDive : HunterSpeed) * Tick);
            bool lands = h.Dives && !_race.Run.Clear(h.At, h.At + step);
            h.At += step;
            if (!IsMine(h.To)) return h.Dives && Now > h.DivedAt + 2.5; // their computer says how it ends
            bool hits = h.Dives && Vector3.Distance(h.At, middle) < HunterReach && !h.To.Gone;
            if (!hits && !lands && !(h.Dives && Now > h.DivedAt + 1.6)) return false;
            if (h.To == You)
            {
                _race.Net?.Over(Loot.Chicken, h.At, true);
                if (!hits && !You.Gone && Race.Apart(h.At, You.Position) > HunterBlast) Show.Note("Dodged it!");
            }
            Blow(Loot.Chicken, h.At, hits ? h.To : null, h.From);
            return true;
        }

        /// <summary>The player's swing landed: a chicken close enough goes back to whoever sent it.</summary>
        internal bool Bat()
        {
            var h = Hunters.Find(x => x.To == You && Vector3.Distance(x.At, You.Position + Vector3.UnitY) < BatReach);
            if (h == null) return false;
            Hunters.Remove(h);
            Show.Sound("chicken_bat");
            Show.Smacked();
            bool back = h.From != null && h.From != You && !HasLeft(h.From);
            _race.Net?.Reflected(Loot.Chicken, back ? h.From : null);
            Show.Note("What a hit!", back ? "You sent it straight back." : "");
            if (back) Cast(Loot.Chicken, You, h.From);
            return true;
        }

        /// <summary>A chicken or potato goes off. Each computer works out what that does to its own player.</summary>
        private void Blow(string item, Vector3 at, Racer on, Racer from = null)
        {
            bool potato = item == Loot.Potato;
            float reach = potato ? PotatoBlast : HunterBlast, damage = potato ? PotatoDamage : HunterDamage;
            _race.SoundAt("power_boom", at, 90);
            Show.Boom(at, potato ? reach : reach * 1.5f);
            foreach (var r in Near(at - Vector3.UnitY * 1.5f, reach, 5))
            {
                float close = 1 - 0.5f * (float)Race.Apart(r.Position, at) / reach;
                var way = Flat(r.Position - at);
                Hit(r, item, from, new ShoveHit { Damage = (r == on ? 1 : 0.5f) * close * damage, Knockback = way * (11 * close) + Vector3.UnitY * 8, Stun = 1.1f });
            }
        }

        // ---------- The potato ----------

        /// <summary>The last checkpoint someone has reached.</summary>
        private Block FlagOf(Racer r)
        {
            if (r == You) return You.Checkpoint;
            Block last = null;
            foreach (var b in _race.Run.Blocks)
                if (b.Plan.IsCheckpoint && b.Z - b.Length / 2 <= r.Position.Z) last = b;
            return last;
        }

        private bool StepSpud(Spud s)
        {
            if (HasLeft(s.On)) return true;
            if (!IsMine(s.On)) return Now > s.Blows + 2;
            if (s.On.Gone || s.On == You && You.Checkpoint.Z > s.Flag.Z)
            {
                if (s.On == You)
                {
                    _race.Net?.Over(Loot.Potato, You.Position, false);
                    if (!You.IsDown) Show.Note("Phew!", "The checkpoint put the potato out.");
                }
                Heard("potato_fizzle", s.On, s.On == You);
                return true;
            }
            if (Now >= s.Blows)
            {
                var at = s.On.Position + Vector3.UnitY;
                if (s.On == You) _race.Net?.Over(Loot.Potato, at, true);
                Blow(Loot.Potato, at, s.On, s.From);
                return true;
            }
            if (Now < s.Stuck + PotatoRest) return false;
            var next = _race.All.FirstOrDefault(r => r != s.On && !(r is DogBody) && !r.Gone && (r != s.Before || Now > s.Stuck + 2 * PotatoRest) && Spuds.All(o => o.On != r)
                && Vector3.Distance(r.Position, s.On.Position) < PotatoReach);
            if (next == null) return false;
            if (s.On == You) _race.Net?.Passed(next, (float)(s.Blows - Now));
            Pass(s, next);
            return false;
        }

        private void Pass(Spud s, Racer to)
        {
            bool yours = s.On == You;
            (s.From, s.Before, s.On, s.Stuck, s.Flag) = (s.On, s.On, to, Now, FlagOf(to)); // whoever passes it on gets the credit
            Heard("potato_stick", to, yours || to == You);
            if (yours) Show.Note("Passed it on!", "Now get away from them.");
        }

        // ---------- The shockwave ----------

        private bool StepSurge(Surge w)
        {
            float before = w.At;
            w.At += WaveSpeed * Tick;
            foreach (var r in _race.All)
            {
                if (r == w.From || r.Gone || !IsMine(r) || r.Position.Z < before - 1 || r.Position.Z > w.At || r.Position.Z < w.Start + 1 || !w.Met.Add(r)) continue;
                if (r == You && You.Standing == null) { Show.Note("Jumped it!"); continue; }
                if (r == You) Show.Sound("shove_hit");
                Hit(r, Loot.Wave, w.From, new ShoveHit { Damage = WaveDamage, Knockback = new Vector3(0, 7.5f, 2), Stun = 1 });
            }
            return w.At > w.Start + WaveReach;
        }

        // ---------- The rocket ----------

        /// <summary>It sets you down on the last solid platform within reach that's still behind the leader, and never at the finish.</summary>
        private bool Launch()
        {
            float from = You.Position.Z, to = from + RideFurthest;
            if (Front is Racer first && first.Position.Z > from + RideLeast) to = Math.Min(to, first.Position.Z - RideBehind);
            Block land = null;
            foreach (var b in _race.Run.Blocks)
                if (!b.Finish && !b.IsGone && b.IsSafe && b.Z > from + RideLeast && b.Z <= to && (land == null || b.Z > land.Z || b.Z == land.Z && b.Y > land.Y)) land = b;
            if (land == null)
            {
                Show.Note("Not enough room", "There’s nowhere ahead to land that’s behind the leader.");
                return false;
            }
            _ridden.Clear();
            You.Ride(Path(land), RideSpeed);
            _race.Net?.Used(Loot.Rocket);
            Show.Sound("rocket_launch");
            return true;
        }

        /// <summary>Over the middle of each platform on the way, and then down onto the last.</summary>
        private List<Vector3> Path(Block land)
        {
            var path = new List<Vector3> { You.Position };
            float from = You.Position.Z + 5, to = (float)land.Z;
            for (float z = from; z < to - 3; z += 4)
            {
                // Steered by whatever is under it, and high enough for everything near.
                float across = 0, count = 0, top = float.MinValue;
                foreach (var b in _race.Run.Blocks)
                {
                    if (b.Z - b.Length / 2 > z + 4 || b.Z + b.Length / 2 < z - 4) continue;
                    if (b.Kind != PlatformKind.Wall) { float share = (float)Math.Min(b.Width * b.Length, 100); across += (float)b.X * share; count += share; }
                    top = Math.Max(top, (float)b.Y);
                }
                var last = path[path.Count - 1];
                path.Add(new Vector3(count > 0 ? across / count : last.X, top > float.MinValue ? top + RideUp : last.Y, z));
            }
            // Rounded off, so it flies in curves.
            for (int pass = 0; pass < 3; pass++)
                for (int i = 1; i < path.Count - 1; i++)
                {
                    var (a, b, c) = (path[i - 1], path[i], path[i + 1]);
                    var mid = (a + b * 2 + c) / 4;
                    path[i] = new Vector3(mid.X, Math.Max(mid.Y, i > 1 ? b.Y - 0.6f : 0), b.Z);
                }
            path.Add(new Vector3((float)land.X, (float)land.Y + 0.2f, to));
            return path;
        }

        private void KnockAside()
        {
            foreach (var r in _race.Everyone)
            {
                if (r.Gone || _ridden.Contains(r) || Vector3.Distance(r.Position, You.Position) > RideKnock) continue;
                _ridden.Add(r);
                if (Now < r.Body.ImmuneUntil || !r.Effects.TakeHit()) continue;
                float side = r.Position.X >= You.Position.X ? 1 : -1;
                r.Body.ImmuneUntil = Now + ShoveRules.ImmunityAfterHit;
                r.Take(new ShoveHit { TargetId = r.Body.PlayerId, Damage = 15, Knockback = new Vector3(side * 9, 6, 4), Stun = 0.9f });
                Show.Sound("shove_hit");
            }
        }

        // ---------- Alone ----------

        /// <summary>A rule for practising: dummies you've passed use the same things on you.</summary>
        private void FightBack()
        {
            if (!_race.Started || You.Gone || Barrages.Count + Hunters.Count + Spuds.Count + Surges.Count > 0) return;
            if ((_grudge -= Tick) > 0) return;
            var dummy = _race.Dummies.Where(d => !d.Gone && d.Position.Z < You.Position.Z - 6).OrderByDescending(d => d.Position.Z).FirstOrDefault();
            if (dummy == null) { _grudge = 1; return; }
            _grudge = 7 + _race.Rng.NextDouble() * 5;
            string[] curses = { Loot.Storm, Loot.Meteors, Loot.Chicken, Loot.Potato, Loot.Wave };
            Cast(curses[_race.Rng.NextInt(curses.Length)], dummy, You);
        }

        // ---------- What to warn the player about ----------

        /// <summary>The worst thing that's after the player, or null.</summary>
        public Threat? Danger
        {
            get
            {
                if (You.Gone) return null;
                foreach (var h in Hunters)
                    if (h.To == You) return new Threat(Loot.Chicken, h.Dives ? "Dodge or swing!" : "A chicken is after you. Get ready to swing!", Math.Clamp(Vector3.Distance(h.At, You.Position) / 50, 0, 1), h.Dives || Vector3.Distance(h.At, You.Position) < 14);
                foreach (var w in Surges)
                {
                    float gap = You.Position.Z - w.At, time = gap / Math.Max(4, WaveSpeed - You.Velocity.Z);
                    if (w.From != You && gap > 0 && time < 2.2f && You.Position.Z < w.Start + WaveReach) return new Threat(Loot.Wave, time < 0.5f ? "Jump!" : "Shockwave coming. Get ready to jump!", time / 2.2f, time < 0.5f);
                }
                foreach (var s in Spuds)
                    if (s.On == You) return new Threat(Loot.Potato, "Touch someone to pass it on, or reach a checkpoint!", (float)((s.Blows - Now) / PotatoTime), s.Blows - Now < 3);
                foreach (var b in Barrages)
                    if (b.Over == You) return new Threat(b.Item, b.Item == Loot.Storm ? "Stay out of the circles. Keep changing direction!" : "Meteors! Stay out of the circles.", (float)((b.Ends - Now) / (b.Ends - b.Began)),
                        Strikes.Any(s => s.Item == b.Item && Race.Apart(s.At, You.Position) < s.Radius));
                return null;
            }
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.Y = 0;
            return v.LengthSquared() < 1e-4f ? Vector3.UnitZ : Vector3.Normalize(v);
        }
    }
}
