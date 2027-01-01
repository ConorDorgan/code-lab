"""Synthesises placeholder sound effects as 44.1 kHz mono WAV files."""
import os
import wave

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sounds")
UNITY = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets", "sounds")  # the menu sounds, which only the Unity game has
rng = np.random.default_rng(1)


def t(sec):
    return np.arange(int(RATE * sec)) / RATE


def sweep(f0, f1, sec, shape="sine", curve=1.0):
    x = t(sec)
    f = f0 + (f1 - f0) * (x / sec) ** curve
    phase = 2 * np.pi * np.cumsum(f) / RATE
    if shape == "square":
        return np.tanh(3 * np.sin(phase))
    if shape == "triangle":
        return 2 / np.pi * np.arcsin(np.sin(phase))
    return np.sin(phase)


def env(sig, attack=.005, decay=6.0):
    x = np.arange(len(sig)) / len(sig)
    a = np.minimum(1, np.arange(len(sig)) / (RATE * attack))
    release = np.minimum(1, np.arange(len(sig))[::-1] / (RATE * .01))
    return sig * a * release * np.exp(-decay * x)


def noise(sec, cutoff):
    """White noise through a simple FFT low-pass."""
    n = rng.normal(size=int(RATE * sec))
    f = np.fft.rfft(n)
    f *= 1 / (1 + (np.fft.rfftfreq(len(n), 1 / RATE) / cutoff) ** 4)
    n = np.fft.irfft(f, len(n))
    return n / np.abs(n).max()


def seq(notes, sec, gap, shape="triangle", decay=5):
    out = np.zeros(int(RATE * (gap * (len(notes) - 1) + sec)) + 1)
    for i, f in enumerate(notes):
        s = env(sweep(f, f, sec, shape) + .3 * sweep(2 * f, 2 * f, sec), decay=decay)
        at = int(RATE * gap * i)
        out[at:at + len(s)] += s
    return out


def mix(*parts):
    out = np.zeros(max(len(p) for p in parts))
    for p in parts:
        out[:len(p)] += p
    return out


def band(sec, low, high):
    """Noise between two frequencies. It joins up with itself, so it can loop."""
    n = int(RATE * sec)
    f = np.fft.rfftfreq(n, 1 / RATE)
    shape = 1 / (1 + (f / high) ** 4) * (f / low) ** 4 / (1 + (f / low) ** 4)
    out = np.fft.irfft(np.fft.rfft(rng.normal(size=n)) * shape, n)
    return out / np.abs(out).max()


def voice(f0, f1, sec, formants, rough=0.0):
    """A buzzy throat sound shaped by mouth resonances, for barks and grunts."""
    x = t(sec)
    phase = 2 * np.pi * np.cumsum(f0 + (f1 - f0) * x / sec) / RATE
    s = sum(np.sin(k * phase) / k for k in range(1, 24)) + rough * rng.normal(size=len(x))
    f = np.fft.rfftfreq(len(s), 1 / RATE)
    gain = .12 / (1 + (f / 3500) ** 4) + sum(a * np.exp(-((f - c) / w) ** 2) for c, w, a in formants)
    s = np.fft.irfft(np.fft.rfft(s) * gain, len(s))
    return s / np.abs(s).max()


def cackle(notes, gap):
    """Hee-hee-hee. notes are pitches, and no two are quite alike."""
    out = np.zeros(int(RATE * (gap * len(notes) + .22)))
    at = 0.0
    for f in notes:
        f, sec = f * rng.uniform(.96, 1.05), gap * rng.uniform(.62, .80)
        breath = env(band(.05, 1500, 5000), .01, 4) * .25
        ha = env(voice(f * 1.12, f * .82, sec, ((780, 260, 1), (1750, 420, .8), (2900, 500, .35)), .10), .012, 2.2)
        s, i = mix(breath, after(.018, ha)) * rng.uniform(.75, 1), int(RATE * at)
        out[i:i + len(s)] += s
        at += gap * rng.uniform(.92, 1.08)
    return out[:int(RATE * (at + .08))]


def after(delay, sig):
    return np.concatenate([np.zeros(int(RATE * delay)), sig])


def chirps(times, make):
    return mix(*(after(d, make(i)) for i, d in enumerate(times)))


def swell(sig, power=1.5):
    """Grow from nothing to full, with a short release."""
    x = np.arange(len(sig)) / len(sig)
    return sig * x ** power * np.minimum(1, (1 - x) / .06)


def glass(sec, count, low, high):
    x = t(sec)
    return sum(env(np.sin(2 * np.pi * f * x), .001, d) * a for f, d, a in
               zip(rng.uniform(low, high, count), rng.uniform(6, 16, count), rng.uniform(.3, 1, count))) / count ** .5


SOUNDS = {
    "jump": lambda: env(sweep(280, 720, .20, "triangle", .6), decay=3),
    "air_jump": lambda: env(sweep(420, 1150, .22, "triangle", .6), decay=3),
    "land": lambda: mix(env(noise(.14, 700), decay=7), env(sweep(150, 60, .14), decay=6)),
    "footstep_1": lambda: env(noise(.07, 1100), decay=8),
    "footstep_2": lambda: env(noise(.07, 850), decay=8),
    "shove_whoosh": lambda: env(noise(.24, 2400), attack=.07, decay=4),
    "shove_hit": lambda: mix(env(sweep(320, 70, .24, "square"), decay=6) * .7, env(noise(.12, 3000), decay=8)),
    "dive": lambda: mix(env(noise(.30, 1800), attack=.05, decay=4), env(sweep(520, 260, .30, "triangle"), decay=4) * .6),
    "belly_slide": lambda: env(noise(.65, 1300) * (.75 + .25 * np.sin(2 * np.pi * 22 * t(.65))), attack=.02, decay=3),
    "ledge_grab": lambda: mix(env(noise(.09, 1500), decay=7), env(sweep(240, 330, .16, "triangle"), decay=5)),
    "stumble": lambda: env(sweep(700, 180, .50, "triangle") * (1 + .4 * np.sin(2 * np.pi * 14 * t(.50))), decay=2),
    "fall": lambda: env(sweep(1100, 160, .90, "sine", .8), decay=1.5),
    "respawn": lambda: seq([392, 523, 784], .20, .07),
    "pickup": lambda: seq([784, 1047, 1568], .16, .055),
    "freeze": lambda: seq([2093, 1760, 2349, 1568], .28, .045, "sine", 4),
    "bow_shoot": lambda: mix(env(sweep(520, 130, .22, "triangle"), decay=7), env(noise(.22, 2500), decay=9) * .5),
    "arrow_hit": lambda: mix(env(sweep(700, 180, .16), decay=6), env(noise(.16, 1200), decay=14) * .6),
    "checkpoint": lambda: seq([659, 988], .30, .10),
    "countdown": lambda: env(sweep(440, 440, .28, "square"), decay=4),
    "go": lambda: env(sweep(880, 880, .65, "square"), decay=3),
    "finish": lambda: seq([523, 659, 784, 1047, 784, 1047], .38, .11, decay=4),
    "upgrade_hover": lambda: env(sweep(900, 960, .05), decay=4),
    "upgrade_pick": lambda: seq([523, 784, 1047, 1319], .30, .06),
    "hammer_swing": lambda: env(noise(.55, 500), attack=.25, decay=2.5),
    "platform_crumble": lambda: env(noise(.60, 900) * (.5 + .5 * (noise(.60, 28) > 0)), decay=3),
    # New sounds go at the end, so the noise in the older ones stays the same.
    "dog_bark": lambda: np.tanh(2.2 * env(voice(430, 230, .26, ((620, 260, 1), (1350, 350, .6)), .5), .008, 4.5)),
    "dog_bite": lambda: mix(env(band(.05, 900, 5000), .001, 7), after(.045, env(voice(150, 95, .24, ((420, 200, 1), (1100, 300, .5)), .9), .004, 4)),
                            env(sweep(420, 110, .10), .001, 6) * .8),
    "hurt": lambda: env(voice(310, 165, .30, ((520, 200, 1), (950, 260, .6)), .12), .012, 3.2),
    "pistol_shot": lambda: mix(env(noise(.26, 5200), .001, 13), env(sweep(880, 110, .20, "square", .5), .001, 9) * .7),
    "sniper_shot": lambda: mix(env(noise(.95, 4200), .001, 22) * 1.2, env(sweep(420, 48, .45, "square", .4), .001, 6) * .8, env(noise(.95, 420), .01, 5) * .55,
                               after(.19, env(noise(.60, 1500), .004, 10)) * .28),
    "spear_throw": lambda: mix(env(band(.34, 500, 2600), .09, 4), env(sweep(300, 620, .30, "triangle"), .05, 5) * .25),
    "spear_hit": lambda: mix(env(sweep(260, 75, .22, "square"), .001, 7), env(noise(.08, 3500), .001, 9) * .7,
                             env(np.sin(2 * np.pi * 47 * t(.40)) * sweep(520, 500, .40), .002, 5) * .35),
    "rope_pull": lambda: mix(chirps([.62 * (i / 15) ** .8 for i in range(16)], lambda i: env(band(.035, 700 + 60 * i, 2600 + 120 * i), .001, 6)) * .8,
                             env(sweep(170, 520, .70, "triangle"), .05, 1) * .5),
    "empty_click": lambda: mix(env(band(.03, 1800, 6500), .0005, 9), after(.032, env(band(.04, 1100, 4200), .0005, 9) * .7), env(sweep(900, 500, .05), .001, 8) * .4),
    "banana_slip": lambda: np.concatenate([env(sweep(480, 1500, .20, "triangle"), .01, .4), env(sweep(1500, 240, .40, "triangle", .7), .004, 1.6)]),
    "drink": lambda: mix(chirps((0, .20, .40), lambda i: env(sweep(170 + 30 * i, 430 + 50 * i, .13, curve=2), .012, 2.5)),
                         after(.64, env(band(.34, 700, 2300), .05, 4)) * .35),
    "heal": lambda: mix(seq([523, 659, 784, 1047], .50, .09, "sine", 4), after(.27, env(sweep(2093, 2093, .55) * (.7 + .3 * np.sin(2 * np.pi * 9 * t(.55))), .02, 5)) * .25),
    "shield_up": lambda: mix(env(sweep(240, 960, .55, "triangle", .7), .02, 1.6), env(sweep(363, 1446, .55, "sine", .7), .04, 1.6) * .6, env(band(.55, 2500, 7000), .25, 2) * .18),
    "shield_break": lambda: mix(env(band(.12, 1500, 8000), .001, 9), glass(.60, 16, 1300, 5200), env(sweep(600, 120, .20, "triangle"), .001, 6) * .6),
    "smoke": lambda: mix(env(noise(.20, 700), .006, 6), env(band(1.00, 900, 5000), .06, 4.5) * .45),
    "swap": lambda: mix(env(sweep(300, 1300, .42, "triangle"), .02, 1.5), env(sweep(1300, 300, .42, "triangle"), .02, 1.5) * .8, after(.38, env(sweep(1568, 1568, .22), .003, 6)) * .7),
    "menu_move": lambda: mix(env(sweep(520, 640, .045, "triangle"), .001, 6), env(band(.02, 2500, 7000), .0005, 9) * .25) * .6,
    "menu_press": lambda: mix(env(sweep(230, 120, .10, "triangle"), .001, 6), env(band(.05, 900, 4200), .0005, 10) * .6, after(.045, env(sweep(700, 880, .09, "triangle"), .002, 5) * .6)),
    "menu_back": lambda: mix(env(sweep(300, 130, .12, "triangle"), .001, 5), env(band(.04, 700, 3000), .0005, 10) * .5),
    "menu_slam": lambda: mix(env(np.tanh(2 * noise(.28, 520)), .001, 8), env(sweep(150, 48, .28, "square", .5), .001, 6) * .8, after(.02, env(band(.20, 2200, 6500), .001, 9) * .25)),
    "menu_tally": lambda: env(sweep(1100, 1180, .035, "triangle"), .001, 5) * .6,
    "thunder": lambda: env(np.tanh(2 * noise(3.0, 230)) * (.45 + .55 * np.abs(noise(3.0, 5))) + .75 * band(3.0, 200, 900) * np.abs(noise(3.0, 9)), .25, 3),
    "lightning_strike": lambda: mix(env(noise(1.4, 9000), .0005, 30) * 1.1, chirps((.03, .07, .12), lambda i: env(band(.09, 1200, 7000), .0005, 8)) * .7,
                                    env(np.tanh(2 * noise(1.4, 420)), .01, 5) * .4),
    "wind": lambda: band(4.0, 180, 700) * (.62 + .30 * np.sin(2 * np.pi * t(4.0) / 4) + .08 * np.sin(2 * np.pi * 3 * t(4.0) / 4)),
    "meteor_fall": lambda: mix(swell(sweep(1500, 330, 1.5, "sine", 1.3)) * .55, swell(noise(1.5, 800), 2)),
    "meteor_hit": lambda: mix(env(np.tanh(2 * noise(1.1, 420)), .001, 6), env(sweep(170, 38, .50, "square", .5), .001, 5) * .8,
                              chirps((.22, .33, .41, .55, .70), lambda i: env(band(.07, 700, 3200), .001, 8)) * .30),
    "balloon_up": lambda: mix(swell(sweep(330, 1250, .50, "triangle") * (1 + .35 * np.sin(2 * np.pi * 31 * t(.50))), .5) * .7, swell(band(.50, 900, 4000), .6) * .45),
    "balloon_pop": lambda: chirps((0, .09, .17), lambda i: mix(env(noise(.10, 6500), .0005, 10), env(sweep(700 + 130 * i, 180, .08), .0005, 7) * .7)),
    "air_horn": lambda: np.tanh(1.6 * mix(*(env(voice(f, f * .985, .80, ((900, 500, 1), (2000, 700, .8))), .012, .5) for f in (415, 523, 622)))),
    "goblin_appear": lambda: mix(env(sweep(260, 900, .16, "triangle", .6), .004, 3) * .7, after(.12, cackle([620, 740, 880], .13))),
    "goblin_trip": lambda: mix(env(sweep(900, 260, .24, "triangle", .7), .003, 3), after(.17, env(mix(noise(.18, 700), sweep(170, 60, .18)), .002, 6)), after(.10, cackle([700], .16)) * .5),
    "goblin_laugh": lambda: cackle([560, 600, 640, 690, 640, 600, 760, 720, 680, 640, 600, 560, 820, 700, 600], .150),
    "goblin_laugh_2": lambda: cackle([480, 720, 700, 660, 480, 760, 730, 690, 500, 800, 860, 900, 700, 560], .165),
    "goblin_laugh_3": lambda: cackle([900, 860, 820, 780, 740, 700, 660, 620, 580, 540, 640, 760, 900, 640, 520, 440], .140),
    "goblin_angry": lambda: chirps((0, .20, .38), lambda i: env(voice(300 - 25 * i, 210 - 20 * i, .16, ((520, 200, 1), (1300, 300, .6)), .5), .008, 3)),
    "goblin_squeal": lambda: env(voice(820, 1500, .42, ((1300, 500, 1), (2600, 700, .7)), .05) * (1 + .3 * np.sin(2 * np.pi * 24 * t(.42))), .01, 1.8),
    # Wood creaking as it bends, quicker and higher the further it goes.
    "bow_draw": lambda: mix(chirps([.70 * (i / 20) ** .85 for i in range(21)], lambda i: env(band(.045, 320 + 26 * i, 1500 + 70 * i), .002, 6) * (.55 + .03 * i)),
                            swell(sweep(95, 190, .74, "triangle"), 1.4) * .35, swell(band(.74, 300, 1400), 1.2) * .25),
    "spear_wind": lambda: mix(swell(band(.34, 250, 1500), .8) * .8, swell(sweep(150, 300, .34), .8) * .25),
    # The big pick-ups.
    "storm_mark": lambda: swell(mix(band(.80, 1800, 7000) * (.4 + .6 * (noise(.80, 60) > 0)), sweep(180, 620, .80, "triangle") * .5), 1.8),
    "chicken_launch": lambda: mix(chirps((0, .13, .24), lambda i: env(voice(620 + 130 * i, 480 + 60 * i, .11, ((1100, 350, 1), (2300, 500, .8)), .15), .005, 3)), after(.30, env(voice(640, 1050, .50, ((1200, 400, 1), (2500, 600, .9)), .2), .02, 1.2)),
                                  after(.10, env(band(1.0, 300, 2600), .15, 3)) * .6),
    "chicken_dive": lambda: mix(env(voice(1150, 700, .85, ((1400, 450, 1), (2700, 600, .9)), .25) * (1 + .35 * np.sin(2 * np.pi * 17 * t(.85))), .02, .6), swell(sweep(1900, 500, .85, "triangle"), .8) * .35),
    "chicken_bat": lambda: mix(env(np.tanh(2 * noise(.14, 1800)), .001, 8), env(sweep(240, 90, .22, "square"), .001, 7) * .7, after(.05, env(voice(900, 1700, .40, ((1500, 500, 1), (2800, 700, .8)), .2), .01, 2)) * .8),
    "potato_stick": lambda: mix(env(sweep(160, 520, .12, "triangle"), .003, 4), env(band(.10, 400, 1800), .002, 7) * .7, after(.12, env(band(.40, 2500, 8000), .03, 4)) * .35),
    "potato_tick": lambda: mix(env(sweep(1350, 1300, .07, "triangle"), .001, 6), env(band(.03, 1800, 6500), .0005, 9) * .4),
    "potato_fizzle": lambda: mix(env(band(.70, 1800, 8000) * (.5 + .5 * np.abs(noise(.70, 12))), .005, 4), env(sweep(520, 130, .45, "triangle"), .01, 3) * .5),
    "wave_start": lambda: mix(env(np.tanh(2.5 * noise(2.2, 130)), .03, 2.5), env(sweep(120, 34, .60, "square", .5), .001, 4) * .8, swell(band(2.2, 90, 420), .4) * .5),
    "power_boom": lambda: mix(env(np.tanh(2.5 * noise(1.5, 700)), .001, 7), env(sweep(190, 30, .80, "square", .4), .001, 5) * .9, env(noise(.20, 6000), .0005, 12) * .7,
                              chirps((.25, .38, .52, .66, .85), lambda i: env(band(.06, 600, 2800), .001, 8)) * .22),
    "rocket_launch": lambda: mix(env(band(2.6, 120, 1500) * (.8 + .2 * np.abs(noise(2.6, 20))), .08, 1.6), swell(sweep(260, 1500, .90, "triangle"), .6) * .3, env(np.tanh(2 * noise(.35, 500)), .002, 6) * .8),
    "trick_spring": lambda: mix(env(sweep(180, 900, .34, "triangle") * (1 + .6 * np.sin(2 * np.pi * 27 * t(.34))), .003, 2.5), after(.05, env(np.tanh(2 * noise(.16, 1500)), .001, 8)) * .9, env(sweep(320, 70, .22, "square"), .001, 6) * .5),
    "mirror_up": lambda: mix(seq([1319, 1760, 2637], .55, .08, "sine", 5), glass(.70, 10, 2600, 6500) * .25),
    "mirror_back": lambda: mix(glass(.80, 14, 1800, 6000) * .6, env(sweep(2400, 500, .30, "triangle"), .002, 3) * .6, after(.16, env(sweep(500, 2400, .36, "triangle"), .005, 3)) * .6),
    # The obstacles.
    "boing": lambda: env(sweep(190, 620, .42, "triangle", .6) * (1 + .5 * np.sin(2 * np.pi * 19 * t(.42))), .004, 2.6),
    "glass_break": lambda: mix(env(band(.10, 2000, 9000), .0005, 9), glass(.90, 24, 1800, 7500), env(noise(.12, 900), .001, 8) * .5),
    "trap_burn": lambda: mix(env(band(.55, 900, 6500) * (.5 + .5 * np.abs(noise(.55, 30))), .004, 4), env(sweep(420, 120, .25, "triangle"), .002, 5) * .5),
    "trap_stomp": lambda: mix(env(np.tanh(2.5 * noise(.45, 380)), .001, 9), env(sweep(130, 36, .40, "square", .5), .001, 6) * .8, env(band(.06, 1500, 6000), .0005, 10) * .35),
    "trap_cannon": lambda: mix(env(np.tanh(2.2 * noise(.60, 650)), .001, 8), env(sweep(210, 45, .40, "triangle", .5), .001, 6) * .9),
    "trap_ram": lambda: mix(env(band(.22, 300, 2200), .03, 6), env(sweep(90, 330, .20, "triangle"), .004, 4) * .6, after(.13, env(sweep(190, 60, .16, "square"), .001, 7)) * .6),
    "trap_geyser": lambda: mix(swell(band(1.1, 120, 1300) * (.7 + .3 * np.abs(noise(1.1, 18))), .5), env(np.tanh(2 * noise(1.1, 220)), .02, 5) * .7),
    "trap_flame": lambda: env(band(.90, 250, 2600) * (.7 + .3 * np.abs(noise(.90, 25))), .06, 3),
    "trap_spikes": lambda: mix(env(band(.05, 2500, 9000), .0005, 9), env(sweep(1900, 2600, .16), .002, 6) * .4, env(sweep(2890, 3500, .12), .002, 7) * .25),
    "trap_saw": lambda: swell(mix(band(.80, 1200, 5200) * .6, sweep(620, 700, .80, "square") * .25, sweep(1233, 1400, .80) * .2), .8),
}

UNITY_ONLY = {"storm_mark", "chicken_launch", "chicken_dive", "chicken_bat", "potato_stick", "potato_tick", "potato_fizzle", "wave_start", "power_boom", "rocket_launch", "trick_spring", "mirror_up", "mirror_back", "boing", "glass_break", "trap_burn", "trap_stomp", "trap_cannon", "trap_ram", "trap_geyser", "trap_flame", "trap_spikes", "trap_saw"}
ELSEWHERE = {"pistol_shot", "sniper_shot"}  # gun_sounds.py makes the real ones; these only keep the noise in the later ones the same
QUIET = {"menu_move": .45, "menu_tally": .45, "menu_press": .8, "menu_back": .8, "menu_slam": .8}  # heard often, so softer than the rest

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name, make in SOUNDS.items():
        s = make()
        if name in ELSEWHERE:
            continue
        s = s / np.abs(s).max() * .8 * QUIET.get(name, 1)
        with wave.open(os.path.join(UNITY if name in QUIET or name in UNITY_ONLY else OUT, name + ".wav"), "wb") as f:
            f.setnchannels(1)
            f.setsampwidth(2)
            f.setframerate(RATE)
            f.writeframes((s * 32767).astype("<i2").tobytes())
        print(f"{name}: {len(s) / RATE:.2f}s")
