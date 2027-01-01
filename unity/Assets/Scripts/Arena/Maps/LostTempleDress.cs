using UnityEngine;

namespace FootRace
{
    /// <summary>Old stone in a bright jungle clearing, with moss on it, gold bands and faces that still glow.</summary>
    public sealed class LostTempleDress : ArenaDress
    {
        private static readonly Coat Stone = new Coat("dcc79a", Grain.Brick, 0.08f), Slabs = new Coat("e6d4aa", Grain.Checks, 0.1f), Smooth = new Coat("e9d8b0", Grain.Concrete, 0.1f), Old = new Coat("b8a582", Grain.Rock, 0.05f),
            Grass = new Coat("6f9c40", Grain.Grass, 0.05f), Moss = new Coat("5c8c3e", Grain.Grass, 0.05f), Cliff = new Coat("9a8a78", Grain.Rock, 0.05f), Gold = new Coat("ffc23a", Grain.Plain, 0.7f), Teal = new Coat("1fa79a", Grain.Plain, 0.4f),
            Rust = new Coat("d2603c", Grain.Plain, 0.2f), Lit = new Coat("5affe0", Grain.Plain, 0, 1), Bark = new Coat("8a5f42", Grain.Planks, 0.05f);
        private int _face;

        public LostTempleDress(ArenaMap map) : base(map)
        {
            var l = Light;
            (l.Sun, l.SunPower, l.SunWay) = ("fff0c8", 1.55f, new Vector3(0.5f, 0.78f, -0.42f));
            (l.Above, l.Around, l.Below, l.Bright) = ("9cc8f0", "a8c090", "6a7a4a", 0.72f);
            (l.Haze, l.HazeFrom, l.HazeTo) = ("b8dcc0", 60, 330);
            (l.Top, l.Under, l.Cloud, l.Clouds) = ("3f9be0", "c8ecdc", "ffffff", 0.45f);
            (l.Disc, l.DiscPower, l.DiscSize) = ("fff6d8", 2, 0.045f);
            (l.Motes, l.MotesPower) = ("f4ffb0", 0.35f);
            (l.Beams, l.BeamsPower) = ("fff0b8", 0.2f);
        }

        protected override void Dress(ArenaBox b, Vector3 low, Vector3 high)
        {
            switch (b.Look)
            {
                case "ground": Body(low, high, Old, 0.03f, null, 2.5f, Grass); break;
                case "canal": Body(low, high, Old, 0.02f, null, 2, new Coat("7fb3a0", Grain.Checks, 0.35f)); break;
                case "cliff": Body(low, high, Cliff, 0.2f, null, 3, Moss); break;
                case "temple":
                    Body(low, high, Stone, 0.08f, Smooth, 2, Slabs);
                    Band(low, high, high.y - low.y - 0.34f, high.y - low.y - 0.1f, Teal);
                    if (high.y - low.y > 1) Band(low, high, high.y - low.y - 0.46f, high.y - low.y - 0.38f, Gold);
                    break;
                case "terrace": case "aqueduct": case "bridge":
                    Body(low, high, Smooth, 0.06f, null, 1.75f, Slabs);
                    Band(low, high, 0.08f, 0.22f, b.Look == "aqueduct" ? Teal : Rust);
                    break;
                case "stairs": Step(low, high, Stone, Gold); break;
                case "block": Carved(low, high); break;
                case "pillar": Column(low, high); break;
                case "ruin": Ruin(low, high); break;
                case "head": Head(low, high); break;
                case "rail": Barrier(low, high, Smooth, Old, Smooth.Shade(1.1f)); break;
                case "run": RunWall(low, high); break;
                default: Body(low, high, Stone); break;
            }
        }

        private void Carved(Vector3 low, Vector3 high)
        {
            Body(low, high, Old.Shade(1.1f), 0.09f, Smooth, 2, high.y > 0.2f ? Moss : Smooth);
            float h = high.y - low.y;
            if (h < 0.7f) return;
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                float r = Mathf.Min(h, wide) * 0.3f;
                if (Hidden(m, o, a * r)) continue;
                S.Ring(m + o * 0.01f, o, Vector3.up, r * 0.72f, r, 0.04f, Smooth, 4, Mathf.PI / 4);
                S.Ring(m + o * 0.01f, o, Vector3.up, r * 0.2f, r * 0.45f, 0.04f, Smooth, 4, Mathf.PI / 4);
            }
        }

        private void Column(Vector3 low, Vector3 high)
        {
            var inset = V(0.09f, 0, 0.09f);
            Body(low + inset, high - inset, Smooth, 0.22f, null, 2);
            Body(low, V(high.x, low.y + 0.3f, high.z), Stone, 0.06f);
            Body(V(low.x, high.y - 0.35f, low.z), high, Stone, 0.06f, Gold);
            float h = high.y - low.y;
            for (float y = 1.5f; y < h - 0.9f; y += 1.7f) Band(low + inset, high - inset, y, y + 0.28f, (int)y % 2 == 0 ? Rust : Teal, 0.02f);
            if (high.y > 4) Vines(low, high, 2);
        }

        /// <summary>A broken wall: big stones, a frieze, moss on top and things growing down it.</summary>
        private void Ruin(Vector3 low, Vector3 high)
        {
            Body(low, high, Stone, 0.07f, Smooth, 2, Moss);
            float h = high.y - low.y;
            Body(V(low.x - 0.03f, low.y, low.z - 0.03f), V(high.x + 0.03f, low.y + 0.35f, high.z + 0.03f), Old, 0.06f);
            if (h < 4) return;
            Band(low, high, 3.3f, 3.8f, Teal, 0.03f);
            Band(low, high, 3.2f, 3.3f, Gold, 0.05f);
            Band(low, high, 3.8f, 3.9f, Gold, 0.05f);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                if (wide < 2) continue;
                int count = Mathf.FloorToInt(wide / 1.1f);
                for (int i = 0; i < count; i++) S.Plate(V(m.x, low.y + 3.55f, m.z) + a * ((i + 0.5f) * wide / count - wide / 2) + o * 0.03f, o, Vector3.up, ArenaShape.Round(0.17f, i % 2 == 0 ? 4 : 12), 0.04f, Gold, null, false);
            }
            Vines(low, high, 4);
            // The top's crumbled, well out of reach.
            bool alongX = high.x - low.x > high.z - low.z;
            for (int i = 0; i < 4; i++)
            {
                float t = (i + Luck(0.1f, 0.9f)) / 4, up = Luck(0.3f, 1.2f), w = Luck(0.3f, 0.6f);
                var at = alongX ? V(Mathf.Lerp(low.x + 0.6f, high.x - 0.6f, t), high.y, (low.z + high.z) / 2) : V((low.x + high.x) / 2, high.y, Mathf.Lerp(low.z + 0.6f, high.z - 0.6f, t));
                S.Box(at - V(alongX ? w : 0.5f, 0.1f, alongX ? 0.5f : w), at + V(alongX ? w : 0.5f, up, alongX ? 0.5f : w), Stone, 0.1f, Smooth);
            }
        }

        private void Vines(Vector3 low, Vector3 high, int count)
        {
            foreach (var (m, o, a, wide) in Sides(low, high))
                for (int i = 0; i < count; i++)
                {
                    if (Luck() < 0.45f) continue;
                    var top = V(m.x, high.y, m.z) + a * Luck(-wide / 2 + 0.15f, wide / 2 - 0.15f);
                    float down = Luck(0.8f, Mathf.Max(1, Mathf.Min(4, high.y - low.y - 1)));
                    if (Inside(top + o * 0.1f - Vector3.up * 0.3f)) continue;
                    for (float y = 0; y < down; y += 0.26f) S.Ball(top - Vector3.up * y + a * (Mathf.Sin(y * 4 + i) * 0.07f) + o * 0.02f, V(0.13f, 0.17f, 0.13f) * (1 - 0.4f * y / down), Moss.Shade(Luck(0.8f, 1.25f)), 5, 3);
                }
        }

        /// <summary>A stone head that looks out on all four sides.</summary>
        private void Head(Vector3 low, Vector3 high)
        {
            float h = high.y - low.y;
            Body(low, V(high.x, low.y + 0.5f, high.z), Old, 0.08f);
            Body(V(low.x + 0.05f, low.y + 0.45f, low.z + 0.05f), V(high.x - 0.05f, high.y - 0.7f, high.z - 0.05f), Old.Shade(1.15f), 0.3f, Smooth, 2);
            Body(V(low.x, high.y - 0.8f, low.z), high, Stone, 0.12f, Gold, 2, Moss);
            Band(V(low.x, high.y - 0.8f, low.z), high, 0.25f, 0.5f, _face++ % 2 == 0 ? Teal : Rust);
            float face = Mathf.Min(h - 1.3f, 3.1f), foot = low.y + 0.5f + (h - 1.3f - face) / 2;
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                float w = Mathf.Min(wide, 3) * 0.5f;
                if (Hidden(V(m.x, foot + face / 2, m.z), o, a * w * 0.6f)) continue;
                void Part(float x, float y, float sx, float sy, float proud, Coat coat, float bevel = 0.04f) => S.Block(V(m.x, foot + y * face, m.z) + a * (x * w) - o * 0.05f, Abs(a) * (sx * w * 2) + Vector3.up * (sy * face) + Abs(o) * (0.1f + proud * 2), coat, bevel);
                Part(0, 0.8f, 0.86f, 0.12f, 0.08f, Smooth);
                Part(0, 0.56f, 0.2f, 0.4f, 0.09f, Smooth, 0.08f);
                foreach (int s in new[] { -1, 1 })
                {
                    Part(s * 0.46f, 0.63f, 0.28f, 0.14f, 0.02f, Ink);
                    Part(s * 0.46f, 0.63f, 0.15f, 0.08f, 0.05f, Lit);
                    Part(s * 0.9f, 0.5f, 0.1f, 0.6f, 0.05f, Gold);
                }
                Part(0, 0.24f, 0.62f, 0.17f, 0.06f, Smooth);
                Part(0, 0.24f, 0.5f, 0.07f, 0.08f, Ink);
                Shine(V(m.x, foot + 0.63f * face, m.z) + o * 0.9f, "4affd8", 0.9f, 4.5f);
            }
            if (high.y > 4) Vines(low, high, 3);
        }

        protected override void Around()
        {
            S.Ring(V(0, 3.112f, 0), Vector3.up, Vector3.forward, 2.3f, 2.6f, 0, Gold, 36);
            S.Ring(V(0, 3.11f, 0), Vector3.up, Vector3.forward, 1.2f, 1.9f, 0, Teal, 36);
            S.Ring(V(0, 3.114f, 0), Vector3.up, Vector3.forward, 0, 0.6f, 0, Lit, 20);
            foreach (int s in new[] { -1, 1 })
            {
                var team = s < 0 ? Blue : Red;
                Paint(s * 17.5f - 0.15f, -7.8f, s * 17.5f + 0.15f, 7.8f, 0, team);
                Paint(s * 21.2f - 0.12f, -4.9f, s * 21.2f + 0.12f, 4.9f, 3.1f, team);
                // Paved ways through the grass.
                for (float x = 9.2f; x < 17; x += 1.3f) for (int k = -1; k <= 1; k++) S.Box(V(s * x - 0.55f, -0.1f, k * 1.25f - 0.55f), V(s * x + 0.55f, 0.012f, k * 1.25f + 0.55f), Smooth.Shade(Luck(0.88f, 1.04f)), 0.01f);
                for (float z = 7.8f; z < 11.5f; z += 1.3f) for (int k = -1; k <= 1; k++) if (!Inside(V(k * 1.25f, 0.3f, s * z))) S.Box(V(k * 1.25f - 0.55f, -0.1f, s * z - 0.55f), V(k * 1.25f + 0.55f, 0.012f, s * z + 0.55f), Smooth.Shade(Luck(0.88f, 1.04f)), 0.01f);
                Shine(V(0, 1.6f, s * 5), "ffb050", 1.8f, 6);
                Shine(V(0, 1.6f, s * 1.5f), "ffb050", 1.8f, 6);
                Shine(V(s * -25, 2, s * 2), "ffb050", 1.6f, 6);
                foreach (float x in new[] { -1.34f, 1.34f }) Torch(V(x, 1.15f, s * 4.6f), V(-Mathf.Sign(x), 0, 0));
                // Under the galleries.
                foreach (float x in new[] { -9.5f, 9.5f }) { Torch(V(x, 1.7f, s * 20), Vector3.back * s); Shine(V(x, 1.9f, s * 19.3f), "ffb050", 1.3f, 5); }
            }
            // Tufts and flowers, flat enough to fight in.
            for (int i = 0; i < 420; i++)
            {
                var at = V(Luck(-26.5f, 26.5f), 0, Luck(-22.5f, 22.5f));
                float z = Mathf.Abs(at.z);
                if (z > 11.6f && z < 17.4f && Mathf.Abs(at.x) < 18.4f || Mathf.Abs(at.x) < 8.6f && z < 7.6f || z < 2 && Mathf.Abs(at.x) < 18 || Inside(at + V(0, 0.2f, 0))) continue;
                if (i % 4 == 0) S.Ball(at + V(0, 0.07f, 0), V(0.08f, 0.06f, 0.08f), new Coat(new[] { "ff7ab0", "ffe04a", "ffffff", "c77aff" }[i / 4 % 4], Grain.Plain, 0.2f, 0.1f), 6, 4);
                else for (int k = 0; k < 4; k++) { float a = k * 1.6f + i; S.Triangle(at + V(Mathf.Cos(a) * 0.1f, 0, Mathf.Sin(a) * 0.1f), at - V(Mathf.Cos(a) * 0.03f, 0, Mathf.Sin(a) * 0.03f), at + V(Mathf.Cos(a) * 0.2f, Luck(0.16f, 0.3f), Mathf.Sin(a) * 0.2f), Vector3.up, Grass.Shade(Luck(0.85f, 1.3f))); }
            }
            Beam(V(10, 26, -12), V(0, 3.1f, 0), 1.5f, 4.5f);
            Beam(V(-12, 24, 2), V(-19, 0, 10), 1.2f, 3);
            Beam(V(24, 24, -20), V(15, 0, -9), 1.2f, 3);
            Jungle();
        }

        private void Torch(Vector3 at, Vector3 o)
        {
            S.Tube(at, at + o * 0.08f + V(0, 0.28f, 0), 0.05f, 0.08f, Gold, 6);
            S.Ball(at + o * 0.08f + V(0, 0.4f, 0), V(0.09f, 0.16f, 0.09f), new Coat("ffa040", Grain.Plain, 0, 1), 7, 5);
        }

        private void Jungle()
        {
            // Lumps of rock on the walls' inside tops, then trees standing on ground level with them.
            Far.Quad(V(-190, 11.6f, -190), V(190, 11.6f, -190), V(190, 11.6f, -24), V(-190, 11.6f, -24), Vector3.up, Moss);
            Far.Quad(V(-190, 11.6f, 24), V(190, 11.6f, 24), V(190, 11.6f, 190), V(-190, 11.6f, 190), Vector3.up, Moss);
            Far.Quad(V(-190, 11.6f, -24), V(-28, 11.6f, -24), V(-28, 11.6f, 24), V(-190, 11.6f, 24), Vector3.up, Moss);
            Far.Quad(V(28, 11.6f, -24), V(190, 11.6f, -24), V(190, 11.6f, 24), V(28, 11.6f, 24), Vector3.up, Moss);
            for (int i = 0; i < 64; i++)
            {
                bool side = i % 2 == 0;
                float t = Luck(-1, 1);
                int s = i % 4 < 2 ? -1 : 1;
                var foot = side ? V(s * 28.2f, 9, t * 23) : V(t * 27, 9, s * 24.2f);
                Far.Spike(foot - V(0, Luck(0, 5), 0), foot + V(0, Luck(2.6f, 4.4f), 0), new[] { 0.9f, 1.3f, 1.1f, 0.4f }, i % 3 == 0 ? Moss : Cliff, Random, 7);
            }
            // Creepers down the walls.
            foreach (var box in Map.Boxes)
            {
                if (box.Look != "cliff") continue;
                Vector3 low = Low(box), high = High(box);
                foreach (var (m, o, a, wide) in Sides(low, high))
                    for (float t = -wide / 2; t < wide / 2; t += 1.5f)
                    {
                        var at = V(m.x, 11.6f, m.z) + a * (t + Luck(0, 1));
                        if (Mathf.Abs(at.x + o.x * 0.5f) > 27 || Mathf.Abs(at.z + o.z * 0.5f) > 23 || Inside(at + o * 0.3f)) continue;
                        float down = Luck(1, 7);
                        for (float y = 0; y < down; y += 0.5f) S.Ball(at - Vector3.up * y + a * (Mathf.Sin(y + t) * 0.2f), V(0.34f, 0.4f, 0.34f) * (1 - 0.5f * y / down), Moss.Shade(Luck(0.75f, 1.3f)), 5, 3);
                    }
            }
            for (int i = 0; i < 150; i++)
            {
                float a = i * 2.39996f, far = 36 + i * 0.62f;
                var at = V(Mathf.Cos(a) * far * 1.08f, 11.6f, Mathf.Sin(a) * far);
                if (Mathf.Abs(at.x) < 31 && Mathf.Abs(at.z) < 27) continue;
                if (i % 5 == 0) Palm(at, Luck(8, 13)); else Tree(at, Luck(9, 17) + far * 0.05f);
            }
            // Another temple standing over the trees, and hills.
            var back = V(-20, 11, 105);
            for (int i = 0; i < 7; i++)
            {
                float r = 24 - i * 3.1f;
                Far.Box(back + V(-r, i * 5, -r), back + V(r, i * 5 + 5, r), i % 2 == 0 ? Stone : Smooth, 0.4f, Gold, 100, null, Moss);
            }
            Far.Box(back + V(-3.4f, 0, -26), back + V(3.4f, 30, -20), Smooth, 0.3f);
            Far.Box(back + V(-4, 35, -4), back + V(4, 42, 4), Stone, 0.3f, Gold);
            Far.Box(back + V(-1.5f, 35, -4.4f), back + V(1.5f, 40, -3.9f), Lit, 0.1f);
            for (int i = 0; i < 16; i++)
            {
                float a = (i + Luck(-0.3f, 0.3f)) * Mathf.PI / 8, far = Luck(165, 215), wide = Luck(34, 60);
                var foot = V(Mathf.Cos(a) * far, 0, Mathf.Sin(a) * far);
                Far.Spike(foot, foot + V(0, Luck(50, 105), 0), new[] { wide, wide * 0.85f, wide * 0.55f, wide * 0.3f, wide * 0.08f }, new Coat(i % 2 == 0 ? "4f9a5a" : "5fa884", Grain.Rock), Random, 11, 0.14f);
            }
            for (int i = 0; i < 2; i++) // birds
            {
                var flock = Part(V(i * 10 - 5, 24 + i * 7, i * 8));
                flock.Spin = i == 0 ? 14 : -10;
                for (int k = 0; k < 4; k++)
                {
                    float a = k * 1.3f, far = 16 + k * 3;
                    Vector3 at = V(Mathf.Cos(a) * far, k, Mathf.Sin(a) * far), ahead = V(-Mathf.Sin(a), 0, Mathf.Cos(a)) * (i == 0 ? -1 : 1), side = Vector3.Cross(Vector3.up, ahead);
                    var coat = new Coat(k % 2 == 0 ? "e8403a" : "2f8fe8");
                    flock.Shape.Ball(at, V(0.2f, 0.18f, 0.2f) + Abs(ahead) * 0.35f, coat, 7, 5);
                    foreach (int s in new[] { -1, 1 })
                        foreach (var face in new[] { Vector3.up, Vector3.down }) flock.Shape.Triangle(at + ahead * 0.25f, at + side * (s * 1.3f) + V(0, 0.35f, 0) - ahead * 0.2f, at - ahead * 0.3f, face, k % 2 == 0 ? Gold : coat);
                }
            }
        }

        private void Tree(Vector3 foot, float tall)
        {
            var leaf = new Coat(new[] { "3f9a48", "5cb04a", "2f8a5a", "7ac04a" }[Random.Next(4)], Grain.Rock, 0.05f);
            var top = foot + V(Luck(-1.5f, 1.5f), tall, Luck(-1.5f, 1.5f));
            Far.Tube(foot - V(0, 1, 0), top, 0.75f, 0.4f, Bark, 7, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.7f + tall, r = i == 0 ? 0 : 2.6f, size = Luck(2.6f, 3.9f);
                var at = top + V(Mathf.Cos(a) * r, (i == 0 ? 1.4f : 0) + Luck(-0.6f, 0.6f), Mathf.Sin(a) * r);
                Far.Spike(at - V(0, size * 0.7f, 0), at + V(0, size * 0.8f, 0), new[] { size * 0.45f, size, size * 1.02f, size * 0.5f }, leaf.Shade(Luck(0.85f, 1.2f)), Random, 8, 0.14f);
            }
        }

        private void Palm(Vector3 foot, float tall)
        {
            var lean = V(Luck(-2.5f, 2.5f), 0, Luck(-2.5f, 2.5f));
            Vector3 On(float t) => foot + Vector3.up * (tall * t) + lean * (t * t);
            for (int i = 0; i < 5; i++) Far.Tube(On(i / 5f) - V(0, i == 0 ? 1 : 0, 0), On((i + 1) / 5f), 0.42f - i * 0.04f, 0.38f - i * 0.04f, i % 2 == 0 ? Bark : Bark.Shade(1.15f), 7, false);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.7f;
                Vector3 way = V(Mathf.Cos(a), 0, Mathf.Sin(a)), side = V(-way.z, 0, way.x), at = On(1);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 P(float t) => at + way * (t * 4.6f) + Vector3.up * (1.5f * t - 3.4f * t * t);
                    float w = 0.55f * (1 - k / 4.4f), x = 0.55f * (1 - (k + 1) / 4.4f);
                    foreach (var face in new[] { Vector3.up, Vector3.down }) Far.Quad(P(k / 4f) - side * w, P((k + 1) / 4f) - side * x, P((k + 1) / 4f) + side * x, P(k / 4f) + side * w, face, Grass.Shade(i % 2 == 0 ? 0.85f : 1.05f));
                }
            }
        }
    }
}
