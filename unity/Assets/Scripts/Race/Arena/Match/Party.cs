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
    }

    /// <summary>
    /// What's played from the arena screen: one mode over and over, or a party of different ones, with points for each place added up over the rounds.
    /// With friends there are always points, and with the same setup, seed and people it goes the same way on every computer.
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
        private readonly List<Part> _people;
        private readonly List<ModeDef> _modes = new List<ModeDef>();
        private readonly List<ArenaMap> _maps = new List<ArenaMap>();
        private Guest[] _guests;
        private bool _counted;

        public ArenaGame(ArenaSetup setup, ulong seed, bool player = true)
        {
            Setup = setup;
            _rng = new Rng(seed);
            _nameFrom = _rng.NextInt(Bot.Names.Length);
            _player = player;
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
        }

        /// <summary>A bot plays for them from now on.</summary>
        public void Left(string id)
        {
            int at = _people.FindIndex(p => p.Id == id);
            if (at < 0) return;
            var part = _people[at];
            part.IsBot = true;
            _people[at] = part;
        }

        /// <summary>Starts the next round, or the same one again.</summary>
        public Arena Next(Show show, bool again = false, ArenaLink link = null)
        {
            var mode = again && Arena != null ? Arena.Rules : IsMix ? Draw(_modes, ArenaModes.All, Arena?.Rules) : ArenaModes.Get(Setup.Mode);
            var map = again && Arena != null ? Arena.Map : string.IsNullOrEmpty(Setup.Map) ? Draw(_maps, ArenaMaps.All, Arena?.Map) : ArenaMaps.All.FirstOrDefault(m => m.Id == Setup.Map) ?? ArenaMaps.All[0];
            ulong seed = _rng.NextULong();
            Arena = _people != null ? new Arena(map, mode, _people, Setup.Skill, show, seed, link) : new Arena(map, mode, Setup.Bots, Setup.Skill, show, seed, _player, _nameFrom);
            _counted = false;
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
        }
    }
}
