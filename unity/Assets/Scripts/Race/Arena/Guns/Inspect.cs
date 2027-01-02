using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace
{
    /// <summary>
    /// How a gun is turned over and played with when its owner has a good look at it. It's only for show: nothing in the rules knows about it, and GunView
    /// drops it the moment they do anything else. Places on a gun are from its grip in metres: right, up and forwards. Turns are degrees: nose down, to the
    /// right, and over to the left.
    /// </summary>
    public sealed class Inspect
    {
        /// <summary>By then the gun is turned like this. GunView works out how far away it has to be to fit the view.</summary>
        public readonly struct Key
        {
            public readonly float When, Right, Up;   // Right and Up are how far its middle is from the middle of the view, in metres
            public readonly Vector3 Turn;
            public Key(float when, Vector3 turn, float right = 0, float up = 0) => (When, Turn, Right, Up) = (when, turn, right, up);
        }

        /// <summary>There: goes there, stays, and comes back. Spin: once through the whole turn, quick and then slowing. Shake: to and fro, Beats times.</summary>
        public enum Way { There, Spin, Shake }

        /// <summary>A part that moves, or the whole gun if Part is null.</summary>
        public sealed class Toy
        {
            public string Part, Sound;
            public float From, To;
            public Vector3 By, Turn;
            public Way How;
            public int Beats = 1;

            /// <summary>How much of By and Turn it has at a time.</summary>
            public float At(float time)
            {
                if (time <= From || time >= To) return 0;
                float k = (time - From) / (To - From);
                switch (How)
                {
                    case Way.Spin: return 1 - (1 - k) * (1 - k) * (1 - k);
                    case Way.Shake: return (float)(Math.Sin(k * Beats * 2 * Math.PI) * Math.Sin(k * Math.PI));
                    default: return Ease(Math.Min(time - From, To - time) / Math.Min(0.16f, (To - From) / 2));
                }
            }
        }

        /// <summary>The free left hand touches it there. If that's a part that's moving, the hand goes with it.</summary>
        public sealed class Touch
        {
            public float From, To;
            public Vector3 At;
            public string Part;
            public bool Fist;    // closed round it, rather than flat
        }

        public float Time;
        public Key[] Keys;
        public Toy[] Toys = Array.Empty<Toy>();
        public Touch[] Touches = Array.Empty<Touch>();
        /// <summary>When the left hand lets go of a two-handed gun, and when it takes hold again.</summary>
        public float Free = 99, Holds = 99;
        /// <summary>Thrown up to turn over in the air, and caught. Flips is how many times.</summary>
        public float Throw = 99, Catch = 99;
        public int Flips = 1;

        public static float Ease(float k)
        {
            k = Math.Clamp(k, 0, 1);
            return k * k * (3 - 2 * k);
        }

        // ---------- The ways of holding one up ----------

        private static readonly Vector3 Left = new Vector3(-10, -66, 10);   // its left side, nose to the left
        private static readonly Vector3 Right = new Vector3(-62, -22, 74);  // its right side, nose up
        private static readonly Vector3 Top = new Vector3(-50, -30, 14);    // from above, nose up
        private static readonly Vector3 Inside = new Vector3(-26, -60, 4);  // side on with its nose up, so the way it breaks open shows

        private static Key K(float when, Vector3 turn, float right = 0, float up = 0) => new Key(when, turn, right, up);
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static Toy There(string part, float from, float to, Vector3 by, Vector3 turn, string sound = null) => new Toy { Part = part, From = from, To = to, By = by, Turn = turn, Sound = sound };
        private static Toy Spin(string part, float from, float to, Vector3 turn, string sound = null) => new Toy { Part = part, From = from, To = to, Turn = turn, How = Way.Spin, Sound = sound };
        private static Toy Shake(string part, float from, float to, int beats, Vector3 by, Vector3 turn, string sound = null) => new Toy { Part = part, From = from, To = to, Beats = beats, By = by, Turn = turn, How = Way.Shake, Sound = sound };
        private static Touch Pat(float from, float to, Vector3 at, string part = null) => new Touch { From = from, To = to, At = at, Part = part };
        private static Touch Grab(float from, float to, Vector3 at, string part = null) => new Touch { From = from, To = to, At = at, Part = part, Fist = true };

        // ---------- Each gun's ----------

        private static readonly Dictionary<string, Inspect> ById = new Dictionary<string, Inspect>
        {
            // Flicks the pod open and shut, then tosses it.
            ["peashooter"] = new Inspect
            {
                Time = 3.3f, Keys = new[] { K(0.3f, Left), K(0.95f, Left + V(-4, 6, 4)), K(1.35f, Right), K(2.0f, Right + V(4, -6, 4)), K(2.3f, V(-12, -20, 6)) },
                Toys = new[] { There("Slide", 0.55f, 0.95f, V(0, 0, -0.045f), default, "gun_bolt"), There("Slide", 1.6f, 1.85f, V(0, 0, -0.03f), default, "gun_bolt") },
                Throw = 2.3f, Catch = 2.85f
            },
            // Spins the drum, listens to it run down, cocks the hammer and gives him a twirl.
            ["grandad"] = new Inspect
            {
                Time = 4.0f, Keys = new[] { K(0.35f, Right), K(1.7f, Right + V(6, -8, 6)), K(2.1f, Left), K(2.75f, Left + V(-6, 6, 4)), K(3.0f, V(-14, -18, 6)) },
                Toys = new[] { Spin("Cylinder", 0.72f, 2.0f, V(0, 0, 1080), "gun_shell"), There("Hammer", 2.25f, 2.65f, default, V(-26, 0, 0), "gun_bolt") },
                Touches = new[] { Pat(0.45f, 0.82f, V(0.07f, 0.12f, 0.08f)) }, Throw = 3.0f, Catch = 3.55f
            },
            // Winds it up, and it chatters.
            ["chatterbox"] = new Inspect
            {
                Time = 3.7f, Keys = new[] { K(0.35f, Left + V(0, 6, 0)), K(1.6f, Left + V(-4, 0, 4)), K(1.95f, V(-8, -96, 6)), K(2.9f, V(-4, -88, 2)) },
                Toys = new[] { Spin("Key", 0.7f, 1.6f, V(720, 0, 0), "gun_reload"), Shake("Jaw", 1.95f, 2.95f, 11, default, V(15, 0, 0), "gun_hopper"), Shake(null, 1.95f, 2.95f, 9, V(0, 0.006f, 0), V(2, 0, 3)) },
                Touches = new[] { Grab(0.5f, 1.45f, V(-0.13f, 0.14f, -0.055f)) }
            },
            // Shakes the gumballs up and watches them settle.
            ["bank_shot"] = new Inspect
            {
                Time = 3.5f, Keys = new[] { K(0.35f, Left + V(0, 14, 0)), K(1.4f, Left + V(0, 20, -6)), K(1.8f, Right + V(22, 0, 0)), K(2.7f, Right + V(26, -8, 4)) },
                Toys = new[] { Shake(null, 0.5f, 1.3f, 5, V(0, 0.030f, 0), V(5, 0, 8), "gun_hopper"), Shake("Globe", 0.5f, 1.4f, 7, V(0, 0.004f, 0), V(0, 0, 7)), Spin("Globe", 2.05f, 2.9f, V(0, 360, 0), "gun_hopper") },
                Touches = new[] { Pat(1.85f, 2.25f, V(0.06f, 0.25f, 0.03f)) }
            },
            // Turns the hand wheel, and the needle goes up and down with it.
            ["sewing_machine"] = new Inspect
            {
                Time = 3.7f, Keys = new[] { K(0.35f, Left), K(0.95f, Left + V(-4, 6, 4)), K(1.4f, Right), K(2.8f, Right + V(6, -8, 6)) }, Free = 1.0f, Holds = 3.1f,
                Toys = new[] { Spin("Wheel", 1.75f, 2.75f, V(1080, 0, 0), "gun_reload"), Spin("Spool", 1.75f, 2.75f, V(0, 720, 0)), Shake("Needle", 1.75f, 2.65f, 6, V(0, 0.03f, 0), default) },
                Touches = new[] { Pat(1.5f, 1.95f, V(0.09f, 0.16f, -0.02f)) }
            },
            // Flicks it open to see what's left, and snaps it shut.
            ["stapler"] = new Inspect
            {
                Time = 3.6f, Keys = new[] { K(0.35f, Left), K(0.8f, Left + V(-8, 10, 4)), K(1.15f, Left + V(-2, 22, -14)), K(1.95f, Left + V(-4, 16, -10)), K(2.3f, Right), K(2.85f, Right + V(4, -6, 4)) }, Free = 0.6f, Holds = 3.0f,
                Toys = new[] { There("Slide", 1.0f, 1.9f, default, V(-34, 0, 0), "gun_break"), There("Slide", 2.4f, 2.56f, default, V(-9, 0, 0), "gun_bolt"), There("Slide", 2.62f, 2.78f, default, V(-9, 0, 0), "gun_bolt") },
                Touches = new[] { Grab(0.70f, 1.08f, V(0, 0.20f, 0.20f)), Pat(1.66f, 2.05f, V(-0.02f, 0.24f, 0.14f), "Slide") }
            },
            // By the book: the magazine out and in, and the bolt back.
            ["foreman"] = new Inspect
            {
                Time = 3.9f, Keys = new[] { K(0.35f, Left), K(1.65f, Left + V(-6, 8, 6)), K(2.1f, Right), K(3.0f, Right + V(6, -8, 6)) }, Free = 0.5f, Holds = 3.2f,
                Toys = new[] { There("Magazine", 0.85f, 1.5f, V(0, -0.10f, 0), V(-8, 0, 0), "gun_reload"), There("Bolt", 2.35f, 2.75f, V(0, 0, -0.075f), default, "gun_bolt") },
                Touches = new[] { Grab(0.65f, 1.6f, V(-0.02f, -0.06f, 0.178f), "Magazine"), Grab(2.15f, 2.7f, V(0.08f, 0.125f, -0.015f), "Bolt") }
            },
            // One, two, three along the squares.
            ["hopscotch"] = new Inspect
            {
                Time = 3.6f, Keys = new[] { K(0.35f, Left), K(1.75f, Left + V(-4, 8, 6)), K(2.15f, Right), K(2.8f, Right + V(6, -8, 6)) }, Free = 0.4f, Holds = 3.0f,
                Toys = new[] { Shake(null, 0.68f, 0.84f, 1, default, V(0, 2.5f, 0), "gun_bounce"), Shake(null, 1.0f, 1.16f, 1, default, V(0, 2.5f, 0), "gun_bounce"), Shake(null, 1.32f, 1.48f, 1, default, V(0, 2.5f, 0), "gun_bounce") },
                Touches = new[] { Pat(0.52f, 0.86f, V(-0.06f, 0.11f, -0.10f)), Pat(0.86f, 1.18f, V(-0.06f, 0.11f, 0.02f)), Pat(1.18f, 1.58f, V(-0.06f, 0.11f, 0.13f)) }
            },
            // Two short bursts of the chisel, and it shakes them about.
            ["jackhammer"] = new Inspect
            {
                Time = 3.7f, Keys = new[] { K(0.4f, Left), K(1.3f, Left + V(-6, 8, 6)), K(1.75f, Right), K(2.85f, Right + V(6, -8, 6)) },
                Toys = new[]
                {
                    Shake("Slide", 1.95f, 2.3f, 4, V(0, 0, 0.055f), default, "gun_pump"), Shake(null, 1.95f, 2.3f, 4, V(0.004f, 0.012f, 0), V(1, 1, 2)),
                    Shake("Slide", 2.42f, 2.8f, 5, V(0, 0, 0.055f), default, "gun_pump"), Shake(null, 2.42f, 2.8f, 5, V(0.004f, 0.012f, 0), V(1, 1, 2))
                }
            },
            // Opens the tap, and racks the pump.
            ["pipe_dream"] = new Inspect
            {
                Time = 3.9f, Keys = new[] { K(0.35f, Right), K(1.55f, Right + V(6, -8, 6)), K(2.0f, Left), K(2.9f, Left + V(-6, 8, 6)) }, Free = 0.3f, Holds = 1.75f,
                Toys = new[] { Spin("Wheel", 0.8f, 1.6f, V(720, 0, 0), "gun_reload"), There("Pump", 2.25f, 2.62f, V(0, 0, -0.13f), default, "gun_pump") },
                Touches = new[] { Pat(0.55f, 1.0f, V(0.11f, 0.13f, 0.03f)) }
            },
            // Breaks it open, looks down both barrels and flicks it shut.
            ["terrible_twins"] = new Inspect
            {
                Time = 3.5f, Keys = new[] { K(0.35f, Left), K(0.8f, Left + V(-4, 8, 4)), K(1.15f, Inside), K(1.85f, Inside + V(-4, 6, 4)), K(2.15f, Right), K(2.75f, Right + V(6, -8, 6)) }, Free = 0.9f, Holds = 2.9f,
                Toys = new[] { There("Barrels", 1.0f, 2.05f, default, V(46, 0, 0), "gun_break"), There("Barrels", 2.06f, 2.16f, default, V(3, 0, 0), "gun_bolt") }
            },
            // Slowly: the bolt up and back, and a pat on the stock.
            ["long_goodbye"] = new Inspect
            {
                Time = 4.5f, Keys = new[] { K(0.45f, Right), K(1.5f, Right + V(6, -8, 6)), K(2.05f, Left), K(3.5f, Left + V(-6, 8, 6)) }, Free = 1.45f, Holds = 3.8f,
                Toys = new[] { There("Bolt", 2.4f, 3.3f, default, V(0, 0, -50), "gun_bolt"), There("Bolt", 2.55f, 3.15f, V(0, 0, -0.075f), default) },
                Touches = new[] { Grab(2.15f, 3.25f, V(-0.105f, 0.10f, -0.036f), "Bolt") }
            },
            // Peck, peck, peck.
            ["woodpecker"] = new Inspect
            {
                Time = 3.7f, Keys = new[] { K(0.35f, Left), K(1.65f, Left + V(-4, 8, 6)), K(2.05f, Right), K(2.85f, Right + V(6, -8, 6)) }, Free = 1.75f, Holds = 3.05f,
                Toys = new[]
                {
                    There(null, 0.62f, 0.80f, V(-0.02f, 0, 0), V(9, 0, 0), "gun_thunk"), There(null, 0.88f, 1.06f, V(-0.02f, 0, 0), V(9, 0, 0), "gun_thunk"), There(null, 1.14f, 1.32f, V(-0.02f, 0, 0), V(9, 0, 0), "gun_thunk"),
                    There("Bolt", 2.3f, 2.7f, V(0, 0, -0.075f), default, "gun_bolt")
                },
                Touches = new[] { Grab(2.05f, 2.65f, V(0.084f, 0.135f, -0.05f), "Bolt") }
            },
            // Flag down and up, and a knock on the door.
            ["special_delivery"] = new Inspect
            {
                Time = 3.8f, Keys = new[] { K(0.4f, Right + V(14, 0, 0)), K(1.55f, Right + V(18, -8, 6)), K(2.0f, Left), K(2.9f, Left + V(-4, 8, 4)) }, Free = 0.3f, Holds = 3.15f,
                Toys = new[] { There("Flag", 0.75f, 1.4f, default, V(-80, 0, 0), "gun_bolt"), Shake(null, 2.3f, 2.46f, 1, default, V(0, 2, 0), "gun_thunk"), Shake(null, 2.56f, 2.72f, 1, default, V(0, 2, 0), "gun_thunk") },
                Touches = new[] { Pat(0.55f, 1.0f, V(0.12f, 0.24f, -0.055f), "Flag"), Grab(2.14f, 2.48f, V(-0.11f, 0.17f, -0.05f)), Grab(2.48f, 2.8f, V(-0.11f, 0.17f, -0.05f)) }
            },
            // Spins the drum, then pulls the plunger back and lets it go.
            ["pinball"] = new Inspect
            {
                Time = 3.9f, Keys = new[] { K(0.35f, Left), K(1.6f, Left + V(-4, 8, 6)), K(2.05f, Right), K(3.0f, Right + V(6, -8, 6)) }, Free = 0.4f, Holds = 3.2f,
                Toys = new[] { Spin("Cylinder", 0.75f, 1.8f, V(0, 0, 720), "gun_hopper"), There("Plunger", 2.35f, 2.85f, V(0, 0, -0.05f), default, "gun_pump") },
                Touches = new[] { Pat(0.5f, 0.92f, V(-0.11f, 0.13f, 0.10f)), Grab(2.15f, 2.72f, V(0, 0.15f, -0.20f), "Plunger") }
            },
            // Grinds a few beans by hand.
            ["coffee_grinder"] = new Inspect
            {
                Time = 4.2f, Keys = new[] { K(0.45f, Top + V(8, -6, 0)), K(2.3f, Top + V(4, -12, 4)), K(2.8f, Left), K(3.45f, Left + V(-4, 8, 4)) }, Free = 0.3f, Holds = 3.5f,
                Toys = new[] { Spin("Crank", 0.95f, 2.4f, V(0, 720, 0), "gun_hopper"), Spin("Barrels", 1.0f, 3.1f, V(0, 0, 720)) },
                Touches = new[] { Grab(0.6f, 2.0f, V(0.08f, 0.345f, -0.045f), "Crank") }
            },
            // Lifts the lid to see if it has boiled.
            ["kettle"] = new Inspect
            {
                Time = 3.7f, Keys = new[] { K(0.35f, Left), K(0.8f, Left + V(0, 10, 0)), K(1.15f, Top + V(8, 0, 0)), K(2.0f, Top + V(2, -6, 4)), K(2.35f, Right + V(14, 0, 0)), K(2.95f, Right + V(18, -8, 4)) }, Free = 0.6f, Holds = 3.1f,
                Toys = new[] { There("Lid", 1.1f, 2.0f, V(-0.03f, 0.09f, 0), V(0, 0, 38), "gun_shell"), Shake("Lid", 2.05f, 2.35f, 3, V(0, 0.006f, 0), V(5, 0, 5)) },
                Touches = new[] { Grab(0.92f, 2.05f, V(0, 0.30f, 0.05f), "Lid") }
            },
            // Scratches the record.
            ["disc_jockey"] = new Inspect
            {
                Time = 3.9f, Keys = new[] { K(0.4f, Top + V(-6, 0, 0)), K(2.0f, Top + V(-10, -8, 4)), K(2.45f, Right), K(3.1f, Right + V(6, -8, 6)) }, Free = 0.3f, Holds = 3.25f,
                Toys = new[] { Shake("Record", 0.75f, 1.9f, 4, default, V(0, 70, 0), "gun_reload"), Shake(null, 0.75f, 1.9f, 4, default, V(0, 0, 2)) },
                Touches = new[] { Pat(0.5f, 1.95f, V(-0.07f, 0.185f, 0.13f), "Record") }
            },
            // Shakes up the soap, and flicks the fan round.
            ["bubble_trouble"] = new Inspect
            {
                Time = 3.6f, Keys = new[] { K(0.35f, Left), K(1.3f, Left + V(0, 10, -6)), K(1.75f, Right + V(14, 0, 0)), K(2.75f, Right + V(18, -8, 6)) }, Free = 1.4f, Holds = 3.0f,
                Toys = new[] { Shake(null, 0.5f, 1.25f, 5, V(0, 0.028f, 0), V(4, 0, 9), "gun_pour"), Spin("Fan", 2.1f, 2.95f, V(0, 0, 1080), "gun_bolt") },
                Touches = new[] { Pat(1.85f, 2.25f, V(0.05f, 0.14f, 0.34f)) }
            },
            // Hard to starboard, and tries the point of the harpoon.
            ["captains_hook"] = new Inspect
            {
                Time = 3.9f, Keys = new[] { K(0.35f, Right), K(1.75f, Right + V(6, -8, 6)), K(2.2f, Left), K(3.0f, Left + V(-6, 8, 6)) }, Free = 0.3f, Holds = 3.2f,
                Toys = new[] { Spin("Wheel", 0.8f, 1.85f, V(720, 0, 0), "gun_reload"), There("Load", 2.5f, 2.85f, V(0, 0, -0.04f), default, "gun_bolt") },
                Touches = new[] { Pat(0.55f, 1.0f, V(0.11f, 0.11f, 0.045f)) }
            },
            // Looks it in the eye, gives it a slap, and tosses it.
            ["wet_kipper"] = new Inspect
            {
                Time = 3.6f, Keys = new[] { K(0.35f, V(-6, -62, 8)), K(1.5f, V(-10, -54, 12)), K(1.9f, V(-12, 52, 14)), K(2.4f, V(-12, 44, 10)), K(2.6f, V(-4, 0, 0)) },
                Toys = new[] { Shake(null, 0.82f, 1.1f, 2, V(0.012f, 0, 0), V(0, 9, 5), "gun_wet_kipper"), Shake(null, 1.9f, 2.4f, 4, default, V(0, 6, 4)) },
                Touches = new[] { Pat(0.55f, 0.98f, V(-0.05f, 0.24f, 0.22f)) }, Throw = 2.6f, Catch = 3.15f
            },
        };

        /// <summary>The courses' two, which have no parts that move.</summary>
        private static readonly Inspect Plain = new Inspect { Time = 2.8f, Keys = new[] { K(0.35f, Left), K(1.05f, Left + V(-6, 8, 6)), K(1.5f, Right), K(2.2f, Right + V(6, -8, 6)) } };

        /// <summary>The one for this gun. Anything without its own is just turned over to see both sides.</summary>
        public static Inspect Of(string gun) => gun != null && ById.TryGetValue(gun, out var own) ? own : Plain;
        public static bool HasOwn(string gun) => ById.ContainsKey(gun);
    }
}
