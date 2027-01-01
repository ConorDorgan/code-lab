using System;
using System.Collections.Generic;
using System.Linq;
using FootRace.Core;

namespace FootRace
{
    /// <summary>What's picked on the arena screen. It's kept between games, so everything in it is plain.</summary>
    [Serializable]
    public sealed class ArenaSetup
    {
        public const string Party = "party";
        public const int MostRounds = 10;

        /// <summary>A mode's id, or Party for a few of them in a row.</summary>
        public string Mode = Party;
        /// <summary>A map's id, or empty for any.</summary>
        public string Map = "";
        public int Bots = 5, Rounds = 5;
        /// <summary>With friends: bots make it up to this many. 0 for none.</summary>
        public int Fill = 6;
        /// <summary>0 easy, 1 normal, 2 hard.</summary>
        public int Skill = 1;
        public ViewRule View;
        /// <summary>What takes a round of a showdown.</summary>
        public ShowdownKind Showdown = ShowdownKind.TwoMinutes;
        /// <summary>Everyone comes with their own loadout, in the modes that suit it.</summary>
        public bool Loadouts = true;
    }

    /// <summary>
    /// What's played from the arena screen: one mode over and over, or a party of different ones, with points for each place added up over the rounds.
    /// With friends there are always points, and with the same setup, seed and people it goes the same way on every computer.
    /// A Power-Up Showdown also has a vote on the gun before each round, and cards to pick from after it: the further down someone came, the rarer.
    /// Those have to be told to it in the same order everywhere too.
    /// </summary>
    public sealed class ArenaGame
    {
        /// <summary>For first place, second and so on.</summary>
        public static readonly int[] PlacePoints = { 10, 7, 5, 4, 3, 2, 1, 0 };
        public const int TeamWin = 8, TeamLoss = 3;

        public sealed class Guest
        {
            public string Name;
            public int Colour, Points, Last;
            public bool IsYou;
        }

        public readonly ArenaSetup Setup;
        public bool IsParty => IsMix || _people != null;
        private bool IsMix => Setup.Mode == ArenaSetup.Party;
        public bool IsShowdown => Setup.Mode == ArenaModes.ShowdownId;
        /// <summary>In a showdown: everyone's cards, in the order of Arena.Fighters.</summary>
        public IReadOnlyList<Kit> Kits { get; private set; } = Array.Empty<Kit>();
        /// <summary>The vote on this round's gun, or null if it isn't a showdown.</summary>
        public Ballot Vote { get; private set; }
        /// <summary>Is anyone still picking a card?</summary>
        public bool Picking => Kits.Any(k => k.CanChoose);
        /// <summary>The one who's you.</summary>
        public Kit Kit => IsShowdown ? Kits[Arena.You.Index] : null;
        public IReadOnlyList<Part> People => _people;
        /// <summary>The player's own guns when playing alone. Online, everyone's come with them.</summary>
        public Loadout Yours = Loadout.Usual[0];
        /// <summary>Rounds finished.</summary>
        public int Played { get; private set; }
        /// <summary>The last round of a party has been played. A single mode never is.</summary>
        public bool IsOver => IsParty && Played >= Setup.Rounds;
        /// <summary>Everyone's points so far, best first.</summary>
        public readonly List<Guest> Table = new List<Guest>();
        /// <summary>The round being played.</summary>
        public Arena Arena { get; private set; }

        private readonly Rng _rng;
        private readonly int _nameFrom;
        private readonly bool _player;
        private List<Part> _people;
        private readonly List<ModeDef> _modes = new List<ModeDef>();
        private readonly List<ArenaMap> _maps = new List<ArenaMap>();
        private Guest[] _guests;
        private bool _counted;
        private readonly Dictionary<int, int> _early = new Dictionary<int, int>();
        private ulong[] _minds;

        public ArenaGame(ArenaSetup setup, ulong seed, bool player = true)
        {
            Setup = setup;
            _rng = new Rng(seed);
            _nameFrom = _rng.NextInt(Bot.Names.Length);
            _player = player;
            if (!IsShowdown) return;
            _people = Arena.Alone(setup.Bots, player, _nameFrom);
            Kits = _people.Select(p => new Kit()).ToList();
        }

        /// <summary>With friends, in the same order on every computer. Bots fill the places left.</summary>
        public ArenaGame(ArenaSetup setup, ulong seed, IEnumerable<Part> people) : this(setup, seed)
        {
            _people = people.Take(Arena.Most).ToList();
            var colours = Enumerable.Range(0, Arena.Most).Except(_people.Select(p => p.Colour)).ToList();
            for (int i = 0; _people.Count < Math.Clamp(setup.Fill, 2, Arena.Most); i++)
            {
                string name = Bot.Names[(_nameFrom + i) % Bot.Names.Length];
                _people.Add(new Part { Id = "bot " + i, Name = name, Colour = colours[i], Style = Style.Of(name), IsBot = true });
            }
            if (IsShowdown) Kits = _people.Select(p => new Kit()).ToList();
        }

        /// <summary>A bot plays for them from now on, and makes up their mind for them.</summary>
        public void Left(string id)
        {
            int at = _people.FindIndex(p => p.Id == id);
            if (at < 0) return;
            var part = _people[at];
            part.IsBot = true;
            _people[at] = part;
            if (!IsShowdown) return;
            if (Vote != null && Vote.Cast(at, Ballot.Random)) Settle();
            Choose(at);
        }

        /// <summary>They're here again, and make up their own mind from now on.</summary>
        public void Back(string id)
        {
            int at = _people.FindIndex(p => p.Id == id);
            if (at < 0) return;
            var part = _people[at];
            part.IsBot = false;
            _people[at] = part;
        }

        /// <summary>Someone votes on the gun. Once everyone has, it's settled. False if they can't.</summary>
        public bool Cast(int who, int choice)
        {
            if (Vote == null || !Vote.Cast(who, choice)) return false;
            Settle();
            return true;
        }

        private void Settle()
        {
            if (!Vote.IsOpen || !Vote.AllIn) return;
            Vote.Close(_rng);
            ((Showdown)Arena.Mode).Choose(Vote.Gun);
        }

        /// <summary>Someone takes one of their cards. Online, word of it can come before the round has ended here, and then it waits for the deal.</summary>
        public bool Take(int who, int index)
        {
            if (who < 0 || who >= Kits.Count) return false;
            if (!_counted) { _early[who] = index; return false; }
            return Kits[who].Take(index);
        }

        /// <summary>A bot makes up its mind. It comes to the same whenever it's asked, as someone can leave before or after the deal.</summary>
        private void Choose(int who)
        {
            if (Kits[who].CanChoose) Kits[who].Take(UpgradeDraft.Choose(new Rng(_minds[who]), Kits[who].Offer));
        }

        /// <summary>After a round, everyone gets three cards to pick from, and the further back they came the rarer they are. Bots pick at once.</summary>
        private void Deal()
        {
            for (int place = 1; place <= Arena.Table.Count; place++)
            {
                var f = Arena.Table[place - 1];
                var kit = Kits[f.Index];
                kit.Deal(_rng, place, Arena.Table.Count, ArenaPowers.All);
            }
            _minds = Kits.Select(k => _rng.NextULong()).ToArray();
            for (int i = 0; i < Kits.Count; i++)
            {
                if (_early.TryGetValue(i, out int index)) Kits[i].Take(index);
                if (_people[i].IsBot) Choose(i);
            }
            _early.Clear();
        }

        /// <summary>Starts the next round, or the same one again.</summary>
        public Arena Next(Show show, bool again = false, ArenaLink link = null)
        {
            var mode = again && Arena != null ? Arena.Rules : IsMix ? Draw(_modes, ArenaModes.Mixed, ArenaModes.Mixed.FirstOrDefault(m => m.Id == Arena?.Rules.Id)) : IsShowdown ? ArenaModes.Showdown(Setup.Showdown) : ArenaModes.Get(Setup.Mode);
            if (Setup.Loadouts && mode.MayBring) mode = mode.Bringing();
            var map = again && Arena != null ? Arena.Map : string.IsNullOrEmpty(Setup.Map) ? Draw(_maps, ArenaMaps.For(_people?.Count ?? Setup.Bots + 1), Arena?.Map) : ArenaMaps.All.FirstOrDefault(m => m.Id == Setup.Map) ?? ArenaMaps.All[0];
            ulong seed = _rng.NextULong();
            for (int i = 0; i < Kits.Count; i++)
            {
                Kits[i].Close();
                var part = _people[i];
                part.Powers = Kits[i].Has.ToArray();
                _people[i] = part;
            }
            var people = _people ?? Arena.Alone(Setup.Bots, _player, _nameFrom);
            for (int i = 0; i < people.Count; i++)
            {
                var part = people[i];
                part.Loadout = _people == null ? part.IsYou ? Yours : null : Arena?.Fighters[i].Loadout ?? part.Loadout; // they can change it during a round
                people[i] = part;
            }
            Arena = new Arena(map, mode, people, Setup.Skill, show, seed, link);
            _counted = false;
            if (IsShowdown)
            {
                Vote = new Ballot(_people.Count, _rng, Vote);
                for (int i = 0; i < _people.Count; i++)
                {
                    int likes = _rng.NextInt(Ballot.Choices);
                    if (_people[i].IsBot) Cast(i, likes);
                }
            }
            if (_guests == null)
            {
                _guests = Arena.Fighters.Select(f => new Guest { Name = f.Name, Colour = f.Colour, IsYou = f == Arena.You }).ToArray();
                Table.AddRange(_guests);
            }
            return Arena;
        }

        /// <summary>Everything comes up once before anything comes up again, and never twice in a row.</summary>
        private T Draw<T>(List<T> left, IReadOnlyList<T> all, T last) where T : class
        {
            if (left.Count == 0) left.AddRange(all);
            int at = _rng.NextInt(left.Count);
            if (left[at] == last && left.Count > 1) at = (at + 1) % left.Count;
            var one = left[at];
            left.RemoveAt(at);
            return one;
        }

        /// <summary>Adds up the round's points once it's over.</summary>
        public void Count()
        {
            if (_counted || Arena.Now != Arena.Stage.Over) return;
            _counted = true;
            Played++;
            foreach (var f in Arena.Fighters)
            {
                int place = Arena.PlaceOf(f);
                var guest = _guests[f.Index];
                guest.Last = f.Team > 0 ? place == 1 ? TeamWin : TeamLoss : PlacePoints[Math.Min(place, PlacePoints.Length) - 1];
                guest.Points += guest.Last;
            }
            var order = Table.OrderByDescending(g => g.Points).ThenByDescending(g => g.Last).ToList();
            Table.Clear();
            Table.AddRange(order);
            if (IsShowdown && !IsOver) Deal();
        }
    }
}
