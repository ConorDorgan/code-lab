using System;
using System.Numerics;
using FootRace.Core;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>How good a bot is. Times in seconds, angles in degrees.</summary>
    internal sealed class BotSkill
    {
        public float LeastReact, MostReact; // from seeing someone to the first shot
        public float TurnSpeed;             // a second, at most
        public float FirstMiss, LastMiss;   // how far off the aim is at first, and once it's been on them for a while
        public float Settles;               // seconds to get from one to nearly the other
        public float Heads;                 // share of the time they go for the head
        public float Recoil;                // share of the kick they hold down
        public float Leads;                 // how well they allow for where someone will be
        public float Dodges;                // how lively their footwork is

        public static readonly BotSkill[] All =
        {
            new BotSkill { LeastReact = 0.5f, MostReact = 0.6f, TurnSpeed = 190, FirstMiss = 13, LastMiss = 5.5f, Settles = 1.5f, Heads = 0, Recoil = 0.3f, Leads = 0.4f, Dodges = 0.35f },
            new BotSkill { LeastReact = 0.35f, MostReact = 0.48f, TurnSpeed = 300, FirstMiss = 7.5f, LastMiss = 2.8f, Settles = 1, Heads = 0.15f, Recoil = 0.6f, Leads = 0.75f, Dodges = 0.7f },
            new BotSkill { LeastReact = 0.25f, MostReact = 0.34f, TurnSpeed = 430, FirstMiss = 3.8f, LastMiss = 1.1f, Settles = 0.65f, Heads = 0.35f, Recoil = 0.85f, Leads = 0.95f, Dodges = 1 },
        };
    }

    /// <summary>
    /// Plays for someone, with nothing a player hasn't got: it moves by Orders, fires by Trigger, and knows only what it has seen, heard or felt.
    /// It looks for at most two people a tick, so a full arena of bots is cheap.
    /// </summary>
    public sealed class Bot
    {
        /// <summary>Good names for riggers.</summary>
        public static readonly string[] Names = { "Winch", "Shackle", "Bolt", "Gantry", "Rivet", "Pulley", "Davit", "Cleat", "Spanner", "Toggle", "Hoist", "Grommet" };

        private const float Tick = Arena.Tick;
        private const float SeesFar = 90, SeesAround = 3.5f, HearsFar = 38;
        private const float Cone = 0.42f;             // cosine of half of what they can see at once
        private const float Forgets = 6, Fresh = 0.2f; // seconds
        private const float StuckAfter = 1.6f, Moved = 1.2f;
        private const float FollowsFor = 2.5f;        // chasing someone who's gone out of sight

        /// <summary>What it knows about one of the others.</summary>
        private struct Sight
        {
            public bool Sees;
            public double SeenAt, NoticedAt, ReadyAt;
            public Vector3 At, Way; // when it last knew, and how fast they were going
        }

        private readonly Arena _arena;
        private readonly Fighter _me;
        private readonly BotSkill _skill;
        private readonly Rng _rng;
        private readonly ArenaWalker _walk;
        private readonly Sight[] _known = new Sight[Arena.Most];

        private Fighter _target;
        private int _looked;                          // whose turn it is to be looked for
        private double _choose, _rethink, _swapAt, _tapAt, _burstAt, _restUntil, _sideAt, _hopAt, _slideUntil, _nextRun, _driftAt, _hideAt, _smackAt, _dashAt;
        private const float SmackFrom = 2.6f, ChargeFrom = 6, LungeFrom = 3.5f;       // metres from their eyes to the middle of someone
        private Flat _drift, _miss;                   // the aim's wander, where it's heading and where it is, of length up to 1
        private float _tracked;                       // seconds the aim has been on the target
        private bool _head, _wasHeld, _going, _hiding;
        private int _side = 1;
        private Vector3 _anchor, _safe;

        /// <summary>Seconds it's been trying to get somewhere without getting anywhere, for tests.</summary>
        public float StuckFor { get; private set; }
        /// <summary>Where it's off to, for tests and drawing.</summary>
        public Vector3 Goal => _walk.Goal;
        public Fighter Target => _target;

        internal Bot(Arena arena, Fighter me, int skill, ulong seed)
        {
            _arena = arena;
            _me = me;
            _skill = BotSkill.All[Math.Clamp(skill, 0, BotSkill.All.Length - 1)];
            _rng = new Rng(seed);
            _walk = new ArenaWalker(arena.Paths, me.Body);
            Reset();
        }

        private float Between(float from, float to) => from + (to - from) * (float)_rng.NextDouble();
        private bool Chance(float share) => _rng.NextDouble() < share;

        /// <summary>Starts afresh after coming back.</summary>
        public void Reset()
        {
            for (int i = 0; i < _known.Length; i++) _known[i] = new Sight { SeenAt = -99, NoticedAt = -99, ReadyAt = -99 };
            _target = null;
            _walk.Stop();
            _going = _hiding = _wasHeld = false;
            _tracked = StuckFor = 0;
            _rethink = _choose = 0;
            _slideUntil = 0;
            _anchor = _safe = _me.Position;
        }

        public void Think(out Orders orders, out Trigger trigger)
        {
            orders = default;
            trigger = default;
            if (!_me.IsAlive || !_arena.IsOn) return;
            if (_me.Body.Standing != null) _safe = _me.Position;
            Look();
            Listen();
            if (_arena.Time >= _choose) Choose();
            bool sees = _target != null && _known[_target.Index].Sees;
            _tracked = sees ? _tracked + Tick : Math.Max(0, _tracked - Tick * 2);
            Hold(ref orders);
            Go(ref orders, sees);
            Turn(sees);
            if (sees)
            {
                Fire(ref orders, ref trigger);
                Smack(ref trigger);
            }
            else
            {
                _wasHeld = false;
                var held = _me.Held;
                if (held != null && held.Rounds < held.Tuned.Magazine * 0.6f && _arena.Time - LastSaw > 1) trigger.Reload = true;
            }
            Dash(ref orders, sees);
            Check(orders);
        }

        private double LastSaw => _target == null ? -99 : _known[_target.Index].SeenAt;

        // ---------- What it knows ----------

        private void Look()
        {
            var all = _arena.Fighters;
            _looked = (_looked + 1) % all.Count;
            See(all[_looked]);
            if (_target != null && _target.Index != _looked && (_looked & 1) == 0) See(_target);
        }

        private void See(Fighter who)
        {
            if (who == _me) return;
            ref var known = ref _known[who.Index];
            bool sees = who.IsAlive && _arena.AreFoes(_me, who) && CanSee(who);
            double now = _arena.Time;
            if (sees)
            {
                if (!known.Sees && now - known.SeenAt > 0.8) known.ReadyAt = now + Between(_skill.LeastReact, _skill.MostReact);
                known.At = who.Position;
                known.Way = who.Velocity;
                known.SeenAt = now;
            }
            else if (!who.IsAlive) known.SeenAt = -99;
            known.Sees = sees;
        }

        /// <summary>In front of them, or right beside them, with nothing solid in between.</summary>
        internal bool CanSee(Fighter who)
        {
            Vector3 eye = _me.Eye, to = who.Eye - eye;
            float far = to.Length();
            if (far > SeesFar) return false;
            if (far > SeesAround && Vector3.Dot(to, _me.Way) < far * Cone) return false;
            return _arena.Run.Clear(eye, who.Eye) || _arena.Run.Clear(eye, who.Middle);
        }

        /// <summary>Shots can be heard, and felt. That says roughly where someone is, not that they can be shot.</summary>
        private void Listen()
        {
            var who = _arena.Fighters[(_looked + 1) % _arena.Fighters.Count];
            if (who == _me || !who.IsAlive || !_arena.AreFoes(_me, who)) return;
            double now = _arena.Time;
            bool felt = _me.LastHurtBy == who && now - _me.LastHurt < 0.4, heard = now - who.FiredAt < 0.3 && Race.Apart(who.Position, _me.Position) < HearsFar;
            ref var known = ref _known[who.Index];
            if (known.Sees || !(felt || heard) || now - known.NoticedAt < 0.8) return;
            known.NoticedAt = now;
            known.At = _arena.Paths.Nearest(who.Position + new Vector3(Between(-3, 3), 0, Between(-3, 3)));
            known.Way = Vector3.Zero;
            if (felt) _choose = 0;
        }

        /// <summary>Whoever is worth fighting most.</summary>
        private void Choose()
        {
            _choose = _arena.Time + 0.25;
            double now = _arena.Time;
            Fighter best = null;
            float most = float.NegativeInfinity;
            foreach (var who in _arena.Fighters)
            {
                var known = _known[who.Index];
                double since = now - Math.Max(known.SeenAt, known.NoticedAt);
                if (who == _me || !who.IsAlive || since > Forgets || !_arena.AreFoes(_me, who)) continue;
                float score = -Vector3.Distance(known.At, _me.Position) - (float)since * 6;
                if (known.Sees) score += 25;
                if (who == _target) score += 8;
                if (who == _me.LastHurtBy) score += 8;
                if (who == _arena.Mode.Star) score += 15;
                if (score <= most) continue;
                most = score;
                best = who;
            }
            if (best == _target) return;
            _target = best;
            _tracked = 0;
            _head = Chance(_skill.Heads);
        }

        // ---------- Guns ----------

        /// <summary>Takes whichever gun suits how far away they are.</summary>
        private void Hold(ref Orders orders)
        {
            if (_me.Spare == null || _arena.Time < _swapAt) return;
            float far = _target == null ? 12 : Vector3.Distance(_known[_target.Index].At, _me.Position);
            if (Worth(_me.Spare, far) <= Worth(_me.Held, far) + 0.25f) return;
            orders.Switch = true;
            _swapAt = _arena.Time + 1;
        }

        private static float Worth(HeldGun held, float far)
        {
            var gun = held.Gun;
            if (gun.Kind == GunKind.Melee) return far < 2.5f ? 0.9f : 0.3f;
            if (!gun.Endless && held.Rounds == 0) return held.NoReload ? 0 : 0.2f;
            float worth = 1 - Math.Min(0.4f, Math.Abs(far - gun.BestRange) / 60);
            if (far < gun.BlastRadius * 1.1f && gun.SelfShare > 0) worth -= 0.4f;
            return gun.Kind == GunKind.Pistol ? worth - 0.3f : worth;
        }

        private float Reach(GunDef gun) => gun.Kind == GunKind.Melee ? gun.Range + 0.4f : Math.Min(gun.Range, gun.Kind == GunKind.Shotgun ? 16 : gun.Speed > 0 ? Math.Min(45, gun.Speed * gun.Life) : 80);

        /// <summary>Where to point at someone it can see: a bit ahead of them for slow shots, and at their feet for ones that blow up.</summary>
        private Vector3 PointAt(Fighter who)
        {
            var known = _known[who.Index];
            var gun = _me.Held?.Gun;
            var at = known.At + known.Way * (float)(_arena.Time - known.SeenAt);
            float up = _head ? 1.22f : 0.78f, time = 0;
            if (gun != null && gun.Speed > 0)
            {
                time = Math.Min(1.2f, Vector3.Distance(at, _me.Eye) / gun.Speed);
                at += new Vector3(known.Way.X, 0, known.Way.Z) * (time * _skill.Leads);
                if (gun.BlastRadius > 1.5f && who.Body.Standing != null && _me.Position.Y > at.Y - 1) up = 0.15f;
            }
            return at + Vector3.UnitY * (up + (gun == null ? 0 : gun.Gravity * time * time / 2));
        }

        private void Fire(ref Orders orders, ref Trigger trigger)
        {
            var held = _me.Held;
            if (held == null) return;
            var gun = held.Gun;
            double now = _arena.Time;
            float far = Vector3.Distance(_target.Position, _me.Position);
            orders.Aim = gun.Zoom > 1.05f && far > (gun.Kind == GunKind.Sniper ? 7 : Math.Max(9, gun.BestRange * 0.7f));

            var to = PointAt(_target) - _me.Eye;
            float off = (float)Math.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(to), _me.Way), -1, 1));
            // Close enough to try: their size, how unsure this bot is, and how wide the gun shoots.
            float slack = (float)Math.Atan(0.35f / far) + (Miss + held.Spread * 0.6f + 0.6f + gun.BlastRadius * 0.8f) * Eyes.Rad;
            if (gun.Kind == GunKind.Melee) slack = 0.7f;
            bool ready = now >= _known[_target.Index].ReadyAt && far <= Reach(gun) && !_target.Safe;
            if (gun.BlastRadius > 1.5f && far < gun.BlastRadius * 0.8f && gun.SelfShare > 0 && _me.Health < 60) ready = false;
            if (gun.Kind == GunKind.Sniper && orders.Aim && _me.Aimed < 0.95f) ready = false;
            bool on = ready && off < slack;

            bool hold;
            if (gun.Mode == FireMode.Charge) hold = ready && (held.Charge < 0.97f || !on);
            else if (gun.SpinUp > 0) hold = ready;
            else if (gun.Mode == FireMode.Automatic)
            {
                hold = on && now >= _restUntil;
                // Short bursts at someone far away.
                if (hold && !_wasHeld) _burstAt = now + Between(0.35f, 0.8f);
                if (hold && far > 18 && now > _burstAt) { _restUntil = now + Between(0.15f, 0.35f); hold = false; }
            }
            else
            {
                hold = on && now >= _tapAt;
                if (hold) _tapAt = now + Math.Max(1.0 / gun.Rate, 0.13) + Between(0.02f, far > 20 ? 0.22f : 0.1f);
            }
            trigger.Pressed = hold && !_wasHeld || hold && gun.Mode != FireMode.Automatic && gun.Mode != FireMode.Charge;
            trigger.Held = hold;
            _wasHeld = hold;
            if (gun.Kind == GunKind.Sniper && held.Rounds == 0) orders.Aim = false;
        }

        /// <summary>Someone right in front of them is easier to hit than to shoot, above all with an empty gun. They don't always think of it.</summary>
        private void Smack(ref Trigger trigger)
        {
            double now = _arena.Time;
            var held = _me.Held;
            if (now < _smackAt || now < _known[_target.Index].ReadyAt || _target.Safe || held != null && held.Gun.Kind == GunKind.Melee) return;
            var to = _target.Middle - _me.Eye;
            float far = to.Length();
            if (far > SmackFrom || Vector3.Dot(to, _me.Way) < far * 0.85f) return;
            bool empty = held == null || held.Reloading > 0 || held.Rounds == 0 && !held.Gun.Endless;
            _smackAt = now + Between(0.6f, 1.3f);
            trigger.Smack = empty || Chance(0.4f);
        }

        // ---------- Turning ----------

        private float Miss => _skill.LastMiss + (_skill.FirstMiss - _skill.LastMiss) * (float)Math.Exp(-_tracked / _skill.Settles * 1.6f);

        private void Turn(bool sees)
        {
            double now = _arena.Time;
            if (now >= _driftAt)
            {
                _driftAt = now + Between(0.18f, 0.45f);
                double way = _rng.NextDouble() * 2 * Math.PI, far = Math.Sqrt(_rng.NextDouble());
                _drift = new Flat((float)(Math.Cos(way) * far), (float)(Math.Sin(way) * far));
            }
            _miss += (_drift - _miss) * (1 - (float)Math.Exp(-7 * Tick));

            float yaw = _me.Yaw, pitch = 0;
            if (_target != null && now - Math.Max(LastSaw, _known[_target.Index].NoticedAt) < FollowsFor)
            {
                var point = sees ? PointAt(_target) : _known[_target.Index].At + Vector3.UnitY * 1.1f;
                var to = point - _me.Eye;
                if (to.LengthSquared() > 0.04f) (yaw, pitch) = Eyes.Towards(to);
                if (sees)
                {
                    float off = Miss * Eyes.Rad;
                    var kick = _me.Held?.Kick ?? Flat.Zero;
                    yaw += _miss.X * off - kick.Y * _skill.Recoil * Eyes.Rad;
                    pitch += _miss.Y * off * 0.7f - kick.X * _skill.Recoil * Eyes.Rad;
                }
            }
            else
            {
                var v = _me.Velocity;
                if (v.X * v.X + v.Z * v.Z > 1) yaw = (float)Math.Atan2(v.X, v.Z) + (float)Math.Sin(now * 0.9 + _me.Index * 2) * 0.5f; // glancing about
            }
            float most = _skill.TurnSpeed * Eyes.Rad * Tick;
            float right = Eyes.Between(_me.Yaw, yaw), up = pitch - _me.Pitch;
            _me.Yaw = Eyes.Between(0, _me.Yaw + Math.Clamp(right * 0.22f, -most, most));
            _me.Pitch = Math.Clamp(_me.Pitch + Math.Clamp(up * 0.22f, -most, most), -Eyes.MostPitch, Eyes.MostPitch);
        }

        // ---------- Getting about ----------

        private void Go(ref Orders orders, bool sees)
        {
            double now = _arena.Time;
            var held = _me.Held;
            bool melee = held != null && held.Gun.Kind == GunKind.Melee, busy = held != null && held.Reloading > 0;
            float far = _target == null ? 99 : Vector3.Distance(_known[_target.Index].At, _me.Position), best = held == null ? 12 : Math.Clamp(held.Gun.BestRange, 4, 28);
            if (held != null && held.Gun.BlastRadius > 1.5f) best = Math.Max(best, held.Gun.BlastRadius * 2);

            // With nothing in the gun, hitting someone close is quicker than reloading. Closer still, they go for it anyway.
            bool clear = sees && far < 6 && (melee || busy || far < LungeFrom) && Math.Abs(_target.Position.Y - _me.Position.Y) < 0.6f && _arena.Paths.Straight(_me.Position, _target.Position);
            bool charges = clear && !melee && (busy || far < LungeFrom) && _me.Health > 25;

            // Out of sight to reload, or when nearly beaten.
            if (sees && !melee && (busy && !charges || _me.Health < 30) && now >= _hideAt)
            {
                _hideAt = now + 0.1;
                if (Hide()) _hideAt = now + 3;
            }
            if (_hiding && (_walk.Arrived || !busy && _me.Health > 45)) _hiding = false;

            bool hill = _arena.Mode.Spot is Vector3 spot && !Near(spot, _arena.Map.HillRadius * 0.75f);
            bool dance = sees && !_hiding && !hill && !melee && !charges && !_walk.Busy && far < best * 1.35f;
            if (dance)
            {
                Dance(ref orders, far, best);
                _going = false;
                return;
            }
            if (charges || melee && clear)
            {
                var to = _target.Position - _me.Position;
                orders.Move = Unit(new Flat(to.X, to.Z)) * (far < 0.9f ? 0.2f : 1);
                _going = false;
                return;
            }
            if (!_going || !_hiding && (now >= _rethink || _walk.Arrived))
            {
                if (!_walk.Busy || !_going) { _walk.Go(Aimless(sees)); _going = true; _rethink = now + Between(1.2f, 2); }
            }
            var walk = _walk.Step();
            orders.Move = walk.Move;
            orders.Jump = walk.Jump;
            orders.JumpHeld = walk.JumpHeld;
            Hurry(ref orders);
        }

        /// <summary>Out of the way when they're being hit, and along the straights.</summary>
        private void Dash(ref Orders orders, bool sees)
        {
            double now = _arena.Time;
            if (_me.Dashes == 0 || now < _dashAt || orders.Move.Length() < 0.5f || _walk.Busy || _me.Body.Standing == null) return;
            _dashAt = now + 0.25;
            bool hit = now - _me.LastHurt < 0.5;
            if (!Chance(hit ? 0.5f : sees ? 0.08f : 0.2f) || !Safe(Unit(orders.Move), 6)) return;
            orders.Dive = true;
            _dashAt = now + Between(0.6f, 1.6f);
        }

        private bool Near(Vector3 spot, float within) => Race.Apart(spot, _me.Position) < within && Math.Abs(spot.Y - _me.Position.Y) < 1.5f;

        /// <summary>The next place to go.</summary>
        private Vector3 Aimless(bool sees)
        {
            double now = _arena.Time;
            float hurt = 1 - _me.Health / _me.Body.Health.Most;
            ArenaItem item = null;
            float least = hurt > 0.5f ? 40 : 16;
            foreach (var i in _arena.Items)
            {
                if (!i.IsHere || (i.Gun == null ? hurt < 0.35f : !Wants(i.Gun))) continue;
                float away = Vector3.Distance(i.At, _me.Position);
                if (i.Gun != null) away *= sees ? 3 : 0.5f;
                if (away < least) (least, item) = (away, i);
            }
            if (item != null) return item.At;
            if (_arena.Mode.Spot is Vector3 spot)
            {
                float round = _arena.Map.HillRadius * 0.6f;
                return _arena.Paths.Nearest(spot + new Vector3(Between(-round, round), 0, Between(-round, round)));
            }
            if (_target != null && now - Math.Max(LastSaw, _known[_target.Index].NoticedAt) < Forgets) return _known[_target.Index].At;
            // Everyone is shown where the juggernaut is.
            var star = _arena.Mode.Star;
            if (star != null && star != _me && star.IsAlive && _arena.AreFoes(_me, star)) return star.Position;
            if (!_walk.Arrived && _going) return _walk.Goal;
            // Places in the middle are where people meet.
            Vector3 a = _arena.Paths.Anywhere(_rng), b = _arena.Paths.Anywhere(_rng);
            return a.X * a.X + a.Z * a.Z < b.X * b.X + b.Z * b.Z == Chance(0.7f) ? a : b;
        }

        private bool Wants(GunDef gun) => !_me.Has(gun) && (_me.Spare == null || _me.Guns[1].Rounds == 0);

        /// <summary>Somewhere close by that the target can't see.</summary>
        private bool Hide()
        {
            var eye = _target.Eye;
            for (int i = 0; i < 2; i++)
            {
                double way = _rng.NextDouble() * 2 * Math.PI;
                float far = Between(3, 9);
                var at = _me.Position + new Vector3((float)Math.Sin(way) * far, 0, (float)Math.Cos(way) * far);
                if (!_arena.Paths.Ground(at) || _arena.Run.Clear(eye, at + Vector3.UnitY)) continue;
                _walk.Go(at);
                if (_walk.Arrived) continue;
                return _hiding = _going = true;
            }
            return false;
        }

        /// <summary>Side to side while shooting, keeping about as far off as the gun likes.</summary>
        private void Dance(ref Orders orders, float far, float best)
        {
            double now = _arena.Time;
            var to = _target.Position - _me.Position;
            var ahead = Unit(new Flat(to.X, to.Z));
            var side = new Flat(ahead.Y, -ahead.X);
            if (now >= _sideAt)
            {
                _side = Chance(0.65f) ? -_side : _side;
                _sideAt = now + Between(0.35f, 1.2f);
            }
            float closer = Math.Clamp((far - best * 0.8f) / 5, -0.7f, 0.7f);
            Flat Move() => Unit(side * _side + ahead * closer) * (0.55f + 0.45f * _skill.Dodges);
            var move = Move();
            if (!Safe(move))
            {
                _side = -_side;
                _sideAt = now + 0.5;
                move = Move();
                if (!Safe(move)) { move = ahead * closer; if (!Safe(move)) move = Flat.Zero; }
            }
            if (_me.Body.Standing == null && !Land()) move = Unit(new Flat(_safe.X - _me.Position.X, _safe.Z - _me.Position.Z));
            orders.Move = move;
            orders.JumpHeld = true;
            if (now < _hopAt || _me.Body.Standing == null || move == Flat.Zero) return;
            _hopAt = now + Between(0.8f, 2.6f) / Math.Max(0.3f, _skill.Dodges);
            if (_me.Held.Gun.Kind == GunKind.Sniper && Chance(0.7f)) return;
            if (!Safe(move, 5)) return;
            if (Chance(0.6f)) orders.Jump = true;
            else _slideUntil = now + 0.5;
        }

        /// <summary>Is there ground that way, and nothing to run into?</summary>
        private bool Safe(Flat move, float metres = 1.3f)
        {
            var here = _me.Position;
            var step = new Vector3(move.X, 0, move.Y) * metres;
            if (metres > 2) return _arena.Paths.Straight(here, here + step);
            return _arena.Paths.Ground(here + step) && _arena.Paths.Ground(here + step * 0.5f) && _arena.Run.Clear(here + Vector3.UnitY * 0.6f, here + step * 1.2f + Vector3.UnitY * 0.6f);
        }

        private bool Land()
        {
            var v = _me.Velocity;
            return _arena.Paths.Ground(_me.Position + new Vector3(v.X, 0, v.Z) * 0.35f, 4);
        }

        /// <summary>Slides and hops along the straights, as a player in a hurry would.</summary>
        private void Hurry(ref Orders orders)
        {
            double now = _arena.Time;
            var v = _me.Velocity;
            var flat = new Flat(v.X, v.Z);
            if (now < _slideUntil)
            {
                orders.Slide = true;
                if (now > _slideUntil - 0.05 && _me.Body.Standing != null && Safe(Unit(flat), 6)) orders.Jump = orders.JumpHeld = true;
                return;
            }
            if (now < _nextRun || _walk.Busy || flat.Length() < 6) return;
            _nextRun = now + Between(0.3f, 1.4f) / Math.Max(0.4f, _skill.Dodges);
            if (Flat.Dot(Unit(flat), orders.Move) < 0.95f || !Safe(Unit(flat), 7) || Race.Apart(_walk.Goal, _me.Position) < 7) return;
            _slideUntil = now + 0.55;
        }

        /// <summary>Going nowhere for a while means trying something else.</summary>
        private void Check(Orders orders)
        {
            if (Vector3.Distance(_me.Position, _anchor) > Moved || orders.Move.Length() < 0.2f || !_going) { _anchor = _me.Position; StuckFor = 0; return; }
            float before = StuckFor;
            StuckFor += Tick;
            if ((int)(StuckFor / StuckAfter) == (int)(before / StuckAfter)) return;
            _hiding = false;
            _walk.Go(_arena.Paths.Anywhere(_rng));
            _rethink = _arena.Time + 3;
        }

        private static Flat Unit(Flat v) => v.LengthSquared() < 1e-6f ? Flat.Zero : Flat.Normalize(v);
    }
}
