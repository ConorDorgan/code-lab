using System.Numerics;

namespace FootRace
{
    /// <summary>Told about everything in a race that's heard or flashes by. This one keeps quiet; RaceShow is the one players see.</summary>
    public class Show
    {
        public virtual void Sound(string name) { }
        public virtual void Sound(string name, float intensity) => Sound(name);
        public virtual void SoundAt(string name, Vector3 where, float range, float intensity = 1f) => Sound(name, intensity);
        /// <summary>A message for the player.</summary>
        public virtual void Note(string title, string text = "") { }
        /// <summary>The player fell in the lava, here on its surface.</summary>
        public virtual void Burned(Vector3 at) { }
        /// <summary>The player lost health. gone means it was the last of it.</summary>
        public virtual void Hurt(float amount, bool gone) { }
        /// <summary>The player landed, going down this fast.</summary>
        public virtual void Landed(float speed) { }
        /// <summary>One of the player's shots landed. finished means it took the last of someone's health.</summary>
        public virtual void Marker(bool finished) { }
        /// <summary>The player's chicken hit someone.</summary>
        public virtual void Smacked() { }
        /// <summary>The player's lasso caught someone.</summary>
        public virtual void Lassoed() { }
        /// <summary>The player fired.</summary>
        public virtual void Fired(string weapon) { }

        public virtual void Puff(Vector3 feet, string colour, float size = 1) { }
        public virtual void Beam(Vector3 from, Vector3 to) { }
        public virtual void Tracer(Vector3 from, Vector3 to, bool yours = true) { }
        public virtual void Flash(Vector3 at, bool yours = true) { }
        public virtual void Dust(Vector3 at) { }
        /// <summary>The player bounced on this.</summary>
        public virtual void Sprang(Block from) { }
        public virtual void Fist(Vector3 feet, Vector3 way) { }
        /// <summary>A bolt or a meteor landed.</summary>
        public virtual void Struck(Strike strike) { }
        /// <summary>Something blew up, with a blast this wide.</summary>
        public virtual void Boom(Vector3 at, float reach) { }
        /// <summary>A ring that spreads this far.</summary>
        public virtual void Ring(Vector3 feet, float reach = 11) { }
    }
}
