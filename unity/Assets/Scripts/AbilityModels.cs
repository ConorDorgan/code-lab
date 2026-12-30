using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>The umbrella and the grappling hook, which are simple enough to build here.</summary>
    public static class AbilityModels
    {
        private const int Panels = 8;

        private static Mesh _pink, _cream, _claw, _ring;

        /// <summary>Its handle is at the bottom, where a hand holds it.</summary>
        public static Transform Umbrella(ModelLibrary library, Transform parent)
        {
            var whole = new GameObject("Umbrella").transform;
            whole.SetParent(parent, false);
            library.Shape(_pink ? _pink : _pink = Dome(0), library.Solid, ModelLibrary.Colour("#ff7ac0"), whole, Vector3.up * 1.15f, Vector3.one);
            library.Shape(_cream ? _cream : _cream = Dome(1), library.Solid, ModelLibrary.Colour("#fff4e0"), whole, Vector3.up * 1.15f, Vector3.one);
            library.Shape(PrimitiveType.Cylinder, library.Solid, ModelLibrary.Colour("#c98b55"), whole, Vector3.up * 0.85f, new Vector3(0.05f, 0.88f, 0.05f));
            library.Shape(PrimitiveType.Sphere, library.Solid, ModelLibrary.Colour("#ffc93c"), whole, Vector3.up * 1.76f, Vector3.one * 0.13f);
            library.Shape(PrimitiveType.Cylinder, library.Solid, ModelLibrary.Colour("#e2483f"), whole, Vector3.zero, new Vector3(0.1f, 0.13f, 0.1f));
            return whole;
        }

        /// <summary>It points along z.</summary>
        public static Transform Claw(ModelLibrary library, Transform parent)
        {
            var whole = new GameObject("Hook").transform;
            whole.SetParent(parent, false);
            for (int i = 0; i < 3; i++)
                library.Shape(_claw ? _claw : _claw = Hoop("Claw", 0.2f, 0.05f, 215), library.Solid, ModelLibrary.Colour("#c9d2dc"), whole, Vector3.zero, Vector3.one)
                    .transform.localRotation = Quaternion.Euler(0, 0, i * 120) * Quaternion.Euler(0, 90, 0);
            library.Shape(PrimitiveType.Sphere, library.Solid, ModelLibrary.Colour("#8c96a3"), whole, Vector3.back * 0.12f, Vector3.one * 0.17f);
            return whole;
        }

        /// <summary>Shows where the hook would go.</summary>
        public static Transform Marker(ModelLibrary library, Transform parent) =>
            library.Shape(_ring ? _ring : _ring = Hoop("Ring", 0.45f, 0.08f, 360), library.Glow, ModelLibrary.Colour("#ffc93c"), parent, Vector3.zero, Vector3.one).transform;

        /// <summary>Every other panel of a dome, seen from both sides, dipping between the ribs.</summary>
        private static Mesh Dome(int first)
        {
            const int across = 6, down = 7;
            const float open = 1.25f; // radians from the top to the rim
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (int panel = first; panel < Panels; panel += 2)
            {
                int from = points.Count;
                for (int d = 0; d <= down; d++)
                    for (int a = 0; a <= across; a++)
                    {
                        float k = a / (float)across, way = (panel + k) * Mathf.PI * 2 / Panels, drop = d * open / down;
                        float dip = 1 - 0.09f * Mathf.Sin(k * Mathf.PI) * d / down;
                        points.Add(new Vector3(Mathf.Cos(way) * Mathf.Sin(drop) * dip, Mathf.Cos(drop) * 0.6f + 0.05f * Mathf.Sin(k * Mathf.PI) * d / down, Mathf.Sin(way) * Mathf.Sin(drop) * dip));
                    }
                for (int d = 0; d < down; d++)
                    for (int a = 0; a < across; a++)
                    {
                        int p = from + d * (across + 1) + a, q = p + across + 1;
                        faces.AddRange(new[] { p, p + 1, q, p + 1, q + 1, q });
                    }
            }
            return Both("Umbrella", points, faces);
        }

        /// <summary>Adds the same surface facing the other way, or it couldn't be seen from below.</summary>
        private static Mesh Both(string name, List<Vector3> points, List<int> faces)
        {
            int half = points.Count, count = faces.Count;
            points.AddRange(points.GetRange(0, half));
            for (int i = 0; i < count; i += 3) faces.AddRange(new[] { faces[i] + half, faces[i + 2] + half, faces[i + 1] + half });
            return Made(name, points, faces);
        }

        /// <summary>Part of a ring, facing along z.</summary>
        private static Mesh Hoop(string name, float size, float thick, float degrees)
        {
            const int along = 30, round = 10;
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (int i = 0; i <= along; i++)
            {
                float way = i / (float)along * degrees * Mathf.Deg2Rad;
                var out_ = new Vector3(Mathf.Cos(way), Mathf.Sin(way), 0);
                // The ends of an open one come to a point.
                float here = degrees < 360 ? thick * Mathf.Clamp01((along - i) / 7f + 0.12f) : thick;
                for (int j = 0; j <= round; j++)
                {
                    float turn = j / (float)round * Mathf.PI * 2;
                    points.Add(out_ * (size + Mathf.Cos(turn) * here) + Vector3.forward * (Mathf.Sin(turn) * here));
                }
            }
            for (int i = 0; i < along; i++)
                for (int j = 0; j < round; j++)
                {
                    int p = i * (round + 1) + j, q = p + round + 1;
                    faces.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 });
                }
            return Made(name, points, faces);
        }

        private static Mesh Made(string name, List<Vector3> points, List<int> faces)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
