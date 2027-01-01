using UnityEngine;

namespace FootRace
{
    /// <summary>A white and orange base in a grey crater, under black sky with the Earth up in it.</summary>
    public sealed class MoonBaseDress : ArenaDress
    {
        private static readonly Coat Dust = new Coat("a9a6c0", Grain.Rock, 0.05f), Rock = new Coat("8c88aa", Grain.Rock, 0.08f), Hull = new Coat("eef0f8", Grain.Plate, 0.4f), Panel_ = new Coat("c9cee0", Grain.Plate, 0.4f), Floor = new Coat("5f6690", Grain.Checks, 0.4f),
            Grey = new Coat("767d9c", Grain.Plain, 0.4f), Trim = new Coat("ff7f2a", Grain.Plain, 0.35f), Foil = new Coat("ffc24a", Grain.Crystal, 0.8f), Cell = new Coat("2a4fb8", Grain.Checks, 0.9f, 0.08f), Ice = new Coat("6fe6ff", Grain.Plain, 0, 1);

        public MoonBaseDress(ArenaMap map) : base(map)
        {
            var l = Light;
            (l.Sun, l.SunPower, l.SunWay) = ("fff8ee", 1.7f, new Vector3(-0.55f, 0.62f, -0.45f));
            (l.Above, l.Around, l.Below, l.Bright) = ("5f74c8", "5a5f98", "5a5480", 0.62f);
            (l.Haze, l.HazeFrom, l.HazeTo) = ("15163a", 250, 900);
            (l.Top, l.Under, l.Clouds, l.Stars) = ("05060f", "12143a", 0, 1);
            (l.Disc, l.DiscPower, l.DiscSize) = ("ffffff", 0.9f, 0.03f);
            (l.Motes, l.MotesPower) = ("cfd8ff", 0.12f);
            (l.Beams, l.BeamsPower) = ("9fe0ff", 0.18f);
        }

        private static Coat Glow(string hex, float much = 1) => new Coat(hex, Grain.Plain, 0, much);

        protected override void Dress(ArenaBox b, Vector3 low, Vector3 high)
        {
            switch (b.Look)
            {
                case "dust": Body(low, high, Dust, 0.02f, null, 2.5f); break;
                case "rim": Body(low, high, Rock, 0.3f, null, 3); break;
                case "roof":
                    Body(low, high, Panel_, 0.05f, null, 1.75f, Hull.Shade(0.68f));
                    Band(low, high, 0.1f, 0.28f, Trim);
                    break;
                case "hull": Wall(low, high); break;
                case "strut": Pillar(low, high, Hull, Trim); break;
                case "stairs": Step(low, high, Grey, Trim); break;
                case "console": Console(low, high); break;
                case "dome": Dome(low, high); break;
                case "solar": Solar(low, high); break;
                case "vent": Vent(low, high); break;
                case "crate":
                    Crate(low, high, Panel_, high.y > 2 ? Trim : Grey, 0.18f, false);
                    foreach (var (m, o, a, wide) in Sides(low, high)) Panel(m, o, a, wide * 0.34f, (high.y - low.y) * 0.3f, 0.01f, Foil, 0);
                    break;
                case "pad":
                    Body(low, high, Grey, 0.08f, null, 2, new Coat("8a90b0", Grain.Concrete, 0.2f));
                    Band(low, high, 0.95f, 1.3f, Tape);
                    break;
                case "rocket": Rocket(low, high); break;
                case "rock": Boulder(low, high); break;
                case "rover": Rover(low, high); break;
                case "run": RunWall(low, high); break;
                default: Body(low, high, Hull); break;
            }
        }

        /// <summary>A wall with a row of windows, the same on both sides.</summary>
        private void Wall(Vector3 low, Vector3 high)
        {
            Body(low, high, Hull, 0.05f, null, 2);
            Band(low, high, 0, 0.35f, Grey);
            Band(low, high, 0.75f, 0.9f, Trim);
            bool outer = Mathf.Abs(low.x + high.x) > 33;
            Band(low, high, 2.9f, 3.05f, outer ? low.x < 0 ? Blue : Red : Trim);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                if (wide < 1.4f) continue;
                int count = Mathf.Max(1, Mathf.RoundToInt(wide / 2.2f));
                for (int i = 0; i < count; i++)
                {
                    var at = V(m.x, 1.95f, m.z) + a * ((i + 0.5f) * wide / count - wide / 2);
                    if (!Panel(at, o, a, 1.3f, 1, 0.04f, Grey, 0.03f)) continue;
                    S.Block(at, Abs(a) * 1.06f + Vector3.up * 0.76f + Abs(o) * 0.1f, i % 3 == 2 ? new Coat("1c2a5a", Grain.Plain, 0.9f) : Glow("ffc060", 0.32f), 0.01f);
                    if (i % 2 == 0) Shine(at + o * 0.9f, "ffd898", 0.9f, 5);
                }
            }
        }

        private void Console(Vector3 low, Vector3 high)
        {
            Body(low, V(high.x, high.y - 0.1f, high.z), Panel_, 0.06f);
            Body(V(low.x, high.y - 0.1f, low.z), high, Ink, 0.03f);
            for (int i = 0; i < 12; i++) S.Block(V(Luck(low.x + 0.2f, high.x - 0.2f), high.y, Luck(low.z + 0.2f, high.z - 0.2f)), V(0.12f, 0.02f, 0.12f), Glow(new[] { "6fe6ff", "ff8a3a", "7dff9a" }[i % 3]), 0);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                if (!Panel(m, o, a, wide - 0.3f, 0.62f, 0.02f, Ink)) continue;
                for (float t = -wide / 2 + 0.35f; t < wide / 2 - 0.3f; t += 0.4f) S.Block(V(m.x, low.y + Luck(0.4f, 0.68f), m.z) + a * t, Abs(a) * 0.28f + Vector3.up * 0.09f + Abs(o) * 0.06f, Random.Next(3) == 0 ? Glow("ff8a3a") : Ice, 0);
            }
            Shine((low + high) / 2 + V(0, 1.3f, 0), "6fe6ff", 1.1f, 5);
        }

        private void Dome(Vector3 low, Vector3 high)
        {
            Body(low, V(high.x, low.y + 2, high.z), Hull, 0.1f, null, 2);
            Band(low, high, 0.1f, 0.3f, Grey);
            Band(low, high, 1.72f, 1.9f, low.x < 0 ? Blue : Red);
            foreach (var (m, o, a, wide) in Sides(low, high))
                for (int i = -1; i <= 1; i++) if (Panel(V(m.x, low.y + 1.05f, m.z) + a * (i * 1.35f), o, a, 1, 0.9f, 0.03f, Glow("ffc060", 0.32f)) && i == 0) Shine(V(m.x, low.y + 1.1f, m.z) + o, "ffd898", 1.2f, 6);
            var middle = V((low.x + high.x) / 2, low.y + 2, (low.z + high.z) / 2);
            S.Ball(middle, V(2.18f, 1.95f, 2.18f), new Coat("bfe4ff", Grain.Plate, 0.9f, 0.12f), 20, 12);
            S.Ring(middle + V(0, 0.05f, 0), Vector3.up, Vector3.forward, 2.05f, 2.24f, 0.14f, Trim, 24);
            var dish = Part(middle + V(0, 2.5f, 0));
            dish.Spin = 24;
            dish.Shape.Tube(V(0, -0.6f, 0), V(0, 0.5f, 0), 0.08f, 0.06f, Grey, 6);
            dish.Shape.Tube(V(0, 0.5f, 0), V(0.5f, 0.8f, 0), 0.16f, 0.95f, Hull, 14, false);
            dish.Shape.Tube(V(0.48f, 0.8f, 0), V(0.02f, 0.5f, 0), 0.9f, 0.1f, Panel_, 14, false);
            dish.Shape.Ball(V(0.85f, 1, 0), Vector3.one * 0.1f, Glow("ff5a3a"), 6, 4);
        }

        private void Solar(Vector3 low, Vector3 high)
        {
            Body(low, high, Cell, 0.05f, Hull, 2);
            Frame(low, high, Hull, 0.1f);
            foreach (var (m, o, a, wide) in Sides(low, high))
                for (float t = -wide / 2 + 1; t < wide / 2 - 0.3f; t += 1) Panel(m + a * t, o, a, 0.05f, high.y - low.y - 0.2f, 0.01f, Hull, 0);
        }

        private void Vent(Vector3 low, Vector3 high)
        {
            Body(low, high, Panel_, 0.1f, Hull);
            Band(low, high, 0.05f, 0.25f, Trim);
            foreach (var (m, o, a, wide) in Sides(low, high))
                for (float y = low.y + 0.5f; y < high.y - 0.3f; y += 0.24f) Panel(V(m.x, y, m.z), o, a, wide * 0.7f, 0.1f, 0.03f, Ink, 0);
        }

        private void Rocket(Vector3 low, Vector3 high)
        {
            // As wide as its box as far up as anyone can get, then round.
            float belt = low.y + 4.6f;
            var m = V((low.x + high.x) / 2, 0, (low.z + high.z) / 2);
            Body(low, V(high.x, low.y + 0.5f, high.z), Grey, 0.1f);
            Body(V(low.x + 0.03f, low.y + 0.5f, low.z + 0.03f), V(high.x - 0.03f, belt, high.z - 0.03f), Hull, 0.5f, null, 2);
            Band(low, high, 1, 1.35f, Trim, -0.02f);
            Band(low, high, 3.4f, 3.9f, Ink, -0.02f);
            foreach (var (at, o, a, wide) in Sides(low, high))
            {
                var p = V(at.x, low.y + 2.35f, at.z);
                S.Plate(p, o, Vector3.up, ArenaShape.Round(0.55f, 20), 0.08f, Trim, null, false);
                S.Plate(p, o, Vector3.up, ArenaShape.Round(0.42f, 20), 0.12f, Glow("9fe8ff", 0.8f), null, false);
                Shine(p + o * 1.2f, "9fe8ff", 1.3f, 6);
            }
            S.Tube(V(m.x, belt, m.z), V(m.x, belt + 0.5f, m.z), 1.75f, 1.6f, Trim, 24);
            S.Tube(V(m.x, belt + 0.5f, m.z), V(m.x, 13, m.z), 1.6f, 1.5f, Hull, 24);
            for (int i = 0; i < 3; i++) S.Tube(V(m.x, 8 + i * 2, m.z), V(m.x, 8.4f + i * 2, m.z), 1.64f, 1.62f, i == 1 ? Ink : Trim, 24);
            S.Tube(V(m.x, 13, m.z), V(m.x, 15, m.z), 1.5f, 0.95f, Trim, 24);
            S.Tube(V(m.x, 15, m.z), V(m.x, 16.8f, m.z), 0.95f, 0.05f, Trim, 24);
            for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2 + Mathf.PI / 4; S.Plate(V(m.x + Mathf.Cos(a) * 2, 7.4f, m.z + Mathf.Sin(a) * 2), V(-Mathf.Sin(a), 0, Mathf.Cos(a)), Vector3.up, new[] { new Vector2(0.9f, -0.9f), new Vector2(0.9f, 0), new Vector2(-0.5f, 1.4f), new Vector2(-0.5f, -0.6f) }, 0.16f, Trim); }
        }

        private void Boulder(Vector3 low, Vector3 high)
        {
            Body(low, high, Rock, 0.6f, Rock.Shade(1.18f), 1.6f, Dust);
            // Flat chips on the sides and, where nobody can stand, a rough top.
            foreach (var (m, o, a, wide) in Sides(low, high))
                for (int i = 0; i < 3; i++) S.Plate(V(m.x, Luck(low.y + 0.5f, high.y - 0.5f), m.z) + a * Luck(-wide * 0.3f, wide * 0.3f), o, Vector3.up, ArenaShape.Round(Luck(0.3f, 0.6f), 6), 0.06f, Rock.Shade(Luck(0.85f, 1.15f)), null, false);
            if (high.y < 3.5f) return;
            var top = V((low.x + high.x) / 2, high.y, (low.z + high.z) / 2);
            float r = Mathf.Min(high.x - low.x, high.z - low.z) * 0.48f;
            S.Spike(top - V(0, 0.3f, 0), top + V(Luck(-0.3f, 0.3f), 1.5f, Luck(-0.3f, 0.3f)), new[] { r, r * 0.8f, r * 0.3f }, Rock, Random, 8);
        }

        private void Rover(Vector3 low, Vector3 high)
        {
            Body(V(low.x + 0.05f, 0.55f, low.z), V(high.x - 0.05f, 1.25f, high.z), Hull, 0.1f);
            Body(V(low.x, 1.2f, low.z + 0.05f), high, Foil, 0.16f, Hull, 2, Hull);
            Body(V(low.x + 0.25f, 0.1f, low.z + 0.1f), V(high.x - 0.25f, 0.6f, high.z - 0.1f), Ink, 0.02f);
            foreach (var (m, o, a, wide) in Sides(low, high))
            {
                if (wide < 3) { Panel(V(m.x, 1.72f, m.z), o, a, wide - 0.5f, 0.7f, 0.02f, new Coat("1c3a6a", Grain.Plain, 0.9f, 0.15f)); foreach (int s in new[] { -1, 1 }) Panel(V(m.x, 0.9f, m.z) + a * (s * 0.85f), o, a, 0.35f, 0.22f, 0.03f, Glow("fff2c8")); Shine(V(m.x, 1, m.z) + o * 1.2f, "fff2c8", 1.1f, 5); continue; }
                for (int i = -1; i <= 1; i++)
                {
                    var at = V(m.x, 0.48f, m.z) + a * (i * wide * 0.33f);
                    S.Tube(at - o * 0.3f, at + o * 0.05f, 0.48f, 0.48f, Ink, 14);
                    S.Tube(at + o * 0.04f, at + o * 0.08f, 0.26f, 0.2f, Trim, 10);
                }
                Panel(V(m.x, 1.72f, m.z), o, a, wide * 0.5f, 0.5f, 0.02f, Glow("ffc060", 0.32f));
            }
        }

        private void Crater(float x, float z, float r)
        {
            // Painted, so it's as flat to run over as it is to walk on.
            S.Ring(V(x, 0.006f, z), Vector3.up, Vector3.forward, 0, r * 0.8f, 0, Dust.Shade(0.78f), 20);
            S.Ring(V(x, 0.008f, z), Vector3.up, Vector3.forward, r * 0.8f, r, 0, Dust.Shade(1.16f), 20);
        }

        protected override void Around()
        {
            // Floors indoors.
            Paint(-8.5f, -7, 8.5f, 7, 0, Floor);
            S.Ring(V(0, 0.012f, 0), Vector3.up, Vector3.forward, 3.9f, 4.2f, 0, Trim, 40);
            S.Ring(V(0, 0.012f, 0), Vector3.up, Vector3.forward, 1.5f, 1.8f, 0, Ice, 32);
            Beam(V(0, 9, 0), V(0, 0, 0), 2.6f, 3.4f);
            Shine(V(0, 3, 0), "9fe0ff", 1.5f, 8);
            foreach (int s in new[] { -1, 1 })
            {
                var team = s < 0 ? Blue : Red;
                Paint(s < 0 ? -17 : 8.5f, -1.8f, s < 0 ? -8.5f : 17, 1.8f, 0, Floor);
                Paint(s < 0 ? -26 : 17.5f, -7.5f, s < 0 ? -17.5f : 26, 7.5f, 0, Floor);
                Paint(s < 0 ? -17.4f : 17.1f, -1.8f, s < 0 ? -17.1f : 17.4f, 1.8f, 0.002f, team);
                foreach (var (x, z) in new[] { (13f, 0f), (19.6f, 4.5f), (19.6f, -4.5f), (24, 0), (6, 0), (0, 5.2f) })
                {
                    S.Block(V(s * x, 2.96f, s * z), V(1.5f, 0.08f, 0.35f), Glow("e8f6ff"), 0.01f);
                    Shine(V(s * x, 2.4f, s * z), "d8ecff", 1.5f, 7);
                }
                // The pad: a ring, and lights at its corners.
                S.Ring(V(s * 3.6f, 1.412f, s * 17.6f), Vector3.up, Vector3.forward, 2.9f, 3.2f, 0, Yellow, 36);
                foreach (int i in new[] { -1, 1 }) foreach (int k in new[] { -1, 1 })
                {
                    var at = V(s * 3.6f + i * 4.2f, 1.4f, s * 17.6f + k * 3.7f);
                    S.Block(at + V(0, 0.05f, 0), V(0.3f, 0.1f, 0.3f), Glow("ff8a3a"), 0.03f);
                    Shine(at + V(0, 0.6f, 0), "ff8a3a", 1.2f, 4);
                }
                foreach (var (x, z, r) in new[] { (-14f, 21.5f, 1.4f), (-7, 12.5f, 1), (-20, 12, 1.5f), (9.6f, 20.8f, 1.2f), (16.4f, 18.6f, 1.1f), (20.6f, 10.4f, 1.3f), (-5.4f, 21.4f, 1.7f), (15, 21.6f, 0.8f), (-23, 16.4f, 0.9f) }) Crater(s * x, s * z, r);
                // Pipes along the outside of the corridor's roof, and floodlights on the rim.
                S.Pipe(0.09f, Trim, 7, V(s * 9.2f, 3.1f, s * 2.32f), V(s * 16.8f, 3.1f, s * 2.32f));
                foreach (var (x, z) in new[] { (-14f, 23.6f), (12, 23.6f) })
                {
                    S.Block(V(s * x, 6.5f, s * z), V(2, 0.8f, 0.5f), Ink, 0.06f);
                    S.Block(V(s * x, 6.5f, s * (z - 0.25f)), V(1.8f, 0.6f, 0.1f), Glow("f4f8ff"), 0.02f);
                    Shine(V(s * x, 5.6f, s * (z - 1.6f)), "e8f0ff", 1.8f, 11);
                }
            }
            // Boot prints.
            for (int i = 0; i < 26; i++) foreach (int s in new[] { -1, 1 }) { var at = V(s * (-22 + i * 0.75f), 0, s * (13.6f + Mathf.Sin(i * 0.3f) * 1.6f) + (i % 2) * 0.3f); if (!Inside(at + V(0, 0.2f, 0))) Paint(at.x - 0.14f, at.z - 0.06f, at.x + 0.14f, at.z + 0.06f, 0, Dust.Shade(0.7f)); }
            Outside();
        }

        private void Outside()
        {
            // The crater's edge, then hills and the plain beyond.
            for (int i = 0; i < 84; i++)
            {
                float a = i * Mathf.PI * 2 / 84, x = Mathf.Cos(a), z = Mathf.Sin(a), k = Mathf.Min(27.6f / Mathf.Max(0.01f, Mathf.Abs(x)), 25.6f / Mathf.Max(0.01f, Mathf.Abs(z))) + Luck(0.8f, 3);
                var foot = V(x * k, 4, z * k);
                Far.Spike(foot, foot + V(x * 2, Luck(6, 11), z * 2), new[] { 3.4f, 3, 2, 0.5f }, Rock.Shade(Luck(0.8f, 1.1f)), Random, 7, 0.22f);
            }
            Far.Quad(V(-400, 3, -400), V(400, 3, -400), V(400, 3, -24), V(-400, 3, -24), Vector3.up, Dust.Shade(0.8f));
            Far.Quad(V(-400, 3, 24), V(400, 3, 24), V(400, 3, 400), V(-400, 3, 400), Vector3.up, Dust.Shade(0.8f));
            Far.Quad(V(-400, 3, -24), V(-27, 3, -24), V(-27, 3, 24), V(-400, 3, 24), Vector3.up, Dust.Shade(0.8f));
            Far.Quad(V(27, 3, -24), V(400, 3, -24), V(400, 3, 24), V(27, 3, 24), Vector3.up, Dust.Shade(0.8f));
            for (int i = 0; i < 34; i++)
            {
                float a = (i + Luck(-0.4f, 0.4f)) * Mathf.PI * 2 / 34, far = Luck(110, 240), wide = Luck(24, 52);
                var foot = V(Mathf.Cos(a) * far, 0, Mathf.Sin(a) * far);
                Far.Spike(foot, foot + V(Luck(-8, 8), Luck(24, 66), Luck(-8, 8)), new[] { wide, wide * 0.8f, wide * 0.5f, wide * 0.12f }, Rock.Shade(Luck(0.65f, 0.95f)), Random, 9, 0.2f);
            }
            Earth(V(-78, 74, 128), 23);
            // Domes and masts of the rest of the base.
            foreach (var (x, z, r) in new[] { (58f, 30f, 9f), (72, 12, 6), (-62, -36, 10), (-50, -58, 6), (30, -70, 8) })
            {
                Far.Tube(V(x, 2, z), V(x, 9, z), r, r, Hull, 20, false);
                Far.Ball(V(x, 9, z), V(r, r * 0.8f, r), new Coat("bfe4ff", Grain.Plate, 0.9f, 0.25f), 20, 10);
                Far.Tube(V(x, 8.4f, z), V(x, 9.4f, z), r * 1.05f, r * 1.05f, Trim, 20);
                Far.Tube(V(x + r * 1.3f, 2, z), V(x + r * 1.3f, 26, z), 0.4f, 0.15f, Grey, 6);
                Far.Ball(V(x + r * 1.3f, 26, z), Vector3.one * 0.7f, Glow("ff4a3a"), 8, 5);
            }
            // A ship going round.
            var ship = Part(V(0, 46, 0));
            ship.Spin = 7;
            var at = V(70, 0, 0);
            ship.Shape.Tube(at - V(0, 0, 5), at + V(0, 0, 4), 1.7f, 1.7f, Hull, 14);
            ship.Shape.Tube(at - V(0, 0, 9), at - V(0, 0, 5), 0.2f, 1.7f, Trim, 14);
            ship.Shape.Tube(at + V(0, 0, 4), at + V(0, 0, 5.2f), 1, 1.5f, Ice, 12);
            ship.Shape.Block(at + V(0, 0, 1.4f), V(11, 0.3f, 2.6f), Cell, 0.05f, Hull);
        }

        private void Earth(Vector3 at, float r)
        {
            Far.Ball(at, Vector3.one * (r * 1.03f), new Coat("2f7fe0", Grain.Plain, 0.3f, 0.3f), 40, 24);
            // Land and cloud as patches that lie on it, on the side that's seen.
            Vector3 to = -at.normalized, side = Vector3.Cross(Vector3.up, to).normalized, up = Vector3.Cross(to, side);
            for (int i = 0; i < 60; i++)
            {
                bool cloud = i >= 36;
                float a = Luck(0, 6.28f), d = Mathf.Sqrt(Luck()) * 0.88f;
                if (!cloud) { int group = i % 5; a = group * 1.3f + Luck(-0.34f, 0.34f); d = 0.25f + group % 3 * 0.24f + Luck(-0.13f, 0.13f); }
                var way = (to * Mathf.Sqrt(1 - d * d) + side * (Mathf.Cos(a) * d) + up * (Mathf.Sin(a) * d)).normalized;
                var outline = new System.Collections.Generic.List<Vector2>();
                float size = cloud ? Luck(1.5f, 3.5f) : Luck(2.5f, 4.5f);
                for (int k = 0; k < 11; k++) { float t = k * Mathf.PI * 2 / 11, q = size * Luck(0.7f, 1.1f); outline.Add(new Vector2(Mathf.Cos(t) * q * (cloud ? 1.9f : 1), Mathf.Sin(t) * q * (cloud ? 0.4f : 1))); }
                Far.Plate(at + way * (r * (cloud ? 1.05f : 1.035f)), way, Vector3.ProjectOnPlane(up, way).normalized, outline, 0, cloud ? Glow("ffffff", 0.35f) : Glow(i % 3 == 0 ? "d8b86a" : "3fa858", 0.25f), null, false);
            }
        }
    }
}
