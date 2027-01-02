using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// The sound of one runner's feet, each step as the foot comes down. BodyMotion and Head count the steps. Everyone else's are louder than the
    /// player's own, since hearing someone coming is what they're for, and someone creeping is hard to hear.
    /// </summary>
    public sealed class Footsteps
    {
        private const float Heard = 34, Own = 0.35f;                          // metres, and how loud your own are next to someone else's
        private const float Creeping = 0.22f, Slowest = 2, Fastest = 10, Light = 0.55f;
        private const float HardLanding = 8.5f, SoftLanding = 3;              // metres a second. RunnerBody plays the player's own hard ones.

        private int _steps, _landings;

        /// <summary>Call once a frame, when they've been drawn. hard is rock or metal underfoot, rather than earth. inHead is the player's own steps seen through their eyes, so they fit how the view moves.</summary>
        public void Hear(Sounds sounds, BodyMotion body, Vector3 at, float speed, bool isYou, bool hard, int? inHead = null)
        {
            int steps = inHead ?? body.Steps;
            int walked = steps - _steps;
            bool landed = body.Landings != _landings;
            (_steps, _landings) = (steps, body.Landings);
            if (!sounds) return;
            string step = hard ? "footstep_hard" : "footstep";
            if (landed && body.Fell > SoftLanding)
            {
                bool heavy = body.Fell > HardLanding;
                if (!heavy) Play(sounds, step, at, isYou, 0.8f);
                else if (!isYou) Play(sounds, "land", at, false, Mathf.InverseLerp(SoftLanding, 24, body.Fell));
                return;
            }
            // A bigger jump than that is a change of view, or someone who's been put somewhere.
            if (walked < 1 || walked > 2) return;
            Play(sounds, step, at, isYou, body.State == "CrouchWalk" ? Creeping : Mathf.Lerp(Light, 1, Mathf.InverseLerp(Slowest, Fastest, speed)));
        }

        private static void Play(Sounds sounds, string sound, Vector3 at, bool isYou, float hard)
        {
            if (isYou) sounds.Play(sound, hard * Own);
            else sounds.PlayAt(sound, at, Heard, hard);
        }
    }
}
