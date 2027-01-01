using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FootRace
{
    // Around the rounds of a Power-Up Showdown: the vote on the gun before one, and the cards after it. The cards are on the same screen as the courses' upgrades.
    public sealed partial class Menus
    {
        [Header("Voting on a gun")]
        public GameObject VoteScreen;
        public TMP_Text VoteRound, VoteNote;
        public VoteCard[] VoteCards = new VoteCard[0];
        public Texture2D[] GunPictures = new Texture2D[0]; // by the gun's id

        private ArenaGame _fight; // whose cards to pick, when it isn't a match on the courses
        private OnlineArena _fighters;

        private GameObject FirstInVote => VoteCards[1].Button.interactable ? VoteCards[1].Button.gameObject : null;
        private Texture2D GunPicture(GunDef gun) => Array.Find(GunPictures, p => p.name == gun.Id);

        private void FillVote()
        {
            for (int i = 0; i < VoteCards.Length; i++)
            {
                int choice = i;
                VoteCards[i].Button.onClick.AddListener(() => VoteFor(choice));
            }
        }

        /// <summary>friends is null when playing alone.</summary>
        public void ShowVote(ArenaGame game, OnlineArena friends)
        {
            _fight = game;
            _fighters = friends;
            VoteRound.text = $"{RoundOf(game.Arena, game, false)}  •  {game.Arena.Map.Name}  •  {game.Arena.Rules.Goal}";
            VoteNote.text = "";
            for (int i = 0; i < VoteCards.Length; i++)
            {
                var gun = i < game.Vote.Guns.Count ? game.Vote.Guns[i] : null;
                VoteCards[i].Show(gun, gun == null ? null : GunPicture(gun));
            }
            StartWith(VoteScreen);
            CountVotes();
            MenuButton.Heard("menu_slam");
        }

        private void VoteFor(int choice)
        {
            if (Top != VoteScreen || !_fight.Vote.IsOpen || _fight.Vote.HasVoted(_fight.Arena.You.Index)) return;
            _do.Vote(choice);
        }

        /// <summary>Someone has voted, and it might have been the last.</summary>
        public void Voted()
        {
            if (Top != VoteScreen || VoteCards.Any(c => c.Stamp.activeSelf)) return;
            CountVotes();
            var vote = _fight.Vote;
            if (vote.IsOpen) return;
            if (vote.Won == Ballot.Random) VoteCards[vote.Won].Show(vote.Gun, GunPicture(vote.Gun)); // so this is what it was
            CountVotes();
            for (int i = 0; i < VoteCards.Length; i++) VoteCards[i].Settle(i == vote.Won);
            VoteNote.text = $"{vote.Gun.Name} it is!";
            MenuButton.Heard("upgrade_pick");
        }

        private void CountVotes()
        {
            for (int i = 0; i < VoteCards.Length; i++) VoteCards[i].Count(_fight.Vote, i, _fight.People, _fight.Arena.You.Index);
        }

        private void UpdateVote()
        {
            if (_fight.Vote.IsOpen)
            {
                string words = _fighters == null ? "" : _fight.Vote.HasVoted(_fight.Arena.You.Index) ? $"Waiting for the others  •  {Mathf.CeilToInt((float)_fighters.VoteLeft)}" : $"{Mathf.CeilToInt((float)_fighters.VoteLeft)} seconds to vote";
                if (VoteNote.text != words) VoteNote.text = words;
            }
            int key = NumberPressed();
            if (key >= 0 && key < VoteCards.Length) VoteFor(key);
        }

        /// <summary>From 0, or -1 for none.</summary>
        private int NumberPressed()
        {
            var keys = Keyboard.current;
            if (keys == null || Time.unscaledTime - _openedAt < Settle) return -1;
            for (int i = 0; i < 4; i++) if (keys[Key.Digit1 + i].wasPressedThisFrame || keys[Key.Numpad1 + i].wasPressedThisFrame) return i;
            return -1;
        }

        /// <summary>After a round, once everyone has been dealt their cards.</summary>
        private void MeetFight(ArenaGame game, OnlineArena friends)
        {
            Meet(game.Kit, null);
            _fight = game;
            _fighters = friends;
        }

        /// <summary>What everyone is waiting for between rounds online, every frame.</summary>
        private string FightWaits()
        {
            int left = Mathf.CeilToInt((float)_fighters.NextIn);
            if (!_fight.IsShowdown || !_fight.Picking) return $"Next round in {left}";
            return _kit.CanChoose ? $"{left} seconds to pick" : "Waiting for the others to pick";
        }
    }
}
