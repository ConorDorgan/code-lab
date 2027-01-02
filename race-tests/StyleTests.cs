using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace FootRace.Tests
{
    public sealed class StyleTests
    {
        private static readonly StylePart[] Parts = (StylePart[])Enum.GetValues(typeof(StylePart));

        [Fact]
        public void EveryPickIsKeptApartFromTheOthers()
        {
            foreach (var part in Parts)
                for (int i = 0; i < Style.All(part).Count; i++)
                {
                    var full = default(Style);
                    foreach (var other in Parts) full = full.With(other, Style.All(other).Count - 1);
                    var style = full.With(part, i);
                    Assert.Equal(i, style[part]);
                    Assert.All(Parts.Where(p => p != part), p => Assert.Equal(Style.All(p).Count - 1, style[p]));
                    Assert.True(Style.TryRead(style.Number, out var back) && back == style);
                }
        }

        [Fact]
        public void WhatIsNotThereIsRefused()
        {
            Assert.True(Style.TryRead(0, out var usual) && usual.IsUsual);
            Assert.False(Style.TryRead(ulong.MaxValue, out _));
            Assert.False(Style.TryRead(31, out _));      // the 32nd outfit
            Assert.False(Style.TryRead(1ul << 60, out _)); // past the last part
            Assert.Throws<ArgumentOutOfRangeException>(() => usual.With(StylePart.Hat, 99));
        }

        [Fact]
        public void WhatTheyHitWithIsNotSomethingTheyWear()
        {
            var armed = default(Style).With(StylePart.Melee, 3);
            Assert.True(armed.IsUsual);
            Assert.NotEqual(default, armed);
            Assert.False(armed.With(StylePart.Main, 2).IsUsual);
        }

        [Fact]
        public void HatsCoverHair()
        {
            Style Wears(string hair, string hat) => default(Style).With(StylePart.Hair, At(StylePart.Hair, hair)).With(StylePart.Hat, At(StylePart.Hat, hat));
            Assert.Equal("Hair_Afro", Wears("Afro", "None").HairPiece);
            Assert.Equal("Hair_Afro", Wears("Afro", "Crown").HairPiece);
            Assert.Equal("Hair_Under", Wears("Afro", "Wizard").HairPiece);
            Assert.Equal("Hair_UnderLong", Wears("Long", "Cap").HairPiece);
            Assert.Equal("Hair_UnderTied", Wears("Long", "Durag").HairPiece);
            Assert.Equal("Hair_Under", Wears("Waves", "Durag").HairPiece);
            Assert.Null(Wears("Mohawk", "Cap").HairPiece);
            Assert.Null(Wears("Bald", "None").HairPiece);
        }

        [Fact]
        public void SomeHatsLeaveTheHairAlone()
        {
            var locs = default(Style).With(StylePart.Hair, At(StylePart.Hair, "Locs"));
            foreach (string hat in new[] { "Crown", "Headband", "Headphones", "Halo", "Party" }) Assert.Equal("Hair_Locs", locs.With(StylePart.Hat, At(StylePart.Hat, hat)).HairPiece);
            Assert.Equal("Hair_UnderLong", locs.With(StylePart.Hat, At(StylePart.Hat, "Backwards")).HairPiece);
        }

        [Fact]
        public void BottomsGoWithAnyTopThatIsNotAllOnePiece()
        {
            Style Wears(string outfit, string legs) => default(Style).With(StylePart.Outfit, At(StylePart.Outfit, outfit)).With(StylePart.Bottoms, At(StylePart.Bottoms, legs));
            Assert.Equal("Legs_Shorts", default(Style).LegsPiece); // the usual runner
            Assert.Equal("Legs_Basketball", Wears("Tank", "Matching").LegsPiece);
            Assert.Equal("Legs_Basketball", Wears("Hoodie", "Basketball").LegsPiece);
            Assert.Equal("Legs_Jeans", Wears("Baller", "Jeans").LegsPiece);
            Assert.Null(Wears("Astronaut", "Jeans").LegsPiece);
        }

        /// <summary>Whatever can be picked is in the model, and has a picture.</summary>
        [Fact]
        public void EverythingToWearIsMade()
        {
            string clothes = System.IO.File.ReadAllText(FromHere("art/scripts/clothes.py")) + System.IO.File.ReadAllText(FromHere("art/scripts/runner.py")); // six of the hairstyles are there
            foreach (var part in Parts.Where(p => p != StylePart.Melee))
                foreach (var piece in Style.All(part).Select(o => o.Piece).Where(p => p != null))
                {
                    Assert.True(System.IO.File.Exists(FromHere($"unity/Assets/icons/looks/{piece}.png")), "No picture of " + piece);
                    Assert.Contains($"\"{piece.Split('_')[1]}\": ", clothes);
                }
        }

        private static string FromHere(string path, [System.Runtime.CompilerServices.CallerFilePath] string here = "") => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here), "..", path);

        private static int At(StylePart part, string name) => Style.All(part).ToList().FindIndex(o => o.Name == name);

        [Fact]
        public void BotsLookLikeThemselvesAndNotEachOther()
        {
            var looks = Bot.Names.ToDictionary(n => n, Style.Of);
            Assert.All(looks, l => Assert.Equal(l.Value, Style.Of(l.Key)));
            Assert.Equal(looks.Count, looks.Values.Distinct().Count());
            Assert.True(looks.Values.Select(l => l[StylePart.Outfit]).Distinct().Count() >= 6);
        }

        [Fact]
        public void RandomLooksReachEverything()
        {
            var random = new Random(5);
            var seen = new HashSet<(StylePart, int)>();
            for (int i = 0; i < 5000; i++)
            {
                var style = Style.Random(random.Next);
                Assert.NotEqual(style.Get(StylePart.Main).Name, style.Get(StylePart.Second).Name);
                foreach (var part in Parts) seen.Add((part, style[part]));
            }
            Assert.Equal(Parts.Sum(p => Style.All(p).Count), seen.Count);
        }
    }
}
