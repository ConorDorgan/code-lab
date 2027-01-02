using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    /// <summary>Plays one gun's Reload in time with its HeldGun: how far through it is, where its parts are, and what to drop, pour or sound this frame. First person
    /// and the runners seen from outside both use it.</summary>
    public sealed class ReloadPlay
    {
        private const float ComesIn = 0.12f, Dropped = 0.11f, Cut = 0.05f; // seconds to start, to leave off for something else, and to leave off to fire

        public Reload Script { get; private set; }
        /// <summary>Seconds into it. With a round at a time it goes back to 0 for each.</summary>
        public float Time { get; private set; }
        /// <summary>How much of it shows, 0 to 1.</summary>
        public float Share { get; private set; }
        public bool Shows => Script != null && Share > 0;
        /// <summary>The rounds are in, and it's only showing off.</summary>
        public bool Finishes { get; private set; }
        public int Missing { get; private set; }

        private float _was;
        private bool _wraps, _first, _leaves, _ran;
        private float _leaving = Dropped;

        public void Stop()
        {
            Script = null;
            Share = 0;
            _ran = Finishes = _leaves = false;
        }

        /// <summary>busy means their hands are needed for something else. Call before the model is drawn.</summary>
        public void Step(HeldGun held, GunModel model, bool busy, float dt)
        {
            bool on = held.Reloading > 0;
            if (on && !_ran)
            {
                Script = Reload.Of(held.Gun.Id);
                Time = _was = 0;
                Missing = held.Tuned.Magazine - held.Rounds;
                (_first, _leaves, Finishes) = (true, false, false);
            }
            bool over = _ran && !on;
            _ran = on;
            if (Script == null) return;
            _wraps = false;
            _was = Time;
            if (on)
            {
                float next = model.Reloading * Script.Time;
                if (next < Time - Script.Time * 0.3f) (_wraps, Time) = (true, next);
                else Time = Mathf.Max(Time, next); // never back a little
            }
            else
            {
                if (over)
                {
                    if (held.Rounds >= held.Tuned.Magazine) Finishes = true;
                    else Leave(Dropped);
                }
                if (Finishes) Time = Mathf.Max(Time, Script.Time) + dt;
            }
            if (busy && (Finishes || !on)) Leave(Dropped);
            Share = _leaves ? Share - dt / _leaving : Mathf.Min(1, Share + dt / ComesIn);
            if (Share <= 0 || Time >= Script.End) { Script = null; Share = 0; Finishes = false; return; }

            float share = Mathf.SmoothStep(0, 1, Share);
            foreach (var track in Script.Tracks)
            {
                var (at, turn) = Reload.Between(track.Keys, Time);
                model.Play(track.Part, CourseView.ToUnity(at) * share, Quaternion.Euler(CourseView.ToUnity(turn) * share));
            }
            foreach (var toy in Script.Toys)
                if (toy.Part != null && toy.At(Time) * share is var by && by != 0) model.Play(toy.Part, CourseView.ToUnity(toy.By) * by, Quaternion.Euler(CourseView.ToUnity(toy.Turn) * by));
            if (!_leaves)
                foreach (var gone in Script.Gone)
                    if (Time >= gone.From && Time < gone.To) model.Hide(gone.Part);
        }

        /// <summary>It was fired, so it has to point forwards.</summary>
        public void Fired() { if (Script != null) Leave(Cut); }

        private void Leave(float seconds)
        {
            _leaving = _leaves ? Mathf.Min(_leaving, seconds) : seconds;
            _leaves = true;
        }

        /// <summary>Whether that moment was in this frame.</summary>
        public bool Is(float when) => !_leaves && Script != null && (_wraps ? when > _was && when <= Script.Time || when <= Time : when > _was && when <= Time);

        /// <summary>The same for something that's only for the first round of several. Call Seen once everything has been asked.</summary>
        public bool Is(Reload.Drop drop) => (!drop.First || _first) && Is(drop.When);
        public void Seen() { if (_wraps) _first = false; }

        /// <summary>Where a point on a part has got to, on the gun.</summary>
        public Vector3 Moved(GunModel model, string part, Vector3 spot)
        {
            if (part == null) return spot;
            var pivot = model.RestOf(part);
            var by = Vector3.zero;
            var turn = Quaternion.identity;
            foreach (var track in Script.Tracks)
                if (track.Part == part)
                {
                    var (at, turned) = Reload.Between(track.Keys, Time);
                    by += CourseView.ToUnity(at);
                    if (part == "Crank" || part == "Slide") turn *= Quaternion.Euler(CourseView.ToUnity(turned)); // a hand doesn't turn over with a magazine
                }
            foreach (var toy in Script.Toys)
                if (toy.Part == part && toy.At(Time) is var on && on != 0)
                {
                    by += CourseView.ToUnity(toy.By) * on;
                    if (part != "Magazine" && part != "Globe" && part != "Cylinder") turn *= Quaternion.Euler(CourseView.ToUnity(toy.Turn) * on);
                }
            return pivot + turn * (spot - pivot) + by;
        }

        /// <summary>Where the left hand is, given how the gun is held, in the same space as that.</summary>
        public (Vector3 At, float Close, float Roll) Hand(GunModel model, Vector3 at, Quaternion turn)
        {
            var hands = Script.Hands;
            int i = 0;
            while (i < hands.Length && hands[i].When <= Time) i++;
            Reload.Hand a = hands[Mathf.Max(0, i - 1)], b = hands[Mathf.Min(i, hands.Length - 1)];
            float k = a.When == b.When ? 0 : Mathf.SmoothStep(0, 1, (Time - a.When) / (b.When - a.When));
            Vector3 Spot(Reload.Hand h) => h.What == Reload.On.View ? CourseView.ToUnity(h.At) : at + turn * (h.What == Reload.On.Hold ? model.Hold : Moved(model, h.Part, CourseView.ToUnity(h.At)));
            Vector3 from = Spot(a), to = Spot(b), where = Vector3.Lerp(from, to, k);
            if (b.Way is System.Numerics.Vector3 way) where += 4 * k * (1 - k) * (at + turn * CourseView.ToUnity(way) - (from + to) / 2); // a curve, so it doesn't slow down half way
            return (where, Mathf.Lerp(a.Close, b.Close, k), Mathf.Lerp(a.Roll, b.Roll, k));
        }

        /// <summary>Whether the left hand is where it always is on a gun for two.</summary>
        public bool OnHold
        {
            get
            {
                var hands = Script.Hands;
                int last = hands.Length - 1;
                return hands[0].What == Reload.On.Hold && Time <= hands[0].When || hands[last].What == Reload.On.Hold && Time >= hands[last].When;
            }
        }
    }
}
