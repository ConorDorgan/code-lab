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
    with open(os.path.join(KEPT, "CREDITS.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write("# Where the recordings come from\n\nAll of them are CC0: public domain, free to use and share, with no credit asked for. Thank you to everyone who made them.\n"
                "`art/scripts/recordings.py` cuts them and makes the game's sounds from them.\n\n")
        for pack, page in sorted(PACKS.items(), key=lambda p: p[1]):
            f.write(f"- [{page}](https://opengameart.org/content/{page})\n")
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


def gun(*shots, works=None, sec=None, push=5, deep=-7, wet=.16, echo=.7):
    """One take for each shot. Under it is the thump of something bigger going off, which a microphone beside a gun loses and a chest doesn't."""
    takes = []
    for i, shot in enumerate(shots):
        parts = list(shot) if isinstance(shot, (list, tuple)) else [shot]
        if deep is not None:
            parts.append(r("expl_2", deep, high=170, pitch=.95 + .05 * i, sec=min(.35, sec or .35)))
        if works is not None:
            parts.append(works)
        s = cave(press(mix(*parts), push), wet, echo)
        if sec:
            s = s[:int(sec * RATE)]
            n = int(len(s) * .55)
            s[-n:] *= np.cos(np.linspace(0, np.pi / 2, n)) ** 2
        takes.append(s)
    return takes


def every(names, make):
    return [make(n) for n in names]


def step(foot, heel, i):
    """A boot on rock: the sole and its grit, with a body's weight behind it."""
    return cave(mix(r(f"fantozzi_Stone{foot}", 0, high=6500, sec=.30), r(f"owlish_{heel}", -5, high=420, sec=.14), r(f"snow_{('01', '04', '07', '10')[i % 4]}", -17, low=900, high=5000, sec=.16)), .13, .4)


def clicks(*those):
    return mix(*(r(f"clk{n}", db, at, pitch) for n, at, db, pitch in those))


FEET = (("L1", "step2"), ("R1", "step3"), ("L2", "step4"), ("R2", "step2"), ("L3", "step3"), ("R3", "step4"))

SOUNDS = {
    # ---------- Moving about ----------
    "footstep": lambda: [step(f, h, i) for i, (f, h) in enumerate(FEET)],
    "land": lambda: [cave(mix(step(a, h, i), r(f"fantozzi_Stone{b}", -3, .025, high=5000), r("owlish_hit", -2, high=300), r("owlish_blanket-movement-6", -16, .03, sec=.35)), .12) for i, (a, b, h) in enumerate((("L1", "R2", "step2"), ("R3", "L2", "step4"), ("L3", "R1", "step3")))],
    "dive": lambda: [mix(r("owlish_blanket-movement-2", 0, skip=.0, sec=.5), r("swosh_15", -6, high=2500))],
    "belly_slide": lambda: [cave(mix(r("owlish_scrape2", 0, high=3200, sec=.75, fade=.6), r("snow_04", -12, high=4000, sec=.3), r("owlish_blanket-movement-2", -8, sec=.5))), cave(mix(r("owlish_scrape1", 0, high=3000, pitch=.85, fade=.6), r("snow_07", -12, high=4000, sec=.3)))],
    "ledge_grab": lambda: [mix(r("towel_25", 0, high=1900, sec=.14), r("owlish_step3", -4, high=500), r("sfx2_stones_01", -20, .03)), mix(r("towel_29", 0, high=1900, sec=.14), r("owlish_step2", -4, high=500), r("sfx2_stones_03", -20, .03))],
    "stumble": lambda: [cave(r("owlish_stumble", 0, high=5000))],
    # Going down: weight and cloth, and that's all.
    "body_fall": lambda: [cave(mix(r("owlish_hit", 0, high=500), r("punches_33", -5, high=900, sec=.22), r("owlish_blanket-movement-4", -8, sec=.6), r("owlish_toasterstep2", -7, .17, high=900, sec=.3)), .14),
                          cave(mix(r("owlish_fruit2", 0, high=500), r("punches_34", -5, high=900, sec=.22), r("owlish_blanket-movement-6", -8, sec=.6), r("owlish_step4", -5, .21, high=700)), .14)],
    "fall": lambda: [cave(mix(r("owlish_hit", 0, high=420), r("owlish_blanket-movement-4", -9, sec=.6), r("owlish_step4", -7, .19, high=600)), .14)],
    "lava": lambda: [mix(r("water_splash_10", 0, pitch=.6, high=1400), r("rpg_spell_fire_06", -7, .05, high=3800, fade=.7), r("steam_1", -14, .12, high=7000, fade=.8))],

    # ---------- Being hit, and hitting ----------
    "hurt": lambda: [mix(r(a, 0, high=2200, sec=.24), r("owlish_hit", -4, high=260, sec=.16), r("owlish_blanket-movement-6", -15, .02, sec=.3)) for a in ("punches_14", "punches_28", "punches_30")],
    "flesh_hit": lambda: [mix(r(a, 0, high=3000, sec=.13), r(b, -3, high=1100, sec=.12)) for a, b in (("towel_13", "punches_21"), ("towel_14", "punches_22"), ("towel_29", "punches_33"))],
    "shove_hit": lambda: [mix(r(a, 0, high=3200, sec=.28), r("owlish_hit", -5, high=300)) for a in ("punches_19", "punches_15", "punches_20")],
    "shove_whoosh": lambda: [r(a, 0, low=90, high=3600) for a in ("swosh_14", "swosh_18", "swosh_15")],
    "smack_whoosh": lambda: [r(a, 0, low=90, high=3800) for a in ("swosh_16", "swosh_17", "swosh_07")],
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
    "thunder": lambda: [r("sfx2_thunder_01", 0, high=2500)],
    "lightning_strike": lambda: [mix(r("tikka_1", 0, low=300), r("sfx2_thunder_01", -1, skip=.7, sec=2.4, fade=.7), r("expl_1_0", -5, high=500))],
    "meteor_fall": lambda: [mix(r("rocket_launch", 0, skip=1.5, high=1500, sec=1.5, rise=1.3, fade=.06), r("fire1_1", -7, high=3000, sec=1.5, rise=.8, fade=.06))],
    "meteor_hit": lambda: [cave(mix(r("expl_1_0", 0, sec=1.7, fade=.6), r("breaking_rock_breaking_01", -5, .03), r("rpg_stones_03", -12, .25, pitch=.9)), .15)],
    "power_boom": lambda: [cave(press(mix(r("expl_1_0", 0, sec=2.2, fade=.6), r("chunky_*Explosion", -3, high=900, sec=1.8, fade=.7), r("breaking_rock_falling_03", -12, .25)), 4), .15)],
    "rocket_launch": lambda: [mix(r("bang_cannon_02", -3, high=1500), r("rocket_launch", 0, skip=.9, sec=2.4, high=5500, fade=.6))],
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
    "platform_crumble": lambda: [cave(mix(r("breaking_rock_falling_01", 0, high=5000), r("rpg_stones_03", -6, .12, high=4500, sec=.9), r("breaking_hit_02", -3, high=400))), cave(mix(r("breaking_rock_falling_03", 0, high=5000), r("rpg_stones_02", -6, .15, high=4500), r("breaking_hit_02", -3, high=400)))],
    "hammer_swing": lambda: [r("swosh_28", 0, pitch=.62, low=40, high=900, sec=1.2)],
    "glass_break": lambda: [mix(r("breaking_glass_breaking_06", 0), r("breaking_hit_08", -5, high=1200), r("breaking_glass_falling_02", -9, .25)), mix(r("breaking_glass_breaking_04", 0), r("breaking_hit_08", -5, high=1200), r("breaking_glass_falling_02", -9, .22, pitch=.93))],
    "trap_burn": lambda: [mix(r("rpg_spell_fire_07", 0, high=2500), r("rpg_spell_fire_06", -5, high=4500, sec=.7, fade=.6), r("punches_33", -5, high=700, sec=.2))],
    "trap_stomp": lambda: [cave(mix(r("boulder_boulder_drop", 0, high=900), r(a, -5, high=2200), r("breaking_rock_falling_08", -13, .04, high=3500)), .15) for a in ("impact_Stone", "sfx1_slam_02")],
    "trap_cannon": lambda: [cave(mix(r(a, 0, high=1500), r("expl_3", -5, high=600, sec=.5)), .15) for a in ("bang_cannon_02", "bang_cannon_01")],
    "trap_ram": lambda: [cave(mix(r("metalwood_wood_slam_02", 0, high=1700), r("sfx2_air_03", -9, high=2500), r("owlish_hit", -2, high=350))), cave(mix(r("metalwood_wood_slam_04", 0, high=1700), r("sfx2_air_03", -9, high=2500, pitch=.9), r("owlish_hit", -2, high=350)))],
    "trap_geyser": lambda: [mix(r("water_splash_11", 0, pitch=.75, high=2800), r("steam_3", -14, high=5000, fade=.8), r("boulder_boulder_drop", -6, high=300))],
    "trap_flame": lambda: [r("rpg_spell_fire_02", 0, pitch=.72, high=2200, sec=1.2, fade=.6), r("rpg_spell_fire_04", 0, pitch=.75, high=2200, sec=1.2, fade=.6)],
    "trap_spikes": lambda: [mix(r("rpg_blade_02", -8, high=4500), r("metalwood_metal_slam_01", 0, high=1500, sec=.3)), mix(r("rpg_blade_03", -8, high=4500), r("breaking_metal_hit_04", 0, high=1700, sec=.3))],
    "trap_saw": lambda: [r("loops_saw", 0, high=2200, sec=.9, rise=.2, fade=.4)],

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
    "wind": lambda: [None],   # made in loop()

    # ---------- Guns: each is a real one, close up ----------
    "gun_peashooter": lambda: gun(r("ruger_1"), r("ruger_2"), sec=.75, deep=-12),                                                     # Ruger Mark III
    "gun_grandad": lambda: gun(r("sw_1"), r("sw_2"), sec=1.5, push=7, deep=-4),                                                       # Smith & Wesson 642
    "gun_chatterbox": lambda: gun(r("ppq_1"), r("ppq_2"), r("ppq_3"), sec=.42, deep=-11),                                             # Walther PPQ
    "gun_bank_shot": lambda: gun(r("bersa_1", high=6000), r("bersa_2", high=6000), sec=.7, deep=-7),                                  # Bersa
    "gun_sewing_machine": lambda: gun(r("gustav_1"), r("gustav_2"), r("gustav_3"), sec=.40, deep=-11),                                # Carl Gustav M45
    "gun_stapler": lambda: gun(r("ppsh_1"), r("ppsh_2"), r("ppsh_3"), r("ppsh_4"), works=r("clk14", -12, .03), sec=.42, deep=-13),     # PPSh
    "gun_foreman": lambda: gun(r("ak_1"), r("ak_2"), r("ak_3"), r("ak_4"), sec=.62, push=6),                                          # AK-47
    "gun_hopscotch": lambda: gun(r("ar_1"), r("ar_2"), r("ar_1", pitch=1.03), sec=.60, push=5, deep=-9),                              # AR-15
    "gun_jackhammer": lambda: gun(r("sks_1", pitch=.93), r("sks_2", pitch=.93), r("sks_3", pitch=.93), r("sks_4", pitch=.93), sec=.75, push=7, deep=-4),   # SKS
    "gun_pipe_dream": lambda: gun(r("nova_1"), r("nova_2"), sec=1.7, push=7, deep=-3),                                                # Benelli Nova
    "gun_terrible_twins": lambda: gun(*([r(f"daly_{i}"), r(f"mossberg_{i}", -3, .016)] for i in (1, 2)), sec=1.9, push=8, deep=-2),   # Charles Daly, and a Mossberg
    "gun_long_goodbye": lambda: gun(r("mosin_1"), r("mosin_2"), r("mosin_3"), sec=2.7, push=7, deep=-4, wet=.22, echo=1.2),           # Mosin-Nagant
    "gun_woodpecker": lambda: gun(r("savage_1"), r("savage_2"), sec=1.2, push=6, deep=-7),                                            # Savage 10
    "gun_special_delivery": lambda: gun([r("bang_cannon_05", 0, high=4000), r("rocket_launch", -5, .04, skip=1.0, high=5000, sec=1.1, fade=.8)], sec=1.3, deep=-2),
    "gun_pinball": lambda: gun([r("m1911_1", -4, pitch=.7, high=1600), r("bang_cannon_02", 0, high=1500)], [r("m1911_2", -4, pitch=.7, high=1600), r("bang_cannon_02", 0, high=1500, pitch=1.04)], works=r("clk18", -14, .05), sec=.9, deep=-2),
    "gun_coffee_grinder": lambda: gun(r("marlin_1"), r("marlin_2"), r("w1894_1"), r("w1894_2"), works=r("clk21", -14, .02), sec=.34, push=6, deep=-8),   # Marlin 336 and Winchester 1894
    "gun_spin_up": lambda: [mix(r("loops_machine_10", 0, pitch=(.35, 1.0), high=3200, sec=.9, rise=.25, fade=.25), r("clk21", -6, high=3000))],
    "gun_kettle": lambda: gun([r("mossberg_1", 0, high=7000), r("steam_1", -11, .03, high=9000)], [r("mossberg_2", 0, high=7000), r("steam_2", -11, .03, high=9000)], sec=1.2, push=6, deep=-4),
    "gun_charge": lambda: [mix(r("gas__0", 0, high=5500, sec=1.0, rise=.95, fade=.03), r("loops_water_boiling", -3, high=1500, sec=1.0, rise=.8, fade=.03))],
    "gun_disc_jockey": lambda: gun([r("m1911_1", -5, high=2200), r("sword_*sword.3", -9, .01, high=6000)], [r("m1911_2", -5, high=2200), r("sword_*sword.6", -9, .01, high=6000)], sec=.6, deep=-5),
    "gun_bubble_trouble": lambda: [mix(r("water_bubble_02", 0, pitch=p, high=3000, sec=.22), r("sfx2_air_03", -9, high=3000, sec=.15)) for p in (1, .9, 1.1)],
    "gun_bubble_pop": lambda: [r("water_splash_14", 0, high=5000, pitch=1.2, sec=.14), r("water_splash_14", 0, high=5000, pitch=1.35, sec=.14)],
    "gun_captains_hook": lambda: gun([r("m1911_1", -2, high=3000), r("rpg_chain_03", -11, .05, high=6000)], works=r("clk18", -9), sec=1.0, deep=-4),
    "gun_wet_kipper": lambda: [mix(r("swosh_16", -7, high=2500), r(a, 0, .07)) for a in ("towel_04", "towel_33")],
    "pistol_shot": lambda: gun(r("m1911_1"), r("m1911_2"), sec=.9, push=5, deep=-7),                                                  # Colt 1911
    "sniper_shot": lambda: gun(r("tikka_1"), r("tikka_2"), sec=2.2, push=7, deep=-4, wet=.2, echo=1.1),                               # Tikka T3
    "gun_blast": lambda: [cave(press(mix(r("expl_1_0", 0, sec=2.2, fade=.6), r("chunky_*Explosion", -4, high=1200, sec=1.8, fade=.7), r("breaking_rock_falling_01", -14, .22)), 5), .18, .9)],
    "gun_blast_small": lambda: [cave(press(mix(r(a, 0, sec=1.2), r("breaking_rock_breaking_03", -11, .05)), 4), .16) for a in ("expl_s4", "expl_2")],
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


def loop():
    """Wind that joins up with itself: what comes after the end is faded into the beginning."""
    s = filtered(load("breeze"), 110, 900)
    s = mix(s / np.abs(s).max(), .5 * filtered(load("loops_noise_03")[:len(s)], 200, 900))
    over = int(1.2 * RATE)
    k = np.linspace(0, np.pi / 2, over)
    s[:over] = s[:over] * np.sin(k) + s[-over:] * np.cos(k)
    return s[:-over]


def loudness(s):
    """The loudest 50 ms, in dB."""
    n = int(RATE * .05)
    return 10 * np.log10(np.convolve(np.pad(s, (0, n)) ** 2, np.ones(n) / n, "valid").max() + 1e-12)


def main(only):
    os.makedirs(UNITY, exist_ok=True)
    for name, make in SOUNDS.items():
        if only and name not in only:
            continue
        takes = [loop()] if name == "wind" else make()
        loud = []
        for i, s in enumerate(takes):
            s = s - s.mean()
            s = s / np.abs(s).max() * .89
            if name == "wind":
                s *= 10 ** ((-12 - loudness(s)) / 20)
            loud.append(loudness(s))
            takes[i] = s
        level = min(loud)
        for i, s in enumerate(takes, 1):
            s = s * 10 ** ((level - loud[i - 1]) / 20)   # every take as loud as the others
            if name != "wind":
                s[-200:] *= np.linspace(1, 0, 200)
            with wave.open(os.path.join(UNITY, name + (f"-{i}" if i > 1 else "") + ".wav"), "wb") as f:
                f.setnchannels(1)
                f.setsampwidth(2)
                f.setframerate(RATE)
                f.writeframes((s * 32767).astype("<i2").tobytes())
        print(f"{name:22} {len(takes)} x {max(map(len, takes)) / RATE:.2f} s  {level:6.1f} dB")


if __name__ == "__main__":
    if sys.argv[1:2] == ["--collect"]:
        collect(sys.argv[2])
    else:
        main(sys.argv[1:])
