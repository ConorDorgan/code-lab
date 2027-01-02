using System.Collections.Generic;

namespace FootRace
{
    /// <summary>
    /// What someone hits people with, as they picked it in the wardrobe. It's only for show: every one of them is GunCatalog.Smacker in the rules,
    /// and lands, reaches and hurts the same.
    /// </summary>
    public sealed class Club
    {
        public readonly string Name;
        /// <summary>What it sounds like when it hits someone.</summary>
        public readonly string Hit;
        /// <summary>How far round it's held up to show its best side, in degrees.</summary>
        public readonly float Shown;
        /// <summary>For drawing it.</summary>
        public readonly GunDef Gun;

        private Club(string name, string model, string hit, float shown = 0)
        {
            (Name, Hit, Shown) = (name, hit, shown);
            Gun = GunCatalog.Smacker.Drawn(model);
        }

        /// <summary>In the order Style has them.</summary>
        public static readonly IReadOnlyList<Club> All = new[]
        {
            new Club(GunCatalog.Smacker.Name, GunCatalog.Smacker.Model, "smack_squeak"),
            Made("Sword", "sword", 70), Made("Baseball Bat", "bat"), Made("Paint Roller", "roller"), Made("Frying Pan", "pan"), Made("Plunger", "plunger"),
            Made("Baguette", "baguette"), Made("Guitar", "guitar"), Made("Squeaky Hammer", "hammer", 60), Made("Lollipop", "lollipop"),
            Made("Hockey Stick", "hockey"), Made("Tennis Racket", "racket", 20), Made("Umbrella", "umbrella"),
        };

        private static Club Made(string name, string id, float shown = 0) => new Club(name, "club_" + id, "smack_" + id, shown);

        public static Club Of(Style style) => All[style[StylePart.Melee]];
    }
}
