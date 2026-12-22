using System;
using System.Collections.Generic;
using System.Linq;

namespace FootRace.Core
{
    public enum MatchPhase { ReadyToRace, Racing, Drafting, Finished }

    public sealed class PlayerState
    {
        public string Id { get; }
        public int Points { get; internal set; }
        public int Wins { get; internal set; }
        public int LastPlace { get; internal set; }
        public List<UpgradeDef> Upgrades { get; } = new List<UpgradeDef>();
        /// <summary>The upgrades this player can choose from right now, or null.</summary>
        public List<UpgradeDef> Offer { get; internal set; }
        public CharacterStats Stats => CharacterStats.From(Upgrades);

        public PlayerState(string id) { Id = id; }
    }

    public struct RaceResult
    {
        public string PlayerId;
        /// <summary>Seconds, or null if they hadn't finished when the race ended.</summary>
        public double? FinishTime;
        /// <summary>How far along the course they got. Orders the players who didn't finish.</summary>
        public float Progress;
    }

    /// <summary>Runs a whole match: race, draft, repeat, then a winner. Lives on the host.</summary>
    public sealed class Match
    {
        public const int DefaultRaceCount = 6;
        public const int MaxPlayers = 8;
        public const int DidNotFinishPoints = 1;
        private static readonly int[] PointsByPlace = { 10, 8, 6, 5, 4, 3, 2, 2 };

        private readonly Rng _rng;
        private readonly IReadOnlyList<SectionDef> _sections;
        private readonly List<PlayerState> _players;

        public int RaceCount { get; }
        public int RaceNumber { get; private set; } = 1;
        public MatchPhase Phase { get; private set; } = MatchPhase.ReadyToRace;
        public Course Course { get; private set; }
        public IReadOnlyList<PlayerState> Players => _players;
        public bool IsFinalRace => RaceNumber == RaceCount;

        public Match(IEnumerable<string> playerIds, ulong seed, IReadOnlyList<SectionDef> sections, int raceCount = DefaultRaceCount)
        {
            _players = playerIds.Select(id => new PlayerState(id)).ToList();
            if (_players.Count < 1 || _players.Count > MaxPlayers)
                throw new ArgumentException($"A match needs 1 to {MaxPlayers} players.");
            if (_players.Select(p => p.Id).Distinct().Count() != _players.Count)
                throw new ArgumentException("Player ids must be unique.");
            if (raceCount < 1) throw new ArgumentOutOfRangeException(nameof(raceCount));
            RaceCount = raceCount;
            _sections = sections;
            _rng = new Rng(seed);
        }

        public PlayerState Player(string id) =>
            _players.FirstOrDefault(p => p.Id == id) ?? throw new ArgumentException($"No player '{id}'.");

        public Course StartRace()
        {
            Require(MatchPhase.ReadyToRace);
            Course = CourseBuilder.Build(_rng.NextULong(), RaceNumber, RaceCount, _sections);
            Phase = MatchPhase.Racing;
            return Course;
        }

        /// <summary>Scores the race. Players missing from the results count as not finishing.</summary>
        public void EndRace(IEnumerable<RaceResult> results)
        {
            Require(MatchPhase.Racing);
            var byId = results.ToDictionary(r => r.PlayerId);
            var ranked = _players
                .Select(p => (player: p, result: byId.TryGetValue(p.Id, out var r) ? r : new RaceResult { PlayerId = p.Id }))
                .OrderBy(x => x.result.FinishTime ?? double.MaxValue)
                .ThenByDescending(x => x.result.Progress)
                .ToList();

            for (int i = 0; i < ranked.Count; i++)
            {
                var (player, result) = ranked[i];
                bool finished = result.FinishTime.HasValue;
                player.LastPlace = i + 1;
                if (i == 0 && finished) player.Wins++;
                player.Points += (finished ? PointsByPlace[i] : DidNotFinishPoints) * (IsFinalRace ? 2 : 1);
            }

            if (IsFinalRace) { Phase = MatchPhase.Finished; return; }

            Phase = MatchPhase.Drafting;
            foreach (var p in _players)
                p.Offer = UpgradeDraft.Roll(_rng, p.LastPlace, _players.Count, p.Upgrades);
            AdvanceIfDrafted();
        }

        public void Pick(string playerId, int offerIndex)
        {
            Require(MatchPhase.Drafting);
            var player = Player(playerId);
            if (player.Offer == null) throw new InvalidOperationException($"'{playerId}' has already picked.");
            if (offerIndex < 0 || offerIndex >= player.Offer.Count) throw new ArgumentOutOfRangeException(nameof(offerIndex));
            player.Upgrades.Add(player.Offer[offerIndex]);
            player.Offer = null;
            AdvanceIfDrafted();
        }

        /// <summary>Call when the draft timer runs out: picks at random for anyone still deciding.</summary>
        public void PickForStragglers()
        {
            Require(MatchPhase.Drafting);
            foreach (var p in _players.Where(p => p.Offer != null).ToList())
                Pick(p.Id, _rng.NextInt(p.Offer.Count));
        }

        /// <summary>Call when someone disconnects, so the match doesn't wait for them.</summary>
        public void RemovePlayer(string playerId)
        {
            _players.Remove(Player(playerId));
            if (_players.Count == 0) Phase = MatchPhase.Finished;
            else if (Phase == MatchPhase.Drafting) AdvanceIfDrafted();
        }

        /// <summary>Best first. Ties go to most race wins, then the better place in the last race.</summary>
        public List<PlayerState> Standings() => _players
            .OrderByDescending(p => p.Points).ThenByDescending(p => p.Wins).ThenBy(p => p.LastPlace).ToList();

        private void AdvanceIfDrafted()
        {
            foreach (var p in _players) if (p.Offer != null && p.Offer.Count == 0) p.Offer = null;
            if (_players.Any(p => p.Offer != null)) return;
            RaceNumber++;
            Phase = MatchPhase.ReadyToRace;
        }

        private void Require(MatchPhase phase)
        {
            if (Phase != phase) throw new InvalidOperationException($"Needs phase {phase}, but the match is in {Phase}.");
        }
    }
}
