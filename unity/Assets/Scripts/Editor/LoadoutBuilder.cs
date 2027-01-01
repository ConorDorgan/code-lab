using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

namespace FootRace.Editor
{
    /// <summary>Lays out the loadouts, on the screen where the player dresses their runner. Menus.Loadouts.cs makes it work.</summary>
    public static partial class HudBuilder
    {
        private static void Loadouts(Menus menus, RectTransform screen)
        {
            var board = Board("Loadouts", screen);
            board.anchorMin = Vector2.zero;
            board.anchorMax = TopLeft;
            board.pivot = Left;
            board.offsetMin = new Vector2(48, 152);
            board.offsetMax = new Vector2(48 + 1130, -164);
            board.Comes(new Vector2(-1200, 0), 0.03f);
            board.Find("Edge").GetComponent<Image>().raycastTarget = true;
            menus.LoadoutBoard = board.gameObject;
            menus.LoadoutCards = new LoadoutCard[Loadout.Kept];
            for (int i = 0; i < Loadout.Kept; i++) menus.LoadoutCards[i] = LoadoutCard(board, i);
            menus.GunGrid = List(Inset(Tray("Tray", board), 24, 26, 24, 188), 7, new Vector2(138, 164), 8);

            var about = Board("Gun", screen);
            Pin(about, BottomRight, new Vector2(-48, 152), new Vector2(646, 486));
            about.Comes(new Vector2(760, 0), 0.06f);
            about.Find("Edge").GetComponent<Image>().raycastTarget = true;
            menus.GunBoard = about.gameObject;
            menus.GunTitle = TextAt("Name", about, "", 44, Yellow, TopLeft, new Vector2(40, -14), new Vector2(566, 56), _heavy, TextAlignmentOptions.Left).Fit(26);
            menus.GunWords = TextAt("Words", about, "", 23, Cyan, TopLeft, new Vector2(40, -66), new Vector2(566, 32), _body, TextAlignmentOptions.Left).Fit(16);
            menus.GunBlurb = TextAt("Blurb", about, "", 23, Cream, TopLeft, new Vector2(40, -98), new Vector2(566, 58), _body, TextAlignmentOptions.Left).Fit(17);
            menus.GunBlurb.textWrappingMode = TextWrappingModes.Normal;

            int line = 0;
            StatBar Stat(string words)
            {
                var row = Pin(Child(words, about), TopLeft, new Vector2(40, -162 - 36 * line++), new Vector2(566, 32));
                TextAt("Name", row, words, 24, Cream, Left, Vector2.zero, new Vector2(150, 32), _body, TextAlignmentOptions.Left).Fit(16);
                var track = Pin(Slab("Track", row, Ink, 9), Left, new Vector2(158, 0), new Vector2(262, 22));
                var run = Fill("Run", track, 4);
                var stat = row.gameObject.AddComponent<StatBar>();
                stat.Fill = Slab("Fill", run, Yellow, 6);
                stat.Mark = Child("Mark", run);
                stat.Mark.sizeDelta = new Vector2(5, 12);
                var mark = stat.Mark.gameObject.AddComponent<Image>();
                mark.color = Cream;
                mark.raycastTarget = false;
                stat.Value = TextAt("Value", row, "", 23, Cream, Right, Vector2.zero, new Vector2(132, 32), _body, TextAlignmentOptions.Right).Fit(15);
                (stat.Same, stat.Better, stat.Worse) = (Cream, Green, Colour("#ff7b6b"));
                return stat;
            }
            menus.StatDamage = Stat("Damage");
            menus.StatRate = Stat("Fire rate");
            menus.StatRange = Stat("Range");
            menus.StatHip = Stat("From the hip");
            menus.StatControl = Stat("Control");
            menus.StatSpeed = Stat("Running");

            TMP_Text Fact(string words, int at)
            {
                var box = Pin(Slab(words, about, Ink, 14), BottomLeft, new Vector2(36 + at * 194, 24), new Vector2(186, 76));
                TextAt("Name", box, words, 20, Muted, Top, new Vector2(0, -6), new Vector2(170, 26), _body).Fit(14);
                return TextAt("Value", box, "", 32, Cream, Bottom, new Vector2(0, 4), new Vector2(170, 42), _heavy).Fit(20);
            }
            menus.GunRounds = Fact("Magazine", 0);
            menus.GunReload = Fact("Reload", 1);
            menus.GunTime = Fact("Knockout in", 2);
        }

        private static LoadoutCard LoadoutCard(Transform board, int at)
        {
            var body = Slab("Loadout " + (at + 1), board, Ink, 18);
            Pin(body, TopLeft, new Vector2(24 + at * 365, -24), new Vector2(352, 150));
            body.GetComponent<Image>().raycastTarget = true;
            var card = body.gameObject.AddComponent<LoadoutCard>();
            (card.On, card.Off, card.InkOn, card.InkOff) = (Yellow, Deep, Ink, Cream);
            var face = Inset(Slab("Face", body, Deep, 14), 4, 10, 4, 4);
            card.Face = face.GetComponent<Image>();
            card.Main = Raw("Main", face, "Rays", Color.white);
            Pin(card.Main.rectTransform, TopLeft, new Vector2(44, -2), new Vector2(150, 94));
            card.Side = Raw("Side", face, "Rays", Color.white);
            Pin(card.Side.rectTransform, TopRight, new Vector2(-16, -8), new Vector2(122, 76));
            card.MainName = TextAt("Main Name", face, "", 23, Cream, BottomLeft, new Vector2(14, 6), new Vector2(164, 34), _body, TextAlignmentOptions.Left).Fit(14);
            card.SideName = TextAt("Side Name", face, "", 21, Cream, BottomRight, new Vector2(-12, 6), new Vector2(154, 34), _body, TextAlignmentOptions.Right).Fit(13);
            var number = Pin(Slab("Number", body, Ink, 13), TopLeft, new Vector2(10, -10), Vector2.one * 42);
            Text("Words", number, (at + 1).ToString(), 27, Cream, _heavy);
            card.Worn = Tick(body);
            card.Button = Pressed(body, face, 1.03f, 24);
            return card;
        }

        private static GunTile GunTile(Transform store)
        {
            var body = Slab("Gun Tile", store, Ink, 18);
            Pin(body, Middle, Vector2.zero, new Vector2(138, 164));
            body.GetComponent<Image>().raycastTarget = true;
            var tile = body.gameObject.AddComponent<GunTile>();
            (tile.On, tile.Off) = (Yellow, Plate);
            var face = Inset(Slab("Face", body, Plate, 14), 4, 10, 4, 4);
            tile.Face = face.GetComponent<Image>();
            var glow = Inset(Slab("Back", face, Colour("#4a55ad"), 11), 6, 42, 6, 6);
            tile.Picture = Raw("Picture", glow, "Rays", Color.white);
            Pin(tile.Picture.rectTransform, Middle, Vector2.zero, new Vector2(118, 74));
            var side = Pin(Slab("Side", glow, Cyan, 8), BottomLeft, new Vector2(5, 5), new Vector2(50, 23));
            Text("Words", side, "SIDE", 16, Ink, _heavy);
            tile.Side = side.gameObject;
            var strip = Slab("Strip", face, Ink, 9);
            strip.anchorMax = BottomRight;
            strip.pivot = Bottom;
            strip.offsetMin = new Vector2(6, 6);
            strip.offsetMax = new Vector2(-6, 38);
            tile.Label = Text("Name", strip, "", 21, Cream, _body).Fit(13);
            Inset(tile.Label.rectTransform, 5, 0, 5, 0);
            tile.Worn = Tick(body);
            tile.Button = Pressed(body, face, 1.04f, 24);
            tile.gameObject.SetActive(false);
            return tile;
        }
    }
}
