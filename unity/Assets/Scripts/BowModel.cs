using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootRace
{
    /// <summary>
    /// Makes a bow bend as it's drawn. The limbs of a copy of its model are bent, the string goes round the hand that pulls it, and an arrow is on it.
    /// Forwards is z and the grip is the origin, as in art/scripts/props.py.
    /// </summary>
    public sealed class BowModel
    {
        private const float StringUp = 0.56f, StringBack = -0.28f, StringThick = 0.010f, Stiff = 0.12f;
        private const float TipsBack = 0.13f, TipsIn = 0.09f, Furthest = 0.62f, Usual = 0.40f; // the last two are how far the string can come, and does if nobody says
        private const float ArrowLong = 0.90f;
        private static readonly Vector3 Rest = new Vector3(0.050f, 0.095f, 0); // where the arrow lies, on top of the hand

        private readonly Transform _bow, _arrow;
        private readonly Mesh _mesh;
        private readonly Vector3[] _straight, _bent;
        private readonly Matrix4x4 _in, _out;
        private readonly RopeMesh _string;
        private readonly Vector3[] _points = new Vector3[3];
        private readonly float[] _thick = { StringThick, StringThick, StringThick };
        private Vector3 _nock = new Vector3(0, 0, StringBack);
        private float _pull = -1, _pulled, _since = 1, _new = 1;
        private bool _held;

        /// <summary>Where the string is held, in the world.</summary>
        public Vector3 Nock => _bow.TransformPoint(_nock);

        /// <summary>put makes another model the same way as the bow was, for the arrow.</summary>
        public BowModel(Transform bow, ModelLibrary library, Func<string, Transform> put = null)
        {
            _bow = bow;
            var filter = bow.GetComponentInChildren<MeshFilter>(true);
            var part = filter.GetComponent<MeshRenderer>();
            _in = bow.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            _out = _in.inverse;
            var straight = filter.sharedMesh;
            // These would put the straight one back. It's only one small model, so there's no need for a simpler one.
            if (filter.TryGetComponent<Plainer>(out var plainer)) { straight = plainer.Full; plainer.enabled = false; UnityEngine.Object.Destroy(plainer); }
            if (filter.TryGetComponent<Insides>(out var insides)) { insides.enabled = false; UnityEngine.Object.Destroy(insides); }
            _mesh = UnityEngine.Object.Instantiate(straight);
            _mesh.MarkDynamic();
            filter.sharedMesh = _mesh;
            _straight = _mesh.vertices;
            _bent = new Vector3[_straight.Length];
            for (int i = 0; i < _straight.Length; i++) _straight[i] = _in.MultiplyPoint3x4(_straight[i]);

            // The model's own string can't move, so it's taken out and a new one is made.
            var colours = part.sharedMaterials;
            var colour = Color.white;
            for (int i = 0; i < colours.Length; i++)
            {
                if (!colours[i].name.StartsWith("Trim", StringComparison.Ordinal)) continue;
                _mesh.SetTriangles(Array.Empty<int>(), i);
                colour = colours[i].color;
            }
            _string = RopeMesh.Make(library, bow, colour, 3);
            _string.Shadow = part.shadowCastingMode;
            _arrow = put != null ? put("arrow") : library.Put("arrow", null, Vector3.zero);
            _arrow.SetParent(bow, false);
            Shape(0, _nock);
        }

        /// <summary>With the string in a hand that's somewhere in the world, or let go. loaded is when there's an arrow ready.</summary>
        public void Draw(Vector3? hand, float drawn, bool loaded, float dt)
        {
            var at = new Vector3(0, 0, StringBack);
            if (hand is Vector3 h)
            {
                var goal = _bow.InverseTransformPoint(h);
                goal.z = Mathf.Clamp(goal.z, StringBack - Furthest, StringBack);
                goal.x = Mathf.Clamp(goal.x, -0.2f, 0.2f);
                goal.y = Mathf.Clamp(goal.y, -0.2f, 0.2f);
                at = Vector3.Lerp(at, goal, Mathf.SmoothStep(0, 1, drawn / 0.2f)); // it takes the hand a moment to get there
            }
            Move(at, hand != null, loaded, dt);
        }

        /// <summary>Straight back, for a hand that goes wherever the string does.</summary>
        public void Pull(float drawn, bool loaded, float dt) => Move(new Vector3(0, 0, StringBack - Usual * drawn), drawn > 0, loaded, dt);

        private void Move(Vector3 nock, bool held, bool loaded, float dt)
        {
            float pull = StringBack - nock.z;
            if (held) (_pulled, _since) = (pull, 0);
            else
            {
                // It snaps forwards and hums, unless it was let down with the arrow still on it.
                if (_held && loaded) _pulled = 0;
                _since += dt;
                pull = _pulled * 0.35f * Mathf.Exp(-_since * 13) * Mathf.Cos(_since * 70);
                nock.z = StringBack - pull;
            }
            _held = held;
            _new = loaded ? Mathf.Min(1, _new + dt / 0.15f) : 0;
            if (_arrow.gameObject.activeSelf != loaded) _arrow.gameObject.SetActive(loaded);
            if (loaded)
            {
                var way = (Rest - nock).normalized;
                _arrow.localRotation = Quaternion.LookRotation(way);
                _arrow.localPosition = nock + way * ArrowLong;
                _arrow.localScale = Vector3.one * Mathf.SmoothStep(0.2f, 1, _new);
            }
            if (Mathf.Abs(pull - _pull) > 0.0005f || (nock - _nock).sqrMagnitude > 1e-7f) Shape(pull, nock);
        }

        private void Shape(float pull, Vector3 nock)
        {
            _pull = pull;
            _nock = nock;
            float k = Mathf.Clamp(pull / Usual, -0.4f, 1.3f);
            for (int i = 0; i < _straight.Length; i++) _bent[i] = _out.MultiplyPoint3x4(Bend(_straight[i], k));
            _mesh.vertices = _bent;
            _mesh.RecalculateBounds();
            _points[0] = Bend(new Vector3(0, StringUp, StringBack), k);
            _points[1] = nock;
            _points[2] = Bend(new Vector3(0, -StringUp, StringBack), k);
            _string.Draw(_points, _thick);
        }

        /// <summary>The further from the grip, the more it gives.</summary>
        private static Vector3 Bend(Vector3 at, float k)
        {
            float far = Mathf.Max(0, (Mathf.Abs(at.y) - Stiff) / (StringUp - Stiff));
            return at - new Vector3(0, Mathf.Sign(at.y) * TipsIn, TipsBack) * (far * far * k);
        }
    }
}
