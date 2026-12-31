using System.Collections.Generic;

namespace FootRace
{
    /// <summary>How loud the arena's guns are. The rest of the mix is in AudioMix.</summary>
    public static class GunSounds
    {
        public static readonly Dictionary<string, AudioMix.Entry> Table = new Dictionary<string, AudioMix.Entry>();
    }
}
