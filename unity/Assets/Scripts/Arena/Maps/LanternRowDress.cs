using UnityEngine;

namespace FootRace
{
    /// <summary>A few blocks of a night market after the rain: lanterns over the streets, neon over the shops and a city behind them.</summary>
    public sealed class LanternRowDress : ArenaDress
    {
        private static readonly Coat Street = new Coat("6c6690", Grain.Concrete, 0.55f), Wood = new Coat("8a4f3c", Grain.Planks, 0.25f), Dark = new Coat("4a2f45", Grain.Planks, 0.25f), Tiles = new Coat("2f7f86", Grain.Ribs, 0.4f),
            Lacquer = new Coat("d8343a", Grain.Plain, 0.5f), Gold = new Coat("ffc24a", Grain.Plain, 0.5f), Warm = new Coat("ffbe62", Grain.Plain, 0, 0.6f), Shutter = new Coat("8f93b8", Grain.Ribs, 0.35f);
        private static readonly string[] Plaster = { "e0876a", "5aa6a8", "d9a25c", "a477c4", "c96a7e", "6f8fce" }, Neon = { "ff4f9a", "36e6e0", "ffd23f", "9a6bff", "ff7a3a", "5cff9a" };
        private int _shop;

        public LanternRowDress(ArenaMap map) : base(map)
        {
            var l = Light;
            (l.Sun, l.SunPower, l.SunWay) = ("a9b4ff", 0.75f, new Vector3(0.45f, 0.8f, -0.38f));
            (l.Above, l.Around, l.Below, l.Bright) = ("6a6cc8", "8a5f9c", "8a4a4a", 0.72f);
            (l.Haze, l.HazeFrom, l.HazeTo) = ("3a2a66", 60, 280);
            (l.Top, l.Under, l.Cloud, l.Clouds, l.Stars) = ("141444", "5a2f6e", "7a4f9a", 0.5f, 0.6f);
            (l.Disc, l.DiscPower, l.DiscSize) = ("ffe9c8", 0.7f, 0.05f);
            (l.Motes, l.MotesPower) = ("ffc27a", 0.4f);
            (l.Beams, l.BeamsPower) = ("ffb86a", 0.16f);
        }

        private static Coat Glow(string hex, float much = 1) => new Coat(hex, Grain.Plain, 0, much);

        protected override void Dress(ArenaBox b, Vector3 low, Vector3 high)
        {
            switch (b.Look)
            {
                case "street": Body(low, high, Street, 0.02f); break;
                case "front": Front(low, high); break;
                case "shop": case "loft": Shop(low, high); break;
                case "tea": TeaHouse(low, high); break;
                case "stand":
                    Body(low, high, Lacquer.Shade(0.8f), 0.05f, null, 1.5f, Wood);
                    Band(low, high, 0.78f, 0.98f, Gold);
                    Band(low, high, 0.1f, 0.2f, Gold);
                    break;
                case "roof": case "bridge": case "canopy":
                    Body(low, high, b.Look == "canopy" ? Lacquer : Dark, 0.05f, null, 1.75f, b.Look == "canopy" ? Tiles : Wood);
                    Band(low, high, 0.08f, 0.24f, Gold);
                    break;
                case "post": Pillar(low, high, Lacquer, Gold); break;
                case "stairs": Step(low, high, Dark, Gold); break;
                case "rail": Barrier(low, high, Lacquer, Dark, Gold); break;
                case "crate": Crate(low, high, new Coat("c08a54", Grain.Planks, 0.1f), new Coat("7a4a34"), 0.14f); break;
                case "counter":
                    Body(low, V(high.x, high.y - 0.12f, high.z), Wood, 0.03f);
                    Body(V(low.x, high.y - 0.12f, low.z), high, Cream, 0.04f);
                    foreach (var (m, o, a, wide) in Sides(low, high)) for (float t = -wide / 2 + 0.5f; t < wide / 2 - 0.3f; t += 0.9f) Panel(m + a * t, o, a, 0.6f, 0.5f, 0.03f, Lacquer);
                    break;
                case "sign": Billboard(low, high); break;
                case "vent": Cooler(low, high); break;
                case "stall": Stall(low, high); break;
                case "kiosk": Machine(low, high); break;
                case "cart": Cart(low, high); break;
                case "van": Van(low, high); break;
                case "run": RunWall(low, high); break;
                default: Body(low, high, Wood); break;
            }
        }

        private Coat Wall() => new Coat(Plaster[_shop++ % Plaster.Length], Grain.Concrete, 0.12f);

        /// <summary>A shop: plaster over a dark foot, with windows, shutters and doors along each side and an awning over them.</summary>
        private void Shop(Vector3 low, Vector3 high)
        {
            var wall = Wall();
            Body(low, high, wall, 0.05f, null, 2, Wood);
            if (Mathf.Min(high.x - low.x, high.z - low.z) < 0.8f) // only a wall
            {
                Band(low, high, 0, 0.5f, Dark);
                Band(low, high, 2.6f, 2.85f, Gold);
                foreach (var (m, o, a, wide) in Sides(low, high))
                    for (float t = -wide / 2 + 0.9f; t < wide / 2 - 0.6f; t += 1.5f) Panel(V(m.x, low.y + 1.6f, m.z) + a * t, o, a, 0.75f, 1, 0.015f, new Coat(Neon[Random.Next(6)], Grain.Plain, 0.1f).Shade(0.8f), 0);
                return;
            }
            Band(low, high, 0, 0.45f, Dark);
            Band(low, high, high.y - low.y - 0.3f, high.y - low.y - 0.08f, Gold);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                int bays = Mathf.Max(1, Mathf.RoundToInt(wide / 2.5f));
                float bay = wide / bays;
                for (int i = 0; i < bays; i++) Bay(V(m.x, low.y, m.z) + a * ((i + 0.5f) * bay - wide / 2), o, a, bay);
            }
        }

        private void Bay(Vector3 foot, Vector3 o, Vector3 a, float wide)
        {
            float w = Mathf.Min(wide - 0.5f, 1.9f);
            if (w < 0.8f) return;
            int kind = Random.Next(3);
            string lit = new[] { "ffb54e", "ff9a3c", "ffc66a" }[Random.Next(3)];
            if (kind == 0)
            {
                if (!Panel(foot + V(0, 1.55f, 0), o, a, w, 1.5f, 0.04f, Dark)) return;
                foreach (int s in new[] { -1, 1 }) S.Block(foot + V(0, 1.55f, 0) + a * (s * w * 0.235f), Abs(a) * (w * 0.43f) + Vector3.up * 1.3f + Abs(o) * 0.11f, Glow(lit, 0.3f), 0.01f);
                Shine(foot + V(0, 1.6f, 0) + o * 0.9f, lit, 1.3f, 5.5f);
            }
            else if (kind == 1)
            {
                if (!Panel(foot + V(0, 1.2f, 0), o, a, w, 2.3f, 0.03f, Shutter)) return;
                S.Block(foot + V(0, 2.3f, 0), Abs(a) * w + Vector3.up * 0.2f + Abs(o) * 0.12f, Dark, 0.02f);
            }
            else
            {
                if (!Panel(foot + V(0, 1.15f, 0), o, a, 1.15f, 2.25f, 0.04f, Lacquer)) return;
                S.Block(foot + V(0, 1.55f, 0), Abs(a) * 0.7f + Vector3.up * 0.9f + Abs(o) * 0.11f, Glow(lit, 0.3f), 0.01f);
                Lantern(foot + V(0, 2.55f, 0) + a * 0.85f + o * 0.3f, "ff6a3a", 0.2f, Random.Next(2) == 0);
            }
            if (Random.Next(3) == 0) Sign(foot + V(0, 2.78f, 0), o, a, w * 0.9f, 0.42f);
            else Awning(foot + V(0, 2.85f, 0), o, a, w + 0.3f);
        }

        private void Awning(Vector3 at, Vector3 o, Vector3 a, float wide)
        {
            if (Inside(at + o * 0.5f) || Inside(at + o * 0.3f + Vector3.up * 0.1f)) return;
            var coat = new Coat(new[] { "e8483c", "2fa59a", "f2a53c", "4a6fd8" }[Random.Next(4)]);
            const int strips = 6;
            for (int i = 0; i < strips; i++)
            {
                Vector3 p = at + a * (wide * ((float)i / strips - 0.5f)), q = at + a * (wide * ((i + 1f) / strips - 0.5f)), down = o * 0.62f - Vector3.up * 0.34f;
                var c = i % 2 == 0 ? coat : Cream;
                S.Quad(p, q, q + down, p + down, Vector3.up, c);
                S.Quad(p, q, q + down, p + down, Vector3.down, c.Shade(0.7f));
                S.Quad(p + down, q + down, q + down - Vector3.up * 0.16f, p + down - Vector3.up * 0.16f, o, c);
            }
        }

        /// <summary>A lit sign with strokes on it that aren't any writing in particular.</summary>
        private void Sign(Vector3 at, Vector3 o, Vector3 a, float wide, float high)
        {
            string hex = Neon[Random.Next(Neon.Length)];
            if (Inside(at + o * 0.2f)) return;
            S.Block(at + o * 0.06f, Abs(a) * wide + Vector3.up * high + Abs(o) * 0.14f, Ink, 0.03f);
            bool upright = high > wide;
            float size = Mathf.Min(wide, high) * 0.7f, length = Mathf.Max(wide, high);
            int marks = Mathf.Max(1, Mathf.FloorToInt((length - 0.1f) / (size * 1.25f)));
            for (int i = 0; i < marks; i++)
            {
                var m = at + o * 0.15f + (upright ? Vector3.up : a) * ((i - (marks - 1) / 2f) * size * 1.25f);
                for (int k = 0; k < 4; k++)
                {
                    bool flat = Random.Next(2) == 0;
                    float off = (Random.Next(3) - 1) * size * 0.36f, run = size * (0.5f + 0.45f * Luck());
                    S.Block(m + (flat ? Vector3.up : a) * off, flat ? Abs(a) * run + Vector3.up * 0.05f + Abs(o) * 0.04f : Abs(a) * 0.05f + Vector3.up * run + Abs(o) * 0.04f, Glow(hex), 0);
                }
            }
            Shine(at + o * 0.9f, hex, 1.1f, 5);
        }

        /// <summary>A paper lantern, with a light in it or not.</summary>
        private void Lantern(Vector3 at, string hex, float size, bool lights)
        {
            S.Ball(at, V(size, size * 1.15f, size), Glow(hex, 0.45f), 10, 6);
            foreach (int s in new[] { -1, 1 }) S.Tube(at + V(0, s * size * 1.02f, 0), at + V(0, s * size * 1.25f, 0), size * 0.5f, size * 0.5f, Ink, 8);
            S.Tube(at - V(0, size * 1.25f, 0), at - V(0, size * 2, 0), size * 0.12f, size * 0.2f, Gold, 5);
            if (lights) Shine(at - V(0, size + 0.3f, 0), hex, 1.7f, 8);
        }

        private void TeaHouse(Vector3 low, Vector3 high)
        {
            Body(low, high, new Coat("f0dcb8", Grain.Concrete, 0.1f), 0.04f, null, 2, Tiles);
            Frame(low, high, Dark, 0.26f);
            Band(low, high, 0, 0.6f, Dark, 0.03f);
            Band(low, high, 2.9f, 3.1f, Dark, 0.03f);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                int bays = Mathf.RoundToInt(wide / 2.6f);
                for (int i = 0; i < bays; i++)
                {
                    var at = V(m.x, 1.75f, m.z) + a * ((i + 0.5f) * wide / bays - wide / 2);
                    S.Plate(at, o, Vector3.up, ArenaShape.Round(0.86f, 20), 0.1f, Dark, null, false);
                    S.Plate(at, o, Vector3.up, ArenaShape.Round(0.72f, 20), 0.13f, Glow("ffb04e", 0.32f), null, false);
                    foreach (float k in new[] { -0.25f, 0.25f }) { S.Block(at + a * k, Abs(a) * 0.05f + Vector3.up * 1.36f + Abs(o) * 0.17f, Dark, 0); S.Block(at + Vector3.up * k, Abs(a) * 1.36f + Vector3.up * 0.05f + Abs(o) * 0.17f, Dark, 0); }
                    if (i % 2 == 0) Shine(at + o * 1.1f, "ffc070", 1.5f, 6);
                    S.Block(V(at.x, 3.9f, at.z), Abs(a) * 1.5f + Vector3.up * 0.9f + Abs(o) * 0.08f, Glow("ff9a3c", 0.25f), 0.02f);
                }
            }
            // A tiled roof, out of reach.
            for (int i = 0; i < 3; i++)
            {
                float y = high.y + i * 0.55f, k = 0.5f - i * 1.05f;
                S.Box(V(low.x - k, y, low.z - k), V(high.x + k, y + 0.55f, high.z + k), i % 2 == 0 ? Tiles : Tiles.Shade(0.85f), 0.12f, Gold, 2);
            }
            S.Ball(V((low.x + high.x) / 2, high.y + 2, (low.z + high.z) / 2), Vector3.one * 0.5f, Gold, 12, 8);
        }

        private void Billboard(Vector3 low, Vector3 high)
        {
            Body(low, high, Ink, 0.04f);
            string one = Neon[_shop % 6], two = Neon[(_shop++ + 2) % 6];
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                if (wide < 1.5f) continue;
                float h = high.y - low.y;
                S.Block(m, Abs(a) * (wide - 0.2f) + Vector3.up * (h - 0.2f) + Abs(o) * 0.05f, Glow(one, 0.55f).Shade(0.75f), 0.02f);
                S.Plate(m + o * 0.02f, o, Vector3.up, ArenaShape.Gear(Mathf.Min(wide, h) * 0.36f, 10, 0.12f), 0.05f, Glow(two), null, false);
                S.Plate(m + o * 0.04f, o, Vector3.up, ArenaShape.Round(Mathf.Min(wide, h) * 0.2f, 16), 0.05f, Glow("fff3da", 0.9f), null, false);
                Shine(m + o * 1.2f, one, 1.6f, 7);
            }
        }

        private void Cooler(Vector3 low, Vector3 high)
        {
            Body(low, high, Steel, 0.07f, null, 2);
            Band(low, high, 0.06f, 0.16f, Ink);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                float r = Mathf.Min(wide, high.y - low.y) * 0.34f;
                S.Plate(m, o, Vector3.up, ArenaShape.Round(r, 16), 0.04f, Ink, null, false);
                for (int i = 0; i < 4; i++) S.Ring(m + o * 0.03f, o, Vector3.up, r * (i + 0.6f) / 4, r * (i + 0.85f) / 4, 0, Steel.Shade(1.1f), 14);
            }
        }

        private void Stall(Vector3 low, Vector3 high)
        {
            var coat = new Coat(new[] { "e8483c", "2fa59a", "f2a53c" }[_shop++ % 3]);
            Body(low, V(high.x, 1, high.z), Wood, 0.04f);
            Body(V(low.x + 0.05f, 1, low.z + 0.05f), V(high.x - 0.05f, high.y - 0.3f, high.z - 0.05f), Dark, 0.02f);
            Body(V(low.x, high.y - 0.3f, low.z), high, coat, 0.06f);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                int strips = Mathf.RoundToInt(wide / 0.4f);
                for (int i = 0; i < strips; i++) Panel(V(m.x, 1.98f, m.z) + a * ((i + 0.5f) * wide / strips - wide / 2), o, a, wide / strips * 0.96f, 0.66f, 0.01f, i % 2 == 0 ? coat : Cream, 0.01f);
                for (int i = 0; i < strips; i++) if (!Hidden(V(m.x, 1.2f, m.z), o, Vector3.zero)) S.Ball(V(m.x, 1.16f, m.z) - o * 0.12f + a * ((i + 0.5f) * wide / strips - wide / 2), Vector3.one * 0.17f, new Coat(new[] { "ff8a3a", "9fd84a", "e8483c", "ffd23f" }[Random.Next(4)], Grain.Plain, 0.4f), 8, 5);
                S.Block(V(m.x, 1.58f, m.z) - o * 0.02f, Abs(a) * (wide - 0.5f) + Vector3.up * 0.07f + Abs(o) * 0.08f, Warm, 0.01f);
                Shine(V(m.x, 1.7f, m.z) + o * 0.9f, "ffc070", 1.4f, 5.5f);
            }
        }

        private void Machine(Vector3 low, Vector3 high)
        {
            Body(low, high, Blue.Shade(0.9f), 0.08f, Cream);
            foreach (var (m, o, a, wide) in Sides(low, high))
                foreach (int s in new[] { -1, 1 })
                {
                    var at = V(m.x, 1.75f, m.z) + a * (s * wide * 0.25f);
                    if (!Panel(at, o, a, wide * 0.42f, 1.9f, 0.03f, Glow("a8dcff", 0.35f))) continue;
                    for (int r = 0; r < 4; r++) for (int c = -1; c <= 1; c++) S.Block(at + V(0, 0.68f - r * 0.43f, 0) + a * (c * 0.28f) + o * 0.02f, Abs(a) * 0.17f + Vector3.up * 0.3f + Abs(o) * 0.08f, new Coat(Neon[Random.Next(6)], Grain.Plain, 0.5f, 0.15f), 0.03f);
                    Panel(V(at.x, 0.45f, at.z), o, a, wide * 0.36f, 0.3f, 0.03f, Ink);
                    if (s > 0) Shine(at + o, "bfeaff", 1.4f, 6);
                }
        }

        private void Cart(Vector3 low, Vector3 high)
        {
            Body(V(low.x, 0.2f, low.z), V(high.x, high.y - 0.1f, high.z), new Coat(new[] { "2fa59a", "e8483c" }[_shop++ % 2], Grain.Plain, 0.35f), 0.06f, Cream);
            Body(V(low.x, high.y - 0.1f, low.z), high, Steel, 0.03f);
            Body(V(low.x + 0.2f, 0, low.z + 0.1f), V(high.x - 0.2f, 0.25f, high.z - 0.1f), Ink, 0.02f);
            bool alongX = high.x - low.x > high.z - low.z;
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                if (wide < 2) continue;
                foreach (int s in new[] { -1, 1 }) S.Tube(V(m.x, 0.36f, m.z) + a * (s * wide * 0.3f) - o * 0.05f, V(m.x, 0.36f, m.z) + a * (s * wide * 0.3f) + o * 0.06f, 0.36f, 0.36f, Ink, 14, true, Gold);
                Panel(V(m.x, 0.72f, m.z), o, a, wide * 0.3f, 0.34f, 0.02f, Glow("ffd08a", 0.6f));
            }
        }

        private void Van(Vector3 low, Vector3 high)
        {
            Coat paint = new Coat("f2e6c8", Grain.Plain, 0.5f), glass = new Coat("27406a", Grain.Plain, 0.9f, 0.1f);
            Body(V(low.x, 0.3f, low.z), high, paint, 0.16f);
            Body(V(low.x + 0.3f, 0, low.z + 0.12f), V(high.x - 0.3f, 0.4f, high.z - 0.12f), Ink, 0.02f);
            Band(V(low.x, 0, low.z), high, 0.62f, 0.95f, Lacquer, 0.01f);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                if (wide < 3) { Panel(V(m.x, 1.55f, m.z), o, a, wide - 0.6f, 0.75f, 0.02f, glass); foreach (int s in new[] { -1, 1 }) Panel(V(m.x, 0.78f, m.z) + a * (s * wide * 0.36f), o, a, 0.3f, 0.22f, 0.03f, Glow(m.x < 5 && m.x > -5 ? "ff5a4a" : "ffe9b0")); continue; }
                for (int i = -1; i <= 1; i++) Panel(V(m.x, 1.55f, m.z) + a * (i * wide * 0.29f), o, a, wide * 0.24f, 0.7f, 0.02f, glass);
                foreach (int s in new[] { -1, 1 }) S.Tube(V(m.x, 0.42f, m.z) + a * (s * wide * 0.31f) - o * 0.1f, V(m.x, 0.42f, m.z) + a * (s * wide * 0.31f) + o * 0.03f, 0.42f, 0.42f, Ink, 16);
                foreach (int s in new[] { -1, 1 }) S.Tube(V(m.x, 0.42f, m.z) + a * (s * wide * 0.31f), V(m.x, 0.42f, m.z) + a * (s * wide * 0.31f) + o * 0.05f, 0.2f, 0.16f, Steel, 10);
            }
        }

        /// <summary>The houses all round, which are also the walls: shops below and flats above.</summary>
        private void Front(Vector3 low, Vector3 high)
        {
            var wall = new Coat(new[] { "7a5a8c", "5a6a9c", "8c5a6e", "6a5a9a" }[_shop++ % 4], Grain.Brick, 0.15f);
            Body(low, high, wall, 0.06f, null, 2.5f);
            Band(low, high, 3.2f - low.y, 3.5f - low.y, Dark, 0.05f);
            Band(low, high, 7 - low.y, 7.2f - low.y, Dark, 0.05f);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                if (Mathf.Abs(m.x + o.x) > 27 || Mathf.Abs(m.z + o.z) > 24) continue;
                int bays = Mathf.Max(1, Mathf.RoundToInt(wide / 3));
                for (int i = 0; i < bays; i++)
                {
                    var foot = V(m.x, 0, m.z) + a * ((i + 0.5f) * wide / bays - wide / 2);
                    if (Mathf.Abs(foot.x) > 26.8f && Mathf.Abs(foot.z) > 24 || Inside(foot + V(0, 1.5f, 0) + o * 0.3f)) continue;
                    Bay(foot, o, a, 3);
                    foreach (float y in new[] { 5.2f, 9 })
                    {
                        if (Inside(foot + V(0, y, 0) + o * 0.4f)) continue;
                        bool lit = Random.Next(3) > 0;
                        S.Block(foot + V(0, y, 0), Abs(a) * 1.5f + Vector3.up * 1.6f + Abs(o) * 0.12f, Dark, 0.03f);
                        S.Block(foot + V(0, y, 0), Abs(a) * 1.25f + Vector3.up * 1.35f + Abs(o) * 0.16f, lit ? Glow(new[] { "ffb54e", "ff963c", "8ab8ff" }[Random.Next(3)], 0.28f) : new Coat("2a2f5a", Grain.Plain, 0.8f), 0.01f);
                        if (Random.Next(3) == 0) { S.Block(foot + V(0, y - 1, 0) + o * 0.45f, Abs(a) * 2 + Vector3.up * 0.12f + Abs(o) * 0.9f, Dark, 0.02f); S.Block(foot + V(0, y - 0.6f, 0) + o * 0.87f, Abs(a) * 2 + Vector3.up * 0.7f + Abs(o) * 0.06f, Lacquer, 0.02f); }
                    }
                    if (i % 2 == 1) Sign(foot + V(0, 5.6f, 0) + a * 1.5f + o * 0.1f, o, a, 0.75f, 3.2f);
                }
            }
        }

        protected override void Around()
        {
            S.Ring(V(0, 1.128f, 0), Vector3.up, Vector3.forward, 2.6f, 2.9f, 0, Gold, 36);
            S.Ring(V(0, 1.126f, 0), Vector3.up, Vector3.forward, 0.9f, 1.1f, 0, Gold, 28);
            S.Ring(V(0, 0.006f, 0), Vector3.up, Vector3.forward, 7.4f, 7.7f, 0, Street.Shade(1.5f), 44);
            foreach (int s in new[] { -1, 1 })
            {
                var team = s < 0 ? Blue : Red;
                Paint(s * 21.4f - 0.15f, -20, s * 21.4f + 0.15f, 20, 0, team);
                // Puddles and a crossing.
                for (int i = 0; i < 6; i++) Paint(s * 11.5f - 0.4f + i * 0.02f, s * (17.4f + i * 1.05f) - 0.3f, s * 11.5f + 2, s * (17.4f + i * 1.05f) + 0.3f, 0, Cream.Shade(0.8f));
                S.Ring(V(s * 20, 0.008f, s * -21.6f), Vector3.up, Vector3.forward, 0, 1.1f, 0, new Coat("4a5aa8", Grain.Plain, 1), 18);
                S.Ring(V(s * 9, 0.008f, s * 3.4f), Vector3.up, Vector3.forward, 0, 0.9f, 0, new Coat("4a5aa8", Grain.Plain, 1), 18);
                Shine(V(s * 14, 2.6f, s * -12.5f), "ffb45a", 1.8f, 7);
                Shine(V(s * -12, 2.7f, s * 10), "ffc070", 1.8f, 8);
                Shine(V(s * -17, 2.7f, s * 14), "ffc070", 1.6f, 7);
                S.Block(V(s * -12, 2.76f, s * 10), V(1.6f, 0.08f, 0.3f), Warm, 0.01f);
                S.Block(V(s * -17, 2.76f, s * 14), V(1.6f, 0.08f, 0.3f), Warm, 0.01f);
            }
            Shine(V(0, 3.6f, 0), "ffc070", 2, 8);
            Lantern(V(0, 3.55f, 0), "ffb04a", 0.32f, false);

            // Lanterns on lines over the streets.
            foreach (int s in new[] { -1, 1 })
            {
                Line(V(s * 19, 7, s * 5), V(s * -2, 8.5f, s * 24), 8);
                Line(V(s * 19, 7, s * -5), V(s * 27, 7.5f, s * -18), 5);
                Line(V(s * -4.4f, 7, s * 24), V(s * -27, 7.5f, s * 14), 8);
                Line(V(s * -14, 7, s * 5), V(s * 14, 7, s * 5), 9);
                Line(V(s * 27, 8, s * 9), V(s * 16, 7, s * 5), 4);
                Line(V(s * 8, 6.5f, s * 24), V(s * 23, 7, s * 21), 5);
            }
            City();
        }

        private void Line(Vector3 from, Vector3 to, int count)
        {
            Vector3 On(float t) => Vector3.Lerp(from, to, t) - Vector3.up * (4 * t * (1 - t) * (from - to).magnitude * 0.06f);
            for (int i = 0; i < 12; i++) S.Tube(On(i / 12f), On((i + 1) / 12f), 0.025f, 0.025f, Ink, 4, false);
            for (int i = 0; i < count; i++)
            {
                var at = On((i + 0.5f) / count) - Vector3.up * 0.5f;
                if (!Inside(at)) Lantern(at, new[] { "ff5a36", "ff8a3a", "ffb84a" }[i % 3], 0.34f, i % 2 == 0);
            }
        }

        private void City()
        {
            for (int ring = 0; ring < 3; ring++)
            {
                int count = 20 + ring * 8;
                for (int i = 0; i < count; i++)
                {
                    float a = (i + Luck(-0.3f, 0.3f)) * Mathf.PI * 2 / count, far = 50 + ring * 34 + Luck(-5, 8), wide = Luck(9, 15), deep = Luck(9, 15), top = Luck(12, 24) + ring * 13;
                    var at = V(Mathf.Cos(a) * far, 0, Mathf.Sin(a) * far);
                    Far.Box(V(at.x - wide / 2, -6, at.z - deep / 2), V(at.x + wide / 2, top, at.z + deep / 2), new Coat(new[] { "4a4a8c", "5a4488", "3f5590", "6a4a80" }[Random.Next(4)], Grain.Windows, 0.3f), 0.3f, null, 100);
                    if (Luck() < 0.4f) Far.Tube(V(at.x, top, at.z), V(at.x, top + 7, at.z), 0.25f, 0.08f, Ink, 5, false);
                    if (Luck() > 0.55f) continue;
                    var way = Mathf.Abs(at.x) > Mathf.Abs(at.z) ? Vector3.left * Mathf.Sign(at.x) : Vector3.back * Mathf.Sign(at.z);
                    var face = V(at.x, top - 5, at.z) + Vector3.Scale(way, V(wide / 2 + 0.3f, 0, deep / 2 + 0.3f));
                    Far.Block(face, Abs(Vector3.Cross(way, Vector3.up)) * Luck(2, 7) + Vector3.up * Luck(3, 7) + Abs(way) * 0.5f, Glow(Neon[Random.Next(6)], 0.9f), 0.2f, Ink);
                }
            }
            // A pagoda on the hill, and a wheel that turns behind the roofs.
            var foot = V(-34, 0, 66);
            for (int i = 0; i < 6; i++)
            {
                float r = 9 - i * 1.15f, y = i * 6;
                Far.Box(foot + V(-r * 0.7f, y, -r * 0.7f), foot + V(r * 0.7f, y + 4.6f, r * 0.7f), new Coat("ffb45a", Grain.Plain, 0, 0.5f), 0.1f, Lacquer);
                Far.Tube(foot + V(0, y + 4.4f, 0), foot + V(0, y + 6.3f, 0), r * 1.35f, r * 0.75f, Tiles, 8);
            }
            Far.Tube(foot + V(0, 36, 0), foot + V(0, 44, 0), 0.5f, 0.1f, Gold, 8);
            var wheel = Part(V(52, 24, -52));
            (wheel.Axis, wheel.Spin) = (V(-0.707f, 0, 0.707f), 5);
            Vector3 facing = V(-0.707f, 0, 0.707f), side = V(0.707f, 0, 0.707f);
            wheel.Shape.Ring(Vector3.zero, facing, Vector3.up, 15, 15.7f, 0.6f, Glow("ff4f9a", 0.9f), 40);
            wheel.Shape.Ring(Vector3.zero, facing, Vector3.up, 7, 7.4f, 0.5f, Glow("36e6e0", 0.9f), 30);
            for (int i = 0; i < 12; i++)
            {
                float t = i * Mathf.PI / 6;
                var way = side * Mathf.Cos(t) + Vector3.up * Mathf.Sin(t);
                wheel.Shape.Tube(Vector3.zero, way * 15, 0.16f, 0.16f, Cream, 4, false);
                wheel.Shape.Ball(way * 16.6f, Vector3.one * 1.3f, Glow(Neon[i % 6], 0.7f), 10, 6);
            }
            foreach (int s in new[] { -1, 1 }) Far.Tube(V(52, 24, -52), V(52, -6, -52) + side * (s * 9), 0.6f, 0.8f, Ink, 6);
        }
    }
}
