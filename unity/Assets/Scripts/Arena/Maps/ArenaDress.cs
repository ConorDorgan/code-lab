using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace FootRace
{
    /// <summary>The light, air and sky an arena is seen in.</summary>
    public sealed class ArenaLight
    {
        public string Sun = "fff1dc", Above = "8a8fb0", Around = "7a7486", Below = "4a3a3a", Haze = "6b3338";
        public float SunPower = 1, Bright = 1, HazeFrom = 60, HazeTo = 260;
        public Vector3 SunWay = new Vector3(-0.35f, 0.85f, -0.4f);
        public string Top = "202040", Under = "101018", Cloud = "ffffff", Disc = "fff1dc";
        public float Clouds, Stars, DiscSize = 0.03f, DiscPower = 1;
        public Vector3? DiscWay; // when the sun that's seen isn't the light that falls
        public string Mist = "101018";
        public float MistFrom = -3, MistDeep = 14;
        public string Under_ = "000000"; // light from below
        public float UnderPower, UnderFrom = -2, UnderReach = 4;
        public string Motes; // things drifting in the air, or null
        public float MotesPower = 1;
        public string Beams = "ffe2a8";
        public float BeamsPower = 0.5f;
        public string SeaDeep = "0a3550", SeaCrest = "1d8c96", SeaSky = "a8d8f5", SeaFoam = "f4ffff";
        public float SeaGlow, Glitter = 2;
    }

    /// <summary>A part that moves by itself. It never touches anyone.</summary>
    public sealed class ArenaPart
    {
        public ArenaShape Shape = new ArenaShape();
        public Vector3 At, Axis = Vector3.up;
        public float Spin;           // degrees a second
        public float Swing, Every;   // degrees each way, and seconds there and back
        public Vector3 Goes;         // drifts this far each way in that time
        public bool Shadow;
        public float Phase;
    }

    /// <summary>
    /// Turns an arena's boxes into something worth looking at, and builds the place round it. What can be touched is never drawn more than a few
    /// centimetres from where it really is. Each arena has its own kind.
    /// </summary>
    public abstract class ArenaDress
    {
        private struct Lamp { public Vector3 At, Colour; public float Reach; public Bounds[] Blocks; }

        /// <summary>The arena, what's round it (no shadows), and lava, water and beams of light.</summary>
        public readonly ArenaShape Solid = new ArenaShape(), Far = new ArenaShape(), Melt = new ArenaShape(), Sea = new ArenaShape(), Beams = new ArenaShape();
        public readonly List<ArenaPart> Parts = new List<ArenaPart>();
        public readonly ArenaLight Light = new ArenaLight();

        protected readonly ArenaMap Map;
        protected readonly Random Random;
        protected ArenaShape S => Solid;
        private readonly List<Lamp> _lamps = new List<Lamp>();
        private readonly List<Bounds> _boxes = new List<Bounds>();
        private readonly Dictionary<(int, int, int, int), int> _done = new Dictionary<(int, int, int, int), int>();
        private readonly List<int> _first = new List<int>(); // a point at each of those places
        private const int Batch = 512;
        private List<int>[] _near;
        private int _wide, _self = -1; // the box being dressed, which never hides its own parts
        private const float Patch = 2, Edge = 50;

        // The house colours.
        protected static readonly Coat Ink = new Coat("191c38", Grain.Plain, 0.3f), Cream = new Coat("fff3da"), Yellow = new Coat("ffc93c", Grain.Plain, 0.3f), Orange = new Coat("ff7a1f", Grain.Chevrons, 0.25f),
            Tape = new Coat("ffc21a", Grain.Hazard, 0.2f), Blue = new Coat("3a7bff", Grain.Plain, 0.3f), Red = new Coat("f0403a", Grain.Plain, 0.3f), Steel = new Coat("8b94a8", Grain.Plain, 0.6f);

        protected ArenaDress(ArenaMap map)
        {
            Map = map;
            Random = new Random(map.Id.Length * 7919 + map.Boxes.Count);
            foreach (var b in map.Boxes) _boxes.Add(new Bounds((Low(b) + High(b)) / 2, High(b) - Low(b)));
            _wide = (int)(Edge * 2 / Patch);
            _near = new List<int>[_wide * _wide];
            for (int i = 0; i < _boxes.Count; i++)
            {
                Vector3 low = _boxes[i].min, high = _boxes[i].max;
                for (int z = Cell(low.z - 1.6f); z <= Cell(high.z + 1.6f); z++)
                    for (int x = Cell(low.x - 1.6f); x <= Cell(high.x + 1.6f); x++) (_near[x + z * _wide] ??= new List<int>()).Add(i);
            }
        }

        public static ArenaDress For(ArenaMap map)
        {
            switch (map.Id)
            {
                case "toy_box": return new ToyBoxDress(map);
                case "topping_out": return new ToppingOutDress(map);
                case "deck_cargo": return new DeckCargoDress(map);
                case "clock_tower": return new ClockTowerDress(map);
                case "crystal_hollow": return new CrystalHollowDress(map);
                case "lantern_row": return new LanternRowDress(map);
                case "lost_temple": return new LostTempleDress(map);
                case "moon_base": return new MoonBaseDress(map);
                default: return new MeltdownDress(map);
            }
        }

        /// <summary>Makes all of it.</summary>
        public void Build()
        {
            for (_self = 0; _self < Map.Boxes.Count; _self++) Dress(Map.Boxes[_self], Low(Map.Boxes[_self]), High(Map.Boxes[_self]));
            Around();
            Shade(Solid, true);
            Shade(Far, false);
            foreach (var part in Parts) Shade(part.Shape, false, part.At);
        }

        protected abstract void Dress(ArenaBox b, Vector3 low, Vector3 high);
        protected abstract void Around();

        protected static Vector3 Low(ArenaBox b) => new Vector3(b.Low.X, b.Low.Y, b.Low.Z);
        protected static Vector3 High(ArenaBox b) => new Vector3(b.High.X, b.High.Y, b.High.Z);
        protected static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        protected float Luck(float from = 0, float to = 1) => from + (to - from) * (float)Random.NextDouble();

        // ---------- Light ----------

        private static int Cell(float at) => Mathf.Clamp((int)((at + Edge) / Patch), 0, (int)(Edge * 2 / Patch) - 1);

        /// <summary>A lamp that lights what's round it. It's worked out once, at the corners of the mesh, so it costs nothing to draw.</summary>
        protected void Shine(Vector3 at, string hex, float power, float reach)
        {
            var c = new Coat(hex).Colour;
            var blocks = new List<Bounds>();
            foreach (var box in _boxes)
            {
                var gap = at - Vector3.Max(box.min, Vector3.Min(box.max, at));
                if (gap.sqrMagnitude < reach * reach) blocks.Add(box);
            }
            _lamps.Add(new Lamp { At = at, Colour = new Vector3(Linear(c.r), Linear(c.g), Linear(c.b)) * power, Reach = reach, Blocks = blocks.ToArray() });
        }

        public static float Linear(byte c) => Mathf.Pow(c / 255f, 2.2f);

        protected bool Inside(Vector3 p)
        {
            var near = _near[Cell(p.x) + Cell(p.z) * _wide];
            if (near == null) return false;
            foreach (int i in near)
            {
                Vector3 low = _boxes[i].min, high = _boxes[i].max;
                if (p.x > low.x && p.x < high.x && p.y > low.y && p.y < high.y && p.z > low.z && p.z < high.z) return true;
            }
            return false;
        }

        /// <summary>Darker corners and lamplight. Most points are the corner of several squares, so each place is only worked out once.</summary>
        private void Shade(ArenaShape shape, bool shadows, Vector3 at = default)
        {
            // Which places there are, then the light at each on every core there is, then back to the points.
            _done.Clear();
            _first.Clear();
            int count = shape.Points.Count;
            var which = new int[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 p = shape.Points[i] + at, n = shape.Normals[i];
                var key = (Mathf.RoundToInt(p.x * 50), Mathf.RoundToInt(p.y * 50), Mathf.RoundToInt(p.z * 50), Mathf.RoundToInt(n.x * 8) + Mathf.RoundToInt(n.y * 8) * 20 + Mathf.RoundToInt(n.z * 8) * 400);
                if (!_done.TryGetValue(key, out which[i]))
                {
                    _done[key] = which[i] = _first.Count;
                    _first.Add(i);
                }
            }
            var lights = new Vector4[_first.Count];
            System.Threading.Tasks.Parallel.For(0, (lights.Length + Batch - 1) / Batch, batch =>
            {
                for (int k = batch * Batch; k < Mathf.Min(lights.Length, (batch + 1) * Batch); k++)
                {
                    Vector3 p = shape.Points[_first[k]] + at, n = shape.Normals[_first[k]];
                    lights[k] = Lamplight(p, n, shadows);
                    lights[k].w = shadows ? Openness(p, n) : 1;
                }
            });
            for (int i = 0; i < count; i++)
            {
                var light = lights[which[i]];
                var spot = shape.Spots[i];
                spot.y *= light.w;
                shape.Spots[i] = spot;
                shape.Lights[i] = new Vector4(light.x, light.y, light.z, shape.Lights[i].w);
            }
        }

        private static bool Blocked(Vector3 from, in Lamp lamp)
        {
            var way = lamp.At - from;
            foreach (var box in lamp.Blocks)
            {
                Vector3 low = box.min, high = box.max;
                float start = 0, end = 1;
                if (Cut(from.x, way.x, low.x, high.x, ref start, ref end) && Cut(from.y, way.y, low.y, high.y, ref start, ref end) && Cut(from.z, way.z, low.z, high.z, ref start, ref end)) return true;
            }
            return false;
        }

        /// <summary>Narrows down the share of the way that's between two sides of a box.</summary>
        private static bool Cut(float from, float way, float low, float high, ref float start, ref float end)
        {
            if (Mathf.Abs(way) < 1e-5f) return from > low && from < high;
            float a = (low - from) / way, b = (high - from) / way;
            if (a > b) (a, b) = (b, a);
            if (a > start) start = a;
            if (b < end) end = b;
            return start < end;
        }

        private float Openness(Vector3 p, Vector3 n)
        {
            Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(n, a);
            int shut = 0;
            for (int k = 0; k < 4; k++)
            {
                var way = n * 0.62f + ((k & 1) == 0 ? a : b) * (k < 2 ? 0.78f : -0.78f);
                if (Inside(p + way * 0.45f)) shut += 2;
                else if (Inside(p + way * 1.4f)) shut++;
            }
            return 1 - 0.085f * shut;
        }

        private Vector4 Lamplight(Vector3 p, Vector3 n, bool shadows)
        {
            var light = Vector3.zero;
            foreach (var lamp in _lamps)
            {
                var to = lamp.At - p;
                float far = to.sqrMagnitude;
                if (far > lamp.Reach * lamp.Reach || far < 0.0001f) continue;
                far = Mathf.Sqrt(far);
                float facing = Vector3.Dot(n, to) / far * 0.8f + 0.2f, fade = 1 - far / lamp.Reach;
                if (facing <= 0) continue;
                float much = facing * fade * fade;
                if (much > 0.01f && shadows && Blocked(p + n * 0.06f, lamp)) much *= 0.12f;
                light += lamp.Colour * much;
            }
            return light;
        }

        // ---------- Boxes ----------

        /// <summary>Whether something else covers all of a bit of a face, so it needn't be drawn and can't flicker against it.</summary>
        protected bool Hidden(Vector3 middle, Vector3 normal, Vector3 half)
        {
            var p = middle + normal * 0.02f;
            var near = _near[Cell(p.x) + Cell(p.z) * _wide];
            if (near == null) return false;
            float x = Mathf.Max(0, Mathf.Abs(half.x) - 0.06f), y = Mathf.Max(0, Mathf.Abs(half.y) - 0.06f), z = Mathf.Max(0, Mathf.Abs(half.z) - 0.06f);
            foreach (int i in near)
            {
                if (i == _self) continue;
                Vector3 low = _boxes[i].min, high = _boxes[i].max;
                if (p.x - x > low.x && p.x + x < high.x && p.y - y > low.y && p.y + y < high.y && p.z - z > low.z && p.z + z < high.z) return true;
            }
            return false;
        }

        protected void Body(Vector3 low, Vector3 high, Coat coat, float bevel = 0.05f, Coat? edge = null, float cell = 2, Coat? top = null) => S.Box(low, high, coat, bevel, edge, cell, Hidden, top);

        /// <summary>The four upright sides of a box: the middle of each, which way it faces, which way is along it, and how wide it is.</summary>
        protected static IEnumerable<(Vector3 Middle, Vector3 Out, Vector3 Along, float Wide)> Sides(Vector3 low, Vector3 high)
        {
            Vector3 m = (low + high) / 2, half = (high - low) / 2;
            foreach (int s in new[] { -1, 1 })
            {
                yield return (V(m.x + half.x * s, m.y, m.z), Vector3.right * s, Vector3.forward, half.z * 2);
                yield return (V(m.x, m.y, m.z + half.z * s), Vector3.forward * s, Vector3.right, half.x * 2);
            }
        }

        /// <summary>Something flat on a side: `wide` along it, `high` up it and standing out by `proud`. It's left out where something's in the way.</summary>
        protected bool Panel(Vector3 at, Vector3 outward, Vector3 along, float wide, float high, float proud, Coat coat, float bevel = 0.02f)
        {
            if (Hidden(at, outward, along * (wide / 2) + Vector3.up * (high / 2)) || Inside(at + outward * 0.25f)) return false;
            S.Block(at, Abs(along) * wide + Vector3.up * high + Abs(outward) * (proud * 2), coat, bevel);
            return true;
        }

        /// <summary>A strip painted on the ground.</summary>
        protected void Paint(float x0, float z0, float x1, float z1, float y, Coat coat) =>
            S.Quad(V(x0, y + 0.006f, z0), V(x1, y + 0.006f, z0), V(x1, y + 0.006f, z1), V(x0, y + 0.006f, z1), Vector3.up, coat);

        /// <summary>A band of something round the edge of a deck, drawn just inside its box.</summary>
        protected void Band(Vector3 low, Vector3 high, float from, float to, Coat coat, float proud = 0.02f)
        {
            float y0 = low.y + from, y1 = low.y + to;
            foreach (int side in new[] { -1, 1 })
            {
                float x = side < 0 ? low.x - proud : high.x + proud, z = side < 0 ? low.z - proud : high.z + proud;
                if (!Hidden(V(x, (y0 + y1) / 2, (low.z + high.z) / 2), Vector3.right * side, V(0, 0.07f, (high.z - low.z) / 2))) S.Quad(V(x, y0, low.z), V(x, y0, high.z), V(x, y1, high.z), V(x, y1, low.z), Vector3.right * side, coat);
                if (!Hidden(V((low.x + high.x) / 2, (y0 + y1) / 2, z), Vector3.forward * side, V((high.x - low.x) / 2, 0.07f, 0))) S.Quad(V(low.x, y0, z), V(high.x, y0, z), V(high.x, y1, z), V(low.x, y1, z), Vector3.forward * side, coat);
            }
        }

        protected void RunWall(Vector3 low, Vector3 high)
        {
            Body(low, high - Vector3.up * 0.22f, Orange, 0.05f, null, 2.5f);
            Body(V(low.x, high.y - 0.22f, low.z), high, Ink, 0.05f, Yellow);
            bool alongX = high.x - low.x > high.z - low.z;
            float length = alongX ? high.x - low.x : high.z - low.z;
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 3.5f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float t = 0.12f + (length - 0.24f) * i / (posts - 1);
                var at = alongX ? V(low.x + t, 0, (low.z + high.z) / 2) : V((low.x + high.x) / 2, 0, low.z + t);
                float thick = (alongX ? high.z - low.z : high.x - low.x) / 2 + 0.03f;
                var half = alongX ? V(0.11f, 0, thick) : V(thick, 0, 0.11f);
                S.Box(V(at.x - half.x, low.y, at.z - half.z), V(at.x + half.x, high.y - 0.2f, at.z + half.z), Ink, 0.02f);
            }
        }

        /// <summary>Boards with a frame round every side.</summary>
        protected void Crate(Vector3 low, Vector3 high, Coat boards, Coat frame, float beam = 0.16f, bool braces = true)
        {
            var inset = Vector3.one * 0.05f;
            Body(low + inset, high - inset, boards, 0.01f);
            Frame(low, high, frame, beam);
            if (!braces) return;
            foreach (int side in new[] { -1, 1 })
            {
                float x = side < 0 ? low.x + 0.03f : high.x - 0.03f, z = side < 0 ? low.z + 0.03f : high.z - 0.03f, w = beam * 0.6f;
                Brace(V(x, low.y + beam, low.z + beam), V(x, high.y - beam, high.z - beam), Vector3.right * side, w, frame);
                Brace(V(low.x + beam, low.y + beam, z), V(high.x - beam, high.y - beam, z), Vector3.forward * side, w, frame);
            }
        }

        private void Brace(Vector3 from, Vector3 to, Vector3 outward, float wide, Coat coat)
        {
            var along = (to - from).normalized;
            var side = Vector3.Cross(outward, along) * wide;
            S.Quad(from - side, to - side, to + side, from + side, outward, coat);
        }

        /// <summary>Beams along all twelve edges of a box.</summary>
        protected void Frame(Vector3 low, Vector3 high, Coat coat, float beam = 0.16f, bool bottom = true)
        {
            var size = high - low;
            for (int axis = 0; axis < 3; axis++)
            {
                int i = (axis + 1) % 3, j = (axis + 2) % 3;
                for (int s = 0; s < 2; s++)
                    for (int t = 0; t < 2; t++)
                    {
                        if (!bottom && (i == 1 && s == 0 || j == 1 && t == 0)) continue;
                        Vector3 a = low, b = high;
                        if (s == 0) b[i] = low[i] + beam; else a[i] = high[i] - beam;
                        if (t == 0) b[j] = low[j] + beam; else a[j] = high[j] - beam;
                        if (axis != 1) { a[axis] += beam * 0.98f; b[axis] -= beam * 0.98f; } // the uprights go right to the corners
                        if (size[axis] > beam * 2) S.Box(a, b, coat, 0.025f, null, 100, Hidden);
                    }
            }
        }

        /// <summary>A step, with a bright edge so it shows from above.</summary>
        protected void Step(Vector3 low, Vector3 high, Coat coat, Coat nose)
        {
            Body(V(low.x, low.y, low.z), V(high.x, high.y - 0.07f, high.z), coat, 0.01f, null, 3);
            Body(V(low.x, high.y - 0.07f, low.z), high, nose, 0.03f, null, 3);
        }

        /// <summary>A low solid barrier: posts, a panel and a rounded cap.</summary>
        protected void Barrier(Vector3 low, Vector3 high, Coat panel, Coat frame, Coat cap)
        {
            bool alongX = high.x - low.x > high.z - low.z;
            var thin = alongX ? V(0, 0, 0.04f) : V(0.04f, 0, 0);
            Body(low + thin, high - thin - Vector3.up * 0.1f, panel, 0.01f);
            S.Box(V(low.x, high.y - 0.13f, low.z), high, cap, 0.05f);
            float length = alongX ? high.x - low.x : high.z - low.z;
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 1.4f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float t = (length - 0.14f) * i / (posts - 1);
                S.Box(alongX ? V(low.x + t, low.y, low.z) : V(low.x, low.y, low.z + t), alongX ? V(low.x + t + 0.14f, high.y - 0.12f, high.z) : V(high.x, high.y - 0.12f, low.z + t + 0.14f), frame, 0.02f);
            }
        }

        /// <summary>A pillar with a foot, a head and a warning band.</summary>
        protected void Pillar(Vector3 low, Vector3 high, Coat coat, Coat band)
        {
            var inset = V(0.08f, 0, 0.08f);
            Body(low + inset, high - inset, coat, 0.1f);
            Body(low, V(high.x, low.y + 0.22f, high.z), Ink, 0.05f);
            Body(V(low.x, high.y - 0.6f, low.z), high, Ink, 0.05f);
            if (high.y - low.y > 2) Band(low + inset, high - inset, 0.9f, 1.3f, band, 0.012f);
        }

        /// <summary>A lamp on a wall or post, that lights what's round it.</summary>
        protected void WallLamp(ArenaShape shape, Vector3 at, Vector3 outward, string hex, float power = 1.4f, float reach = 9)
        {
            var side = Vector3.Cross(Vector3.up, outward);
            shape.Block(at + outward * 0.05f, Abs(side) * 0.7f + Vector3.up * 0.34f + Abs(outward) * 0.1f, Ink, 0.03f);
            shape.Block(at + outward * 0.12f, Abs(side) * 0.56f + Vector3.up * 0.2f + Abs(outward) * 0.12f, new Coat(hex, Grain.Plain, 0, 1), 0.04f);
            Shine(at + outward * 0.6f, hex, power, reach);
        }

        protected static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>A cone of light under a lamp.</summary>
        protected void Beam(Vector3 from, Vector3 to, float start, float end)
        {
            const int sides = 14;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides, b = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 p = V(Mathf.Cos(a), 0, Mathf.Sin(a)), q = V(Mathf.Cos(b), 0, Mathf.Sin(b));
                int n = Beams.Points.Count;
                void Add(Vector3 at, Vector3 way, float down)
                {
                    Beams.Points.Add(at);
                    Beams.Normals.Add(way);
                    Beams.Colours.Add(default);
                    Beams.Spots.Add(new Vector4(down, 0, 0, 0));
                    Beams.Lights.Add(default);
                }
                Add(from + p * start, p, 0);
                Add(from + q * start, q, 0);
                Add(to + q * end, q, 1);
                Add(to + p * end, p, 1);
                foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) Beams.Corners.Add(n + k);
            }
        }

        /// <summary>Level lava or water. rough says how much foam or heat there is at a place.</summary>
        protected static void Pool(ArenaShape shape, float half, float y, float cell, Func<float, float, float> rough, bool lava, float halfLong = 0)
        {
            if (halfLong <= 0) halfLong = half;
            for (float z = -halfLong; z < halfLong - 0.01f; z += cell)
                for (float x = -half; x < half - 0.01f; x += cell)
                {
                    int n = shape.Points.Count;
                    foreach (var (px, pz) in new[] { (x, z), (x, z + cell), (x + cell, z + cell), (x + cell, z) })
                    {
                        shape.Points.Add(V(px, y, pz));
                        shape.Normals.Add(Vector3.up);
                        shape.Colours.Add(default);
                        shape.Spots.Add(new Vector4(0, lava ? rough(px, pz) : 1 - rough(px, pz), 0, 0));
                        shape.Lights.Add(default);
                    }
                    foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) shape.Corners.Add(n + k);
                }
        }

        /// <summary>Lava falling, as the cave has it.</summary>
        protected void Pour(Vector3 from, Vector3 to, float wide)
        {
            foreach (var side in new[] { Vector3.right, Vector3.forward })
            {
                int n = Melt.Points.Count;
                foreach (var at in new[] { from - side * wide, from + side * wide, to + side * wide * 1.3f, to - side * wide * 1.3f })
                {
                    Melt.Points.Add(at);
                    Melt.Normals.Add(Vector3.up);
                    Melt.Colours.Add(default);
                    Melt.Spots.Add(new Vector4(1, 0.45f, 0, 0));
                    Melt.Lights.Add(default);
                }
                foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) Melt.Corners.Add(n + k);
            }
        }

        protected ArenaPart Part(Vector3 at)
        {
            var part = new ArenaPart { At = at };
            Parts.Add(part);
            return part;
        }

        /// <summary>Smooth random hills, from 0 to 1, the same every time.</summary>
        protected static float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float At(int a, int b)
            {
                unchecked
                {
                    uint h = (uint)(a * 374761393 + b * 668265263);
                    h = (h ^ (h >> 13)) * 1274126177;
                    return ((h ^ (h >> 16)) & 0xffff) / 65535f;
                }
            }
            return Mathf.Lerp(Mathf.Lerp(At(ix, iy), At(ix + 1, iy), fx), Mathf.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), fx), fy);
        }
    }
}
