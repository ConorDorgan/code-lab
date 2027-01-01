using System.Collections.Generic;

namespace FootRace
{
    /// <summary>
    /// How loud the arena's guns are. The rest of the mix is in AudioMix. Gains allow for how loud each recording is (gun_sounds.py prints that):
    /// big single shots come out about as loud as the sniper on the courses, and automatic guns about 8 dB below, since they never stop.
    /// </summary>
    public static class GunSounds
    {
        public static readonly Dictionary<string, AudioMix.Entry> Table = new Dictionary<string, AudioMix.Entry>
        {
            // Shots. A cooldown is a little shorter than the time between two shots.
            ["gun_peashooter"]       = Shot(-3f, 0.05f, 76),
            ["gun_grandad"]          = Shot(-9f, 0.10f, 82, true),
            ["gun_chatterbox"]       = Shot(-6f, 0.03f, 74),
            ["gun_bank_shot"]        = Shot(-6f, 0.08f, 76),
            ["gun_sewing_machine"]   = Shot(-3f, 0.035f, 72),
            ["gun_stapler"]          = Shot(-6f, 0.05f, 73),
            ["gun_foreman"]          = Shot(-12.5f, 0.05f, 75),
            ["gun_hopscotch"]        = Shot(-2.5f, 0.04f, 75),
            ["gun_jackhammer"]       = Shot(-13f, 0.08f, 77),
            ["gun_pipe_dream"]       = Shot(-8f, 0.10f, 82, true),
            ["gun_terrible_twins"]   = Shot(-8f, 0.10f, 83, true),
            ["gun_long_goodbye"]     = Shot(-7f, 0.12f, 84, true),
            ["gun_woodpecker"]       = Shot(0f, 0.08f, 79),
            ["gun_special_delivery"] = Shot(-5f, 0.12f, 81),
            ["gun_pinball"]          = Shot(-6.5f, 0.10f, 78),
            ["gun_coffee_grinder"]   = Shot(-6f, 0.03f, 73),
            ["gun_kettle"]           = Shot(-3f, 0.10f, 80),
            ["gun_disc_jockey"]      = Shot(-4.5f, 0.08f, 76),
            ["gun_bubble_trouble"]   = Shot(-13f, 0.06f, 68),
            ["gun_captains_hook"]    = Shot(-5f, 0.10f, 79),
            ["gun_wet_kipper"]       = Shot(-3f, 0.10f, 78),

            // The rubber chicken, and what it can be swapped for
            ["smack_whoosh"]         = new AudioMix.Entry(AudioBus.Action, -9f, 0.10f, 0.08f, 1.2f, 66),
            ["smack_squeak"]         = new AudioMix.Entry(AudioBus.Impact, -4f, 0.10f, 0.09f, 1.5f, 80),
            ["smack_sword"]          = new AudioMix.Entry(AudioBus.Impact, -3f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_bat"]            = new AudioMix.Entry(AudioBus.Impact, -3f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_roller"]         = new AudioMix.Entry(AudioBus.Impact, -5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_pan"]            = new AudioMix.Entry(AudioBus.Impact, -5.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_plunger"]        = new AudioMix.Entry(AudioBus.Impact, -3f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_baguette"]       = new AudioMix.Entry(AudioBus.Impact, -3f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_guitar"]         = new AudioMix.Entry(AudioBus.Impact, -5.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_hammer"]         = new AudioMix.Entry(AudioBus.Impact, -5.5f, 0.10f, 0.07f, 1.5f, 80),
            ["smack_lollipop"]       = new AudioMix.Entry(AudioBus.Impact, -1f, 0.10f, 0.07f, 1.5f, 80),

            // The lasso
            ["lasso_throw"]          = new AudioMix.Entry(AudioBus.Action, -9f, 0.12f, 0.06f, 1.2f, 66),
            ["lasso_catch"]          = new AudioMix.Entry(AudioBus.Impact, -5f, 0.12f, 0.06f, 1.2f, 80),

            // Where they end
            ["gun_blast"]            = new AudioMix.Entry(AudioBus.Impact, -8f, 0.08f, 0.06f, 1f, 86, ducks: true, duckDb: -8f),
            ["gun_blast_small"]      = new AudioMix.Entry(AudioBus.Impact, -9f, 0.08f, 0.07f, 1f, 83, ducks: true, duckDb: -5f),
            ["gun_bubble_pop"]       = new AudioMix.Entry(AudioBus.Impact, -7f, 0.05f, 0.12f, 1.5f, 60),
            ["gun_bounce"]           = new AudioMix.Entry(AudioBus.Action, -10f, 0.05f, 0.10f, 1.5f, 52),
            ["gun_thunk"]            = new AudioMix.Entry(AudioBus.Action, -9f, 0.05f, 0.08f, 1.5f, 50),

            // Looking after them
            ["gun_reload"]           = Hands(-9f),
            ["gun_shell"]            = Hands(-9f),
            ["gun_break"]            = Hands(-9f),
            ["gun_hopper"]           = Hands(-9f),
            ["gun_pour"]             = Hands(-9f),
            ["gun_rocket_in"]        = Hands(-9f),
            ["gun_pump"]             = Hands(-7f),
            ["gun_bolt"]             = Hands(-7f),
            ["gun_charge"]           = new AudioMix.Entry(AudioBus.Action, -16f, 0.15f, 0f, 0f, 62),
            ["gun_spin_up"]          = new AudioMix.Entry(AudioBus.Action, -16f, 0.30f, 0.02f, 0.5f, 60),
            ["gun_dry"]              = new AudioMix.Entry(AudioBus.UI, -9f, 0.12f, 0.03f, 0.5f, 56),
        };

        private static AudioMix.Entry Shot(float gain, float cooldown, int priority, bool ducks = false) =>
            new AudioMix.Entry(AudioBus.Impact, gain, cooldown, 0.045f, 0.8f, priority, ducks, -4f);

        private static AudioMix.Entry Hands(float gain) => new AudioMix.Entry(AudioBus.Action, gain, 0.06f, 0.04f, 0.8f, 58);
    }
}
