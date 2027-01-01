using System.Collections.Generic;
using FootRace.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootRace
{
    /// <summary>
    /// The cavern round a course: rock walls and roof, holes that let daylight in, a lake of lava below, and columns holding the platforms up.
    /// It's made to fit each course, the same way every time. Nothing here can be touched: Race/Lava.cs decides who has fallen.
    /// </summary>
    public sealed class Cave : MonoBehaviour
    {
        private const float Before = 120, After = 130;   // how far it carries on past each end before it closes
        private const float Closing = 60;                // the length of each rounded end
        private const float HalfWidth = 62, Head = 34;   // metres to each wall, and from the highest platform nearby to the roof
        private const float Step = 6, Chunk = 60;
        private const int Round = 26;                    // pieces from one shore, over the roof, to the other
        private const float HoleEvery = 85, HoleSize = 9;
        private const float Clear = 17;                  // no stalactite over the course hangs lower than this above it
        private const int Sparks = 260;

        private static readonly Color Below = new Color(0.8f, 0.38f, 0.17f);
        private readonly List<Mesh> _made = new List<Mesh>();
        private readonly List<Vector3> _holes = new List<Vector3>();
        private Lava _lava;
        private ModelLibrary _library;
        private IReadOnlyList<Block> _blocks;
        private float _from, _to;
        private float[] _tops;
        private System.Random _random;

        /// <summary>The colour of the light from the lava, which wavers a little.</summary>
        public static Color GroundLight(float time) => Below * (1 + 0.05f * Mathf.Sin(time * 1.7f) + 0.03f * Mathf.Sin(time * 4.3f));

        private void Update() => RenderSettings.ambientGroundColor = GroundLight(Time.time);

        private void OnDestroy()
        {
            foreach (var mesh in _made) Destroy(mesh);
        }

        /// <summary>bottoms are how low each block's model reaches.</summary>
        public void Build(CourseRun run, ModelLibrary library, IReadOnlyDictionary<Block, float> bottoms)
        {
            (_lava, _library, _blocks) = (run.Lava, library, run.Blocks);
            _random = new System.Random(run.Blocks.Count * 7919 + (int)run.Blocks[run.Blocks.Count - 1].Z);
            Measure();
            for (float z = _from + 95, side = 1; z < _to - 60; z += HoleEvery, side = -side)
                _holes.Add(new Vector3(side * (7 + 9 * Luck()), 0, z + (Luck() - 0.5f) * 24));

            for (float z = _from; z < _to; z += Chunk)
            {
                var rock = new Shape();
                Shell(rock, z, Mathf.Min(z + Chunk, _to));
                Hanging(rock, z);
                Standing(rock, z);
                foreach (var b in _blocks)
                    if (b.Z >= z && b.Z < z + Chunk && bottoms.TryGetValue(b, out float bottom)) Column(rock, b, bottom);
                var melt = new Shape();
                Surface(melt, z, Mathf.Min(z + Chunk, _to));
                if (_random.NextDouble() < 0.75) Fall(melt, rock, z + Chunk * Luck());
                foreach (var hole in _holes)
                    if (hole.z >= z && hole.z < z + Chunk) Chimney(rock, hole);
                Put("Rock", rock, library.Rock);
                Put("Lava", melt, library.Lava);
            }
            Shafts();
            Embers();
        }

        private float Luck() => (float)_random.NextDouble();
        private float Luck(float from, float to) => Mathf.Lerp(from, to, Luck());

        // ---------- The space inside ----------

        /// <summary>The highest platform for a good way round each point, smoothed, so the roof follows the course up and down.</summary>
        private void Measure()
        {
            _from = float.MaxValue;
            _to = float.MinValue;
            foreach (var b in _blocks)
            {
                _from = Mathf.Min(_from, (float)(b.Z - b.Length / 2));
                _to = Mathf.Max(_to, (float)(b.Z + b.Length / 2));
            }
            _from -= Before;
            _to += After;
            var highest = new float[Mathf.CeilToInt((_to - _from) / Step) + 2];
            for (int i = 0; i < highest.Length; i++)
            {
                float z = _from + i * Step, near = float.MaxValue;
                highest[i] = float.MinValue;
                foreach (var b in _blocks)
                {
                    float away = Mathf.Abs((float)b.Z - z) - (float)b.Length / 2;
                    if (away < 45) highest[i] = Mathf.Max(highest[i], (float)b.Y);
                    if (highest[i] == float.MinValue && away < near) near = away;
                }
                if (highest[i] > float.MinValue) continue;
                foreach (var b in _blocks)
                    if (Mathf.Abs((float)b.Z - z) - b.Length / 2 <= near) highest[i] = Mathf.Max(highest[i], (float)b.Y);
            }
            _tops = new float[highest.Length];
            for (int i = 0; i < highest.Length; i++)
            {
                float sum = 0;
                for (int j = i - 5; j <= i + 5; j++) sum += highest[Mathf.Clamp(j, 0, highest.Length - 1)];
                _tops[i] = sum / 11;
            }
        }

        private float Top(float z)
        {
            float at = Mathf.Clamp((z - _from) / Step, 0, _tops.Length - 1.001f);
            return Mathf.Lerp(_tops[(int)at], _tops[(int)at + 1], at - (int)at);
        }

        private float Level(float z) => (float)_lava.Height(z);

        /// <summary>A place on the rock. round goes from 0 at one shore, over the roof, to 1 at the other.</summary>
        private Vector3 Wall(float z, float round)
        {
            float end = Mathf.Clamp01(Mathf.Min(z - _from, _to - z) / Closing), size = Mathf.Sqrt(1 - (1 - end) * (1 - end));
            float angle = round * Mathf.PI, across = Mathf.Cos(angle), up = Mathf.Sin(angle), low = Level(z) - 3;
            float wide = HalfWidth + 12 * (Noise(z * 0.021f, across > 0 ? 3 : 9) - 0.4f), high = Top(z) + Head + 9 * (Noise(z * 0.03f, 40) - 0.3f) - low;
            var at = new Vector3(Mathf.Sign(across) * Mathf.Pow(Mathf.Abs(across), 0.62f) * wide, Mathf.Pow(Mathf.Max(0, up), 0.72f) * high, 0);
            // Big bulges with ledges in them, pushed in and out from the middle.
            float bulge = Noise(z * 0.055f + 20, at.y * 0.07f + at.x * 0.045f + 50) * 2 - 1, small = Noise(z * 0.17f, at.y * 0.2f + at.x * 0.16f + 90) * 2 - 1;
            float ledge = Mathf.Abs(Mathf.Repeat(at.y * 0.09f + z * 0.004f, 1) - 0.5f) * 2;
            float push = bulge * 7 + small * 2.6f + (Mathf.Abs(across) > 0.4f ? ledge * 3 : 0);
            var middle = new Vector3(0, high * 0.45f, 0);
            at += (at - middle).normalized * push;
            if (Mathf.Abs(at.x) < 50 && Mathf.Abs(across) > 0.75f) at.x = Mathf.Sign(across) * 50;
            at *= Mathf.Max(size, 0.02f);
            at.y += low;
            at.z = z + small * 1.8f * size;
            return at;
        }

        private static float Noise(float x, float y) => Mathf.PerlinNoise(x + 113.7f, y + 57.3f);

        // ---------- The parts ----------

        private void Shell(Shape rock, float from, float to)
        {
            for (float z = from; z < to - 0.01f; z += Step)
            {
                float next = Mathf.Min(z + Step, to);
                for (int i = 0; i < Round; i++)
                {
                    float p = (float)i / Round, q = (float)(i + 1) / Round;
                    Vector3 a = Wall(z, p), b = Wall(z, q), c = Wall(next, q), d = Wall(next, p), middle = (a + b + c + d) / 4;
                    if (IsHole(middle)) continue;
                    if ((i + (int)(z / Step) & 1) == 0) { Face(rock, a, d, b); Face(rock, b, d, c); }
                    else { Face(rock, a, c, b); Face(rock, a, d, c); }
                }
            }
        }

        private bool IsHole(Vector3 at)
        {
            if (at.y < Top(at.z) + Clear) return false;
            foreach (var hole in _holes)
                if (new Vector2(at.x - hole.x, at.z - hole.z).sqrMagnitude < HoleSize * HoleSize) return true;
            return false;
        }

        /// <summary>How high the roof is over a place near the middle.</summary>
        private float Roof(float x, float z)
        {
            float low = 0.1f, high = 0.9f; // x goes down as round goes up
            for (int i = 0; i < 14; i++)
            {
                float half = (low + high) / 2;
                if (Wall(z, half).x > x) low = half; else high = half;
            }
            return Wall(z, low).y;
        }

        /// <summary>The rough rim of a hole, and the rock that daylight comes down through.</summary>
        private void Chimney(Shape rock, Vector3 hole)
        {
            const int sides = 15;
            var rings = new Vector3[4, sides];
            for (int s = 0; s < sides; s++)
            {
                float angle = s * Mathf.PI * 2 / sides;
                var way = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 At(float far, float up)
                {
                    var at = hole + way * far;
                    at.y = Roof(at.x, at.z) + up;
                    return at;
                }
                rings[0, s] = At(HoleSize * 2.3f, 3.5f);
                rings[1, s] = At(HoleSize * Luck(1.15f, 1.4f), Luck(-2.6f, -1));
                rings[2, s] = At(HoleSize * Luck(0.68f, 0.95f), Luck(-2.4f, 0.5f));
                rings[3, s] = rings[2, s] + way * Luck(0, 2) + Vector3.up * Luck(11, 14);
            }
            for (int r = 0; r < 3; r++)
                for (int s = 0; s < sides; s++)
                {
                    int t = (s + 1) % sides;
                    Face(rock, rings[r, s], rings[r, t], rings[r + 1, s]);
                    Face(rock, rings[r, t], rings[r + 1, t], rings[r + 1, s]);
                }
        }

        private void Face(Shape rock, Vector3 a, Vector3 b, Vector3 c)
        {
            var middle = (a + b + c) / 3;
            float light = 0.78f + 0.44f * Noise(middle.x * 0.31f + middle.z * 0.27f, middle.y * 0.4f + middle.z * 0.11f);
            rock.Flat(a, b, c, Level, light);
        }

        /// <summary>A rough spike or column. It goes from one place to another, with the size it has at five points on the way.</summary>
        private void Spike(Shape rock, Vector3 from, Vector3 to, float[] sizes, float wide = 1, float longer = 1, int sides = 7)
        {
            int rings = sizes.Length;
            var at = new Vector3[rings, sides];
            float turn = Luck() * 6.28f;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    float angle = turn + (s + (r & 1) * 0.5f) * Mathf.PI * 2 / sides, size = sizes[r] * Luck(0.82f, 1.18f);
                    at[r, s] = Vector3.Lerp(from, to, (float)r / (rings - 1)) + new Vector3(Mathf.Cos(angle) * size * wide, 0, Mathf.Sin(angle) * size * longer);
                }
            bool down = to.y < from.y;
            for (int r = 0; r < rings - 1; r++)
                for (int s = 0; s < sides; s++)
                {
                    int t = (s + 1) % sides;
                    Vector3 a = at[r, s], b = at[r, t], c = at[r + 1, s], d = at[r + 1, t];
                    if (down) { Face(rock, a, b, c); Face(rock, b, d, c); }
                    else { Face(rock, a, c, b); Face(rock, b, c, d); }
                }
        }

        private void Hanging(Shape rock, float from)
        {
            for (int i = 0; i < 15; i++)
            {
                float z = from + Luck() * Chunk;
                if (z < _from + 30 || z > _to - 30) continue;
                var root = Wall(z, Luck(0.2f, 0.8f));
                if (IsHole(root) || IsHole(root + Vector3.right * 5) || IsHole(root + Vector3.left * 5)) continue;
                float most = root.y - (Mathf.Abs(root.x) < 42 ? Top(z) + Clear : Level(z) + 12), length = Mathf.Min(Luck(6, 24), most), size = Luck(0.13f, 0.2f) * length + 0.6f;
                if (length < 4) continue;
                Spike(rock, root + Vector3.up * 3, root + Vector3.down * length, new[] { size * 1.7f, size, size * 0.62f, size * 0.3f, 0.05f });
            }
        }

        /// <summary>Spires at the sides and low rocks out in the lava, kept away from the course.</summary>
        private void Standing(Shape rock, float from)
        {
            for (int i = 0; i < 16; i++)
            {
                bool tall = i < 7;
                float z = from + Luck() * Chunk, x = (Luck() < 0.5f ? -1 : 1) * (tall ? Luck(38, 56) : Luck(3, 50)), size = tall ? Luck(2.6f, 5.5f) : Luck(1.2f, 3.4f);
                float high = tall ? Luck(7, 26) : Luck(0.7f, 2.4f);
                if (z < _from + 45 || z > _to - 45 || !IsFree(x, z, size * 1.5f + 5)) continue;
                var foot = new Vector3(x, Level(z) - 2.5f, z);
                Spike(rock, foot, foot + new Vector3(Luck(-1.5f, 1.5f), high + 2.5f, Luck(-1.5f, 1.5f)),
                    tall ? new[] { size * 1.5f, size, size * 0.72f, size * 0.42f, 0.1f } : new[] { size * 1.4f, size, size * 0.6f, 0.05f });
            }
        }

        private bool IsFree(float x, float z, float gap)
        {
            foreach (var b in _blocks)
            {
                float slides = b.Kind == PlatformKind.Sliding ? 12 : b.Dangers.Count > 0 ? 9 : b.Is != null && b.Is.Moves ? 4 : 0;
                if (Mathf.Abs(b.Plan.Top.X - x) < b.Width / 2 + gap + slides && Mathf.Abs((float)b.Z - z) < b.Length / 2 + gap) return false;
            }
            return true;
        }

        /// <summary>Holds up a platform that hangs in the air. Big islands already reach the lava.</summary>
        private void Column(Shape rock, Block block, float bottom)
        {
            float x = block.Plan.Top.X, z = (float)block.Z, lava = Level(z);
            if (bottom < lava + 0.5f) return;
            foreach (var b in _blocks) // another platform is in the way
                if (b != block && b.Y < block.Y && Mathf.Abs(b.Plan.Top.X - x) < (b.Width + block.Width) / 2 && Mathf.Abs((float)(b.Z - block.Z)) < (b.Length + block.Length) / 2) return;
            float wide = Mathf.Clamp((float)block.Width * 0.17f, 1, 7), longer = Mathf.Clamp((float)block.Length * 0.17f, 1, 7);
            Spike(rock, new Vector3(x, lava - 2.5f, z), new Vector3(x, bottom + 0.7f, z), new[] { 1.7f, 1.15f, 0.86f, 0.84f, 1.1f }, wide, longer, 8);
        }

        private void Surface(Shape melt, float from, float to)
        {
            const float side = 78, across = 13, along = 7.5f;
            for (float z = from; z < to - 0.01f; z += along)
                for (float x = -side; x < side; x += across)
                {
                    float next = Mathf.Min(z + along, to), low = Level(z), high = Level(next);
                    float Heat(float at) => 0.3f * Mathf.InverseLerp(38, 60, Mathf.Abs(at)); // hotter along the shore
                    melt.Plain(new Vector3(x, low, z), new Vector3(x, high, next), new Vector3(x + across, high, next), new Vector3(x + across, low, z),
                        new Vector2(0, Heat(x)), new Vector2(0, Heat(x + across)));
                }
        }

        /// <summary>Lava pouring out of the wall into the lake.</summary>
        private void Fall(Shape melt, Shape rock, float z)
        {
            if (z < _from + 70 || z > _to - 70) return;
            bool left = Luck() < 0.5f;
            float round = Luck(0.13f, 0.2f);
            var spring = Wall(z, left ? 1 - round : round);
            float inward = left ? 1 : -1, wide = Luck(2, 3.6f), lava = Level(z);
            spring.x += inward * 0.4f;
            const int parts = 7;
            var was = spring - Vector3.right * inward * 5;
            var crag = spring - Vector3.right * inward * 4; // the rock it comes out of
            Spike(rock, crag + Vector3.down * 11, crag + Vector3.up * 9, new[] { 1.5f, 5, wide + 4, wide + 3.6f, 1.5f }, 1, 1.25f, 9);
            for (int i = 0; i < parts; i++)
            {
                float t = (i + 1f) / parts;
                var at = new Vector3(spring.x + inward * 4.5f * Mathf.Sqrt(t), Mathf.Lerp(spring.y, lava - 1, t * t * 0.6f + t * 0.4f), z);
                float w = wide * (1 + 0.25f * t), v = wide * (1 + 0.25f * i / parts);
                Vector3 a = Vector3.forward * v, b = Vector3.forward * w, bulge = Vector3.right * inward * 0.9f;
                melt.Plain(was - a, at - b, at + bulge, was + bulge, new Vector2(1, 0.1f), new Vector2(1, 0.3f));
                melt.Plain(was + bulge, at + bulge, at + b, was + a, new Vector2(1, 0.3f), new Vector2(1, 0.1f));
                was = at;
            }
        }

        private void Shafts()
        {
            var light = new Shape();
            foreach (var hole in _holes)
            {
                float top = Top(hole.z) + Head + 2, low = Level(hole.z);
                Vector3 from = new Vector3(hole.x, top, hole.z), lean = new Vector3(0.2f, -1, 0.24f) * (top - low);
                const int sides = 18;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides, b = (i + 1) * Mathf.PI * 2 / sides;
                    Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), q = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                    light.Smooth(from + p * HoleSize * 0.85f, from + q * HoleSize * 0.85f, from + lean + q * HoleSize * 1.7f, from + lean + p * HoleSize * 1.7f, p, q);
                }
            }
            Put("Daylight", light, _library.Shaft);
        }

        private void Embers()
        {
            var sparks = new Shape();
            for (int i = 0; i < Sparks; i++) sparks.Dot(new Vector3(Luck(), Luck(), Luck()), Luck());
            var made = Put("Embers", sparks, _library.Embers);
            made.bounds = new Bounds(Vector3.zero, Vector3.one * 5000); // they go with the camera
        }

        private Mesh Put(string what, Shape shape, Material material)
        {
            var mesh = shape.Make(what);
            _made.Add(mesh);
            var made = new GameObject(what);
            made.transform.SetParent(transform, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mesh;
        }

        /// <summary>A mesh on its way to being made.</summary>
        private sealed class Shape
        {
            private const float Pattern = 1 / 17f; // metres across the pattern picture

            private readonly List<Vector3> _points = new List<Vector3>(), _normals = new List<Vector3>();
            private readonly List<Vector4> _spots = new List<Vector4>();
            private readonly List<int> _corners = new List<int>();

            public void Flat(Vector3 a, Vector3 b, Vector3 c, System.Func<float, float> level, float light)
            {
                var way = Vector3.Cross(b - a, c - a);
                if (way.sqrMagnitude < 1e-6f) return;
                way.Normalize();
                float x = Mathf.Abs(way.x), y = Mathf.Abs(way.y), z = Mathf.Abs(way.z);
                void Add(Vector3 p)
                {
                    var on = y > x && y > z ? new Vector2(p.x, p.z) : x > z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    Corner(p, way, new Vector4(on.x * Pattern, on.y * Pattern, p.y - level(p.z), light));
                }
                Add(a);
                Add(b);
                Add(c);
            }

            /// <summary>Four corners in order. The first two have one flow, and the others the other.</summary>
            public void Plain(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 one, Vector2 other)
            {
                int n = _points.Count;
                Point(a, Vector3.up, one);
                Point(b, Vector3.up, one);
                Point(c, Vector3.up, other);
                Point(d, Vector3.up, other);
                Square(n);
            }

            /// <summary>Two corners at the top and the two under them.</summary>
            public void Smooth(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector3 next)
            {
                int n = _points.Count;
                Point(a, normal, Vector4.zero);
                Point(b, next, Vector4.zero);
                Point(c, next, new Vector4(1, 0));
                Point(d, normal, new Vector4(1, 0));
                Square(n);
            }

            public void Dot(Vector3 at, float luck)
            {
                int n = _points.Count;
                Point(at, Vector3.up, new Vector4(-1, -1, luck));
                Point(at, Vector3.up, new Vector4(-1, 1, luck));
                Point(at, Vector3.up, new Vector4(1, 1, luck));
                Point(at, Vector3.up, new Vector4(1, -1, luck));
                Square(n);
            }

            private void Square(int n) => _corners.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });

            private void Corner(Vector3 at, Vector3 normal, Vector4 spot)
            {
                _corners.Add(_points.Count);
                Point(at, normal, spot);
            }

            private void Point(Vector3 at, Vector3 normal, Vector4 spot)
            {
                _points.Add(at);
                _normals.Add(normal);
                _spots.Add(spot);
            }

            public Mesh Make(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = _points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(_points);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _spots);
                mesh.SetTriangles(_corners, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
