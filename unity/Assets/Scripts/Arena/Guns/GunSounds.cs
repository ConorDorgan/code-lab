using System.Collections.Generic;

namespace FootRace
{
    /// <summary>
    /// How loud the arena's guns are. The rest of the mix is in AudioMix. Gains allow for how loud each recording is (art/scripts/recordings.py prints that):
    /// big single shots come out about as loud as the sniper on the courses, and automatic guns about 8 dB below, since they never stop.
    /// </summary>
    public static class GunSounds
    {
        public static readonly Dictionary<string, AudioMix.Entry> Table = new Dictionary<string, AudioMix.Entry>
        {
            // Shots. A cooldown is a little shorter than the time between two shots.
            ["gun_peashooter"]       = Shot(-5f, 0.05f, 76),
            ["gun_grandad"]          = Shot(-6.5f, 0.10f, 82, true),
            ["gun_chatterbox"]       = Shot(-6.5f, 0.03f, 74),
            ["gun_bank_shot"]        = Shot(-8.5f, 0.08f, 76),
            ["gun_sewing_machine"]   = Shot(-11f, 0.035f, 72),
            ["gun_stapler"]          = Shot(-9f, 0.05f, 73),
            ["gun_foreman"]          = Shot(-13f, 0.05f, 75),
            ["gun_hopscotch"]        = Shot(-6f, 0.04f, 75),
            ["gun_jackhammer"]       = Shot(-11f, 0.08f, 77),
            ["gun_pipe_dream"]       = Shot(-5f, 0.10f, 82, true),
            ["gun_terrible_twins"]   = Shot(-5f, 0.10f, 83, true),
            ["gun_long_goodbye"]     = Shot(-6f, 0.12f, 84, true),
            ["gun_woodpecker"]       = Shot(-9.5f, 0.08f, 79),
            ["gun_special_delivery"] = Shot(-5f, 0.12f, 81),
            ["gun_pinball"]          = Shot(-8f, 0.10f, 78),
            ["gun_coffee_grinder"]   = Shot(-10.5f, 0.03f, 73),
            ["gun_kettle"]           = Shot(-5.5f, 0.10f, 80),
            ["gun_disc_jockey"]      = Shot(-9.5f, 0.08f, 76),
            ["gun_bubble_trouble"]   = Shot(-11f, 0.06f, 68),
            ["gun_captains_hook"]    = Shot(-8.5f, 0.10f, 79),
            ["gun_wet_kipper"]       = Shot(0.5f, 0.10f, 78),

            // The rubber chicken, and what it can be swapped for
            ["smack_whoosh"]         = new AudioMix.Entry(AudioBus.Action, -8f, 0.10f, 0.08f, 1.2f, 66),
            ["smack_squeak"]         = new AudioMix.Entry(AudioBus.Impact, -9.5f, 0.10f, 0.09f, 1.5f, 80),
            ["smack_sword"]          = new AudioMix.Entry(AudioBus.Impact, -5.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_bat"]            = new AudioMix.Entry(AudioBus.Impact, -9.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_roller"]         = new AudioMix.Entry(AudioBus.Impact, -8.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_pan"]            = new AudioMix.Entry(AudioBus.Impact, -11.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_plunger"]        = new AudioMix.Entry(AudioBus.Impact, -12.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_baguette"]       = new AudioMix.Entry(AudioBus.Impact, -10f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_guitar"]         = new AudioMix.Entry(AudioBus.Impact, -8.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_hammer"]         = new AudioMix.Entry(AudioBus.Impact, -9f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_lollipop"]       = new AudioMix.Entry(AudioBus.Impact, -13f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_hockey"]         = new AudioMix.Entry(AudioBus.Impact, -9.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_racket"]         = new AudioMix.Entry(AudioBus.Impact, -10f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_umbrella"]       = new AudioMix.Entry(AudioBus.Impact, -10f, 0.10f, 0.07f, 1.5f, 80),

            // The lasso
            ["lasso_throw"]          = new AudioMix.Entry(AudioBus.Action, -10.5f, 0.12f, 0.06f, 1.2f, 66),
            ["lasso_catch"]          = new AudioMix.Entry(AudioBus.Impact, -2.5f, 0.12f, 0.06f, 1.2f, 80),

            // Where they end
            ["gun_blast"]            = new AudioMix.Entry(AudioBus.Impact, -4.5f, 0.08f, 0.06f, 1f, 86, ducks: true, duckDb: -8f),
            ["gun_blast_small"]      = new AudioMix.Entry(AudioBus.Impact, -8.5f, 0.08f, 0.07f, 1f, 83, ducks: true, duckDb: -5f),
            ["gun_bubble_pop"]       = new AudioMix.Entry(AudioBus.Impact, -4f, 0.05f, 0.12f, 1.5f, 60),
            ["gun_bounce"]           = new AudioMix.Entry(AudioBus.Action, -0.5f, 0.05f, 0.10f, 1.5f, 52),
            ["gun_thunk"]            = new AudioMix.Entry(AudioBus.Action, -10f, 0.05f, 0.08f, 1.5f, 50),

            // Looking after them
            ["gun_reload"]           = Hands(-16f),
            ["gun_shell"]            = Hands(-14f),
            ["gun_break"]            = Hands(-7f),
            ["gun_hopper"]           = Hands(-13f),
            ["gun_pour"]             = Hands(-12.5f),
            ["gun_rocket_in"]        = Hands(-12f),
            ["gun_pump"]             = Hands(-16.5f),
            ["gun_bolt"]             = Hands(-15f),
            ["gun_mag_out"]          = Hands(-8.5f),
            ["gun_mag_in"]           = Hands(-10.5f),
            ["gun_slap"]             = Hands(-8.5f),
            ["gun_twirl"]            = Hands(-21.5f),
            ["gun_ratchet"]          = Hands(-18f),
            ["gun_snap"]             = Hands(-6f),
            ["gun_cases"]            = Hands(-5f),
            ["gun_steam"]            = Hands(-18f),
            ["gun_scratch"]          = Hands(-17.5f),
            ["gun_charge"]           = new AudioMix.Entry(AudioBus.Action, -17f, 0.15f, 0f, 0f, 62),
            ["gun_spin_up"]          = new AudioMix.Entry(AudioBus.Action, -16.5f, 0.30f, 0.02f, 0.5f, 60),
            ["gun_dry"]              = new AudioMix.Entry(AudioBus.UI, -10f, 0.12f, 0.03f, 0.5f, 56),
        };

        private static AudioMix.Entry Shot(float gain, float cooldown, int priority, bool ducks = false) =>
            new AudioMix.Entry(AudioBus.Impact, gain, cooldown, 0.045f, 0.8f, priority, ducks, -4f);

        private static AudioMix.Entry Hands(float gain) => new AudioMix.Entry(AudioBus.Action, gain, 0.06f, 0.04f, 0.8f, 58);
    }
}
