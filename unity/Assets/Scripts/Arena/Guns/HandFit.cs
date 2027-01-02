using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// Keeps the left hand that LooseHand moves out of everything round it. It's told where the hand should go, moves it and its elbow over until the palm and the
    /// arm are clear, and closes each finger only as far as the first thing it touches, so they wrap round whatever it takes hold of.
    /// </summary>
    public sealed class HandFit
    {
        private const float Press = 0.002f;                       // how far skin gives
        private const float Back = 14, MostOut = 0.16f, MostElbow = 0.35f; // how quickly it goes back to where it was told to be, and the furthest it goes from there
        private const float Grips = 0.34f;                        // closed this much, it means to hold something
        private const int Steps = 9, Along = 3;

        private struct Thing
        {
            public GunSolids.Solid Solid;
            public Vector3 At;
            public Quaternion Turn, Undo;
            public float Size;
        }

        private readonly Transform _arm, _lens;
        private readonly LooseHand _hand;
        private readonly List<Thing> _things = new List<Thing>();
        private readonly Vector3[] _palm = new Vector3[LooseHand.Flesh.Length + 5 * Along];   // and every finger straight, which has to fit before it can close
        private readonly Vector3[] _points = new Vector3[6];
        // How thick a finger, the small one and the thumb are, from the knuckle to the tip.
        private static readonly float[] Thick = { 0.0185f, 0.0160f, 0.0160f, 0.0165f, 0.0165f, 0.0150f }, Small = { 0.0165f, 0.0155f, 0.0160f, 0.0160f, 0.0145f, 0.0135f }, Thumb = { 0.0255f, 0.0245f, 0.0220f, 0.0210f, 0.0170f, 0.0145f };
        private Vector3 _out, _elbow;

        public HandFit(Transform arm, Transform lens, LooseHand hand) => (_arm, _lens, _hand) = (arm, lens, hand);

        /// <summary>It starts again from where it's told.</summary>
        public void Forget()
        {
            _out = _elbow = Vector3.zero;
            _hand.Free();
        }

        public void Clear() => _things.Clear();

        /// <summary>Something to keep out of, and where its pivot is and how it's turned in view.</summary>
        public void Add(GunSolids.Solid solid, Vector3 at, Quaternion turn, float size = 1)
        {
            if (solid != null) _things.Add(new Thing { Solid = solid, At = at, Turn = turn, Undo = Quaternion.Inverse(turn), Size = size });
        }

        /// <summary>close is how closed the hand would be with nothing in the way.</summary>
        public void Place(Vector3 hand, Vector3 elbow, Quaternion roll, float close, float dt)
        {
            float back = Mathf.Exp(-Back * dt);
            _out *= back;
            _elbow *= back;
            Put(hand, elbow, roll);

            // The arm: whatever's in its way moves the elbow.
            for (int n = 0; n < 8; n++)
            {
                Vector3 from = hand + _out, way = (elbow + _elbow - from).normalized, push = Vector3.zero;
                float worst = Press, share = 1;
                for (int i = 1; i <= 6; i++)
                    if (Deepest(from + way * (0.05f * i + 0.02f), 0.034f + 0.005f * i, out var by) is var deep && deep > worst) (worst, push, share) = (deep, by, (0.05f * i + 0.02f) / 0.75f);
                if (worst <= Press) break;
                _elbow = Vector3.ClampMagnitude(_elbow + push * (worst * 0.8f / Mathf.Max(0.15f, share)), MostElbow);
            }
            Put(hand, elbow, roll);

            // The palm: that moves all of it.
            Palm();
            var moved = Vector3.zero;
            for (int n = 0; n < 12; n++)
            {
                float worst = PalmIn(moved, out var push);
                if (worst <= Press) break;
                moved += push * (worst - Press * 0.5f);
            }
            if (PalmIn(moved, out _) > Press * 2.5f) moved = Nearest(moved);
            _out = Vector3.ClampMagnitude(_out + moved, MostOut);
            Put(hand, elbow, roll);

            // The fingers, each from open until it touches.
            bool grips = close >= Grips;
            var away = Vector3.zero;
            for (int i = 0; i < 5; i++)
            {
                float was = _hand.At(i), most = grips ? 1 : Mathf.Max(was, close), free = -1;
                bool touched = false;
                for (int n = 0; n <= Steps && !touched; n++)
                {
                    float k = most * n / Steps;
                    if (Finger(i, k, out _) > Press * 1.5f) touched = true;
                    else free = k;
                }
                if (free < 0)
                {
                    // Even straight it's in something, so the whole hand has to give way.
                    if (Finger(i, 0, out var by) is var deep && deep * deep > away.sqrMagnitude) away = by * deep;
                    free = 0;
                }
                else if (touched)
                    for (float step = most / Steps / 2; step > 0.01f; step /= 2)
                        if (Finger(i, free + step, out _) <= Press * 1.5f) free += step;
                _hand.Stop(i, touched ? free : 1, touched && grips ? free : close);
            }
            if (away != Vector3.zero) _out = Vector3.ClampMagnitude(_out + away * Mathf.Min(1, 25 * dt), MostOut);
        }

        /// <summary>Where an elbow has to go for a forearm from this wrist to be clear of everything.</summary>
        public Vector3 Elbow(Vector3 wrist, Vector3 elbow)
        {
            float far = (elbow - wrist).magnitude;
            for (int n = 0; n < 8; n++)
            {
                Vector3 way = (elbow - wrist).normalized, push = Vector3.zero;
                float worst = Press, share = 1;
                for (int i = 1; i <= 5; i++)
                    if (Deepest(wrist + way * (0.05f * i), 0.036f + 0.004f * i, out var by) is var deep && deep > worst) (worst, push, share) = (deep, by, 0.05f * i / far);
                if (worst <= Press) break;
                elbow = wrist + (elbow + push * (worst * 0.8f / Mathf.Max(0.25f, share)) - wrist).normalized * far;
            }
            return elbow;
        }

        private void Put(Vector3 hand, Vector3 elbow, Quaternion roll)
        {
            var at = hand + _out;
            _arm.SetLocalPositionAndRotation(at, Quaternion.LookRotation(at - elbow - _elbow) * roll);
        }

        /// <summary>How deep the palm would be in anything if it moved over by this much, and the way out.</summary>
        private float PalmIn(Vector3 moved, out Vector3 way)
        {
            float worst = -1;
            way = Vector3.zero;
            for (int i = 0; i < _palm.Length; i++)
                if (Deepest(_palm[i] + moved, i < LooseHand.Flesh.Length ? LooseHand.Flesh[i].w : (i - LooseHand.Flesh.Length) / Along == 4 ? 0.020f : 0.016f, out var by) is var deep && deep > worst) (worst, way) = (deep, by);
            return worst;
        }

        /// <summary>It's caught between two things, so this looks all round for the nearest place that's clear. If there isn't one it's the best there is.</summary>
        private Vector3 Nearest(Vector3 best)
        {
            float least = PalmIn(best, out _) * 4 + best.magnitude;
            for (float far = 0.015f; far < MostOut && far < least; far += 0.015f)
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                        {
                            if (x == 0 && y == 0 && z == 0) continue;
                            var moved = new Vector3(x, y, z).normalized * far;
                            float costs = Mathf.Max(0, PalmIn(moved, out _) - Press) * 4 + far;
                            if (costs < least) (least, best) = (costs, moved);
                        }
            return best;
        }

        private Vector3 InView(Vector3 world) => _lens.InverseTransformPoint(world);

        private void Palm()
        {
            for (int i = 0; i < LooseHand.Flesh.Length; i++) _palm[i] = InView(_hand.Middle(i));
            for (int i = 0, n = LooseHand.Flesh.Length; i < 5; i++)
            {
                _hand.Bend(i, 0);
                var (_, b, c, tip) = _hand.Joints(i);
                (_palm[n++], _palm[n++], _palm[n++]) = (InView(b), InView(c), InView(Vector3.Lerp(c, tip, 0.6f)));
            }
        }

        /// <summary>How deep a finger would be in anything if it were closed this much.</summary>
        private float Finger(int i, float close, out Vector3 way)
        {
            _hand.Bend(i, close);
            var (a, b, c, tip) = _hand.Joints(i);
            (a, b, c, tip) = (InView(a), InView(b), InView(c), InView(tip));
            (_points[0], _points[1], _points[2], _points[3], _points[4], _points[5]) = (Vector3.Lerp(a, b, 0.6f), b, (b + c) / 2, c, (c + tip) / 2, Vector3.Lerp(c, tip, 0.9f));
            float worst = -1;
            var thick = i == 4 ? Thumb : i == 3 ? Small : Thick;
            way = Vector3.zero;
            for (int n = 0; n < 6; n++)
                if (Deepest(_points[n], thick[n], out var by) is var deep && deep > worst) (worst, way) = (deep, by);
            return worst;
        }

        /// <summary>How deep a ball there is in anything, and the way out of that.</summary>
        private float Deepest(Vector3 at, float thick, out Vector3 way)
        {
            float worst = -1;
            way = Vector3.zero;
            int which = -1;
            for (int i = 0; i < _things.Count; i++)
            {
                var t = _things[i];
                float deep = thick - t.Solid.At(t.Undo * (at - t.At) / t.Size + t.Solid.Pivot) * t.Size;
                if (deep > worst) (worst, which) = (deep, i);
            }
            if (worst > Press)
            {
                var t = _things[which];
                way = t.Turn * t.Solid.Out(t.Undo * (at - t.At) / t.Size + t.Solid.Pivot);
            }
            return worst;
        }
    }
}
