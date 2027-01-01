using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootRace
{
    /// <summary>The patterns Arena.shader can draw on a surface. The numbers are the shader's.</summary>
    public enum Grain { Plain, Plate, Planks, Concrete, Rock, Hazard, Ribs, Crystal, Brick, Windows, Chevrons, Checks, Grass }

    /// <summary>What a part is painted with.</summary>
    public struct Coat
    {
        public Color32 Colour;
        public Grain Grain;
        public float Shine, Glow; // 0 to 1, and how much light it gives off

        public Coat(string hex, Grain grain = Grain.Plain, float shine = 0.15f, float glow = 0)
        {
            int n = Convert.ToInt32(hex, 16);
            Colour = new Color32((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);
            (Grain, Shine, Glow) = (grain, shine, glow);
        }

        public Coat Shade(float k)
        {
            var c = this;
            c.Colour = new Color32((byte)Mathf.Clamp(Colour.r * k, 0, 255), (byte)Mathf.Clamp(Colour.g * k, 0, 255), (byte)Mathf.Clamp(Colour.b * k, 0, 255), 255);
            return c;
        }
    }

    /// <summary>
    /// A mesh on its way to being made, out of bevelled boxes, tubes, plates and so on. It has no Unity calls that need the engine until Make,
    /// so the look of an arena can be drawn and checked outside Unity too.
    /// </summary>
    public sealed class ArenaShape
    {
        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Color32> Colours = new List<Color32>();         // a is the glow
        public readonly List<Vector4> Spots = new List<Vector4>();           // the grain, corner shading, and the place on the face in metres
        public readonly List<Vector4> Lights = new List<Vector4>();          // light from lamps, and the shine
        public readonly List<int> Corners = new List<int>();

        /// <summary>Where things go: set these to build something in its own space.</summary>
        public Vector3 Origin = Vector3.zero, Right = Vector3.right, Up = Vector3.up, Forward = Vector3.forward;

        public int Triangles => Corners.Count / 3;

        /// <summary>Builds from here, turned this many degrees about the upright, until Home.</summary>
        public void At(Vector3 origin, float turn = 0)
        {
            float a = turn * Mathf.Deg2Rad;
            Origin = origin;
            Right = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a));
            Up = Vector3.up;
            Forward = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
        }

        public void Home() { (Origin, Right, Up, Forward) = (Vector3.zero, Vector3.right, Vector3.up, Vector3.forward); }

        private Vector3 Place(Vector3 p) => Origin + Right * p.x + Up * p.y + Forward * p.z;
        private Vector3 Way(Vector3 v) => Right * v.x + Up * v.y + Forward * v.z;

        // ---------- Faces ----------

        private void Point(Vector3 at, Vector3 normal, Coat coat, float u, float v)
        {
            Points.Add(Place(at));
            Normals.Add(Way(normal));
            var c = coat.Colour;
            c.a = (byte)Mathf.Clamp(coat.Glow * 255, 0, 255);
            Colours.Add(c);
            Spots.Add(new Vector4((int)coat.Grain, 1, u, v));
            Lights.Add(new Vector4(0, 0, 0, coat.Shine));
        }

        /// <summary>Four corners in order. It faces `out`, whichever way round they are.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Coat coat)
        {
            float u = (b - a).magnitude, v = (d - a).magnitude;
            var normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-10f) normal = Vector3.Cross(c - a, d - a);
            if (normal.sqrMagnitude < 1e-10f) return;
            normal = normal.normalized;
            bool flip = Vector3.Dot(normal, outward) < 0;
            if (flip) normal = -normal;
            int n = Points.Count;
            Point(a, normal, coat, 0, 0);
            Point(b, normal, coat, u, 0);
            Point(c, normal, coat, u, v);
            Point(d, normal, coat, 0, v);
            Two(n, n + 1, n + 2, n + 3, flip);
        }

        private void Two(int a, int b, int c, int d, bool flip)
        {
            if (flip) (b, d) = (d, b);
            Corners.Add(a); Corners.Add(b); Corners.Add(c);
            Corners.Add(a); Corners.Add(c); Corners.Add(d);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Coat coat)
        {
            var normal = Vector3.Cross(b - a, c - a).normalized;
            if (normal.sqrMagnitude < 0.5f) return;
            bool flip = Vector3.Dot(normal, outward) < 0;
            if (flip) normal = -normal;
            int n = Points.Count;
            Point(a, normal, coat, a.x + a.z, a.y);
            Point(b, normal, coat, b.x + b.z, b.y);
            Point(c, normal, coat, c.x + c.z, c.y);
            Corners.Add(n); Corners.Add(flip ? n + 2 : n + 1); Corners.Add(flip ? n + 1 : n + 2);
        }

        // ---------- Boxes ----------

        /// <summary>
        /// A box with cut edges, which catch the light. Big faces are split into squares of about `cell` metres, for the lamps' light to fall off across.
        /// skip says whether a bit of a face can't be seen, from its middle, which way it faces and how far it reaches from there.
        /// </summary>
        public void Box(Vector3 low, Vector3 high, Coat coat, float bevel = 0.04f, Coat? edge = null, float cell = 100, Func<Vector3, Vector3, Vector3, bool> skip = null, Coat? top = null)
        {
            var size = high - low;
            float b = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.45f);
            var rim = edge ?? coat.Shade(1.18f);
            for (int axis = 0; axis < 3; axis++)
            {
                int i = (axis + 1) % 3, j = (axis + 2) % 3;
                if (axis == 0) (i, j) = (2, 1); // so v runs up the sides
                if (axis == 2) (i, j) = (0, 1);
                for (int side = -1; side <= 1; side += 2)
                {
                    var normal = Vector3.zero;
                    normal[axis] = side;
                    float w = size[i] - 2 * b, h = size[j] - 2 * b;
                    int across = Mathf.Max(1, Mathf.RoundToInt(w / cell)), up = Mathf.Max(1, Mathf.RoundToInt(h / cell));
                    var paint = axis == 1 && side > 0 && top.HasValue ? top.Value : coat;
                    for (int p = 0; p < across; p++)
                        for (int q = 0; q < up; q++)
                        {
                            Vector3 Corner(int x, int y)
                            {
                                var at = Vector3.zero;
                                at[axis] = side > 0 ? high[axis] : low[axis];
                                at[i] = low[i] + b + w * x / across;
                                at[j] = low[j] + b + h * y / up;
                                return at;
                            }
                            Vector3 a = Corner(p, q), c = Corner(p + 1, q + 1);
                            if (skip != null && skip((a + c) / 2, normal, (c - a) / 2)) continue;
                            int n = Points.Count;
                            Point(a, normal, paint, w * p / across, h * q / up);
                            Point(Corner(p + 1, q), normal, paint, w * (p + 1) / across, h * q / up);
                            Point(c, normal, paint, w * (p + 1) / across, h * (q + 1) / up);
                            Point(Corner(p, q + 1), normal, paint, w * p / across, h * (q + 1) / up);
                            var turn = Vector3.Cross(Corner(p + 1, q) - a, c - a);
                            Two(n, n + 1, n + 2, n + 3, Vector3.Dot(turn, normal) < 0);
                        }
                }
            }
            if (b < 0.004f) return;
            // The cut edges, one for each pair of faces.
            for (int axis = 0; axis < 3; axis++)
            {
                int i = (axis + 1) % 3, j = (axis + 2) % 3;
                for (int s = -1; s <= 1; s += 2)
                    for (int t = -1; t <= 1; t += 2)
                    {
                        Vector3 Corner(bool far, bool onI)
                        {
                            var at = Vector3.zero;
                            at[axis] = far ? high[axis] - b : low[axis] + b;
                            at[i] = s > 0 ? high[i] - (onI ? 0 : b) : low[i] + (onI ? 0 : b);
                            at[j] = t > 0 ? high[j] - (onI ? b : 0) : low[j] + (onI ? b : 0);
                            return at;
                        }
                        var outward = Vector3.zero;
                        outward[i] = s;
                        outward[j] = t;
                        var middle = (Corner(false, true) + Corner(true, false)) / 2;
                        var reach = Vector3.zero;
                        reach[axis] = size[axis] / 2 - b;
                        if (skip != null && skip(middle, outward.normalized, reach)) continue;
                        Quad(Corner(false, true), Corner(true, true), Corner(true, false), Corner(false, false), outward, rim);
                    }
            }
            for (int k = 0; k < 8; k++) // and the corners
            {
                var way = new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) / 2 - 1);
                var tip = new Vector3(way.x > 0 ? high.x : low.x, way.y > 0 ? high.y : low.y, way.z > 0 ? high.z : low.z);
                if (skip != null && skip(tip - way * (b * 0.6f), way.normalized, Vector3.zero)) continue;
                Triangle(tip - new Vector3(0, way.y, way.z) * b, tip - new Vector3(way.x, 0, way.z) * b, tip - new Vector3(way.x, way.y, 0) * b, way, rim);
            }
        }

        /// <summary>A box from its middle and size, for props.</summary>
        public void Block(Vector3 middle, Vector3 size, Coat coat, float bevel = 0.03f, Coat? edge = null, float cell = 100) => Box(middle - size / 2, middle + size / 2, coat, bevel, edge, cell);

        // ---------- Round things ----------

        private static void Across(Vector3 along, out Vector3 a, out Vector3 b)
        {
            a = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            b = Vector3.Cross(along, a);
        }

        /// <summary>A pipe, cone or drum from one place to another.</summary>
        public void Tube(Vector3 from, Vector3 to, float start, float end, Coat coat, int sides = 10, bool caps = true, Coat? cap = null)
        {
            var along = (to - from).normalized;
            Across(along, out var a, out var b);
            float length = (to - from).magnitude, slope = (start - end) / Mathf.Max(0.001f, length);
            int n = Points.Count;
            for (int i = 0; i <= sides; i++)
            {
                float t = i * Mathf.PI * 2 / sides;
                var way = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                var normal = (way + along * slope).normalized;
                Point(from + way * start, normal, coat, t * start, 0);
                Point(to + way * end, normal, coat, t * start, length);
            }
            bool flip = Vector3.Dot(Vector3.Cross(Points[n + 1] - Points[n], Points[n + 3] - Points[n]), Normals[n]) < 0 || Vector3.Dot(Vector3.Cross(Points[n + 3] - Points[n], Points[n + 2] - Points[n]), Normals[n]) < 0;
            for (int i = 0; i < sides; i++) Two(n + i * 2, n + i * 2 + 1, n + i * 2 + 3, n + i * 2 + 2, flip);
            if (!caps) return;
            for (int e = 0; e < 2; e++)
            {
                float r = e == 0 ? start : end;
                if (r < 0.01f) continue;
                var at = e == 0 ? from : to;
                for (int i = 0; i < sides; i++)
                {
                    float t = i * Mathf.PI * 2 / sides, u = (i + 1) * Mathf.PI * 2 / sides;
                    Triangle(at, at + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * r, at + (a * Mathf.Cos(u) + b * Mathf.Sin(u)) * r, e == 0 ? -along : along, cap ?? coat);
                }
            }
        }

        /// <summary>A pipe with bends, through these places.</summary>
        public void Pipe(float thick, Coat coat, int sides, params Vector3[] way)
        {
            for (int i = 0; i + 1 < way.Length; i++)
            {
                Tube(way[i], way[i + 1], thick, thick, coat, sides, i == 0 || i + 2 == way.Length);
                if (i > 0) Ball(way[i], Vector3.one * (thick * 1.25f), coat, sides, 5);
            }
        }

        public void Ball(Vector3 middle, Vector3 size, Coat coat, int sides = 12, int rings = 7)
        {
            int n = Points.Count;
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float up = Mathf.PI * r / rings, round = s * Mathf.PI * 2 / sides;
                    var way = new Vector3(Mathf.Sin(up) * Mathf.Cos(round), Mathf.Cos(up), Mathf.Sin(up) * Mathf.Sin(round));
                    Point(middle + Vector3.Scale(way, size), new Vector3(way.x / size.x, way.y / size.y, way.z / size.z).normalized, coat, round, up);
                }
            int row = sides + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++) Two(n + r * row + s, n + r * row + s + 1, n + (r + 1) * row + s + 1, n + (r + 1) * row + s, false);
        }

        /// <summary>A flat shape with a thickness. outline is seen from `facing`, with `up` upwards; it has to be star-shaped about its middle.</summary>
        public void Plate(Vector3 middle, Vector3 facing, Vector3 up, IReadOnlyList<Vector2> outline, float thick, Coat coat, Coat? rim = null, bool back = true)
        {
            var across = Vector3.Cross(up, facing);
            Vector3 On(Vector2 p, float depth) => middle + across * p.x + up * p.y + facing * depth;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 p = outline[i], q = outline[(i + 1) % outline.Count];
                Triangle(On(Vector2.zero, thick / 2), On(p, thick / 2), On(q, thick / 2), facing, coat);
                if (back) Triangle(On(Vector2.zero, -thick / 2), On(p, -thick / 2), On(q, -thick / 2), -facing, coat);
                if (thick <= 0) continue;
                var side = q - p;
                var outward = across * side.y - up * side.x;
                if (Vector3.Dot(outward, across * (p.x + q.x) + up * (p.y + q.y)) < 0) outward = -outward;
                Quad(On(p, -thick / 2), On(q, -thick / 2), On(q, thick / 2), On(p, thick / 2), outward, rim ?? coat);
            }
        }

        public static List<Vector2> Round(float radius, int sides)
        {
            var all = new List<Vector2>(sides);
            for (int i = 0; i < sides; i++) all.Add(new Vector2(Mathf.Cos(i * Mathf.PI * 2 / sides), Mathf.Sin(i * Mathf.PI * 2 / sides)) * radius);
            return all;
        }

        public static List<Vector2> Gear(float radius, int teeth, float tooth)
        {
            var all = new List<Vector2>(teeth * 4);
            for (int i = 0; i < teeth; i++)
                for (int k = 0; k < 4; k++)
                {
                    float a = (i + new[] { 0, 0.18f, 0.5f, 0.68f }[k]) * Mathf.PI * 2 / teeth;
                    all.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (k == 1 || k == 2 ? radius : radius - tooth));
                }
            return all;
        }

        /// <summary>A flat ring, like a rim or a painted circle.</summary>
        public void Ring(Vector3 middle, Vector3 facing, Vector3 up, float inner, float outer, float thick, Coat coat, int sides = 24, float from = 0, float share = 1)
        {
            var across = Vector3.Cross(up, facing);
            Vector3 On(float angle, float radius, float depth) => middle + (across * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius + facing * depth;
            for (int i = 0; i < sides; i++)
            {
                float a = from + i * Mathf.PI * 2 * share / sides, b = from + (i + 1) * Mathf.PI * 2 * share / sides;
                var outward = across * Mathf.Cos((a + b) / 2) + up * Mathf.Sin((a + b) / 2);
                Quad(On(a, inner, thick / 2), On(b, inner, thick / 2), On(b, outer, thick / 2), On(a, outer, thick / 2), facing, coat);
                if (thick <= 0) continue;
                Quad(On(a, inner, -thick / 2), On(b, inner, -thick / 2), On(b, outer, -thick / 2), On(a, outer, -thick / 2), -facing, coat);
                Quad(On(a, outer, -thick / 2), On(b, outer, -thick / 2), On(b, outer, thick / 2), On(a, outer, thick / 2), outward, coat);
                Quad(On(a, inner, -thick / 2), On(b, inner, -thick / 2), On(b, inner, thick / 2), On(a, inner, thick / 2), -outward, coat);
            }
        }

        /// <summary>A rough spike or lump of rock, with the size it has at each of a few places on the way.</summary>
        public void Spike(Vector3 from, Vector3 to, IReadOnlyList<float> sizes, Coat coat, System.Random random, int sides = 7, float rough = 0.18f)
        {
            int rings = sizes.Count;
            var along = (to - from).normalized;
            Across(along, out var a, out var b);
            var at = new Vector3[rings, sides];
            float turn = (float)random.NextDouble() * 6.28f;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    float angle = turn + (s + (r & 1) * 0.5f * Mathf.Min(1, rough * 6)) * Mathf.PI * 2 / sides, size = sizes[r] * (1 + rough * (2 * (float)random.NextDouble() - 1));
                    at[r, s] = Vector3.Lerp(from, to, (float)r / (rings - 1)) + (a * Mathf.Cos(angle) + b * Mathf.Sin(angle)) * size;
                }
            for (int r = 0; r < rings - 1; r++)
                for (int s = 0; s < sides; s++)
                {
                    int t = (s + 1) % sides;
                    var middle = Vector3.Lerp(from, to, (r + 0.5f) / (rings - 1));
                    Triangle(at[r, s], at[r, t], at[r + 1, s], at[r, s] - middle, coat.Shade(0.9f + 0.2f * (float)random.NextDouble()));
                    Triangle(at[r, t], at[r + 1, t], at[r + 1, s], at[r + 1, t] - middle, coat.Shade(0.9f + 0.2f * (float)random.NextDouble()));
                }
        }

        /// <summary>Uploads it. The lists aren't needed after this.</summary>
        public Mesh Make(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = Points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(Points);
            mesh.SetNormals(Normals);
            mesh.SetColors(Colours);
            mesh.SetUVs(0, Spots);
            mesh.SetUVs(1, Lights);
            mesh.SetTriangles(Corners, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
