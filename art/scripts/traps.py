"""The obstacles from core/Runtime/Traps.cs: special platforms, and the things that hurt. props.py builds them."""
import math
import random

import bpy  # noqa: F401  (must come before mathutils)
from mathutils import Euler, Matrix, Vector

from kit import ball, box, capsule_rings, cylinder, extrude, join, ring, tube


def size(w, l):
    return f"{w:g}x{l:g}"


# ---------- Platforms. The origin is the centre of the walkable top. ----------

def chevron(at, turn, mat="Yellow", k=1.0, flat=.02):
    """Lies flat, pointing along +Y before it's turned."""
    o = extrude("Chevron", [(x * k, z * k) for x, z in ((-.5, -.3), (0, .1), (.5, -.3), (.5, .05), (0, .45), (-.5, .05))], flat, mat, bevel=.006)
    o.data.transform(Matrix.Translation(at) @ Euler((math.radians(-90), 0, math.radians(turn))).to_matrix().to_4x4())
    return o


def corners(w, l, mat, r, up=.03):
    return [box("Corner", (sx * (w / 2 - r / 2), sy * (l / 2 - r / 2), up / 2 - .15), (r + .06, r + .06, .36), mat, .05, 2) for sx in (1, -1) for sy in (1, -1)]


def lift_platform(w, l):
    """A hoist: a steel tray with a bright rim, riding on a jet."""
    parts = [box("Tray", (0, 0, -.17), (w, l, .34), "Orange", .08, 3), box("Deck", (0, 0, -.045), (w - .6, l - .6, .10), "MetalDark", .03, 2),
             box("Under", (0, 0, -.44), (w * .7, l * .7, .28), "MetalDark", .08, 2, taper=.7),
             cylinder("Jet", (0, 0, -.74), w * .12, w * .2, .4, "Dark", 20), cylinder("Glow", (0, 0, -.96), w * .07, w * .11, .07, "FlameLight", 18, .01)]
    parts += corners(w, l, "Yellow", .5)
    for s in (1, -1):   # one arrow up and one down
        parts.append(extrude("Arrow", [(-.5, -.1), (0, .42), (.5, -.1), (.18, -.1), (.18, -.45), (-.18, -.45), (-.18, -.1)], .05, "Trim", (s * w * .2, 0, .0), (90, 0, 0 if s > 0 else 180), .01))
    return join(parts, f"lift_{size(w, l)}")


def wheel_platform(w, l):
    """A gondola: planks in an iron ring of a frame."""
    parts = [box("Frame", (0, 0, -.18), (w, l, .36), "Purple", .10, 3)]
    n = round(w / .7)
    for i in range(n):
        x = ((i + .5) / n - .5) * (w - .4)
        parts.append(box("Plank", (x, 0, -.03), ((w - .4) / n - .05, l - .4, .12), ("Wood", "StoneDark")[i % 2], .025, 2))
    parts += [box("Keel", (0, 0, -.46), (w * .62, l * .62, .26), "MetalDark", .08, 2, taper=.6), ball("Pin", (0, 0, -.62), (.3, .3, .2), "Yellow", 16, 8)]
    for sx in (1, -1):
        for sy in (1, -1):
            parts.append(ball("Stud", (sx * (w / 2 - .18), sy * (l / 2 - .18), -.03), (.13, .13, .07), "Yellow", 14, 7))
    return join(parts, f"wheel_{size(w, l)}")


def blink_platform(w, l):
    """Solid light in a white frame, which comes and goes."""
    parts = [box("Light", (0, 0, -.16), (w - .24, l - .24, .30), "Crystal", .06, 2)]
    for s in (1, -1):
        parts += [box("Edge", (s * (w / 2 - .09), 0, -.16), (.18, l, .36), "White", .05, 2), box("Edge", (0, s * (l / 2 - .09), -.16), (w, .18, .36), "White", .05, 2)]
    for i in (-1, 0, 1):
        parts += [box("Line", (i * w / 4, 0, -.002), (.05, l - .5, .02), "White", 0), box("Line", (0, i * l / 4, -.002), (w - .5, .05, .02), "White", 0)]
    return join(parts, f"blink_{size(w, l)}")


def glass_platform(w, l):
    """A leaded pane. Its bits are apart, so it can shatter."""
    rnd = random.Random(w * 10 + l)
    n = 4
    edge = [[((i / n - .5) * (w - .3) + (rnd.uniform(-.2, .2) if 0 < i < n else 0), (j / n - .5) * (l - .3) + (rnd.uniform(-.2, .2) if 0 < j < n else 0)) for j in range(n + 1)] for i in range(n + 1)]
    parts = []
    for i in range(n):
        for j in range(n):
            quad = [edge[i][j], edge[i + 1][j], edge[i + 1][j + 1], edge[i][j + 1]]
            cx, cy = sum(p[0] for p in quad) / 4, sum(p[1] for p in quad) / 4
            shard = extrude("Shard", [(cx + (x - cx) * .985, -(cy + (y - cy) * .985)) for x, y in quad], .12, "Bubble", (0, 0, -.06), (90, 0, 0), 0)
            parts.append(shard)
    for s in (1, -1):
        for k in (-.25, .25):
            parts += [box("Frame", (s * (w / 2 - .08), k * l, -.09), (.16, l / 2 - .02, .2), "Ice", .03, 2), box("Frame", (k * w, s * (l / 2 - .08), -.09), (w / 2 - .02, .16, .2), "Ice", .03, 2)]
    return join(parts, f"glass_{size(w, l)}")


def belt_platform(w, l):
    """A conveyor. Its arrows are another model, as they move."""
    parts = [box("Belt", (0, 0, -.16), (w - .5, l - .1, .30), "Dark", .10, 3), box("Under", (0, 0, -.5), (w * .8, l * .9, .45), "MetalDark", .08, 2, taper=.85)]
    for s in (1, -1):
        parts.append(box("Rail", (s * (w / 2 - .14), 0, -.15), (.28, l, .34), "Yellow", .07, 2))
        for i in range(round(l / 1.6)):
            parts.append(box("Stripe", (s * (w / 2 - .14), (i + .5) * 1.6 - l / 2, -.15), (.30, .5, .35), "Dark", .07, 2))
        parts.append(tube("Roller", capsule_rings((-(w / 2 - .4), s * (l / 2 - .12), -.2), (w / 2 - .4, s * (l / 2 - .12), -.2), .16, .16, 1, 3), "Metal", 14))
    return join(parts, f"belt_{size(w, l)}")


def ice_platform(w, l):
    """Blue ice with snow blown to the edges and icicles under them."""
    rnd = random.Random(w * 100 + l + 5)
    parts = [box("Ice", (0, 0, -.2), (w, l, .4), "Ice", .08, 2), box("Deep", (0, 0, -.75), (w * .84, l * .9, .8), "Blue", .2, 2, taper=.7)]
    for axis, span, edge in ((0, w, l / 2), (1, l, w / 2)):
        for s in (1, -1):
            for i in range(round(span / .9)):
                t = (i + .5) / round(span / .9) * (span - .4) - (span - .4) / 2
                r, h = rnd.uniform(.3, .6), rnd.uniform(.35, 1.1)
                at = lambda up, inset: (t, s * (edge - inset), up) if axis == 0 else (s * (edge - inset), t, up)
                if rnd.random() < .7:
                    parts.append(ball("Snow", at(-.03, .16), (r, .17, .07) if axis == 0 else (.17, r, .07), "White", 12, 6))
                if rnd.random() < .6:
                    parts.append(cylinder("Icicle", at(-.36 - h / 2, .15), .005, rnd.uniform(.07, .14), h, "Ice", 7, 0))
    for _ in range(round(w * l / 14)):   # long thin scratches
        x, y, a, k = rnd.uniform(-.38, .38) * w, rnd.uniform(-.42, .42) * l, rnd.uniform(0, 180), rnd.uniform(.5, 1.4)
        parts.append(box("Scratch", (x, y, .0), (k, .035, .012), "White", 0, rot=(0, 0, a)))
    return join(parts, f"ice_{size(w, l)}")


def bounce_platform(w, l):
    """A springy toadstool, filling its square well enough to trust the corners."""
    parts = [box("Cap", (0, 0, -.26), (w, l, .52), "Red", .24, 5), box("Gill", (0, 0, -.56), (w * .86, l * .86, .22), "Trim", .08, 2, taper=.75),
             tube("Stalk", [((0, 0, -.6), w * .16, l * .16), ((0, 0, -1.3), w * .11, l * .11), ((0, 0, -2.0), w * .15, l * .15)], "Trim", 18)]
    for x, y, r in ((0, 0, .17), (-.3, -.28, .1), (.31, -.25, .12), (-.29, .3, .12), (.27, .32, .09), (0, -.38, .06), (.4, .05, .06), (-.41, .02, .07)):
        parts.append(ball("Spot", (x * w, y * l, .0), (r * w, r * w, .02), "White", 22, 6))
    for s in (1, -1):
        parts.append(ring("Coil", (0, 0, -.85 - .25 * s), w * .22, .07, "Yellow", segments=24, sides=8))
    return join(parts, f"bounce_{size(w, l)}")


# ---------- Moving parts ----------

def belt_arrow():
    return join([chevron((0, 0, .012), 180, "Yellow", 1.5)], "belt_arrow")


def sweeper_hub():
    """A post that turns, 1.7 m high."""
    parts = [cylinder("Foot", (0, 0, .06), .62, .55, .14, "MetalDark", 28), cylinder("Post", (0, 0, .85), .36, .30, 1.6, "Purple", 24, .06), ball("Knob", (0, 0, 1.68), (.34, .34, .26), "Yellow", 20, 10)]
    return join(parts + [ring("Band", (0, 0, z), .34, .05, "Yellow", segments=24, sides=8) for z in (.4, 1.25)], "sweeper_hub")


def sweeper_arm():
    """1 m long towards +Z in Unity, to be stretched. Striped so its turning shows."""
    return join([cylinder("Stripe", (0, -(i + .5) / 8, 0), .16, .16, 1 / 8, ("Red", "White")[i % 2], 16, 0, (90, 0, 0)) for i in range(8)], "sweeper_arm")


def sweeper_tip():
    return join([ball("Tip", (0, 0, 0), (.24, .24, .24), "Red", 18, 12), ring("Band", (0, 0, 0), .22, .05, "Yellow", (90, 0, 0), 20, 8)], "sweeper_tip")


def stomper():
    """1 x 1 m, to be stretched, with its underside at the origin. The ram above it goes up out of sight."""
    parts = [box("Block", (0, 0, .62), (1, 1, 1.0), "SlateDark", .05, 2), box("Plate", (0, 0, .09), (.97, .97, .18), "Metal", .02, 2), box("Band", (0, 0, .95), (1.02, 1.02, .16), "Yellow", .02, 2)]
    for s in (1, -1):
        parts += [box("Strap", (s * .3, 0, .62), (.07, 1.015, 1.01), "MetalDark", .01, 1)]
    return join(parts, "stomper")


def stomper_shaft():
    return join([cylinder("Shaft", (0, 0, 9), .34, .34, 18, "MetalDark", 18, 0), cylinder("Collar", (0, 0, .2), .62, .5, .4, "Yellow", 20, .05)], "stomper_shaft")


def saw():
    """Radius 1 m, standing up across the way, so it turns round Z in Unity."""
    teeth, points = 18, []
    for i in range(teeth):
        a = 2 * math.pi * i / teeth
        for k, r in ((0, .80), (.62, 1.0), (.70, .80)):
            b = a + k * 2 * math.pi / teeth
            points.append((math.cos(b) * r, math.sin(b) * r))
    parts = [extrude("Blade", points, .09, "Metal", bevel=0), cylinder("Hub", (0, 0, 0), .34, .34, .24, "Red", 24, .03, (90, 0, 0)), cylinder("Nut", (0, 0, 0), .13, .13, .32, "Yellow", 6, .02, (90, 0, 0))]
    for i in range(5):
        a = 2 * math.pi * i / 5
        parts.append(cylinder("Hole", (math.cos(a) * .56, 0, math.sin(a) * .56), .09, .09, .10, "Dark", 14, 0, (90, 0, 0)))
    return join(parts, "saw")


def places(w, l):
    nx, ny = round(w / .8), round(l / .8)
    return [(((i + .5) / nx - .5) * w, ((j + .5) / ny - .5) * l) for i in range(nx) for j in range(ny)]


def spikes(w, l):
    """Out: their feet are at the origin and they stand .8 m up."""
    return join([cylinder("Spike", (x, y, .36), .15, .008, .88, "Metal", 7, 0) for x, y in places(w, l)], f"spikes_{size(w, l)}")


def spike_plate(w, l):
    """What they come out of, so it always shows where they are."""
    parts = [box("Plate", (0, 0, -.02), (w, l, .09), "MetalDark", .02, 2)]
    parts += [cylinder("Hole", (x, y, .022), .2, .2, .012, "Eye", 12, 0) for x, y in places(w, l)]
    for s in (1, -1):
        parts.append(box("Edge", (0, s * (l / 2 - .07), -.01), (w, .14, .10), "Red", .02, 2))
    return join(parts, f"spike_plate_{size(w, l)}")


def flame_pipe():
    """A dragon's snout of a burner. It blows towards +Z in Unity, from the origin."""
    parts = [tube("Pipe", [((0, y, 0), r, r) for y, r in ((1.0, .30), (.35, .32), (.10, .40), (-.05, .46), (-.02, .33), (.2, .26))], "MetalDark", 22),
             box("Mount", (0, .55, -.55), (.5, .6, .9), "MetalDark", .08, 2), ring("Lip", (0, -.04, 0), .41, .07, "Orange", (90, 0, 0), 26, 8), ball("Pilot", (0, .12, 0), (.24, .1, .24), "Ember", 16, 8)]
    return join(parts, "flame_pipe")


def flame_jet():
    """1 m long towards +Z in Unity, to be stretched. About .5 m thick."""
    parts = []
    for mat, rings in (("Flame", ((0, .20), (.12, .36), (.3, .44), (.5, .50), (.7, .44), (.86, .28), (1, .03))), ("FlameLight", ((0, .24), (.10, .40), (.22, .47), (.36, .45), (.50, .28), (.60, .03))),
                       ("LightningCore", ((0, .26), (.06, .40), (.13, .44), (.20, .30), (.26, .03)))):   # white hot at the pipe, then yellow, then orange
        parts.append(tube("Jet", [((.05 * math.sin(t * 9), -t, .05 * math.cos(t * 7)), r, r) for t, r in rings], mat, 16))
    return join(parts, "flame_jet")


def cannon():
    """On a carriage in the air beside the way, aimed towards +Z in Unity. The balls come out of the origin."""
    parts = [tube("Barrel", [((0, y, 0), r, r) for y, r in ((1.9, .2), (1.85, .62), (1.5, .78), (.9, .84), (.2, .88), (-.05, 1.02), (-.3, 1.04))], "Dark", 28), cylinder("Bore", (0, -.33, 0), .8, .8, .1, "Eye", 26, 0, (90, 0, 0)), ring("Muzzle", (0, -.33, 0), .9, .12, "Orange", (90, 0, 0), 30, 8),
             ball("Fuse", (0, 2.0, 0), (.22, .22, .22), "Yellow", 14, 8)]
    parts += [ring("Hoop", (0, y, 0), .87, .07, "Yellow", (90, 0, 0), 30, 8) for y in (1.3, .3)]
    for s in (1, -1):
        parts += [cylinder("Wheel", (s * 1.02, .9, -.7), .62, .62, .2, "Wood", 22, .04, (0, 90, 0)), cylinder("Hub", (s * 1.1, .9, -.7), .18, .18, .2, "Yellow", 14, .03, (0, 90, 0))]
    parts += [box("Shelf", (0, .8, -1.45), (2.8, 2.9, .32), "Slate", .1, 2), box("Rock", (0, .9, -2.0), (2.0, 2.0, .9), "SlateDark", .15, 2, taper=.5)]
    return join(parts, "cannon")


def cannon_ball():
    """Radius 1."""
    parts = [ball("Ball", (0, 0, 0), (1, 1, 1), "Dark", 24, 16), ring("Seam", (0, 0, 0), .99, .05, "MetalDark", (90, 0, 0), 30, 6)]
    for s in (1, -1):   # angry eyes, so it's clear which way it's going
        parts += [ball("Eye", (s * .36, -.86, .22), (.24, .14, .28), "White", 14, 9), ball("Pupil", (s * .30, -.97, .17), (.10, .07, .13), "Eye", 10, 7),
                  tube("Brow", [((s * .1, -1.0, .40), .06, .07), ((s * .62, -.80, .66), .08, .09)], "Red", 8)]
    return join(parts, "cannon_ball")


def boulder():
    """Radius 1, with seams of fire so it can be seen rolling."""
    rnd = random.Random(4)
    rock = ball("Rock", (0, 0, 0), (1, 1, 1), "SlateDark", 14, 10)
    for v in rock.data.vertices:
        v.co *= rnd.uniform(.92, 1.0)
    for p in rock.data.polygons:
        p.use_smooth = False
    parts = [rock]
    for i in range(14):
        z = 1 - 2 * (i + .5) / 14
        a, r = i * 2.4, math.sqrt(1 - z * z)
        d = Vector((math.cos(a) * r, math.sin(a) * r, z))
        parts.append(ball("Lump", d * .80, (rnd.uniform(.2, .34),) * 3, ("Slate", "SlateDeep", "Ember")[i % 3], 8, 6))
    return join(parts, "boulder")


def geyser():
    """1 m high and 1 m in radius, to be stretched upwards."""
    parts = []
    for k, mat, high in ((1, "Ember", .94), (.72, "Flame", .98), (.4, "FlameLight", 1)):
        parts.append(tube("Lava", [((0, 0, t * high), r * k, r * k) for t, r in ((0, .95), (.2, .74), (.5, .66), (.8, .78), (.92, .98), (1, .4))], mat, 18))
    for i in range(9):
        a = i * 40
        parts.append(ball("Blob", (math.cos(math.radians(a)) * (.85 + .2 * (i % 3)), math.sin(math.radians(a)) * (.85 + .2 * (i % 2)), .90 - .05 * (i % 4)), (.24, .24, .03), ("Ember", "FlameLight", "Flame")[i % 3], 10, 7))
    return join(parts, "geyser")


def ram():
    """A giant boxing glove, 3.2 m wide, punching towards +Z in Unity. The origin is the front of it, on the ground."""
    parts = [box("Glove", (0, .62, .78), (3.2, 1.24, 1.4), "Red", .42, 5), box("Cuff", (0, 1.42, .78), (2.3, .5, 1.05), "Trim", .12, 3), box("Thumb", (0, .55, 1.42), (1.7, .8, .34), "Red", .16, 4),
             tube("Shaft", capsule_rings((0, 1.5, .78), (0, 8.5, .78), .26, .26, 2), "Metal", 16)]
    parts += [box("Finger", (x, .02, .72), (.05, .07, .9), "Shirt", .02, 2) for x in (-.8, 0, .8)]
    return join(parts, "ram")


def ram_case():
    """The box it comes out of, beside the platform."""
    parts = [box("Case", (0, 1.35, .75), (3.7, 2.2, 1.95), "MetalDark", .14, 3), box("Mouth", (0, .22, .76), (3.35, .1, 1.6), "Eye", .03, 2)]
    for s in (1, -1):
        parts += [box("Jamb", (s * 1.72, .28, .76), (.26, .32, 1.9), "Yellow", .05, 2), box("Lid", (0, .28, .76 + s * .88), (3.7, .32, .22), "Yellow", .05, 2)]
    return join(parts, "ram_case")


def laser_post():
    """Half of a pair that slide along beside the platform, its eye at the origin, facing +Z in Unity."""
    return join([box("Body", (0, .34, 0), (.5, .5, .5), "Dark", .08, 2), cylinder("Lens", (0, .07, 0), .17, .17, .1, "Ember", 18, .02, (90, 0, 0)), ring("Rim", (0, .07, 0), .19, .05, "Metal", (90, 0, 0), 20, 8),
                 box("Fin", (0, .42, -.5), (.24, .24, .7), "MetalDark", .05, 2)], "laser_post")


# What a trap in a map makes of the platform it's on, by its name there.
PLATFORMS = {"lift": lift_platform, "wheel": wheel_platform, "blink": blink_platform, "glass": glass_platform, "belt": belt_platform, "ice": ice_platform, "bounce": bounce_platform}
PARTS = [belt_arrow, sweeper_hub, sweeper_arm, sweeper_tip, stomper, stomper_shaft, saw, flame_pipe, flame_jet, cannon, cannon_ball, boulder, geyser, ram, ram_case, laser_post]
