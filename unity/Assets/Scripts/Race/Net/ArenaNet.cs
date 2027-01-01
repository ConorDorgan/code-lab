using System;
using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>
    /// Joins one round in an arena to the room. Every computer says where the people it runs are and what they fire, every tick and at once.
    /// Guests tell the host what they hit, and do what the host says comes of it. See ArenaLink.
    /// </summary>
    public sealed class ArenaNet : ArenaLink, IDisposable
    {
        private const int ScoresAnyway = 120;  // ticks, for the clock

        private readonly Room _room;
        private readonly byte _round;
        private readonly ushort[] _runs; // the player whose computer runs each of them
        private readonly List<Tally> _tallies = new List<Tally>();
        private Arena _arena;
        private uint _ticks, _saidAt, _healthsAt, _scoredAt;
        private Arena.Stage _stage;
        private Fighter _star;
        private bool _fought, _begun;
        private ushort _only; // who's being told, if not everyone
        private double _nextAt;

        public override bool IsHost => _room.IsHost;

        /// <summary>people are who's in it, in the order of Arena.Fighters. The host runs the bots after them.</summary>
        public ArenaNet(Room room, int round, IReadOnlyList<Entrant> people)
        {
            _room = room;
            _round = (byte)round;
            _runs = new ushort[Arena.Most];
            for (int i = 0; i < _runs.Length; i++) _runs[i] = i < people.Count && !people[i].HasLeft ? people[i].Id : Room.HostId;
        }

        internal void Join(Arena arena)
        {
            _arena = arena;
            _room.Heard += Hear;
        }

        public void Dispose() => _room.Heard -= Hear;

        /// <summary>The host: everyone has it loaded, so say how everything is.</summary>
        internal void Begin()
        {
            _begun = true;
            foreach (var f in _arena.Fighters)
            {
                Back(f);
                Armed(f, f.Held?.Gun, f.Spare?.Gun, false);
            }
            foreach (var item in _arena.Items) Moved(item, null);
            Score();
        }

        internal void Left(ushort id)
        {
            for (int i = 0; i < _arena.Fighters.Count; i++)
            {
                if (_runs[i] != id) continue;
                _runs[i] = Room.HostId;
                _arena.TakeOver(_arena.Fighters[i]);
            }
        }

        /// <summary>Someone who had left runs their fighter again. They've only just loaded the round, so the host tells them how everything is.</summary>
        internal void Returned(ushort id, int index)
        {
            if (index < 0 || index >= _arena.Fighters.Count) return;
            _runs[index] = id;
            _arena.HandBack(_arena.Fighters[index]);
            if (!IsHost || !_begun) return;
            _only = id;
            foreach (var f in _arena.Fighters)
            {
                Back(f);
                Armed(f, f.Held?.Gun, f.Spare?.Gun, false);
                if (!f.IsAlive) Out(new Kill { Who = f }, Vector3.Zero);
            }
            foreach (var item in _arena.Items) Moved(item, null);
            Score();
            _only = 0;
        }

        // ---------- What this computer says ----------

        private void Send(Message m)
        {
            m.Race = _round;
            if (_only != 0) _room.SendTo(_only, m);
            else _room.Send(m);
        }

        /// <summary>The host's orders. Before Begin, not everyone has the round.</summary>
        private void Order(Message m) { if (_begun) Send(m); }

        private static byte At(Fighter f) => f == null ? Message.Nobody : (byte)f.Index;

        internal override void Step()
        {
            _ticks++;
            if (IsHost && _begun && (HasChanged() || _ticks - _scoredAt >= ScoresAnyway)) Score();
        }

        /// <summary>Says where they are, at most once a frame, so catching up after a stutter doesn't flood the others.</summary>
        internal void Flush()
        {
            if (_ticks == _saidAt) return;
            _saidAt = _ticks;
            var m = new Message { Type = Say.Poses, Tick = _ticks, Poses = new List<Pose>() };
            foreach (var f in _arena.Fighters) if (!f.IsFar) m.Poses.Add(PoseOf(f));
            if (IsHost)
            {
                m.Healths = new List<float>();
                foreach (var f in _arena.Fighters) m.Healths.Add(f.IsAlive ? f.Health : 0);
            }
            Send(m);
        }

        private static Pose PoseOf(Fighter f)
        {
            var motor = f.Body.Motor;
            Vector2 facing = motor.Facing, wall = motor.WallNormal;
            return new Pose
            {
                Who = (byte)f.Index, Life = f.Life, At = f.Position, Velocity = f.Velocity, Yaw = f.Yaw, Pitch = f.Pitch, State = motor.State, Grounded = f.Body.Standing != null,
                Facing = (byte)((int)Math.Round(Math.Atan2(facing.X, facing.Y) * 128 / Math.PI) & 255), Slides = motor.IsSliding, Crouches = motor.IsCrouching, Aims = f.Aimed > 0.5f,
                WallOnLeft = wall.X * facing.Y - wall.Y * facing.X > 0, Gun = f.Held?.Gun
            };
        }

        internal override void Fired(Fighter by, GunShot shot) =>
            Send(new Message { Type = Say.Fired, Tick = _ticks, By = At(by), Gun = shot.Gun, P = shot.Eye, V = shot.Way, Q = shot.Eyes, Power = shot.Power, Spread = shot.Spread, Number = shot.Seed });

        private static Message HitOf(Say type, GunHit hit, Fighter by, Fighter to) => new Message
        {
            Type = type, By = At(by), Who = At(to), Gun = hit.Gun, Damage = hit.Damage, V = hit.Push, P = hit.At, Q = hit.From,
            Marks = (hit.Head ? Marks.Head : 0) | (hit.Blast ? Marks.Blast : 0)
        };

        private GunHit HitIn(Message m) => new GunHit
        {
            Shooter = Who(m.By)?.Id, Target = Who(m.Who)?.Id, Gun = m.Gun, Damage = m.Damage, Push = m.V, At = m.P, From = m.Q, Head = m.Is(Marks.Head), Blast = m.Is(Marks.Blast)
        };

        internal override void Claimed(GunHit hit, Fighter by, Fighter to) => Send(HitOf(Say.Claim, hit, by, to));
        internal override void Swapped(Fighter who) => Send(new Message { Type = Say.Swap, Who = At(who), Loadout = who.Loadout });
        internal override void Fell(Fighter who) => Send(new Message { Type = Say.Fell, Who = At(who), Life = who.Life });

        internal override void Hurt(GunHit hit, Fighter by, Fighter to, float took, Vector3 push, bool lift)
        {
            var m = HitOf(Say.Hurt, hit, by, to);
            m.Damage = took;
            m.Health = to.IsAlive ? to.Health : 0;
            m.V = push;
            if (lift) m.Marks |= Marks.Lift;
            Order(m);
        }

        internal override void Out(Kill kill, Vector3 push) => Order(new Message
        {
            Type = Say.Out, By = At(kill.By), Who = At(kill.Who), Gun = kill.Gun, V = push, Marks = (kill.Head ? Marks.Head : 0) | (kill.Lava ? Marks.Lava : 0)
        });

        internal override void Back(Fighter who) => Order(new Message { Type = Say.Back, Who = At(who), Life = who.Life, P = who.Position, Facing = who.Yaw });
        internal override void Armed(Fighter who, GunDef first, GunDef second, bool take) => Order(new Message { Type = Say.Armed, Who = At(who), Gun = first, Second = second, Marks = take ? Marks.Take : 0 });
        internal override void Given(Fighter who) => Order(new Message { Type = Say.Given, Who = At(who) });
        internal override void Moved(ArenaItem item, Fighter by) => Order(new Message { Type = Say.Item, Number = (ushort)_arena.Items.IndexOf(item), By = At(by), Gun = item.Gun, Marks = item.IsHere ? Marks.Here : 0 });
        internal override void Told(Fighter who, string words, string text) => Order(new Message { Type = Say.Told, Who = At(who), Name = Cut(words, 40), Build = Cut(text, 160) });
        internal override void Called(Fighter who, string words) => Order(new Message { Type = Say.Told, Who = At(who), Name = Cut(words, 40), Build = "", Marks = Marks.Call });

        private static string Cut(string text, int most) => text.Length > most ? text.Substring(0, most) : text;

        // ---------- The scores ----------

        private static Tally TallyOf(Fighter f) => new Tally { Score = (ushort)Math.Max(0, f.Score), Kills = (ushort)f.Kills, Deaths = (ushort)f.Deaths, Assists = (ushort)f.Assists, Rung = (byte)f.Rung };

        private bool HasChanged()
        {
            var mode = _arena.Mode;
            if (_stage != _arena.Now || _star != mode.Star || _fought != mode.IsFought || Math.Abs(_arena.Time + mode.NextIn - _nextAt) > 0.5 && mode.NextIn > 0) return true;
            for (int i = 0; i < _tallies.Count; i++)
            {
                Tally was = _tallies[i], now = TallyOf(_arena.Fighters[i]);
                if (was.Score != now.Score || was.Kills != now.Kills || was.Deaths != now.Deaths || was.Assists != now.Assists || was.Rung != now.Rung) return true;
            }
            return false;
        }

        private void Score()
        {
            var mode = _arena.Mode;
            _scoredAt = _ticks;
            (_stage, _star, _fought, _nextAt) = (_arena.Now, mode.Star, mode.IsFought, _arena.Time + mode.NextIn);
            _tallies.Clear();
            foreach (var f in _arena.Fighters) _tallies.Add(TallyOf(f));
            Send(new Message
            {
                Type = Say.Scores, Stage = (byte)_stage, Time = _arena.Left, To = (ushort)_arena.TeamScores[1], Owner = (ushort)_arena.TeamScores[2], Who = At(_star), Power = mode.NextIn,
                Marks = _fought ? Marks.Fought : 0, Tallies = _tallies
            });
        }

        private void FollowScores(Message m)
        {
            if (m.Tallies.Count != _arena.Fighters.Count || !Enum.IsDefined(typeof(Arena.Stage), (int)m.Stage)) return;
            for (int i = 0; i < m.Tallies.Count; i++)
            {
                var (f, t) = (_arena.Fighters[i], m.Tallies[i]);
                (f.Score, f.Kills, f.Deaths, f.Assists, f.Rung) = (t.Score, t.Kills, t.Deaths, t.Assists, t.Rung);
            }
            _arena.TeamScores[1] = m.To;
            _arena.TeamScores[2] = m.Owner;
            _arena.Mode.Follow(Who(m.Who), m.Is(Marks.Fought), m.Power);
            _arena.FollowStage((Arena.Stage)m.Stage, m.Time);
        }

        // ---------- What the others say ----------

        private Fighter Who(byte at) => at < _arena.Fighters.Count ? _arena.Fighters[at] : null;

        /// <summary>Only the computer that runs someone can speak for them.</summary>
        private bool Speaks(Message m, byte who) => who < _arena.Fighters.Count && _runs[who] == m.From && _arena.Fighters[who].IsFar;

        internal void Hear(Message m)
        {
            if (m.Race != _round) return;
            switch (m.Type)
            {
                case Say.Poses:
                    foreach (var pose in m.Poses) if (Speaks(m, pose.Who)) _arena.Heard(m.Tick, pose);
                    if (IsHost || m.From != Room.HostId || m.Tick <= _healthsAt || m.Healths.Count != _arena.Fighters.Count) break;
                    _healthsAt = m.Tick;
                    for (int i = 0; i < m.Healths.Count; i++) if (m.Healths[i] > 0) _arena.SetHealth(_arena.Fighters[i], m.Healths[i]);
                    break;
                case Say.Fired when Speaks(m, m.By) && m.Gun != null && m.V.LengthSquared() > 0.25f:
                    _arena.TheyFired(_arena.Fighters[m.By], new GunShot { Tick = m.Tick, Gun = m.Gun, Power = m.Power, Spread = m.Spread, Eye = m.P, Way = m.V, Eyes = m.Q, Seed = m.Number });
                    break;
                case Say.Claim when IsHost && Speaks(m, m.By) && m.Gun != null && Who(m.Who) != null: _arena.TheyHit(HitIn(m)); break;
                case Say.Swap when IsHost && Speaks(m, m.Who): Who(m.Who).Loadout = m.Loadout; break;
                case Say.Fell when IsHost && Speaks(m, m.Who) && Who(m.Who).Life == m.Life: _arena.TheyFell(Who(m.Who)); break;
            }
            if (!IsHost && m.From == Room.HostId) Obey(m);
        }

        private void Obey(Message m)
        {
            Fighter by = Who(m.By), who = Who(m.Who);
            switch (m.Type)
            {
                case Say.Hurt when by != null && who != null: _arena.FollowHurt(HitIn(m), by, who, m.Damage, m.Health, m.V, m.Is(Marks.Lift)); break;
                case Say.Out when who != null: _arena.FollowOut(new Kill { By = by, Who = who, Gun = m.Gun, Head = m.Is(Marks.Head), Lava = m.Is(Marks.Lava) }, m.V); break;
                case Say.Back when who != null: _arena.FollowBack(who, m.Life, m.P, m.Facing); break;
                case Say.Armed when who != null && m.Gun != null:
                    if (m.Is(Marks.Take)) who.Take(m.Gun);
                    else who.Arm(m.Gun, m.Second);
                    break;
                case Say.Given when who != null: _arena.Give(who); break;
                case Say.Item when m.Number < _arena.Items.Count: _arena.FollowItem(_arena.Items[m.Number], m.Is(Marks.Here), m.Gun, by); break;
                case Say.Scores: FollowScores(m); break;
                case Say.Told when m.Is(Marks.Call): if (who != null) _arena.FollowCalled(who, m.Name); break;
                case Say.Told: _arena.FollowTold(who, m.Name, m.Build); break;
            }
        }
    }
}
