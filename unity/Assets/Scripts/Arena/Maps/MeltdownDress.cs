using UnityEngine;

namespace FootRace
{
    /// <summary>A foundry at night: dark steel, brick furnaces and everything lit by the pit.</summary>
    public sealed class MeltdownDress : ArenaDress
    {
        private static readonly Coat Floor = new Coat("857a86", Grain.Plate, 0.45f), Side = new Coat("574a5c", Grain.Concrete), Wall = new Coat("6a5f7c", Grain.Ribs, 0.3f), Lower = new Coat("3c3f63", Grain.Plain, 0.3f),
            Deck = new Coat("8a90ac", Grain.Plate, 0.5f), Teal = new Coat("23a0a4", Grain.Plain, 0.4f), Brick = new Coat("a5533f", Grain.Brick, 0.05f), Hot = new Coat("ff9a2e", Grain.Plain, 0, 1), Iron = new Coat("4a4660", Grain.Rock, 0.4f);

        public MeltdownDress(ArenaMap map) : base(map)
        {
            var l = Light;
            (l.Sun, l.SunPower, l.SunWay) = ("ffd9b8", 1.0f, new Vector3(0.28f, 0.9f, -0.33f));
            (l.Above, l.Around, l.Below, l.Bright) = ("7a78a8", "8a5f6c", "d8662c", 0.72f);
            (l.Haze, l.HazeFrom, l.HazeTo) = ("4a2338", 30, 130);
            (l.Top, l.Under, l.Mist, l.MistFrom, l.MistDeep) = ("2a1730", "2a1016", "ff6a1c", -1.6f, 9);
            (l.Under_, l.UnderPower, l.UnderFrom, l.UnderReach) = ("ff7a2a", 0.55f, -1.5f, 3.2f);
            (l.Motes, l.MotesPower) = ("ff9838", 1);
            (l.Beams, l.BeamsPower) = ("9fbcff", 0.16f);
        }

        protected override void Dress(ArenaBox b, Vector3 low, Vector3 high)
        {
            switch (b.Look)
            {
                case "floor": Body(low, high, Side, 0.06f, Yellow, 1.5f, Floor); break;
                case "wall":
                    Body(low, V(high.x, 1.3f, high.z), Lower, 0, null, 2.5f);
                    Body(V(low.x, 1.3f, low.z), high, Wall, 0.02f, null, 2.5f);
                    break;
                case "hung":
                    Body(low, high, Side.Shade(1.3f), 0.08f, Yellow, 1.2f, Deck);
                    Band(low, high, 0.06f, 0.44f, Tape);
                    break;
                case "ingot": Body(low, high, Iron, 0.18f, new Coat("ff8a3a", Grain.Plain, 0.2f, 0.25f), 1.5f, Iron.Shade(1.5f)); break;
                case "deck":
                    Body(low, high, Deck, 0.03f, null, 1.5f);
                    Band(low, high, 0.05f, 0.35f, Tape);
                    break;
                case "stairs": Step(low, high, Lower.Shade(1.3f), Yellow); break;
                case "crate": Crate(low, high, new Coat("2f7f95", Grain.Ribs, 0.35f), Yellow, 0.14f, false); break;
                case "pillar": Pillar(low, high, new Coat("7d86a8", Grain.Plain, 0.4f), Tape); break;
                case "rail": Barrier(low, high, Teal, Ink, Yellow); break;
                case "cover": Block(low, high); break;
                case "machine": Machine(low, high); break;
                case "furnace": Furnace(low, high); break;
                case "run": RunWall(low, high); break;
                default: Body(low, high, Floor); break;
            }
        }

        /// <summary>A poured barrier with a striped top.</summary>
        private void Block(Vector3 low, Vector3 high)
        {
            Body(low, high - Vector3.up * 0.28f, new Coat("a9a3b4", Grain.Concrete), 0.08f);
            Body(V(low.x, high.y - 0.28f, low.z), high, Tape, 0.08f, Yellow);
        }

        private void Machine(Vector3 low, Vector3 high)
        {
            var m = (low + high) / 2;
            Body(low, V(high.x, low.y + 0.25f, high.z), Ink, 0.05f);
            Body(low + V(0.07f, 0.2f, 0.07f), high - V(0.07f, 0.3f, 0.07f), Teal, 0.12f);
            Body(V(low.x, high.y - 0.32f, low.z), high, Yellow, 0.08f);
            bool alongX = high.x - low.x > high.z - low.z;
            foreach (int side in new[] { -1, 1 })
            {
                var outward = alongX ? Vector3.forward * side : Vector3.right * side;
                var face = V(alongX ? m.x : side < 0 ? low.x : high.x, 0, alongX ? side < 0 ? low.z : high.z : m.z) - outward * 0.05f;
                if (Hidden(face + V(0, 1.2f, 0), outward, Vector3.zero)) continue;
                var across = Vector3.Cross(Vector3.up, outward);
                Vector3 On(float x, float y) => face + across * x + Vector3.up * (low.y + y);
                float tall = high.y - low.y;
                S.Block(On(0, tall * 0.55f), Abs(across) * 1.1f + Vector3.up * 0.55f + Abs(outward) * 0.08f, Ink, 0.03f);
                for (int i = 0; i < 4; i++) S.Block(On(-0.39f + i * 0.26f, tall * 0.55f), Abs(across) * 0.16f + Vector3.up * 0.42f + Abs(outward) * 0.12f, Hot, 0.02f); // a grille with fire behind it
                S.Tube(On(0.85f, tall * 0.35f), On(0.85f, tall * 0.35f) + outward * 0.05f, 0.2f, 0.2f, Cream, 12);
                S.Tube(On(-0.85f, tall * 0.35f), On(-0.85f, tall * 0.35f) + outward * 0.05f, 0.14f, 0.14f, Red, 10);
                Shine(On(0, tall * 0.5f) + outward * 0.5f, "ff8a30", 1.1f, 4.5f);
            }
        }

        private void Furnace(Vector3 low, Vector3 high)
        {
            float z = low.z > 0 ? low.z : high.z;
            var outward = low.z > 0 ? Vector3.back : Vector3.forward;
            Body(low, high - Vector3.up * 0.4f, Brick, 0.06f);
            Body(V(low.x, high.y - 0.4f, low.z), high, new Coat("8a90ac", Grain.Plate, 0.5f), 0.08f, Yellow);
            Band(low, high, high.y - low.y - 0.36f, high.y - low.y - 0.06f, Tape);
            var mouth = V(0, 1.15f, z) + outward * 0.02f;
            S.Ring(mouth, outward, Vector3.up, 1.0f, 1.35f, 0.08f, Ink, 20);
            S.Plate(mouth, outward, Vector3.up, ArenaShape.Round(1.02f, 20), 0.03f, Hot, null, false);
            for (int i = -2; i <= 2; i++) S.Block(mouth + V(i * 0.38f, 0, 0) + outward * 0.03f, V(0.07f, 2 * Mathf.Sqrt(Mathf.Max(0, 1 - i * i * 0.144f)), 0.05f), Ink, 0.01f);
            foreach (int side in new[] { -1, 1 })
            {
                S.Tube(V(side * 2.6f, 2.2f, z), V(side * 2.6f, 2.2f, z) + outward * 0.06f, 0.42f, 0.42f, Yellow, 16);
                S.Tube(V(side * 2.6f, 2.2f, z), V(side * 2.6f, 2.2f, z) + outward * 0.08f, 0.32f, 0.32f, Cream, 16);
                Body(V(side * 3.7f - 0.25f, low.y, Mathf.Min(z, z + outward.z * 0.05f)), V(side * 3.7f + 0.25f, high.y - 0.4f, Mathf.Max(z, z + outward.z * 0.05f)), Lower, 0.02f);
            }
            Shine(mouth + outward * 1.2f, "ff7a22", 3.2f, 11);
        }

        protected override void Around()
        {
            // Paint on the floor: round the pit, and each end's colour.
            foreach (int s in new[] { -1, 1 })
            {
                Paint(-9, s * 7.75f - 0.3f, 9, s * 7.75f + 0.3f, 0, Tape);
                Paint(s * 9.35f - 0.3f, -6.8f, s * 9.35f + 0.3f, 6.8f, 0, Tape);
                var team = s < 0 ? Blue : Red;
                Paint(s * 16.6f - 0.12f, -17.6f, s * 16.6f + 0.12f, 17.6f, 0, team);
                S.Box(V(s > 0 ? 21.94f : -22, 3.6f, -17.9f), V(s > 0 ? 22 : -21.94f, 4.3f, 17.9f), team, 0.01f);
                for (int i = -1; i <= 1; i += 2) S.Ring(V(s * 19.4f, 3.012f, i * 6.3f), Vector3.up, Vector3.forward, 0.7f, 0.95f, 0, team, 20);
            }
            S.Ring(V(0, 3.012f, 0), Vector3.up, Vector3.forward, 2.5f, 2.75f, 0, Cream, 32);
            S.Ring(V(0, 3.012f, 0), Vector3.up, Vector3.forward, 1.1f, 1.3f, 0, Yellow, 24);

            // Columns, pipes and lamps on the walls.
            foreach (int s in new[] { -1, 1 })
            {
                for (float x = -19; x <= 19.1f; x += 5.43f) Column(V(x, 0, s * 18), Vector3.back * s);
                for (float z = -13.5f; z <= 13.6f; z += 9) Column(V(s * 22, 0, z), Vector3.left * s);
                for (int i = 0; i < 2; i++) Far.Pipe(0.2f, i == 0 ? Teal : new Coat("c0683a", Grain.Plain, 0.5f), 9, V(-21.6f, 6.4f + i * 0.55f, s * 17.55f), V(21.6f, 6.4f + i * 0.55f, s * 17.55f));
                foreach (float x in new[] { -16.3f, -8.2f, 8.2f, 16.3f }) WallLamp(S, V(x, 4.7f, s * 18), Vector3.back * s, "ffb45e", 2.4f, 12);
                foreach (float z in new[] { -9.0f, 9 }) WallLamp(S, V(s * 21.95f, 5.1f, z), Vector3.left * s, "ffb45e", 2.2f, 11);
                WallLamp(S, V(s * 21.95f, 1.9f, 4.2f), Vector3.left * s, s < 0 ? "5a94ff" : "ff5a4a", 1.6f, 6);
                WallLamp(S, V(s * 21.95f, 1.9f, -4.2f), Vector3.left * s, s < 0 ? "5a94ff" : "ff5a4a", 1.6f, 6);
                // A fan in each end wall.
                var hub = V(s * 21.9f, 6.9f, 0);
                S.Ring(hub, Vector3.left * s, Vector3.up, 1.55f, 1.9f, 0.3f, s < 0 ? Blue : Red, 28);
                S.Plate(hub + Vector3.right * s * 0.06f, Vector3.left * s, Vector3.up, ArenaShape.Round(1.6f, 24), 0.02f, new Coat("14121f"), null, false);
                var fan = Part(hub);
                (fan.Axis, fan.Spin) = (Vector3.right, 140 * s);
                fan.Shape.Tube(V(-0.15f, 0, 0), V(0.15f, 0, 0), 0.28f, 0.28f, Yellow, 12);
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.PI * 2 / 5;
                    Vector3 r = V(0, Mathf.Cos(a), Mathf.Sin(a)), t = V(0.12f, -Mathf.Sin(a) * 0.32f, Mathf.Cos(a) * 0.32f);
                    fan.Shape.Quad(r * 0.25f - t * 0.6f, r * 1.45f - t, r * 1.45f + t, r * 0.25f + t * 0.6f, Vector3.right, Steel);
                    fan.Shape.Quad(r * 0.25f - t * 0.6f, r * 1.45f - t, r * 1.45f + t, r * 0.25f + t * 0.6f, Vector3.left, Steel);
                }
            }

            // The pit.
            Pool(Melt, 10, -2.4f, 2, (x, z) => Mathf.Max(Mathf.Abs(x) > 7.5f ? 0.3f : 0, Mathf.Abs(z) > 5.5f ? 0.3f : 0), true, 8);
            foreach (float x in new[] { -6.5f, 0, 6.5f })
                foreach (float z in new[] { -4.5f, 4.5f }) Shine(V(x, -0.9f, z), "ff6a1e", 2.6f, 11);
            foreach (int s in new[] { -1, 1 })
            {
                // Ladles that never run dry.
                var at = V(s * 7.4f, 13, s * 5.3f);
                Far.Tube(at + Vector3.up * 0.2f, at + Vector3.up * 3.4f, 1.3f, 1.75f, Iron.Shade(1.2f), 14);
                Far.Ring(at + Vector3.up * 3.2f, Vector3.up, Vector3.forward, 1.5f, 1.95f, 0.35f, Yellow, 18);
                Far.Ring(at + Vector3.up * 1.6f, Vector3.up, Vector3.forward, 1.5f, 1.7f, 0.3f, Ink, 18);
                foreach (int t in new[] { -1, 1 }) Far.Tube(at + V(t * 1.75f, 2.4f, 0), at + V(t * 0.5f, 8, 0), 0.1f, 0.1f, Ink, 6);
                Pour(at + Vector3.up * 0.3f, V(at.x, -2.6f, at.z), 0.42f);
                Shine(V(at.x, 3.2f, at.z), "ff7a22", 2.4f, 9);
                Shine(V(at.x, 9, at.z), "ff7a22", 2, 9);
            }

            // The crane, and the chains it holds the slab with.
            foreach (int s in new[] { -1, 1 })
            {
                Far.Box(V(-34, 14.6f, s * 10 - 0.5f), V(34, 15.6f, s * 10 + 0.5f), Yellow.Shade(0.9f), 0.06f, null, 4);
                Far.Box(V(-34, 15.6f, s * 10 - 0.75f), V(34, 15.75f, s * 10 + 0.75f), Ink, 0.03f, null, 6);
                Far.Box(V(s * 1.5f - 0.35f, 15.75f, -11), V(s * 1.5f + 0.35f, 17, 11), Yellow, 0.06f, null, 4);
            }
            Far.Box(V(-2.4f, 15.2f, -1.8f), V(2.4f, 17.4f, 1.8f), Teal, 0.15f, Yellow);
            Far.Tube(V(0, 12.4f, 0), V(0, 15.3f, 0), 0.32f, 0.32f, Ink, 10);
            Far.Box(V(-0.7f, 11.4f, -0.35f), V(0.7f, 12.6f, 0.35f), Tape, 0.12f, Yellow);
            foreach (int s in new[] { -1, 1 }) // a frame that keeps the chains apart, over everyone's heads
            {
                Far.Box(V(-4, 9.15f, s * 3.35f - 0.15f), V(4, 9.45f, s * 3.35f + 0.15f), Yellow, 0.04f);
                Far.Box(V(s * 3.85f - 0.14f, 9.17f, -3.3f), V(s * 3.85f + 0.14f, 9.43f, 3.3f), Yellow, 0.04f);
            }
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    S.Box(V(x * 3.84f - 0.14f, 2.98f, z * 3.34f - 0.14f), V(x * 3.84f + 0.14f, 3.06f, z * 3.34f + 0.14f), Ink, 0.02f);
                    Chain(V(x * 3.85f, 3.05f, z * 3.35f), V(x * 3.85f, 9.2f, z * 3.35f));
                    Chain(V(x * 3.85f, 9.4f, z * 3.35f), V(x * 0.3f, 11.6f, z * 0.2f));
                }

            // The rest of the works, over the top of the walls.
            Coat far = new Coat("4a3c5e", Grain.Ribs), dark = new Coat("2c2542", Grain.Concrete);
            Far.Box(V(-46, -4, -42), V(46, 30, -41), far, 0, null, 6);
            Far.Box(V(-46, -4, 41), V(46, 30, 42), far, 0, null, 6);
            Far.Box(V(-46, -4, -42), V(-45, 30, 42), far, 0, null, 6);
            Far.Box(V(45, -4, -42), V(46, 30, 42), far, 0, null, 6);
            for (float x = -40; x <= 40; x += 10)
            {
                Truss(V(x, 24, -41), V(x, 24, 41));
                if (x < 40) Far.Quad(V(x + 2.5f, 27.9f, -36), V(x + 7.5f, 27.9f, -36), V(x + 7.5f, 27.9f, 36), V(x + 2.5f, 27.9f, 36), Vector3.down, new Coat("7f9ae8", Grain.Plain, 0, 0.75f)); // skylights
            }
            Far.Quad(V(-46, 28, -42), V(46, 28, -42), V(46, 28, 42), V(-46, 28, 42), Vector3.down, dark);
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    Stack(V(x * 32, 0, z * 28), 6.2f, 21);
                    Stack(V(x * 12, 0, z * 32), 4.4f, 17);
                }
            foreach (int s in new[] { -1, 1 }) Stack(V(s * 34, 0, 0), 5.4f, 19);
            foreach (float x in new[] { -13.5f, 13.5f }) Beam(V(x, 27, -x * 0.4f), V(x - 7, 0, -x * 0.4f + 8), 2.6f, 4.6f);
        }

        private void Column(Vector3 foot, Vector3 outward)
        {
            var side = Abs(Vector3.Cross(Vector3.up, outward)) * 0.35f;
            Vector3 a = foot - side, b = foot + side + outward * 0.07f;
            S.Box(Vector3.Min(a, b), Vector3.Max(a, b) + Vector3.up * 8.9f, Lower.Shade(1.35f), 0.03f, null, 2);
            Vector3 c = foot - side * 1.3f, d = foot + side * 1.3f + outward * 0.08f;
            S.Box(Vector3.Min(c, d), Vector3.Max(c, d) + Vector3.up * 0.5f, Tape, 0.02f);
        }

        private void Chain(Vector3 from, Vector3 to)
        {
            int links = 22;
            for (int i = 0; i < links; i++)
            {
                Vector3 a = Vector3.Lerp(from, to, (float)i / links), b = Vector3.Lerp(from, to, (i + 0.82f) / links);
                Far.Tube(a, b, i % 2 == 0 ? 0.075f : 0.05f, i % 2 == 0 ? 0.075f : 0.05f, i % 2 == 0 ? Steel : Ink, 5, false);
            }
        }

        private void Truss(Vector3 from, Vector3 to)
        {
            var coat = new Coat("5c5480", Grain.Plain, 0.2f);
            Far.Box(from - V(0.25f, 0.25f, 0), to + V(0.25f, 0.25f, 0), coat, 0, null, 12);
            Far.Box(from + V(-0.25f, 2.6f, 0), to + V(0.25f, 3.1f, 0), coat, 0, null, 12);
            for (float z = from.z; z < to.z - 1; z += 4)
            {
                Far.Tube(V(from.x, from.y, z), V(from.x, from.y + 2.8f, z + 2), 0.12f, 0.12f, coat, 4, false);
                Far.Tube(V(from.x, from.y + 2.8f, z + 2), V(from.x, from.y, z + 4), 0.12f, 0.12f, coat, 4, false);
            }
        }

        /// <summary>A blast furnace, glowing at the seams.</summary>
        private void Stack(Vector3 foot, float wide, float tall)
        {
            var coat = new Coat(Luck() < 0.5f ? "7a4a56" : "4d5f86", Grain.Ribs, 0.3f);
            Far.Tube(foot, foot + V(0, tall * 0.72f, 0), wide, wide * 0.92f, coat, 18, false);
            Far.Tube(foot + V(0, tall * 0.72f, 0), foot + V(0, tall, 0), wide * 0.92f, wide * 0.45f, coat.Shade(0.8f), 18);
            foreach (float y in new[] { 0.52f, 0.7f }) Far.Ring(foot + V(0, tall * y, 0), Vector3.up, Vector3.forward, wide * 0.9f, wide * 1.06f, 0.5f, y > 0.6f ? Tape : Ink, 18);
            Far.Ring(foot + V(0, tall * 0.61f, 0), Vector3.up, Vector3.forward, wide * 0.9f, wide * 0.99f, 0.55f, Hot, 18);
            Far.Tube(foot + V(0, tall, 0), foot + V(0, 27, 0), wide * 0.22f, wide * 0.2f, Ink, 10, false);
            var way = new Vector3(-foot.x, 0, -foot.z).normalized;
            Shine(foot + way * (wide + 2) + V(0, tall * 0.62f, 0), "ff7a2a", 1.8f, 15);
        }
    }
}
