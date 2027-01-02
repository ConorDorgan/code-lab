using System;
using System.Collections.Generic;
using System.Linq;

namespace FootRace
{
    public enum StylePart { Outfit, Main, Second, Face, Skin, Eyes, Hair, HairColour, Hat, Extra, Melee, Bottoms }

    /// <summary>One thing to pick: a piece of the runner's model, or a colour.</summary>
    public sealed class StyleOption
    {
        public readonly string Name;
        /// <summary>The piece in runner.fbx, as art/scripts/clothes.py names it, or what's in their hand, which Club has, or null for none or a colour.</summary>
        public readonly string Piece;
        /// <summary>A colour like #ff0000, or null for a piece.</summary>
        public readonly string Colour;

        internal StyleOption(string name, string piece, string colour) => (Name, Piece, Colour) = (name, piece, colour);
    }

    /// <summary>
    /// How someone's runner looks: which one of each part they've picked. It's only for show, so it's never part of the rules.
    /// It fits in one number, which is what's saved and sent. 0 is the usual runner.
    /// </summary>
    public readonly struct Style : IEquatable<Style>
    {
        private const int Bits = 5, Parts = 12; // so at most 32 of anything

        private static readonly IReadOnlyList<StyleOption>[] Options =
        {
            Pieces("Outfit", "Racer", "Hoodie", "Dungarees", "Dress", "Suit", "Builder", "Karate", "Pirate", "Astronaut", "Hero", "Knight", "Dino", "Baller", "Tank", "Tracksuit", "Varsity", "Puffer", "Hawaiian"),
            Colours("Red #ff5a4f", "Orange #ff8a1f", "Yellow #ffcf2e", "Lime #9be34a", "Green #2fae5b", "Teal #1fa79a", "Sky #3cb4f0", "Blue #2f5fd8", "Purple #8a4fe0", "Pink #f0628c", "Rose #ffa9c8", "Brown #8a5a36", "Black #262a44", "White #f4f1ea", "Grey #8d95a6", "Maroon #8a2440", "Gold #d9a520", "Mint #8fe3c0", "Lilac #c3a6f5"),
            Colours("Blue #2f5da8", "Navy #262f63", "Sky #3cb4f0", "Teal #1fa79a", "Green #2fae5b", "Lime #9be34a", "Yellow #ffcf2e", "Orange #ff8a1f", "Red #e2352f", "Pink #f0628c", "Purple #7b4fd8", "Brown #7a4a2b", "Black #262a44", "White #f4f1ea", "Grey #8d95a6", "Maroon #8a2440", "Gold #d9a520", "Mint #8fe3c0", "Lilac #c3a6f5"),
            Pieces("Face", "Happy", "Smile", "Wink", "Cool", "Grumpy", "Shocked", "Sleepy", "Lashes", "Smirk", "Tongue", "Starry", "Gritted"),
            Colours("Peach #f2b48c", "Porcelain #fad7bd", "Light #f6c9a6", "Honey #d99a6c", "Tan #b97a4e", "Brown #8d5a3b", "Deep #6b4229", "Ebony #4a2e20", "Goblin #6fbf5a", "Alien #6fc7e8", "Bubblegum #f59ac4", "Robot #aab6c6", "Almond #e6b088", "Umber #57351f", "Ghost #e4e9f7", "Demon #d2463c"),
            Colours("Dark #1e1b26", "Brown #6b3f1f", "Hazel #8c7a2e", "Green #2f8f4e", "Blue #2f74d0", "Violet #7b4fd8", "Red #d23b34", "Gold #d99a14", "Grey #7f8b9c", "Pink #f0628c", "Ice #7fd0ea", "Amber #b5651d"),
            Pieces("Hair", "Spiky", "Short", "Quiff", "Curly", "Afro", "Mohawk", "Ponytail", "Long", "Bob", "Braids", "Buns", "-Bald", "Cornrows", "Waves", "Locs", "HighTop:High top", "ManBun:Man bun", "Mullet", "Pigtails", "Twists"),
            Colours("Brown #5b3a29", "Black #24202c", "Chestnut #8a4b2a", "Ginger #d8662c", "Blonde #e8b04a", "Platinum #f3e6c4", "Grey #a9afba", "Red #d2342f", "Pink #ff7fb4", "Purple #8f55e6", "Blue #3fa7f5", "Mint #54d6a5", "Lime #8fe04c", "Navy #2b3a80", "White #f4f1ea", "Orange #ff8a1f", "Teal #1fa79a"),
            Pieces("Hat", "-None", "Cap", "Beanie", "Cowboy", "Topper", "Wizard", "Crown", "Viking", "Propeller", "Chicken", "Melon", "Cone", "Durag", "Backwards", "Bucket", "Headband", "Headphones", "Halo", "Party"),
            Pieces("Extra", "-None", "Glasses", "Shades", "Moustache", "Beard", "Eyepatch", "Nose", "Freckles", "Goatee", "Bandana", "Paint", "Plaster", "Earrings", "Chain"),
            Pieces("Melee", "Chicken", "Sword", "Bat", "Roller", "Pan", "Plunger", "Baguette", "Guitar", "Hammer", "Lollipop", "Hockey", "Racket", "Umbrella"), // as in Club
            Pieces("Legs", "-Matching", "Basketball", "Shorts", "Joggers", "Trousers", "Slacks", "Jeans", "Cargo", "Track", "Swim"),
        };

        /// <summary>What each outfit comes with below the waist. The ones that aren't here are all one piece, so nothing else goes with them. clothes.py has the same.</summary>
        private static readonly Dictionary<string, string> Own = new Dictionary<string, string>
        {
            ["Racer"] = "Shorts", ["Hoodie"] = "Joggers", ["Suit"] = "Slacks", ["Builder"] = "Trousers", ["Pirate"] = "Trousers", ["Baller"] = "Basketball", ["Tank"] = "Basketball",
            ["Tracksuit"] = "Track", ["Varsity"] = "Jeans", ["Puffer"] = "Joggers", ["Hawaiian"] = "Swim",
        };

        private const int Natural = 8, NaturalHair = 7; // the first few skins and hair colours are ones people have

        private readonly ulong _picked;

        private Style(ulong picked) => _picked = picked;

        private static IReadOnlyList<StyleOption> Pieces(string kind, params string[] names) =>
            names.Select(n => n.Split(':')).Select(n => n[0][0] == '-' ? new StyleOption(n[0].Substring(1), null, null) : new StyleOption(n[n.Length - 1], kind + "_" + n[0], null)).ToArray();

        private static IReadOnlyList<StyleOption> Colours(params string[] names) =>
            names.Select(n => n.Split(' ')).Select(n => new StyleOption(n[0], null, n[1])).ToArray();

        public static IReadOnlyList<StyleOption> All(StylePart part) => Options[(int)part];

        public int this[StylePart part] => (int)(_picked >> (int)part * Bits) & (1 << Bits) - 1;
        public StyleOption Get(StylePart part) => All(part)[this[part]];

        public Style With(StylePart part, int which)
        {
            if (which < 0 || which >= All(part).Count) throw new ArgumentOutOfRangeException(nameof(which));
            int at = (int)part * Bits;
            return new Style(_picked & ~((1ul << Bits) - 1 << at) | (ulong)which << at);
        }

        /// <summary>Nothing they wear has been picked, so with friends they wear their colour in the room.</summary>
        public bool IsUsual => With(StylePart.Melee, 0)._picked == 0;

        public ulong Number => _picked;

        /// <summary>False if any of it is something there isn't.</summary>
        public static bool TryRead(ulong number, out Style style)
        {
            style = default;
            if (number >> Parts * Bits != 0) return false;
            var read = new Style(number);
            for (int i = 0; i < Parts; i++) if (read[(StylePart)i] >= Options[i].Count) return false;
            style = read;
            return true;
        }

        /// <summary>A dress or a spacesuit: what's on their legs is part of it.</summary>
        public bool IsOnePiece => !Own.ContainsKey(Get(StylePart.Outfit).Name);

        /// <summary>What's on their legs: what they picked, or what the outfit comes with. Null if it's all one piece.</summary>
        public string LegsPiece => !Own.TryGetValue(Get(StylePart.Outfit).Name, out string own) ? null : Get(StylePart.Bottoms).Piece ?? "Legs_" + own;

        private static bool IsOpen(string hat) => hat == "Hat_Crown" || hat == "Hat_Headband" || hat == "Hat_Headphones" || hat == "Hat_Halo" || hat == "Hat_Party";

        /// <summary>The hair that shows: most hats cover the top of it.</summary>
        public string HairPiece
        {
            get
            {
                string hair = Get(StylePart.Hair).Piece, hat = Get(StylePart.Hat).Piece;
                if (hair == null || hat == null || IsOpen(hat)) return hair;
                switch (hair)
                {
                    case "Hair_Mohawk": return null;
                    case "Hair_Long": case "Hair_Bob": case "Hair_Braids": case "Hair_Ponytail": case "Hair_Locs": case "Hair_Mullet": case "Hair_Pigtails": return hat == "Hat_Durag" ? "Hair_UnderTied" : "Hair_UnderLong";
                    default: return "Hair_Under";
                }
            }
        }

        /// <summary>A whole look at random, but one somebody might pick: not everybody wears a hat, and few people are green.</summary>
        public static Style Random(Func<int, int> roll)
        {
            var style = default(Style);
            for (int i = 0; i < (int)StylePart.Melee; i++)
            {
                var part = (StylePart)i;
                int count = All(part).Count;
                if (part == StylePart.Skin && roll(12) > 0) count = Natural;
                if (part == StylePart.HairColour && roll(3) > 0) count = NaturalHair;
                if (part == StylePart.Hat && roll(2) > 0 || part == StylePart.Extra && roll(3) > 0) count = 1;
                style = style.With(part, roll(count));
            }
            if (!style.IsOnePiece && roll(2) > 0) style = style.With(StylePart.Bottoms, roll(All(StylePart.Bottoms).Count));
            if (style.Get(StylePart.Main).Name == "Brown" && style[StylePart.Skin] >= 4 && style[StylePart.Skin] < Natural) style = style.With(StylePart.Main, roll(5)); // or it looks like no shirt at all
            if (style.Get(StylePart.Second).Name == style.Get(StylePart.Main).Name)
                style = style.With(StylePart.Second, (style[StylePart.Second] + 5) % All(StylePart.Second).Count); // or the two run together
            return style.With(StylePart.Melee, roll(All(StylePart.Melee).Count));
        }

        /// <summary>What a bot wears. The same bot always looks the same, on every computer.</summary>
        public static Style Of(string name)
        {
            uint at = 2166136261;
            foreach (char c in name) at = (at ^ c) * 16777619;
            return Random(most =>
            {
                at ^= at << 13; at ^= at >> 17; at ^= at << 5;
                return (int)((at >> 8) % (uint)most);
            });
        }

        public bool Equals(Style other) => _picked == other._picked;
        public override bool Equals(object other) => other is Style style && Equals(style);
        public override int GetHashCode() => _picked.GetHashCode();
        public static bool operator ==(Style a, Style b) => a.Equals(b);
        public static bool operator !=(Style a, Style b) => !a.Equals(b);
    }
}
