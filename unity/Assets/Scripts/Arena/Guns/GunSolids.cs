using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// How far anywhere near a gun is from its skin, so a hand can stay out of it. It's a grid of distances for every part, which guns.py makes with `solids`, in the
    /// gun's own space with the part where it belongs. What the left hand brings is there as well, and the right hand on its grip.
    /// </summary>
    public sealed class GunSolids
    {
        public sealed class Solid
        {
            /// <summary>What the part turns about.</summary>
            public Vector3 Pivot;
            public Vector3 Low;
            public float Step;
            public int X, Y, Z;
            public sbyte[] Off; // half millimetres

            public float At(Vector3 p)
            {
                p = (p - Low) / Step;
                // Past the edge of the grid it's as far as the edge, and then from there to the skin.
                var edge = new Vector3(Mathf.Clamp(p.x, 0, X - 1.001f), Mathf.Clamp(p.y, 0, Y - 1.001f), Mathf.Clamp(p.z, 0, Z - 1.001f));
                float past = (p - edge).magnitude * Step;
                if (past > 0.1f) return past;
                p = edge;
                int x = (int)p.x, y = (int)p.y, z = (int)p.z;
                float a = p.x - x, b = p.y - y, c = p.z - z;
                int i = (x * Y + y) * Z + z, across = Y * Z;
                float One(int j) => Off[j] + (Off[j + 1] - Off[j]) * c;
                float near = One(i) + (One(i + Z) - One(i)) * b, far = One(i + across) + (One(i + across + Z) - One(i + across)) * b;
                return past + (near + (far - near) * a) * 0.0005f;
            }

            /// <summary>The way out from there.</summary>
            public Vector3 Out(Vector3 p)
            {
                float e = Step * 0.6f;
                return new Vector3(At(p + Vector3.right * e) - At(p - Vector3.right * e), At(p + Vector3.up * e) - At(p - Vector3.up * e),
                    At(p + Vector3.forward * e) - At(p - Vector3.forward * e)).normalized;
            }
        }

        private readonly Dictionary<string, Solid> _solids = new Dictionary<string, Solid>();

        public GunSolids(byte[] file)
        {
            using var r = new BinaryReader(new MemoryStream(file));
            Vector3 Spot() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                string name = r.ReadString();
                var s = new Solid { Pivot = Spot(), Low = Spot(), Step = r.ReadSingle(), X = r.ReadInt32(), Y = r.ReadInt32(), Z = r.ReadInt32() };
                s.Off = (sbyte[])(System.Array)r.ReadBytes(s.X * s.Y * s.Z);
                _solids[name] = s;
            }
        }

        /// <summary>Null if nobody has made it.</summary>
        public Solid Of(string name) => _solids.TryGetValue(name, out var s) ? s : null;
    }
}
