using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>What takes a round of a Power-Up Showdown.</summary>
    public enum ShowdownKind { OneMinute, TwoMinutes, LastStanding }

    public static class ShowdownKinds
    {
        public static readonly string[] Names = { "Knockouts, 1 min", "Knockouts, 2 min", "Last one standing" };
    }

    /// <summary>
    /// A round of a Power-Up Showdown: the same gun for everyone, and whatever power cards they've won so far. It's either the most knockouts before the
    /// time is up, or the last one standing, best of three. What goes on between rounds is in ArenaGame.
    /// </summary>
    public sealed class Showdown : Mode
    {
        public const int Bouts = 3, Wins = 2;
        /// <summary>Seconds a bout lasts before everyone left starts losing health, so it always ends.</summary>
        public const float BoutTime = 60;
        private const float Rest = 3, Wears = 5, LeastHealth = 1; // seconds between bouts, and health lost a second

        private readonly ShowdownKind _kind;
        private double _next = double.PositiveInfinity; // when the next bout starts, once one is over
        private int _played, _standing = -1;
        private bool _late;
        private string _note;
        private int _noteFor = -1;

        public Showdown(ShowdownKind kind) => _kind = kind;

        /// <summary>What everyone has, once they've voted.</summary>
        public GunDef Gun { get; private set; }
        /// <summary>The one being played, from 1.</summary>
        public int Bout { get; private set; } = 1;
        public override bool OneLife => _kind == ShowdownKind.LastStanding;
        public override int Limit => OneLife ? Wins : int.MaxValue;
        public override bool IsDone => OneLife && (_played >= Bouts || base.IsDone);

        /// <summary>The vote is in.</summary>
        public void Choose(GunDef gun)
        {
            Gun = gun;
            if (!Arena.IsGuest) foreach (var f in Arena.Fighters) if (f.IsAlive) Arm(f);
        }

        internal override void Arm(Fighter f) => f.Arm(Gun);

        internal override void Begin()
        {
            if (Gun == null) Choose(ArenaGuns.Any(Ballot.Pool, Rng)); // nobody was asked
            foreach (var f in Arena.Fighters) f.Hat = f.Boosts.Hat;
            _late = false;
        }

        internal override void Recounted()
        {
            Bout++;
            _standing = -1;
        }

        internal override void Given(Fighter f) => f.Held?.Refill();

        internal override void Killed(Kill kill)
        {
            var by = kill.By;
            if (by == null) return;
            if (!OneLife) Point(by);
            if (!by.IsAlive) return;
            if (by.Boosts.Meal > 0) by.Body.Health.Heal(by.Boosts.Meal);
            if (by.Boosts.Refills) Arena.Give(by);
        }

        internal override void Step()
        {
            if (!OneLife) return;
            if (Arena.Time >= _next)
            {
                _next = double.PositiveInfinity;
                Arena.Recount();
                return;
            }
            if (!double.IsInfinity(_next)) return;
            int left = 0;
            Fighter last = null;
            foreach (var f in Arena.Fighters) if (f.IsAlive) { left++; last = f; }
            if (left > 1) { if (Arena.Left <= 0) Wear(); return; }
            _played++;
            if (last != null)
            {
                Point(last);
                Arena.Tell(last, "the last one standing!");
            }
            else Arena.Tell("Nobody's left!", "No one takes that bout");
            _next = Arena.Time + Rest;
        }

        /// <summary>Nobody can hide for ever. The last of them isn't worn out with the rest.</summary>
        private void Wear()
        {
            if (!_late) Arena.Tell("Time's up!", "Everyone is losing health");
            _late = true;
            int left = 0;
            foreach (var f in Arena.Fighters) if (f.IsAlive) left++;
            foreach (var f in Arena.Fighters)
            {
                if (!f.IsAlive || left < 2) continue;
                if (f.Health > Wears * Arena.Tick + LeastHealth) f.Body.Health.Hurt(Wears * Arena.Tick);
                else { Arena.WornOut(f); left--; }
            }
        }

        /// <summary>No health comes back by itself once time is up.</summary>
        internal override bool Heals => !_late;

        public override string Note(Fighter you)
        {
            if (!OneLife) return null;
            int left = 0;
            foreach (var f in Arena.Fighters) if (f.IsAlive) left++;
            int key = Bout * 100 + left;
            if (key != _noteFor) (_noteFor, _note) = (key, $"Bout {Bout} of {Bouts}  •  {left} left");
            return _note;
        }
    }

    /// <summary>The vote on a round's gun: three of them, or whatever comes. The choices are numbered from 0, and the last is Random.</summary>
    public sealed class Ballot
    {
        public const int Choices = 4, Random = 3;
        private const int None = -1;

        /// <summary>Anything that shoots.</summary>
        public static readonly IReadOnlyList<GunDef> Pool = ArenaGuns.Where(g => g.Kind != GunKind.Melee);

        public readonly IReadOnlyList<GunDef> Guns;
        private readonly int[] _votes;
        /// <summary>Which choice won, or -1 while it's open.</summary>
        public int Won { get; private set; } = None;
        /// <summary>The gun it came to.</summary>
        public GunDef Gun { get; private set; }
        public bool IsOpen => Won == None;

        /// <summary>Three different kinds of gun, and none of the ones they had to choose from last time.</summary>
        internal Ballot(int people, Rng rng, Ballot last)
        {
            _votes = Enumerable.Repeat(None, people).ToArray();
            var left = Pool.Where(g => last == null || !last.Guns.Contains(g) && last.Gun != g).ToList();
            var guns = new List<GunDef>();
            while (guns.Count < Random)
            {
                var gun = left[rng.NextInt(left.Count)];
                guns.Add(gun);
                left.RemoveAll(g => g.Kind == gun.Kind);
            }
            Guns = guns;
        }

        public bool HasVoted(int who) => _votes[who] != None;
        public int VoteOf(int who) => _votes[who];
        public int Count(int choice) => _votes.Count(v => v == choice);

        /// <summary>False if it's too late, or not a choice. They can't change their mind.</summary>
        internal bool Cast(int who, int choice)
        {
            if (!IsOpen || who < 0 || who >= _votes.Length || HasVoted(who) || choice < 0 || choice >= Choices) return false;
            _votes[who] = choice;
            return true;
        }

        internal bool AllIn => _votes.All(v => v != None);

        /// <summary>The most votes wins, and a draw goes to one of them by luck.</summary>
        internal void Close(Rng rng)
        {
            int most = Enumerable.Range(0, Choices).Max(Count);
            var level = Enumerable.Range(0, Choices).Where(c => Count(c) == most).ToList();
            Won = level[rng.NextInt(level.Count)];
            var rest = Pool.Where(g => !Guns.Contains(g)).ToList();
            var any = rest[rng.NextInt(rest.Count)];
            Gun = Won == Random ? any : Guns[Won];
        }
    }
}
