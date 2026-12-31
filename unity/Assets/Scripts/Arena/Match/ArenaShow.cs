using System;
using UnityEngine;

namespace FootRace
{
    /// <summary>An arena's sounds and what flashes by, for the player. The arena's HUD hears about hits and messages from the arena itself.</summary>
    public sealed class ArenaShow : RaceShow
    {
        private const float BigHit = 50;

        private readonly ArenaHud _hud;
        private readonly Shake _shake;

        public ArenaShow(Sounds sounds, Hud courses, ArenaHud hud, ModelLibrary library, Func<Transform> parent, Shake shake) : base(sounds, courses, null, library, parent, null, shake, null)
        {
            _hud = hud;
            _shake = shake;
        }

        public override void Note(string title, string text = "") => _hud.Tell(title, text);

        public override void Hurt(float amount, bool gone)
        {
            _hud.Flash();
            Sound("hurt", Mathf.Lerp(0.4f, 1, amount / BigHit));
            _shake.Raise(gone ? 0.6f : Mathf.Lerp(0.22f, 0.45f, amount / BigHit)); // guns hit often, and being shot shouldn't stop anyone shooting back
        }

        public override void Landed(float speed) { } // the eyes and the gun dip
        public override void Marker(bool finished) { }
        public override void Fired(string weapon) { }
    }
}
