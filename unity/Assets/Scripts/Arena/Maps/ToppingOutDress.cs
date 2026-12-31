using UnityEngine;

namespace FootRace
{
    /// <summary>The top of an unfinished tower at sundown, with the city lighting up below.</summary>
    public sealed class ToppingOutDress : ArenaDress
    {
        private static readonly Coat Slab = new Coat("b9a9ae", Grain.Concrete, 0.1f), Core = new Coat("a294a6", Grain.Concrete, 0.1f), Pipe = new Coat("cfd3de", Grain.Plain, 0.6f), Board = new Coat("d9a366", Grain.Planks, 0.1f),
            Girder = new Coat("e2523d", Grain.Plain, 0.35f), Brick = new Coat("c96a4c", Grain.Brick), Ply = new Coat("e0b47a", Grain.Planks, 0.15f), Net = new Coat("2fb58a", Grain.Plain, 0.1f);

        public ToppingOutDress(ArenaMap map) : base(map)
        {
            var l = Light;
            (l.Sun, l.SunPower, l.SunWay) = ("ffb070", 1.5f, new Vector3(-0.62f, 0.5f, 0.6f));
            (l.Above, l.Around, l.Below, l.Bright) = ("8f86d6", "b57f9a", "6a4a72", 0.7f);
            (l.Haze, l.HazeFrom, l.HazeTo) = ("d9797a", 60, 330);
            (l.Top, l.Under, l.Cloud, l.Clouds, l.Stars) = ("3a3a86", "7a4470", "ff9c86", 0.75f, 0.35f);
            (l.Disc, l.DiscPower, l.DiscSize, l.DiscWay) = ("ffb45a", 2.2f, 0.1f, new Vector3(-0.68f, 0.13f, 0.7f));
            (l.Mist, l.MistFrom, l.MistDeep) = ("8a4a72", -10, 80);
            (l.Motes, l.MotesPower) = ("ffc890", 0.25f);
        }

        protected override void Dress(ArenaBox b, Vector3 low, Vector3 high)
        {
            switch (b.Look)
            {
                case "floor":
                    Body(low, high, Slab.Shade(0.75f), 0.04f, null, 2, Slab);
                    Band(low, high, 0.55f, 0.85f, Tape);
                    break;
                case "beam": Beam(low, high, Girder); break;
                case "pour":
                    Body(low, high, Ply.Shade(0.8f), 0.04f, null, 1.5f, new Coat("cfc3c4", Grain.Concrete, 0.25f));
                    Band(low, high, 0.08f, 0.42f, Tape);
                    break;
                case "scaffold":
                    Body(low, high, Board, 0.03f, Pipe, 1.5f);
                    Band(low, high, 0.05f, 0.22f, Pipe, 0.03f);
                    break;
                case "post": Pillar(low, high, Pipe, Tape); break;
                case "stairs": Step(low, high, new Coat("6f6a92", Grain.Plain, 0.3f), Yellow); break;
                case "crate": Crate(low, high, Board, new Coat("8c5a34", Grain.Plain), 0.16f); break;
                case "bricks": Pallet(low, high); break;
                case "barrier": Barrier(low, high, Orange2, Cream, Cream); break;
                case "mixer": Mixer(low, high); break;
                case "core": Lift(low, high); break;
                case "run": RunWall(low, high); break;
                default: Body(low, high, Slab); break;
            }
        }

        private static readonly Coat Orange2 = new Coat("ff7a2a", Grain.Plain, 0.2f);

        /// <summary>An I-beam to walk along.</summary>
        private void Beam(Vector3 low, Vector3 high, Coat coat)
        {
            Body(V(low.x, high.y - 0.14f, low.z), high, coat, 0.02f, null, 1.5f);
            Body(V(low.x, low.y + 0.1f, low.z + 0.3f), V(high.x, high.y - 0.12f, high.z - 0.3f), coat.Shade(0.8f), 0);
            Body(low, V(high.x, low.y + 0.14f, high.z), coat, 0.02f);
            for (float x = low.x + 0.6f; x < high.x; x += 1.2f)
                foreach (float z in new[] { 0.16f, 0.84f }) S.Tube(V(x, high.y - 0.02f, Mathf.Lerp(low.z, high.z, z)), V(x, high.y + 0.02f, Mathf.Lerp(low.z, high.z, z)), 0.07f, 0.05f, coat.Shade(1.2f), 6);
        }

        private void Pallet(Vector3 low, Vector3 high)
        {
            Body(low, V(high.x, low.y + 0.16f, high.z), new Coat("8c5a34", Grain.Planks), 0.02f);
            Body(V(low.x + 0.03f, low.y + 0.15f, low.z + 0.03f), high - V(0.03f, 0, 0.03f), Brick, 0.03f);
            bool alongX = high.x - low.x > high.z - low.z;
            foreach (float t in new[] { 0.22f, 0.78f }) // straps
            {
                var at = Vector3.Lerp(low, high, t);
                S.Box(alongX ? V(at.x - 0.05f, low.y + 0.14f, low.z + 0.005f) : V(low.x + 0.005f, low.y + 0.14f, at.z - 0.05f), alongX ? V(at.x + 0.05f, high.y + 0.015f, high.z - 0.005f) : V(high.x - 0.005f, high.y + 0.015f, at.z + 0.05f), Yellow, 0.01f);
            }
        }

        /// <summary>A site generator: a rounded cabin with vents, lights and a hazard skirt.</summary>
        private void Mixer(Vector3 low, Vector3 high)
        {
            var m = (low + high) / 2;
            var coat = Luck() < 0.5f ? Yellow : new Coat("3fb0d8", Grain.Plain, 0.35f);
            Body(low, V(high.x, low.y + 0.35f, high.z), Tape, 0.05f, Ink);
            Body(low + V(0.04f, 0.35f, 0.04f), high - V(0.04f, 0.2f, 0.04f), coat, 0.14f);
            Body(V(low.x, high.y - 0.22f, low.z), high, Ink, 0.06f);
            foreach (var outward in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var across = Abs(Vector3.Cross(Vector3.up, outward));
                var at = m + Vector3.Scale(outward, (high - low) / 2 - Vector3.one * 0.04f);
                if (Hidden(at, outward, Vector3.zero)) continue;
                for (int i = 0; i < 5; i++) S.Block(V(at.x, low.y + 0.75f + i * 0.18f, at.z), across * 0.9f + Vector3.up * 0.08f + Abs(outward) * 0.06f, Ink, 0.01f);
                S.Block(V(at.x, high.y - 0.45f, at.z) + across * 0.55f, across * 0.22f + Vector3.up * 0.14f + Abs(outward) * 0.06f, new Coat("8affb0", Grain.Plain, 0, 1), 0.01f);
            }
        }

        private void Lift(Vector3 low, Vector3 high)
        {
            Body(low, high, Core, 0.05f, null, 2);
            for (float y = low.y + 1.05f; y < high.y; y += 1.3f) Band(low, high, y, y + 0.06f, Core.Shade(0.6f), 0.006f); // where the shuttering met
            if (high.y < 4) return;
            foreach (var (z, outward) in new[] { (low.z, Vector3.back), (high.z, Vector3.forward) })
            {
                S.Block(V((low.x + high.x) / 2, 1.15f, z), V(2, 2.2f, 0.06f), Ink, 0.02f);
                foreach (int s in new[] { -1, 1 }) S.Block(V((low.x + high.x) / 2 + s * 0.46f, 1.1f, z), V(0.88f, 2, 0.09f), new Coat("d9b23a", Grain.Ribs, 0.4f), 0.02f);
                WallLamp(S, V((low.x + high.x) / 2, 2.62f, z), outward, "ffd08a", 1.7f, 7);
            }
        }

        protected override void Around()
        {
            S.Ring(V(0, 3.012f, 0.5f), Vector3.up, Vector3.forward, 2.4f, 2.7f, 0, Yellow, 32);
            foreach (int s in new[] { -1, 1 })
            {
                var team = s < 0 ? Blue : Red;
                Paint(s * 15.5f - 0.15f, s < 0 ? -13.8f : -14.8f, s * 15.5f + 0.15f, s < 0 ? -7 : -12, 0, team);
                Paint(s < 0 ? -19.8f : 8, s < 0 ? 14.3f : 13.3f, s < 0 ? -8 : 19.8f, s < 0 ? 14.6f : 13.6f, 0, team);
                foreach (float z in new[] { -4.7f, 5.2f }) if (s < 0) S.Ring(V(-18.6f, 3.012f, z), Vector3.up, Vector3.forward, 0.6f, 0.85f, 0, team, 20);
            }
            S.Ring(V(17, 6.012f, -2.6f), Vector3.up, Vector3.forward, 0.5f, 0.75f, 0, Red, 20);

            // Festoon lamps on poles outside the edges, where nobody can bump into them.
            foreach (var (x, z) in new[] { (-20.4f, 8f), (-20.4f, -8f), (20.4f, 8f), (20.4f, -10f), (-7f, 15.6f), (9f, -15.4f) })
            {
                S.Tube(V(x, -0.8f, z), V(x, 4.4f, z), 0.07f, 0.07f, Pipe, 7);
                S.Block(V(x, 4.45f, z), V(0.5f, 0.4f, 0.5f), Ink, 0.05f);
                S.Block(V(x, 4.3f, z), V(0.42f, 0.24f, 0.42f), new Coat("ffe0a0", Grain.Plain, 0, 1), 0.03f);
                Shine(V(x * 0.96f, 4, z * 0.96f), "ffc98a", 1.7f, 10);
            }
            Shine(V(14, 2.4f, -2), "ffc98a", 1.4f, 7);
            Shine(V(0, 2.2f, 0.5f), "ffc98a", 1.2f, 6);

            // Columns still going up at the corners, with the steel sticking out.
            foreach (var (x, z, h) in new[] { (-20.9f, 14f, 7f), (-20.9f, -13f, 5.5f), (20.9f, 13f, 6f), (20.9f, -14f, 8f) })
            {
                S.Box(V(x - 0.6f, -1, z - 0.6f), V(x + 0.6f, h, z + 0.6f), Core, 0.06f, null, 2);
                foreach (int a in new[] { -1, 1 }) foreach (int c in new[] { -1, 1 }) S.Tube(V(x + a * 0.35f, h, z + c * 0.35f), V(x + a * 0.35f, h + 1.4f, z + c * 0.35f), 0.05f, 0.05f, new Coat("a8583c", Grain.Plain, 0.3f), 5);
            }

            Tower();
            Crane();
            City();
        }

        /// <summary>The floors underneath, seen down the hole and over the edge.</summary>
        private void Tower()
        {
            for (int i = 1; i <= 7; i++)
            {
                float y = -1 - i * 5.5f;
                var coat = Slab.Shade(0.8f - i * 0.03f);
                Far.Box(V(-20.5f, y, -15), V(-6, y + 0.6f, 15), coat, 0, Tape, 6);
                Far.Box(V(6, y, -15), V(20.5f, y + 0.6f, 15), coat, 0, Tape, 6);
                Far.Box(V(-6, y, 5.5f), V(6, y + 0.6f, 15), coat, 0, null, 6);
                Far.Box(V(-6, y, -15), V(6, y + 0.6f, -5.5f), coat, 0, null, 6);
                foreach (float x in new[] { -19f, -7.2f, 7.2f, 19 })
                    foreach (float z in new[] { -13.5f, -6.4f, 6.4f, 13.5f }) Far.Box(V(x - 0.55f, y + 0.6f, z - 0.55f), V(x + 0.55f, y + 5.5f, z + 0.55f), Core, 0, null, 100);
                if (i % 2 == 1) foreach (int s in new[] { -1, 1 }) { Far.Block(V(s * 12, y + 5, 0), V(1.2f, 0.2f, 6), new Coat("ffd08a", Grain.Plain, 0, 1), 0); Shine(V(s * 9, y + 4, 0), "ffb060", 1.6f, 11); }
            }
            Far.Box(V(-20, -160, -14.5f), V(20, -39, 14.5f), new Coat("5a4a78", Grain.Windows, 0.2f), 0, null, 100);
            // Green netting down one side.
            for (int i = 0; i < 5; i++) Far.Box(V(-20.75f, -36, -14 + i * 5.7f), V(-20.65f, -1.6f, -8.6f + i * 5.7f), Net.Shade(0.85f + 0.06f * i), 0, null, 6);
        }

        private void Crane()
        {
            var foot = V(28, -40, 20);
            for (int i = 0; i < 17; i++) Lattice(foot + V(0, i * 4, 0), Vector3.up, 4, 1.1f, Yellow);
            Far.Box(foot + V(-1.8f, 68, -1.8f), foot + V(1.8f, 71.5f, 1.8f), Yellow, 0.2f);
            Far.Box(foot + V(-3.6f, 68.6f, -1), foot + V(-1.7f, 71, 1), new Coat("ffe0a0", Grain.Plain, 0.4f, 0.7f), 0.1f, Ink);
            // The jib turns slowly, with a girder on the hook.
            var jib = Part(foot + V(0, 72, 0));
            (jib.Swing, jib.Every, jib.Phase) = (16, 46, 0.25f);
            var s = jib.Shape;
            var way = V(-0.83f, 0, -0.56f);
            for (int i = 0; i < 12; i++) Lattice(way * (i * 4), way, 4, 0.9f, Yellow, s);
            for (int i = 0; i < 4; i++) Lattice(-way * (i * 4 + 4), way, 4, 0.9f, Yellow, s);
            s.Block(-way * 15 - V(0, 1.6f, 0), V(3.4f, 3.4f, 3.4f), new Coat("9a94a8", Grain.Concrete), 0.2f);
            s.Tube(V(0, 9, 0), way * 40 + V(0, 1, 0), 0.08f, 0.08f, Ink, 4, false);
            s.Tube(V(0, 9, 0), -way * 15 + V(0, 1, 0), 0.08f, 0.08f, Ink, 4, false);
            s.Tube(V(0, 0, 0), V(0, 9, 0), 0.5f, 0.2f, Yellow, 6);
            var hook = way * 34;
            s.Tube(hook, hook + V(0, -17, 0), 0.06f, 0.06f, Ink, 4, false);
            s.Block(hook + V(0, -17.4f, 0), V(0.7f, 1, 0.7f), Tape, 0.1f);
            s.Tube(hook + V(0, -18, 0), hook + V(-2.6f, -20, 0), 0.04f, 0.04f, Ink, 4, false);
            s.Tube(hook + V(0, -18, 0), hook + V(2.6f, -20, 0), 0.04f, 0.04f, Ink, 4, false);
            s.Block(hook + V(0, -20.2f, 0), V(7, 0.12f, 0.6f), Girder, 0.02f);
            s.Block(hook + V(0, -20.5f, 0), V(7, 0.6f, 0.14f), Girder.Shade(0.8f), 0);
            s.Block(hook + V(0, -20.8f, 0), V(7, 0.12f, 0.6f), Girder, 0.02f);
        }

        private void Lattice(Vector3 from, Vector3 along, float length, float wide, Coat coat, ArenaShape shape = null)
        {
            shape ??= Far;
            Vector3 a = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized * wide, b = Vector3.Cross(along, a);
            var corners = new[] { a + b, a - b, -a - b, -a + b };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = from + corners[i], q = from + corners[(i + 1) % 4], up = along * length;
                shape.Tube(p, p + up, 0.13f, 0.13f, coat, 4, false);
                shape.Tube(p, q + up, 0.07f, 0.07f, coat.Shade(0.85f), 3, false);
                shape.Tube(p, q, 0.07f, 0.07f, coat.Shade(0.85f), 3, false);
            }
        }

        private void City()
        {
            for (int ring = 0; ring < 4; ring++)
            {
                int count = 18 + ring * 8;
                for (int i = 0; i < count; i++)
                {
                    float a = (i + Luck(-0.35f, 0.35f)) * Mathf.PI * 2 / count, far = 62 + ring * 48 + Luck(-14, 14), wide = Luck(9, 17) + ring * 2, deep = Luck(9, 17) + ring * 2;
                    float top = ring == 0 ? Luck(-60, -16) : ring == 1 ? Luck(-48, 14) : Luck(-40, 34);
                    var at = V(Mathf.Cos(a) * far, 0, Mathf.Sin(a) * far);
                    var coat = new Coat(new[] { "6a5a94", "5a5a9a", "7a5c8c", "54608f", "8a5f82" }[Random.Next(5)], Grain.Windows, 0.3f);
                    Building(at, wide, deep, top, coat);
                }
            }
            // The streets.
            Far.Quad(V(-300, -159, -300), V(300, -159, -300), V(300, -159, 300), V(-300, -159, 300), Vector3.up, new Coat("ff9a50", Grain.Plain, 0, 0.3f));
        }

        private void Building(Vector3 at, float wide, float deep, float top, Coat coat)
        {
            Far.Box(V(at.x - wide / 2, -160, at.z - deep / 2), V(at.x + wide / 2, top, at.z + deep / 2), coat, 0.4f, coat.Shade(1.2f), 100);
            float w = wide * Luck(0.4f, 0.7f), d = deep * Luck(0.4f, 0.7f), h = Luck(4, 14);
            if (Luck() < 0.6f) Far.Box(V(at.x - w / 2, top, at.z - d / 2), V(at.x + w / 2, top + h, at.z + d / 2), coat, 0.3f, null, 100);
            else (w, h) = (0, 0);
            if (Luck() < 0.45f)
            {
                Far.Tube(V(at.x, top + h, at.z), V(at.x, top + h + 12, at.z), 0.35f, 0.1f, Ink, 5, false);
                Far.Block(V(at.x, top + h + 12, at.z), Vector3.one * 1.1f, new Coat("ff4a3a", Grain.Plain, 0, 1), 0);
            }
            else if (Luck() < 0.4f) // a sign on the side facing the players
            {
                var way = Mathf.Abs(at.x) > Mathf.Abs(at.z) ? Vector3.left * Mathf.Sign(at.x) : Vector3.back * Mathf.Sign(at.z);
                var face = V(at.x, top - 5, at.z) + Vector3.Scale(way, V(wide / 2 + 0.3f, 0, deep / 2 + 0.3f));
                Far.Block(face, Abs(Vector3.Cross(way, Vector3.up)) * 7 + Vector3.up * 3.6f + Abs(way) * 0.5f, new Coat(new[] { "ff4f9a", "3fe0e0", "ffd23f", "8a6aff" }[Random.Next(4)], Grain.Plain, 0, 0.9f), 0.2f, Ink);
            }
        }
    }
}
