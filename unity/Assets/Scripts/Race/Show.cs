using System.Numerics;

namespace FootRace
{
    /// <summary>Told about everything in a race that's heard or flashes by. This one keeps quiet; RaceShow is the one players see.</summary>
    public class Show
    {
        public virtual void Sound(string name) { }
        /// <summary>A message for the player.</summary>
        public virtual void Note(string title, string text = "") { }
        /// <summary>The player lost health.</summary>
        public virtual void Hurt() { }
        /// <summary>One of the player's shots landed. finished means it took the last of someone's health.</summary>
        public virtual void Marker(bool finished) { }
        /// <summary>The player fired.</summary>
        public virtual void Fired(string weapon) { }

        public virtual void Puff(Vector3 feet, string colour, float size = 1) { }
        public virtual void Beam(Vector3 from, Vector3 to) { }
        public virtual void Tracer(Vector3 from, Vector3 to) { }
        public virtual void Flash(Vector3 at) { }
        public virtual void Dust(Vector3 at) { }
        public virtual void Fist(Vector3 feet, Vector3 way) { }
        public virtual void Ring(Vector3 feet) { }
    }
}
