using UnityEngine;
using UnityEngine.Rendering;

namespace FootRace
{
    /// <summary>A round rope through any points in the world, lit and with a shadow, which a LineRenderer isn't. Give it the points each frame.</summary>
    public sealed class RopeMesh : MonoBehaviour
    {
        private const int Sides = 8;

        private Mesh _mesh;
        private MeshRenderer _renderer;
        private Vector3[] _corners, _normals;
        private int _points;

        public static RopeMesh Make(ModelLibrary library, Transform parent, Color colour, int points)
        {
            var made = new GameObject("Rope");
            made.transform.SetParent(parent, false);
            var rope = made.AddComponent<RopeMesh>();
            rope._points = points;
            rope._mesh = new Mesh { name = "Rope" };
            rope._mesh.MarkDynamic();
            rope._corners = new Vector3[points * Sides];
            rope._normals = new Vector3[points * Sides];
            var faces = new int[(points - 1) * Sides * 6];
            for (int i = 0, n = 0; i < points - 1; i++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = i * Sides + s, b = i * Sides + (s + 1) % Sides;
                    faces[n++] = a; faces[n++] = b; faces[n++] = a + Sides;
                    faces[n++] = b; faces[n++] = b + Sides; faces[n++] = a + Sides;
                }
            rope._mesh.vertices = rope._corners;
            rope._mesh.triangles = faces;
            made.AddComponent<MeshFilter>().sharedMesh = rope._mesh;
            rope._renderer = made.AddComponent<MeshRenderer>();
            rope._renderer.sharedMaterial = library.Solid;
            ModelLibrary.Paint(rope._renderer, colour);
            return rope;
        }

        public ShadowCastingMode Shadow { set { if (_renderer.shadowCastingMode != value) _renderer.shadowCastingMode = value; } }
        public bool Shown { set { if (gameObject.activeSelf != value) gameObject.SetActive(value); } }

        /// <summary>Through these places, this thick at each. They're relative to this object, which is at the middle of the world unless it's moved.</summary>
        public void Draw(Vector3[] at, float[] thick)
        {
            // Each ring is turned as little as possible from the one before, so it never twists.
            Vector3 along = Way(at, 0), side = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            for (int i = 0; i < _points; i++)
            {
                var now = Way(at, i);
                side = Quaternion.FromToRotation(along, now) * side;
                along = now;
                var other = Vector3.Cross(along, side);
                for (int s = 0; s < Sides; s++)
                {
                    float a = s * (2 * Mathf.PI / Sides);
                    var out_ = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    _normals[i * Sides + s] = out_;
                    _corners[i * Sides + s] = at[i] + out_ * thick[i];
                }
            }
            _mesh.vertices = _corners;
            _mesh.normals = _normals;
            _mesh.RecalculateBounds();
        }

        private Vector3 Way(Vector3[] at, int i)
        {
            var way = at[Mathf.Min(i + 1, _points - 1)] - at[Mathf.Max(i - 1, 0)];
            return way.sqrMagnitude > 1e-10f ? way.normalized : Vector3.forward;
        }

        private void OnDestroy() => Destroy(_mesh);
    }
}
