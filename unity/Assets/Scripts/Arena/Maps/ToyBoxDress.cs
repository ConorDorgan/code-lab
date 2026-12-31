using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>A toy chest in a child's bedroom at night: painted wood, a bedside lamp and the moon at the window.</summary>
    public sealed class ToyBoxDress : ArenaDress
    {
        private static readonly Coat Boards = new Coat("c98f5c", Grain.Planks, 0.25f), Chest = new Coat("a8623c", Grain.Planks, 0.2f), Pale = new Coat("f0cf9a", Grain.Planks, 0.15f), Page = new Coat("f7ead0", Grain.Plain, 0.05f),
            Paper = new Coat("4a5fae", Grain.Plain, 0.05f), Green = new Coat("4fc46a", Grain.Plain, 0.35f), Purple = new Coat("9b62e8", Grain.Plain, 0.35f), Pink = new Coat("ff8fbd", Grain.Plain, 0.3f), Sky = new Coat("45c4ea", Grain.Plain, 0.35f);
        private int _book;

        public ToyBoxDress(ArenaMap map) : base(map)
        {
            var l = Light;
            (l.Sun, l.SunPower, l.SunWay) = ("ffd9a0", 1.25f, new Vector3(-0.42f, 0.86f, 0.3f));
            (l.Above, l.Around, l.Below, l.Bright) = ("7d86d8", "8f7ab0", "a8704a", 0.62f);
            (l.Haze, l.HazeFrom, l.HazeTo) = ("2c2a5e", 70, 260);
            (l.Top, l.Under, l.Mist, l.MistFrom) = ("1a1c4a", "2a2048", "2a2048", -4);
            (l.Motes, l.MotesPower) = ("ffe2b0", 0.35f);
            (l.Beams, l.BeamsPower) = ("ffd28a", 0.22f);
        }

        private Coat Colour(string look) => look.EndsWith("red") ? Red : look.EndsWith("blue") ? Blue : look.EndsWith("green") ? Green : look.EndsWith("purple") ? Purple : Yellow;

        protected override void Dress(ArenaBox b, Vector3 low, Vector3 high)
        {
            switch (b.Look)
            {
                case "floor": Body(low, high, Boards, 0.02f, null, 1.75f); break;
                case "wall":
                    Body(low, high, Chest, 0.12f, Pale, 2.5f);
                    break;
                case "castle":
                    if (high.y - low.y > 0.8f) Battlement(low, high);
                    else { Body(low, high, Sky, 0.08f, Cream, 1.6f, new Coat("8fd8f0", Grain.Checks, 0.25f)); Band(low, high, 0.12f, 0.3f, Cream); }
                    break;
                case "tower": Tower(low, high); break;
                case "shelf":
                    if (high.y - low.y > 1) Body(low, high, Pale.Shade(0.9f), 0.05f);
                    else Body(low, high, Pale, 0.08f, null, 1.75f);
                    break;
                case "book": Book(low, high, true); break;
                case "book_up": Book(low, high, false); break;
                case "ruler": Ruler(low, high); break;
                case "house":
                    if (high.y - low.y < 0.5f) { Body(low, high, Pink, 0.05f, Cream, 1.6f, new Coat("f7c4d6", Grain.Checks, 0.2f)); Band(low, high, 0.08f, 0.3f, Cream); }
                    else if (high.y - low.y < 1.5f) Barrier(low, high, Cream, Pink, Pink);
                    else House(low, high);
                    break;
                case "engine": Engine(low, high); break;
                case "wagon": Wagon(low, high); break;
                case "run": RunWall(low, high); break;
                default: Letter(low, high, Colour(b.Look)); break;
            }
        }

        /// <summary>A wooden letter block: a pale face with a coloured frame and a shape on each side.</summary>
        private void Letter(Vector3 low, Vector3 high, Coat colour)
        {
            var size = high - low;
            float beam = Mathf.Min(0.3f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.18f);
            Body(low + Vector3.one * 0.045f, high - Vector3.one * 0.045f, Pale, 0.02f);
            Frame(low, high, colour, beam);
            var m = (low + high) / 2;
            int kind = Random.Next(4);
            foreach (var (outward, wide) in new[] { (Vector3.right, size.z), (Vector3.left, size.z), (Vector3.forward, size.x), (Vector3.back, size.x) })
            {
                float r = Mathf.Min(wide, size.y) * 0.5f - beam * 1.25f;
                if (r < 0.15f) continue;
                var at = m + Vector3.Scale(outward, size / 2 - Vector3.one * 0.035f);
                S.Plate(at, outward, Vector3.up, Sign(kind++ % 4, r), 0.05f, colour, colour.Shade(0.75f), false);
            }
        }

        private static List<Vector2> Sign(int kind, float r)
        {
            if (kind == 0) return ArenaShape.Round(r, 18);
            var all = new List<Vector2>();
            if (kind == 1) // a star
                for (int i = 0; i < 10; i++) all.Add(new Vector2(Mathf.Sin(i * Mathf.PI / 5), Mathf.Cos(i * Mathf.PI / 5)) * (i % 2 == 0 ? r : r * 0.45f));
            else if (kind == 2) // a cross
                foreach (var (x, y) in new[] { (0.35f, 1f), (0.35f, 0.35f), (1f, 0.35f), (1f, -0.35f), (0.35f, -0.35f), (0.35f, -1f), (-0.35f, -1f), (-0.35f, -0.35f), (-1f, -0.35f), (-1f, 0.35f), (-0.35f, 0.35f), (-0.35f, 1f) }) all.Add(new Vector2(x, y) * r);
            else
                for (int i = 0; i < 3; i++) all.Add(new Vector2(Mathf.Sin(i * Mathf.PI * 2 / 3), Mathf.Cos(i * Mathf.PI * 2 / 3)) * r);
            return all;
        }

        private void Tower(Vector3 low, Vector3 high)
        {
            Body(low + V(0.06f, 0, 0.06f), high - V(0.06f, 0.5f, 0.06f), Sky.Shade(0.92f), 0.14f, Cream);
            Body(V(low.x, high.y - 0.5f, low.z), high, Yellow, 0.1f);
            Body(low, V(high.x, 0.3f, high.z), Yellow, 0.08f);
            var m = (low + high) / 2;
            foreach (var outward in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var at = V(m.x, 1.7f, m.z) + outward * 0.85f;
                S.Block(at, Abs(Vector3.Cross(outward, Vector3.up)) * 0.36f + Vector3.up * 0.8f + Abs(outward) * 0.05f, Ink, 0.02f);
                S.Block(at + V(0, 2.1f, 0), Abs(Vector3.Cross(outward, Vector3.up)) * 0.3f + Vector3.up * 0.5f + Abs(outward) * 0.05f, Ink, 0.02f);
            }
        }

        private void Battlement(Vector3 low, Vector3 high) => Barrier(low, high, Sky.Shade(0.9f), Yellow, Yellow);

        private void Book(Vector3 low, Vector3 high, bool flat)
        {
            var cover = new[] { Red, Blue, Green, Yellow, Purple, Orange, Sky }[_book++ % 7];
            cover.Grain = Grain.Plain;
            if (flat)
            {
                Body(low, V(high.x, high.y - 0.24f, high.z), Page.Shade(0.8f), 0);
                Body(V(low.x + 0.02f, high.y - 0.24f, low.z + 0.05f), V(high.x - 0.02f, high.y - 0.05f, high.z - 0.05f), Page, 0);
                Body(V(low.x, high.y - 0.06f, low.z), high, cover, 0.02f, null, 3);
                return;
            }
            bool alongX = high.x - low.x > high.z - low.z;
            int count = Mathf.Max(3, Mathf.RoundToInt((alongX ? high.x - low.x : high.z - low.z) / 0.55f));
            for (int i = 0; i < count; i++) // a row of them
            {
                var c = new[] { Red, Blue, Green, Yellow, Purple, Sky, Pink }[(i + _book * 3) % 7];
                float a = (float)i / count, z = (float)(i + 1) / count;
                Vector3 p = alongX ? V(Mathf.Lerp(low.x, high.x, a), low.y, low.z) : V(low.x, low.y, Mathf.Lerp(low.z, high.z, a)), q = alongX ? V(Mathf.Lerp(low.x, high.x, z), high.y, high.z) : V(high.x, high.y, Mathf.Lerp(low.z, high.z, z));
                Body(p, q, c, 0.05f);
                Band(p, q, 0.25f, 0.4f, Cream, 0.004f);
            }
        }

        private void Ruler(Vector3 low, Vector3 high)
        {
            Body(low, high, Yellow, 0.04f, null, 1.5f);
            bool alongX = high.x - low.x > high.z - low.z;
            float length = alongX ? high.x - low.x : high.z - low.z;
            for (int i = 1; i < length * 4; i++)
            {
                float t = i * 0.25f, far = i % 4 == 0 ? 0.6f : i % 2 == 0 ? 0.4f : 0.25f;
                if (alongX) Paint(low.x + t - 0.02f, low.z + 0.05f, low.x + t + 0.02f, low.z + far, high.y, Ink);
                else Paint(low.x + 0.05f, low.z + t - 0.02f, low.x + far, low.z + t + 0.02f, high.y, Ink);
            }
        }

        private void House(Vector3 low, Vector3 high)
        {
            Body(low, high, Cream, 0.05f, Pink);
            if (high.y - low.y < 4) return;
            Body(V(low.x, high.y - 0.35f, low.z), high + V(0, 0.001f, 0), Red, 0.08f);
            foreach (float z in new[] { -0.6f, 0.6f })
            {
                S.Block(V(low.x + 0.01f, 4.1f, (low.z + high.z) / 2 + z), V(0.06f, 0.9f, 0.7f), Pink, 0.02f);
                S.Block(V(low.x - 0.005f, 4.1f, (low.z + high.z) / 2 + z), V(0.06f, 0.7f, 0.5f), new Coat("ffd98a", Grain.Plain, 0, 0.8f), 0.02f);
            }
            Shine(V(low.x - 1, 4.2f, (low.z + high.z) / 2), "ffc878", 1.6f, 7);
        }

        private void Engine(Vector3 low, Vector3 high)
        {
            float z = (low.z + high.z) / 2;
            Body(V(low.x, 0.35f, low.z + 0.2f), V(high.x, 0.75f, high.z - 0.2f), Ink, 0.05f);
            Body(V(low.x, 0.7f, low.z), V(low.x + 2, high.y, high.z), Red, 0.1f, Yellow);
            Body(V(low.x + 1.9f, 0.7f, low.z), V(high.x, high.y, high.z), Blue, 0.25f);
            foreach (float x in new[] { 2.6f, 3.5f, 4.4f }) S.Box(V(low.x + x, 0.68f, low.z - 0.03f), V(low.x + x + 0.2f, high.y + 0.01f, high.z + 0.03f), Yellow, 0.03f);
            S.Tube(V(high.x - 0.04f, 1.55f, z), V(high.x + 0.04f, 1.55f, z), 0.7f, 0.7f, Yellow, 18);
            S.Tube(V(high.x, 1.55f, z), V(high.x + 0.06f, 1.55f, z), 0.42f, 0.42f, new Coat("fff0c0", Grain.Plain, 0, 0.9f), 14);
            Shine(V(high.x + 1, 1.6f, z), "ffe2a0", 1.5f, 6);
            foreach (int side in new[] { -1, 1 }) S.Block(V(low.x + 1, 1.75f, side < 0 ? low.z : high.z), V(1.1f, 0.7f, 0.06f), new Coat("ffd98a", Grain.Plain, 0, 0.6f), 0.03f);
            Wheels(low, high, 5);
        }

        private void Wagon(Vector3 low, Vector3 high)
        {
            var colour = new[] { Green, Yellow, Red }[_book++ % 3];
            Body(V(low.x, 0.35f, low.z), V(high.x, high.y, high.z), colour, 0.09f, null, 2, Pale);
            Band(low, high, 0.95f, 1.12f, Cream, 0.012f);
            Wheels(low, high, 3);
        }

        private void Wheels(Vector3 low, Vector3 high, int count)
        {
            Body(V(low.x + 0.1f, 0, low.z + 0.35f), V(high.x - 0.1f, 0.4f, high.z - 0.35f), Ink, 0);
            for (int i = 0; i < count; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    float x = Mathf.Lerp(low.x + 0.6f, high.x - 0.6f, i / (count - 1f)), z = side < 0 ? low.z + 0.02f : high.z - 0.02f;
                    S.Tube(V(x, 0.45f, z - side * 0.25f), V(x, 0.45f, z), 0.45f, 0.45f, Red.Shade(0.85f), 14);
                    S.Tube(V(x, 0.45f, z), V(x, 0.45f, z + side * 0.03f), 0.18f, 0.18f, Yellow, 10);
                }
        }

        protected override void Around()
        {
            // The rug, the rails of the train and a few painted things.
            S.Ring(V(0, 0.006f, 0), Vector3.up, Vector3.forward, 6.6f, 7.2f, 0, Red.Shade(0.85f), 40);
            S.Ring(V(0, 0.005f, 0), Vector3.up, Vector3.forward, 5.4f, 6.6f, 0, new Coat("3a4fa8"), 40);
            S.Ring(V(0, 3.012f, 0), Vector3.up, Vector3.forward, 2.5f, 2.8f, 0, Yellow, 32);
            foreach (float z in new[] { -11.9f, -10.3f }) Paint(-20.8f, z - 0.06f, 12.6f, z + 0.06f, 0.01f, Steel);
            for (float x = -20.5f; x < 12.5f; x += 0.9f) Paint(x, -12.3f, x + 0.3f, -9.9f, 0, Chest.Shade(0.6f));
            foreach (int s in new[] { -1, 1 })
            {
                // Each end's colour, along the inside of the chest.
                float x = s * 21;
                S.Box(V(s < 0 ? x : x - 0.05f, 0.9f, -16.9f), V(s < 0 ? x + 0.05f : x, 1.7f, 16.9f), s < 0 ? Blue : Red, 0.02f);
                S.Box(V(s < 0 ? x : x - 0.06f, 5.2f, -16.9f), V(s < 0 ? x + 0.06f : x, 5.5f, 16.9f), Pale, 0.02f);
                S.Box(V(-20.9f, 5.2f, s < 0 ? -17 : 16.94f), V(20.9f, 5.5f, s < 0 ? -16.94f : 17), Pale, 0.02f);
                for (float z = -12; z <= 12; z += 8) S.Plate(V(x - s * 0.03f, 7.4f, z), Vector3.left * s, Vector3.up, Sign(1, 1.1f), 0.06f, Yellow, null, false);
                for (float t = -16; t <= 16; t += 8) S.Plate(V(t, 7.4f, s * 16.97f), Vector3.back * s, Vector3.up, Sign(t % 16 == 0 ? 0 : 1, 1.1f), 0.06f, t % 16 == 0 ? Pink : Sky, null, false);
                foreach (float z in new[] { -17f, 17 }) S.Box(V(x - s * 0.5f - 0.5f, 9.2f, z - 0.5f), V(x - s * 0.5f + 0.5f, 10.1f, z + 0.5f), Yellow, 0.1f);
            }
            WallLamp(S, V(-20.95f, 3.6f, 0), Vector3.right, "7fb0ff", 1.6f, 9);
            WallLamp(S, V(20.95f, 3.6f, -9), Vector3.left, "ff8a7a", 1.6f, 9);
            foreach (float x in new[] { -3f, 9, 17 }) { S.Block(V(x, 2.56f, 14), V(0.9f, 0.08f, 0.5f), new Coat("ffe6b0", Grain.Plain, 0, 1), 0.02f); Shine(V(x, 2.2f, 13.6f), "ffcf8a", 1.7f, 6.5f); }
            S.Block(V(0, 2.36f, 3), V(1.2f, 0.08f, 0.6f), new Coat("ffe6b0", Grain.Plain, 0, 1), 0.02f);
            S.Block(V(0, 2.36f, -3), V(1.2f, 0.08f, 0.6f), new Coat("ffe6b0", Grain.Plain, 0, 1), 0.02f);
            Shine(V(0, 1.9f, 3), "ffcf8a", 1.6f, 6);
            Shine(V(0, 1.9f, -3), "ffcf8a", 1.6f, 6);
            Shine(V(17, 2.2f, 4.6f), "ffb0c8", 1.7f, 6);

            Bedroom();
        }

        /// <summary>The room round the chest, seen over its sides.</summary>
        private void Bedroom()
        {
            Coat stripe = new Coat("5468bd"), trim = new Coat("e9dcc0"), wood = new Coat("8d5238", Grain.Planks);
            const float w = 75, h = 62;
            Far.Quad(V(-w, -30, w), V(w, -30, w), V(w, h, w), V(-w, h, w), Vector3.back, Paper);
            Far.Quad(V(-w, -30, -w), V(w, -30, -w), V(w, h, -w), V(-w, h, -w), Vector3.forward, Paper);
            Far.Quad(V(-w, -30, -w), V(-w, -30, w), V(-w, h, w), V(-w, h, -w), Vector3.right, Paper);
            Far.Quad(V(w, -30, -w), V(w, -30, w), V(w, h, w), V(w, h, -w), Vector3.left, Paper);
            Far.Quad(V(-w, h, -w), V(w, h, -w), V(w, h, w), V(-w, h, w), Vector3.down, new Coat("4a559a", Grain.Plain, 0, 0.12f));
            for (float t = -70; t <= 70; t += 10)
            {
                Far.Box(V(t - 2, -30, w - 0.4f), V(t + 2, h, w - 0.2f), stripe, 0);
                Far.Box(V(t - 2, -30, -w + 0.2f), V(t + 2, h, -w + 0.4f), stripe, 0);
                Far.Box(V(-w + 0.2f, -30, t - 2), V(-w + 0.4f, h, t + 2), stripe, 0);
                Far.Box(V(w - 0.4f, -30, t - 2), V(w - 0.2f, h, t + 2), stripe, 0);
            }
            foreach (int s in new[] { -1, 1 }) { Far.Box(V(-w, h - 5, s * w - 1), V(w, h, s * w + 1), trim, 0.4f); Far.Box(V(s * w - 1, h - 5, -w), V(s * w + 1, h, w), trim, 0.4f); }

            // The window and its moon.
            Far.Quad(V(-26, 17, -73), V(14, 17, -73), V(14, 52, -73), V(-26, 52, -73), Vector3.forward, new Coat("1b2c78", Grain.Plain, 0, 0.55f));
            Far.Plate(V(-15, 41, -72.6f), Vector3.forward, Vector3.up, ArenaShape.Round(5.4f, 28), 0.2f, new Coat("fdf3d0", Grain.Plain, 0, 1));
            for (int i = 0; i < 26; i++) Far.Block(V(Luck(-25, 13), Luck(20, 51), -72.6f), Vector3.one * Luck(0.25f, 0.6f), new Coat("dfe8ff", Grain.Plain, 0, 1), 0);
            foreach (float x in new[] { -26f, -6, 14 }) Far.Box(V(x - 1, 16, -73), V(x + 1, 53, -71), Cream, 0.3f);
            foreach (float y in new[] { 16f, 34.5f, 53 }) Far.Box(V(-27, y - 1, -73), V(15, y + 1, -71), Cream, 0.3f);
            foreach (float x in new[] { -31f, 19 }) for (int i = 0; i < 5; i++) Far.Tube(V(x - 4 + i * 2, 10, -70), V(x - 4 + i * 2, 56, -70), 1.3f, 1.3f, i % 2 == 0 ? Red : Red.Shade(0.85f), 8);
            Far.Tube(V(-42, 56, -70), V(30, 56, -70), 0.7f, 0.7f, Yellow, 8);

            // Shelves with a bear, a ball and a rocket.
            Far.Box(V(-44, 24, 62), V(46, 26, 75), wood, 0.3f, null, 12);
            Bear(V(-24, 26, 67), 1);
            Far.Ball(V(4, 32, 67), Vector3.one * 6, Red, 20, 12);
            Far.Ring(V(4, 32, 67), V(0.3f, 1, 0).normalized, Vector3.forward, 5.4f, 6.15f, 1.5f, Cream, 28);
            Rocket(V(28, 26, 67));
            // The bed, and the lamp that lights everything.
            foreach (float z in new[] { -40f, 20 }) { Far.Tube(V(70, -20, z), V(70, 36, z), 2.2f, 2.2f, Cream, 12); Far.Ball(V(70, 38, z), Vector3.one * 3.4f, Yellow, 14, 9); }
            for (float z = -34; z <= 14; z += 8) Far.Tube(V(70, 0, z), V(70, 28, z), 1, 1, Cream, 8);
            Far.Tube(V(70, 29, -40), V(70, 29, 20), 1.6f, 1.6f, Cream, 10);
            Far.Box(V(-74, 4, -8), V(-58, 6, 28), wood, 0.3f);
            Far.Tube(V(-66, 6, 10), V(-66, 22, 10), 1, 1, Yellow, 10);
            Far.Tube(V(-66, 20, 10), V(-66, 34, 10), 10, 6, new Coat("ffd48a", Grain.Plain, 0, 1), 22, false);
            Far.Ball(V(-66, 27, 10), Vector3.one * 3, new Coat("fff6dc", Grain.Plain, 0, 1), 12, 8);
            Shine(V(-52, 28, 10), "ffbe6a", 2, 60);
            Shine(V(-30, 40, 40), "8fa8ff", 0.8f, 70);

            // A mobile that turns over the chest.
            var hung = Part(V(0, 27, 0));
            hung.Spin = 9;
            var m = hung.Shape;
            m.Tube(V(0, 0, 0), V(0, 35, 0), 0.15f, 0.15f, Cream, 6);
            m.Tube(V(-13, 0, 0), V(13, 0, 0), 0.3f, 0.3f, Yellow, 8);
            m.Tube(V(0, 0, -13), V(0, 0, 13), 0.3f, 0.3f, Yellow, 8);
            foreach (var (at, coat, kind) in new[] { (V(-13, -7, 0), Red, 0), (V(13, -9, 0), Sky, 1), (V(0, -8, 13), Pink, 2), (V(0, -6, -13), Green, 1) })
            {
                m.Tube(at, V(at.x, 0, at.z), 0.08f, 0.08f, Cream, 5);
                if (kind == 0) m.Ball(at, V(2.2f, 2.2f, 2.2f), coat, 16, 10);
                else m.Plate(at, new Vector3(at.z, 0, -at.x).normalized, Vector3.up, Sign(kind, 2.6f), 0.7f, coat);
                if (kind == 0) m.Ring(at, V(0.4f, 1, 0).normalized, Vector3.forward, 2.7f, 3.8f, 0.2f, Yellow, 24);
            }
            Beam(V(-30, 34, 24), V(4, 0, -2), 3, 10);
        }

        private void Bear(Vector3 at, float k)
        {
            Coat fur = new Coat("b87440"), light = new Coat("e8b888");
            Far.Ball(at + V(0, 7, 0), V(6.4f, 7, 5.4f), fur, 16, 10);
            Far.Ball(at + V(0, 6.4f, -2.2f), V(4, 4.6f, 3.8f), light, 14, 9);
            Far.Ball(at + V(0, 17, 0), V(5.4f, 4.8f, 4.8f), fur, 16, 10);
            Far.Ball(at + V(0, 15.8f, -3.8f), V(2.3f, 1.8f, 2), light, 12, 8);
            Far.Ball(at + V(0, 16.5f, -5.5f), V(0.8f, 0.6f, 0.5f), Ink, 8, 6);
            foreach (int s in new[] { -1, 1 })
            {
                Far.Ball(at + V(s * 4.2f, 21, 0), V(1.9f, 1.9f, 1.2f), fur, 10, 7);
                Far.Ball(at + V(s * 1.9f, 18, -4.4f), Vector3.one * 0.6f, Ink, 8, 6);
                Far.Ball(at + V(s * 6.5f, 9, -1.5f), V(2, 4, 2), fur, 10, 7);
                Far.Ball(at + V(s * 4.4f, 2, -4), V(2.4f, 2.2f, 4), fur, 10, 7);
            }
        }

        private void Rocket(Vector3 at)
        {
            Far.Tube(at + V(0, 2, 0), at + V(0, 14, 0), 3.4f, 3.4f, Cream, 16);
            Far.Tube(at + V(0, 14, 0), at + V(0, 21, 0), 3.4f, 0.1f, Red, 16);
            Far.Ball(at + V(0, 10, -3), V(1.5f, 1.5f, 0.8f), Sky, 12, 8);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2 + 0.78f;
                Far.Block(at + V(Mathf.Cos(a) * 4, 3, Mathf.Sin(a) * 4), V(2.6f, 6, 2.6f), Blue, 0.6f);
            }
        }
    }
}
