using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace FootRace
{
    /// <summary>
    /// Draws everyone's lassos: coiled on the hip until it's wanted, whirled overhead, out along its rope, then tight round someone's legs. It also moves the
    /// throwing arm of runners seen from outside. The player's own arm in first person is GunView's. Call Late after the animators and the camera.
    /// </summary>
    public sealed class LassoView
    {
        private const int Rope = 24, Loop = 27, Coil = 60;
        private const float Thick = 0.024f, Whirl = 15, Falls = 0.4f;

        /// <summary>One runner's.</summary>
        private sealed class One
        {
            public Racer Racer;
            public Animator Animator;
            public Transform Hips, Upper, Lower, Hand;
            public RopeMesh Line, Hung;
            public readonly Vector3[] At = new Vector3[Rope + Loop];
            public readonly float[] Wide = new float[Rope + Loop];
            public LassoThrow Throw;
            public float Falling = 1, Arm;       // 0 to 1, once it's let go. How much of the arm is the throw's
            public Vector3 UpperWay = Vector3.up, LowerWay = Vector3.up;
        }

        private readonly Race _race;
        private readonly ModelLibrary _library;
        private readonly Transform _parent;
        private readonly GunView _eyes;
        private readonly List<One> _all = new List<One>();
        private float _time;

        public LassoView(Race race, ModelLibrary library, Transform parent, GunView eyes)
        {
            _race = race;
            _library = library;
            _parent = parent;
            _eyes = eyes;
        }

        public void Add(Racer racer, Animator animator)
        {
            var bones = animator.GetComponentsInChildren<Transform>(true);
            var hand = bones.First(b => b.name == "Hand.R");
            var one = new One { Racer = racer, Animator = animator, Hips = bones.First(b => b.name == "Hips"), Hand = hand, Lower = hand.parent, Upper = hand.parent.parent };
            one.Line = RopeMesh.Make(_library, _parent, RaceView.RopeColour, Rope + Loop);
            one.Line.Shown = false;
            one.Hung = RopeMesh.Make(_library, _parent, RaceView.RopeColour, Coil);
            Wind(one.Hung);
            _all.Add(one);
        }

        /// <summary>Four turns, each a little out of place, hanging flat against the side.</summary>
        private static void Wind(RopeMesh rope)
        {
            var at = new Vector3[Coil];
            var wide = new float[Coil];
            for (int i = 0; i < Coil; i++)
            {
                float k = i / (Coil - 1f), a = k * 4 * 2 * Mathf.PI, r = 0.088f + 0.010f * Mathf.Sin(a * 0.31f + 1);
                at[i] = new Vector3(0.016f * Mathf.Sin(a * 0.37f) + (k - 0.5f) * 0.045f, Mathf.Cos(a) * r * 1.15f - 0.05f, Mathf.Sin(a) * r);
                wide[i] = 0.0145f;
            }
            rope.Draw(at, wide);
        }

        /// <summary>shown says where someone is drawn.</summary>
        public void Late(float part, float dt, Func<Racer, Vector3> shown)
        {
            _time += dt;
            foreach (var one in _all) Draw(one, part, dt, shown);
        }

        private void Draw(One one, float part, float dt, Func<Racer, Vector3> shown)
        {
            var now = _race.Lassos.Of(one.Racer);
            bool eyes = one.Racer == _race.You && _race.Aim.FirstPerson, here = one.Animator.gameObject.activeInHierarchy && !one.Racer.Gone;
            if (now != null) (one.Throw, one.Falling) = (now, 0);
            else if (one.Throw != null && (one.Falling += dt / Falls) >= 1) one.Throw = null;

            var goal = now == null ? Vector3.zero : now.State == LassoThrow.Phase.Caught && now.To != null ? shown(now.To) + Vector3.up * (now.To.IsLimp ? 0.28f : LassoRules.Knees)
                : Vector3.Lerp(CourseView.ToUnity(now.Before), CourseView.ToUnity(now.At), part);
            bool throws = now != null && here && !one.Racer.IsLimp;
            one.Arm = Mathf.MoveTowards(one.Arm, throws ? 1 : 0, dt / (throws ? 0.07f : 0.2f));
            if (one.Arm > 0 && here && !one.Racer.IsLimp) MoveArm(one, now, goal, dt);

            one.Hung.Shown = here && one.Throw == null;
            one.Hung.Shadow = eyes ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            if (here && one.Throw == null)
            {
                var body = one.Animator.transform.rotation;
                // It turns with the hips, but hangs down.
                one.Hung.transform.SetPositionAndRotation(one.Hips.position + body * new Vector3(0.215f, -0.03f, 0.02f), body * Quaternion.Euler(0, 0, 8));
            }

            one.Line.Shown = one.Throw != null && (here || now == null);
            if (one.Throw == null) return;
            if (now != null) Trace(one, now, goal, eyes);
            else
            {
                for (int i = 0; i < one.At.Length; i++)
                {
                    one.At[i] += Vector3.down * (one.Falling * 5 * dt);
                    one.Wide[i] *= Mathf.Exp(-dt * 7);
                }
            }
            one.Line.Draw(one.At, one.Wide);
        }

        /// <summary>From the hand to the knot, then round the loop and back to it.</summary>
        private void Trace(One one, LassoThrow t, Vector3 goal, bool eyes)
        {
            Vector3 hand = eyes ? _eyes.RopeFrom : one.Hand.position + one.Hand.up * 0.09f, up = Vector3.up, middle = goal, flat;
            float near = eyes ? _eyes.Small : 1, across = 0.5f, sag = 0.05f, wave = 0.02f, spins = 0;
            var body = eyes ? _eyes.transform.rotation : one.Animator.transform.rotation;
            var over = eyes ? _eyes.transform.position + body * new Vector3(0.42f, 0.44f, 1.25f) : one.Hand.position + Vector3.up * 0.32f;
            switch (t.State)
            {
                case LassoThrow.Phase.Winding:
                    (middle, across, spins) = (over, 0.42f, 1);
                    up = eyes ? body * new Vector3(0.1f, 1, -0.55f) : body * new Vector3(0.15f, 1, -0.1f);
                    break;
                case LassoThrow.Phase.Flying:
                    float gone = Mathf.SmoothStep(0, 1, t.Age / 0.12f);
                    middle = Vector3.Lerp(over, goal, gone);
                    across = Mathf.Lerp(0.42f, 0.6f, gone);
                    up = Vector3.up + body * new Vector3(0.12f * Mathf.Sin(_time * 19), 0, -0.45f * (1 - Mathf.Clamp01(t.Age / 0.35f)));
                    (sag, wave, spins) = (0.035f, 0.10f, 1 - gone);
                    break;
                case LassoThrow.Phase.Caught:
                    across = Mathf.Lerp(0.6f, 0.21f, Mathf.SmoothStep(0, 1, t.Age / 0.08f));
                    (sag, wave) = (0, 0.07f * Mathf.Exp(-t.Age * 9)); // it twangs
                    break;
            }
            up.Normalize();
            flat = Vector3.ProjectOnPlane(hand - middle, up);
            flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.ProjectOnPlane(Vector3.forward, up).normalized;
            if (spins > 0) flat = Quaternion.AngleAxis(_time * Whirl * Mathf.Rad2Deg * spins, up) * flat;
            var round = Vector3.Cross(up, flat);

            var knot = middle + flat * across;
            var way = knot - hand;
            float far = way.magnitude;
            var side = Vector3.Cross(way, Vector3.up).normalized;
            for (int i = 0; i < Rope; i++)
            {
                float k = i / (Rope - 1f), belly = Mathf.Sin(k * Mathf.PI);
                one.At[i] = Vector3.Lerp(hand, knot, k) + Vector3.down * (belly * sag * far) + (side + Vector3.up * 0.6f) * (Mathf.Sin(k * 11 - _time * 30) * belly * wave);
                // The hand in view is drawn small and close, so the rope starts that small too.
                one.Wide[i] = Thick * Mathf.Lerp(near * 0.55f, 1, Mathf.Clamp01(k * far / 1.2f)) * (i == Rope - 1 ? 1.9f : 1);
            }
            for (int i = 0; i < Loop; i++)
            {
                float a = i / (Loop - 1f) * 2 * Mathf.PI, ripple = t.State == LassoThrow.Phase.Caught ? 0 : Mathf.Sin(a * 3 + _time * 21) * 0.05f * Mathf.Sin(a / 2);
                one.At[Rope + i] = middle + (flat * Mathf.Cos(a) + round * Mathf.Sin(a) + up * ripple) * across;
                one.Wide[Rope + i] = Thick * (i == 0 || i == Loop - 1 ? 1.9f : 1);
            }
        }

        /// <summary>Round overhead, out after the rope, then back hard with the elbow behind them.</summary>
        private void MoveArm(One one, LassoThrow t, Vector3 goal, float dt)
        {
            var body = one.Animator.transform.rotation;
            Vector3 upper = one.UpperWay, lower = one.LowerWay;
            if (t != null)
            {
                var to = (goal - one.Upper.position).normalized;
                float a = _time * Whirl;
                if (t.State == LassoThrow.Phase.Winding) (upper, lower) = (body * new Vector3(0.45f, 1, 0.1f), body * new Vector3(0.35f * Mathf.Cos(a), 1, 0.35f * Mathf.Sin(a)));
                else if (t.State == LassoThrow.Phase.Flying) (upper, lower) = (to + Vector3.up * 0.15f, to);
                else (upper, lower) = (body * new Vector3(0.55f, -0.55f, -0.55f), to + Vector3.up * 0.25f);
                float soon = 1 - Mathf.Exp(-26 * dt);
                one.UpperWay = upper = Vector3.Slerp(one.UpperWay, upper.normalized, soon);
                one.LowerWay = lower = Vector3.Slerp(one.LowerWay, lower.normalized, soon);
            }
            float on = Mathf.SmoothStep(0, 1, one.Arm);
            ClubInHand.Point(one.Upper, one.Lower.position, upper, on);
            ClubInHand.Point(one.Lower, one.Hand.position, lower, on);
        }
    }
}
