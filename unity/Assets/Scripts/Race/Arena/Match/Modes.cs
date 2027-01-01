using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;

namespace FootRace
{
    /// <summary>A party game: what's on its card, and the numbers. Mode has the rules.</summary>
    public sealed class ModeDef
    {
        public string Id, Name;
        /// <summary>The rules in one line.</summary>
        public string Rule;
        /// <summary>A picture in UI/Icons.</summary>
        public string Icon = "star";
        public float Minutes = 5;
        public bool Teams;
        /// <summary>Is there health lying about?</summary>
        public bool Kits = true;
        /// <summary>What a point is called.</summary>
        public string Point = "points";
        /// <summary>What to aim for, if it isn't first to so many points.</summary>
        public string Goal;
        /// <summary>Could people come with guns they've picked themselves? It's up to whoever sets the game up.</summary>
        public bool MayBring;
        /// <summary>They do.</summary>
        public bool Brings { get; private set; }
        public Func<Mode> Make;

        /// <summary>The same, and everyone brings their own guns.</summary>
        internal ModeDef Bringing()
        {
            var copy = (ModeDef)MemberwiseClone();
            copy.Brings = MayBring;
            return copy;
        }
    }

    public static class ArenaModes
    {
        public static readonly IReadOnlyList<ModeDef> All = new[]
        {
            Showdown(ShowdownKind.TwoMinutes),
            new ModeDef { Id = "gun_game", Name = "Gun Game", Rule = "Every knockout gives you the next gun. Finish the rack to win.", Icon = "sliders", Minutes = 7, Point = "guns", Make = () => new GunGame() },
            new ModeDef { Id = "pistols", Name = "Pistols Only", Rule = "Small guns, quick hands. First to 25.", Icon = "gun", Point = "knockouts", Make = () => new Loadouts(25, GunKind.Pistol) },
            new ModeDef { Id = "free_for_all", Name = "Free For All", Rule = "Everyone for themselves. Grab better guns off the floor.", Icon = "star", Point = "knockouts", MayBring = true, Make = () => new FreeForAll() },
            new ModeDef { Id = "teams", Name = "Team Deathmatch", Rule = "Orange against blue. First crew to 40.", Icon = "friends", Teams = true, Point = "knockouts", MayBring = true, Make = () => new TeamFight() },
            new ModeDef { Id = "one_bullet", Name = "One in the Chamber", Rule = "One bullet. One hit. A knockout earns you another.", Icon = "bullet", Kits = false, Point = "knockouts", Make = () => new OneBullet() },
            new ModeDef { Id = "snipers", Name = "Quickscope", Rule = "Snipers only. A head shot is worth two.", Icon = "scope", Point = "points", Make = () => new Snipers() },
            new ModeDef { Id = "rockets", Name = "Rocket Party", Rule = "Rockets for all. Jump on your own to fly.", Icon = "flash", Point = "knockouts", Make = () => new Rockets() },
            new ModeDef { Id = "roulette", Name = "Gun Roulette", Rule = "Everyone's gun changes every 15 seconds.", Icon = "dice", Point = "knockouts", Make = () => new Roulette() },
            new ModeDef { Id = "hill", Name = "King of the Hill", Rule = "Hold the hill alone. A point for every second.", Icon = "crown", Point = "seconds", MayBring = true, Make = () => new Hill() },
            new ModeDef { Id = "juggernaut", Name = "Juggernaut", Rule = "One big brute against the lot of you. Take them down to be next.", Icon = "shake", Point = "points", Make = () => new Juggernaut() },
        };

        public const string ShowdownId = "showdown";
        /// <summary>What a party is made of. A showdown is a whole game by itself.</summary>
        public static readonly IReadOnlyList<ModeDef> Mixed = All.Where(m => m.Id != ShowdownId).ToList();

        public static ModeDef Get(string id) => All.FirstOrDefault(m => m.Id == id) ?? Mixed[0];

        public static ModeDef Showdown(ShowdownKind kind)
        {
            bool lives = kind == ShowdownKind.LastStanding;
            return new ModeDef
            {
                Id = ShowdownId, Name = "Power-Up Showdown", Rule = "Vote on a gun, fight, pick a power. Last gets the best ones.", Icon = "plus",
                Minutes = lives ? FootRace.Showdown.BoutTime / 60 : kind == ShowdownKind.OneMinute ? 1 : 2, Point = lives ? "bouts" : "knockouts",
                Goal = lives ? "Last one standing, best of three" : "Most knockouts when time's up", Make = () => new Showdown(kind)
            };
        }
    }

    /// <summary>The rules of one party game while it's being played.</summary>
    public abstract class Mode
    {
        protected Arena Arena { get; private set; }
        protected Rng Rng => Arena.Rng;
        /// <summary>The score that ends it.</summary>
        public abstract int Limit { get; }
        /// <summary>Somebody has done it.</summary>
        public virtual bool IsDone => Arena.ScoreOf(Arena.Table[0]) >= Limit;
        /// <summary>Whoever is out stays out until the mode says so, and the clock doesn't end it.</summary>
        public virtual bool OneLife => false;
        /// <summary>Health comes back by itself.</summary>
        internal virtual bool Heals => true;

        /// <summary>A place to be, or null.</summary>
        public virtual Vector3? Spot => null;
        /// <summary>Whoever is special just now: the juggernaut, or the king.</summary>
        public virtual Fighter Star => null;
        /// <summary>More than one of them is on the hill.</summary>
        public virtual bool IsFought => false;
        /// <summary>Seconds until something changes for everyone.</summary>
        public virtual float NextIn => 0;
        /// <summary>A line for the player on their screen, or null.</summary>
        public virtual string Note(Fighter you) => null;

        internal virtual void Join(Arena arena) => Arena = arena;
        internal virtual void Begin() { }
        /// <summary>It's counting in again for another bout, on every computer.</summary>
        internal virtual void Recounted() { }
        /// <summary>Gives someone who's just come back their guns.</summary>
        internal abstract void Arm(Fighter f);
        /// <summary>Someone has just been handed guns, on every computer.</summary>
        internal virtual void Armed(Fighter f) { }
        /// <summary>Someone is given a round, on every computer.</summary>
        internal virtual void Given(Fighter f) { }
        /// <summary>For a guest's computer, where nothing else of this runs: how the host says things are.</summary>
        internal virtual void Follow(Fighter star, bool fought, float next) { }
        internal virtual void Step() { }
        internal virtual void Killed(Kill kill)
        {
            if (kill.By != null) Point(kill.By);
        }
        internal virtual void Restock(ArenaItem item) { }
        public virtual bool AreFoes(Fighter a, Fighter b) => true;
        internal virtual float DamageOf(GunHit hit, Fighter by, Fighter to) => hit.Damage;
        internal virtual float PushShare(GunHit hit, Fighter by, Fighter to) => 1;

        protected void Point(Fighter who, int count = 1)
        {
            who.Score += count;
            if (who.Team > 0) Arena.TeamScores[who.Team] += count;
        }
    }

    /// <summary>A knockout is a point, and everyone comes back with something from the same rack.</summary>
    public class Loadouts : Mode
    {
        protected readonly IReadOnlyList<GunDef> Rack;
        public Loadouts(int limit, params GunKind[] kinds) { Limit = limit; Rack = ArenaGuns.Of(kinds); }
        public override int Limit { get; }
        internal override void Arm(Fighter f) => f.Arm(ArenaGuns.Any(Rack, Rng));
    }

    /// <summary>Up the ladder a gun at a time. Being smacked, or hit with the last thing on it, knocks you back down one.</summary>
    public sealed class GunGame : Mode
    {
        private readonly IReadOnlyList<GunDef> _ladder = ArenaGuns.Ladder();
        public override int Limit => _ladder.Count;
        public GunDef GunAt(int rung) => rung < _ladder.Count ? _ladder[rung] : null;

        internal override void Arm(Fighter f) => f.Arm(_ladder[Math.Min(f.Rung, _ladder.Count - 1)]);

        internal override void Killed(Kill kill)
        {
            if (kill.By == null) return;
            if (kill.Gun != null && kill.Gun.Kind == GunKind.Melee && kill.Who.Rung > 0)
            {
                kill.Who.Score = --kill.Who.Rung;
                Arena.Call(kill.Who, "Down a gun!");
            }
            var by = kill.By;
            by.Score = ++by.Rung;
            if (by.IsAlive) Arm(by);
            if (by.Rung == _ladder.Count - 1) Arena.Tell(by, "on the last gun!");
        }

        public override string Note(Fighter you) => GunAt(you.Rung + 1) is GunDef next ? $"Next: {next.Name}" : "Last gun!";
    }

    /// <summary>A pistol each, and the good guns are on the floor.</summary>
    public sealed class FreeForAll : Mode
    {
        private readonly GunDef _first = ArenaGuns.Sidearm();
        private readonly IReadOnlyList<GunDef> _floor = ArenaGuns.Where(g => g.Kind != GunKind.Pistol && g.Kind != GunKind.Melee);
        public override int Limit => 25;

        internal override void Join(Arena arena)
        {
            base.Join(arena);
            for (int i = 0; i < arena.Map.GunSpots.Count; i++) arena.Items.Add(new ArenaItem { At = arena.Map.GunSpots[i], Gun = ArenaGuns.Any(_floor, Rng) });
        }

        internal override void Arm(Fighter f) => f.Arm(_first);
        internal override void Restock(ArenaItem item) { if (item.Gun != null) item.Gun = ArenaGuns.Any(_floor, Rng, item.Gun); }
    }

    public sealed class TeamFight : Loadouts
    {
        public TeamFight() : base(40, GunKind.Rifle, GunKind.Smg, GunKind.Shotgun) { }
        internal override void Arm(Fighter f) => f.Arm(ArenaGuns.Any(Rack, Rng), ArenaGuns.Sidearm());
    }

    /// <summary>Whoever is hit is out. Without a bullet there's the club, or a wait for another one.</summary>
    public sealed class OneBullet : Mode
    {
        private const float Another = 6;
        private const int Pocket = 6;
        private readonly GunDef _gun = ArenaGuns.OneShot(), _club = ArenaGuns.Club();
        private readonly double[] _emptySince = new double[Arena.Most];
        public override int Limit => 15;

        internal override void Arm(Fighter f) => f.Arm(_gun, _club);

        internal override void Armed(Fighter f)
        {
            Pistol(f).NoReload = true;
            Pistol(f).Load(1);
        }

        internal override void Given(Fighter f) => Pistol(f).Load(Math.Min(Pocket, Pistol(f).Rounds + 1));

        private static HeldGun Pistol(Fighter f) => f.Guns[0];

        internal override void Step()
        {
            foreach (var f in Arena.Fighters)
            {
                if (!f.IsAlive || Pistol(f).Rounds > 0) { _emptySince[f.Index] = Arena.Time; continue; }
                if (Arena.Time - _emptySince[f.Index] > Another) Arena.Give(f);
            }
        }

        internal override void Killed(Kill kill)
        {
            base.Killed(kill);
            if (kill.By != null && kill.By.IsAlive) Arena.Give(kill.By);
        }

        internal override float DamageOf(GunHit hit, Fighter by, Fighter to) => by == to ? 0 : hit.Damage > 0 ? 1000 : 0;
        public override string Note(Fighter you) => you.IsAlive && Pistol(you).Rounds == 0 ? _club != null ? "Empty! Hit someone, or wait for a bullet" : "Empty! Another is on its way" : null;
    }

    public sealed class Snipers : Loadouts
    {
        public Snipers() : base(20, GunKind.Sniper) { }
        internal override void Killed(Kill kill)
        {
            if (kill.By == null) return;
            Point(kill.By, kill.Head ? 2 : 1);
            if (kill.Head) Arena.Call(kill.By, "Head shot!");
        }
    }

    /// <summary>Your own rockets hardly hurt and throw you further, so flying about is the point.</summary>
    public sealed class Rockets : Mode
    {
        private const float OwnDamage = 0.25f, OwnPush = 1.35f;
        private readonly IReadOnlyList<GunDef> _rack = ArenaGuns.Where(g => g.Kind == GunKind.Launcher && g.BlastRadius > 0);
        public override int Limit => 20;
        internal override void Arm(Fighter f) => f.Arm(ArenaGuns.Any(_rack, Rng));
        internal override float DamageOf(GunHit hit, Fighter by, Fighter to) => hit.Damage * (by == to ? OwnDamage : 1);
        internal override float PushShare(GunHit hit, Fighter by, Fighter to) => by == to && hit.Blast ? OwnPush : 1;
    }

    /// <summary>The same gun for everyone, and never for long.</summary>
    public sealed class Roulette : Mode
    {
        private const float Every = 15;
        private readonly IReadOnlyList<GunDef> _all = ArenaGuns.Where(g => true);
        private double _next;
        public GunDef Gun { get; private set; }
        /// <summary>Seconds until it changes.</summary>
        public override float NextIn => (float)Math.Max(0, _next - Arena.Time);
        public override int Limit => 20;

        internal override void Join(Arena arena)
        {
            base.Join(arena);
            Gun = ArenaGuns.Any(_all, Rng);
            _next = Every + Arena.CountIn;
        }

        internal override void Arm(Fighter f) => f.Arm(Gun);
        internal override void Follow(Fighter star, bool fought, float next) => _next = Arena.Time + next;

        internal override void Step()
        {
            if (Arena.Time < _next) return;
            _next = Arena.Time + Every;
            Gun = ArenaGuns.Any(_all, Rng, Gun);
            foreach (var f in Arena.Fighters) if (f.IsAlive) Arm(f);
            Arena.Tell(Gun.Name, Gun.Blurb);
        }

        public override string Note(Fighter you) => NextNotes[Math.Clamp((int)Math.Ceiling(NextIn), 0, (int)Every)];
        private static readonly string[] NextNotes = Enumerable.Range(0, (int)Every + 1).Select(s => $"New gun in {s}").ToArray();
    }

    public sealed class Hill : Loadouts
    {
        private const float Tall = 2.6f;
        private float _held;
        private bool _fought;
        /// <summary>Who's on it alone, or null.</summary>
        public Fighter King { get; private set; }
        /// <summary>More than one of them is on it.</summary>
        public override bool IsFought => _fought;

        public Hill() : base(20, GunKind.Rifle, GunKind.Smg, GunKind.Shotgun, GunKind.Pistol) { }
        public override Vector3? Spot => Arena.Map.Hill;
        public override Fighter Star => King;
        internal override void Killed(Kill kill) { } // only the hill counts
        internal override void Follow(Fighter star, bool fought, float next) => (King, _fought) = (star, fought);

        public bool IsOn(Fighter f) => f.IsAlive && f.Position.Y > Arena.Map.Hill.Y - 0.6f && f.Position.Y < Arena.Map.Hill.Y + Tall && Race.Apart(f.Position, Arena.Map.Hill) <= Arena.Map.HillRadius;

        internal override void Step()
        {
            Fighter one = null;
            int on = 0;
            foreach (var f in Arena.Fighters) if (IsOn(f)) { one = f; on++; }
            _fought = on > 1;
            if (on != 1) { if (on == 0) King = null; return; }
            if (King != one)
            {
                King = one;
                _held = 0;
                Arena.Call(one, "King!");
            }
            if ((_held += Arena.Tick) < 1) return;
            _held -= 1;
            Point(one);
        }

        public override string Note(Fighter you) => IsFought ? "The hill is being fought over" : King == null ? "Nobody has the hill" : King == you ? "You have the hill!" : null;
    }

    /// <summary>One of them is hard to hurt and has a big gun. The rest work together, and whoever brings them down is next.</summary>
    public sealed class Juggernaut : Mode
    {
        private const float Tough = 0.28f; // share of the damage
        private const int Prize = 3;
        private readonly IReadOnlyList<GunDef> _big = ArenaGuns.Of(GunKind.Heavy), _rest = ArenaGuns.Of(GunKind.Rifle, GunKind.Smg, GunKind.Shotgun);
        public Fighter Brute { get; private set; }
        public override Fighter Star => Brute;
        public override int Limit => 24;

        internal override void Join(Arena arena)
        {
            base.Join(arena);
            Brute = arena.Fighters[Rng.NextInt(arena.Fighters.Count)];
        }

        internal override void Begin() => Arena.Tell(Brute, "the juggernaut!");
        internal override void Follow(Fighter star, bool fought, float next) => Brute = star ?? Brute;
        internal override void Arm(Fighter f) => f.Arm(ArenaGuns.Any(f == Brute ? _big : _rest, Rng), f == Brute ? null : ArenaGuns.Sidearm());
        public override bool AreFoes(Fighter a, Fighter b) => a == Brute || b == Brute;
        internal override float DamageOf(GunHit hit, Fighter by, Fighter to) => hit.Damage * (to == Brute ? Tough : 1);
        internal override float PushShare(GunHit hit, Fighter by, Fighter to) => to == Brute && by != to ? 0.4f : 1;

        internal override void Killed(Kill kill)
        {
            if (kill.Who != Brute) { if (kill.By == Brute) Point(kill.By); return; }
            if (kill.By != null) Point(kill.By, Prize);
            // A fall nobody caused passes it to someone at random.
            var next = kill.By ?? Arena.Fighters[(Brute.Index + 1 + Rng.NextInt(Arena.Fighters.Count - 1)) % Arena.Fighters.Count];
            Brute = next;
            if (next.IsAlive)
            {
                Arm(next);
                next.Body.Health.Heal(1000);
            }
            Arena.Tell(next, "the juggernaut!");
        }

        public override string Note(Fighter you) => Brute == you ? "You're the juggernaut!" : null;
    }
}
