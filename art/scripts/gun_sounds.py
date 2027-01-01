"""The arena's gun sounds, made like the ones in sounds.py. They go straight into the Unity project.

`python gun_sounds.py` makes them all and prints how loud each is. Set how loud they're played in GunSounds.cs.
"""
import os
import sys
import wave

import numpy as np

import sounds
from sounds import RATE, UNITY, after, band, chirps, env, mix, noise, seq, sweep, t, voice


def drive(sig, how=2.0):
    return np.tanh(how * sig)


def thump(f0, f1, sec, decay=6):
    """The punch in the chest."""
    return env(sweep(f0, f1, sec, "sine", .45), .001, decay)


def crack(sec, cutoff, decay):
    return env(noise(sec, cutoff), .0004, decay)


def room(sig, gap=.055, times=3, kept=.30):
    """A few echoes off nearby walls, duller each time."""
    parts, now = [sig], sig
    for i in range(1, times + 1):
        now = np.convolve(now, np.ones(6 * i) / (6 * i), "same") * kept
        parts.append(after(gap * i * (1 + .13 * i), now))
    return mix(*parts)


def tick(f, sec=.03, a=1.0):
    return a * mix(env(sweep(f, f * .7, sec), .0004, 8), env(band(sec, f, f * 3.2), .0004, 9) * .8)


def ding(f, sec, d=5):
    x = t(sec)
    return env(sum(a * np.sin(2 * np.pi * f * k * x) * np.exp(-3 * i * x / sec) for i, (k, a) in enumerate(((1, 1), (2.76, .5), (5.4, .25)))), .0006, d)


def fizz(sec, low, high, rate):
    """Noise that comes and goes quickly, like steam or a motor."""
    x = t(sec)
    return band(sec, low, high) * (.6 + .4 * np.sin(2 * np.pi * rate * x))


SOUNDS = {
    # Pistols
    "gun_peashooter": lambda: mix(env(sweep(1250, 360, .10, "triangle", .5), .0006, 7), crack(.05, 5200, 10) * .55, env(np.sin(2 * np.pi * 620 * t(.06)), .001, 9) * .3),
    "gun_grandad": lambda: room(drive(mix(crack(.42, 3600, 20) * 1.3, thump(210, 42, .42, 6) * 1.2, after(.012, env(band(.20, 900, 4200), .001, 9)) * .5), 1.8), .07, 3, .34),
    "gun_chatterbox": lambda: mix(env(sweep(760, 190, .07, "square", .5), .0005, 8) * .6, crack(.06, 4600, 9) * .8, after(.030, tick(2300, .025, .55))),
    "gun_bank_shot": lambda: mix(env(sweep(190, 620, .13, "sine", .6), .002, 6), env(sweep(980, 240, .08, "triangle"), .001, 8) * .5, crack(.04, 2400, 9) * .35),
    # Small and quick
    "gun_sewing_machine": lambda: mix(tick(1700, .030), after(.026, tick(1050, .032, .8)), thump(260, 120, .05, 7) * .7, crack(.045, 3800, 10) * .5),
    "gun_stapler": lambda: mix(env(band(.05, 700, 5200), .0004, 8), after(.020, tick(3100, .035, .8)), thump(330, 130, .07, 7) * .8, after(.022, ding(2650, .11, 8)) * .18),
    # Rifles
    "gun_foreman": lambda: room(drive(mix(crack(.16, 4300, 13), thump(270, 68, .15, 6), env(sweep(520, 150, .06, "square"), .0005, 8) * .35), 1.7), .05, 2, .22),
    "gun_hopscotch": lambda: room(mix(crack(.12, 6200, 13), env(sweep(1500, 320, .07, "triangle", .5), .0005, 8) * .7, thump(300, 110, .09, 7) * .7), .06, 2, .22),
    "gun_jackhammer": lambda: drive(mix(thump(170, 48, .22, 6) * 1.3, env(noise(.18, 1500), .0008, 9), after(.018, ding(410, .20, 7)) * .45, after(.085, env(fizz(.12, 1800, 6500, 60), .01, 5)) * .22), 1.7),
    # Shotguns
    "gun_pipe_dream": lambda: room(drive(mix(crack(.38, 2700, 14) * 1.2, thump(190, 44, .34, 6), after(.006, ding(255, .32, 6)) * .40), 1.8), .06, 3, .30),
    "gun_terrible_twins": lambda: room(drive(mix(crack(.45, 3300, 13) * 1.25, after(.016, crack(.35, 2100, 12)), thump(150, 34, .45, 5) * 1.35), 2.1), .075, 3, .34),
    # A long way off
    "gun_long_goodbye": lambda: room(mix(drive(mix(crack(.5, 7500, 26) * 1.4, thump(330, 46, .50, 6)), 1.8), after(.10, env(noise(.95, 1300), .02, 5)) * .32), .13, 4, .42),
    "gun_woodpecker": lambda: room(mix(env(np.sin(2 * np.pi * 1180 * t(.05)), .0004, 8) * .8, env(np.sin(2 * np.pi * 590 * t(.09)), .0006, 8) * .7, crack(.20, 5600, 17), thump(280, 90, .12, 7) * .8), .09, 3, .30),
    # Things that go off
    "gun_special_delivery": lambda: mix(thump(130, 60, .20, 6), env(band(.75, 220, 1500), .03, 3.2), env(sweep(240, 520, .60, "triangle"), .05, 4) * .22, crack(.10, 1800, 8) * .6),
    "gun_pinball": lambda: mix(env(sweep(150, 430, .16, "sine", .5), .001, 5), crack(.07, 1500, 8) * .7, after(.03, ding(1320, .34, 6)) * .35, after(.09, ding(1760, .30, 6)) * .25),
    # Heavy
    "gun_coffee_grinder": lambda: mix(thump(240, 90, .06, 6), crack(.055, 3000, 8) * .8, env(band(.05, 300, 1200), .002, 5) * .6),
    "gun_spin_up": lambda: env(mix(sweep(60, 210, .70, "square") * .35, fizz(.70, 500, 2600, 34) * .55, chirps([.70 * (i / 14) ** .7 for i in range(14)], lambda i: tick(700 + 40 * i, .02, .35))), .12, .6),
    # Odd
    "gun_kettle": lambda: mix(env(sweep(2300, 520, .34, "sine", .6), .001, 4) * .6, env(band(.55, 1800, 9000), .002, 5), thump(240, 70, .16, 7) * .9, env(sweep(2330, 540, .30, "triangle", .6), .001, 4) * .3),
    "gun_charge": lambda: (lambda x: mix(sweep(620, 1980, 1.0, "sine", 1.6) * (.75 + .25 * np.sin(2 * np.pi * 13 * x)) * .5, sweep(930, 2970, 1.0, "sine", 1.6) * .16, band(1.0, 1500, 7000) * .22)
                           * (.12 + .88 * (x / 1.0) ** 1.4) * np.minimum(1, (1.0 - x) / .04))(t(1.0)),
    "gun_disc_jockey": lambda: mix(env(band(.20, 500, 3200) * np.sin(2 * np.pi * np.cumsum(260 + 900 * np.sin(np.pi * t(.20) / .20) ** 2) / RATE), .003, 2.4), env(sweep(420, 1150, .20, "triangle", .7), .01, 4) * .5),
    "gun_bubble_trouble": lambda: mix(env(sweep(260, 880, .10, "sine", 1.6), .006, 3), after(.055, env(sweep(420, 1250, .06, "sine", 1.5), .004, 4)) * .5),
    "gun_bubble_pop": lambda: mix(env(sweep(900, 2100, .035), .0004, 5), env(band(.05, 1500, 7000), .0004, 9) * .6),
    "gun_captains_hook": lambda: mix(env(sweep(330, 90, .16, "square", .5), .0008, 7) * .7, env(band(.40, 600, 3000), .02, 5) * .6, after(.02, ding(780, .22, 7)) * .35,
                                     chirps([.10 + .028 * i for i in range(10)], lambda i: tick(1300 - 40 * i, .018, .30))),
    "gun_wet_kipper": lambda: mix(env(band(.17, 400, 1700), .06, 4) * .5, after(.075, mix(env(noise(.11, 2200), .0005, 9), thump(250, 95, .10, 7), env(band(.16, 1500, 5200), .001, 8) * .5))),
    # The rubber chicken: through the air, and then the squeak it's bought for
    "smack_whoosh": lambda: env(band(.20, 350, 2300), .035, 4.5),
    "smack_squeak": lambda: mix(env(noise(.09, 2600), .0005, 9) * .9, thump(260, 90, .10, 7) * .9, after(.018, env(voice(620, 1180, .13, ((1300, 380, 1), (2700, 600, .7)), .05), .006, 2.5)) * .9,
                                after(.16, env(voice(1120, 520, .30, ((1200, 380, 1), (2500, 600, .6)), .10), .02, 3.2)) * .65),
    # And what it can be swapped for
    "smack_sword": lambda: mix(crack(.03, 6500, 9) * .6, ding(1480, .55, 5) * .55, ding(2210, .40, 6) * .35, thump(240, 90, .10, 7) * .8, env(band(.20, 3000, 8000), .004, 7) * .25),
    "smack_bat": lambda: mix(crack(.05, 4200, 11), env(sweep(920, 760, .07, "sine"), .0005, 8) * .9, env(sweep(470, 400, .11, "sine"), .0005, 7) * .7, thump(210, 70, .14, 6)),
    "smack_roller": lambda: mix(env(band(.13, 250, 1900), .002, 6), thump(190, 70, .12, 6) * .8, after(.05, chirps([.022 * i for i in range(6)], lambda i: env(sweep(380 + 110 * (i * 3 % 5), 900 + 120 * (i * 2 % 5), .035, "sine"), .003, 5) * (.5 - .06 * i))),
                                after(.03, env(band(.24, 700, 3400), .02, 5)) * .35),
    "smack_pan": lambda: mix(crack(.03, 5200, 10) * .7, sum(a * env(np.sin(2 * np.pi * f * t(.85)), .0006, d) for f, a, d in ((412, .8, 5), (688, .6, 5), (1115, .55, 6), (1690, .35, 7), (2480, .2, 8))), thump(230, 85, .10, 7) * .8),
    "smack_plunger": lambda: mix(thump(260, 80, .11, 7), env(band(.08, 250, 1400), .001, 7) * .6, after(.11, mix(env(sweep(170, 760, .09, "sine", 1.7), .008, 3) * .9, after(.085, crack(.03, 2600, 10)) * .6))),
    "smack_baguette": lambda: mix(thump(200, 80, .11, 6), chirps((0, .012, .021, .038, .052, .075, .10, .135), lambda i: env(band(.035, 900 + 260 * (i * 3 % 5), 6500), .0004, 9) * (.9 - .08 * i))),
    "smack_guitar": lambda: mix(crack(.05, 3400, 10) * .8, thump(200, 75, .12, 6) * .9, *[after(.006 * i, env(sweep(f * 1.02, f, .75, "triangle"), .001, 4 + .5 * i)) * .32 for i, f in enumerate((110, 165, 196, 277, 311))]),
    "smack_hammer": lambda: mix(env(noise(.05, 2400), .0005, 9) * .5, thump(280, 110, .08, 7) * .7, after(.010, env(sweep(1500, 2350, .07, "triangle"), .004, 3)) * .6, after(.085, env(sweep(2150, 1250, .11, "triangle"), .006, 3)) * .5),
    "smack_lollipop": lambda: mix(tick(1750, .05, .9), thump(240, 90, .10, 7) * .9, after(.018, chirps((0, .02, .034, .06, .09), lambda i: tick(2300 + 330 * (i * 2 % 5), .022, .45 - .06 * i)))),
    # The lasso: once round the head and away, then the rope zips tight and twangs
    "lasso_throw": lambda: mix(env(band(.15, 300, 1500), .06, 3.0) * .55, after(.13, env(band(.34, 500, 3000), .05, 4.0)), after(.15, env(sweep(300, 720, .22, "sine", .7), .05, 4)) * .10),
    "lasso_catch": lambda: mix(env(band(.10, 1400, 5200), .012, 5) * .8, chirps([.012 * i for i in range(7)], lambda i: tick(900 + 130 * i, .016, .35)), after(.085, mix(crack(.05, 3200, 9), thump(230, 85, .13, 7),
                               env(np.sin(2 * np.pi * 38 * t(.26)) * sweep(330, 290, .26, "triangle"), .002, 6) * .35))),
    # Looking after them
    "gun_reload": lambda: mix(tick(900, .05), after(.16, env(band(.09, 500, 2100), .02, 4)) * .35, after(.62, mix(tick(700, .06), thump(210, 110, .07, 7) * .8)), after(.86, tick(1500, .035, .8)), after(.93, tick(1050, .045))),
    "gun_shell": lambda: mix(tick(1250, .03, .7), after(.045, mix(tick(760, .045), thump(260, 150, .05, 7) * .5))),
    "gun_break": lambda: mix(mix(tick(620, .06), thump(190, 110, .08, 6)), after(.18, chirps((0, .06), lambda i: ding(2300 + 420 * i, .12, 8) * .3)), after(.78, chirps((0, .10), lambda i: tick(980, .04, .8))),
                             after(1.30, mix(tick(520, .07), thump(170, 80, .12, 6)))),
    "gun_hopper": lambda: mix(chirps(np.sort(sounds.rng.uniform(0, .85, 34)), lambda i: tick(900 + 90 * (i * 7 % 11), .025, .3 + .05 * (i % 6))), after(.95, mix(tick(640, .05), thump(200, 120, .07, 7) * .7))),
    "gun_pour": lambda: mix(env(fizz(1.0, 380, 1700, 9), .12, 1.6) * .6, chirps(np.linspace(.05, .90, 13), lambda i: env(sweep(300 + 36 * i, 520 + 60 * i, .06), .006, 4) * .45), after(1.02, tick(1100, .04, .8))),
    "gun_rocket_in": lambda: mix(env(band(.26, 350, 1500), .10, 3) * .55, after(.24, mix(thump(180, 80, .14, 6), tick(820, .06)))),
    "gun_pump": lambda: mix(env(band(.09, 700, 3400), .012, 5), tick(820, .04, .8), after(.15, mix(env(band(.08, 600, 2800), .010, 5), tick(600, .05), thump(200, 110, .07, 7) * .6))),
    "gun_bolt": lambda: mix(tick(1450, .035, .7), after(.07, env(band(.12, 900, 3600), .02, 4)) * .5, after(.26, env(band(.09, 900, 3200), .015, 5)) * .5, after(.36, mix(tick(880, .05), thump(230, 130, .06, 7) * .5))),
    "gun_dry": lambda: mix(tick(1900, .022), after(.030, tick(1150, .028, .6))),
    # Where shots end
    "gun_bounce": lambda: mix(env(sweep(210, 520, .11, "sine", .5), .001, 5), env(sweep(900, 420, .04, "triangle"), .0005, 7) * .4),
    "gun_thunk": lambda: mix(thump(300, 120, .08, 7), tick(1200, .04, .6), after(.01, env(np.sin(2 * np.pi * 47 * t(.18)) * sweep(420, 400, .18), .002, 6)) * .3),
    "gun_blast": lambda: mix(drive(mix(crack(1.3, 2300, 12) * 1.1, thump(140, 28, .80, 5) * 1.4, env(noise(1.3, 300), .01, 4)), 2.0), chirps((.24, .33, .45, .58, .74), lambda i: env(band(.08, 500, 2600), .001, 7)) * .22),
    "gun_blast_small": lambda: mix(drive(mix(crack(.75, 3000, 13), thump(190, 40, .45, 5) * 1.2, env(noise(.75, 420), .008, 5) * .8), 1.9), after(.02, ding(1100, .4, 6)) * .10),
}


def loudness(s):
    """The loudest 50 ms, in dB. It matters more for a bang than the whole clip's."""
    n = int(RATE * .05)
    power = np.convolve(np.pad(s, (0, n)) ** 2, np.ones(n) / n, "valid")
    return 10 * np.log10(power.max() + 1e-12)


if __name__ == "__main__":
    for name, make in SOUNDS.items():
        if sys.argv[1:] and name not in sys.argv[1:]:
            continue
        sounds.rng = np.random.default_rng(sum(map(ord, name)))   # so changing one leaves the others alone
        s = make()
        s = s - s.mean()
        s *= .8 / np.abs(s).max()
        s[-200:] *= np.linspace(1, 0, 200)
        with wave.open(os.path.join(UNITY, name + ".wav"), "wb") as f:
            f.setnchannels(1)
            f.setsampwidth(2)
            f.setframerate(RATE)
            f.writeframes((s * 32767).astype("<i2").tobytes())
        print(f"{name:24} {len(s) / RATE:.2f} s  {loudness(s):6.1f} dB")
