using TMPro;
using UnityEngine;

namespace FootRace
{
    /// <summary>One of the guns to vote on, or the one that stands for any of the others.</summary>
    public sealed class VoteCard : MonoBehaviour
    {
        public UnityEngine.UI.Button Button;
        public UnityEngine.UI.RawImage Picture;
        public TMP_Text Name, Sort, Words;
        public GameObject Dice, Stamp, Yours;
        public CanvasGroup Shade;
        public UnityEngine.UI.Image[] Votes = new UnityEngine.UI.Image[0]; // one for everyone who could vote for it, in their colour

        private const float Lost = 0.35f;

        /// <summary>gun is null for the random one.</summary>
        public void Show(GunDef gun, Texture2D picture)
        {
            Name.text = gun != null ? gun.Name : "Random";
            Sort.text = gun != null ? gun.Sort : "Could be anything";
            Words.text = gun != null ? gun.Blurb : "Any of the other guns. Everyone still gets the same one.";
            Picture.texture = picture;
            Picture.gameObject.SetActive(picture);
            Dice.SetActive(gun == null);
            Stamp.SetActive(false);
            Yours.SetActive(false);
            Shade.alpha = 1;
            Button.interactable = true;
        }

        public void Count(Ballot vote, int choice, System.Collections.Generic.IReadOnlyList<Part> people, int you)
        {
            int shown = 0;
            for (int i = 0; i < people.Count && shown < Votes.Length; i++)
            {
                if (vote.VoteOf(i) != choice) continue;
                Votes[shown].color = RunnerColours.Get(people[i].Colour);
                Votes[shown++].transform.parent.gameObject.SetActive(true);
            }
            for (; shown < Votes.Length; shown++) Votes[shown].transform.parent.gameObject.SetActive(false);
            Yours.SetActive(vote.VoteOf(you) == choice);
            if (vote.HasVoted(you)) Button.interactable = false;
        }

        /// <summary>It's been decided: it was this one, or it wasn't and this fades.</summary>
        public void Settle(bool won)
        {
            Stamp.SetActive(won);
            Shade.alpha = won ? 1 : Lost;
            Button.interactable = false;
        }
    }
}
