using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>A cavern lit by what grows in it: violet rock, glowing crystals, and a bright lake far below.</summary>
    public sealed class CrystalHollowDress : ArenaDress
    {
        private static readonly Coat Rock = new Coat("6f6a9c", Grain.Rock, 0.1f), Dark = new Coat("4a4474", Grain.Rock, 0.1f), Moss = new Coat("4c93a0", Grain.Rock, 0.15f), Plank = new Coat("b98256", Grain.Planks, 0.1f), Rope = new Coat("e6c78a");
        private const string Cyan = "35e0f0", Violet = "a45cff", Pink = "ff5cc0";
        private const float LakeAt = -17;

        public CrystalHollowDress(ArenaMap map) : base(map)
        {
            var l = Light;
            (l.Sun, l.SunPower, l.SunWay) = ("b9d4ff", 0.95f, new Vector3(0.3f, 0.9f, 0.25f));
            (l.Above, l.Around, l.Below, l.Bright) = ("6a78d8", "6a5ab8", "2f9ab0", 0.6f);
            (l.Haze, l.HazeFrom, l.HazeTo) = ("2a2560", 28, 170);
            (l.Top, l.Under, l.Mist, l.MistFrom, l.MistDeep) = ("7f9ae8", "123a5c", "1a7f9c", -3, 17);
            (l.Under_, l.UnderPower, l.UnderFrom, l.UnderReach) = ("2fc8e0", 0.4f, -4, 5);
            (l.Motes, l.MotesPower) = ("6ae8ff", 0.8f);
            (l.Beams, l.BeamsPower) = ("8fb4ff", 0.3f);
            (l.SeaDeep, l.SeaCrest, l.SeaSky, l.SeaFoam, l.SeaGlow, l.Glitter) = ("0c5a78", "2fd8e0", "5a6ad8", "b0fff6", 0.4f, 0.6f);
        }

        protected override void Dress(ArenaBox b, Vector3 low, Vector3 high)
        {
            switch (b.Look)
            {
                case "rock":
                    if (high.y - low.y > 5) Island(low, high);
                    else Body(low, high, Dark, 0.14f, Moss, 1.6f, Rock);
                    break;
                case "bridge": Bridge(low, high); break;
                case "stairs": Step(low, high, Dark, Moss.Shade(1.25f)); break;
                case "boulder": Body(low, high, Rock.Shade(1.12f), Mathf.Min(0.16f, (high.x - low.x) * 0.3f), Moss, 1.6f); break;
                case "run": RunWall(low, high); break;
                default: Crystal(low, high, b.Look.EndsWith("cyan") ? Cyan : b.Look.EndsWith("pink") ? Pink : Violet); break;
            }
        }

        /// <summary>A flat top with the rock narrowing below it, down into the glow.</summary>
        private void Island(Vector3 low, Vector3 high)
        {
            Body(V(low.x, high.y - 1.2f, low.z), high, Dark, 0.12f, Moss, 1.6f, Rock);
            var m = (low + high) / 2;
            Vector3 half = (high - low) / 2, was = half;
            float y = high.y - 1.15f;
            const int around = 28;
            float[] wander = new float[around];
            for (int i = 0; i < around; i++) wander[i] = 1;
            for (int ring = 0; ring < 5; ring++)
            {
                float deep = ring == 0 ? 0.5f : 4.2f, next = y - deep, shrink = ring == 0 ? 0.985f : ring == 4 ? 0.55f : 0.82f;
                var now = new float[around];
                for (int i = 0; i < around; i++) now[i] = wander[i] * (ring == 0 ? 0.985f : shrink * Luck(0.9f, 1.08f));
                for (int i = 0; i < around; i++)
                {
                    int j = (i + 1) % around;
                    Vector3 On(int k, float size, float up)
                    {
                        float t = (k + 0.5f) / around * 4;
                        int side = (int)t;
                        float s = (t - side) * 2 - 1;
                        var p = side == 0 ? V(s, 0, 1) : side == 1 ? V(1, 0, -s) : side == 2 ? V(-s, 0, -1) : V(-1, 0, s);
                        return V(m.x + p.x * half.x * size, up, m.z + p.z * half.z * size);
                    }
                    Vector3 a = On(i, wander[i], y), b = On(j, wander[j], y), c = On(j, now[j], next), d = On(i, now[i], next), outward = (a + b) / 2 - V(m.x, y, m.z);
                    Far.Triangle(a, b, c, outward, Dark.Shade(Luck(0.85f, 1.15f)));
                    Far.Triangle(a, c, d, outward, Dark.Shade(Luck(0.85f, 1.15f)));
                }
                wander = now;
                y = next;
            }
            // Crystals growing out from under the edge.
            for (int i = 0; i < 7; i++)
            {
                bool alongX = Luck() < 0.5f;
                int s = Luck() < 0.5f ? -1 : 1;
                var at = alongX ? V(m.x + Luck(-0.8f, 0.8f) * half.x, high.y - Luck(1.4f, 3.2f), m.z + s * half.z * 0.92f) : V(m.x + s * half.x * 0.92f, high.y - Luck(1.4f, 3.2f), m.z + Luck(-0.8f, 0.8f) * half.z);
                var way = (alongX ? V(Luck(-0.5f, 0.5f), Luck(-0.9f, 0.1f), s) : V(s, Luck(-0.9f, 0.1f), Luck(-0.5f, 0.5f))).normalized;
                string hex = new[] { Cyan, Violet, Pink }[Random.Next(3)];
                Shard(Far, at, way, Luck(0.9f, 2), Luck(0.18f, 0.36f), hex, 0.7f);
            }
        }

        private void Bridge(Vector3 low, Vector3 high)
        {
            bool alongX = high.x - low.x > high.z - low.z;
            float length = alongX ? high.x - low.x : high.z - low.z;
            int boards = Mathf.Max(2, Mathf.RoundToInt(length / 0.42f));
            for (int i = 0; i < boards; i++)
            {
                float a = length * i / boards + 0.015f, b = length * (i + 1) / boards - 0.015f;
                var coat = Plank.Shade(Luck(0.82f, 1.12f));
                S.Box(alongX ? V(low.x + a, high.y - 0.12f, low.z) : V(low.x, high.y - 0.12f, low.z + a), alongX ? V(low.x + b, high.y, high.z) : V(high.x, high.y, low.z + b), coat, 0.025f);
            }
            foreach (float t in new[] { 0.12f, 0.88f }) // the timbers under them
            {
                Vector3 p = alongX ? V(low.x, low.y, Mathf.Lerp(low.z, high.z, t) - 0.12f) : V(Mathf.Lerp(low.x, high.x, t) - 0.12f, low.y, low.z), q = alongX ? V(high.x, high.y - 0.11f, p.z + 0.24f) : V(p.x + 0.24f, high.y - 0.11f, high.z);
                S.Box(p, q, Plank.Shade(0.6f), 0.03f, null, 2);
            }
        }

        /// <summary>A block of crystal that fills its box, with facets, and smaller ones leaning out of the ground round its foot.</summary>
        private void Crystal(Vector3 low, Vector3 high, string hex)
        {
            var coat = new Coat(hex, Grain.Crystal, 0.8f, 0.34f).Shade(hex == Cyan ? 0.72f : 1);
            var m = (low + high) / 2;
            S.Box(low - V(0, Mathf.Min(high.x - low.x, high.z - low.z) * 0.24f, 0), high, coat, Mathf.Min(high.x - low.x, high.z - low.z) * 0.24f, coat.Shade(1.15f), 100);
            foreach (int s in new[] { -1, 1 }) Shine(V(m.x + s * ((high.x - low.x) / 2 + 0.8f), low.y + 1.3f, m.z), hex, 2.1f, 7.5f);
            foreach (int s in new[] { -1, 1 }) Shine(V(m.x, low.y + 1.3f, m.z + s * ((high.z - low.z) / 2 + 0.8f)), hex, 2.1f, 7.5f);
            for (int i = 0; i < 6; i++) // no higher than an ankle where they stick out
            {
                float a = Luck(0, 6.28f);
                var way = V(Mathf.Cos(a), 0, Mathf.Sin(a));
                var foot = V(m.x + Mathf.Clamp(way.x * 3, -1, 1) * (high.x - low.x) / 2, low.y - 0.04f, m.z + Mathf.Clamp(way.z * 3, -1, 1) * (high.z - low.z) / 2);
                Shard(S, foot, (way + Vector3.up * 1.1f).normalized, Luck(0.2f, 0.34f), 0.09f, hex, 0.6f);
            }
        }

        private void Shard(ArenaShape shape, Vector3 foot, Vector3 way, float length, float wide, string hex, float glow)
        {
            var coat = new Coat(hex, Grain.Crystal, 0.8f, glow);
            shape.Spike(foot - way * wide, foot + way * length, new[] { wide * 0.9f, wide, wide * 0.92f, 0.01f }, coat, Random, 6, 0.04f);
        }

        protected override void Around()
        {
            S.Ring(V(0, 1.13f, 0), Vector3.up, Vector3.forward, 3, 3.2f, 0, new Coat(Cyan, Grain.Plain, 0, 0.5f), 36);
            foreach (int s in new[] { -1, 1 })
            {
                var team = s < 0 ? new Coat("3a7bff", Grain.Plain, 0, 0.45f) : new Coat("f0403a", Grain.Plain, 0, 0.45f);
                foreach (float z in new[] { -7f, 6 }) S.Ring(V(s * 15.6f, 0.008f, z), Vector3.up, Vector3.forward, 1, 1.2f, 0, team, 24);
                // Lanterns on posts just past the outer edge.
                foreach (float z in new[] { -11f, -3.5f, 4.5f, 12 })
                {
                    S.Tube(V(s * 22.3f, -0.8f, z), V(s * 22.3f, 2.7f, z), 0.1f, 0.08f, Plank.Shade(0.7f), 7);
                    S.Tube(V(s * 22.3f, 2.6f, z), V(s * 21.8f, 2.9f, z), 0.06f, 0.06f, Plank.Shade(0.7f), 6);
                    S.Block(V(s * 21.8f, 2.6f, z), V(0.34f, 0.46f, 0.34f), new Coat(s < 0 ? "8fb8ff" : "ff9a80", Grain.Plain, 0, 1), 0.06f, Ink);
                    Shine(V(s * 21.4f, 2.4f, z), s < 0 ? "6a9cff" : "ff7a5a", 1.8f, 7.5f);
                }
            }
            Shine(V(0, 5, 14), "8fa0ff", 1.4f, 11);
            // Rope rails outside the bridges.
            foreach (var (a, b) in new[] { (V(-10, 0, 1.5f), V(-7.1f, 0, 1.5f)), (V(-10, 0, -1.5f), V(-7.1f, 0, -1.5f)), (V(7.1f, 0, 1.5f), V(10, 0, 1.5f)), (V(7.1f, 0, -1.5f), V(10, 0, -1.5f)), (V(1.5f, 0, -11), V(1.5f, 0, -7.1f)), (V(-1.5f, 0, -11), V(-1.5f, 0, -7.1f)) })
            {
                S.Tube(a - V(0, 0.4f, 0), a + V(0, 0.25f, 0), 0.07f, 0.06f, Plank.Shade(0.6f), 6);
                S.Tube(b - V(0, 0.4f, 0), b + V(0, 0.25f, 0), 0.07f, 0.06f, Plank.Shade(0.6f), 6);
                S.Pipe(0.025f, Rope, 5, a + V(0, 0.2f, 0), (a + b) / 2 + V(0, 0.08f, 0), b + V(0, 0.2f, 0));
            }

            Cavern();
            Pool(Sea, 80, LakeAt, 8, (x, z) => Mathf.Clamp01((Mathf.Sqrt(x * x + z * z) - 44) / 14) * 0.35f, false);
            Shine(V(0, LakeAt + 5, 0), Cyan, 1.4f, 46);

            // Bits of crystal floating over the lake.
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.57f + 0.6f;
                var part = Part(V(Mathf.Cos(a) * 29, 5 + i * 2.2f, Mathf.Sin(a) * 27));
                (part.Spin, part.Goes, part.Every, part.Phase) = (i % 2 == 0 ? 14 : -10, Vector3.up * 1.2f, 9 + i, i * 0.3f);
                string hex = new[] { Cyan, Violet, Pink }[i % 3];
                Shard(part.Shape, Vector3.zero, Vector3.up, 2.6f, 0.9f, hex, 0.8f);
                Shard(part.Shape, Vector3.zero, Vector3.down, 1.8f, 0.9f, hex, 0.8f);
                Shard(part.Shape, V(1.6f, 0.4f, 0), V(0.3f, 1, 0).normalized, 1, 0.35f, hex, 0.8f);
            }
        }

        private Vector3 Shell(float around, float up)
        {
            // up goes from 0 at the lake to 1 at the top of the roof.
            float a = around * Mathf.PI * 2, tilt = up * Mathf.PI * 0.5f, wide = Mathf.Pow(Mathf.Cos(tilt), 0.55f), high = Mathf.Pow(Mathf.Sin(tilt), 0.85f);
            float c = Mathf.Cos(a), s = Mathf.Sin(a), bulge = Noise(c * 3 + 9, s * 3 + up * 5 + 9) - 0.5f, small = Noise(c * 11 + 30, s * 11 + up * 13 + 30) - 0.5f;
            float r = (50 + bulge * 20 + small * 7) * wide + 0.5f, ledge = Mathf.Abs(Mathf.Repeat(high * 5 + bulge, 1) - 0.5f) * 5;
            return V(c * (r + ledge * wide) * 1.06f, LakeAt - 2 + high * (47 + bulge * 9), s * (r + ledge * wide) * 0.92f);
        }

        private void Cavern()
        {
            const int around = 56, up = 15;
            for (int i = 0; i < around; i++)
                for (int k = 0; k < up; k++)
                {
                    float p = (float)i / around, q = (float)(i + 1) % around / around, r = (float)k / up, s = (float)(k + 1) / up;
                    Vector3 a = Shell(p, r), b = Shell(q, r), c = Shell(q, s), d = Shell(p, s), inward = V(0, 8, 0) - (a + c) / 2;
                    if (k >= up - 2 && Noise(p * 1 + 3, 5) < 2 && k == up - 1) continue; // open to the sky right at the top
                    var coat = Dark.Shade(0.85f + 0.5f * Noise(p * 40, r * 9) - 0.25f * r);
                    if ((i + k & 1) == 0) { Far.Triangle(a, b, c, inward, coat); Far.Triangle(a, c, d, inward, coat.Shade(0.93f)); }
                    else { Far.Triangle(a, b, d, inward, coat); Far.Triangle(b, c, d, inward, coat.Shade(0.93f)); }
                }
            // Hanging and standing stone, kept clear of the islands.
            for (int i = 0; i < 46; i++)
            {
                var root = Shell(Luck(), Luck(0.5f, 0.9f));
                float length = Luck(5, 17), size = Luck(0.9f, 2.2f);
                if (Mathf.Abs(root.x) < 27 && Mathf.Abs(root.z) < 24) length = Mathf.Min(length, root.y - 15);
                if (length > 2) Far.Spike(root + V(0, 3, 0), root - V(0, length, 0), new[] { size * 1.6f, size, size * 0.6f, size * 0.28f, 0.04f }, Dark, Random, 7);
            }
            for (int i = 0; i < 30; i++)
            {
                float a = Luck(0, 6.28f), far = Luck(31, 45), size = Luck(1.6f, 4.5f), high = Luck(4, 27);
                var foot = V(Mathf.Cos(a) * far, LakeAt - 2, Mathf.Sin(a) * far * 0.9f);
                Far.Spike(foot, foot + V(Luck(-2, 2), high, Luck(-2, 2)), new[] { size * 1.5f, size, size * 0.7f, size * 0.4f, 0.1f }, Dark, Random, 8);
            }
            // Great clusters of crystal on the walls: the light everything else goes by.
            for (int i = 0; i < 17; i++)
            {
                float round = (i + Luck(-0.3f, 0.3f)) / 17;
                var foot = Shell(round, Luck(0.16f, 0.5f));
                var inward = (V(0, foot.y + 4, 0) - foot).normalized;
                string hex = new[] { Cyan, Violet, Pink }[i % 3];
                int count = Random.Next(5, 9);
                for (int k = 0; k < count; k++)
                {
                    var way = (inward + V(Luck(-0.8f, 0.8f), Luck(-0.4f, 0.9f), Luck(-0.8f, 0.8f))).normalized;
                    Shard(Far, foot + V(Luck(-1.5f, 1.5f), Luck(-1.5f, 1.5f), Luck(-1.5f, 1.5f)), way, Luck(3, 10), Luck(0.5f, 1.5f), hex, 0.75f);
                }
                Shine(foot + inward * 7, hex, 3.4f, 24);
            }
            Beam(V(3, 34, 4), V(-2, LakeAt, 0), 5, 10);
            Beam(V(-15, 31, 12), V(-20, LakeAt, 6), 2.5f, 5);
        }
    }
}
