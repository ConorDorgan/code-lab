using UnityEngine;

namespace FootRace
{
    /// <summary>The inside of a great clock: brass, teal walls and dark wood, lit through its four faces.</summary>
    public sealed class ClockTowerDress : ArenaDress
    {
        private static readonly Coat Brass = new Coat("e0a63c", Grain.Plain, 0.8f), Copper = new Coat("c9683c", Grain.Plain, 0.7f), Wood = new Coat("8f5638", Grain.Planks, 0.2f), Boards = new Coat("b08a66", Grain.Planks, 0.25f), Tiles = new Coat("b3a888", Grain.Checks, 0.4f),
            Wall = new Coat("2f7a7c", Grain.Brick, 0.15f), Dado = new Coat("5e3226", Grain.Planks, 0.25f), Dial = new Coat("ffe9b0", Grain.Plain, 0, 0.9f), Iron = new Coat("3a3550", Grain.Plain, 0.5f);

        public ClockTowerDress(ArenaMap map) : base(map)
        {
            var l = Light;
            (l.Sun, l.SunPower, l.SunWay) = ("ffe6bc", 1.0f, new Vector3(-0.3f, 0.9f, 0.3f));
            (l.Above, l.Around, l.Below, l.Bright) = ("b8a290", "80788a", "4a6488", 0.62f);
            (l.Haze, l.HazeFrom, l.HazeTo) = ("5a4038", 25, 120);
            (l.Top, l.Under, l.Mist, l.MistFrom, l.MistDeep) = ("5a4038", "101c30", "0c1a2c", -4, 15);
            (l.Motes, l.MotesPower) = ("ffd890", 0.4f);
            (l.Beams, l.BeamsPower) = ("ffd890", 0.3f);
        }

        protected override void Dress(ArenaBox b, Vector3 low, Vector3 high)
        {
            switch (b.Look)
            {
                case "floor": Body(low, high, Dado, 0.05f, Brass, 1.6f, Tiles); break;
                case "wall":
                    Body(V(low.x, low.y, low.z), V(high.x, 1.4f, high.z), Dado, 0, null, 2);
                    Body(V(low.x, 1.4f, low.z), high, Wall, 0, null, 2);
                    break;
                case "table":
                    Body(low, high, Brass.Shade(0.8f), 0.08f, Brass, 1.2f, new Coat("c98a4a", Grain.Planks, 0.3f));
                    Band(low, high, 0.1f, 0.4f, Copper);
                    break;
                case "deck":
                    Body(low, high, Boards, 0.03f, Brass, 1.6f);
                    Band(low, high, 0.04f, high.y - low.y - 0.04f, Brass, 0.025f);
                    break;
                case "stairs": Step(low, high, Wood, Brass); break;
                case "crate": Crate(low, high, Wood, Brass, 0.14f); break;
                case "pillar": Pillar(low, high, Copper, Brass); break;
                case "rail": Barrier(low, high, new Coat("2d8a86", Grain.Plain, 0.3f), Brass, Brass); break;
                case "weight": Weight(low, high); break;
                case "cog": Cogs(low, high); break;
                case "run": RunWall(low, high); break;
                default: Body(low, high, Boards); break;
            }
        }

        /// <summary>A case with the wheels showing on its long sides.</summary>
        private void Cogs(Vector3 low, Vector3 high)
        {
            Body(low + Vector3.one * 0.04f, high - Vector3.one * 0.04f, Iron, 0.03f);
            Frame(low, high, Brass, 0.14f);
            bool alongX = high.x - low.x > high.z - low.z;
            var m = (low + high) / 2;
            float length = alongX ? high.x - low.x : high.z - low.z, r = Mathf.Min((high.y - low.y) * 0.5f, length * 0.25f) - 0.17f;
            foreach (int s in new[] { -1, 1 })
            {
                var outward = alongX ? Vector3.forward * s : Vector3.right * s;
                var face = m + Vector3.Scale(outward, (high - low) / 2 - Vector3.one * 0.03f);
                var across = alongX ? Vector3.right : Vector3.forward;
                foreach (int k in new[] { -1, 1 })
                {
                    var at = face + across * (k * (length / 2 - r - 0.2f));
                    if (Hidden(at, outward, Vector3.zero)) continue;
                    S.Plate(at, outward, Vector3.up, ArenaShape.Gear(r, 12, r * 0.18f), 0.05f, k < 0 ? Brass : Copper, null, false);
                    S.Plate(at + outward * 0.02f, outward, Vector3.up, ArenaShape.Round(r * 0.3f, 10), 0.04f, Iron, null, false);
                }
            }
        }

        private void Weight(Vector3 low, Vector3 high)
        {
            Body(V(low.x, -2.6f, low.z), V(high.x, high.y, high.z), Copper, 0.2f, Brass);
            foreach (float y in new[] { -1.6f, 0.2f, 1.8f }) S.Box(V(low.x - 0.03f, y, low.z - 0.03f), V(high.x + 0.03f, y + 0.3f, high.z + 0.03f), Brass, 0.05f);
            Body(V(low.x + 0.5f, low.y, low.z + 0.5f), V(high.x - 0.5f, -2.5f, high.z - 0.5f), Iron, 0);
        }

        protected override void Around()
        {
            // An inlaid compass on the table and a numbered dial round the floor.
            S.Ring(V(0, 3.012f, 0), Vector3.up, Vector3.forward, 2.6f, 2.85f, 0, Brass, 36);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6, r = 2.25f;
                S.Block(V(Mathf.Sin(a) * r, 3.008f, Mathf.Cos(a) * r), V(0.18f, 0.01f, 0.18f) * (i % 3 == 0 ? 1.8f : 1), Iron, 0);
            }
            foreach (int s in new[] { -1, 1 })
            {
                var team = s < 0 ? Red : Blue;
                S.Box(V(-12.95f, 1.4f, s > 0 ? 12.95f : -13), V(12.95f, 1.75f, s > 0 ? 13 : -12.95f), team, 0.01f);
                S.Box(V(-12.95f, 4.6f, s > 0 ? 12.95f : -13), V(12.95f, 4.95f, s > 0 ? 13 : -12.95f), team, 0.01f);
                Paint(-3.4f, s * 9.1f - 0.12f, 9, s * 9.1f + 0.12f, 0, team);
                S.Box(V(s > 0 ? 12.95f : -13, 1.4f, -12.95f), V(s > 0 ? 13 : -12.95f, 1.6f, 12.95f), Brass, 0.01f);
                // Lamps under the balconies and on the walls.
                foreach (float x in new[] { -10f, 0, 7 }) { S.Block(V(s * x, 2.58f, s * 10.8f), V(0.7f, 0.08f, 0.7f), new Coat("ffd890", Grain.Plain, 0, 1), 0.02f); Shine(V(s * x, 2.2f, s * 10.8f), "ffcc8c", 1.9f, 6.5f); }
                foreach (float z in new[] { -6f, 3 }) { S.Block(V(s * 11, 2.58f, z), V(0.7f, 0.08f, 0.7f), new Coat("ffd890", Grain.Plain, 0, 1), 0.02f); Shine(V(s * 11, 2.2f, z), "ffcc8c", 1.7f, 6); }
                foreach (float x in new[] { -5.5f, 6.4f }) { S.Block(V(s * x, 5.88f, s * 11), V(0.7f, 0.06f, 0.7f), new Coat("ffd890", Grain.Plain, 0, 1), 0.02f); Shine(V(s * x, 5.5f, s * 11), "ffcc8c", 1.9f, 6); }
            }

            // The four faces, seen from behind, with their hands.
            var turns = new[] { Vector3.back, Vector3.left, Vector3.forward, Vector3.right };
            for (int i = 0; i < 4; i++)
            {
                var inward = turns[i];
                var at = -inward * 12.96f + V(0, 11.3f, 0);
                var side = Vector3.Cross(Vector3.up, inward);
                S.Plate(at, inward, Vector3.up, ArenaShape.Round(3.3f, 36), 0.02f, Dial, null, false);
                S.Ring(at + inward * 0.05f, inward, Vector3.up, 3.2f, 3.7f, 0.16f, Brass, 36);
                S.Ring(at + inward * 0.03f, inward, Vector3.up, 2.2f, 2.3f, 0.03f, Iron, 36);
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6;
                    Vector3 way = side * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a), across = Vector3.Cross(way, inward) * (k % 3 == 0 ? 0.14f : 0.07f);
                    S.Quad(at + way * 2.4f - across + inward * 0.03f, at + way * 3 - across + inward * 0.03f, at + way * 3 + across + inward * 0.03f, at + way * 2.4f + across + inward * 0.03f, inward, Iron);
                }
                Shine(at + inward * 2.5f, "ffd890", 2.3f, 13);
                foreach (var (length, wide, spin) in new[] { (2.7f, 0.13f, 6f), (1.8f, 0.2f, 0.5f) })
                {
                    var hand = Part(at + inward * (spin > 1 ? 0.14f : 0.1f));
                    (hand.Axis, hand.Spin, hand.Phase) = (inward, -spin, 0.4f);
                    var tip = Vector3.up * length;
                    hand.Shape.Quad(-side * wide - Vector3.up * 0.6f, side * wide - Vector3.up * 0.6f, tip + side * 0.03f, tip - side * 0.03f, inward, Iron);
                    hand.Shape.Plate(Vector3.zero, inward, Vector3.up, ArenaShape.Round(0.3f, 14), 0.06f, Brass, null, false);
                }
            }

            Wheels();
            // The roof and its bell.
            for (int i = 0; i < 4; i++)
            {
                var way = turns[i];
                var side = Vector3.Cross(Vector3.up, way);
                Far.Triangle(-way * 14 - side * 14 + V(0, 15, 0), -way * 14 + side * 14 + V(0, 15, 0), V(0, 30, 0), Vector3.down + way, Wood.Shade(0.8f));
                Far.Pipe(0.35f, Wood, 6, -way * 13.6f - side * 13.6f + V(0, 15, 0), V(0, 29.4f, 0));
                Far.Box(Vector3.Min(-way * 13.9f - side * 14, -way * 13.2f + side * 14) + V(0, 14.6f, 0), Vector3.Max(-way * 13.9f - side * 14, -way * 13.2f + side * 14) + V(0, 15.4f, 0), Brass, 0.1f, null, 3);
            }
            foreach (int s in new[] { -1, 1 }) Far.Box(V(-13.5f, 16.8f, s * 3 - 0.4f), V(13.5f, 17.6f, s * 3 + 0.4f), Wood, 0.08f, null, 3);
            var bell = Part(V(0, 17.4f, 0));
            (bell.Axis, bell.Swing, bell.Every) = (Vector3.right, 13, 3.6f);
            var c = bell.Shape;
            var sizes = new[] { (0f, 0.5f), (-0.4f, 1.3f), (-1.6f, 1.6f), (-2.6f, 2f), (-3.2f, 2.6f) };
            for (int i = 0; i + 1 < sizes.Length; i++) c.Tube(V(0, sizes[i + 1].Item1, 0), V(0, sizes[i].Item1, 0), sizes[i + 1].Item2, sizes[i].Item2, Brass, 20, false);
            c.Ring(V(0, -3.2f, 0), Vector3.up, Vector3.forward, 2.2f, 2.65f, 0.2f, Copper, 20);
            c.Ball(V(0, -3.4f, 0), Vector3.one * 0.5f, Iron, 10, 7);
            Shine(V(0, 13.2f, 0), "ffce80", 1.8f, 12);

            // The shaft: chains, wheels and a blue glow from a long way down.
            foreach (int s in new[] { -1, 1 })
            {
                Far.Quad(V(-13, -4, s * 13), V(13, -4, s * 13), V(13, -30, s * 13), V(-13, -30, s * 13), Vector3.back * s, Wall);
                Far.Quad(V(s * 13, -4, -13), V(s * 13, -4, 13), V(s * 13, -30, 13), V(s * 13, -30, -13), Vector3.left * s, Wall);
                Far.Plate(V(s * 6, -7, s * 2), Vector3.up, Vector3.forward, ArenaShape.Gear(4.6f, 20, 0.5f), 0.6f, Brass);
                Far.Tube(V(s * 1.9f, -26, -s * 1.9f), V(s * 1.9f, 2.4f, -s * 1.9f), 0.05f, 0.05f, Steel, 5, false);
                Far.Tube(V(s * 1.9f, -13, -s * 1.9f), V(s * 1.9f, -9, -s * 1.9f), 0.8f, 0.8f, Copper, 14);
            }
            Far.Quad(V(-13, -18, -13), V(13, -18, -13), V(13, -18, 13), V(-13, -18, 13), Vector3.up, new Coat("2a7ab0", Grain.Plain, 0, 0.35f));
            Shine(V(0, -5, 0), "4aa8e8", 1.8f, 12);
            for (int i = 0; i < 4; i++) { var way = turns[i]; Beam(-way * 12 + V(0, 11.3f, 0), way * 5 + V(0, 1, 0), 2.6f, 3.4f); }
        }

        /// <summary>Big wheels turning in the corners, over everyone's heads and against the walls.</summary>
        private void Wheels()
        {
            foreach (int s in new[] { -1, 1 })
            {
                Wheel(V(s * 12.75f, 12.2f, s * 6.4f), Vector3.left * s, 2.6f, 18, 12, Copper);
                Wheel(V(s * 12.75f, 12.9f, s * 10.35f), Vector3.left * s, 1.6f, 11, -19.6f, Brass);
                Wheel(V(s * 7.6f, 12.6f, -s * 12.75f), Vector3.forward * s, 2.9f, 20, -10, Brass);
                Wheel(V(s * 11.2f, 10.2f, -s * 12.7f), Vector3.forward * s, 1.5f, 10, 20, Copper);
            }
        }

        private void Wheel(Vector3 at, Vector3 facing, float radius, int teeth, float spin, Coat coat)
        {
            var part = Part(at);
            (part.Axis, part.Spin) = (facing, spin);
            var m = part.Shape;
            // A rim with teeth, spokes and a hub, so light gets through it.
            m.Ring(Vector3.zero, facing, Vector3.up, radius * 0.72f, radius * 0.9f, 0.24f, coat, teeth * 2);
            var side = Vector3.Cross(Vector3.up, facing);
            for (int i = 0; i < teeth; i++)
            {
                float a = i * Mathf.PI * 2 / teeth;
                Vector3 way = side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a), across = Vector3.Cross(way, facing) * (radius * 0.75f / teeth);
                m.Quad(way * radius * 0.88f - across + facing * 0.12f, way * radius - across * 0.7f + facing * 0.12f, way * radius + across * 0.7f + facing * 0.12f, way * radius * 0.88f + across + facing * 0.12f, facing, coat);
                m.Quad(way * radius - across * 0.7f + facing * 0.12f, way * radius + across * 0.7f + facing * 0.12f, way * radius + across * 0.7f - facing * 0.12f, way * radius - across * 0.7f - facing * 0.12f, way, coat);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2 / 5;
                Vector3 way = side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a), across = Vector3.Cross(way, facing) * radius * 0.07f;
                m.Quad(way * radius * 0.1f - across * 1.5f + facing * 0.08f, way * radius * 0.76f - across + facing * 0.08f, way * radius * 0.76f + across + facing * 0.08f, way * radius * 0.1f + across * 1.5f + facing * 0.08f, facing, coat.Shade(0.85f));
            }
            m.Plate(facing * 0.04f, facing, Vector3.up, ArenaShape.Round(radius * 0.2f, 14), 0.3f, Iron, null, false);
        }
    }
}
