using System.Collections.Generic;
using UnityEngine;

namespace FootRace
{
    public enum AudioBus
    {
        Stinger,  // Race milestones, countdown, finish, upgrade choice
        Impact,   // Damage, hits, weapons, falls, KO hazards
        Action,   // Pickups, abilities, world events (distance-attenuated)
        Foley,    // Movement sounds (heavily restrained, velocity-scaled)
        UI,       // Menus, hover/select ticks, empty click
        Ambience  // Subtle dynamic wind bed
    }

    /// <summary>
    /// Declarative AAA mix table for every sound clip in Assets/sounds/.
    /// The sounds are real recordings, cut by art/scripts/recordings.py, which prints how loud each is. Gains allow for that: guns, blasts and being hit
    /// lead, steps are under them, and whatever goes off all the time (traps, menus) is quiet. Nothing chimes or beeps: the owner can't stand it.
    /// </summary>
    public static class AudioMix
    {
        public readonly struct Entry
        {
            public readonly AudioBus Bus;
            public readonly float GainDb;       // Trim relative to bus (dB)
            public readonly float Cooldown;     // Minimum seconds before this clip may retrigger
            public readonly float PitchJitter;  // +/- fractional pitch offset (0 for tonal stings)
            public readonly float VolJitterDb;  // +/- random gain offset (dB)
            public readonly int Priority;       // Higher steals lower voices when pool is full
            public readonly bool Ducks;         // Gently dips Foley & Ambience while playing
            public readonly float DuckDb;       // How deeply to dip (negative dB)
            public readonly bool MuffleInMenu;  // Softens when game is paused / in menu

            public Entry(
                AudioBus bus,
                float gainDb,
                float cooldown = 0.05f,
                float pitchJitter = 0f,
                float volJitterDb = 0f,
                int priority = 50,
                bool ducks = false,
                float duckDb = -7f,
                bool muffleInMenu = false)
            {
                Bus = bus;
                GainDb = gainDb;
                Cooldown = cooldown;
                PitchJitter = pitchJitter;
                VolJitterDb = volJitterDb;
                Priority = priority;
                Ducks = ducks;
                DuckDb = duckDb;
                MuffleInMenu = muffleInMenu;
            }
        }

        // Base bus trims (dB). Leaves headroom so busy overlaps stay below -1 dBTP.
        public static float BusTrimDb(AudioBus bus)
        {
            switch (bus)
            {
                case AudioBus.Stinger: return 0f;
                case AudioBus.Impact: return -1f;
                case AudioBus.Action: return -2f;
                case AudioBus.Foley: return -3f;
                case AudioBus.UI: return -2f;
                case AudioBus.Ambience: return 0f;
                default: return 0f;
            }
        }

        public static float DbToLinear(float db) => db <= -80f ? 0f : Mathf.Pow(10f, db / 20f);

        public static readonly Entry Fallback = new Entry(AudioBus.Action, -12f, 0.08f, 0.04f, 1.0f, 40);

        private static readonly Dictionary<string, Entry> Table = new Dictionary<string, Entry>
        {
            // ---------- Tier 1: Stingers / Milestones (zero pitch jitter, duck bed) ----------
            ["finish"]       = new Entry(AudioBus.Stinger, -9.5f,  0.50f, 0f, 0f, 100, ducks: true, duckDb: -12f),
            ["go"]           = new Entry(AudioBus.Stinger, -9f,  0.40f, 0f, 0f, 98,  ducks: true, duckDb: -9f),
            ["countdown"]    = new Entry(AudioBus.Stinger, -13f,  0.25f, 0f, 0f, 95,  ducks: true, duckDb: -6f),
            ["checkpoint"]   = new Entry(AudioBus.Stinger, -15.5f,  0.40f, 0f, 0f, 92,  ducks: true, duckDb: -8f),
            ["upgrade_pick"] = new Entry(AudioBus.Stinger, -14.5f,  0.25f, 0f, 0f, 92,  ducks: true, duckDb: -7f),
            ["air_horn"]     = new Entry(AudioBus.Impact, -7.5f,  0.45f, 0.02f, 0.8f, 82, ducks: true, duckDb: -8f),

            // ---------- Tier 2: Combat / Damage / Critical Hazards ----------
            ["hurt"]             = new Entry(AudioBus.Impact, -8.5f,  0.18f, 0.05f, 1.0f, 88, ducks: true, duckDb: -8f),
            ["fall"]             = new Entry(AudioBus.Impact, -11.5f,  0.40f, 0.02f, 0.5f, 86, ducks: true, duckDb: -10f),
            ["sniper_shot"]      = new Entry(AudioBus.Impact, -6f,  0.12f, 0.03f, 0.8f, 84, ducks: true, duckDb: -6f),
            ["pistol_shot"]      = new Entry(AudioBus.Impact, -7f, 0.08f, 0.05f, 1.0f, 78),
            ["bow_shoot"]        = new Entry(AudioBus.Impact, -7.5f,  0.10f, 0.05f, 1.0f, 75),
            ["bow_draw"]         = new Entry(AudioBus.Action, -14.5f, 0.10f, 0.05f, 0.8f, 60),
            ["spear_wind"]       = new Entry(AudioBus.Action, -18f, 0.10f, 0.05f, 0.8f, 60),
            ["spear_throw"]      = new Entry(AudioBus.Impact, -14f,  0.12f, 0.05f, 1.0f, 75),
            ["arrow_hit"]        = new Entry(AudioBus.Impact, -6.5f,  0.07f, 0.06f, 1.2f, 78),
            ["spear_hit"]        = new Entry(AudioBus.Impact, -8f,  0.08f, 0.05f, 1.0f, 78),
            ["shove_hit"]        = new Entry(AudioBus.Impact, -8.5f,  0.09f, 0.06f, 1.2f, 80),
            ["dog_bite"]         = new Entry(AudioBus.Impact, -8f,  0.22f, 0.05f, 0.8f, 85),
            ["banana_slip"]      = new Entry(AudioBus.Impact, -15.5f, 0.25f, 0.04f, 0.8f, 76),
            ["freeze"]           = new Entry(AudioBus.Impact, -8f, 0.15f, 0.03f, 0.8f, 76),
            ["shield_break"]     = new Entry(AudioBus.Impact, -11f,  0.20f, 0.04f, 0.8f, 82),
            ["balloon_pop"]      = new Entry(AudioBus.Impact, -15.5f,  0.12f, 0.07f, 1.2f, 72),
            ["lightning_strike"] = new Entry(AudioBus.Impact, -8f,  0.30f, 0.04f, 1.0f, 85, ducks: true, duckDb: -10f),
            ["meteor_hit"]       = new Entry(AudioBus.Impact, -6.5f,  0.25f, 0.05f, 1.0f, 84, ducks: true, duckDb: -9f),

            ["power_boom"]       = new Entry(AudioBus.Impact, -6f,  0.15f, 0.05f, 1.0f, 88, ducks: true, duckDb: -9f),
            ["trick_spring"]     = new Entry(AudioBus.Impact, -14f,  0.15f, 0.04f, 0.8f, 82),
            ["chicken_bat"]      = new Entry(AudioBus.Impact, -11f,  0.15f, 0.03f, 0.5f, 86),
            ["chicken_dive"]     = new Entry(AudioBus.Impact, -12f,  0.30f, 0.03f, 0.5f, 84),
            ["wave_start"]       = new Entry(AudioBus.Impact, -8.5f,  0.50f, 0.03f, 0.5f, 80),
            ["mirror_back"]      = new Entry(AudioBus.Impact, -9f,  0.20f, 0f,    0f,   82),

            // ---------- Tier 3: Pickups / Abilities / World Events ----------
            ["pickup"]           = new Entry(AudioBus.Action, -12f, 0.12f, 0.03f, 0.5f, 68),
            ["storm_mark"]       = new Entry(AudioBus.Action, -14f, 0.20f, 0.04f, 0.5f, 72),
            ["chicken_launch"]   = new Entry(AudioBus.Action, -14.5f,  0.30f, 0.03f, 0.5f, 74),
            ["potato_stick"]     = new Entry(AudioBus.Action, -15f,  0.15f, 0.03f, 0.5f, 72),
            ["potato_tick"]      = new Entry(AudioBus.Action, -19.5f, 0.04f, 0f,    0f,   62),
            ["potato_fizzle"]    = new Entry(AudioBus.Action, -16.5f, 0.20f, 0.03f, 0.5f, 64),
            ["rocket_launch"]    = new Entry(AudioBus.Action, -7.5f,  0.40f, 0.02f, 0.5f, 78, ducks: true, duckDb: -5f),
            ["mirror_up"]        = new Entry(AudioBus.Action, -20.5f, 0.20f, 0f,    0f,   66),
            ["heal"]             = new Entry(AudioBus.Action, -14f, 0.20f, 0f,    0f,   70),
            ["drink"]            = new Entry(AudioBus.Action, -13.5f, 0.20f, 0.02f, 0.5f, 66),
            ["shield_up"]        = new Entry(AudioBus.Action, -16f, 0.20f, 0.02f, 0.5f, 66),
            ["balloon_up"]       = new Entry(AudioBus.Action, -15.5f, 0.18f, 0.04f, 0.8f, 64),
            ["swap"]             = new Entry(AudioBus.Action, -17f, 0.20f, 0.02f, 0.5f, 70),
            ["rope_pull"]        = new Entry(AudioBus.Action, -18.5f, 0.18f, 0.04f, 0.8f, 64),
            ["smoke"]            = new Entry(AudioBus.Action, -16.5f, 0.20f, 0.04f, 0.8f, 62),
            ["dog_bark"]         = new Entry(AudioBus.Action, -12f, 0.65f, 0.07f, 1.5f, 60, muffleInMenu: true),
            ["platform_crumble"] = new Entry(AudioBus.Action, -8.5f, 0.45f, 0.05f, 1.2f, 58, muffleInMenu: true),
            ["hammer_swing"]     = new Entry(AudioBus.Action, -21.5f, 0.40f, 0.06f, 1.5f, 45, muffleInMenu: true),
            ["glass_break"]      = new Entry(AudioBus.Impact, -8f,  0.10f, 0.05f, 1.0f, 84),
            ["trap_burn"]        = new Entry(AudioBus.Impact, -16.5f,  0.20f, 0.05f, 0.8f, 82),
            ["boing"]            = new Entry(AudioBus.Action, -13.5f,  0.10f, 0.05f, 0.8f, 66),
            // A row of these goes off several times a second, so they stay under everything that matters more.
            ["trap_stomp"]       = new Entry(AudioBus.Action, -18.5f, 0.12f, 0.06f, 1.5f, 56, muffleInMenu: true),
            ["trap_cannon"]      = new Entry(AudioBus.Action, -20f, 0.14f, 0.06f, 1.5f, 54, muffleInMenu: true),
            ["trap_ram"]         = new Entry(AudioBus.Action, -19.5f, 0.14f, 0.06f, 1.5f, 54, muffleInMenu: true),
            ["trap_geyser"]      = new Entry(AudioBus.Action, -18f, 0.25f, 0.06f, 1.5f, 50, muffleInMenu: true),
            ["trap_flame"]       = new Entry(AudioBus.Action, -22.5f, 0.25f, 0.06f, 1.5f, 48, muffleInMenu: true),
            ["trap_spikes"]      = new Entry(AudioBus.Action, -20f, 0.14f, 0.06f, 1.5f, 48, muffleInMenu: true),
            ["trap_sweep"]       = new Entry(AudioBus.Action, -17f, 0.18f, 0.08f, 1.5f, 50, muffleInMenu: true),
            // These go on for as long as they're near (HazardLoops.cs), so they're the quietest of all.
            ["loop_saw"]         = new Entry(AudioBus.Action, -19f, muffleInMenu: true),
            ["loop_fan"]         = new Entry(AudioBus.Action, -20f, muffleInMenu: true),
            ["loop_laser"]       = new Entry(AudioBus.Action, -24f, muffleInMenu: true),
            ["loop_boulder"]     = new Entry(AudioBus.Action, -12f, muffleInMenu: true),
            ["loop_belt"]        = new Entry(AudioBus.Action, -25f, muffleInMenu: true),
            ["loop_lava"]        = new Entry(AudioBus.Ambience, -18f, muffleInMenu: true),
            ["meteor_fall"]      = new Entry(AudioBus.Action, -19f, 0.40f, 0.05f, 1.0f, 58, muffleInMenu: true),
            ["thunder"]          = new Entry(AudioBus.Action, -16f, 1.20f, 0.04f, 1.0f, 55, muffleInMenu: true),
            ["goblin_appear"]    = new Entry(AudioBus.Action, -15f, 0.40f, 0.04f, 0.8f, 66),
            ["goblin_angry"]     = new Entry(AudioBus.Action, -15.5f, 0.50f, 0.05f, 1.0f, 62),
            ["goblin_laugh"]     = new Entry(AudioBus.Action, -18.5f, 0.80f, 0.05f, 1.0f, 60),
            ["goblin_laugh_2"]   = new Entry(AudioBus.Action, -18f, 0.80f, 0.05f, 1.0f, 60),
            ["goblin_laugh_3"]   = new Entry(AudioBus.Action, -18.5f, 0.80f, 0.05f, 1.0f, 60),
            ["goblin_squeal"]    = new Entry(AudioBus.Action, -16f, 0.35f, 0.06f, 1.0f, 64),
            ["goblin_trip"]      = new Entry(AudioBus.Action, -17.5f, 0.35f, 0.05f, 1.0f, 64),

            // ---------- Tier 4: Movement Foley (subtle, organic, velocity-scaled) ----------
            ["land"]         = new Entry(AudioBus.Foley, -12f, 0.14f, 0.06f, 1.2f, 38, muffleInMenu: true), // scaled by impact speed
            ["dive"]         = new Entry(AudioBus.Foley, -17.5f, 0.20f, 0.06f, 1.2f, 34, muffleInMenu: true),
            ["belly_slide"]  = new Entry(AudioBus.Foley, -17.5f, 0.25f, 0.05f, 1.2f, 34, muffleInMenu: true),
            ["ledge_grab"]   = new Entry(AudioBus.Foley, -18.5f, 0.20f, 0.06f, 1.5f, 30, muffleInMenu: true),
            ["shove_whoosh"] = new Entry(AudioBus.Foley, -16f, 0.14f, 0.07f, 1.2f, 36, muffleInMenu: true),
            ["stumble"]      = new Entry(AudioBus.Foley, -14.5f, 0.25f, 0.05f, 1.0f, 44, muffleInMenu: true),
            ["footstep"]     = new Entry(AudioBus.Foley, -4.5f, 0f, 0.05f, 1.5f, 56, muffleInMenu: true),
            ["footstep_hard"] = new Entry(AudioBus.Foley, -2f, 0f, 0.05f, 1.5f, 56, muffleInMenu: true),
            ["flesh_hit"]    = new Entry(AudioBus.Impact, -20f, 0.03f, 0.05f, 1.0f, 70),
            ["body_fall"]    = new Entry(AudioBus.Impact, -8.5f, 0.10f, 0.05f, 1.0f, 72),
            ["lava"]         = new Entry(AudioBus.Impact, -11.5f, 0.20f, 0.05f, 1.0f, 74),

            // ---------- Tier 5: UI (whisper-soft navigation, rate-limited) ----------
            ["menu_slam"]     = new Entry(AudioBus.UI, -20f, 0.22f, 0f,    0f,   60),
            ["menu_press"]    = new Entry(AudioBus.UI, -15f, 0.07f, 0.02f, 0.6f, 40),
            ["menu_back"]     = new Entry(AudioBus.UI, -17.5f, 0.08f, 0.02f, 0.5f, 38),
            ["menu_tally"]    = new Entry(AudioBus.UI, -23.5f, 0.07f, 0.03f, 0.8f, 22),
            ["menu_move"]     = new Entry(AudioBus.UI, -20.5f, 0.085f, 0.02f, 0.8f, 18),
            ["upgrade_hover"] = new Entry(AudioBus.UI, -20f, 0.09f, 0.02f, 0.8f, 18),
            ["empty_click"]   = new Entry(AudioBus.UI, -11.5f, 0.35f, 0.04f, 0.8f, 26),

            // ---------- Tier 6: Ambience ----------
            ["wind"] = new Entry(AudioBus.Ambience, -18f, 0f, 0f, 0f, 10, muffleInMenu: true)
        };

        public static Entry Get(string sound) => Table.TryGetValue(sound, out var entry) || GunSounds.Table.TryGetValue(sound, out entry) ? entry : Fallback;
    }
}
