using System.Collections.Generic;
using System.IO;
using System.Linq;
using FootRace.Core;

namespace FootRace.Tests
{
    public static class Maps
    {
        public static readonly List<SectionDef> Library = SectionText.Parse(File.ReadAllText("sections.txt"));
        /// <summary>Somewhere gentle that isn't in the game.</summary>
        public static readonly SectionDef Practice = SectionText.Parse(File.ReadAllText("practice.txt"))[0];
        public static SectionDef Find(string course) => course == Practice.Id ? Practice : Library.First(s => s.Id == course);
    }
}
