using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

namespace FootRace.Online.Tests
{
    /// <summary>Dropping out in the middle of a match and coming back to it.</summary>
    public class RejoinTests
    {
        private static Orders Runs(Friend f) => new Orders { Move = Vector2.UnitY };

        /// <summary>Cut off for this long, and then their internet is back.</summary>
        private static void Drop(Party party, Friend who, double seconds)
        {
            who.Wire.Unplugged = true;
            party.Run(seconds);
            who.Wire.Unplugged = false;
        }

        private static bool IsIn(Party party) => party.Friends.All(f => f.Room.Status == LobbyStatus.Racing && f.Room.Players.Count == party.Friends.Count && f.Match.Players.All(p => !p.HasLeft));

        [Fact]
        public void Someone_cut_off_gets_back_into_the_race_by_themselves()
        {
            var party = new Party(3).Begin().Racing();
            var guest = party.Friends[2];
            ushort me = guest.Room.Me;
            guest.Plays = Runs;
            party.Run(1);
            guest.Plays = f => default;
            party.Run(0.5);
            var old = guest.Race;
            float reached = guest.Race.You.Position.Z;
            Drop(party, guest, 18);
            Assert.Equal(LobbyStatus.Rejoining, guest.Room.Status);
            Assert.Contains($"{me} left", party.Host.Said);
            Assert.True(party.Host.Ghost(party.Friends[1]) != null && party.Host.Race.Ghosts.Find(g => g.Id == me).HasLeft);

            Assert.True(party.Until(() => IsIn(party), 15), $"{guest.Room.Status} {guest.Room.Problem}");
            Assert.Equal(me, guest.Room.Me);
            Assert.NotSame(old, guest.Race);
            Assert.All(party.Friends, f => Assert.Equal(party.Host.Room.Players.Select(p => p.Id + p.Name + p.Colour), f.Room.Players.Select(p => p.Id + p.Name + p.Colour)));
            Assert.Contains($"{me} is back", party.Host.Said);
            Assert.Contains($"{me} is back", party.Friends[1].Said);
            // At their last checkpoint, with the course where it is for everyone.
            Assert.True(guest.Race.You.Position.Z <= reached + 0.1f);
            Assert.InRange(guest.Race.Run.Time - party.Host.Race.Run.Time, -0.15, 0.15);
            Assert.InRange(guest.Race.Clock - party.Host.Race.Clock, -0.15f, 0.15f);

            guest.Plays = Runs;
            party.Run(1);
            guest.Plays = f => default;
            party.Run(0.6);
            foreach (var f in new[] { party.Host, party.Friends[1] }) Assert.True(Vector3.Distance(f.Ghost(guest).Position, guest.Race.You.Position) < 0.5f);
            Assert.True(Vector3.Distance(guest.Ghost(party.Host).Position, party.Host.Race.You.Position) < 0.5f);
            // And they can be hit again.
            party.Run(3);
            float health = guest.Race.You.Health.Current;
            party.Host.Ghost(guest).Take(new ShoveHit { TargetId = "p" + me, Damage = 20 });
            party.Run(0.5);
            Assert.True(guest.Race.You.Health.Current < health);
        }

        [Fact]
        public void They_go_on_from_their_last_checkpoint()
        {
            var party = new Party(2).Begin().Racing();
            var guest = party.Friends[1];
            var check = guest.Race.Run.Blocks.First(b => b.Plan.IsCheckpoint && b.Z > 1 && !b.Finish);
            guest.Race.You.Place(new Vector3((float)check.X, (float)check.Y, (float)check.Z + 0.5f), Vector3.Zero);
            party.Run(0.5);
            Drop(party, guest, 18);
            Assert.True(party.Until(() => IsIn(party), 15));
            Assert.Equal(check.Phase, guest.Race.You.Checkpoint.Phase);
            Assert.InRange(guest.Race.You.Position.Z, (float)check.Z - 1, (float)check.Z + 1);
        }

        [Fact]
        public void Courses_points_and_upgrades_from_while_they_were_away_are_the_same()
        {
            var party = new Party(3);
            party.Host.Setup.Changes.Add(new MatchSetup.Change { Id = MatchSetup.Dials.First(d => d.Id == "upgrades").Id, Value = 1 });
            party.Begin(Friend.Library.Take(3).Select(c => c.Id).ToArray());
            party.Racing();
            var guest = party.Friends[2];
            void Finish(params Friend[] who) { foreach (var f in who) { f.Match.FinishedHere(30 + f.Room.Me); party.Run(0.3); } }
            Finish(guest, party.Host);
            Drop(party, guest, 16); // gone while the first course is still on
            Assert.Equal(LobbyStatus.Rejoining, guest.Room.Status);
            guest.Wire.Unplugged = true;
            Finish(party.Friends[1]);
            Assert.True(party.Until(() => party.Host.Match.Race == 1 && party.Host.Match.Now == OnlineMatch.Phase.Racing, 60), $"{party.Host.Match.Race} {party.Host.Match.Now} {string.Join(" | ", party.Host.Said)}");
            guest.Wire.Unplugged = false;
            Assert.True(party.Until(() => IsIn(party), 30), $"{guest.Room.Status} {guest.Room.Problem}");
            string State(Friend f) => $"{f.Match.Race} {f.Match.Now} " + string.Join(" ", f.Match.Players.Select(p => $"{p.Id}:{p.Points}:{string.Join(",", p.Kit.Has.Select(u => u.Id))}:{string.Join(",", p.Times)}"));
            Assert.Single(party.Friends.Select(State).Distinct());
            Assert.Contains(party.Host.Match.Players, p => p.Kit.Has.Count > 0);
            party.Run(4);
            Finish(party.Friends.ToArray());
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Race == 2 && f.Match.Now == OnlineMatch.Phase.Racing), 60));
            Assert.Single(party.Friends.Select(State).Distinct());
            party.Run(4);
            Finish(party.Friends.ToArray());
            Assert.True(party.Until(() => party.Friends.All(f => f.Match.Now == OnlineMatch.Phase.Over), 60));
            Assert.Single(party.Friends.Select(State).Distinct());
            party.Run(2);
            Assert.All(party.Friends, f => Assert.Equal(LobbyStatus.Waiting, f.Room.Status)); // and ready for another
        }

        [Fact]
        public void Someone_who_had_finished_is_still_finished()
        {
            var party = new Party(3).Begin().Racing();
            var guest = party.Friends[1];
            guest.Match.FinishedHere(21);
            party.Run(0.5);
            Drop(party, guest, 17);
            Assert.True(party.Until(() => IsIn(party), 15));
            Assert.True(guest.Race.You.Done);
            Assert.Equal(21, guest.Race.Clock);
            Assert.Equal(21, guest.Match.TimeOf(guest.Room.Me));
            Assert.InRange(guest.Match.TimeLeft.Value - party.Host.Match.TimeLeft.Value, -0.3, 0.3);
        }

        [Fact]
        public void Closing_the_game_and_opening_it_again_works_too()
        {
            var party = new Party(3).Begin().Racing();
            var was = party.Friends[2];
            ushort me = was.Room.Me;
            party.Friends.Remove(was);
            was.Wire.Unplugged = true; // it crashed, so it never said goodbye
            party.Run(4);
            var again = new Friend(party.Net);
            again.Room.Key = was.Room.Key;
            party.Friends.Add(again);
            again.Room.Join(party.Host.Room.Code.ToLowerInvariant(), "Player");
            Assert.True(party.Until(() => IsIn(party), 10), again.Room.Problem);
            Assert.Equal(me, again.Room.Me);
            Assert.Equal(3, party.Host.Room.Players.Count);
        }

        [Fact]
        public void Nobody_else_can_take_their_seat()
        {
            var party = new Party(2).Begin().Racing();
            var was = party.Friends[1];
            party.Friends.Remove(was);
            was.Wire.Unplugged = true;
            party.Run(4);
            var stranger = new Friend(party.Net);
            party.Friends.Add(stranger);
            stranger.Room.Join(party.Host.Room.Code, "Player");
            party.Run(3);
            Assert.Equal(LobbyStatus.Failed, stranger.Room.Status);
            Assert.Contains("already started", stranger.Room.Problem);
            // Nor someone with the same key while the one who has it is still there, like a second copy of the game.
            var (host, guest) = (new Party(2).Begin().Racing(), (Friend)null);
            guest = new Friend(host.Net);
            guest.Room.Key = host.Friends[1].Room.Key;
            guest.Room.Join(host.Host.Room.Code, "Player");
            host.Friends.Add(guest);
            host.Run(3);
            Assert.Equal(LobbyStatus.Failed, guest.Room.Status);
            Assert.Equal(LobbyStatus.Racing, host.Friends[1].Room.Status);
        }

        [Fact]
        public void It_gives_up_in_the_end_and_can_be_stopped()
        {
            var party = new Party(3).Begin().Racing();
            var (one, two) = (party.Friends[1], party.Friends[2]);
            one.Wire.Unplugged = two.Wire.Unplugged = true;
            party.Net.IsDown = true;
            party.Run(20);
            Assert.Equal(LobbyStatus.Rejoining, one.Room.Status);
            two.Room.Leave();
            Assert.Equal(LobbyStatus.Offline, two.Room.Status);
            party.Run(Room.RejoinFor);
            Assert.Equal(LobbyStatus.Failed, one.Room.Status);
            Assert.Contains("Lost the connection", one.Room.Problem);
            Assert.Equal(LobbyStatus.Offline, two.Room.Status);
        }

        [Fact]
        public void If_the_host_has_gone_it_says_so()
        {
            var party = new Party(2).Begin().Racing();
            var guest = party.Friends[1];
            guest.Wire.Unplugged = true;
            party.Run(17);
            party.Host.Room.Leave();
            party.Run(1);
            guest.Wire.Unplugged = false;
            party.Run(5);
            Assert.Equal(LobbyStatus.Failed, guest.Room.Status);
            Assert.Contains("closed", guest.Room.Problem);
        }

        [Fact]
        public void If_the_match_is_over_by_then_they_are_back_in_the_room()
        {
            var party = new Party(3).Begin().Racing();
            var guest = party.Friends[2];
            guest.Wire.Unplugged = true;
            party.Run(16);
            foreach (var f in party.Friends.Take(2)) f.Match.FinishedHere(20 + f.Room.Me);
            Assert.True(party.Until(() => party.Host.Room.Status == LobbyStatus.Waiting, 20));
            guest.Wire.Unplugged = false;
            Assert.True(party.Until(() => guest.Room.Status == LobbyStatus.Waiting, 20));
            Assert.Equal(3, party.Host.Room.Players.Count);
        }

        [Fact]
        public void Someone_cut_off_while_waiting_in_the_room_gets_back_too()
        {
            var party = new Party(3);
            Drop(party, party.Friends[1], 17);
            Assert.Equal(2, party.Host.Room.Players.Count);
            Assert.True(party.Until(() => party.Friends.All(f => f.Room.Status == LobbyStatus.Waiting && f.Room.Players.Count == 3), 15));
        }

        [Fact]
        public void It_works_again_and_again_on_a_bad_connection()
        {
            var party = new Party(3, n => { n.Lost = 0.15; n.Jitter = 0.1; }).Begin().Racing();
            var guest = party.Friends[2];
            for (int i = 0; i < 4; i++)
            {
                Drop(party, guest, 17);
                Assert.True(party.Until(() => IsIn(party), 30), $"time {i}: {guest.Room.Status} {guest.Room.Problem}");
                party.Run(1);
                Assert.InRange(guest.Race.Run.Time - party.Host.Race.Run.Time, -0.6, 0.6);
            }
        }
    }

    public partial class OnlineArenaTests
    {
        private static void Drop(Gang gang, Mate who, double seconds)
        {
            who.Wire.Unplugged = true;
            gang.Run(seconds);
            who.Wire.Unplugged = false;
            Assert.True(gang.Until(() => gang.Mates.All(m => m.Room.Status == LobbyStatus.Racing && m.Match.Players.All(p => !p.HasLeft)), 30), $"{who.Room.Status} {who.Room.Problem}");
        }

        [Theory, InlineData("free_for_all"), InlineData("teams"), InlineData("gun_game"), InlineData("one_bullet"), InlineData("hill")]
        public void Someone_cut_off_takes_over_from_their_bot(string mode)
        {
            var gang = new Gang(3, new ArenaSetup { Mode = mode, Map = "toy_box", Fill = 5, Rounds = 1, Skill = 1 }).Playing();
            var guest = gang.Mates[2];
            string id = guest.You.Id;
            gang.Run(5);
            Drop(gang, guest, 17);
            Assert.Equal(id, guest.You.Id);
            Assert.Contains(guest.Back.Count == 0 ? gang.Host.Back.Single() : "", gang.Host.Left);
            Assert.Null(gang.Host.Arena.Find(id).Bot);
            gang.Run(3);
            if (gang.Host.Arena.Now == Arena.Stage.Over) return;
            Assert.True(guest.Arena.IsOn);
            Assert.InRange(guest.Arena.Left - gang.Host.Arena.Left, -0.5f, 0.5f);
            // Everyone sees them where they are, and they see everyone.
            double off = 0;
            int looked = 0;
            gang.Until(() =>
            {
                foreach (var viewer in gang.Mates)
                    foreach (var other in gang.Mates.Where(m => m != viewer))
                    {
                        var seen = viewer.Arena.Find(other.You.Id);
                        if (!seen.IsAlive || !other.You.IsAlive || seen.Life != other.You.Life) continue;
                        off += Vector3.Distance(seen.Position, other.You.Position);
                        looked++;
                    }
                return false;
            }, 10);
            Assert.True(looked > 500 && off / looked < 2.5, $"{off / looked} m apart on average, {looked} times");
            Assert.True(gang.Until(() => gang.Mates.All(m => m.Arena.Now == Arena.Stage.Over), 60 * 9), gang.Host.Scores());
            Assert.Single(gang.Mates.Select(m => m.Scores()).Distinct());
            Assert.Single(gang.Mates.Select(m => m.Points()).Distinct());
        }

        [Fact]
        public void A_party_goes_on_the_same_after_missing_rounds()
        {
            var gang = new Gang(3, new ArenaSetup { Mode = ArenaSetup.Party, Fill = 4, Rounds = 4, Skill = 2 }).Playing();
            var guest = gang.Mates[1];
            guest.Wire.Unplugged = true;
            Assert.True(gang.Until(() => gang.Host.Match.Round == 2 && gang.Host.Arena.IsOn, 60 * 20));
            // It had stopped trying by then, so they type the code again.
            Assert.Equal(LobbyStatus.Failed, guest.Room.Status);
            guest.Wire.Unplugged = false;
            guest.Room.Join(gang.Host.Room.Code, "Mate");
            Assert.True(gang.Until(() => gang.Mates.All(m => m.Room.Status == LobbyStatus.Racing && m.Match.Players.All(p => !p.HasLeft)), 10), guest.Room.Problem);
            for (int round = 2; round < 4; round++)
            {
                Assert.True(gang.Until(() => gang.Mates.All(m => m.Match.Round == round && m.Arena.IsOn), 60));
                Assert.Single(gang.Mates.Select(m => m.Arena.Rules.Id + " " + m.Arena.Map.Id).Distinct());
                Assert.True(gang.Until(() => gang.Mates.All(m => m.Arena.Now == Arena.Stage.Over), 60 * 9));
                gang.Run(1);
                Assert.Single(gang.Mates.Select(m => m.Points()).Distinct());
            }
            Assert.All(gang.Mates, m => Assert.Equal(OnlineArena.Phase.Over, m.Match.Now));
        }

        [Theory, InlineData(5), InlineData(70)]
        public void A_showdown_has_the_same_votes_and_cards_after_coming_back(double into)
        {
            var setup = new ArenaSetup { Mode = ArenaModes.ShowdownId, Map = "toy_box", Fill = 5, Rounds = 4, Skill = 2, Showdown = ShowdownKind.OneMinute };
            var gang = new Gang(3, setup).Playing();
            var guest = gang.Mates[2];
            gang.Run(into);
            Drop(gang, guest, 40);
            for (int round = gang.Host.Match.Round + 1; round < 4; round++)
            {
                Assert.True(gang.Until(() => gang.Mates.All(m => m.Match.Round == round && m.Match.Now == OnlineArena.Phase.Playing), 60 * 5));
                gang.Run(0.5);
                Assert.Single(gang.Mates.Select(m => m.Match.Game.Vote.Gun).Distinct());
                Assert.Single(gang.Mates.Select(Hands).Distinct());
                Assert.Single(gang.Mates.Select(m => m.Points()).Distinct());
            }
            Assert.True(gang.Until(() => gang.Mates.All(m => m.Match.Now == OnlineArena.Phase.Over), 60 * 5));
            Assert.Single(gang.Mates.Select(m => m.Points()).Distinct());
        }
    }
}
