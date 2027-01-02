using System;
using System.Collections.Generic;
using System.Numerics;

namespace FootRace
{
    /// <summary>
    /// How a gun is reloaded, as its owner sees it. It's only for show: HeldGun has the rules, and the rounds are in at Time whatever this looks like. What comes
    /// after Time is a flourish, which ends as soon as they fire, aim or do anything else. Places on a gun are from its grip in metres: right, up and forwards. Turns
    /// are degrees: nose down, to the right, and over to the left. Seconds are for the gun's usual ReloadTime, and go faster with power cards.
    /// </summary>
    public sealed class Reload
    {
        /// <summary>By then it's there, and turned like this.</summary>
        public readonly struct Key
        {
            public readonly float When;
            public readonly Vector3 At, Turn;
            public Key(float when, Vector3 at, Vector3 turn) => (When, At, Turn) = (when, at, turn);
        }

        /// <summary>A part that's moved about, from where it belongs. Before the first key and after the last it stays where that has it.</summary>
        public sealed class Track
        {
            public string Part;
            public Key[] Keys;
        }

        /// <summary>What the left hand is at: a place in view, one on the gun, or its usual hold.</summary>
        public enum On { View, Gun, Hold }

        /// <summary>Where the middle of the left hand is by then. Close is 0 for flat and 1 for a fist. Roll 0 has the palm to the right, 90 up and -90 down.</summary>
        public readonly struct Hand
        {
            public readonly float When, Close, Roll;
            public readonly On What;
            public readonly string Part;   // it goes along with this one
            public readonly Vector3 At;
            public readonly Vector3? Way;  // half way there it's here, on the gun, to keep clear of it
            public Hand(float when, On what, Vector3 at, float close, float roll, string part = null, Vector3? way = null) => (When, What, At, Close, Roll, Part, Way) = (when, what, at, close, roll, part, way);
            public Hand Round(float x, float y, float z) => new Hand(When, What, At, Close, Roll, Part, V(x, y, z));
        }

        /// <summary>Something the left hand has brought. It's turned with the gun, and At is from the middle of the hand.</summary>
        public sealed class Prop
        {
            public string Model;
            public float From, To, Size = 1;
            public Vector3 At, Turn;
            public Key[] Keys = Array.Empty<Key>(); // added to those, for pouring
        }

        /// <summary>Something let go of, which falls out of view: one of the gun's parts, or a model. First is only for the first round of several.</summary>
        public sealed class Drop
        {
            public string Part, Model;
            public float When, Size = 1;
            public Vector3 At, Speed, Spin;  // At is on the gun, and Speed in view in metres a second
            public string From;              // the part At is on
            public bool First, EachMissing;  // one for every round that's gone
        }

        /// <summary>A stream of little balls: beans, water, steam or bubbles. They shrink away after Lasts seconds.</summary>
        public sealed class Pour
        {
            public float From, To, Rate = 60, Size = 0.02f, Lasts = 0.3f, Falls = 7, Spread = 0.15f;
            public Vector3 At, Speed;
            public string Colour;
        }

        public readonly struct Cue
        {
            public readonly float When, Knock; // Knock is metres a second up, for the gun
            public readonly string Sound;
            public Cue(float when, string sound, float knock = 0) => (When, Sound, Knock) = (when, sound, knock);
        }

        /// <summary>Up out of the hand to turn over in the air, this many times, and caught.</summary>
        public float TossFrom = 99, TossTo = 99;
        public int Flips = 1;

        public float Time, After;
        public Key[] Keys;
        public Hand[] Hands;
        public Track[] Tracks = Array.Empty<Track>();
        public Inspect.Toy[] Toys = Array.Empty<Inspect.Toy>();
        public Prop[] Props = Array.Empty<Prop>();
        public Drop[] Drops = Array.Empty<Drop>();
        public Pour[] Pours = Array.Empty<Pour>();
        public Cue[] Cues = Array.Empty<Cue>();
        /// <summary>When a part can't be seen: it's gone, and the new one isn't there yet.</summary>
        public (string Part, float From, float To)[] Gone = Array.Empty<(string, float, float)>();

        public float End => Time + After;

        public (Vector3 At, Vector3 Turn) Pose(float time) => Between(Keys, time, true);

        /// <summary>Between two keys, smoothly. Rests starts and ends it at nothing.</summary>
        public static (Vector3 At, Vector3 Turn) Between(Key[] keys, float time, bool rests = false)
        {
            if (keys.Length == 0) return default;
            int i = 0;
            while (i < keys.Length && keys[i].When <= time) i++;
            if (i == keys.Length) return rests ? default : (keys[i - 1].At, keys[i - 1].Turn);
            if (i == 0) return (keys[0].At, keys[0].Turn);
            float k = Inspect.Ease((time - keys[i - 1].When) / (keys[i].When - keys[i - 1].When));
            return (Vector3.Lerp(keys[i - 1].At, keys[i].At, k), Vector3.Lerp(keys[i - 1].Turn, keys[i].Turn, k));
        }

        // ---------- Short ways to say it ----------

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Key K(float when, Vector3 at, Vector3 turn) => new Key(when, at, turn);
        private static Key Still(float when) => new Key(when, default, default);
        private static Hand Bag(float when, float roll = 0) => new Hand(when, On.View, V(-0.20f, -0.50f, 0.36f), 0.45f, roll);   // at their belt, out of view
        private static Hand Held(float when) => new Hand(when, On.Hold, default, 0.6f, 75);
        private static Hand H(float when, float x, float y, float z, float close, float roll, string part = null) => new Hand(when, On.Gun, V(x, y, z), close, roll, part);
        private static Track Moves(string part, params Key[] keys) => new Track { Part = part, Keys = keys };
        private static Inspect.Toy There(string part, float from, float to, Vector3 by, Vector3 turn) => new Inspect.Toy { Part = part, From = from, To = to, By = by, Turn = turn };
        private static Inspect.Toy Spin(string part, float from, float to, Vector3 turn) => new Inspect.Toy { Part = part, From = from, To = to, Turn = turn, How = Inspect.Way.Spin };
        private static Inspect.Toy Shake(string part, float from, float to, int beats, Vector3 by, Vector3 turn) => new Inspect.Toy { Part = part, From = from, To = to, Beats = beats, By = by, Turn = turn, How = Inspect.Way.Shake };
        private static Cue C(float when, string sound, float knock = 0) => new Cue(when, sound, knock);

        private static readonly Vector3 Low = V(-0.26f, -0.44f, -0.10f); // from where a part belongs to out of view, where the hand picks up the new one

        // ---------- Each gun's ----------

        private static readonly Dictionary<string, Reload> ById = new Dictionary<string, Reload>
        {
            // Flings the empty tray of peas over the shoulder, claps a full one on top, and flips it.
            ["peashooter"] = new Reload
            {
                Time = 1.1f, After = 0.55f,
                Keys = new[] { Still(0), K(0.12f, V(-0.05f, 0.03f, 0), V(-8, -18, 34)), K(0.24f, V(-0.09f, 0.10f, 0), V(-34, -30, -24)), K(0.46f, V(-0.08f, 0.06f, 0), V(4, -34, -12)), K(0.76f, V(-0.08f, 0.07f, 0), V(8, -32, -10)), K(0.84f, V(-0.08f, 0.03f, 0), V(14, -30, -8)), K(1.02f, V(-0.05f, 0.06f, 0), V(-14, -16, -6)), K(1.55f, V(-0.03f, 0.05f, 0), V(-12, -8, 0)), Still(1.65f) },
                Tracks = new[] { Moves("Slide", Still(0.3f), K(0.31f, Low, V(0, 0, 40)), K(0.62f, V(-0.02f, 0.12f, 0), V(-10, 0, 14)), K(0.68f, V(0, 0.10f, 0), default), Still(0.78f)) },
                Gone = new[] { ("Slide", 0.20f, 0.34f) }, Drops = new[] { new Drop { Part = "Slide", When = 0.20f, Speed = V(-0.8f, 2.0f, 0.25f), Spin = V(-700, 60, 200) } },
                Hands = new[] { Bag(0.25f, -60), H(0.34f, -0.02f, 0.185f, 0, 0.42f, -72, "Slide"), H(0.84f, -0.02f, 0.185f, 0, 0.25f, -80, "Slide"), H(0.94f, -0.14f, 0.21f, -0.02f, 0.2f, -70), Bag(1.12f, -40) },
                Cues = new[] { C(0.16f, "gun_mag_out"), C(0.77f, "gun_slap", -0.9f), C(1.09f, "gun_bolt"), C(1.14f, "gun_twirl") }, TossFrom = 1.14f, TossTo = 1.52f
            },
            // Swings his drum out, shakes the cases on to the floor and thumbs the rounds in one by one. Then a spin, a flick of the wrist and up he goes.
            ["grandad"] = new Reload
            {
                Time = 0.34f, After = 1.15f,
                Keys = new[] { K(0, V(-0.09f, 0.10f, -0.03f), V(12, 17, -20)), K(0.20f, V(-0.09f, 0.10f, -0.03f), V(14, 18, -22)), K(0.34f, V(-0.09f, 0.105f, -0.03f), V(12, 17, -20)), K(0.66f, V(-0.09f, 0.11f, -0.03f), V(4, 10, -34)), K(0.78f, V(-0.05f, 0.08f, 0), V(-14, -12, 26)), K(0.95f, V(-0.05f, 0.07f, 0), V(-10, -8, 4)), K(1.36f, V(-0.03f, 0.05f, 0), V(-8, -4, 0)), Still(1.49f) },
                Toys = new[] { There("Cylinder", -9, 0.80f, V(-0.088f, -0.012f, 0), default), Spin("Cylinder", 0.42f, 1.0f, V(0, 0, 1080)), There("Hammer", 0.80f, 1.02f, default, V(-26, 0, 0)) },
                Tracks = new[] { Moves("Cylinder", Still(0.22f), K(0.339f, default, V(0, 0, 60)), K(0.3401f, default, default)) },
                Props = new[] { new Prop { Model = "prop_round", From = 0.02f, To = 0.215f, At = V(0.030f, 0.012f, 0.020f) } },
                Drops = new[] { new Drop { Model = "prop_round", When = 0.05f, At = V(-0.088f, 0.11f, -0.05f), Speed = V(-0.1f, 0.5f, -0.6f), Spin = V(500, 200, 300), First = true, EachMissing = true } },
                Hands = new[] { H(0, -0.16f, -0.10f, -0.13f, 0.75f, -12), H(0.12f, -0.125f, 0.145f, -0.115f, 0.72f, -20), H(0.215f, -0.118f, 0.145f, -0.045f, 0.7f, -20), H(0.34f, -0.16f, -0.10f, -0.13f, 0.75f, -12), H(0.42f, -0.17f, 0.13f, 0.075f, 0.1f, -30), H(0.50f, -0.15f, 0.03f, 0.075f, 0.15f, -10), Bag(0.74f) },
                Cues = new[] { C(0.215f, "gun_shell", 0.25f), C(0.42f, "gun_ratchet"), C(0.77f, "gun_snap", 0.9f), C(0.84f, "gun_bolt"), C(0.97f, "gun_twirl") }, TossFrom = 0.97f, TossTo = 1.36f
            },
            // Drops the clip, slaps in another, winds it up, and lets it have its say.
            ["chatterbox"] = new Reload
            {
                Time = 1.3f, After = 0.85f,
                Keys = new[] { Still(0), K(0.16f, V(-0.06f, 0.10f, 0), V(-26, 14, -32)), K(0.62f, V(-0.07f, 0.11f, 0), V(-22, 10, -28)), K(0.80f, V(-0.07f, 0.13f, 0), V(-26, 10, -24)), K(1.0f, V(-0.10f, 0.06f, 0.02f), V(-4, 16, 4)), K(1.34f, V(-0.10f, 0.06f, 0.02f), V(-6, 20, 6)), K(1.52f, V(-0.13f, 0.08f, 0.02f), V(-6, -62, 4)), K(1.95f, V(-0.13f, 0.08f, 0.02f), V(-2, -70, 0)), Still(2.15f) },
                Tracks = new[] { Moves("Magazine", Still(0.2f), K(0.21f, Low, default), K(0.62f, V(0, -0.20f, -0.045f), default), Still(0.76f)) },
                Gone = new[] { ("Magazine", 0.13f, 0.28f) }, Drops = new[] { new Drop { Part = "Magazine", When = 0.13f, Speed = V(0.05f, -0.5f, -0.1f), Spin = V(160, 0, 90) } },
                Toys = new[] { Spin("Key", 1.0f, 1.34f, V(720, 0, 0)), Shake("Jaw", 1.40f, 2.0f, 8, default, V(16, 0, 0)), Shake(null, 1.40f, 2.0f, 7, V(0, 0.006f, 0), V(2, 0, 3)) },
                Hands = new[] { Bag(0.2f, 50), H(0.28f, 0, -0.245f, -0.06f, 0.55f, 52, "Magazine"), H(0.77f, 0, -0.245f, -0.06f, 0.3f, 62, "Magazine"), H(0.96f, -0.135f, 0.14f, -0.055f, 0.8f, 0).Round(-0.17f, -0.05f, -0.06f), H(1.15f, -0.135f, 0.15f, -0.055f, 0.85f, 60), H(1.32f, -0.135f, 0.14f, -0.055f, 0.8f, -50), Bag(1.52f) },
                Cues = new[] { C(0.11f, "gun_mag_out"), C(0.74f, "gun_mag_in", 1.3f), C(0.99f, "gun_ratchet"), C(1.40f, "gun_hopper") }
            },
            // Unscrews the empty globe, lobs it away and screws on a full one. Then a rattle.
            ["bank_shot"] = new Reload
            {
                Time = 1.4f, After = 0.55f,
                Keys = new[] { Still(0), K(0.18f, V(-0.05f, -0.02f, 0.02f), V(10, 20, -14)), K(0.42f, V(-0.05f, -0.01f, 0.02f), V(12, 22, -18)), K(0.56f, V(-0.03f, -0.03f, 0.02f), V(8, 14, 8)), K(0.98f, V(-0.05f, -0.02f, 0.02f), V(12, 22, -14)), K(1.34f, V(-0.05f, 0, 0.02f), V(6, 14, -6)), K(1.50f, V(-0.05f, 0.03f, 0), V(-10, 0, 0)), K(1.80f, V(-0.05f, 0.03f, 0), V(-10, 0, 0)), Still(1.95f) },
                Toys = new[] { Spin("Globe", 1.02f, 1.34f, V(0, -360, 0)), Shake(null, 1.44f, 1.86f, 4, V(0, 0.028f, 0), V(4, 0, 9)), Shake("Globe", 1.44f, 1.9f, 5, V(0, 0.004f, 0), V(0, 0, 6)) },
                Tracks = new[] { Moves("Globe", Still(0.20f), K(0.40f, default, V(0, 200, 0)), K(0.50f, V(-0.20f, 0.03f, 0), V(0, 230, 10)), K(0.55f, V(-0.44f, -0.40f, -0.05f), V(0, 0, 40)), K(0.86f, V(-0.20f, 0.02f, 0), V(0, 0, 14)), Still(1.0f)) },
                Gone = new[] { ("Globe", 0.50f, 0.60f) }, Drops = new[] { new Drop { Part = "Globe", When = 0.50f, Speed = V(-1.7f, 1.3f, 0.1f), Spin = V(200, 0, 400) } },
                Hands = new[] { Bag(0.04f, -20), H(0.19f, -0.10f, 0.23f, 0.01f, 0.28f, -10), H(0.40f, -0.08f, 0.235f, -0.05f, 0.30f, -40), H(0.50f, -0.10f, 0.23f, 0.01f, 0.1f, 0, "Globe"), H(0.58f, -0.10f, 0.22f, 0.01f, 0.28f, 20, "Globe"), H(1.0f, -0.10f, 0.22f, 0.01f, 0.28f, 0, "Globe"), H(1.16f, -0.07f, 0.235f, -0.07f, 0.28f, -45), H(1.24f, -0.11f, 0.23f, 0.03f, 0.2f, 0), H(1.34f, -0.07f, 0.235f, -0.07f, 0.28f, -45), Bag(1.56f, -20) },
                Cues = new[] { C(0.20f, "gun_ratchet"), C(0.50f, "smack_whoosh"), C(0.99f, "gun_mag_in", -0.6f), C(1.04f, "gun_ratchet"), C(1.44f, "gun_hopper") }
            },
            // Plucks the empty bobbin and flicks it away, drops on a new one and runs it up with a slap of the wheel.
            ["sewing_machine"] = new Reload
            {
                Time = 1.5f, After = 0.5f,
                Keys = new[] { Still(0), K(0.22f, V(-0.05f, 0.00f, 0.06f), V(16, 12, -16)), K(0.44f, V(-0.05f, -0.01f, 0.06f), V(10, 14, -4)), K(0.90f, V(-0.05f, 0.00f, 0.06f), V(18, 14, -16)), K(1.02f, V(-0.05f, -0.02f, 0.06f), V(20, 12, -14)), K(1.22f, V(-0.06f, 0.04f, 0.04f), V(-4, -12, 34)), K(1.45f, V(-0.06f, 0.05f, 0.04f), V(-6, -14, 36)), K(1.78f, V(-0.03f, 0.03f, 0), V(-10, -4, 8)), Still(2.0f) },
                Tracks = new[] { Moves("Spool", Still(0.28f), K(0.40f, V(-0.07f, 0.13f, 0), V(0, 0, 30)), K(0.44f, Low, default), K(0.86f, V(-0.01f, 0.11f, 0), V(0, 0, 12)), Still(1.0f)) },
                Gone = new[] { ("Spool", 0.40f, 0.50f) }, Drops = new[] { new Drop { Part = "Spool", When = 0.40f, Speed = V(-1.5f, 1.5f, 0.2f), Spin = V(300, 0, 900) } },
                Toys = new[] { Spin("Wheel", 1.30f, 1.95f, V(1080, 0, 0)), Spin("Spool", 1.30f, 1.95f, V(0, 1080, 0)), Shake("Needle", 1.30f, 1.90f, 7, V(0, 0.032f, 0), default), Shake(null, 1.30f, 1.85f, 9, V(0, 0.003f, 0), V(0.8f, 0, 0.8f)) },
                Hands = new[] { Held(0.06f), H(0.26f, -0.035f, 0.28f, 0.065f, 0.55f, -70).Round(-0.17f, 0.14f, 0.12f), H(0.40f, -0.035f, 0.28f, 0.065f, 0.4f, -50, "Spool"), H(0.48f, -0.035f, 0.28f, 0.065f, 0.55f, -40, "Spool"), H(1.01f, -0.035f, 0.28f, 0.065f, 0.5f, -75, "Spool"), H(1.20f, 0.02f, 0.27f, -0.05f, 0.15f, -85), H(1.34f, 0.07f, 0.19f, -0.13f, 0.15f, -70), Held(1.64f).Round(-0.17f, 0.2f, 0.02f) },
                Cues = new[] { C(0.28f, "gun_mag_out"), C(0.40f, "smack_whoosh"), C(0.98f, "gun_mag_in", -0.5f), C(1.28f, "gun_slap"), C(1.31f, "gun_ratchet") }
            },
            // Flips the top right open, flicks out the bent strip, lays in a new one and slams it. Clack, clack, to be sure.
            ["stapler"] = new Reload
            {
                Time = 1.7f, After = 0.5f,
                Keys = new[] { Still(0), K(0.14f, V(-0.05f, 0.00f, 0.02f), V(14, -14, -6)), K(0.28f, V(-0.07f, 0.06f, 0.02f), V(-18, -22, -14)), K(0.42f, V(-0.07f, 0.04f, 0.04f), V(10, -30, -12)), K(1.05f, V(-0.07f, 0.05f, 0.04f), V(12, -28, -12)), K(1.22f, V(-0.07f, 0.02f, 0.04f), V(18, -24, -6)), K(1.44f, V(-0.05f, 0.05f, 0), V(-12, -18, 10)), K(1.95f, V(-0.05f, 0.05f, 0), V(-12, -22, 10)), Still(2.2f) },
                Toys = new[] { There("Slide", 0.12f, 1.24f, default, V(-64, 0, 0)), There("Slide", 1.58f, 1.72f, default, V(-10, 0, 0)), There("Slide", 1.78f, 1.92f, default, V(-10, 0, 0)) },
                Tracks = new[] { Moves("Magazine", Still(0.40f), K(0.41f, Low, V(0, 0, 60)), K(0.82f, V(-0.03f, 0.10f, -0.02f), V(-16, 0, 10)), K(0.92f, V(0, 0.03f, 0), V(-6, 0, 0)), Still(1.02f)) },
                Gone = new[] { ("Magazine", 0.28f, 0.46f) }, Drops = new[] { new Drop { Part = "Magazine", When = 0.28f, Speed = V(-0.4f, 1.9f, -0.2f), Spin = V(-500, 300, 100) }, new Drop { Model = "shot_staple", Size = 0.5f, When = 1.66f, At = V(0, 0.07f, 0.41f), Speed = V(-0.1f, 0.2f, 0.8f), Spin = V(600, 300, 0) }, new Drop { Model = "shot_staple", Size = 0.5f, When = 1.86f, At = V(0, 0.07f, 0.41f), Speed = V(0.1f, 0.2f, 0.8f), Spin = V(600, -300, 0) } },
                Hands = new[] { Held(0.16f), Bag(0.36f, -30), H(0.47f, -0.025f, 0.125f, 0.05f, 0.62f, -50, "Magazine"), H(1.02f, -0.025f, 0.125f, 0.05f, 0.55f, -62, "Magazine"), H(1.10f, -0.06f, 0.22f, 0.02f, 0.1f, -75, "Slide"), H(1.24f, -0.03f, 0.215f, 0.06f, 0.05f, -88, "Slide"), H(1.32f, -0.10f, 0.20f, 0.08f, 0.2f, -60), Held(1.58f).Round(-0.16f, 0.08f, 0.12f) },
                Cues = new[] { C(0.12f, "gun_mag_out"), C(0.28f, "gun_cases"), C(0.96f, "gun_shell"), C(1.20f, "gun_snap", -1.1f), C(1.60f, "gun_bolt"), C(1.80f, "gun_bolt") }
            },
            // Flicks the empty tape out sideways, flips a full one in the hand, knocks it home and racks the bolt.
            ["foreman"] = new Reload
            {
                Time = 1.9f, After = 0.45f,
                Keys = new[] { Still(0), K(0.14f, V(-0.04f, 0.06f, 0), V(-14, 2, -40)), K(0.28f, V(-0.09f, 0.09f, 0), V(-22, -10, 6)), K(0.55f, V(-0.09f, 0.10f, 0), V(-24, -2, -34)), K(0.98f, V(-0.09f, 0.10f, 0), V(-22, 0, -32)), K(1.10f, V(-0.09f, 0.12f, 0), V(-28, 0, -28)), K(1.36f, V(-0.07f, 0.05f, 0.02f), V(-6, -18, 38)), K(1.72f, V(-0.07f, 0.05f, 0.02f), V(-8, -20, 40)), K(1.95f, V(-0.04f, 0.05f, 0), V(-14, -4, 8)), Still(2.35f) },
                Tracks = new[] { Moves("Magazine", Still(0.3f), K(0.31f, Low, V(0, 0, -30)), K(0.56f, V(-0.13f, -0.16f, 0), V(0, 0, -30)), K(0.70f, V(-0.13f, -0.04f, 0), V(200, 0, -20)), K(0.84f, V(-0.11f, -0.15f, 0), V(360, 0, -10)), K(0.97f, V(0, -0.13f, 0.01f), V(360, 0, 0)), K(1.08f, default, V(360, 0, 0))) },
                Gone = new[] { ("Magazine", 0.24f, 0.38f) }, Drops = new[] { new Drop { Part = "Magazine", When = 0.24f, Speed = V(-1.3f, 0.5f, 0.2f), Spin = V(100, 0, 500) } },
                Toys = new[] { There("Bolt", 1.42f, 1.66f, V(0, 0, -0.078f), default) },
                Hands = new[] { Held(0.14f), Bag(0.32f, 40), H(0.42f, -0.01f, -0.07f, 0.178f, 0.5f, 50, "Magazine"), H(0.56f, -0.01f, -0.08f, 0.178f, 0.2f, 70, "Magazine"), H(0.70f, -0.14f, -0.24f, 0.178f, 0.12f, 85), H(0.84f, -0.01f, -0.08f, 0.178f, 0.45f, 70, "Magazine"), H(1.09f, 0, -0.085f, 0.178f, 0.2f, 85, "Magazine"), H(1.36f, 0.075f, 0.155f, -0.005f, 0.7f, -70).Round(-0.17f, 0.2f, 0.08f), H(1.64f, 0.075f, 0.155f, -0.005f, 0.8f, -70, "Bolt"), H(1.72f, 0.02f, 0.22f, -0.10f, 0.35f, -60), Held(1.98f).Round(-0.17f, 0.16f, 0.05f) },
                Cues = new[] { C(0.20f, "gun_mag_out"), C(0.56f, "smack_whoosh"), C(1.06f, "gun_mag_in", 1.4f), C(1.42f, "gun_bolt") }
            },
            // The magazine's behind the grip: out, a new one tossed up and caught, and in. Then one, two, three along the squares.
            ["hopscotch"] = new Reload
            {
                Time = 1.7f, After = 0.5f,
                Keys = new[] { Still(0), K(0.18f, V(-0.06f, 0.11f, 0.10f), V(-20, 22, -34)), K(0.60f, V(-0.07f, 0.12f, 0.10f), V(-18, 26, -32)), K(1.06f, V(-0.07f, 0.12f, 0.10f), V(-20, 24, -34)), K(1.22f, V(-0.07f, 0.15f, 0.10f), V(-26, 22, -28)), K(1.42f, V(-0.07f, 0.06f, 0.05f), V(-6, -34, -4)), K(1.90f, V(-0.07f, 0.06f, 0.05f), V(-6, -38, -2)), Still(2.2f) },
                Tracks = new[] { Moves("Magazine", Still(0.3f), K(0.31f, V(-0.20f, -0.36f, 0.10f), default), K(0.60f, V(-0.13f, -0.10f, 0.07f), V(0, 0, -20)), K(0.78f, V(-0.14f, 0.10f, 0.07f), V(-180, 0, -20)), K(0.96f, V(-0.12f, -0.10f, 0.06f), V(-360, 0, -12)), K(1.10f, V(0, -0.14f, 0.015f), V(-360, 0, 0)), K(1.22f, default, V(-360, 0, 0))) },
                Gone = new[] { ("Magazine", 0.20f, 0.38f) }, Drops = new[] { new Drop { Part = "Magazine", When = 0.20f, Speed = V(-0.1f, -0.4f, 0), Spin = V(120, 0, 60) } },
                Toys = new[] { Shake(null, 1.50f, 1.62f, 1, default, V(0, 2.5f, 0)), Shake(null, 1.64f, 1.76f, 1, default, V(0, 2.5f, 0)), Shake(null, 1.78f, 1.90f, 1, default, V(0, 2.5f, 0)) },
                Hands = new[] { Held(0.10f), Bag(0.30f, 30), H(0.40f, -0.01f, -0.09f, -0.155f, 0.55f, 40, "Magazine"), H(0.60f, -0.01f, -0.10f, -0.155f, 0.2f, 60, "Magazine"), H(0.78f, -0.15f, -0.24f, -0.09f, 0.12f, 80), H(0.96f, -0.01f, -0.10f, -0.155f, 0.5f, 60, "Magazine"), H(1.23f, 0, -0.135f, -0.145f, 0.2f, 85, "Magazine"), H(1.46f, -0.12f, 0.13f, -0.06f, 0.2f, -10).Round(-0.17f, 0, -0.1f), H(1.53f, -0.07f, 0.115f, -0.08f, 0.15f, -10), H(1.60f, -0.11f, 0.13f, 0.00f, 0.2f, -10), H(1.67f, -0.07f, 0.115f, 0.02f, 0.15f, -10), H(1.74f, -0.11f, 0.13f, 0.09f, 0.2f, -10), H(1.81f, -0.07f, 0.115f, 0.12f, 0.15f, -10), Held(2.04f) },
                Cues = new[] { C(0.17f, "gun_mag_out"), C(0.60f, "smack_whoosh"), C(1.19f, "gun_mag_in", 1.3f), C(1.52f, "gun_bounce"), C(1.66f, "gun_bounce"), C(1.80f, "gun_bounce") }
            },
            // Unscrews the spent canister and tosses it, screws in another, and gives it a burst to make sure.
            ["jackhammer"] = new Reload
            {
                Time = 2.3f, After = 0.55f,
                Keys = new[] { Still(0), K(0.24f, V(-0.07f, 0.09f, 0.02f), V(-20, -8, -40)), K(0.66f, V(-0.07f, 0.10f, 0.02f), V(-22, -4, -44)), K(0.84f, V(-0.05f, 0.07f, 0.02f), V(-14, -4, -24)), K(1.36f, V(-0.07f, 0.10f, 0.02f), V(-22, -6, -42)), K(1.50f, V(-0.07f, 0.13f, 0.02f), V(-27, -6, -38)), K(1.95f, V(-0.07f, 0.10f, 0.02f), V(-20, -6, -36)), K(2.24f, V(-0.06f, 0.04f, 0), V(-20, -10, 4)), K(2.66f, V(-0.06f, 0.04f, -0.02f), V(-24, -10, 4)), Still(2.85f) },
                Toys = new[] { Spin("Magazine", 1.52f, 1.94f, V(0, 720, 0)), Shake("Slide", 2.28f, 2.68f, 5, V(0, 0, 0.055f), default), Shake(null, 2.28f, 2.68f, 5, V(0.004f, 0.010f, 0), V(1.5f, 1, 2)) },
                Tracks = new[] { Moves("Magazine", Still(0.26f), K(0.60f, V(0, -0.02f, 0), V(0, -540, 0)), K(0.74f, V(-0.10f, -0.16f, 0), V(0, -540, 20)), K(0.80f, Low, V(0, 0, 0)), K(1.32f, V(0, -0.15f, 0), default), Still(1.47f)) },
                Gone = new[] { ("Magazine", 0.74f, 0.88f) }, Drops = new[] { new Drop { Part = "Magazine", When = 0.74f, Speed = V(-1.9f, 0.9f, 0.3f), Spin = V(300, 0, 500) } },
                Hands = new[] { Held(0.08f), H(0.26f, -0.01f, -0.06f, 0.162f, 0.8f, 10), H(0.40f, -0.01f, -0.06f, 0.162f, 0.8f, 70), H(0.46f, -0.02f, -0.06f, 0.162f, 0.6f, 0), H(0.62f, -0.01f, -0.06f, 0.162f, 0.8f, 60), H(0.74f, -0.01f, -0.06f, 0.162f, 0.3f, 40, "Magazine"), H(0.86f, -0.01f, -0.06f, 0.162f, 0.8f, 30, "Magazine"), H(1.48f, -0.01f, -0.06f, 0.162f, 0.8f, 40, "Magazine"), H(1.64f, -0.01f, -0.06f, 0.162f, 0.8f, -15), H(1.70f, -0.02f, -0.06f, 0.162f, 0.55f, 50), H(1.90f, -0.01f, -0.06f, 0.162f, 0.8f, -15), Held(2.16f) },
                Cues = new[] { C(0.26f, "gun_ratchet"), C(0.72f, "smack_whoosh"), C(1.44f, "gun_mag_in", 1.2f), C(1.54f, "gun_ratchet"), C(2.28f, "gun_pump"), C(2.46f, "gun_pump") }
            },
            // Rolled over on its back, shells thumbed in as quick as they'll go, then racked with its nose in the air.
            ["pipe_dream"] = new Reload
            {
                Time = 0.42f, After = 0.85f,
                Keys = new[] { K(0, V(-0.07f, 0.10f, 0.05f), V(-18, -24, -104)), K(0.30f, V(-0.07f, 0.105f, 0.06f), V(-19, -25, -108)), K(0.42f, V(-0.07f, 0.10f, 0.05f), V(-18, -24, -104)), K(0.64f, V(-0.06f, 0.05f, 0.02f), V(-26, -12, -10)), K(0.74f, V(-0.06f, 0.02f, 0.02f), V(-38, -8, 4)), K(0.90f, V(-0.06f, 0.08f, 0.04f), V(-26, -6, 2)), Still(1.27f) },
                Tracks = new[] { Moves("Pump", Still(0.70f), K(0.80f, V(0, 0, -0.13f), default), K(0.86f, V(0, 0, -0.13f), default), Still(0.96f)) },
                Toys = new[] { Spin("Wheel", 0.62f, 1.2f, V(720, 0, 0)) },
                Props = new[] { new Prop { Model = "prop_shell", From = 0, To = 0.30f, At = V(-0.075f, 0.03f, 0) } },
                Hands = new[] { H(0, -0.02f, -0.26f, 0.12f, 0.6f, 20), H(0.18f, 0.075f, -0.085f, 0.16f, 0.5f, 60), H(0.30f, 0.075f, -0.055f, 0.19f, 0.4f, 65), H(0.42f, -0.02f, -0.26f, 0.12f, 0.6f, 20), Held(0.62f) },
                Cues = new[] { C(0.28f, "gun_shell", 0.45f), C(0.70f, "gun_pump", 0.8f) }
            },
            // Breaks it open and both hulls jump out smoking. Two more in, flicked shut by the wrist, and right round on the finger.
            ["terrible_twins"] = new Reload
            {
                Time = 1.7f, After = 0.65f,
                Keys = new[] { Still(0), K(0.14f, V(-0.05f, 0.05f, 0), V(-18, -6, -4)), K(0.28f, V(-0.07f, 0.06f, 0.02f), V(2, -10, -10)), K(0.80f, V(-0.07f, 0.03f, 0.04f), V(-2, -12, -10)), K(1.06f, V(-0.07f, 0.02f, 0.05f), V(2, -12, -8)), K(1.22f, V(-0.06f, 0.00f, 0.03f), V(16, -8, -6)), K(1.36f, V(-0.06f, 0.07f, 0), V(-26, -6, 6)), K(1.60f, V(-0.05f, 0.05f, 0), V(-12, -4, 2)), K(2.10f, V(-0.03f, 0.05f, 0), V(-12, -2, 0)), Still(2.35f) },
                Toys = new[] { There("Barrels", 0.12f, 1.36f, default, V(52, 0, 0)) },
                Drops = new[] { new Drop { Model = "prop_shell", When = 0.27f, From = "Barrels", At = V(-0.052f, 0.128f, 0.10f), Speed = V(-0.45f, 2.0f, -0.5f), Spin = V(-800, 100, 60) }, new Drop { Model = "prop_shell_blue", When = 0.27f, From = "Barrels", At = V(0.052f, 0.128f, 0.10f), Speed = V(0.15f, 2.2f, -0.5f), Spin = V(-900, -60, 0) } },
                Pours = new[] { new Pour { From = 0.27f, To = 0.60f, Rate = 34, Size = 0.034f, Lasts = 0.5f, Falls = -0.6f, Spread = 0.10f, At = V(0, 0.16f, 0.06f), Speed = V(0, 0.35f, -0.05f), Colour = "#d9dcea" } },
                Props = new[] { new Prop { Model = "prop_shell", From = 0.45f, To = 1.07f, At = V(-0.022f, -0.075f, 0.055f), Turn = V(40, 0, 0) }, new Prop { Model = "prop_shell_blue", From = 0.45f, To = 1.07f, At = V(0.082f, -0.075f, 0.055f), Turn = V(40, 0, 0) } },
                Hands = new[] { Held(0.08f), Bag(0.40f, -20).Round(-0.24f, -0.04f, 0.16f), H(0.82f, -0.03f, 0.34f, -0.09f, 0.45f, -50).Round(-0.24f, 0.16f, -0.02f), H(1.07f, -0.03f, 0.245f, 0.01f, 0.35f, -65), H(1.18f, -0.06f, 0.32f, -0.06f, 0.15f, -50), Bag(1.36f, -20), new Hand(1.9f, On.View, V(-0.20f, -0.50f, 0.36f), 0.45f, 40), Held(2.16f) },
                Cues = new[] { C(0.12f, "gun_mag_out"), C(0.27f, "gun_cases"), C(1.04f, "gun_shell", -0.5f), C(1.33f, "gun_snap", 1.0f), C(1.66f, "gun_twirl") }, TossFrom = 1.66f, TossTo = 2.06f
            },
            // No hurry. The bolt up and back, the long case out, a fresh magazine, and the bolt home.
            ["long_goodbye"] = new Reload
            {
                Time = 2.4f, After = 0.5f,
                Keys = new[] { Still(0), K(0.24f, V(-0.06f, 0.03f, 0.06f), V(-6, 12, -26)), K(0.56f, V(-0.06f, 0.03f, 0.04f), V(-10, 12, -30)), K(0.84f, V(-0.08f, 0.09f, 0.04f), V(-18, 2, -34)), K(1.38f, V(-0.08f, 0.09f, 0.04f), V(-18, 4, -36)), K(1.50f, V(-0.08f, 0.12f, 0.04f), V(-23, 4, -32)), K(1.78f, V(-0.06f, 0.03f, 0.06f), V(-6, 12, -26)), K(2.14f, V(-0.06f, 0.03f, 0.08f), V(-4, 10, -24)), K(2.40f, V(-0.05f, 0.05f, 0.02f), V(-16, -4, -8)), Still(2.9f) },
                Toys = new[] { There("Bolt", 0.24f, 2.14f, default, V(0, 0, -50)), There("Bolt", 0.38f, 2.02f, V(0, 0, -0.078f), default) },
                Tracks = new[] { Moves("Magazine", Still(0.9f), K(0.92f, Low, V(0, 0, -30)), K(1.34f, V(0, -0.12f, 0.02f), V(14, 0, 0)), Still(1.48f)) },
                Gone = new[] { ("Magazine", 0.80f, 1.0f) }, Drops = new[] { new Drop { Model = "prop_round", Size = 1.5f, When = 0.48f, At = V(0.04f, 0.15f, 0.02f), Speed = V(0.9f, 1.3f, -0.3f), Spin = V(200, 700, 100) }, new Drop { Part = "Magazine", When = 0.80f, Speed = V(-0.2f, -0.4f, 0), Spin = V(90, 0, 120) } },
                Hands = new[] { Held(0.04f), H(0.24f, -0.105f, 0.10f, -0.036f, 0.7f, -10).Round(-0.18f, 0.08f, 0.12f), H(0.56f, -0.105f, 0.10f, -0.036f, 0.8f, -10, "Bolt"), H(0.78f, -0.07f, -0.02f, 0.135f, 0.4f, 40).Round(-0.18f, 0.04f, 0.06f), Bag(0.94f, 30), H(1.02f, 0, -0.02f, 0.135f, 0.62f, 50, "Magazine"), H(1.49f, 0, -0.03f, 0.135f, 0.25f, 82, "Magazine"), H(1.80f, -0.105f, 0.10f, -0.036f, 0.75f, -10, "Bolt").Round(-0.17f, 0, 0.03f), H(2.14f, -0.105f, 0.10f, -0.036f, 0.75f, -10, "Bolt"), Held(2.44f).Round(-0.18f, 0.06f, 0.12f) },
                Cues = new[] { C(0.26f, "gun_bolt"), C(0.48f, "gun_cases"), C(0.77f, "gun_mag_out"), C(1.45f, "gun_mag_in", 1.2f), C(1.92f, "gun_bolt"), C(2.10f, "gun_snap") }
            },
            // Knocks the old one out, in with a new one, racks it, and peck, peck.
            ["woodpecker"] = new Reload
            {
                Time = 1.8f, After = 0.6f,
                Keys = new[] { Still(0), K(0.20f, V(-0.07f, 0.09f, 0.02f), V(-20, 2, -36)), K(0.90f, V(-0.07f, 0.10f, 0.02f), V(-20, 4, -34)), K(1.03f, V(-0.07f, 0.13f, 0.02f), V(-26, 4, -28)), K(1.26f, V(-0.06f, 0.05f, 0.03f), V(-6, -16, 36)), K(1.58f, V(-0.06f, 0.05f, 0.03f), V(-8, -18, 38)), K(1.84f, V(-0.05f, 0.05f, 0), V(-20, -8, 4)), K(2.18f, V(-0.05f, 0.05f, 0), V(-20, -8, 4)), Still(2.4f) },
                Tracks = new[] { Moves("Magazine", Still(0.4f), K(0.41f, Low, default), K(0.84f, V(0, -0.14f, 0.05f), V(-30, 0, 0)), Still(1.0f)) },
                Gone = new[] { ("Magazine", 0.27f, 0.48f) }, Drops = new[] { new Drop { Part = "Magazine", When = 0.27f, Speed = V(-0.3f, 0.2f, 0.9f), Spin = V(-500, 0, 60) } },
                Toys = new[] { There("Bolt", 1.30f, 1.54f, V(0, 0, -0.078f), default), There(null, 1.86f, 1.98f, V(-0.01f, -0.01f, 0.05f), V(15, 0, 0)), There(null, 2.02f, 2.14f, V(-0.01f, -0.01f, 0.05f), V(15, 0, 0)) },
                Hands = new[] { Held(0.08f), H(0.20f, -0.05f, -0.10f, 0.20f, 0.15f, 30), H(0.28f, 0.0f, -0.04f, 0.22f, 0.1f, 30), Bag(0.42f, 30), H(0.50f, 0, -0.02f, 0.147f, 0.62f, 40, "Magazine"), H(1.02f, 0, -0.05f, 0.147f, 0.25f, 80, "Magazine"), H(1.26f, 0.08f, 0.165f, -0.045f, 0.7f, -70).Round(-0.15f, 0.22f, 0.05f), H(1.52f, 0.08f, 0.165f, -0.045f, 0.8f, -70, "Bolt"), H(1.60f, 0.03f, 0.22f, -0.13f, 0.35f, -60), Held(1.82f).Round(-0.16f, 0.16f, 0.05f) },
                Cues = new[] { C(0.26f, "gun_slap"), C(0.97f, "gun_mag_in", 1.2f), C(1.30f, "gun_bolt"), C(1.90f, "gun_thunk"), C(2.06f, "gun_thunk") }
            },
            // Rockets posted in at the front, one after another, and the flag put up.
            ["special_delivery"] = new Reload
            {
                Time = 0.85f, After = 0.6f,
                Keys = new[] { K(0, V(0.01f, 0.05f, -0.24f), V(-34, -50, -4)), K(0.40f, V(0.01f, 0.06f, -0.24f), V(-32, -52, -6)), K(0.62f, V(0.03f, 0.03f, -0.26f), V(-31, -50, -2)), K(0.85f, V(0.01f, 0.05f, -0.24f), V(-34, -50, -4)), K(1.10f, V(-0.05f, 0.03f, -0.06f), V(-10, 20, 10)), K(1.28f, V(-0.05f, 0.03f, -0.06f), V(-8, 20, 8)), Still(1.45f) },
                Toys = new[] { There("Load", 0.10f, 0.86f, V(0, 0, -0.17f), default), There("Flag", 0.90f, 1.30f, default, V(-80, 0, 0)) },
                Gone = new[] { ("Load", 0.22f, 0.80f) },
                Props = new[] { new Prop { Model = "shot_rocket", Size = 0.74f, From = 0.02f, To = 0.78f, At = V(0.02f, 0, -0.10f) } },
                Hands = new[] { H(0, -0.10f, -0.34f, 0.42f, 0.5f, -10), H(0.40f, -0.02f, 0.175f, 0.74f, 0.42f, 0), H(0.50f, -0.02f, 0.175f, 0.72f, 0.42f, 0), H(0.68f, -0.02f, 0.175f, 0.50f, 0.3f, 0), H(0.85f, -0.10f, -0.34f, 0.42f, 0.5f, -10), Held(1.22f) },
                Cues = new[] { C(0.48f, "gun_rocket_in"), C(0.69f, "gun_slap", -0.7f), C(0.92f, "gun_bolt") }
            },
            // Tips the spent drum out, claps in a full one, spins it, and pulls the plunger. Don't tilt it.
            ["pinball"] = new Reload
            {
                Time = 2.4f, After = 0.55f,
                Keys = new[] { Still(0), K(0.18f, V(-0.04f, 0.07f, 0.06f), V(-10, 14, 20)), K(0.36f, V(-0.02f, 0.06f, 0.06f), V(-16, 12, -36)), K(0.70f, V(-0.03f, 0.05f, 0.08f), V(-8, 14, -12)), K(1.20f, V(-0.03f, 0.05f, 0.08f), V(-6, 16, -14)), K(1.36f, V(0.00f, 0.05f, 0.08f), V(-8, 10, -2)), K(1.80f, V(-0.05f, 0.05f, 0.06f), V(-10, 8, -6)), K(2.30f, V(-0.06f, 0.05f, 0.12f), V(-4, 10, 2)), K(2.44f, V(-0.05f, 0.05f, 0.10f), V(-8, 0, 0)), K(2.80f, V(-0.04f, 0.04f, 0), V(-8, 0, 0)), Still(2.95f) },
                Tracks = new[] { Moves("Cylinder", Still(0.14f), K(0.28f, V(-0.19f, 0, 0), default), K(0.40f, V(-0.22f, -0.05f, 0), V(0, 0, 60)), K(0.46f, V(-0.40f, -0.45f, -0.05f), default), K(1.14f, V(-0.21f, 0.01f, 0), V(0, 0, 40)), Still(1.32f)) },
                Gone = new[] { ("Cylinder", 0.40f, 0.58f) }, Drops = new[] { new Drop { Part = "Cylinder", When = 0.40f, Speed = V(-0.9f, 0.1f, 0), Spin = V(60, 0, 400) } },
                Toys = new[] { Spin("Cylinder", 1.52f, 2.15f, V(0, 0, 1080)), There("Plunger", 1.98f, 2.40f, V(0, 0, -0.055f), default), Shake(null, 2.44f, 2.78f, 3, V(0.012f, 0, 0), V(0, 0, 7)) },
                Hands = new[] { Held(0.12f), Bag(0.48f, 10), H(0.60f, -0.09f, 0.10f, 0.095f, 0.2f, 20, "Cylinder"), H(1.32f, -0.10f, 0.10f, 0.095f, 0.12f, 10, "Cylinder"), H(1.48f, -0.12f, 0.22f, 0.095f, 0.1f, -25), H(1.60f, -0.13f, 0.01f, 0.095f, 0.15f, 10), H(1.94f, -0.005f, 0.155f, -0.215f, 0.65f, -50), H(2.34f, -0.005f, 0.155f, -0.215f, 0.75f, -50, "Plunger"), H(2.40f, -0.07f, 0.18f, -0.25f, 0.2f, -40), Held(2.66f).Round(-0.19f, 0.05f, -0.05f) },
                Cues = new[] { C(0.14f, "gun_mag_out"), C(1.29f, "gun_snap", 0.9f), C(1.52f, "gun_ratchet"), C(2.00f, "gun_ratchet"), C(2.38f, "gun_pump", -0.7f), C(2.48f, "gun_bounce"), C(2.60f, "gun_bounce"), C(2.70f, "gun_bounce") }
            },
            // A sack of beans into the hopper, the empty sack over the shoulder, and a good grind until the barrels turn.
            ["coffee_grinder"] = new Reload
            {
                Time = 3.4f, After = 0.55f,
                Keys = new[] { Still(0), K(0.35f, V(-0.07f, -0.02f, 0.08f), V(10, -16, -4)), K(0.90f, V(-0.07f, -0.05f, 0.08f), V(13, -18, -4)), K(1.75f, V(-0.07f, -0.06f, 0.08f), V(12, -18, -2)), K(2.05f, V(-0.07f, 0.0f, 0.08f), V(6, -22, 4)), K(2.95f, V(-0.07f, 0.0f, 0.08f), V(8, -24, 6)), K(3.35f, V(-0.04f, 0.03f, 0), V(-10, -8, 0)), K(3.70f, V(-0.04f, 0.03f, -0.02f), V(-12, -6, 0)), Still(3.95f) },
                Props = new[] { new Prop { Model = "prop_beans", From = 0.30f, To = 1.78f, At = V(0.10f, 0, 0), Keys = new[] { Still(0.55f), K(0.85f, default, V(0, 0, -118)), K(1.05f, default, V(0, 0, -128)), K(1.15f, default, V(0, 0, -112)), K(1.30f, default, V(0, 0, -138)), K(1.42f, default, V(0, 0, -116)), K(1.58f, default, V(0, 0, -142)), K(1.76f, default, V(0, 0, -60)) } } },
                Drops = new[] { new Drop { Model = "prop_beans", When = 1.78f, At = V(-0.16f, 0.44f, -0.045f), Speed = V(-1.6f, 1.5f, -0.3f), Spin = V(-200, 100, 500) } },
                Pours = new[] { new Pour { From = 0.84f, To = 1.64f, Rate = 130, Size = 0.032f, Lasts = 0.17f, Spread = 0.20f, At = V(-0.015f, 0.415f, -0.045f), Speed = V(0.15f, -0.25f, 0), Colour = "#4a2a1b" } },
                Toys = new[] { Spin("Crank", 2.12f, 3.08f, V(0, 1080, 0)), Spin("Barrels", 2.4f, 3.9f, V(0, 0, 1080)), Shake(null, 2.2f, 3.1f, 6, V(0, 0.005f, 0), V(1, 0, 1.5f)) },
                Hands = new[] { Held(0.06f), Bag(0.30f), H(0.58f, -0.265f, 0.40f, -0.045f, 0.35f, 0), H(0.85f, -0.20f, 0.47f, -0.045f, 0.35f, -15), H(1.62f, -0.20f, 0.48f, -0.045f, 0.35f, -20), H(1.78f, -0.245f, 0.44f, -0.045f, 0.2f, 0), H(1.86f, -0.24f, 0.46f, -0.06f, 0.15f, -20), H(2.10f, 0.08f, 0.365f, -0.045f, 0.85f, -60, "Crank"), H(3.06f, 0.08f, 0.365f, -0.045f, 0.85f, -60, "Crank"), Held(3.34f).Round(-0.18f, 0.2f, 0.08f) },
                Cues = new[] { C(0.84f, "gun_hopper"), C(1.76f, "smack_whoosh"), C(2.14f, "gun_ratchet"), C(2.50f, "gun_ratchet"), C(2.86f, "gun_ratchet"), C(3.40f, "gun_spin_up") }
            },
            // Flips the lid up in the air, tops it up from the jug, and the lid comes down by itself. Steam.
            ["kettle"] = new Reload
            {
                Time = 1.6f, After = 0.55f,
                Keys = new[] { Still(0), K(0.12f, V(-0.05f, -0.05f, 0.03f), V(8, -6, 0)), K(0.24f, V(-0.05f, 0.02f, 0.03f), V(-6, -10, -2)), K(0.55f, V(-0.06f, -0.05f, 0.05f), V(8, -14, -8)), K(1.10f, V(-0.06f, -0.06f, 0.05f), V(10, -14, -6)), K(1.28f, V(-0.06f, -0.03f, 0.04f), V(4, -10, 0)), K(1.36f, V(-0.06f, -0.06f, 0.04f), V(6, -8, 0)), K(1.60f, V(-0.05f, 0.02f, 0), V(-10, -6, 2)), K(1.95f, V(-0.05f, 0.02f, 0), V(-10, -6, 2)), Still(2.15f) },
                Tracks = new[] { Moves("Lid", Still(0.18f), K(0.46f, V(0.05f, 0.24f, 0.03f), V(-360, 0, 30)), K(0.96f, V(0.06f, 0.25f, 0.03f), V(-900, 0, 30)), K(1.24f, V(0, 0.16f, 0), V(-1080, 0, 0)), K(1.34f, default, V(-1080, 0, 0))) },
                Props = new[] { new Prop { Model = "prop_jug", From = 0.22f, To = 1.42f, At = V(0.115f, 0.01f, 0), Keys = new[] { Still(0.44f), K(0.60f, default, V(0, 0, -62)), K(0.98f, default, V(0, 0, -84)), K(1.14f, default, V(0, 0, 0)) } } },
                Pours = new[] { new Pour { From = 0.58f, To = 1.02f, Rate = 110, Size = 0.024f, Lasts = 0.17f, Spread = 0.08f, At = V(-0.035f, 0.385f, 0.05f), Speed = V(0.18f, -0.35f, 0), Colour = "#35c8f0" }, new Pour { From = 1.60f, To = 2.02f, Rate = 42, Size = 0.040f, Lasts = 0.45f, Falls = -1.2f, Spread = 0.16f, At = V(0, 0.28f, 0.05f), Speed = V(0, 0.35f, 0), Colour = "#eef4fa" } },
                Toys = new[] { Shake("Lid", 1.58f, 2.05f, 6, V(0, 0.010f, 0), V(5, 0, 7)) },
                Hands = new[] { Held(0.08f), Bag(0.24f), H(0.48f, -0.24f, 0.37f, 0.05f, 0.85f, 0), H(0.60f, -0.20f, 0.41f, 0.05f, 0.85f, -15), H(1.0f, -0.19f, 0.43f, 0.05f, 0.85f, -25), H(1.14f, -0.24f, 0.38f, 0.05f, 0.85f, 0), Bag(1.40f), Held(1.66f) },
                Cues = new[] { C(0.18f, "gun_bolt", 0.8f), C(0.56f, "gun_pour"), C(1.32f, "gun_snap", -0.5f), C(1.60f, "gun_steam") }
            },
            // A fresh crate, a fresh record on the deck, and a scratch.
            ["disc_jockey"] = new Reload
            {
                Time = 1.6f, After = 0.7f,
                Keys = new[] { Still(0), K(0.16f, V(-0.06f, 0.10f, 0.04f), V(-26, -6, -34)), K(0.64f, V(-0.06f, 0.10f, 0.04f), V(-24, -4, -32)), K(0.78f, V(-0.06f, 0.13f, 0.04f), V(-28, -4, -26)), K(1.05f, V(-0.07f, -0.05f, 0.12f), V(-30, -14, -12)), K(1.42f, V(-0.07f, -0.06f, 0.12f), V(-28, -14, -10)), K(2.10f, V(-0.07f, -0.05f, 0.12f), V(-30, -12, -8)), Still(2.3f) },
                Tracks = new[] { Moves("Magazine", Still(0.3f), K(0.31f, Low, default), K(0.62f, V(0, -0.14f, 0), default), Still(0.75f)) },
                Gone = new[] { ("Magazine", 0.14f, 0.36f) }, Drops = new[] { new Drop { Part = "Magazine", When = 0.14f, Speed = V(-0.3f, -0.2f, 0.1f), Spin = V(200, 0, 160) } },
                Props = new[] { new Prop { Model = "shot_disc", Size = 0.8125f, From = 0.92f, To = 1.60f, At = V(0.085f, 0, 0), Keys = new[] { K(0.95f, default, V(0, 0, -50)), K(1.28f, default, V(0, 0, -14)), K(1.42f, default, default) } } },
                Toys = new[] { Shake("Record", 1.64f, 2.12f, 3, default, V(0, 75, 0)), Shake(null, 1.64f, 2.12f, 3, default, V(0, 0, 2.5f)) },
                Hands = new[] { Held(0.06f), Bag(0.26f, 40), H(0.38f, 0, -0.03f, 0.12f, 0.35f, 60, "Magazine"), H(0.76f, 0, -0.05f, 0.12f, 0.15f, 84, "Magazine"), Bag(0.94f, -40), H(1.24f, -0.10f, 0.27f, 0.155f, 0.3f, -60).Round(-0.3f, 0.1f, 0.155f), H(1.42f, -0.085f, 0.166f, 0.155f, 0.25f, -70), H(1.60f, -0.085f, 0.168f, 0.155f, 0.1f, -84), H(1.70f, -0.07f, 0.195f, 0.20f, 0.1f, -86), H(1.79f, -0.08f, 0.195f, 0.10f, 0.1f, -86), H(1.88f, -0.07f, 0.195f, 0.20f, 0.1f, -86), H(1.97f, -0.08f, 0.195f, 0.10f, 0.1f, -86), Held(2.22f).Round(-0.23f, 0.06f, 0.15f) },
                Cues = new[] { C(0.12f, "gun_mag_out"), C(0.72f, "gun_mag_in", 1.2f), C(1.42f, "gun_shell"), C(1.64f, "gun_scratch"), C(1.84f, "gun_scratch") }
            },
            // Two good squirts of washing-up liquid, a shake, and the first bubbles off the wand.
            ["bubble_trouble"] = new Reload
            {
                Time = 1.5f, After = 0.65f,
                Keys = new[] { Still(0), K(0.26f, V(-0.05f, -0.07f, 0.02f), V(6, -10, -8)), K(0.56f, V(-0.05f, -0.09f, 0.02f), V(8, -10, -8)), K(0.68f, V(-0.05f, -0.07f, 0.02f), V(6, -10, -6)), K(0.80f, V(-0.05f, -0.09f, 0.02f), V(9, -10, -8)), K(0.98f, V(-0.05f, 0.0f, 0), V(-6, -6, 0)), K(1.44f, V(-0.05f, 0.0f, 0), V(-6, -6, 0)), K(1.60f, V(-0.08f, 0.05f, 0), V(-14, -24, 4)), K(1.98f, V(-0.08f, 0.05f, 0), V(-14, -28, 4)), Still(2.15f) },
                Props = new[] { new Prop { Model = "prop_soap", From = 0.14f, To = 0.93f, At = V(0.01f, 0, 0), Keys = new[] { Still(0.20f), K(0.42f, default, V(0, 0, -165)), K(0.86f, default, V(0, 0, -170)), K(0.93f, default, V(0, 0, -100)) } } },
                Drops = new[] { new Drop { Model = "prop_soap", When = 0.93f, At = V(-0.10f, 0.50f, 0.02f), Speed = V(-1.5f, 1.2f, -0.3f), Spin = V(-200, 0, 600) } },
                Pours = new[] { new Pour { From = 0.50f, To = 0.64f, Rate = 120, Size = 0.022f, Lasts = 0.10f, Spread = 0.06f, At = V(0, 0.385f, 0.02f), Speed = V(0, -0.5f, 0), Colour = "#ffd84a" }, new Pour { From = 0.74f, To = 0.88f, Rate = 120, Size = 0.022f, Lasts = 0.10f, Spread = 0.06f, At = V(0, 0.385f, 0.02f), Speed = V(0, -0.5f, 0), Colour = "#ffd84a" }, new Pour { From = 1.56f, To = 1.96f, Rate = 26, Size = 0.045f, Lasts = 0.7f, Falls = -0.5f, Spread = 0.30f, At = V(0, 0.15f, 0.37f), Speed = V(-0.1f, 0.25f, 0.5f), Colour = "#8fe3ff" } },
                Toys = new[] { Shake(null, 1.0f, 1.46f, 4, V(0, 0.030f, 0), V(5, 0, 12)), Spin("Fan", 1.50f, 2.1f, V(0, 0, 1440)) },
                Hands = new[] { Held(0.02f), Bag(0.16f), H(0.42f, -0.01f, 0.50f, 0.02f, 0.4f, -20), H(0.50f, -0.01f, 0.50f, 0.02f, 0.4f, -25), H(0.57f, -0.01f, 0.475f, 0.02f, 0.62f, -25), H(0.68f, -0.01f, 0.50f, 0.02f, 0.4f, -25), H(0.80f, -0.01f, 0.475f, 0.02f, 0.62f, -25), H(0.93f, -0.14f, 0.48f, 0.02f, 0.2f, -10), Held(1.12f).Round(-0.22f, 0.25f, 0.1f) },
                Cues = new[] { C(0.50f, "gun_bubble_pop"), C(0.74f, "gun_bubble_pop"), C(0.91f, "smack_whoosh"), C(1.02f, "gun_pour"), C(1.58f, "gun_bubble_pop"), C(1.76f, "gun_bubble_pop"), C(1.90f, "gun_bubble_pop") }
            },
            // A harpoon down the barrel, rammed home, and the slack wound in.
            ["captains_hook"] = new Reload
            {
                Time = 1, After = 0.55f,
                Keys = new[] { Still(0), K(0.20f, V(0.02f, 0.03f, -0.06f), V(-32, -50, -6)), K(0.58f, V(0.02f, 0.03f, -0.06f), V(-30, -54, -8)), K(0.84f, V(0.06f, 0.00f, -0.09f), V(-28, -50, -2)), K(1.10f, V(-0.05f, 0.05f, 0), V(-10, -16, 32)), K(1.40f, V(-0.05f, 0.05f, 0), V(-10, -18, 34)), Still(1.55f) },
                Props = new[] { new Prop { Model = "shot_harpoon", From = 0.20f, To = 1.0f, At = V(0.01f, 0, -0.17f), Keys = new[] { K(0.20f, default, V(-70, 0, 0)), Still(0.54f) } } },
                Toys = new[] { Spin("Wheel", 0.98f, 1.5f, V(-720, 0, 0)) },
                Hands = new[] { Held(0.04f), Bag(0.22f, -20), H(0.54f, -0.01f, 0.165f, 0.90f, 0.7f, -10), H(0.62f, -0.01f, 0.165f, 0.88f, 0.7f, -10), H(0.84f, -0.01f, 0.165f, 0.53f, 0.6f, -10), H(1.0f, -0.01f, 0.165f, 0.53f, 0.5f, -10), Held(1.26f).Round(-0.17f, 0.05f, 0.4f) },
                Cues = new[] { C(0.60f, "gun_rocket_in"), C(0.84f, "gun_slap", -0.8f), C(1.0f, "gun_ratchet") }
            },
        };

        /// <summary>The one for this gun, or null if it's never reloaded.</summary>
        public static Reload Of(string gun) => gun != null && ById.TryGetValue(gun, out var own) ? own : null;
    }
}
