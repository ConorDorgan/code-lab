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


def clack(f, sec=.05, a=1.0):
    """Steel on steel: a few notes that don't go together, gone at once, and the scrape that goes with them."""
    x = t(sec)
    ring = sum(w * np.sin(2 * np.pi * f * k * x + 1.7 * k) * np.exp(-x / (sec * d)) for k, w, d in ((1, .7, .16), (1.83, .9, .13), (2.71, .8, .10), (4.16, .6, .07), (5.9, .4, .05)))
    return a * env(ring * .5 + band(sec, f * 1.5, 11000) * np.exp(-x / (sec * .12)), .0002, 2)


def shot(body=.05, low=70, weight=1.0, bright=9000, bite=1.0, tail=.10, echo=.16, push=3.0, works=None, sec=None):
    """A real gun going off: the snap of the bullet, the blast, the thump of it, the gun's own works, and the sound rolling away.
    body: how long the blast lasts, in seconds. low, weight: how deep the thump is, in Hz, and how much of it. bright: the top of the blast, in Hz.
    bite: how much snap. tail, echo: how long it rolls on, in seconds, and how loud. push: how hard it's overdriven, which is what makes it harsh.
    works: what's heard of the gun itself. sec: the whole length; automatic guns need it short, as there are only so many voices."""
    sec = sec or max(.16, body * 3, tail * 4.5)
    x = t(sec)
    snap = band(sec, 2800, 15000) * np.exp(-x / .0035) * 1.6 * bite
    blast = noise(sec, bright) * (np.exp(-x / .009) + .42 * np.exp(-x / body)) * 1.5
    bark = band(sec, 350, 2400) * np.exp(-x / (body * .7)) * 1.1
    pitch = low * (1 + 2.2 * np.exp(-x / .012))
    thud = np.sin(2 * np.pi * np.cumsum(pitch) / RATE + .6) * np.exp(-x / (body * 1.5)) * 1.3 * weight
    bang = np.tanh(push * (snap + blast + bark + thud) + .25) - np.tanh(.25)   # a little lopsided, like air is when it's pushed this hard
    bang *= .22 + .78 * np.exp(-x / (body * .9)) if sec > .25 else .15 + .85 * np.exp(-x / (body * 1.1))   # hits hard and drops away, or it only sounds blown out
    # Rolls away off the walls: the top goes first.
    roll = (band(sec, 120, 700) * np.exp(-x / tail) + .8 * band(sec, 700, 2600) * np.exp(-x / (tail * .6)) + .5 * band(sec, 2600, 8000) * np.exp(-x / (tail * .3))) * np.minimum(1, x / .012)
    slaps = [after(d, np.convolve(bang, np.ones(w) / w, "same") * k) for d, w, k in ((.019, 5, .16), (.043, 11, .11), (.071, 19, .08))] if tail > .06 else []
    out = mix(bang, roll * echo * 2.2, *slaps, *([works] if works is not None else []))[:len(x)]
    return out * np.minimum(1, (sec - x) / (sec * .25))


SOUNDS = {
    # The guns are all toys, but they don't sound like it: every one that fires something hard is a real bang, made by shot(). What makes each
    # odd is the little that's laid over the top.
    # Pistols
    "gun_peashooter": lambda: shot(.030, 125, .7, 10500, 1.1, .065, .15, 2.8, after(.040, clack(2100, .040, .22)), .30),
    "gun_grandad": lambda: shot(.085, 58, 1.35, 8500, 1.2, .24, .24, 4.2, after(.10, clack(900, .07, .16))),
    "gun_chatterbox": lambda: shot(.022, 150, .6, 11500, 1.2, .045, .13, 3.0, after(.026, clack(2600, .030, .26)), .20),
    "gun_bank_shot": lambda: mix(shot(.035, 92, 1.1, 5200, .6, .07, .15, 2.4, None, .32), env(sweep(190, 620, .13, "sine", .6), .002, 6) * .28),
    # Small and quick
    "gun_sewing_machine": lambda: shot(.020, 135, .7, 9500, 1.0, .040, .11, 3.0, mix(after(.022, clack(1700, .030, .34)), after(.046, clack(1150, .030, .22))), .20),
    "gun_stapler": lambda: mix(shot(.022, 120, .8, 7800, 1.1, .045, .12, 2.6, mix(after(.018, clack(2400, .04, .5)), after(.050, clack(1300, .04, .3))), .24), after(.022, ding(2650, .11, 8)) * .08),
    # Rifles
    "gun_foreman": lambda: shot(.042, 82, 1.05, 9500, 1.25, .085, .18, 3.8, after(.048, clack(1500, .045, .20)), .34),
    "gun_hopscotch": lambda: shot(.034, 104, .9, 11500, 1.5, .080, .18, 3.5, after(.036, clack(1900, .040, .20)), .32),
    "gun_jackhammer": lambda: shot(.062, 56, 1.5, 6800, 1.0, .11, .18, 4.6, mix(after(.055, clack(620, .09, .34)), after(.085, fizz(.12, 1800, 6500, 60) * np.exp(-t(.12) / .04)) * .10), .46),
    # Shotguns
    "gun_pipe_dream": lambda: mix(shot(.090, 54, 1.4, 7000, 1.0, .21, .24, 4.6), after(.006, ding(255, .32, 6)) * .10),
    "gun_terrible_twins": lambda: mix(shot(.10, 46, 1.6, 7600, 1.2, .25, .26, 5.2), after(.017, shot(.09, 52, 1.2, 6000, .9, .20, .2, 4.0)) * .55),
    # Long rifles
    "gun_long_goodbye": lambda: mix(shot(.085, 50, 1.4, 12000, 2.0, .36, .28, 4.8, None, 1.7), after(.21, band(1.0, 180, 1300) * np.exp(-t(1.0) / .22) * np.minimum(1, t(1.0) / .03)) * .16),
    "gun_woodpecker": lambda: shot(.046, 84, 1.0, 12500, 1.8, .15, .22, 3.6, after(.060, clack(1750, .05, .20))),
    # Launchers
    "gun_special_delivery": lambda: mix(shot(.070, 52, 1.5, 4800, .6, .16, .22, 3.6), after(.03, env(band(.80, 180, 3800) * (.75 + .25 * np.abs(noise(.80, 45))), .04, 3.6)) * .55),
    "gun_pinball": lambda: mix(shot(.060, 62, 1.7, 3600, .5, .12, .2, 3.0), after(.03, ding(1320, .34, 6)) * .09),
    # Heavy
    "gun_coffee_grinder": lambda: shot(.024, 88, 1.15, 8800, 1.1, .045, .13, 4.2, after(.024, clack(1050, .035, .24)), .20),
    "gun_spin_up": lambda: env(mix(sweep(60, 210, .70, "square") * .35, fizz(.70, 500, 2600, 34) * .55, chirps([.70 * (i / 14) ** .7 for i in range(14)], lambda i: tick(700 + 40 * i, .02, .35))), .12, .6),
    # Odd
    "gun_kettle": lambda: mix(shot(.060, 64, 1.3, 9000, 1.3, .14, .2, 4.0), env(band(.50, 1800, 10000), .002, 5) * .45, env(sweep(2300, 520, .34, "sine", .6), .001, 4) * .14),
    "gun_charge": lambda: (lambda x: mix(sweep(620, 1980, 1.0, "sine", 1.6) * (.75 + .25 * np.sin(2 * np.pi * 13 * x)) * .5, sweep(930, 2970, 1.0, "sine", 1.6) * .16, band(1.0, 1500, 7000) * .22)
                           * (.12 + .88 * (x / 1.0) ** 1.4) * np.minimum(1, (1.0 - x) / .04))(t(1.0)),
    "gun_disc_jockey": lambda: mix(shot(.030, 84, 1.0, 7000, 1.0, .06, .13, 3.0, None, .30), env(band(.20, 900, 5200) * np.sin(2 * np.pi * np.cumsum(260 + 900 * np.sin(np.pi * t(.20) / .20) ** 2) / RATE), .003, 2.6) * .55),
    "gun_bubble_trouble": lambda: mix(env(sweep(260, 880, .10, "sine", 1.6), .006, 3), after(.055, env(sweep(420, 1250, .06, "sine", 1.5), .004, 4)) * .5),
    "gun_bubble_pop": lambda: mix(env(sweep(900, 2100, .035), .0004, 5), env(band(.05, 1500, 7000), .0004, 9) * .6),
    "gun_captains_hook": lambda: mix(shot(.050, 72, 1.3, 5600, .9, .10, .18, 3.4), after(.02, clack(780, .14, .30)), env(band(.40, 600, 3600), .02, 5) * .35, chirps([.10 + .028 * i for i in range(10)], lambda i: clack(1300 - 40 * i, .022, .22))),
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
    "gun_reload": lambda: mix(clack(900, .05), after(.16, env(band(.09, 500, 2100), .02, 4)) * .35, after(.62, mix(clack(700, .06), thump(210, 110, .07, 7) * .8)), after(.86, clack(1500, .035, .8)), after(.93, clack(1050, .045))),
    "gun_shell": lambda: mix(clack(1250, .03, .7), after(.045, mix(clack(760, .045), thump(260, 150, .05, 7) * .5))),
    "gun_break": lambda: mix(mix(clack(620, .06), thump(190, 110, .08, 6)), after(.18, chirps((0, .06), lambda i: ding(2300 + 420 * i, .12, 8) * .3)), after(.78, chirps((0, .10), lambda i: clack(980, .04, .8))),
                             after(1.30, mix(clack(520, .07), thump(170, 80, .12, 6)))),
    "gun_hopper": lambda: mix(chirps(np.sort(sounds.rng.uniform(0, .85, 34)), lambda i: clack(900 + 90 * (i * 7 % 11), .025, .3 + .05 * (i % 6))), after(.95, mix(clack(640, .05), thump(200, 120, .07, 7) * .7))),
    "gun_pour": lambda: mix(env(fizz(1.0, 380, 1700, 9), .12, 1.6) * .6, chirps(np.linspace(.05, .90, 13), lambda i: env(sweep(300 + 36 * i, 520 + 60 * i, .06), .006, 4) * .45), after(1.02, clack(1100, .04, .8))),
    "gun_rocket_in": lambda: mix(env(band(.26, 350, 1500), .10, 3) * .55, after(.24, mix(thump(180, 80, .14, 6), clack(820, .06)))),
    "gun_pump": lambda: mix(env(band(.09, 700, 3400), .012, 5), clack(820, .04, .8), after(.15, mix(env(band(.08, 600, 2800), .010, 5), clack(600, .05), thump(200, 110, .07, 7) * .6))),
    "gun_bolt": lambda: mix(clack(1450, .035, .7), after(.07, env(band(.12, 900, 3600), .02, 4)) * .5, after(.26, env(band(.09, 900, 3200), .015, 5)) * .5, after(.36, mix(clack(880, .05), thump(230, 130, .06, 7) * .5))),
    # One move each, for the reloads in Reload.cs
    "gun_mag_out": lambda: mix(clack(1350, .030, .8), after(.035, env(band(.11, 600, 2600), .015, 4)) * .55, after(.05, thump(150, 90, .05, 7) * .4)),
    "gun_mag_in": lambda: mix(env(band(.07, 500, 2400), .02, 4) * .5, after(.06, mix(clack(760, .055), thump(210, 95, .09, 7), clack(1700, .025, .6)))),
    "gun_slap": lambda: mix(env(band(.035, 700, 5200), .0008, 7), thump(240, 90, .09, 7) * .9, after(.012, clack(980, .05, .7))),
    "gun_twirl": lambda: mix(*[after(.11 * i, env(band(.10, 380, 1500 + 250 * i), .04, 3)) * (.9 - .18 * i) for i in range(4)], after(.44, mix(clack(1150, .03, .6), thump(220, 120, .05, 7) * .6))),
    "gun_ratchet": lambda: chirps(.50 * (np.linspace(0, 1, 17) ** 1.7), lambda i: clack(1500 + 60 * (i % 3), .018, .85 - .02 * i)),
    "gun_snap": lambda: mix(clack(1050, .04), after(.012, mix(clack(540, .07), thump(200, 75, .11, 6))), after(.05, ding(2100, .10, 9) * .18)),
    "gun_cases": lambda: chirps(np.sort(sounds.rng.uniform(0, .34, 9)), lambda i: mix(ding(2700 + 310 * (i * 5 % 7), .10, 8) * .5, clack(2100, .015, .5))),
    "gun_steam": lambda: mix(env(band(.62, 2400, 9000), .10, 2.2) * .8, env(sweep(1500, 2350, .55, "sine", .5), .14, 2.4) * .22),
    "gun_scratch": lambda: mix(env(band(.10, 500, 3800) * sweep(260, 900, .10, "triangle"), .02, 2), after(.12, env(band(.12, 350, 2600) * sweep(820, 210, .12, "triangle"), .02, 2))),
    "gun_dry": lambda: mix(clack(1900, .022), after(.030, clack(1150, .028, .6))),
    # The courses' own two
    "pistol_shot": lambda: shot(.032, 118, .8, 10000, 1.2, .075, .17, 3.0, after(.042, clack(2000, .040, .20)), .34),
    "sniper_shot": lambda: shot(.080, 52, 1.4, 11500, 1.8, .30, .26, 4.6, after(.13, clack(1100, .06, .10)), 1.4),
    # Where shots end
    "gun_bounce": lambda: mix(env(sweep(210, 520, .11, "sine", .5), .001, 5), env(sweep(900, 420, .04, "triangle"), .0005, 7) * .4),
    "gun_thunk": lambda: mix(thump(300, 120, .08, 7), tick(1200, .04, .6), after(.01, env(np.sin(2 * np.pi * 47 * t(.18)) * sweep(420, 400, .18), .002, 6)) * .3),
    "gun_blast": lambda: mix(shot(.20, 34, 1.7, 5200, .9, .42, .34, 5.5, None, 1.8), chirps((.24, .33, .45, .58, .74), lambda i: env(band(.08, 500, 2600), .001, 7)) * .12),
    "gun_blast_small": lambda: shot(.13, 44, 1.6, 6500, 1.0, .26, .3, 5.0, None, 1.1),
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
        for folder in (UNITY, sounds.OUT) if name in sounds.ELSEWHERE else (UNITY,):
            with wave.open(os.path.join(folder, name + ".wav"), "wb") as f:
                f.setnchannels(1)
                f.setsampwidth(2)
                f.setframerate(RATE)
                f.writeframes((s * 32767).astype("<i2").tobytes())
        print(f"{name:24} {len(s) / RATE:.2f} s  {loudness(s):6.1f} dB")
