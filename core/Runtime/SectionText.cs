using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace FootRace.Core
{
    /// <summary>
    /// Reads the map file made by the editor (Resources/sections.txt). In Unity:
    /// SectionText.Parse(Resources.Load&lt;TextAsset&gt;("sections").text)
    /// </summary>
    public static class SectionText
    {
        public static List<SectionDef> Parse(string text)
        {
            var sections = new List<SectionDef>();
            SectionDef current = null;
            var lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var w = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                try
                {
                    if (w[0] == "section")
                    {
                        current = new SectionDef { Id = w[1], Difficulty = int.Parse(w[2], CultureInfo.InvariantCulture), Name = string.Join(" ", w.Skip(3)) };
                        current.Rating = current.Difficulty;
                        if (sections.Any(s => s.Id == current.Id)) throw new FormatException($"duplicate section '{current.Id}'");
                        sections.Add(current);
                        continue;
                    }
                    if (current == null) throw new FormatException("expected a section first");
                    switch (w[0])
                    {
                        case "piece":
                            if (w[1] == "wall") throw new FormatException("walls start with the word wall, not piece");
                            current.Pieces.Add(new Piece
                            {
                                Kind = (PlatformKind)Enum.Parse(typeof(PlatformKind), w[1], true),
                                Top = Vec(w, 2), Width = Num(w[5]), Length = Num(w[6]),
                                HasItem = w.Length > 7 && w[7] == "item"
                            });
                            break;
                        case "wall":
                            current.Pieces.Add(new Piece { Kind = PlatformKind.Wall, Top = Vec(w, 1), Width = Num(w[4]), Length = Num(w[5]), Height = Num(w[6]) });
                            break;
                        case "decor":
                            current.Decor.Add(new Decor { Model = w[1], Position = Vec(w, 2), Turn = Num(w[5]), Scale = Num(w[6]) });
                            break;
                        case "rating":
                            current.Rating = Num(w[1]);
                            break;
                        case "theme":
                            if (w[1] != "cave") throw new FormatException($"unknown theme '{w[1]}'");
                            current.Cave = true;
                            break;
                        case "exit":
                            current.Exit = Vec(w, 1);
                            break;
                        default:
                            throw new FormatException($"unknown word '{w[0]}'");
                    }
                }
                catch (Exception e) when (e is FormatException || e is ArgumentException || e is IndexOutOfRangeException || e is OverflowException)
                {
                    throw new FormatException($"Line {i + 1}: {e.Message}", e);
                }
            }
            return sections;
        }

        private static float Num(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        private static Vector3 Vec(string[] w, int at) => new Vector3(Num(w[at]), Num(w[at + 1]), Num(w[at + 2]));
    }
}
