using System;
using UnityEngine;

namespace FootRace
{
    /// <summary>An arena's sounds and what flashes by, for the player. The arena's HUD hears about hits and messages from the arena itself.</summary>
    public sealed class ArenaShow : RaceShow
    {
        private const float BigHit = 50, SoftLanding = 13, HardLanding = 26;

        private readonly ArenaHud _hud;
        private readonly Shake _shake;

        public ArenaShow(Sounds sounds, Hud courses, ArenaHud hud, ModelLibrary library, Func<Transform> parent, Shake shake) : base(sounds, courses, null, library, parent, null, shake)
        {
            _hud = hud;
            _shake = shake;
        }

        public override void Note(string title, string text = "") => _hud.Tell(title, text);

        public override void Hurt(float amount, bool gone)
        {
            _hud.Flash();
            Sound("hurt", Mathf.Lerp(0.4f, 1, amount / BigHit));
            _shake.Add(gone ? 0.7f : Mathf.Lerp(0.2f, 0.6f, amount / BigHit)); // guns hit often, so less than a hammer does
        }

        public override void Landed(float speed) => _shake.Add(0.4f * Mathf.InverseLerp(SoftLanding, HardLanding, speed));
        public override void Marker(bool finished) { }
        public override void Fired(string weapon) { }
    }
}
