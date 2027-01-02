using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Sparks, smoke, tracers and marks on walls, each a flat shape in one plain colour. All of one colour are a single mesh, so hundreds cost a
    /// handful of draw calls, and nothing is made or thrown away while playing.
    /// </summary>
    public sealed class Specks
    {
        private enum Shape { Disc, Streak, Mark, Dash }

        private struct Speck
        {
            public Shape Shape;
            public Vector3 At, Way;       // Way is its speed, or the way a mark faces, or the whole path of a dash
            public float Size, Grows;     // metres across, at the start and added by the end
            public float Age, Life, Drag, Falls;
        }

        /// <summary>A colour with this in front can be seen through, like smoke.</summary>
        public const char Thin = '~';
        private const int Most = 160, Corners = 8;
        private const float Small = 0.3f, WideShare = 0.045f, ThickShare = 0.008f; // small ones look no bigger than this share of how far off they are, so none hides what's being shot at

        /// <summary>Everything of one colour. The oldest makes room when it's full.</summary>
        private sealed class Batch
        {
            public readonly Speck[] All = new Speck[Most];
            public readonly Vector3[] Points = new Vector3[Most * Corners];
            public Mesh Mesh;
            public MeshRenderer Drawn;
            public int Next, Live;
        }

        private static readonly Vector2[] Round = Circle();

        private readonly ModelLibrary _library;
        private readonly Transform _parent;
        private readonly Dictionary<string, Batch> _batches = new Dictionary<string, Batch>();
        private readonly List<Batch> _list = new List<Batch>();

        public Specks(ModelLibrary library, Transform parent)
        {
            _library = library;
            _parent = parent;
        }

        /// <summary>A round blob that shrinks away.</summary>
        public void Blob(string colour, Vector3 at, Vector3 speed, float size, float life, float drag = 0, float falls = 0, float grows = 0) =>
            Add(colour, new Speck { Shape = Shape.Disc, At = at, Way = speed, Size = size, Life = life, Drag = drag, Falls = falls, Grows = grows });

        /// <summary>A thin spark, longer the faster it goes.</summary>
        public void Spark(string colour, Vector3 at, Vector3 speed, float thick, float life, float drag = 0, float falls = 0) =>
            Add(colour, new Speck { Shape = Shape.Streak, At = at, Way = speed, Size = thick, Life = life, Drag = drag, Falls = falls });

        /// <summary>Flat against a wall, for a few seconds.</summary>
        public void Mark(string colour, Vector3 at, Vector3 facing, float size, float life) =>
            Add(colour, new Speck { Shape = Shape.Mark, At = at + facing * 0.012f, Way = facing, Size = size, Life = life });

        /// <summary>A tracer: a line that runs from one place to another. With `whole` it's all there at once and thins out.</summary>
        public void Dash(string colour, Vector3 from, Vector3 to, float thick, float life, bool whole = false) =>
            Add(colour, new Speck { Shape = Shape.Dash, At = from, Way = to - from, Size = thick, Life = life, Grows = whole ? 1 : 0 });

        private void Add(string colour, Speck speck)
        {
            if (!_batches.TryGetValue(colour, out var batch)) batch = Make(colour);
            batch.All[batch.Next] = speck;
            batch.Next = (batch.Next + 1) % Most;
        }

        private Batch Make(string colour)
        {
            var batch = new Batch { Mesh = new Mesh { name = "Specks" } };
            batch.Mesh.MarkDynamic();
            batch.Mesh.SetVertices(batch.Points);
            var faces = new int[Most * (Corners - 2) * 3];
            for (int i = 0, f = 0; i < Most; i++)
                for (int c = 1; c < Corners - 1; c++)
                {
                    faces[f++] = i * Corners;
                    faces[f++] = i * Corners + c;
                    faces[f++] = i * Corners + c + 1;
                }
            batch.Mesh.SetTriangles(faces, 0, false);
            batch.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000); // never left out
            batch.Drawn = (MeshRenderer)_library.Shape(batch.Mesh, colour[0] == Thin ? _library.Faint : _library.Glow, colour[0] == Thin ? ModelLibrary.Colour(colour.Substring(1), 0.13f) : ModelLibrary.Colour(colour), _parent, Vector3.zero, Vector3.one);
            batch.Drawn.receiveShadows = false;
            batch.Drawn.enabled = false;
            _batches[colour] = batch;
            _list.Add(batch);
            return batch;
        }

        public void Clear()
        {
            foreach (var batch in _list)
            {
                for (int i = 0; i < Most; i++) batch.All[i].Life = 0;
                batch.Drawn.enabled = false;
            }
        }

        /// <summary>Moves everything on. The flat shapes turn to face `eye`, which looks along `ahead`.</summary>
        public void Draw(float dt, Vector3 eye, Quaternion facing)
        {
            Vector3 right = facing * Vector3.right, up = facing * Vector3.up;
            for (int b = 0; b < _list.Count; b++)
            {
                var batch = _list[b];
                int live = 0;
                for (int i = 0; i < Most; i++)
                {
                    ref var s = ref batch.All[i];
                    if (s.Life <= 0) continue;
                    s.Age += dt;
                    if (s.Age >= s.Life) { s.Life = 0; continue; }
                    if (s.Shape == Shape.Disc || s.Shape == Shape.Streak)
                    {
                        s.Way *= Mathf.Exp(-s.Drag * dt);
                        s.Way.y -= s.Falls * dt;
                        s.At += s.Way * dt;
                    }
                    Put(batch.Points, live++ * Corners, s, eye, right, up);
                }
                bool any = live > 0;
                if (batch.Drawn.enabled != any) batch.Drawn.enabled = any;
                if (!any) continue;
                // Those that aren't used have no size.
                for (int i = live * Corners; i < batch.Live * Corners; i++) batch.Points[i] = Vector3.zero;
                batch.Mesh.SetVertices(batch.Points, 0, batch.Points.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
                batch.Live = live;
            }
        }

        private static void Put(Vector3[] into, int from, in Speck s, Vector3 eye, Vector3 right, Vector3 up)
        {
            float t = s.Age / s.Life;
            if (s.Shape == Shape.Disc || s.Shape == Shape.Mark)
            {
                float size = s.Shape == Shape.Mark ? s.Size * Mathf.Clamp01((1 - t) * 6) : (s.Size + s.Grows * t) * (1 - t * t);
                if (s.Shape == Shape.Disc && s.Size < Small) size = Mathf.Min(size, Vector3.Distance(eye, s.At) * WideShare);
                if (s.Shape == Shape.Mark)
                {
                    right = Vector3.Cross(s.Way, Mathf.Abs(s.Way.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                    up = Vector3.Cross(right, s.Way);
                }
                for (int c = 0; c < Corners; c++) into[from + c] = s.At + (right * Round[c].x + up * Round[c].y) * (size / 2);
                return;
            }

            Vector3 a, b;
            float thick = s.Size;
            if (s.Shape == Shape.Streak)
            {
                float far = Vector3.Distance(eye, s.At);
                a = s.At - s.Way * Mathf.Min(0.035f, far * 0.012f);
                b = s.At;
                thick = Mathf.Min(thick, far * ThickShare) * (1 - t);
            }
            else if (s.Grows > 0) { a = s.At; b = s.At + s.Way; thick *= 1 - t * t; }
            else
            {
                float tail = Mathf.Max(0, t * 1.5f - 0.5f), head = Mathf.Min(1, t * 1.5f);
                a = s.At + s.Way * tail;
                b = s.At + s.Way * head;
            }
            var side = Vector3.Cross(eye - (a + b) / 2, b - a).normalized * (thick / 2);
            Vector3 thin = side * 0.25f, near = Vector3.Lerp(a, b, 0.85f);
            into[from] = a - thin; into[from + 1] = near - side; into[from + 2] = b - thin; into[from + 3] = b + thin;
            into[from + 4] = near + side; into[from + 5] = into[from + 6] = into[from + 7] = a + thin;
        }

        private static Vector2[] Circle()
        {
            var round = new Vector2[Corners];
            for (int i = 0; i < Corners; i++) round[i] = new Vector2(Mathf.Cos(-i * 2 * Mathf.PI / Corners), Mathf.Sin(-i * 2 * Mathf.PI / Corners));
            return round;
        }
    }
}
