"""The game's sounds, cut and layered from real recordings. Nothing here makes a tone: no beeps, sweeps or chimes.

Every recording is CC0 (public domain), from the packs in PACKS. The pieces that are used are kept in art/recordings, so making the sounds needs nothing else:

    python recordings.py              makes every sound in unity/Assets/sounds, and prints how loud each is
    python recordings.py gun_foreman  makes one
    python recordings.py --collect D  cuts the pieces again from the packs, unpacked in D, one folder each

It needs numpy and soundfile. How loud each is played is in AudioMix.cs and GunSounds.cs. A sound with more than one take is written as name, name-2, name-3:
Sounds.cs plays any of them for name, and never the same one twice running.
"""
import glob
import os
import sys
import wave

import numpy as np
import soundfile as sf

RATE = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
KEPT = os.path.join(HERE, "..", "recordings")
UNITY = os.path.join(HERE, "..", "..", "unity", "Assets", "sounds")

PACKS = {  # where each came from: opengameart.org/content/...
    "firearms": "the-free-firearm-sound-library", "metalwood": "100-cc0-metal-and-wood-sfx", "sfx1": "100-cc0-sfx", "sfx2": "100-cc0-sfx-2", "breaking": "75-cc0-breaking-falling-hit-sfx",
    "bang": "25-cc0-bang-firework-sfx", "loops": "30-cc0-sfx-loops", "water": "40-cc0-water-splash-slime-sfx", "punches": "37-hitspunches", "impact": "impact", "fantozzi": "fantozzis-footsteps-grasssand-stone",
    "snow": "42-snow-and-gravel-footsteps", "owlish": "sound-effects-pack", "rpg": "80-cc0-rpg-sfx", "creature": "80-cc0-creature-sfx", "creature2": "80-cc0-creture-sfx-2", "dog": "dog-sounds",
    "goblins": "goblins-sound-pack", "expl": "explosions-4", "chunky": "chunky-explosion", "sea": "battle-at-sea", "equip3": "equipment-clicks-iii", "equip2": "equipment-clicks-ii", "reload": "shotgun-reload-sound-effects",
    "sword": "20-sword-sound-effects-attacks-and-clashes", "breeze": "mild-wind-background-noise", "cavein": "cave-in", "boulder": "moving-boulder", "steam": "steam-release-sounds", "gas": "compressed-gas-leak-sfx", "rocket": "rocket-launch",
    "balloon": "balloon-sounds", "towel": "40-wet-towel-clubpoundhitattack-sounds", "swosh": "swish-bamboo-stick-weapon-swhoshes", "bone": "fleshy-bone-breaksnap-sfx", "woodcrack": "35-wooden-crackshitsdestructions",
    "peacock": "peacock-scream", "whistle": "steam-whistle", "zipper": "zipper", "fire1": "fire-crackling",
}

# name: (pack, file in it, and for a long one, where the piece starts and how long it is, in seconds)
SOURCES = {}


def have(pack, pattern, *names, at=None, length=None):
    for n in names:
        SOURCES[f"{pack}_{n}"] = (pack, pattern.format(n), at, length)


def pieces(pack, file, name, length, *starts):
    for i, s in enumerate(starts, 1):
        SOURCES[f"{name}{i}"] = (pack, file, s, length)


for file, name, length, starts in (
    ("1911/A_42P", "m1911_", 1.6, (.93, 4.99)), ("1917/B_24P", "r1917_", 2.4, (1.29, 6.72)), ("AK-47/C_28P", "ak_", 1.6, (.60, 3.24, 6.01, 9.14)), ("AR-15/D_32P", "ar_", 1.6, (.69, 5.64)),
    ("Arisaka/E_25P", "arisaka_", 2.2, (.51, 4.02)), ("Bersa/F_47P", "bersa_", 1.4, (.32, 4.40)), ("Carl Gustav M45/G_31P", "gustav_", 1.2, (.30, 3.49, 6.72)), ("CD/H_21P", "daly_", 2.2, (.45, 3.07)),
    ("Marlin 336/I_22P", "marlin_", 1.6, (.73, 6.99)), ("Model 12/K_22P", "model12_", 2.0, (.83, 7.44)), ("Model 1894/L_23P", "w1894_", 1.6, (.56, 4.11)), ("Mosin Nagant/M_21P", "mosin_", 2.8, (1.02, 5.00, 9.14)),
    ("Mossberg/N_30P", "mossberg_", 2.0, (1.69, 4.95)), ("Nova/O_21P", "nova_", 2.2, (.42, 3.45)), ("PPSh/P_30P", "ppsh_", 1.2, (.95, 4.37, 8.23, 11.41)), ("Ruger Mark III/R_35P", "ruger_", 1.0, (.47, 4.47)),
    ("Savage 10 .300 Blackout/T_27P", "savage_", 2.0, (.94, 4.95)), ("SKS/U_14P", "sks_", 1.8, (3.57, 6.74, 10.20, 13.28)), ("Smith & Wesson 642/V_27P", "sw_", 1.8, (.80, 6.20)),
    ("Tikka/W_29P", "tikka_", 2.4, (.57, 5.65)), ("Walther PPQ/X_39P", "ppq_", 1.4, (1.40, 6.43, 10.65))):
    pieces("firearms", f"Prepared SFX Library/{file}.wav", name, length, *starts)
# Small mechanical clicks, in the order they come: clk1 to clk24.
pieces("equip3", "*equipment_clicks3.wav", "clk", .42, .85, 1.45, 2.17, 2.67, 3.25, 3.71, 4.27, 5.07, 6.37, 7.21, 8.59, 9.59, 10.45, 11.39, 12.55, 13.11, 14.63, 16.17, 18.05, 18.91, 19.65, 20.83, 21.27, 21.97)
pieces("equip2", "*equipmentclicks.wav", "snick", .45, .07, 2.27, 3.77)
have("reload", "ShotgunSounds/{}.mp3", "First Shell", "Rack", "Shell in Chamber", "Subsequent Shells")
have("fantozzi", "Fantozzi-footsteps/flac/Fantozzi-{}.flac", *(f"Stone{s}{i}" for s in "LR" for i in (1, 2, 3)))
have("snow", "Corsica_S-Walking_in_Snow/Corsica_S-Walking_on_snow_covered_gravel_{}.flac", "01", "04", "07", "10")
have("owlish", "Impacts/{}.wav", "toasterstep2", "hit", "scrape1", "scrape2", "slap2", "fruit2", "clamour4")
have("owlish", "Footsteps/{}.wav", "stumble", "step2", "step3", "step4")
have("owlish", "Cloth, Rustle/*{}.wav", "blanket-movement-2", "blanket-movement-4", "blanket-movement-6")
SOURCES["zip"] = ("owlish", "Cloth, Rustle/*bag-zipper.wav", .77, 1.2)
SOURCES["sip"] = ("owlish", "Human/drink-sip-and-swallow.wav", .05, 2.1)
SOURCES["clock"] = ("owlish", "Ambience/loopable-ticking-clock.wav", .25, .4)
have("punches", "hits/hit{}.mp3.flac", "14", "15", "19", "20", "21", "22", "28", "30", "33", "34")
have("impact", "qubodupImpact/qubodupImpact{}.flac", "Meat01", "Meat02", "Stone", "Wood", "Metal")
have("towel", "wet_towel_on_body/wet_towel_on_body-{}.flac", "04", "06", "13", "14", "25", "29", "33")
have("swosh", "swosh-{}.flac", "05", "07", "10", "13", "14", "18", "08", "12", "15", "16", "17", "20", "22", "28", "29", "33", "35", "38", "42", "43")
have("bone", "Wet Break {}.wav", "9", "5")
have("breaking", "bfh1_{}.ogg", *"breaking_01 breaking_02 falling_05 glass_breaking_01 glass_breaking_03 glass_breaking_04 glass_breaking_06 glass_falling_02 glass_hit_01 glass_hit_02 hit_02 hit_06 hit_07 hit_08 metal_hit_02 metal_hit_04 metal_hit_05 metal_hit_06 "
     "metal_falling_01 rock_breaking_01 rock_breaking_02 rock_breaking_03 rock_falling_01 rock_falling_02 rock_falling_03 rock_falling_07 rock_falling_08 wood_breaking_03 wood_breaking_04 wood_falling_01 wood_hit_01 wood_hit_02 wood_hit_03".split())
have("metalwood", "{}.ogg", *"hammer_04 metal_close_01 metal_hit_01 metal_hit_03 metal_open_01 metal_sheet_03 metal_sheet_05 metal_sheet_06 metal_slam_01 metal_spring_01 metal_spring_02 wood_breaking_01 wood_close_02 wood_cracking_02 wood_cracking_03 wood_cracking_04 "
     "wood_hammer_01 wood_hammer_02 wood_hit_03 wood_hit_05 wood_hit_07 wood_hit_08 wood_slam_01 wood_slam_02 wood_slam_04 wood_squeak_01 wood_squeak_02 tools_09 lock_open_01".split())
have("sfx1", "{}.ogg", *"door_close_03 door_close_04 slam_02 slam_03 spring_02 spring_06 spring_07 switch_01 switch_02 pot_01 metal_04 metal_07 metal_08 paper_02 splash_02".split())
have("sfx2", "sfx100v2_{}.ogg", *"air_01 air_02 air_03 glass_03 glass_06 stones_01 stones_03 switch_01 switch_02 thunder_01 wood_04 wood_hit_01 wood_hit_02 misc_08 items_02 loop_machine_03 footstep_wet_01".split())
have("bang", "{}.ogg", "cannon_01", "cannon_02", "cannon_03", "cannon_05", "bang_09", "bang_10", "fw_06")
have("loops", "{}.ogg", "machine_07", "machine_10", "saw", "noise_03", "water_boiling")
have("water", "{}.ogg", *"bubble_01 bubble_02 bubble_03 slime_04 slime_08 slime_10 slime_13 splash_02 splash_05 splash_10 splash_11 splash_14".split())
have("rpg", "{}.ogg", *"blade_01 blade_02 blade_03 book_02 chain_01 chain_03 item_misc_01 item_misc_02 item_misc_04 item_stone_01 item_wood_01 item_coins_01 lock_01 lock_02 lock_03 metal_01 spell_fire_02 spell_fire_04 spell_fire_06 spell_fire_07 stones_01 stones_02 stones_03 wood_03 wood_05".split())
have("creature", "{}.ogg", "barking_01", "barking_02", "grunt_04", "hurt_03")
have("dog", "Dog/Dog Bark{}.wav", "", " 2", " 3")
have("goblins", "goblins/goblin-{}.wav", *map(str, range(1, 16)))
have("expl", "*explosion{}.ogg", "1_0", "2", "3", "s4")
have("chunky", "*Chunky{}.mp3", "*Explosion")
have("sea", "*cannon_{}.ogg", "fire_1", "hit_wall_no_splash")
have("sword", "{}.ogg", "*sword.1", "*sword.3", "*sword.6", "*sword_clash.2", "*sword_clash.5")
SOURCES["breeze"] = ("breeze", "*wind_background_noise_2.wav", 8, 6.5)
have("cavein", "*cave_in*{}.ogg", "0")
have("boulder", "*{}_0.ogg", "boulder_drop", "move_boulder")
have("steam", "steam hisses - Marker #{}.wav", "1", "2", "3")
have("gas", "*compressed_gas_leak{}.ogg", "_0")
have("rocket", "launch/{}.wav", "launch")
have("balloon", "*balloon_{}.flac", "inflate", "pop")
have("woodcrack", "wood_impact/crack{}.mp3.flac", "05", "10")
have("peacock", "{}.flac", "peacockscream")
have("whistle", "{}.wav", "steamwhistle_0")
have("zipper", "{}.wav", "zipper-1")
have("fire1", "*fire-{}.wav", "1")

# Single clips from Freesound, as the FSD50K collection has them (huggingface.co/datasets/Fhrozen/FSD50k). Only ones its list says are CC0.
CLIPS = {  # number: (who recorded it, what they called it)
    249298: ("klangfabrik", "rpg launcher three shots"), 162361: ("qubodup", "Launching/Shooting Propelled Grenade"), 88532: ("northern87", "Woosh_northern87"), 387924: ("Aegersum", "Fire - massive no cracking"),
    182435: ("qubodup", "Sniper Shots [DOD]"), 49513: ("Jon285", "405Win"), 431831: ("moosegravy", "Sauer 404 close shot 3"), 231245: ("AugustSandberg", "FN SCAR-H 7.62x51mm NATO Rifle"), 187677: ("qubodup", "M16 Rifle Shots"),
    151069: ("vabadus", "Desert Eagle .50AE Last round shot"), 49512: ("Jon285", "357Mag"), 148832: ("cedarstudios", ".45 gunside"),
    67470: ("qubodup", "m67_fragmentation_grenade_explosion_2"), 67474: ("qubodup", "m67_fragmentation_grenade_explosion_4"), 182429: ("qubodup", "Explosion"), 67514: ("qubodup", "howitzer_gun_shot_6"), 
    253953: ("Yoyodaman234", "Thunder 1"), 243778: ("bastipictures", "peal of thunder close"), 244926: ("hnhnh", "fire-whoosh"), 249809: ("spookymodem", "Waving Torch"),
    119437: ("lmbubec", "Bandsaw Cut"), 390712: ("megashroom", "Circular Saw 02"), 340632: ("mickyman5000", "Factory_Crane_Bang"), 406197: ("kyles", "door metal big heavy close"), 48980: ("Lunardrive", "Metal Door Slam"),
    401619: ("Roxis_Boy", "Bottle Smash"), 367624: ("FxKid2", "Crash"), 321143: ("rodincoil", "Concrete and Glass breaking in dumpster"), 328611: ("leandrocordeiro", "Glass breaking"),
    406448: ("kretopi", "Fan"), 434344: ("draftcraft", "Buzzing old fridge"), 164764: ("rucisko", "rolling stones"), 253628: ("KingBowser", "Compressors #2"), 388549: ("totalcult", "Coffee Bubbling"),
    432686: ("Vortichez", "Boots gravel wind"), 346694: ("Adam_N", "Body fall_02"), 346692: ("Adam_N", "Body fall_04"), 346693: ("Adam_N", "Body fall_03"),
    395266: ("deleted_user_6479820", "Sword Movement Single 1"), 394877: ("deleted_user_6479820", "Single Clean Light Sword Whoosh"), 391952: ("ssierra1202", "swing"),
    316744: ("Bird_man", "Big Splash"), 388568: ("totalcult", "Train Air Brake 01"), 393663: ("chripei", "WaHi Airbrakes blast"), 386213: ("ldezem", "Steel - Chain drop"),
    319224: ("worthahep88", "Running in place Dirt Tennis Shoes"), 278927: ("sturmankin", "soil_13c_sportshoes_run"), 395564: ("SoundsForHim", "Running in forest/grass"), 273113: ("sturmankin", "paving_10c_startassneakers_run"),
}
for clip, name, length, starts in (
    (249298, "rpg_", 3.3, (.08, 3.93, 7.84)), (162361, "lob_", 1.2, (0,)), (88532, "woosh_", 1.1, (.25,)), (387924, "roar_", 4, (2, 9)),
    (182435, "far_", 3.0, (.97, 5.82, 10.56)), (49513, "win405_", 2.4, (.05,)), (431831, "sauer_", 2.0, (1.24,)), (231245, "scar_", 1.2, (.61, 5.93, 7.98)), (187677, "m16_", 1.1, (0, 1.72, 3.19, 5.05, 6.47)),
    (151069, "eagle_", 1.8, (.02,)), (49512, "mag357_", 1.1, (.06, 1.52, 3.08, 4.84, 6.21, 7.89)), (148832, "acp_", 1.2, (.29, 3.94)),
    (67470, "nade_a", 1.2, (0,)), (67474, "nade_b", 1.5, (0,)), (182429, "boom_", 1.8, (0,)), (67514, "howitzer_", .62, (0,)),
    (253953, "bolt_a", 6, (.85,)), (243778, "bolt_b", 6, (1.05,)), (244926, "flare_", 3.8, (.1,)), (249809, "torch_", .9, (1.75, 3.35)),
    (119437, "bandsaw_", 2.4, (.7,)), (390712, "circular_", 3.0, (.1,)), (340632, "crane_", 1.7, (0,)), (406197, "bigdoor_", 2.2, (.25,)), (48980, "metaldoor_", 1.1, (0,)),
    (401619, "bottle_", 1.4, (0, 1.32)), (367624, "pane_", 1.2, (0,)), (321143, "rubble_", 2.5, (0,)), (328611, "shards_", 1.6, (.3,)),
    (406448, "fan_", 4.5, (2,)), (434344, "buzz_", 4.5, (1,)), (164764, "rolling_", 5.5, (1.2,)), (253628, "plant_", 4.5, (1,)), (388549, "bubbling_", 2.4, (0,)),
    (432686, "gravel_", 1.2, (2.65, 7.2, 13.15)), (346694, "drop_a", .8, (.45,)), (346692, "drop_b", .7, (.42,)), (346693, "drop_c", .8, (.74,)),
    (395266, "swish_a", .5, (0,)), (394877, "swish_b", .4, (.08,)), (391952, "swish_c", .4, (0,)),
    (316744, "plunge_", 1.7, (0,)), (388568, "airbrake_", 2.5, (.1,)), (393663, "blast_", 2.2, (.5,)), (386213, "chain_", .6, (0,)),
    (319224, "dirt_", .34, (3.644, 4.316, 4.645, 5.001, 6.383, 7.056, 7.728, 8.404, 9.42, 10.171)), (278927, "soil_", .34, (6.321, 9.69, 14.536, 15.045, 15.753, 17.1, 18.321, 23.76, 24.353, 26.396)), (395564, "grass_", .34, (2.105, 2.422, 2.812, 6.329, 8.292, 9.272, 20.03, 21.158, 21.905, 23.084)), (273113, "paving_", .34, (3.182, 3.964, 4.352, 13.722, 17.262, 20.451, 20.854, 21.24, 25.685, 26.714))):
    pieces("fsd", f"{clip}.wav", name, length, *starts)
ORDER = sorted(SOURCES)
LONGEST = 6.5


def file_of(name):
    return "".join(c if c.isalnum() or c in "-_." else "" for c in name.replace(" ", "")) + ".flac"


def resample(s, rate, to):
    if rate == to:
        return s
    n = int(len(s) * to / rate)
    f = np.fft.rfft(s)
    return np.fft.irfft(f[:n // 2 + 1] if n < len(s) else np.pad(f, (0, n // 2 + 1 - len(f))), n) * n / len(s)


def collect(folder):
    os.makedirs(KEPT, exist_ok=True)
    made = set()
    for name in ORDER:
        pack, pattern, at, length = SOURCES[name]
        root = os.path.join(folder, pack)
        if not os.path.isdir(root) and os.path.exists(os.path.join(KEPT, file_of(name))):
            continue   # the pack isn't there, but its pieces were kept
        found = sorted(glob.glob(os.path.join(glob.escape(root), *pattern.replace("[", "[[]").split("/")))) or sorted(glob.glob(os.path.join(glob.escape(root), "**", pattern.split("/")[-1]), recursive=True))
        if not found:
            raise SystemExit(f"{name}: there's no {pattern} in {root}")
        s, rate = sf.read(found[0], dtype="float64", always_2d=True)
        s = s.mean(1)
        a = int((at or 0) * rate)
        s = resample(s[a:a + int((length or LONGEST) * rate)], rate, RATE)
        s /= max(1e-9, np.abs(s).max()) / .9
        sf.write(os.path.join(KEPT, file_of(name)), s, RATE, subtype="PCM_16")
        made.add(file_of(name))
    credits = os.path.join(KEPT, "CREDITS.md")
    with open(credits, encoding="utf-8") as f:
        music = f.read().partition("# Where the recordings come from")[0]   # written by hand, so kept
    with open(credits, "w", encoding="utf-8", newline="\n") as f:
        f.write(music + "# Where the recordings come from\n\nAll the sound effects are CC0: public domain, free to use and share, with no credit asked for. Thank you to everyone who made them.\n"
                "`art/scripts/recordings.py` cuts them and makes the game's sounds from them.\n\n")
        for pack, page in sorted(PACKS.items(), key=lambda p: p[1]):
            f.write(f"- [{page}](https://opengameart.org/content/{page})\n")
        f.write("\n## Single clips\n\nFrom [Freesound](https://freesound.org), as the [FSD50K collection](https://huggingface.co/datasets/Fhrozen/FSD50k) has them. All of these are CC0 too.\n\n")
        for clip, (who, called) in sorted(CLIPS.items()):
            f.write(f"- [{called}](https://freesound.org/s/{clip}/) by {who}\n")
    print(len(made), "pieces,", sum(os.path.getsize(os.path.join(KEPT, m)) for m in made) // 1024, "KB")


# ---------- Working with them ----------

_loaded = {}


def load(name):
    if name not in _loaded:
        s, _ = sf.read(os.path.join(KEPT, file_of(name)), dtype="float64")
        on = np.flatnonzero(np.abs(s) > np.abs(s).max() * .05)[0]   # starts when it's heard, not before
        s = s[max(0, on - int(.002 * RATE)):].copy()
        s[:60] *= np.linspace(0, 1, 60)
        _loaded[name] = s
    return _loaded[name]


def filtered(s, low=None, high=None):
    """Keeps what's between low and high, in Hz, falling away gently as a room or a wall would have it."""
    n = len(s) + 2048
    f = np.fft.rfftfreq(n, 1 / RATE)
    g = np.ones(len(f))
    if high:
        g /= np.sqrt(1 + (f / high) ** 4)
    if low:
        g *= (f / low) ** 2 / np.sqrt(1 + (f / low) ** 4)
    return np.fft.irfft(np.fft.rfft(s, n) * g, n)[:len(s)]


def r(name, db=0, at=0, pitch=1, low=None, high=None, skip=0, sec=None, fade=.3, rise=0):
    """One recording. db: how loud. at, skip, sec: when it's heard, how far in it starts and how long it goes on, in seconds. pitch: how fast it's played, or from and to.
    fade: the share of it that dies away. rise: seconds it takes to come up."""
    s = load(name)[int(skip * RATE):]
    a, b = pitch if isinstance(pitch, tuple) else (pitch, pitch)
    if a != 1 or b != 1:
        steps = np.cumsum(np.linspace(a, b, int(len(s) / ((a + b) / 2))))
        s = np.interp(steps[steps < len(s) - 1], np.arange(len(s)), filtered(s, high=min(20000, 20000 / max(a, b))))
    if sec:
        s = s[:int(sec * RATE)]
    s = s / np.abs(s).max()
    if low or high:
        s = filtered(s, low, high)
    if fade:
        n = max(64, int(len(s) * fade))
        s[-n:] *= np.cos(np.linspace(0, np.pi / 2, n)) ** 2
    if rise:
        n = min(len(s), int(rise * RATE))
        s[:n] *= np.linspace(0, 1, n) ** 1.5
    return np.concatenate([np.zeros(int(at * RATE)), s * 10 ** (db / 20)])


def mix(*parts):
    out = np.zeros(max(map(len, parts)))
    for p in parts:
        out[:len(p)] += p
    return out


def cave(s, wet=.10, sec=.45, high=2600):
    """The place it's heard in: a short, dull, scattered echo off rock."""
    rng = np.random.default_rng(7)
    x = np.arange(int(sec * RATE)) / RATE
    echo = filtered(rng.normal(size=len(x)), 180, high) * np.exp(-x / (sec / 5)) * np.minimum(1, x / .012)
    echo /= np.sqrt((echo ** 2).sum())
    n = len(s) + len(echo)
    out = np.fft.irfft(np.fft.rfft(s, n) * np.fft.rfft(echo, n), n) * wet
    out[:len(s)] += s
    out[-4000:] *= np.linspace(1, 0, 4000)
    return out


def press(s, push):
    """Turns it up by push dB and rounds off what sticks out, as a microphone close to something loud does."""
    s = s / np.abs(s).max() * 10 ** (push / 20)
    return np.where(np.abs(s) < .6, s, np.sign(s) * (.6 + .4 * np.tanh((np.abs(s) - .6) / .4)))


def squeeze(s, over=-22, ratio=2.6, hold=.09):
    """Brings what comes after a bang up towards it, as a recordist's limiter does. Without it a real gun is one click and then nothing."""
    s = s / np.abs(s).max()
    n = int(.0015 * RATE)
    loud = np.abs(np.concatenate([s, np.zeros(-len(s) % n)])).reshape(-1, n).max(1)
    fall, at = np.exp(-n / RATE / hold), 0
    for i, x in enumerate(loud):
        loud[i] = at = max(x, at * fall)
    level = np.interp(np.arange(len(s)) / n, np.arange(len(loud)) + .5, loud)
    return s * np.maximum(1, level / 10 ** (over / 20)) ** (1 / ratio - 1)


def gun(*shots, works=None, sec=None, push=2, ratio=2.6, wet=.08, echo=.6):
    """One take for each shot. Each is a close recording for the crack, and the same kind of gun heard out of doors for its body and the air after it."""
    takes = []
    for shot in shots:
        parts = list(shot) if isinstance(shot, (list, tuple)) else [shot]
        if works is not None:
            parts.append(works)
        s = cave(press(squeeze(mix(*parts), ratio=ratio), push), wet, echo)
        if sec:
            s = s[:int(sec * RATE)]
            n = int(len(s) * .6)
            s[-n:] *= np.cos(np.linspace(0, np.pi / 2, n)) ** 2
        takes.append(s)
    return takes


def thumped(*shots, works=None, sec=None, push=5, deep=-9):
    """For small, fast guns: close up and dry, with a little of something bigger going off under it."""
    takes = []
    for i, shot in enumerate(shots):
        parts = [shot, r("expl_2", deep, high=170, pitch=.95 + .05 * i, sec=min(.35, sec))]
        if works is not None:
            parts.append(works)
        s = cave(press(mix(*parts), push), .16, .7)[:int(sec * RATE)]
        n = int(len(s) * .55)
        s[-n:] *= np.cos(np.linspace(0, np.pi / 2, n)) ** 2
        takes.append(s)
    return takes


def looped(s, over=.8):
    """Joins up with itself: what comes after the end is faded into the beginning."""
    over = int(over * RATE)
    s = s.copy()
    k = np.linspace(0, np.pi / 2, over)
    s[:over] = s[:over] * np.sin(k) + s[-over:] * np.cos(k)
    return s[:-over]


def step(name, push=3, wet=.04, **how):
    """One real step, out of someone running, and nothing added to it but a little of the cave."""
    return press(squeeze(cave(r(name, **{"low": 55, "high": 9000, "fade": .55, **how}), wet, .15), ratio=2, hold=.02), push)


def clicks(*those):
    return mix(*(r(f"clk{n}", db, at, pitch) for n, at, db, pitch in those))


SOUNDS = {
    # ---------- Moving about ----------
    "footstep": lambda: [step(f"soil_{i}") for i in range(1, 11)],
    "footstep_hard": lambda: [step(f"paving_{i}", 7) for i in range(1, 11)],
    "land": lambda: [cave(mix(r(f"soil_{a}", 0, pitch=.85), r(f"soil_{b}", -2, .025, pitch=.92), r(d, -10, .01, high=700)), .06) for a, b, d in ((2, 5, "drop_a1"), (4, 7, "drop_b1"), (9, 3, "drop_c1"))],
    "dive": lambda: [mix(r("owlish_blanket-movement-2", 0, sec=.5), r("swish_c1", -4, high=3500)), mix(r("owlish_blanket-movement-4", 0, sec=.5), r("swish_b1", -4, high=3500))],
    "belly_slide": lambda: [r("gravel_3", 0, low=70, high=7000, sec=1.0, fade=.6), r("gravel_2", 0, low=120, high=7000, sec=1.0, fade=.6), r("rolling_1", 0, low=180, high=6000, skip=.3, sec=.8, fade=.7)],
    "ledge_grab": lambda: [mix(r("towel_25", 0, high=1900, sec=.14), r("owlish_step3", -4, high=500), r("sfx2_stones_01", -20, .03)), mix(r("towel_29", 0, high=1900, sec=.14), r("owlish_step2", -4, high=500), r("sfx2_stones_03", -20, .03))],
    "stumble": lambda: [cave(r("owlish_stumble", 0, high=5000))],
    # Going down: weight and cloth, and that's all.
    "body_fall": lambda: [cave(mix(r(d, 0, high=3500), r("owlish_blanket-movement-4", -9, sec=.6), r(f"soil_{i}", -8, .14)), .07) for i, d in ((3, "drop_a1"), (6, "drop_b1"), (8, "drop_c1"))],
    "fall": lambda: [cave(mix(r("drop_a1", 0, high=3000), r("owlish_blanket-movement-4", -10, sec=.6), r("soil_8", -8, .17)), .08)],
    "lava": lambda: [mix(r("plunge_1", 0, pitch=.7, high=3000, low=60), r("flare_1", -5, .05, sec=1.7, fade=.8), r("blast_1", -9, .12, sec=1.5, fade=.8))],

    # ---------- Being hit, and hitting ----------
    "hurt": lambda: [mix(r(a, 0, high=2200, sec=.24), r("owlish_hit", -4, high=260, sec=.16), r("owlish_blanket-movement-6", -15, .02, sec=.3)) for a in ("punches_14", "punches_28", "punches_30")],
    "flesh_hit": lambda: [mix(r(a, 0, high=3000, sec=.13), r(b, -3, high=1100, sec=.12)) for a, b in (("towel_13", "punches_21"), ("towel_14", "punches_22"), ("towel_29", "punches_33"))],
    "shove_hit": lambda: [mix(r(a, 0, high=3200, sec=.28), r("owlish_hit", -5, high=300)) for a in ("punches_19", "punches_15", "punches_20")],
    "shove_whoosh": lambda: [r("swish_c1", 0, high=6000), r("swish_b1", 0, high=6000), r("swish_c1", 0, pitch=.9, high=6000)],
    "smack_whoosh": lambda: [r("swish_c1", 0), r("swish_b1", 0), r("swish_c1", 0, pitch=.88)],
    "smack_squeak": lambda: [mix(r(a, 0, sec=.28), r("punches_21", -5, high=900, sec=.18)) for a in ("towel_04", "towel_06", "towel_33")],
    "smack_sword": lambda: [mix(r("impact_Meat01", 0, sec=.35), r(a, -13, high=7000, sec=.22), r("punches_22", -6, high=700, sec=.18)) for a in ("sword_*sword.3", "sword_*sword.6")],
    "smack_bat": lambda: [mix(r(a, 0, high=3500, sec=.16), r(b, -2, high=1400, sec=.2)) for a, b in (("impact_Wood", "punches_22"), ("metalwood_wood_hit_07", "punches_34"))],
    "smack_roller": lambda: [mix(r("towel_25", 0, high=2400), r("metalwood_metal_hit_01", -14, .01, high=4000), r("punches_20", -6, high=700, sec=.2))],
    "smack_pan": lambda: [mix(r(a, 0, high=3000, sec=.26, fade=.8), r("punches_21", -2, high=900, sec=.2), r("impact_Metal", -7, high=3800, sec=.1)) for a in ("metalwood_metal_hit_03", "breaking_metal_hit_05")],
    "smack_plunger": lambda: [mix(r("towel_04", 0, high=1500, sec=.25), r("punches_21", -4, high=600, sec=.2))],
    "smack_baguette": lambda: [mix(r("breaking_wood_breaking_04", 0, high=3600, sec=.24), r("punches_22", -3, high=800, sec=.2))],
    "smack_guitar": lambda: [mix(r("metalwood_wood_slam_02", 0, high=3000, sec=.35), r("breaking_wood_breaking_03", -6, .01, high=4500), r("punches_34", -4, high=700, sec=.2))],
    "smack_hammer": lambda: [mix(r("towel_25", 0, high=1600, sec=.24), r("metalwood_wood_hit_08", -6, high=1200), r("punches_33", -4, high=600, sec=.2))],
    "smack_hockey": lambda: [mix(r(a, 0, high=4200, sec=.18), r(b, -3, high=1200, sec=.2)) for a, b in (("metalwood_wood_hit_07", "punches_22"), ("impact_Wood", "punches_33"))],
    "smack_racket": lambda: [mix(r("metalwood_wood_hit_08", 0, high=5000, sec=.14), r("towel_25", -5, high=3000, sec=.18), r("punches_20", -5, high=800, sec=.2))],
    "smack_umbrella": lambda: [mix(r("towel_06", 0, high=2600, sec=.25), r("metalwood_wood_hit_07", -8, .01, high=3000, sec=.14), r("punches_34", -5, high=700, sec=.2))],
    "smack_lollipop": lambda: [mix(r("breaking_breaking_02", -4, high=4000, sec=.2), r("punches_20", 0, high=900, sec=.2))],
    "lasso_throw": lambda: [mix(r("swosh_38", 0, low=80, high=3200), r("owlish_blanket-movement-2", -12, .05, low=300, sec=.4))],
    "lasso_catch": lambda: [mix(r("towel_29", 0, high=2600, sec=.16), r("zipper_zipper-1", -14, low=500, high=4000, sec=.16), r("metalwood_wood_squeak_01", -14, .08, pitch=.7, high=2200))],
    "dog_bark": lambda: [cave(r(f"dog_{n}", 0)) for n in ("", " 2", " 3")],
    "dog_bite": lambda: [mix(r("creature_barking_01", -3, sec=.3), r("bone_9", -4, sec=.25, high=4000), r("towel_06", -6, sec=.2))],
    "banana_slip": lambda: [mix(r("water_slime_08", 0, high=4000, sec=.25), r("owlish_scrape1", -4, .05, high=3000, pitch=1.2), r("owlish_hit", 0, .30, high=400), r("owlish_blanket-movement-6", -12, .25, sec=.35))],

    # ---------- What's picked up and used ----------
    "pickup": lambda: [mix(r("rpg_item_misc_02", 0, high=5000, sec=.3), r("owlish_blanket-movement-6", -5, sec=.3)), mix(r("rpg_item_misc_01", 0, high=5000, sec=.3), r("owlish_blanket-movement-2", -5, sec=.35))],
    "heal": lambda: [mix(r("zip", 0, high=5500, sec=.45, pitch=1.3), r("owlish_blanket-movement-4", -6, .35, sec=.5), r("rpg_item_misc_04", -12, .5, high=5000))],
    "drink": lambda: [r("sip", 0, sec=1.5)],
    "shield_up": lambda: [mix(r("sfx2_air_03", -4, high=3500), r("metalwood_metal_sheet_03", 0, high=900, pitch=.7), r("swosh_13", -3, high=1200))],
    "shield_break": lambda: [mix(r("breaking_glass_breaking_03", 0, high=7000), r("breaking_hit_07", -2, high=700), r("breaking_glass_falling_02", -12, .12, high=7000))],
    "balloon_up": lambda: [r("balloon_inflate", 0, sec=1.1, high=5000)],
    "balloon_pop": lambda: [mix(r("balloon_pop", 0), r("balloon_pop", -5, .09, pitch=1.15), r("balloon_pop", -4, .19, pitch=.92))],
    "air_horn": lambda: [cave(mix(r("whistle_steamwhistle_0", 0, pitch=.42, sec=1.0, high=2600, fade=.25), r("sfx2_air_01", -10, sec=.9, high=5000)), .14)],
    "swap": lambda: [mix(r("swosh_13", 0, high=2600), r("swosh_38", -2, .16, high=2600), r("owlish_blanket-movement-2", -8, .1, sec=.5), r("owlish_hit", -3, .42, high=320))],
    "smoke": lambda: [mix(r("breaking_hit_07", 0, high=900, sec=.25), r("sfx2_air_01", -5, .05, high=4200, sec=1.4, fade=.7))],
    "freeze": lambda: [mix(r("snow_07", 0, pitch=.8, sec=.5), r("breaking_glass_breaking_01", -8, .05, pitch=.7, high=6000), r("metalwood_wood_cracking_03", -7, .16, pitch=.6))],
    "rope_pull": lambda: [mix(r("zipper_zipper-1", 0, low=200, high=3000, sec=.55), r("metalwood_wood_squeak_02", -13, .1, pitch=.55, high=1800), r("owlish_blanket-movement-6", -6, .1, sec=.5))],
    "bow_draw": lambda: [mix(r("metalwood_wood_squeak_01", 0, pitch=.5, high=2400), r("metalwood_wood_cracking_04", -10, .32, pitch=.6, high=3000), r("owlish_blanket-movement-6", -10, sec=.6), r("metalwood_wood_squeak_02", -5, .45, pitch=.6, high=2400))],
    "bow_shoot": lambda: [mix(r("sfx2_wood_04", 0, high=3500), r("towel_14", -6, high=2000, sec=.1), r(s, -2, .015, low=150, high=5000)) for s in ("swosh_10", "swosh_07")],
    "arrow_hit": lambda: [mix(r("towel_14", 0, high=3500, sec=.16), r(a, -5, high=1800, sec=.14)) for a in ("metalwood_wood_hit_05", "breaking_wood_hit_01")],
    "spear_wind": lambda: [r("owlish_blanket-movement-2", 0, high=2500, sec=.5)],
    "spear_throw": lambda: [mix(r("swosh_16", 0, low=90, high=3500), r("owlish_blanket-movement-6", -10, sec=.3))],
    "spear_hit": lambda: [mix(r("impact_Meat02", 0, sec=.26), r("breaking_wood_hit_03", -5, high=1800), r("metalwood_wood_squeak_02", -18, .07, pitch=.7, high=2000))],
    "empty_click": lambda: [r("sfx2_switch_02", 0, high=5000)],
    "goblin_appear": lambda: [mix(r("owlish_step3", -6, high=900), r("goblins_14", 0, .08))],
    "goblin_angry": lambda: [r("goblins_14", 0), r("goblins_7", 0)],
    "goblin_laugh": lambda: [r("goblins_3", 0)],
    "goblin_laugh_2": lambda: [r("goblins_15", 0)],
    "goblin_laugh_3": lambda: [r("goblins_3", 0, pitch=.92)],
    "goblin_squeal": lambda: [r("goblins_10", 0), r("goblins_13", 0)],
    "goblin_trip": lambda: [mix(r("owlish_hit", 0, high=500), r("goblins_5", -4, .05))],
    "storm_mark": lambda: [r("sfx2_thunder_01", 0, skip=.8, high=900, sec=1.6, rise=.3, fade=.6)],
    "thunder": lambda: [r("bolt_a1", 0, skip=.9, high=1800, rise=.2, fade=.6), r("bolt_b1", 0, skip=.6, high=1800, rise=.2, fade=.6)],
    "lightning_strike": lambda: [mix(r("bolt_a1", 0, sec=3.5, fade=.6), r("bolt_b1", -3, sec=3.2, fade=.6), r("nade_a1", -6)), mix(r("bolt_b1", 0, sec=3.5, fade=.6), r("bolt_a1", -2, .03, sec=3.2, fade=.6), r("nade_b1", -6))],
    "meteor_fall": lambda: [mix(r("rocket_launch", 0, skip=1.5, high=1500, sec=1.5, rise=1.3, fade=.06), r("fire1_1", -7, high=3000, sec=1.5, rise=.8, fade=.06))],
    "meteor_hit": lambda: [cave(mix(r("nade_b1"), r("boom_1", -4), r("rubble_1", -9, .06), r("breaking_rock_falling_01", -10, .15)), .1, .8)],
    "power_boom": lambda: [cave(press(mix(r("nade_b1"), r("boom_1", -3), r("far_2", -9, .02, pitch=.6, high=1800), r("rubble_1", -16, .25)), 2), .12, .9), cave(press(mix(r("boom_1"), r("nade_a1", -3), r("far_3", -9, .02, pitch=.6, high=1800), r("rubble_1", -16, .3, pitch=.9)), 2), .12, .9)],
    "rocket_launch": lambda: [mix(r("rpg_2", 0), r("rocket_launch", -3, .05, skip=.9, sec=2.4, high=6500, fade=.6), r("roar_1", -5, .05, sec=2.6, rise=.1, fade=.7))],
    "trick_spring": lambda: [mix(r("metalwood_metal_spring_02", -8, pitch=.7, high=4000), r("metalwood_wood_slam_01", -2), r("punches_19", 0, .03, high=2500, sec=.25))],
    "mirror_up": lambda: [mix(r("rpg_blade_01", -6, high=5000), r("sfx2_glass_06", 0, pitch=.7, high=3500, sec=.3), r("swosh_13", -3, high=2000))],
    "mirror_back": lambda: [mix(r("breaking_glass_hit_02", -3, high=6000), r("impact_Metal", 0, high=4000), r("swosh_22", -3, .05, high=3500))],
    "potato_stick": lambda: [mix(r("water_slime_10", 0, high=3000), r("towel_06", -4, high=2000, sec=.2))],
    "potato_tick": lambda: [r("clock", 0, high=5000, sec=.12)],
    "potato_fizzle": lambda: [r("steam_2", 0, high=6000, fade=.8)],
    "chicken_launch": lambda: [mix(r("peacock_peacockscream", -4, high=5500), r("swosh_13", 0, high=2200), r("bang_bang_10", -5, high=900))],
    "chicken_dive": lambda: [mix(r("swosh_28", 0, high=2600), r("peacock_peacockscream", -6, pitch=.92, high=4500))],
    "chicken_bat": lambda: [mix(r("punches_19", 0, high=3500, sec=.3), r("impact_Wood", -3), r("swosh_22", -8, .05, high=3500))],
    "wave_start": lambda: [mix(r("cavein_0", 0, high=1300, sec=2.6, rise=.25, fade=.6), r("boulder_move_boulder", -4, high=500))],

    # ---------- The courses' traps ----------
    "boing": lambda: [mix(r("towel_25", 0, high=900, sec=.2), r("sfx1_spring_07", -7, pitch=.75, high=1500, sec=.35), r("swosh_13", -6, .03, high=1800)), mix(r("towel_04", 0, high=900, sec=.2), r("sfx1_spring_07", -7, pitch=.8, high=1500, sec=.35), r("swosh_38", -6, .03, high=1800))],
    "platform_crumble": lambda: [cave(mix(r("rolling_1", 0, sec=1.5, fade=.6, high=8000), r("breaking_rock_falling_01", -4, high=6000)), .06), cave(mix(r("rolling_1", 0, skip=3.2, sec=1.5, fade=.6, high=8000), r("breaking_rock_falling_03", -3, high=6000)), .06)],
    "hammer_swing": lambda: [mix(r("torch_1", 0, high=1500, low=50), r("swish_a1", -10, .2, pitch=.55, high=1800)), mix(r("torch_2", 0, high=1500, low=50), r("swish_a1", -10, .2, pitch=.5, high=1800))],
    "glass_break": lambda: [mix(r("shards_1"), r("bottle_1", -6)), mix(r("bottle_2"), r("shards_1", -5, .03, pitch=1.05)), mix(r("breaking_glass_breaking_06"), r("bottle_1", -4, .02))],
    "trap_burn": lambda: [mix(r("flare_1", 0, sec=1.1, fade=.7), r("punches_33", -9, high=700, sec=.2))],
    "trap_stomp": lambda: [cave(mix(r("bigdoor_1", 0, pitch=p, high=2500, sec=1.5), r("boulder_boulder_drop", -3), r("crane_1", -10, high=2500, sec=.9)), .1) for p in (1, .92, 1.06)],
    "trap_cannon": lambda: [squeeze(mix(r("howitzer_1", 0, pitch=p), r(f"far_{i}", -6, pitch=.6, high=2500, sec=1.5)), ratio=1.5) for i, p in ((2, 1), (3, .94), (1, 1.05))],
    "trap_ram": lambda: [cave(mix(r("bigdoor_1", 0, pitch=p, high=3000, sec=1.1), r("airbrake_1", -12, sec=.5, fade=.9)), .06) for p in (1.15, 1.06, 1.22)],
    "trap_geyser": lambda: [mix(r("airbrake_1", 0, sec=1.6, pitch=p, fade=.6), r("plunge_1", -3, high=6000)) for p in (1, .92)],
    "trap_flame": lambda: [r("flare_1", 0, sec=1.6, fade=.6), r("flare_1", 0, pitch=.93, skip=.1, sec=1.5, fade=.6), r("flare_1", 0, pitch=1.07, sec=1.5, fade=.6)],
    "trap_spikes": lambda: [mix(r("rpg_blade_02", -8, high=4500), r("metalwood_metal_slam_01", 0, high=1500, sec=.3)), mix(r("rpg_blade_03", -8, high=4500), r("breaking_metal_hit_04", 0, high=1700, sec=.3))],
    "trap_sweep": lambda: [mix(r("swish_c1", 0, pitch=p), r("torch_1", -9, low=60, high=1500, pitch=1.3, sec=.5)) for p in (.72, .64, .8)],
    # These go on for as long as they're near: HazardLoops.cs.
    "loop_saw": lambda: [looped(mix(r("circular_1", 0, high=7000, fade=0), r("bandsaw_1", -12, high=3000, fade=0)))],
    "loop_fan": lambda: [looped(r("fan_1", 0, high=4000, fade=0))],
    "loop_laser": lambda: [looped(r("buzz_1", 0, low=90, high=5000, fade=0))],
    "loop_boulder": lambda: [looped(mix(r("rolling_1", -3, high=3000, fade=0), r("boulder_move_boulder", 0, high=900, fade=0)))],
    "loop_belt": lambda: [looped(r("plant_1", 0, high=2500, fade=0))],
    "loop_lava": lambda: [looped(mix(r("roar_1", 0, fade=0), r("bubbling_1", -9, pitch=.6, high=900, fade=0)), 1)],

    # ---------- The match, and the menus ----------
    "countdown": lambda: [cave(r("metalwood_wood_hammer_02", 0, high=2500), .08)],
    "go": lambda: [cave(mix(r("sfx1_door_close_03", 0, high=1800), r("metalwood_wood_hammer_01", -2, high=2500)), .12)],
    "finish": lambda: [cave(mix(r("sfx1_slam_03", 0, high=1600), r("breaking_hit_02", -2, high=500), r("sfx1_metal_07", -8, high=1200)), .18, .8)],
    "checkpoint": lambda: [mix(r("metalwood_metal_close_01", 0, high=2600, sec=.4), r("sfx1_switch_01", -5, high=2500))],
    "upgrade_pick": lambda: [mix(r("rpg_book_02", 0, high=4500, sec=.5), r("sfx1_door_close_04", -4, .05, high=900))],
    "upgrade_hover": lambda: [r("sfx2_switch_01", 0, high=3200)],
    "menu_move": lambda: [r("sfx2_switch_01", 0, high=3000, pitch=1.1)],
    "menu_press": lambda: [r("sfx2_switch_02", 0, high=3600)],
    "menu_back": lambda: [r("sfx2_switch_02", 0, high=2600, pitch=.85)],
    "menu_slam": lambda: [r("sfx1_door_close_04", 0, high=1500)],
    "menu_tally": lambda: [r("sfx1_switch_01", 0, high=3000)],
    "wind": lambda: [breeze()],

    # ---------- Guns: each is a real one, close up ----------
    "gun_peashooter": lambda: gun([r("ruger_1"), r("acp_1", -12, high=5000)], [r("ruger_2"), r("acp_2", -12, high=5000)], sec=.7),
    "gun_grandad": lambda: gun(*([r(f"mag357_{i}", 0), r(f"sw_{1 + i % 2}", -5), r("eagle_1", -6, .012, low=60)] for i in (1, 2, 4, 6)), sec=1.5),
    "gun_chatterbox": lambda: thumped(r("ppq_1"), r("ppq_2"), r("ppq_3"), sec=.42, deep=-11),
    "gun_bank_shot": lambda: gun(*([r(f"bersa_{i}"), r(f"acp_{i}", -6)] for i in (1, 2)), sec=.8),
    "gun_sewing_machine": lambda: gun(*([r(f"gustav_{i}"), r(f"acp_{1 + i % 2}", -6, high=6000, pitch=.95)] for i in (1, 2, 3)), sec=.42),
    "gun_stapler": lambda: thumped(r("ppsh_1"), r("ppsh_2"), r("ppsh_3"), r("ppsh_4"), works=r("clk14", -12, .03), sec=.42, deep=-13),
    "gun_foreman": lambda: gun(*([r(f"ak_{i}"), r(f"scar_{1 + i % 3}", -4)] for i in (1, 2, 3, 4)), sec=.65),
    "gun_hopscotch": lambda: thumped(r("ar_1"), r("ar_2"), r("ar_1", pitch=1.03), sec=.60),
    "gun_jackhammer": lambda: gun(*([r(f"sks_{i}"), r(f"scar_{1 + i % 3}", -3, pitch=.92)] for i in (1, 2, 3, 4)), sec=.85),
    "gun_pipe_dream": lambda: gun(*([r(f"nova_{i}"), r("eagle_1", -5, .006, pitch=.86), r("win405_1", -12, .01, high=3000)] for i in (1, 2)), sec=1.5),
    "gun_terrible_twins": lambda: gun(*([r(f"daly_{i}"), r(f"mossberg_{i}", -3, .018), r("eagle_1", -5, .01, pitch=.8), r("win405_1", -8, .02, high=3000)] for i in (1, 2)), sec=1.8),
    "gun_long_goodbye": lambda: gun(*([r(f"mosin_{i}", -4), r(f"far_{i}", 0), r("win405_1", -10, .004)] for i in (1, 2, 3)), sec=2.8),
    "gun_woodpecker": lambda: gun(*([r(f"savage_{i}"), r(f"far_{i + 1}", -4, sec=1.5), r(f"scar_{i}", -6)] for i in (1, 2)), sec=1.3),
    "gun_special_delivery": lambda: [press(mix(r(f"rpg_{i}"), r("woosh_1", -6, .1, low=300)), 2) for i in (1, 2, 3)],
    "gun_pinball": lambda: gun(*([r(f"acp_{i}", 0, pitch=.7, high=3000), r(f"rpg_{i}", -4, pitch=1.3, sec=.9, fade=.8)] for i in (1, 2)), works=r("clk18", -16, .05), sec=.9),
    "gun_coffee_grinder": lambda: thumped(r("marlin_1"), r("marlin_2"), r("w1894_1"), r("w1894_2"), works=r("clk21", -14, .02), sec=.34, push=6, deep=-8),
    "gun_spin_up": lambda: [mix(r("loops_machine_10", 0, pitch=(.35, 1.0), high=3200, sec=.9, rise=.25, fade=.25), r("clk21", -6, high=3000))],
    "gun_kettle": lambda: gun(*([r(f"mossberg_{i}"), r("eagle_1", -6, .005, pitch=.9), r(f"steam_{i}", -12, .03, high=9000)] for i in (1, 2)), sec=1.2),
    "gun_charge": lambda: [mix(r("gas__0", 0, high=5500, sec=1.0, rise=.95, fade=.03), r("loops_water_boiling", -3, high=1500, sec=1.0, rise=.8, fade=.03))],
    "gun_disc_jockey": lambda: gun(*([r(f"acp_{i}", -2), r(f"m1911_{i}", -5, high=4000), r(f"sword_*sword.{3 * i}", -12, .01, high=6000)] for i in (1, 2)), sec=.7),
    "gun_bubble_trouble": lambda: [mix(r("water_bubble_02", 0, pitch=p, high=3000, sec=.22), r("sfx2_air_03", -9, high=3000, sec=.15)) for p in (1, .9, 1.1)],
    "gun_bubble_pop": lambda: [r("water_splash_14", 0, high=5000, pitch=1.2, sec=.14), r("water_splash_14", 0, high=5000, pitch=1.35, sec=.14)],
    "gun_captains_hook": lambda: gun(*([r("eagle_1", 0, pitch=p), r("chain_1", -10, .07), r("rpg_chain_03", -12, .12)] for p in (1, .96)), sec=1.1),
    "gun_wet_kipper": lambda: [mix(r("swosh_16", -7, high=2500), r(a, 0, .07)) for a in ("towel_04", "towel_33")],
    "pistol_shot": lambda: gun(*([r(f"m1911_{i}"), r(f"acp_{i}", -4)] for i in (1, 2)), sec=.9),
    "sniper_shot": lambda: gun(*([r("sauer_1", 0, pitch=p), r(f"tikka_{1 + i % 2}", -6), r(f"far_{i}", -3, pitch=p), r("win405_1", -9, .003)] for i, p in ((1, 1), (2, .97), (3, 1.02))), sec=2.4),
    "gun_blast": lambda: [cave(press(mix(r("nade_b1", 0, pitch=p), r("boom_1", -4, pitch=p), r("rubble_1", -16, .25)), 2), .12, .9) for p in (1, .93, 1.05)],
    "gun_blast_small": lambda: [cave(press(squeeze(r("nade_a1", 0, pitch=p), ratio=1.8), 2), .1) for p in (1, 1.08, .94)],
    "gun_bounce": lambda: [r("breaking_rock_falling_07", 0, high=4500, sec=.16), r("rpg_wood_05", 0, high=3000, sec=.16)],
    "gun_thunk": lambda: [mix(r("breaking_wood_hit_03", 0, high=2600), r("metalwood_wood_cracking_02", -9, high=5000)), mix(r("breaking_wood_hit_01", 0, high=2600), r("metalwood_wood_cracking_04", -9, high=5000))],

    # ---------- Looking after them ----------
    "gun_reload": lambda: [mix(r("snick1", 0), r("owlish_blanket-movement-6", -12, .15, sec=.5), r("clk4", 0, .60), r("clk16", 0, .86))],
    "gun_shell": lambda: [r("reload_Subsequent Shells", 0, sec=.4), r("reload_First Shell", 0, sec=.4)],
    "gun_break": lambda: [mix(r("clk17", 0), r("metalwood_metal_open_01", -6, .03, high=4500, sec=.3), r("rpg_item_coins_01", -12, .22, high=6500), r("reload_Shell in Chamber", -2, .74, sec=.3), r("reload_Shell in Chamber", -3, .90, pitch=1.05, sec=.3), r("metalwood_metal_close_01", 0, 1.28, high=5000, sec=.35))],
    "gun_hopper": lambda: [mix(r("rpg_item_wood_01", 0, sec=.5), r("rpg_stones_01", -4, .22, high=5000), r("rpg_item_wood_01", -2, .45, pitch=1.1, sec=.4), r("clk4", 0, .95))],
    "gun_pour": lambda: [mix(r("water_splash_02", 0, high=3500), r("water_bubble_01", -3, .35), r("water_bubble_03", -7, .6, high=3500), r("clk12", -2, 1.02))],
    "gun_rocket_in": lambda: [mix(r("owlish_scrape1", -6, high=3000, sec=.3), r("sfx1_metal_04", 0, .24, high=2600, sec=.3), r("clk18", -4, .26))],
    "gun_pump": lambda: [r("reload_Rack", 0, sec=.6)],
    "gun_bolt": lambda: [mix(r("clk2", 0), r("clk16", 0, .34, pitch=.95), r("owlish_scrape1", -17, .10, low=800, sec=.2))],
    "gun_mag_out": lambda: [mix(r("clk3", 0), r("owlish_scrape1", -17, .04, low=700, sec=.14))],
    "gun_mag_in": lambda: [mix(r("owlish_scrape1", -17, low=700, sec=.07), r("clk4", 0, .05))],
    "gun_slap": lambda: [mix(r("towel_25", -5, high=2600, sec=.12), r("clk18", 0, .01))],
    "gun_twirl": lambda: [mix(r("swosh_12", 0, high=2500), r("owlish_blanket-movement-6", -6, .12, sec=.3), r("towel_29", -4, .42, high=1800, sec=.1))],
    "gun_ratchet": lambda: [clicks(*((21, .5 * (i / 11) ** 1.5, -i * .5, 1 + .02 * (i % 3)) for i in range(12)))],
    "gun_snap": lambda: [r("snick3", 0), r("snick2", 0)],
    "gun_cases": lambda: [r("rpg_item_coins_01", 0, high=6500)],
    "gun_steam": lambda: [r("steam_1", 0, high=9000, fade=.8), r("steam_3", 0, high=9000, fade=.8)],
    "gun_scratch": lambda: [r("zipper_zipper-1", 0, low=300, high=4500, sec=.25)],
    "gun_dry": lambda: [r("clk8", 0, high=7000, sec=.1)],
}


def breeze():
    s = filtered(load("breeze"), 110, 900)
    return looped(mix(s / np.abs(s).max(), .5 * filtered(load("loops_noise_03")[:len(s)], 200, 900)), 1.2)


def loudness(s):
    """The loudest 50 ms, in dB."""
    n = int(RATE * .05)
    return 10 * np.log10(np.convolve(np.pad(s, (0, n)) ** 2, np.ones(n) / n, "valid").max() + 1e-12)


def main(only):
    os.makedirs(UNITY, exist_ok=True)
    for name, make in SOUNDS.items():
        if only and name not in only:
            continue
        takes = make()
        loops = name == "wind" or name.startswith("loop_")
        loud = []
        for i, s in enumerate(takes):
            s = s - s.mean()
            s = s / np.abs(s).max() * .89
            if loops:
                s *= 10 ** ((-12 - loudness(s)) / 20)
            loud.append(loudness(s))
            takes[i] = s
        level = min(loud)
        for i, s in enumerate(takes, 1):
            s = s * 10 ** ((level - loud[i - 1]) / 20)   # every take as loud as the others
            if not loops:
                s[-200:] *= np.linspace(1, 0, 200)
            with wave.open(os.path.join(UNITY, name + (f"-{i}" if i > 1 else "") + ".wav"), "wb") as f:
                f.setnchannels(1)
                f.setsampwidth(2)
                f.setframerate(RATE)
                f.writeframes((s * 32767).astype("<i2").tobytes())
        for old in glob.glob(os.path.join(UNITY, name + "-*.wav")):   # from when there were more
            if int(old[:-4].rsplit("-", 1)[1]) > len(takes):
                os.remove(old)
        print(f"{name:22} {len(takes)} x {max(map(len, takes)) / RATE:.2f} s  {level:6.1f} dB")


if __name__ == "__main__":
    if sys.argv[1:2] == ["--collect"]:
        collect(sys.argv[2])
    else:
        main(sys.argv[1:])
