using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FootRace
{
    /// <summary>Puts a style on a runner: shows one of each kind of piece in the model, and colours it.</summary>
    public static class Dresser
    {
        private static readonly string[] Kinds = { "Outfit_", "Face_", "Hair_", "Hat_", "Extra_" };

        /// <summary>
        /// shirt goes over their main colour, for teams. forGood throws away the pieces that aren't worn, for a runner who won't change.
        /// Do this before anything looks for the model's renderers.
        /// </summary>
        public static void Dress(Transform model, Style style, Color? shirt = null, bool forGood = false)
        {
            Show(model, style, forGood);
            Color main = shirt ?? Colour(style, StylePart.Main), second = Colour(style, StylePart.Second), skin = Colour(style, StylePart.Skin), hair = Colour(style, StylePart.HairColour), eyes = Colour(style, StylePart.Eyes);
            string covered = style.Get(StylePart.Hair).Piece; // OwnHat may uncover it
            foreach (var part in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!part.gameObject.activeSelf && part.name != covered) continue;
                foreach (var m in part.materials)
                {
                    if (Is(m, "Shirt")) m.color = main;
                    else if (Is(m, "Shorts")) m.color = second;
                    else if (Is(m, "Skin")) m.color = skin;
                    else if (Is(m, "Hair")) m.color = hair;
                    else if (Is(m, "Eye")) m.color = eyes;
                }
            }
        }

        /// <summary>Only which pieces show, without colouring them.</summary>
        public static void Show(Transform model, Style style, bool forGood = false)
        {
            string hair = style.HairPiece;
            foreach (var part in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int kind = Array.FindIndex(Kinds, k => part.name.StartsWith(k, StringComparison.Ordinal));
                if (kind < 0) continue;
                string worn = kind == 0 ? style.Get(StylePart.Outfit).Piece : kind == 1 ? style.Get(StylePart.Face).Piece : kind == 2 ? hair : kind == 3 ? style.Get(StylePart.Hat).Piece : style.Get(StylePart.Extra).Piece;
                bool wears = part.name == worn;
                if (!wears && forGood) Object.DestroyImmediate(part.gameObject);
                else if (part.gameObject.activeSelf != wears) part.gameObject.SetActive(wears);
            }
        }

        public static Color Colour(Style style, StylePart part) => ModelLibrary.Colour(style.Get(part).Colour);

        /// <summary>What their hands look like: their skin, or their gloves if the outfit has them, as clothes.py makes it.</summary>
        public static Color Hands(Style style, Color shirt) => style.Get(StylePart.Outfit).Piece switch
        {
            "Outfit_Astronaut" => ModelLibrary.Colour("#fff4e0"),
            "Outfit_Hero" => Colour(style, StylePart.Second),
            "Outfit_Knight" => ModelLibrary.Colour("#c9d2dc"),
            "Outfit_Dino" => shirt,
            _ => Colour(style, StylePart.Skin)
        };

        /// <summary>Someone's shirt with friends: the colour they picked, or the one the room gave them if they've picked nothing.</summary>
        public static Color? Shirt(Style style, int colour) => style.IsUsual ? RunnerColours.Get(colour) : (Color?)null;

        private static bool Is(Material m, string name) => m.name == name || m.name.StartsWith(name + " ", StringComparison.Ordinal) || m.name.StartsWith(name + ".", StringComparison.Ordinal);
    }

    /// <summary>
    /// The player's own hat, as they see it. With their back to a wall the camera's right behind it, and a tall one would cover the crosshair,
    /// so then it's only a shadow and all their hair shows.
    /// </summary>
    public sealed class OwnHat
    {
        private const float Up = 1.4f, Off = 1.9f, Back = 2.05f; // metres from the camera

        private readonly SkinnedMeshRenderer[] _parts;
        private SkinnedMeshRenderer _hat, _under, _hair;
        private bool _off;

        /// <summary>The model has to have kept everything it could wear.</summary>
        public OwnHat(Transform model) => _parts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);

        /// <summary>After it's been dressed.</summary>
        public void Wear(Style style)
        {
            SkinnedMeshRenderer Find(string piece) => piece == null ? null : Array.Find(_parts, p => p.name == piece);
            if (_hat) _hat.shadowCastingMode = ShadowCastingMode.On;
            (_hat, _under, _hair, _off) = (Find(style.Get(StylePart.Hat).Piece), Find(style.HairPiece), Find(style.Get(StylePart.Hair).Piece), false);
        }

        /// <summary>Call once the camera's in place. hidden is when the whole runner is only a shadow.</summary>
        public void Look(Vector3 feet, Vector3 eye, bool hidden)
        {
            if (!_hat) return;
            bool off = !hidden && Vector3.Distance(eye, feet + Vector3.up * Up) < (_off ? Back : Off);
            var shows = off || hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            if (_hat.shadowCastingMode != shows) _hat.shadowCastingMode = shows;
            if (off == _off) return;
            _off = off;
            if (_under == _hair) return;
            if (_under) _under.gameObject.SetActive(!off);
            if (_hair) _hair.gameObject.SetActive(off);
        }
    }
}
