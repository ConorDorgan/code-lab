"""Synthesises placeholder sound effects as 44.1 kHz mono WAV files."""
import os
import wave

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sounds")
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
}

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name, make in SOUNDS.items():
        s = make()
        s = s / np.abs(s).max() * .8
        with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
            f.setnchannels(1)
            f.setsampwidth(2)
            f.setframerate(RATE)
            f.writeframes((s * 32767).astype("<i2").tobytes())
        print(f"{name}: {len(s) / RATE:.2f}s")
