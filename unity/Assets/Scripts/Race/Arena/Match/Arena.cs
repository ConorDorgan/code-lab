using System;
using System.Collections.Generic;
using System.Numerics;
using FootRace.Core;
using Flat = System.Numerics.Vector2;

namespace FootRace
{
    /// <summary>Someone was knocked out. By is null when it was all their own work.</summary>
    public struct Kill
    {
        public Fighter By, Who;
        /// <summary>Null for a fall nobody helped with.</summary>
        public GunDef Gun;
        public bool Head, Lava;
    }

    /// <summary>A gun or some health lying about.</summary>
    public sealed class ArenaItem
    {
        public Vector3 At;
        public GunDef Gun; // null for health
        internal double BackAt;
        public bool IsHere { get; internal set; } = true;
    }

    /// <summary>
    /// One round of a party game in an arena: everyone in it, their shots, health, falls, spawns, the clock and who won. The mode decides
    /// what scores. Ticks 60 times a second, and like Race it has no Unity in it, so bots can play whole matches in a test. With friends, every
    /// computer has one of these, and the host's decides: see ArenaLink.
    /// </summary>
    public sealed class Arena : IGunWorld
    {
        public const int Most = 8;              // people
        public const float Tick = (float)CourseRun.Tick;
        public const double AssistTime = 8, FallTime = 6, SafeTime = 1.5, QuickTime = 4; // seconds
        public const float CountIn = 3, SuddenTime = 60, OutTime = 2, HealAfter = 4, HealRate = 22, KitHeals = 60;
        private const float HatTime = 0.6f; // seconds nothing else hurts them once a hard hat has saved them
        private const float AssistDamage = 30, MostBulletPush = 3.5f, MostPush = 24;
        private const float Reach = 1.3f, GunBack = 12, KitBack = 16;

        public enum Stage { CountIn, Playing, Sudden, Over }

        public readonly ArenaMap Map;
        public readonly CourseRun Run;
        public readonly ArenaPaths Paths;
        public readonly ModeDef Rules;
        public readonly Mode Mode;
        public readonly Bullets Bullets;
        public readonly List<Fighter> Fighters = new List<Fighter>();
        /// <summary>The player, or null when only bots are playing.</summary>
        public readonly Fighter You;
        /// <summary>The player's camera, or null.</summary>
        public readonly ArenaAim Aim;
        public readonly List<ArenaItem> Items = new List<ArenaItem>();

        public Stage Now { get; private set; } = Stage.CountIn;
        /// <summary>Seconds left of this stage.</summary>
        public float Left { get; private set; } = CountIn;
        public bool IsOn => Now == Stage.Playing || Now == Stage.Sudden;
        /// <summary>Best first.</summary>
        public readonly List<Fighter> Table = new List<Fighter>();
        public readonly int[] TeamScores = new int[3];
        /// <summary>Whoever won, once it's over. With teams it's one of the winners.</summary>
        public Fighter Winner => Now == Stage.Over ? Table[0] : null;

        public double Time => Run.Time;
        public Rng Rng { get; }
        public Show Show { get; }
        public IReadOnlyList<IGunTarget> Targets => _targets;

        public event Action<Kill> Killed;
        /// <summary>Someone was hurt: the hit, who did it, to whom, and the health it took.</summary>
        public event Action<GunHit, Fighter, Fighter, float> Wounded;
        /// <summary>Someone came back.</summary>
        public event Action<Fighter> Returned;
        public event Action<Fighter, ArenaItem> Picked;
        /// <summary>Words for everyone, like a new gun in Gun Roulette.</summary>
        public event Action<string, string> Told;
        /// <summary>Words for one of them, like a streak.</summary>
        public event Action<Fighter, string> Called;
        public event Action Ended;

        private readonly List<IGunTarget> _targets = new List<IGunTarget>();
        private readonly double[] _usedAt;
        private readonly ArenaLink _link;
        private readonly int _skill;
        private bool _begun;

        /// <summary>Another computer decides what happens here.</summary>
        public bool IsGuest => _link != null && !_link.IsHost;

        /// <summary>skill is 0 to 2. nameFrom picks which names the bots have, so they can stay the same between rounds.</summary>
        public Arena(ArenaMap map, ModeDef rules, int bots, int skill, Show show, ulong seed, bool player = true, int nameFrom = 0)
            : this(map, rules, Alone(bots, player, nameFrom), skill, show, seed) { }

        /// <summary>You against bots, or only bots.</summary>
        internal static List<Part> Alone(int bots, bool player, int nameFrom)
        {
            bots = Math.Clamp(bots, player ? 1 : 2, player ? Most - 1 : Most);
            var parts = new List<Part>();
            if (player) parts.Add(new Part { Id = "you", Name = "You", IsYou = true });
            for (int i = 0; i < bots; i++)
            {
                string name = Bot.Names[(nameFrom + i) % Bot.Names.Length];
                parts.Add(new Part { Id = "bot " + i, Name = name, Colour = parts.Count, Style = Style.Of(name), IsBot = true });
            }
            return parts;
        }

        /// <summary>With friends, the parts, map, rules and seed have to be the same on every computer, apart from who's you.</summary>
        public Arena(ArenaMap map, ModeDef rules, IReadOnlyList<Part> parts, int skill, Show show, ulong seed, ArenaLink link = null)
        {
            _link = link;
            _skill = skill;
            Map = map;
            Rules = rules;
            Show = show;
            Rng = new Rng(seed);
            Run = map.Build();
            Paths = new ArenaPaths(map, Run);
            Bullets = new Bullets(this);
            _usedAt = new double[map.Spawns.Count];
            for (int i = 0; i < _usedAt.Length; i++) _usedAt[i] = -99;

            int bots = 0;
            foreach (var part in parts)
            {
                var f = Add(part, part.IsYou ? show : new Show());
                f.Style = part.Style;
                f.Loadout = part.Loadout;
                if (part.IsYou) You = f;
                else if (part.IsBot && !IsGuest) f.Bot = new Bot(this, f, skill, seed + (ulong)bots++ * 7919);
                else f.Puppet = new Puppet();
            }
            if (You != null) Aim = new ArenaAim(this);
            if (rules.Kits) foreach (var at in map.HealthSpots) Items.Add(new ArenaItem { At = at });
            Mode = rules.Make();
            Mode.Join(this);
            foreach (var f in Fighters)
            {
                f.Body.OutFor = OutTime;
                f.Body.Waits = IsGuest || Mode.OneLife;
                f.Body.SpawnAt = () => Spawn(f);
                f.Body.Restart();
                Back(f);
            }
            _begun = true;
            Rank();
        }

        private Fighter Add(Part part, Show show)
        {
            var f = new Fighter(this, Fighters.Count, part.Id, part.Name, part.Colour, show, part.Powers);
            if (Rules.Teams) f.Team = 1 + f.Index % 2;
            Fighters.Add(f);
            Table.Add(f);
            _targets.Add(f);
            return f;
        }

        /// <summary>A bot plays for the player from now on, for trying things out by themselves.</summary>
        public void AutoPlay(int skill = 1) => You.Bot = new Bot(this, You, skill, 99);

        public Fighter Find(string id)
        {
            foreach (var f in Fighters) if (f.Id == id) return f;
            return null;
        }

        /// <summary>orders and trigger are the player's.</summary>
        public void Step(Orders orders = default, Trigger trigger = default)
        {
            Run.Step(null);
            StepStage();
            foreach (var f in Fighters)
            {
                Orders o = default;
                Trigger t = default;
                if (f.IsFar) { ActFar(f); continue; }
                if (IsOn && f.Bot != null) f.Bot.Think(out o, out t);
                else if (IsOn && f == You) (o, t) = (orders, trigger);
                Act(f, o, t);
            }
            Bullets.Step();
            if (IsOn && !IsGuest)
            {
                StepItems();
                Mode.Step();
            }
            Rank();
            _link?.Step();
        }

        private void StepStage()
        {
            if (Now == Stage.Over) return;
            Left = Math.Max(0, Left - Tick);
            if (IsGuest) return;
            switch (Now)
            {
                case Stage.CountIn when Left <= 0:
                    StartPlaying();
                    Left = Rules.Minutes * 60;
                    Mode.Begin();
                    break;
                case Stage.Playing when Mode.IsDone: Finish(); break;
                case Stage.Playing when Left <= 0 && !Mode.OneLife:
                    if (!Tied) { Finish(); break; }
                    Now = Stage.Sudden;
                    Left = SuddenTime;
                    Tell("Sudden finish!", "The next point wins");
                    break;
                case Stage.Sudden when !Tied || Left <= 0: Finish(); break;
            }
        }

        private void StartPlaying()
        {
            Now = Stage.Playing;
            foreach (var f in Fighters) f.SafeUntil = Time + SafeTime;
        }

        /// <summary>Another bout of the same round: everyone is put back where they start, out or not, and it counts in again.</summary>
        internal void Recount()
        {
            _begun = false;
            foreach (var f in Fighters)
            {
                f.Body.Restart();
                Back(f);
            }
            _begun = true;
            foreach (var item in Items)
            {
                if (item.IsHere) continue;
                item.IsHere = true;
                _link?.Moved(item, null);
            }
            CountAgain();
        }

        private void CountAgain()
        {
            Now = Stage.CountIn;
            Left = CountIn;
            Bullets.Clear();
            Mode.Recounted();
        }

        /// <summary>Out of health without being hit. Whoever hurt them last gets the credit.</summary>
        internal void WornOut(Fighter f)
        {
            var by = Helped(f);
            f.Body.Strike(f.Health, Vector3.Zero, false);
            Out(new Kill { By = by, Who = f, Gun = by == null ? null : f.LastHurtWith });
        }

        private void Finish()
        {
            Now = Stage.Over;
            Left = 0;
            Ended?.Invoke();
        }

        // ---------- What each of them does ----------

        private void Act(Fighter f, Orders orders, Trigger trigger)
        {
            f.Pushed = 0;
            if (orders.Switch && f.IsAlive) f.Switch();
            f.StepAim(orders.Aim);
            if (f.StepDash(ref orders)) SoundAt("shove_whoosh", f.Position, 30);
            f.Body.Step(orders);
            if (f != You) f.StepEyes();
            if (f.WasDown && !f.Body.IsDown) Back(f);
            if (f.Body.IsDown && !f.WasDown) Fell(f);
            if (!f.IsAlive) return;
            if (!IsGuest) Heal(f);

            if (f.StepSmack(trigger.Smack)) Fire(f, new GunShot { Gun = GunCatalog.Smacker, Power = 1 });
            var held = f.Held;
            if (held == null) return;
            if (f.IsSmacking || f.HandsFull) trigger = default;
            var v = f.Velocity;
            trigger.Aimed = f.Aimed > 0.7f;
            trigger.Pace = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z) / f.Body.Motor.Stats.MoveSpeed;
            trigger.Low = f.Body.Motor.IsCrouching;
            trigger.InAir = f.Body.Standing == null;
            int shots = held.Step(trigger, Time);
            Bullets.Hear(held, f.Eye);
            for (int i = 0; i < shots; i++) Fire(f, new GunShot { Gun = held.Gun, Power = held.Power, Spread = held.Spread });
        }

        /// <summary>From where they are, the way they look.</summary>
        private void Fire(Fighter f, GunShot shot)
        {
            (shot.Eye, shot.Way) = f == You ? Aim.Ray() : (f.Eye, f.Way);
            shot.Barrel = Barrel(f);
            f.FiredAt = Time;
            f.SafeUntil = 0;
            if (_link == null) { Bullets.Fire(f.Id, shot, f == You, Rng); return; }
            shot.Seed = (ushort)Rng.NextInt(ushort.MaxValue);
            _link.Fired(f, shot); // before anything it hits is said
            Bullets.Fire(f.Id, shot, f == You, new Rng(shot.Seed));
        }

        /// <summary>Someone another computer runs.</summary>
        private void ActFar(Fighter f)
        {
            f.Puppet.Step(f);
            f.StepAim(f.Puppet.Aims);
            f.StepEyes();
            while (f.Puppet.Due(out var shot)) ShowShot(f, shot);
            if (f.Body.IsDown)
            {
                if (!f.Body.CountDown()) return;
                f.Body.Restart();
                Back(f);
            }
            else if (!IsGuest) Heal(f);
        }

        /// <summary>What it hits was up to their computer. Here it's only seen and heard.</summary>
        private void ShowShot(Fighter f, GunShot shot)
        {
            f.FiredAt = Time;
            if (shot.Gun == GunCatalog.Smacker) f.ShowSmack();
            Bullets.Fire(f.Id, shot, false, new Rng(shot.Seed));
        }

        /// <summary>A little ahead of the eyes, down and to the right.</summary>
        private static Vector3 Barrel(Fighter f)
        {
            Vector3 way = f.Way, right = new Vector3(f.Ahead.Y, 0, -f.Ahead.X);
            return f.Eye + way * 0.45f + right * 0.18f - Vector3.UnitY * 0.16f; // Bullets keeps it out of walls
        }

        private void Heal(Fighter f)
        {
            if (Mode.Heals && Time - f.LastHurt > HealAfter / f.Boosts.Heal && f.Health < f.Body.Health.Most) f.Body.Health.Heal(HealRate * f.Boosts.Heal * Tick);
        }

        // ---------- Hits and falls ----------

        (float Share, Vector3 Normal) IGunWorld.Cover(Vector3 from, Vector3 step) => Run.Face(from, step);

        /// <summary>Things far away get quieter, and make no sound past range.</summary>
        public void SoundAt(string name, Vector3 where, double range, float intensity = 1)
        {
            if (You != null && Race.Apart(where, You.Position) < range) Show.SoundAt(name, where, (float)range, intensity);
        }

        public bool AreFoes(Fighter a, Fighter b) => a != b && (a.Team == 0 || a.Team != b.Team) && Mode.AreFoes(a, b);

        public void Hit(GunHit hit)
        {
            Fighter by = Find(hit.Shooter), to = Find(hit.Target);
            if (!IsOn || by == null || to == null || by.IsFar) return;
            if (IsGuest) Claim(hit, by, to);
            else Decide(hit, by, to);
        }

        private bool Counts(Fighter by, Fighter to) => to.IsAlive && (by == to || !to.Safe && AreFoes(by, to));

        /// <summary>How hard it pushes them, and whether that throws them. A blast, or a gun made for shoving, does. Ordinary bullets only nudge, however many there are.</summary>
        private (Vector3 Push, bool Throws) PushOf(GunHit hit, Fighter by, Fighter to)
        {
            bool own = by == to;
            var push = hit.Push * (Mode.PushShare(hit, by, to) * (own ? 1 : to.Boosts.Push));
            float hard = push.Length();
            bool throws = hit.Blast || hard >= LimpRules.LeastKnock;
            float most = throws ? MostPush : own ? MostBulletPush : Math.Max(0, MostBulletPush - to.Pushed);
            if (hard > most) push *= most / hard;
            if (!throws && !own) to.Pushed += Math.Min(hard, most);
            return (push, throws);
        }

        private float DamageOf(GunHit hit, Fighter by, Fighter to) => Mode.DamageOf(hit, by, to) * (by == to ? 1 : by.Boosts.DamageOf(hit));

        private void Decide(GunHit hit, Fighter by, Fighter to)
        {
            if (!Counts(by, to)) return;
            bool own = by == to;
            var (push, throws) = PushOf(hit, by, to);
            float damage = DamageOf(hit, by, to), before = to.Health;
            if (own && IsSafeStill(to)) damage = 0;
            bool saved = to.Hat && damage >= before;
            if (saved)
            {
                damage = Math.Max(0, before - 1);
                to.Hat = false;
            }
            if (damage > 0) to.Blame(by, hit.Gun, Math.Min(damage, before), Time);
            if (own && damage > 0) to.LastHurt = Time;
            bool gone = to.Body.Strike(damage, push, throws || own);
            if (saved)
            {
                to.SafeUntil = Time + HatTime;
                Call(to, "Saved by the hat!");
            }
            if (!own && by.IsAlive && by.Boosts.Leech > 0) by.Body.Health.Heal((before - to.Health) * by.Boosts.Leech);
            if (damage > 0) Wounded?.Invoke(hit, by, to, before - to.Health);
            // What they do to themselves has already moved them.
            var felt = own ? Vector3.Zero : push;
            if (damage > 0 || felt != Vector3.Zero) _link?.Hurt(hit, by, to, before - to.Health, gone ? Vector3.Zero : felt, throws);
            if (gone) Out(new Kill { By = own ? Helped(to) : by, Who = to, Gun = own && Helped(to) == null ? hit.Gun : own ? to.LastHurtWith : hit.Gun, Head = hit.Head }, felt);
        }

        private bool IsSafeStill(Fighter f) => Time < f.SafeUntil;

        /// <summary>Whoever hurt them not long ago, who gets the credit when they finish the job themselves.</summary>
        private Fighter Helped(Fighter who) => Time - who.LastHurt < FallTime ? who.LastHurtBy : null;

        /// <summary>Into the lava.</summary>
        private void Fell(Fighter f)
        {
            if (IsGuest)
            {
                f.WasDown = true;
                _link.Fell(f);
                return;
            }
            var by = Helped(f);
            Out(new Kill { By = by, Who = f, Gun = by == null ? null : f.LastHurtWith, Lava = true });
        }

        private void Out(Kill kill, Vector3 push = default)
        {
            var who = kill.Who;
            _link?.Out(kill, push);
            who.WasDown = true;
            who.LostTo = kill.By;
            who.LostToGun = kill.Gun;
            if (IsOn)
            {
                who.Deaths++;
                foreach (var f in Fighters)
                    if (f != kill.By && f != who && who.HurtBy[f.Index] >= AssistDamage && Time - who.HurtAt[f.Index] < AssistTime) f.Assists++;
                if (kill.By != null) Count(kill.By);
                Mode.Killed(kill);
                Rank();
            }
            Killed?.Invoke(kill);
            who.Streak = 0;
            who.Forget();
        }

        private static readonly string[] Quickly = { "", "", "Double!", "Triple!", "Quadruple!", "Pile-up!" };

        private void Count(Fighter by)
        {
            by.Kills++;
            by.BestStreak = Math.Max(by.BestStreak, ++by.Streak);
            by.Quick = Time - by.LastKill < QuickTime ? by.Quick + 1 : 1;
            by.LastKill = Time;
            if (by.Quick > 1) Call(by, Quickly[Math.Min(by.Quick, Quickly.Length - 1)]);
            else if (by.Streak == 3) Call(by, "On a roll!");
            else if (by.Streak == 5) Call(by, "Red hot!");
            else if (by.Streak == 8) Call(by, "Unstoppable!");
            else if (by.Streak == 12) Call(by, "Site legend!");
        }

        internal void Tell(string title, string text = "")
        {
            Told?.Invoke(title, text);
            _link?.Told(null, title, text);
        }

        /// <summary>News about someone: "Mo is the juggernaut!", but "You are" for them.</summary>
        internal void Tell(Fighter who, string words)
        {
            Told?.Invoke(About(who, words), "");
            _link?.Told(who, words, "");
        }

        private string About(Fighter who, string words) => who == You ? $"You are {words}" : $"{who.Name} is {words}";

        internal void Call(Fighter who, string words)
        {
            Called?.Invoke(who, words);
            _link?.Called(who, words);
        }

        // ---------- With friends ----------

        /// <summary>Someone was handed guns, whoever decided it.</summary>
        internal void Handed(Fighter f, GunDef first, GunDef second, bool take)
        {
            if (!take) Mode.Armed(f);
            if (!IsGuest) _link?.Armed(f, first, second, take);
        }

        /// <summary>A round more.</summary>
        internal void Give(Fighter f)
        {
            Mode.Given(f);
            if (!IsGuest) _link?.Given(f);
        }

        /// <summary>A guest's shot hit: the host decides, but the mark, the push of their own rockets and the flash don't wait for it.</summary>
        private void Claim(GunHit hit, Fighter by, Fighter to)
        {
            if (!Counts(by, to)) return;
            var (push, _) = PushOf(hit, by, to);
            if (by == to)
            {
                to.Body.Strike(0, push, true);
                if (hit.Damage > 0) _link.Claimed(hit, by, to);
                return;
            }
            _link.Claimed(hit, by, to);
            float took = Math.Min(DamageOf(hit, by, to), to.Health);
            to.Body.Strike(0, Vector3.Zero, false);
            if (took > 0) Wounded?.Invoke(hit, by, to, took);
        }

        /// <summary>The host: a guest says their shot hit someone.</summary>
        internal void TheyHit(GunHit hit)
        {
            Fighter by = Find(hit.Shooter), to = Find(hit.Target);
            if (!IsOn || IsGuest || !by.IsFar) return;
            var gun = hit.Gun;
            hit.Damage = Math.Clamp(hit.Damage, 0, gun.Damage * gun.Pellets * Math.Max(1, gun.HeadShare) * (1 + gun.BounceGain * gun.Bounces) + 0.01f);
            Decide(hit, by, to);
        }

        /// <summary>The host: a guest's own computer saw them fall.</summary>
        internal void TheyFell(Fighter f)
        {
            if (IsGuest || !f.IsAlive) return;
            f.Body.PutOut();
            Fell(f);
        }

        internal void TheyFired(Fighter f, GunShot shot)
        {
            f.SafeUntil = 0;
            foreach (var g in f.Guns) if (g.Gun == shot.Gun) g.Spend();
            if (!f.Puppet.Waits(shot)) ShowShot(f, shot);
        }

        internal void Heard(uint tick, Pose pose)
        {
            var f = Fighters[pose.Who];
            if (pose.Life != f.Life) return;
            f.Puppet.Hear(tick, pose);
            if (pose.Gun != null) f.Hold(pose.Gun);
        }

        // The rest are a guest doing what the host says.

        internal void SetHealth(Fighter f, float now)
        {
            if (!f.IsAlive) return;
            var health = f.Body.Health;
            health.Reset();
            health.Hurt(health.Most - Math.Clamp(now, 0.01f, health.Most));
        }

        internal void FollowHurt(GunHit hit, Fighter by, Fighter to, float took, float health, Vector3 push, bool lift)
        {
            if (!to.IsAlive) return;
            to.LastHurt = Time;
            if (to == You || by != You) to.Body.Strike(0, to == You ? push : Vector3.Zero, lift);
            SetHealth(to, health);
            if (to == You && took > 0 && health > 0) Show.Hurt(took, false);
            if (by != You && took > 0) Wounded?.Invoke(hit, by, to, took); // or it's been shown already
        }

        internal void FollowOut(Kill kill, Vector3 push)
        {
            var who = kill.Who;
            if (kill.Lava) who.Body.PutOut();
            else who.Body.Strike(10 * who.Body.Health.Most, push, false);
            who.WasDown = true;
            who.LostTo = kill.By;
            who.LostToGun = kill.Gun;
            Killed?.Invoke(kill);
        }

        internal void FollowBack(Fighter f, byte life, Vector3 at, float yaw)
        {
            f.Sent = (at, yaw);
            f.Body.Restart();
            Back(f);
            f.Life = life;
            if (f == You && _begun && IsOn) Show.Sound("respawn");
        }

        internal void FollowItem(ArenaItem item, bool here, GunDef gun, Fighter by)
        {
            item.IsHere = here;
            item.Gun = gun;
            if (by == null) return;
            SoundAt(gun == null ? "heal" : "pickup", item.At, 20);
            Picked?.Invoke(by, item);
        }

        internal void FollowTold(Fighter who, string words, string text) => Told?.Invoke(who == null ? words : About(who, words), text);
        internal void FollowCalled(Fighter who, string words) => Called?.Invoke(who, words);

        /// <summary>After the scores have been put in.</summary>
        internal void FollowStage(Stage stage, float left)
        {
            Rank();
            Left = left;
            if (stage == Now || Now == Stage.Over) return;
            if (stage == Stage.Playing) StartPlaying();
            else if (stage == Stage.Over) Finish();
            else if (stage == Stage.CountIn) { CountAgain(); Left = left; }
            else Now = stage;
        }

        /// <summary>Someone left, so a bot plays on for them, on the host's computer.</summary>
        public void TakeOver(Fighter f)
        {
            if (f == You) return;
            if (IsGuest) { f.Puppet = new Puppet(); return; } // the host's clock from now on
            f.Puppet = null;
            f.Body.Motor.Knockback(f.Velocity, 0);
            f.Bot = new Bot(this, f, _skill, Rng.NextULong());
        }

        /// <summary>The player wants other guns when they next come back.</summary>
        public void Swap(Loadout to)
        {
            You.Loadout = to;
            if (IsGuest) _link.Swapped(You);
        }

        // ---------- Coming back ----------

        private void Back(Fighter f)
        {
            f.WasDown = false;
            f.SafeUntil = Time + SafeTime;
            f.EyeUp = Eyes.Up;
            f.Forget();
            f.Bot?.Reset();
            f.Puppet?.Cut();
            if (!IsGuest)
            {
                f.Life++;
                _link?.Back(f);
                if (Rules.Brings)
                {
                    var guns = f.Loadout ?? Loadout.Any(Rng);
                    f.Arm(guns.Main, guns.Side);
                }
                else Mode.Arm(f);
            }
            Returned?.Invoke(f);
        }

        /// <summary>The spawn that's furthest from trouble: away from enemies, out of their sight, and not where someone has just come back.</summary>
        private (Vector3 At, float Yaw) Spawn(Fighter who)
        {
            if (who.Sent is var (place, way))
            {
                who.Sent = null;
                who.Yaw = way;
                who.Pitch = 0;
                return (place, way);
            }
            int best = 0;
            float most = float.NegativeInfinity;
            for (int i = 0; i < Map.Spawns.Count; i++)
            {
                var spot = Map.Spawns[i];
                float score = (float)Rng.NextDouble() * 4 + SpawnScore(who, spot);
                if (Time - _usedAt[i] < 3) score -= 10;
                if (score <= most) continue;
                most = score;
                best = i;
            }
            _usedAt[best] = Time;
            var at = Map.Spawns[best];
            who.Yaw = at.Yaw;
            who.Pitch = 0;
            return (at.At, at.Yaw);
        }

        private float SpawnScore(Fighter who, ArenaSpot spot)
        {
            float score = 0, nearest = 35;
            if (who.Team > 0 && spot.Team > 0) score += spot.Team == who.Team ? _begun ? 6 : 60 : _begun ? 0 : -60;
            foreach (var f in Fighters)
            {
                if (f == who || !f.IsAlive || !_begun && f.Index > who.Index) continue; // at the start they're put out one by one
                float far = Vector3.Distance(f.Position, spot.At);
                if (far < 1.5f) score -= 100;
                if (!AreFoes(f, who)) continue;
                nearest = Math.Min(nearest, far);
                score -= Math.Max(0, 9 - far) * 5;
                if (_begun && far < 60 && Run.Clear(f.Eye, spot.At + Vector3.UnitY)) score -= 18 * (1 - far / 80);
            }
            return score + nearest;
        }

        // ---------- Things lying about ----------

        private void StepItems()
        {
            foreach (var item in Items)
            {
                if (!item.IsHere)
                {
                    if (Time < item.BackAt) continue;
                    item.IsHere = true;
                    Mode.Restock(item);
                    _link?.Moved(item, null);
                }
                foreach (var f in Fighters)
                {
                    if (!f.IsAlive || Math.Abs(f.Position.Y - item.At.Y) > 1.5f || Race.Apart(f.Position, item.At) > Reach) continue;
                    if (item.Gun == null ? f.Health >= f.Body.Health.Most : f.Has(item.Gun)) continue;
                    if (item.Gun == null) f.Body.Health.Heal(KitHeals);
                    else f.Take(item.Gun);
                    item.IsHere = false;
                    item.BackAt = Time + (item.Gun == null ? KitBack : GunBack);
                    SoundAt(item.Gun == null ? "heal" : "pickup", item.At, 20);
                    Picked?.Invoke(f, item);
                    _link?.Moved(item, f);
                    break;
                }
            }
        }

        // ---------- The score ----------

        public int ScoreOf(Fighter f) => f.Team > 0 ? TeamScores[f.Team] : f.Score;

        /// <summary>1 for the best. People on the same team, or dead level, share a place.</summary>
        public int PlaceOf(Fighter f)
        {
            if (f.Team > 0) return TeamScores[f.Team] >= TeamScores[3 - f.Team] && (TeamScores[1] != TeamScores[2] || f.Team == Table[0].Team) ? 1 : 2;
            int place = 1;
            foreach (var o in Table) if (Compare(o, f) < 0) place++;
            return place;
        }

        private bool Tied
        {
            get
            {
                if (Rules.Teams) return TeamScores[1] == TeamScores[2];
                return Table.Count > 1 && Table[0].Score == Table[1].Score;
            }
        }

        private int Compare(Fighter a, Fighter b)
        {
            int by = ScoreOf(b) - ScoreOf(a);
            if (by == 0) by = b.Score - a.Score;
            if (by == 0) by = b.Kills - a.Kills;
            if (by == 0) by = a.Deaths - b.Deaths;
            return by;
        }

        /// <summary>It's nearly in order already, so this costs next to nothing.</summary>
        private void Rank()
        {
            if (Now == Stage.Over) return;
            for (int i = 1; i < Table.Count; i++)
                for (int j = i; j > 0 && Before(Table[j], Table[j - 1]); j--) (Table[j], Table[j - 1]) = (Table[j - 1], Table[j]);
        }

        private bool Before(Fighter a, Fighter b)
        {
            int by = Compare(a, b);
            if (by == 0) by = a.Team - b.Team; // teams that are level stay together
            if (by == 0) by = a.Index - b.Index; // and every computer has the same order
            return by < 0;
        }

        // ---------- For bots ----------

        /// <summary>The top of whatever is under a place, or minus infinity over the lava. Things up to a step higher count.</summary>
        public float Ground(Vector3 at, float grow = 0)
        {
            double best = double.NegativeInfinity;
            foreach (var b in Run.Blocks)
                if (b.Y <= at.Y + 0.35 && b.Y > best && Math.Abs(at.X - b.X) <= b.Width / 2 + grow && Math.Abs(at.Z - b.Z) <= b.Length / 2 + grow) best = b.Y;
            return (float)best;
        }
    }
}
