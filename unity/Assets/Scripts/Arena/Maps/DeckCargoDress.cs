using UnityEngine;

namespace FootRace
{
    /// <summary>The deck of a container ship under a high sun, with a harbour going by.</summary>
    public sealed class DeckCargoDress : ArenaDress
    {
        private static readonly Coat Deck = new Coat("3f9a86", Grain.Plate, 0.35f), Hull = new Coat("c8433a", Grain.Plain, 0.35f), White = new Coat("f6f1e4", Grain.Plain, 0.35f), Navy = new Coat("2a4a8a", Grain.Plain, 0.35f), Upper = new Coat("4aa892", Grain.Plate, 0.35f);
        private const float SeaAt = -9.8f;

        public DeckCargoDress(ArenaMap map) : base(map)
        {
            var l = Light;
            (l.Sun, l.SunPower, l.SunWay) = ("fff0d2", 1.75f, new Vector3(0.42f, 0.78f, 0.36f));
            (l.Above, l.Around, l.Below, l.Bright) = ("9cc4f2", "a9bfd0", "5f8f98", 0.72f);
            (l.Haze, l.HazeFrom, l.HazeTo) = ("8ac6ea", 90, 380);
            (l.Top, l.Under, l.Cloud, l.Clouds) = ("2b7fd8", "6fb2cc", "ffffff", 0.5f);
            (l.Disc, l.DiscPower, l.DiscSize) = ("fff0c0", 1.05f, 0.05f);
            (l.Mist, l.MistFrom, l.MistDeep) = ("1d8c96", -8, 14);
        }

        protected override void Dress(ArenaBox b, Vector3 low, Vector3 high)
        {
            switch (b.Look)
            {
                case "floor":
                    Body(low, high, Hull, 0.08f, White, 1.8f, Deck);
                    Band(low, high, 2.3f, 2.75f, White);
                    break;
                case "deck":
                    Body(low, high, White, 0.05f, null, 1.8f, Upper);
                    Band(low, high, 0.05f, 0.35f, Tape);
                    break;
                case "bridge": House(low, high); break;
                case "house": Body(low, high, White, 0.05f, null, 2); break;
                case "pillar": Pillar(low, high, White, Tape); break;
                case "stairs": Step(low, high, Navy, Yellow); break;
                case "rail": Barrier(low, high, White, Navy, Red); break;
                case "hatch": Crate(low, high, new Coat("e8dfcf", Grain.Ribs, 0.3f), Navy, 0.12f, false); break;
                case "crate": Crate(low, high, new Coat("d79b5c", Grain.Planks, 0.1f), new Coat("8f5a32"), 0.16f); break;
                case "run": RunWall(low, high); break;
                default: Containers(low, high, b.Look); break;
            }
        }

        /// <summary>One container, or a stack of them if it's that high.</summary>
        private void Containers(Vector3 low, Vector3 high, string look)
        {
            int layers = Mathf.Max(1, Mathf.RoundToInt((high.y - low.y) / 2.6f));
            var colours = new[] { "2f7fe0", "e8483c", "3fae5a", "f2b32c", "f07a28" };
            int first = look.EndsWith("blue") ? 0 : look.EndsWith("red") ? 1 : look.EndsWith("green") ? 2 : look.EndsWith("yellow") ? 3 : 4;
            for (int i = 0; i < layers; i++)
            {
                Vector3 a = V(low.x, low.y + 2.6f * i, low.z), c = V(high.x, i == layers - 1 ? high.y : low.y + 2.6f * (i + 1), high.z);
                var coat = new Coat(colours[(first + i * 3) % 5], Grain.Ribs, 0.35f);
                var inset = Vector3.one * 0.045f;
                Body(a + inset, c - inset, coat, 0.01f, null, 2.4f);
                var frame = coat.Shade(0.72f);
                frame.Grain = Grain.Plain;
                Frame(a, c, frame, 0.15f);
                float x = (a.x + c.x) / 2, wide = c.x - a.x;
                foreach (int s in new[] { -1, 1 }) // doors
                {
                    float z = s < 0 ? a.z + 0.03f : c.z - 0.03f;
                    if (Hidden(V(x, (a.y + c.y) / 2, z), Vector3.forward * s, V(wide * 0.3f, 0.5f, 0))) continue;
                    var plain = coat;
                    plain.Grain = Grain.Plain;
                    S.Block(V(x, (a.y + c.y) / 2, z), V(wide - 0.36f, 2.2f, 0.05f), plain, 0.02f);
                    for (int k = -3; k <= 3; k += 2) S.Tube(V(x + k * wide * 0.11f, a.y + 0.2f, z + s * 0.03f), V(x + k * wide * 0.11f, c.y - 0.2f, z + s * 0.03f), 0.035f, 0.035f, Steel, 6);
                    S.Block(V(x, (a.y + c.y) / 2, z), V(0.05f, 2.2f, 0.07f), Ink, 0);
                }
                // A painted badge on the long sides.
                foreach (int s in new[] { -1, 1 })
                {
                    float px = s < 0 ? a.x + 0.035f : c.x - 0.035f, z = (a.z + c.z) / 2;
                    if (Hidden(V(px, (a.y + c.y) / 2, z), Vector3.right * s, V(0, 0.8f, 1))) continue;
                    S.Plate(V(px, (a.y + c.y) / 2, z), Vector3.right * s, Vector3.up, ArenaShape.Gear(0.85f, 8, 0.2f), 0.02f, Cream, null, false);
                    S.Plate(V(px + s * 0.01f, (a.y + c.y) / 2, z), Vector3.right * s, Vector3.up, ArenaShape.Round(0.42f, 14), 0.02f, plainOf(coat), null, false);
                }
            }
            Coat plainOf(Coat c) { c.Grain = Grain.Plain; return c; }
        }

        /// <summary>The front of the ship's house, with a row of windows and a wheelhouse on top.</summary>
        private void House(Vector3 low, Vector3 high)
        {
            float s = Mathf.Sign(low.z), face = s > 0 ? low.z : high.z;
            var outward = Vector3.back * s;
            var team = s > 0 ? Red : Blue;
            Body(low, high, White, 0.04f, null, 2);
            for (int i = -3; i <= 3; i++)
            {
                S.Tube(V(i * 2.5f, 5, face), V(i * 2.5f, 5, face) + outward * 0.06f, 0.46f, 0.46f, Navy, 16);
                S.Tube(V(i * 2.5f, 5, face), V(i * 2.5f, 5, face) + outward * 0.08f, 0.33f, 0.33f, new Coat("9fe6ff", Grain.Plain, 0.8f, 0.3f), 14);
            }
            S.Box(V(-9.4f, 5.75f, Mathf.Min(face, face + outward.z * 0.06f)), V(9.4f, 6.15f, Mathf.Max(face, face + outward.z * 0.06f)), team, 0.02f);
            foreach (float x in new[] { -6.5f, 6.5f }) { S.Block(V(x, 2.34f, 19.3f * s), V(1.4f, 0.1f, 0.6f), new Coat("fff0c8", Grain.Plain, 0, 1), 0.03f); Shine(V(x, 2, 19.2f * s), "ffe6b8", 1.5f, 6); }
            if (s < 0) { Prow(); return; }
            // The bridge.
            Far.Box(V(-8.6f, 6.4f, 21.4f), V(8.6f, 9.4f, 30), White, 0.15f, null, 4);
            Far.Box(V(-10.5f, 9.4f, 20.8f), V(10.5f, 9.8f, 30.6f), Navy, 0.1f);
            Far.Box(V(-7.6f, 9.8f, 22), V(7.6f, 12.8f, 29), White, 0.2f, null, 4);
            Far.Box(V(-7.7f, 10.6f, 21.9f), V(7.7f, 12, 29.1f), new Coat("1d3a5c", Grain.Plain, 0.9f), 0.05f);
            for (int i = -3; i <= 3; i++) Far.Box(V(i * 2.2f - 0.12f, 10.5f, 21.8f), V(i * 2.2f + 0.12f, 12.1f, 21.95f), White, 0.02f);
            Far.Box(V(-8.2f, 12.8f, 21.4f), V(8.2f, 13.2f, 29.6f), team, 0.12f);
            foreach (int k in new[] { -1, 1 })
            {
                Far.Tube(V(k * 4, 13.2f, 27), V(k * 4, 19, 27.6f), 1.5f, 1.3f, Red, 16);
                Far.Tube(V(k * 4, 17, 27.4f), V(k * 4, 18, 27.5f), 1.42f, 1.38f, White, 16);
            }
            Far.Tube(V(0, 13.2f, 24), V(0, 22, 24), 0.2f, 0.12f, White, 8);
            var radar = Part(V(0, 18.5f, 24));
            radar.Spin = 70;
            radar.Shape.Block(Vector3.zero, V(4.6f, 0.5f, 0.4f), White, 0.1f, Red);
        }

        private void Prow()
        {
            // The front of the ship, beyond the far house.
            Coat deck = Upper;
            Far.Box(V(-9.5f, 2, -34), V(9.5f, 2.4f, -22), deck, 0.1f, White, 4);
            for (int i = 0; i < 6; i++)
            {
                float t = i / 6f, u = (i + 1) / 6f, a = 9.5f * Mathf.Sqrt(1 - t * t), b = 9.5f * Mathf.Sqrt(1 - u * u);
                Far.Quad(V(-a, 2.4f, -34 - t * 16), V(a, 2.4f, -34 - t * 16), V(b, 2.4f, -34 - u * 16), V(-b, 2.4f, -34 - u * 16), Vector3.up, deck);
                foreach (int s in new[] { -1, 1 })
                {
                    var outward = V(s, 0, -t);
                    Far.Quad(V(s * a, 3.5f, -34 - t * 16), V(s * b, 3.5f, -34 - u * 16), V(s * b * 0.8f, SeaAt - 1, -34 - u * 12), V(s * a * 0.8f, SeaAt - 1, -34 - t * 12), outward, Hull);
                    Far.Quad(V(s * a, 3.5f, -34 - t * 16), V(s * b, 3.5f, -34 - u * 16), V(s * b, 2.4f, -34 - u * 16), V(s * a, 2.4f, -34 - t * 16), -outward, White);
                }
            }
            Far.Tube(V(0, 2.4f, -40), V(0, 15, -40), 0.4f, 0.25f, White, 10);
            Far.Box(V(-3, 11, -40.2f), V(3, 11.4f, -39.8f), White, 0.05f);
            foreach (int s in new[] { -1, 1 }) Far.Tube(V(s * 3, 2.4f, -30), V(s * 3, 4, -30), 0.8f, 0.8f, Yellow, 12);
        }

        protected override void Around()
        {
            // Lines on the deck.
            Paint(-9.2f, -0.1f, -3, 0.1f, 0, Cream);
            Paint(3, -0.1f, 9.2f, 0.1f, 0, Cream);
            foreach (int s in new[] { -1, 1 })
            {
                var team = s > 0 ? Red : Blue;
                Paint(-9.2f, s * 16.4f - 0.15f, 9.2f, s * 16.4f + 0.15f, 0, team);
                Paint(s * 9.05f - 0.2f, -20.8f, s * 9.05f + 0.2f, 20.8f, 0, Tape);
                S.Ring(V(s * 5, 0.008f, s * 5.2f), Vector3.up, Vector3.forward, 1.2f, 1.45f, 0, Cream, 28);
                // Arms that hold the lashing walls out over the water.
                foreach (float z in new[] { -4.5f, 4.5f }) S.Tube(V(s * 9.4f, -1.5f, z), V(s * 11, -1.5f, z), 0.16f, 0.16f, Yellow, 8);
            }
            S.Ring(V(0, 2.612f, 0), Vector3.up, Vector3.forward, 1.6f, 1.9f, 0, Yellow, 28);

            // The hull down to the water, under the deck.
            Far.Box(V(-9.45f, SeaAt - 3, -34), V(9.45f, -3, 34), Hull, 0.05f, null, 5);
            Far.Box(V(-9.5f, SeaAt - 1, -34), V(9.5f, SeaAt + 1.2f, 34), Ink, 0.02f);
            Far.Box(V(-9.5f, -3, 22), V(9.5f, 2.2f, 34), Hull, 0.1f, White);
            // More cargo behind the bridge.
            for (int x = -1; x <= 1; x++) Far.Box(V(x * 5.6f - 2.6f, 2.2f, 30.8f), V(x * 5.6f + 2.6f, 7.4f, 33.8f), new Coat(new[] { "2f7fe0", "f2b32c", "3fae5a" }[x + 1], Grain.Ribs, 0.3f), 0.08f);

            Pool(Sea, 420, SeaAt, 14, (x, z) => 0, false);
            Wake();
            Harbour();
            Gulls();
        }

        /// <summary>Foam down both sides of the ship, on water with smaller squares.</summary>
        private void Wake()
        {
            for (float z = -56; z < 60; z += 3)
                foreach (int s in new[] { -1, 1 })
                {
                    float near = z < -34 ? Mathf.Lerp(9.5f, 0.5f, (-34 - z) / 22) : 9.2f, wide = 3 + Mathf.Max(0, z + 40) * 0.08f, next = z + 3 < -34 ? Mathf.Lerp(9.5f, 0.5f, (-37 - z) / 22) : 9.2f, wider = wide + 0.24f;
                    int n = Sea.Points.Count;
                    foreach (var (x, y, foam) in new[] { (near, z, 0.75f), (next, z + 3, 0.75f), (next + wider, z + 3, 0f), (near + wide, z, 0f) })
                    {
                        Sea.Points.Add(V(s * x, SeaAt + 0.45f, y));
                        Sea.Normals.Add(Vector3.up);
                        Sea.Colours.Add(default);
                        Sea.Spots.Add(new Vector4(0, 1 - foam, 0, 0));
                        Sea.Lights.Add(default);
                    }
                    foreach (int k in s > 0 ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 }) Sea.Corners.Add(n + k);
                }
        }

        private void Harbour()
        {
            Coat stone = new Coat("b9b2a4", Grain.Concrete), sand = new Coat("e8cf9a", Grain.Rock), green = new Coat("5cb85a", Grain.Rock);
            // The quay on one side: stacks, cranes and sheds.
            Far.Box(V(44, SeaAt - 3, -150), V(130, -5, 170), stone, 0.3f, Tape, 20);
            for (int i = 0; i < 46; i++)
            {
                float z = Luck(-140, 160), x = Luck(58, 100);
                int high = Random.Next(1, 5);
                for (int k = 0; k < high; k++) Far.Box(V(x, -5 + k * 2.6f, z), V(x + 12, -5 + (k + 1) * 2.6f - 0.05f, z + 2.5f), new Coat(new[] { "2f7fe0", "e8483c", "3fae5a", "f2b32c", "f07a28", "8a5ad0" }[Random.Next(6)], Grain.Ribs, 0.3f), 0.05f, null, 100);
            }
            foreach (float z in new[] { -78f, -22, 34, 92 }) QuayCrane(V(48, -5, z), z < 0 ? Navy : Red);
            for (float z = -130; z < 160; z += 42) { Far.Box(V(108, -5, z), V(128, 7, z + 34), new Coat("e6e0d2", Grain.Ribs), 0.3f); Far.Box(V(107, 7, z - 1), V(129, 8, z + 35), Navy, 0.3f); }
            // Hills with houses behind it, and islands on the other side.
            for (int i = 0; i < 13; i++) Hill(V(150 + Luck(0, 60), SeaAt - 2, -190 + i * 32), Luck(34, 60), Luck(26, 58), green);
            foreach (var (x, z, r, h) in new[] { (-120f, -70f, 26f, 17f), (-150f, 40f, 40f, 34f), (-105f, 105f, 18f, 12f), (-190f, -160f, 60f, 44f), (-60f, -210f, 30f, 20f), (20f, -260f, 52f, 40f), (-40f, 230f, 50f, 36f) })
            {
                Far.Tube(V(x, SeaAt - 2, z), V(x, SeaAt + 1.4f, z), r * 1.12f, r, sand, 18);
                Hill(V(x, SeaAt, z), r * 0.92f, h, green);
            }
            // A lighthouse, for something to steer by.
            var rock = V(-74, SeaAt, -34);
            Far.Spike(rock - V(0, 3, 0), rock + V(0, 4, 0), new[] { 13f, 10, 8, 5.5f }, new Coat("8f8a94", Grain.Rock), Random, 10);
            for (int i = 0; i < 5; i++) Far.Tube(rock + V(0, 3 + i * 4, 0), rock + V(0, 7 + i * 4, 0), 3 - i * 0.22f, 2.78f - i * 0.22f, i % 2 == 0 ? White : Red, 16, false);
            Far.Tube(rock + V(0, 23, 0), rock + V(0, 23.6f, 0), 2.7f, 2.7f, Navy, 16);
            Far.Tube(rock + V(0, 23.6f, 0), rock + V(0, 26, 0), 1.4f, 1.4f, new Coat("fff2b0", Grain.Plain, 0.5f, 1), 12);
            Far.Tube(rock + V(0, 26, 0), rock + V(0, 28, 0), 2, 0.1f, Red, 14);
        }

        private void Hill(Vector3 foot, float wide, float high, Coat coat) =>
            Far.Spike(foot, foot + V(Luck(-6, 6), high, Luck(-6, 6)), new[] { wide, wide * 0.86f, wide * 0.62f, wide * 0.34f, wide * 0.05f }, coat, Random, 11, 0.14f);

        private void QuayCrane(Vector3 foot, Coat coat)
        {
            foreach (float x in new[] { 0f, 14 })
                foreach (float z in new[] { -7f, 7 }) Far.Box(foot + V(x - 0.8f, 0, z - 0.8f), foot + V(x + 0.8f, 34, z + 0.8f), coat, 0.1f);
            foreach (float z in new[] { -7f, 7 }) Far.Box(foot + V(-0.6f, 15, z - 0.6f), foot + V(14.6f, 16.6f, z + 0.6f), coat, 0.1f);
            foreach (float x in new[] { 0f, 14 }) foreach (float y in new[] { 15f, 32 }) Far.Box(foot + V(x - 0.6f, y, -7), foot + V(x + 0.6f, y + 1.6f, 7), coat, 0.1f);
            foreach (float z in new[] { -2f, 2 }) Far.Box(foot + V(-30, 33.6f, z - 0.5f), foot + V(26, 35.2f, z + 0.5f), coat, 0.1f);
            Far.Box(foot + V(12, 35, -3), foot + V(20, 39, 3), White, 0.2f);
            Far.Tube(foot + V(4, 34, 0), foot + V(4, 48, 0), 0.8f, 0.4f, coat, 6);
            Far.Tube(foot + V(4, 47.5f, 0), foot + V(-28, 35, 0), 0.18f, 0.18f, Ink, 4, false);
            Far.Tube(foot + V(4, 47.5f, 0), foot + V(24, 35, 0), 0.18f, 0.18f, Ink, 4, false);
            Far.Box(foot + V(-18, 31, -2.4f), foot + V(-14, 33.6f, 2.4f), Yellow, 0.2f);
            foreach (int s in new[] { -1, 1 }) Far.Tube(foot + V(-16, 31, s * 1.6f), foot + V(-16, 12, s * 1.6f), 0.08f, 0.08f, Ink, 4, false);
            Far.Box(foot + V(-17.3f, 9.4f, -3), foot + V(-14.7f, 12, 3), new Coat("f07a28", Grain.Ribs, 0.3f), 0.08f);
        }

        private void Gulls()
        {
            for (int i = 0; i < 2; i++)
            {
                var flock = Part(V(i == 0 ? -6 : 14, 15 + i * 6, i * 8 - 6));
                flock.Spin = i == 0 ? 16 : -11;
                for (int k = 0; k < 4; k++)
                {
                    float a = k * 1.4f + i, far = 15 + k * 4;
                    var at = V(Mathf.Cos(a) * far, k * 1.3f, Mathf.Sin(a) * far);
                    var ahead = V(-Mathf.Sin(a), 0, Mathf.Cos(a)) * (i == 0 ? -1 : 1);
                    var side = Vector3.Cross(Vector3.up, ahead);
                    flock.Shape.Ball(at, V(0.22f, 0.2f, 0.22f) + Abs(ahead) * 0.35f, White, 7, 5);
                    foreach (int s in new[] { -1, 1 })
                        foreach (var face in new[] { Vector3.up, Vector3.down })
                        {
                            Vector3 elbow = at + side * (s * 0.8f) + V(0, 0.38f, 0), tip = at + side * (s * 1.7f) + V(0, 0.12f, 0) - ahead * 0.35f;
                            flock.Shape.Quad(at + ahead * 0.24f, elbow + ahead * 0.16f, elbow - ahead * 0.2f, at - ahead * 0.24f, face, White);
                            flock.Shape.Triangle(elbow + ahead * 0.16f, tip, elbow - ahead * 0.2f, face, new Coat("8a93a4"));
                        }
                }
            }
        }
    }
}
