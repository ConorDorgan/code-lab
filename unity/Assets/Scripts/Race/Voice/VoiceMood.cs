using System;
using System.Collections.Generic;
using System.Linq;

namespace FootRace
{
    /// <summary>What a voice sounds like. VoiceFx makes it so, and glides from one to the next.</summary>
    public sealed class VoiceMood
    {
        public string Name;
        /// <summary>Semitones up or down, and a wobble on top: how far, and how many times a second.</summary>
        public float Pitch, Wobble, WobbleRate = 5;
        /// <summary>Everything below and above these is taken away, in Hz.</summary>
        public float Above = 90, Below = 11000;
        /// <summary>Overdriven, like a cheap loudspeaker, 0 to 1.</summary>
        public float Drive;
        /// <summary>A robot's buzz: how much, and its note in Hz.</summary>
        public float Ring, RingRate = 60;
        /// <summary>Shivering loudness: how much, and how many times a second.</summary>
        public float Shiver, ShiverRate = 9;
        /// <summary>A bad radio: how much crackles and drops out.</summary>
        public float Crackle;
        /// <summary>The ringing of something small around their head, like a bowl: how much, and its note in Hz.</summary>
        public float Bowl, BowlRate = 180;
        /// <summary>Repeats: how loud, how far apart in seconds, and how much of each is left in the next.</summary>
        public float Echo, EchoGap = 0.28f, EchoKept = 0.4f;
        /// <summary>The space they're in: how much of it is heard, how big it is (0 to 1), and how dull its walls are (0 to 1).</summary>
        public float Space = 0.34f, Size = 0.78f, Dull = 0.35f;
        public float Gain = 1;

        internal VoiceMood Copy() => (VoiceMood)MemberwiseClone();

        internal void Toward(VoiceMood to, float k)
        {
            void Go(ref float from, float goal) => from += (goal - from) * k;
            Go(ref Pitch, to.Pitch); Go(ref Wobble, to.Wobble); Go(ref WobbleRate, to.WobbleRate); Go(ref Above, to.Above); Go(ref Below, to.Below); Go(ref Drive, to.Drive);
            Go(ref Ring, to.Ring); Go(ref RingRate, to.RingRate); Go(ref Shiver, to.Shiver); Go(ref ShiverRate, to.ShiverRate); Go(ref Crackle, to.Crackle); Go(ref Bowl, to.Bowl);
            Go(ref BowlRate, to.BowlRate); Go(ref Echo, to.Echo); Go(ref EchoGap, to.EchoGap); Go(ref EchoKept, to.EchoKept); Go(ref Space, to.Space); Go(ref Size, to.Size);
            Go(ref Dull, to.Dull); Go(ref Gain, to.Gain);
        }
    }

    /// <summary>Everything that can be happening to someone that their voice shows.</summary>
    [Flags]
    public enum Plight
    {
        None = 0, Out = 1, Frozen = 2, Balloons = 4, Rocket = 8, Falling = 16, Limp = 32, Storm = 64, Potato = 128, Hunted = 256, Meteors = 512, Smoke = 1024,
        Bubble = 2048, Mirror = 4096, Boosted = 8192, Hurt = 16384
    }

    public static class VoiceMoods
    {
        /// <summary>Where they are, when nothing's the matter.</summary>
        public static readonly VoiceMood
            Cave = new VoiceMood { Name = "Cave", Echo = 0.16f, EchoGap = 0.23f, EchoKept = 0.35f },
            Hall = new VoiceMood { Name = "Hall", Space = 0.2f, Size = 0.5f, Dull = 0.5f },
            Helmet = new VoiceMood { Name = "Helmet", Above = 420, Below = 3400, Drive = 0.35f, Crackle = 0.06f, Bowl = 0.15f, BowlRate = 240, Space = 0.08f, Size = 0.3f, Gain = 1.9f };

        /// <summary>What's happening to them, with what's heard over everything else first.</summary>
        public static readonly IReadOnlyList<(Plight When, VoiceMood Mood)> All = new[]
        {
            (Plight.Out, new VoiceMood { Name = "From beyond", Pitch = -5, Wobble = 0.35f, WobbleRate = 0.9f, Below = 2600, Space = 0.85f, Size = 0.97f, Dull = 0.2f, Echo = 0.45f, EchoGap = 0.42f, EchoKept = 0.55f, Gain = 0.75f }),
            (Plight.Frozen, new VoiceMood { Name = "Frozen", Pitch = 1.5f, Shiver = 0.85f, ShiverRate = 11, Wobble = 0.5f, WobbleRate = 11, Above = 380, Bowl = 0.35f, BowlRate = 820, Space = 0.4f, Size = 0.7f, Dull = 0 }),
            (Plight.Limp, new VoiceMood { Name = "Dazed", Pitch = -2, Wobble = 1.6f, WobbleRate = 3.2f, Below = 4200, Echo = 0.35f, EchoGap = 0.16f, EchoKept = 0.45f, Space = 0.45f }),
            (Plight.Rocket, new VoiceMood { Name = "On a rocket", Pitch = 1, Drive = 0.85f, Shiver = 0.4f, ShiverRate = 27, Above = 350, Below = 5200, Space = 0.3f, Gain = 0.9f }),
            (Plight.Storm, new VoiceMood { Name = "Under the storm", Crackle = 0.75f, Drive = 0.5f, Ring = 0.25f, RingRate = 100, Above = 300, Below = 4200 }),
            (Plight.Balloons, new VoiceMood { Name = "Helium", Pitch = 8, Above = 260 }),
            (Plight.Falling, new VoiceMood { Name = "Falling", Pitch = -3.5f, Space = 0.6f, Size = 0.93f, Dull = 0.25f, Echo = 0.45f, EchoGap = 0.3f, EchoKept = 0.55f }),
            (Plight.Potato, new VoiceMood { Name = "Hot potato", Pitch = 3, Wobble = 0.7f, WobbleRate = 7.5f }),
            (Plight.Hunted, new VoiceMood { Name = "Chicken", Pitch = 5, Wobble = 1.5f, WobbleRate = 6, Ring = 0.12f, RingRate = 45, Above = 500 }),
            (Plight.Bubble, new VoiceMood { Name = "In a bubble", Bowl = 0.7f, BowlRate = 210, Below = 2400, Wobble = 0.25f, WobbleRate = 2.2f, Space = 0.15f }),
            (Plight.Smoke, new VoiceMood { Name = "In smoke", Pitch = -1, Below = 950, Drive = 0.25f, Space = 0.25f, Dull = 0.8f, Gain = 1.35f }),
            (Plight.Mirror, new VoiceMood { Name = "Mirrored", Ring = 0.55f, RingRate = 74, Bowl = 0.25f, BowlRate = 440, Dull = 0.05f }),
            (Plight.Boosted, new VoiceMood { Name = "Too much energy", Pitch = 3.5f, Shiver = 0.25f, ShiverRate = 16 }),
            (Plight.Meteors, new VoiceMood { Name = "Meteors", Shiver = 0.35f, ShiverRate = 6, Drive = 0.3f, Space = 0.45f, Size = 0.9f }),
            (Plight.Hurt, new VoiceMood { Name = "Badly hurt", Pitch = -1, Below = 3200, Shiver = 0.3f, ShiverRate = 2.4f, Echo = 0.2f, EchoGap = 0.19f }),
        };

        public static VoiceMood For(Plight plight, VoiceMood place) => All.FirstOrDefault(a => (plight & a.When) != 0).Mood ?? place;

        /// <summary>An arena's own sound. The courses are all in the cave.</summary>
        public static VoiceMood Place(string arena) => arena == null || arena == "crystal_hollow" || arena == "lost_temple" ? Cave : arena == "moon_base" ? Helmet : Hall;

        private const float FallSpeed = 13;

        /// <summary>Someone on a course, whether it's this computer's player or a friend.</summary>
        public static Plight Of(Racer who, Race race)
        {
            Plight If(bool on, Plight what) => on ? what : Plight.None;
            var (e, p) = (who.Effects, race.Powers);
            if (who is Ghost gone && gone.HasLeft) return Plight.None;
            return If(who.Gone, Plight.Out) | If(e.Frozen > 0, Plight.Frozen) | If(who.IsLimp, Plight.Limp) | If(who.IsRiding, Plight.Rocket) | If(e.Floating > 0, Plight.Balloons) |
                If(who.Velocity.Y < -FallSpeed, Plight.Falling) | If(e.Shielded > 0, Plight.Bubble) | If(who.HasMirror, Plight.Mirror) | If(e.Boosted > 0, Plight.Boosted) |
                If(p.Barrages.Any(b => b.Over == who && b.Item == Loot.Storm), Plight.Storm) | If(p.Barrages.Any(b => b.Over == who && b.Item != Loot.Storm), Plight.Meteors) |
                If(p.Spuds.Any(s => s.On == who), Plight.Potato) | If(p.Hunters.Any(h => h.To == who), Plight.Hunted) | If(race.Pickups.Covers(who.Position), Plight.Smoke);
        }

        /// <summary>Someone in an arena.</summary>
        public static Plight Of(Fighter who) =>
            !who.IsAlive ? Plight.Out : (who.Velocity.Y < -FallSpeed ? Plight.Falling : 0) | (who.Health < who.Body.Health.Most * 0.3f ? Plight.Hurt : 0);
    }
}
