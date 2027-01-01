using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using RawImage = UnityEngine.UI.RawImage;

namespace FootRace.Editor
{
    /// <summary>Lays out the vote on a round's gun. Menus.Showdown.cs makes it work.</summary>
    public static partial class HudBuilder
    {
        private static void Vote(Menus menus, Transform root)
        {
            var screen = Fill("Vote", root);
            menus.VoteScreen = screen.gameObject;
            TextAt("Title", screen, "Vote for a gun", 92, Yellow, Top, new Vector2(0, -44), new Vector2(1500, 120), _sign, TextAlignmentOptions.Center, true).Comes(Vector2.zero, 0, 1.8f, -5);
            menus.VoteRound = TextAt("Round", screen, "", 32, Cream, Top, new Vector2(0, -166), new Vector2(1500, 48), _heavy, TextAlignmentOptions.Center, true).Fit(20);
            menus.VoteCards = new VoteCard[Ballot.Choices];
            for (int i = 0; i < Ballot.Choices; i++) menus.VoteCards[i] = VoteCard(screen, i);
            menus.VoteNote = TextAt("Note", screen, "", 46, Yellow, Bottom, new Vector2(0, 66), new Vector2(1500, 64), _heavy, TextAlignmentOptions.Center, true).Fit(24);
        }

        private static VoteCard VoteCard(Transform screen, int index)
        {
            const float wide = 420, tall = 520;
            bool random = index == Ballot.Random;
            var colour = random ? Orange : Cyan;
            var holder = Child($"Choice {index + 1}", screen);
            Pin(holder, Middle, new Vector2((index - (Ballot.Choices - 1) / 2f) * (wide + 36), -8), new Vector2(wide, tall));
            holder.Comes(new Vector2(0, -900), 0.05f + index * 0.06f, 1, (1.5f - index) * 5);
            var root = Slab("Edge", holder, Ink, 30);
            root.GetComponent<Image>().raycastTarget = true;
            var card = holder.gameObject.AddComponent<VoteCard>();
            card.Shade = holder.gameObject.AddComponent<CanvasGroup>();
            Inset(Slab("Side", root, Darker(colour, 0.58f), 25), 6, 6, 6, 6);
            var face = Inset(Slab("Face", root, Plate, 25), 6, 18, 6, 6);
            Inset((RectTransform)Tiled("Grip", face, "Weave", 46, 0.045f).transform, 8, 8, 8, 8);
            var window = Slab("Window", face, colour, 20);
            Pin(window, Top, new Vector2(0, -16), new Vector2(wide - 44, 236));
            Inset(Slab("Paper", window, Cream, 14), 8, 8, 8, 8);
            var rays = Raw("Rays", window, "Rays", colour.With(0.55f));
            Pin(rays.rectTransform, Middle, Vector2.zero, Vector2.one * 216);
            var picture = Child("Picture", window).gameObject.AddComponent<RawImage>();
            Pin(picture.rectTransform, Middle, Vector2.zero, new Vector2(345.6f, 216));
            picture.raycastTarget = false;
            card.Picture = picture;
            card.Dice = Icon("dice", window, Ink, Middle, Vector2.zero, 150).gameObject;

            card.Name = TextAt("Name", face, "", 38, Yellow, Top, new Vector2(0, -262), new Vector2(wide - 50, 54), _heavy).Fit(24);
            card.Sort = TextAt("Sort", face, "", 22, Cyan, Top, new Vector2(0, -314), new Vector2(wide - 50, 30), _heavy).Fit(16);
            card.Words = TextAt("Words", face, "", 25, Cream, Top, new Vector2(0, -350), new Vector2(wide - 56, 80), _body, TextAlignmentOptions.Top).Fit(19);
            card.Words.textWrappingMode = TextWrappingModes.Normal;
            Pin(KeyCap(face, (index + 1).ToString(), 48), BottomLeft, new Vector2(18, 16), Vector2.one * 48);

            var line = Pin(Child("Votes", face), BottomRight, new Vector2(-18, 20), new Vector2(wide - 110, 40));
            var row = line.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.spacing = 5;
            row.childAlignment = TextAnchor.MiddleRight;
            row.childControlWidth = row.childControlHeight = row.childForceExpandWidth = row.childForceExpandHeight = false;
            card.Votes = new Image[Arena.Most];
            for (int i = 0; i < card.Votes.Length; i++)
            {
                var pip = Slab("Vote", line, Ink, 11);
                pip.anchorMin = pip.anchorMax = Middle;
                pip.sizeDelta = new Vector2(32, 38);
                card.Votes[i] = Inset(Slab("Colour", pip, Cream, 8), 4, 4, 4, 4).GetComponent<Image>();
                pip.gameObject.SetActive(false);
            }

            var yours = Tag("Yours", holder, "Your vote", 27, Green, Ink, out _);
            Pin(yours, Top, new Vector2(0, 26), new Vector2(210, 52));
            yours.Comes(Vector2.zero, 0, 2);
            yours.gameObject.SetActive(false);
            card.Yours = yours.gameObject;
            var stamp = Tag("Stamp", face, "Winner!", 52, Green, Ink, out _);
            Pin(stamp, Top, new Vector2(0, -92), new Vector2(330, 92));
            stamp.localRotation = Quaternion.Euler(0, 0, 9);
            stamp.Comes(Vector2.zero, 0, 2.6f, -24);
            stamp.gameObject.SetActive(false);
            card.Stamp = stamp.gameObject;

            card.Button = root.gameObject.AddComponent<Button>();
            card.Button.targetGraphic = face.GetComponent<Image>();
            card.Button.transition = UnityEngine.UI.Selectable.Transition.None;
            Feel(root, face, Frame(root, 40, 0), 1.05f);
            return card;
        }
    }
}
