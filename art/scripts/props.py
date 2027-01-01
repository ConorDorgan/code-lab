"""Everything except the runner: platforms, hazards, pick-ups, hats and scenery."""
import math
import os
import random
import sys

import bpy  # noqa: F401  (must come before bmesh and mathutils)
import bmesh
from mathutils import Euler, Matrix, Vector

from kit import (MODELS, ROOT, ball, box, capsule_rings, cylinder, euler, export, extrude, finish, join, render, reset, ring, triangles, tube)

import traps

MAPS = os.path.join(ROOT, "..", "core", "Runtime", "Resources", "sections.txt")


def platform_sizes():
    """Every (width, length) the maps use, by model kind. Walls add a height. Checkpoints are always 24 x 12, and the title screen's StageBuilder.cs has two."""
    sizes = {"grass": {(24, 12), (8, 10)}, "rock": {(24, 12)}, "dogs": set(), "den": set(), "crumbling": {(8, 8)}, "sliding": set(), "wall": set()}
    sizes.update({kind: set() for kind in traps.PLATFORMS}, spikes=set())
    cave, last = False, None

    def done():
        if last:
            sizes[last[0]].add(last[1])

    for line in list(open(MAPS)) + ["section"]:
        w = line.split()
        if w and w[0] == "trap":   # it changes the piece above
            if w[1] in traps.PLATFORMS:
                last = (w[1], last[1])
            elif w[1] == "spikes":
                sizes["spikes"].add((float(w[5]), float(w[6])))
            continue
        done()
        last = None
        if w and w[0] == "section":
            cave = False
        elif w and w[0] == "theme":
            cave = True
        elif w and w[0] == "piece":
            kind = w[1] if w[1] in ("crumbling", "sliding") else {"dogs": "den"}.get(w[1], "rock") if cave else w[1] if w[1] == "dogs" else "grass"
            last = (kind, tuple(int(n) if float(n).is_integer() else float(n) for n in w[5:7]))
        elif w and w[0] == "wall":
            sizes["wall"].add((int(w[4]), int(w[5]), int(w[6])))
    return {k: sorted(v) for k, v in sizes.items()}


# ---------- Platforms. The origin is the centre of the walkable top. ----------

def grass_platform(w, l):
    rnd = random.Random(w * 100 + l)
    parts = [box("Top", (0, 0, -.16), (w, l, .32), "Grass", .13, 4),
             box("Dirt", (0, 0, -.70), (w - .30, l - .30, .95), "Dirt", .14, 3, taper=.86),
             box("DirtBase", (0, 0, -1.25), (w * .72, l * .78, .5), "DirtDark", .14, 3, taper=.72)]
    if w * l >= 140:  # big islands get a chunky underside
        deep = min(w, l) * .22
        parts.append(box("Rock", (0, 0, -1.4 - deep / 2), (w * .58, l * .62, deep), "DirtDark", .4, 3, taper=.55))
    # Grass drips over the edge in uneven scallops.
    for axis, span, edge in ((0, w, l / 2), (1, l, w / 2)):
        for sign in (1, -1):
            n = max(2, round(span / (.55 if span <= 10 else .9 if span <= 30 else 1.4)))
            for i in range(n):
                t = (i + .5) / n * (span - .3) - (span - .3) / 2
                r = span / n * .54
                drop = rnd.uniform(.18, .27)
                z = -drop - .02  # stay below the walkable surface
                pos = (t, sign * (edge - .10), z) if axis == 0 else (sign * (edge - .10), t, z)
                radii = (r, .085, drop) if axis == 0 else (.085, r, drop)
                parts.append(ball("Drip", pos, radii, "Grass", 12, 8))
    # Pebbles set into the dirt, and a few darker patches of grass.
    for _ in range(min(20, round((w + l) * .7))):
        s = rnd.choice((1, -1))
        size = rnd.uniform(.07, .14)
        z = rnd.uniform(-1.0, -.65)
        inset = 1 - .14 * (-z - .225) / .95  # follow the slope of the dirt
        if rnd.random() < w / (w + l):
            pos = (rnd.uniform(-w / 2 + .5, w / 2 - .5), s * (l / 2 - .15) * inset, z)
        else:
            pos = (s * (w / 2 - .15) * inset, rnd.uniform(-l / 2 + .5, l / 2 - .5), z)
        parts.append(ball("Pebble", pos, (size, size, size * .8), "Stone", 10, 7))
    grow = max(1, math.sqrt(w * l / 60))  # bigger patches rather than hundreds of them
    for _ in range(min(24, round(w * l / 5))):
        r = rnd.uniform(.16, .34) * grow
        parts.append(ball("Patch", (rnd.uniform(-1, 1) * (w / 2 - r - .2), rnd.uniform(-1, 1) * (l / 2 - r - .2), -.002),
                          (r, r * .8, .012), "GrassDark", 14, 6))
    return join(parts, f"grass_{w}x{l}")


def rock_platform(w, l):
    """For caves: cut slate with moss creeping over its edge, and a few crystals growing out underneath."""
    rnd = random.Random(w * 100 + l + 3)
    parts = [box("Top", (0, 0, -.18), (w, l, .36), "Slate", .09, 3),
             box("Side", (0, 0, -.72), (w - .34, l - .34, .92), "SlateDark", .12, 2, taper=.84),
             box("Base", (0, 0, -1.25), (w * .72, l * .78, .5), "SlateDeep", .14, 2, taper=.66)]
    if w * l >= 140:
        deep = min(w, l) * .22
        parts.append(box("Root", (0, 0, -1.4 - deep / 2), (w * .58, l * .62, deep), "SlateDeep", .4, 2, taper=.5))
    # Moss in clumps along the edge, with bare rock between.
    for axis, span, edge in ((0, w, l / 2), (1, l, w / 2)):
        for sign in (1, -1):
            n = max(3, round(span / (.6 if span <= 10 else 1.0 if span <= 30 else 1.5)))
            for i in range(n):
                if rnd.random() < .3:
                    continue
                t, r, drop = (i + .5) / n * (span - .3) - (span - .3) / 2, span / n * rnd.uniform(.5, .68), rnd.uniform(.16, .34)
                pos = (t, sign * (edge - .09), -drop - .015) if axis == 0 else (sign * (edge - .09), t, -drop - .015)
                parts.append(ball("Moss", pos, (r, .10, drop) if axis == 0 else (.10, r, drop), rnd.choice(("Moss", "Moss", "MossDark")), 10, 7))
    # Flagstones, lighter and darker, lying in the top.
    grow, laid = max(1, math.sqrt(w * l / 60)), []
    for _ in range(min(26, round(w * l / 4))):
        r = rnd.uniform(.28, .5) * grow
        if min(w, l) / 2 - r - .15 <= 0:
            continue
        x, y = (rnd.uniform(-1, 1) * (side / 2 - r - .15) for side in (w, l))
        if any(math.hypot(x - a, y - b) < r + c + .05 for a, b, c in laid):
            continue
        laid.append((x, y, r))
        parts.append(cylinder("Flag", (x, y, -.006), r, r, .02, rnd.choice(("SlateLight", "SlateDark")), rnd.choice((5, 6, 7)), .004, (0, 0, rnd.uniform(0, 90))))
    for _ in range(min(10, max(3, round((w + l) * .25)))):   # crystals poking out of the sides, pointing down and away
        s, size = rnd.choice((1, -1)), rnd.uniform(.28, .5)
        if rnd.random() < w / (w + l):
            pos, lean = (rnd.uniform(-w / 2 + .6, w / 2 - .6), s * (l / 2 - .68), -.6), (s * 118, 0, 0)
        else:
            pos, lean = (s * (w / 2 - .68), rnd.uniform(-l / 2 + .6, l / 2 - .6), -.6), (0, s * 118, 0)
        parts.append(shard(pos, size * .26, size * 1.6, rnd.choice(("Crystal", "Crystal", "CrystalPink")), (-lean[0], lean[1], 0)))
    return join(parts, f"rock_{w}x{l}")


def den_platform(w, l):
    """A cave floor the dogs have worn smooth, strewn with bones."""
    rnd = random.Random(w * 100 + l + 9)
    parts = [rock_platform(w, l)]
    for _ in range(max(4, round(w * l / 40))):
        r = rnd.uniform(.9, 1.5)
        x, y = (rnd.uniform(-1, 1) * (side / 2 - r - .4) for side in (w, l))
        for i in range(3):
            a, k = rnd.uniform(0, 2 * math.pi), rnd.uniform(.55, .85)
            parts.append(ball("Worn", (x + math.cos(a) * r * .4, y + math.sin(a) * r * .4, 0), (r * k, r * k * rnd.uniform(.65, .95), .018 + i * .001), "DirtDark", 14, 4))
        if rnd.random() < .7:
            for part in bone((x, y, 0), rnd.uniform(.6, .9), rnd.uniform(0, 180)):   # trodden flat, so nobody's feet go through them
                part.data.transform(Matrix.Diagonal((1, 1, .25, 1)))
                part.data.transform(Matrix.Translation((0, 0, .006)))
                parts.append(part)
    return join(parts, f"den_{w}x{l}")


def shard(base, r, h, mat, rot=(0, 0, 0)):
    """One six-sided crystal growing from base."""
    o = cylinder("Shard", (0, 0, h * .36), r * .8, r, h * .72, mat, 6, 0)
    tip = cylinder("Tip", (0, 0, h * .86), r, .012, h * .28, mat, 6, 0)
    turn = Matrix.Translation(base) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4()
    for part in (o, tip):
        part.data.transform(turn)
        for p in part.data.polygons:
            p.use_smooth = False
    return join([o, tip], "Shard")


def bone(at, long, turn):
    a = math.radians(turn)
    d, n = Vector((math.cos(a), math.sin(a), 0)) * long / 2, Vector((-math.sin(a), math.cos(a), 0)) * long * .12
    at = Vector(at)
    return [tube("Bone", capsule_rings(at - d, at + d, long * .09, long * .09, 1, 2), "Bone", 8)] + \
        [ball("Knuckle", at + d * s + n * t, (long * .14,) * 3, "Bone", 8, 6) for s in (1, -1) for t in (1, -1)]


def dogs_platform(w, l):
    """Grass worn down to the dirt by a pack of dogs, with paw prints."""
    rnd = random.Random(w * 100 + l + 7)
    parts = [grass_platform(w, l)]
    grow = max(1, math.sqrt(w * l / 150))
    spots = []
    for _ in range(400):   # spread the patches out
        r = rnd.uniform(.85, 1.35) * grow
        if len(spots) == max(3, min(12, round(w * l / 45))):
            break
        x, y = (rnd.uniform(-1, 1) * (side / 2 - r * 1.5 - .3) for side in (w, l))
        if min(w, l) / 2 > r * 1.5 + .3 and all(math.hypot(x - a, y - b) > (r + c) * 1.25 for a, b, c in spots):
            spots.append((x, y, r))
    for x, y, r in spots:
        for i in range(4):   # overlapping blobs make a ragged edge
            a, k = rnd.uniform(0, 2 * math.pi), rnd.uniform(.55, .85)
            parts.append(ball("Bare", (x + math.cos(a) * r * .5, y + math.sin(a) * r * .5, 0), (r * k, r * k * rnd.uniform(.65, .95), .016 + i * .001),
                              "Dirt", 16, 4, (0, 0, rnd.uniform(0, 180))))
        turn = rnd.uniform(0, 2 * math.pi)
        for i in range(3):   # a few prints crossing it
            f, s = (i - 1) * .50 * r, (.16 if i % 2 else -.16) * r
            d, n = Vector((math.cos(turn), math.sin(turn), 0)), Vector((-math.sin(turn), math.cos(turn), 0))
            c = Vector((x, y, .016)) + d * f + n * s
            size = .19 * math.sqrt(grow)
            parts.append(ball("Pad", c, (size, size * .85, .008), "DirtDark", 10, 4, (0, 0, math.degrees(turn))))
            for t in (-1, 0, 1):
                parts.append(ball("Toe", c + d * size * (1.55 - .28 * abs(t)) + n * t * size * .75, (size * .40, size * .32, .008), "DirtDark", 7, 4))
    return join(parts, f"dogs_{w}x{l}")


def crumbling_platform(w, l):
    rnd = random.Random(w * 10 + l)
    parts = []
    # Loose slabs with visible cracks between them.
    ys = [-l / 2]
    while ys[-1] < l / 2 - 1.2:
        ys.append(ys[-1] + rnd.uniform(.75, 1.15))
    ys.append(l / 2)
    for y0, y1 in zip(ys, ys[1:]):
        split = rnd.uniform(-.25, .25) * w
        for x0, x1 in ((-w / 2, split), (split, w / 2)):
            deep = rnd.uniform(.38, .62)
            parts.append(box("Slab", ((x0 + x1) / 2, (y0 + y1) / 2, -deep / 2 - rnd.uniform(0, .02)),
                             (x1 - x0 - .06, y1 - y0 - .06, deep), rnd.choice(("Stone", "Stone", "StoneDark")), .07, 3, taper=.9))
    parts.append(box("Core", (0, 0, -.30), (w - .3, l - .3, .3), "DirtDark", .05, 2, taper=.8))
    for _ in range(5):
        s = rnd.uniform(.14, .26)
        parts.append(box("Chunk", (rnd.uniform(-w * .35, w * .35), rnd.uniform(-l * .35, l * .35), -.85 - rnd.uniform(0, .35)),
                         (s, s, s), "StoneDark", .03, 2, rot=[rnd.uniform(0, 90) for _ in range(3)]))
    return join(parts, f"crumbling_{w}x{l}")


def sliding_platform(w, l):
    parts = [box("Deck", (0, 0, -.14), (w, l, .28), "Blue", .09, 4),
             box("Inset", (0, 0, -.045), (w - .5, l - .5, .10), "Metal", .03, 2),
             box("Under", (0, 0, -.38), (w - .7, l - .7, .30), "MetalDark", .10, 3, taper=.85)]
    # Arrows showing it moves sideways.
    for s in (1, -1):
        arrow = extrude("Arrow", [(0, .34), (.42, 0), (0, -.34), (0, -.14), (-.34, -.14), (-.34, .14), (0, .14)], .03, "Yellow",
                        (s * w * .22, 0, .004), (90, 0, 0 if s > 0 else 180), .008)
        parts.append(arrow)
        parts.append(cylinder("Jet", (s * w * .28, 0, -.60), .20, .30, .24, "Dark", 20))
        parts.append(cylinder("Glow", (s * w * .28, 0, -.73), .13, .17, .05, "Ice", 18, .01))
    return join(parts, f"sliding_{w}x{l}")


def wall(w, l, h):
    """A slab of running track stood on end. Runners run along the two long faces."""
    along_y = l >= w
    thick, long = (w, l) if along_y else (l, w)

    def slab(name, a, z, size_a, size_z, extra, mat, r):
        size = (thick + extra, size_a, size_z) if along_y else (size_a, thick + extra, size_z)
        return box(name, (0, a, z) if along_y else (a, 0, z), size, mat, r, 3)

    parts = [slab("Track", 0, -h / 2, long - .1, h - .1, -.1, "Orange", .06),
             slab("Cap", 0, -.17, long, .34, 0, "Trim", .10), slab("Foot", 0, -h + .17, long, .34, 0, "Trim", .10)]
    for s in (1, -1):
        parts.append(slab("End", s * (long / 2 - .17), -h / 2, .34, h, 0, "Trim", .10))
    lanes = max(2, round(h / 1.6))
    for i in range(1, lanes):
        parts.append(slab("Lane", 0, -h * i / lanes, long - .5, .10, -.06, "Trim", .02))
    return join(parts, f"wall_{w}x{l}x{h}")


# ---------- Hazards ----------

def hammer():
    """Hangs from its pivot, which is the origin. Swing it around the travel (Z in Unity) axis."""
    parts = [tube("Handle", capsule_rings((0, 0, 0), (0, 0, -2.6), .11, .11, 2), "Wood", 16),
             ball("Hub", (0, 0, 0), (.22, .22, .22), "MetalDark", 20, 12),
             cylinder("Head", (0, 0, -2.9), .62, .62, 1.35, "Red", 32, .10, (0, 90, 0))]
    for s in (1, -1):
        parts.append(cylinder("Cap", (s * .72, 0, -2.9), .68, .68, .22, "Trim", 32, .06, (0, 90, 0)))
        parts.append(ring("Band", (s * .32, 0, -2.9), .62, .05, "Yellow", (0, 90, 0)))
    return join(parts, "hammer")


def hammer_frame():
    """Goalpost the hammer hangs from. The pivot sits 4 m above the origin."""
    parts = [box("Beam", (0, 0, 4), (5.4, .28, .28), "MetalDark", .08)]
    for s in (1, -1):
        parts += [box("Post", (s * 2.75, 0, 1.9), (.34, .34, 4.4), "MetalDark", .08),
                  box("Stripe1", (s * 2.75, 0, 1.0), (.38, .38, .35), "Yellow", .05),
                  box("Stripe2", (s * 2.75, 0, 1.9), (.38, .38, .35), "Yellow", .05),
                  box("Stripe3", (s * 2.75, 0, 2.8), (.38, .38, .35), "Yellow", .05),
                  ball("Knob", (s * 2.75, 0, 4.25), (.24, .24, .24), "Red", 18, 10)]
    return join(parts, "hammer_frame")


def fan_body():
    parts = [ring("Rim", (0, 0, 1.25), 1.05, .14, "Yellow", (90, 0, 0), 40),
             box("Base", (0, 0, .10), (1.5, .8, .2), "MetalDark", .08),
             box("LegL", (.55, 0, .30), (.18, .3, .5), "MetalDark", .05, rot=(0, -20, 0)),
             box("LegR", (-.55, 0, .30), (.18, .3, .5), "MetalDark", .05, rot=(0, 20, 0)),
             cylinder("Motor", (0, .30, 1.25), .26, .20, .4, "MetalDark", 24, .05, (90, 0, 0))]
    for i in range(6):
        a = math.radians(i * 60 + 30)
        parts.append(tube("Bar", capsule_rings((math.cos(a) * .2, .20, 1.25 + math.sin(a) * .2),
                                               (math.cos(a) * 1.05, .04, 1.25 + math.sin(a) * 1.05), .025, .025, 2, 2), "Metal", 8))
    return join(parts, "fan_body")


def fan_blades():
    """Spins around its origin. Place it 1.25 m above the fan body's origin."""
    parts = [ball("Hub", (0, 0, 0), (.20, .18, .20), "Red", 20, 12)]
    for i in range(4):
        a = i * 90
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        parts.append(ball("Blade", (c * .50, 0, -s * .50), (.42, .035, .20), "Trim", 18, 10, (18 * c, a, 0)))
    return join(parts, "fan_blades")


def storm_cloud():
    """About 10 m wide with a furious face towards -Y. The origin is its middle, 2.4 m above the flat underside."""
    parts = []
    for x, y, z, r in [(0, 0, 0, 2.5), (2.5, .2, -.35, 1.9), (-2.6, 0, -.4, 2.0), (1.2, .1, 1.25, 1.75), (-1.2, .2, 1.05, 1.7), (4.2, .1, -.95, 1.2), (-4.3, .1, -1.0, 1.2)]:
        parts.append(ball("Puff", (x, y, z), (r, r * .8, r * .85), "Storm", 24, 14))
    for x, y, r in [(0, .1, 1.9), (1.9, .2, 1.5), (-1.9, .1, 1.6), (3.5, .1, 1.05), (-3.6, .1, 1.05)]:
        parts.append(ball("Belly", (x, y, -1.35), (r * 1.12, r * 1.0, r * .66), "StormDark", 20, 10))
    for o in parts:
        for v in o.data.vertices:
            v.co.z = max(v.co.z, -2.4 + .02 * (v.co.z + 2.4))
    for s in (1, -1):
        parts += [ball("Eye", (s * .82, -1.86, .22), (.50, .26, .58), "Lightning", 20, 12, (0, 0, s * 14)),
                  ball("Pupil", (s * .66, -2.10, .12), (.19, .10, .25), "Eye", 14, 8, (0, 0, s * 12)),
                  tube("Brow", [((s * .16, -2.13, .52), .13, .17), ((s * .80, -2.12, .80), .17, .23), ((s * 1.52, -1.78, 1.12), .09, .12)], "Eye", 12)]
    parts.append(tube("Mouth", [((x, -2.02 + abs(x) * .10, z), .07, .10) for x, z in ((-.62, -.98), (-.32, -.72), (0, -.64), (.32, -.72), (.62, -.98))], "Eye", 10))
    return join(parts, "storm_cloud")


def lightning_bolt():
    """12 m tall. The origin is the tip, so put it where the bolt strikes. Stretch it upwards to reach the cloud."""
    right = [(0, 0), (.95, 3.55), (.18, 3.40), (1.05, 6.75), (.15, 6.60), (.95, 9.65), (.25, 9.55), (.75, 12)]
    left = [(-.10, 12), (-.55, 8.75), (.10, 8.85), (-.70, 5.75), (.02, 5.88), (-.62, 2.62), (.12, 2.75)]
    parts = [extrude("Bolt", [(x, z) for x, z in right + left], .55, "Lightning", bevel=.09)]
    core = [(x * .55 + .02, z) for x, z in right[1:]] + [(x * .55 + .02, z) for x, z in left]
    parts.append(extrude("Core", [(x, .55 + z * .945) for x, z in core], .66, "LightningCore", bevel=.05))
    return join(parts, "lightning_bolt")


def meteor():
    """The rock is 1.1 m across and centred on the origin, with flames trailing upwards. Only the flames use the Flame and FlameLight
    materials, so they can be hidden once it lands."""
    rnd = random.Random(11)
    rock = ball("Rock", (0, 0, 0), (1, 1, 1), "StormDark", 12, 8)
    craters = [Vector(c).normalized() for c in ((-.4, -1, .1), (.7, -.7, -.35), (.2, .9, -.2), (-.9, .3, -.3), (.2, -.6, -.9))]
    for v in rock.data.vertices:
        n = v.co.normalized()
        dent = sum(max(0, 1 - (n - c).length / .42) for c in craters)
        v.co = n * .55 * (rnd.uniform(.95, 1.05) - .22 * dent)
    for p in rock.data.polygons:
        p.use_smooth = False
    parts = [rock]
    for c in craters:
        q = c.to_track_quat("Z", "Y").to_euler("XYZ")
        glow = ball("Glow", (0, 0, 0), (.15, .15, .05), "Ember", 12, 6)
        glow.data.transform(Matrix.Translation(c * .455) @ q.to_matrix().to_4x4())
        parts.append(glow)
    flames = [(0, 0, 1.95, .36, "Flame")]   # one tall flame with shorter ones licking round it
    for i in range(6):
        a = math.radians(i * 60 + 10)
        flames.append((math.sin(a) * .36, -math.cos(a) * .36, .95 + .28 * (i % 3), .21, "FlameLight" if i % 2 else "Flame"))
    for x, y, h, r, mat in flames:
        parts.append(tube("Flame", [((x * (1 + t * .35) + .06 * math.sin(t * 6 + x * 9), y * (1 + t * .35), .05 + h * t), r * k, r * k)
                                    for t, k in ((0, .70), (.12, 1), (.35, .86), (.6, .52), (.82, .24), (1, .02))], mat, 12))
    return join(parts, "meteor")


# ---------- Pick-ups, roughly 0.8 m so they read at a distance ----------

def item_box():
    parts = [box("Box", (0, 0, .5), (.82, .82, .82), "Purple", .13, 4)]
    for x in (1, -1):
        for y in (1, -1):
            for z in (1, -1):
                parts.append(box("Corner", (x * .33, y * .33, .5 + z * .33), (.24, .24, .24), "Yellow", .07, 3))
    for i in range(4):
        a = math.radians(i * 90)
        n = Vector((math.sin(a), -math.cos(a), 0))
        side = Vector((math.cos(a), math.sin(a), 0))
        q = [(-.13, .13), (-.11, .20), (0, .245), (.11, .20), (.13, .12), (.05, .03), (0, -.02), (0, -.07)]
        pts = [Vector((0, 0, .5)) + n * .418 + side * x + Vector((0, 0, z)) for x, z in q]
        parts.append(tube("Mark", [(p, .036, .036) for p in pts], "Trim", 10))
        parts.append(ball("Dot", Vector((0, 0, .5 - .18)) + n * .418, (.05, .05, .05), "Trim", 12, 8))
    return join(parts, "item_box")


def banana():
    parts = [ball("Core", (0, 0, .16), (.10, .10, .16), "Trim", 14, 10),
             tube("Stem", [((0, 0, .28), .085, .085), ((.01, 0, .40), .055, .055), ((.03, 0, .52), .036, .036), ((.05, 0, .60), .044, .044)],
                  "Yellow", 12),
             ball("Tip", (.052, 0, .605), (.042, .042, .02), "Hair", 10, 6)]
    for i in range(4):
        a = math.radians(i * 90 + 45)
        d = Vector((math.cos(a), math.sin(a), 0))
        path = [(0.02, .33, .07), (.12, .31, .10), (.24, .20, .12), (.34, .08, .11), (.45, .035, .075), (.53, .05, .025)]
        parts.append(tube("Peel", [(d * r + Vector((0, 0, z)), w, .028) for r, z, w in path], "Yellow", 12))
    return join(parts, "banana")


def bow():
    """The grip is the origin. Upright, with arrows leaving towards -Y, the way the runner faces."""
    limb = [(0, 0, .035), (.10, -.02, .04), (.26, .02, .045), (.42, .13, .036), (.52, .27, .026), (.58, .30, .022), (.62, .27, .03)]
    path = [((0, y, -z), w, w) for z, y, w in reversed(limb[1:])] + [((0, y, z), w, w) for z, y, w in limb]
    parts = [tube("Limbs", path, "Red", 14), tube("Grip", capsule_rings((0, 0, -.09), (0, 0, .09), .055, .055, 3), "Dark", 16),
             tube("String", [((0, .28, -.56), .010, .010), ((0, .28, .56), .010, .010)], "Trim", 8)]
    for s in (1, -1):
        parts += [ball("Tip", (0, .27, s * .62), (.045, .045, .045), "Yellow", 14, 8), ring("Wrap", (0, -.015, s * .13), .05, .018, "Yellow", (0, 0, 0), 18, 8)]
    return join(parts, "bow")


def arrow():
    """A sucker-tipped arrow. The origin is the tip and it points towards -Y."""
    parts = [tube("Shaft", capsule_rings((0, .10, 0), (0, .92, 0), .022, .022, 2), "Wood", 10),
             tube("Sucker", [((0, y, 0), r, r) for y, r in ((0, .10), (.015, .115), (.04, .085), (.08, .045), (.13, .035))], "Red", 22)]
    for i in range(3):
        fin = extrude("Fin", [(0, 0), (.09, .05), (.09, .24), (0, .20)], .014, "Yellow", bevel=.004)
        # The outline is drawn upright, so lay it along the shaft and spin it round.
        fin.rotation_euler = (math.radians(-90), 0, 0)
        fin.location = (0, .70, 0)
        bpy.context.view_layer.update()
        fin.data.transform(fin.matrix_world)
        fin.matrix_world = Matrix.Rotation(math.radians(120 * i + 90), 4, "Y")
        parts.append(fin)
    return join(parts, "arrow")


def pistol():
    """A toy dart pistol. The grip is the origin and the barrel points towards -Y."""
    parts = [box("Grip", (0, .02, -.035), (.075, .095, .20), "Dark", .032, 3, rot=(-10, 0, 0)),
             box("Butt", (0, .040, -.135), (.092, .118, .045), "Yellow", .02, 3, rot=(-10, 0, 0)),
             box("Body", (0, -.045, .118), (.105, .300, .115), "Red", .042, 4),
             tube("Barrel", [((0, y, .128), r, r) for y, r in ((-.17, .046), (-.27, .044), (-.275, .058), (-.33, .060), (-.335, .050))], "Yellow", 20),
             cylinder("Bore", (0, -.334, .128), .036, .036, .012, "Dark", 18, .002, (90, 0, 0)),
             box("Sight", (0, -.150, .184), (.022, .045, .032), "Yellow", .009, 2),
             ball("Hammer", (0, .110, .158), (.024, .036, .036), "Dark", 12, 8),
             tube("Trigger", [((0, -.052, .062), .012, .014), ((0, -.070, .035), .012, .014), ((0, -.068, .008), .009, .010)], "Yellow", 10)]
    for s in (1, -1):
        parts.append(cylinder("Badge", (s * .052, .035, .120), .033, .033, .016, "Trim", 18, .006, (0, 90, 0)))
        for y in (-.055, -.085, -.115):
            parts.append(box("Vent", (s * .052, y, .122), (.012, .013, .058), "Trim", .005, 2))
    return join(parts, "pistol")


def sniper():
    """A toy rifle with a silly big scope. The grip is the origin and the barrel points towards -Y."""
    parts = [box("Grip", (0, .02, -.03), (.070, .090, .19), "Dark", .030, 3, rot=(-14, 0, 0)),
             box("Body", (0, -.085, .100), (.095, .360, .105), "Purple", .038, 4),
             box("Stock", (0, .165, .085), (.066, .190, .075), "Purple", .030, 3, rot=(-6, 0, 0)),
             box("Shoulder", (0, .262, .072), (.086, .060, .165), "Yellow", .026, 3),
             box("Rest", (0, -.330, .078), (.086, .220, .068), "Yellow", .030, 3),
             tube("Barrel", [((0, y, .108), r, r) for y, r in ((-.25, .034), (-.76, .030), (-.765, .056), (-.86, .058), (-.868, .046))], "MetalDark", 18),
             ring("Band", (0, -.60, .108), .032, .016, "Yellow", (90, 0, 0), 20, 8),
             ring("Muzzle", (0, -.80, .108), .056, .014, "Red", (90, 0, 0), 20, 8),
             cylinder("Bore", (0, -.866, .108), .032, .032, .012, "Dark", 18, .002, (90, 0, 0)),
             tube("Scope", [((0, y, .235), r, r) for y, r in ((.045, .050), (.040, .062), (-.02, .062), (-.04, .042), (-.18, .042), (-.22, .072), (-.30, .076), (-.305, .062))],
                  "Dark", 22),
             ball("Lens", (0, -.300, .235), (.064, .020, .064), "Ice", 18, 8), ball("EyeLens", (0, .040, .235), (.050, .014, .050), "Ice", 16, 8),
             cylinder("Dial", (0, -.11, .285), .026, .026, .04, "Yellow", 14, .008),
             tube("Bolt", capsule_rings((-.03, .045, .118), (-.105, .055, .095), .013, .013, 1, 2), "Metal", 10), ball("Knob", (-.112, .056, .093), (.024, .024, .024), "Red", 12, 8)]
    for y in (-.055, -.165):
        parts.append(box("Mount", (0, y, .172), (.034, .030, .070), "Yellow", .010, 2))
    return join(parts, "sniper")


def rope_spear():
    """The grip is the origin and the tip points towards -Y. The rope runs from the ring at the back, 0.55 m behind the grip."""
    parts = [tube("Shaft", capsule_rings((0, .50, 0), (0, -.60, 0), .033, .033, 2), "Wood", 12),
             tube("Tip", [((0, y, 0), a, b) for y, a, b in ((-.585, .045, .040), (-.60, .100, .050), (-.64, .108, .054), (-.75, .066, .038), (-.86, .010, .010))], "Metal", 14),
             tube("Socket", [((0, y, 0), r, r) for y, r in ((-.49, .042), (-.50, .054), (-.585, .058), (-.595, .046))], "Red", 16),
             tube("Wrap", [((0, y, 0), r, r) for y, r in ((.085, .036), (.08, .044), (-.08, .044), (-.085, .036))], "Red", 16),
             ring("Eye", (0, .56, 0), .055, .018, "MetalDark", (0, 90, 0), 18, 8)]
    for s in (1, -1):   # barbs, so it looks like it hooks on
        parts.append(tube("Barb", [((s * .080, -.635, 0), .028, .026), ((s * .135, -.580, 0), .023, .021), ((s * .165, -.520, 0), .005, .005)], "Metal", 8))
    # Rope wound round the shaft, with the end tied to the ring.
    n = 5 * 9
    coil = [((math.cos(i / 9 * 2 * math.pi) * .058, .20 + .20 * i / n, math.sin(i / 9 * 2 * math.pi) * .058), .025, .025) for i in range(n + 1)]
    parts.append(tube("Coil", coil, "Trim", 7))
    parts.append(tube("Tie", [((.058, .40, 0), .025, .025), ((.070, .44, -.05), .025, .025), ((.03, .52, -.07), .025, .025), ((0, .56, -.05), .022, .022)], "Trim", 8))
    return join(parts, "rope_spear")


def freeze_ray():
    parts = [tube("Body", [((0, y, .48), r, r) for y, r in
                           [(.34, .06), (.33, .13), (.24, .18), (.05, .19), (-.10, .16), (-.18, .10), (-.36, .085), (-.37, .05)]], "Trim", 24),
             box("Grip", (0, .17, .22), (.12, .17, .36), "Blue", .05, 3, rot=(-14, 0, 0)),
             ring("Guard", (0, .0, .27), .085, .02, "Blue", (0, 90, 0), 20, 8),
             ball("Muzzle", (0, -.42, .48), (.12, .10, .12), "Ice", 20, 12),
             ball("Tank", (0, .10, .70), (.12, .17, .12), "Ice", 20, 12)]
    for i, y in enumerate((-.21, -.27, -.33)):
        parts.append(ring("Coil", (0, y, .48), .125 - i * .014, .022, "Blue", (90, 0, 0), 24, 8))
    for s in (1, -1):
        parts.append(extrude("Fin", [(0, 0), (.0, .16), (.22, .24), (.16, 0)], .03, "Blue", (s * .16, .16, .46), (0, 0, 90), .01))
    return join(parts, "freeze_ray")


def swapper():
    parts = [ball("Orb", (0, 0, .45), (.20, .20, .20), "Trim", 24, 14)]
    for k, mat in ((0, "Pink"), (180, "Blue")):
        pts = [math.radians(k + 20 + i * 11) for i in range(12)]
        parts.append(tube("Arc", [((math.cos(a) * .37, 0, .45 + math.sin(a) * .37), .062, .062) for a in pts], mat, 12))
        a = pts[-1]
        tip = Vector((math.cos(a) * .37, 0, .45 + math.sin(a) * .37))
        forward = Vector((-math.sin(a), 0, math.cos(a)))
        parts.append(tube("Arrow", [(tip - forward * .02, .15, .10), (tip, .155, .105), (tip + forward * .20, .012, .012)], mat, 16))
    return join(parts, "swapper")


def energy_drink():
    parts = [cylinder("Can", (0, 0, .40), .20, .20, .62, "Blue", 32, .05),
             cylinder("BottomRim", (0, 0, .08), .165, .185, .06, "Metal", 32, .015),
             cylinder("TopRim", (0, 0, .72), .185, .165, .06, "Metal", 32, .015),
             box("Tab", (0, -.03, .765), (.06, .13, .018), "MetalDark", .007, 2)]
    bolt = [(.03, .20), (-.11, -.02), (-.02, -.02), (-.05, -.20), (.11, .05), (.02, .05), (.07, .20)]
    for turn in (0, 180):
        a = math.radians(turn)
        parts.append(extrude("Bolt", bolt, .05, "Yellow", (math.sin(a) * .20, -math.cos(a) * .20, .41), (0, 0, turn), .012))
    return join(parts, "energy_drink")


def first_aid_kit():
    """Green plus, because the red cross is a protected sign."""
    k = .20
    plus = [(-.065, k), (.065, k), (.065, .065), (k, .065), (k, -.065), (.065, -.065), (.065, -k), (-.065, -k), (-.065, -.065), (-k, -.065), (-k, .065), (-.065, .065)]
    parts = [box("Case", (0, 0, .32), (.80, .36, .60), "White", .11, 4),
             extrude("Seam", [(sx * .30 + math.cos(a) * .11, sy * .08 + math.sin(a) * .11) for sx, sy, q in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270))
                              for a in (math.radians(q + i * 18) for i in range(6))], .035, "Leaf", (0, 0, .47), (90, 0, 0), .008),
             tube("Handle", [((math.cos(a) * .15, 0, .60 + math.sin(a) * .13), .032, .032) for a in (math.radians(i * 20) for i in range(10))], "Leaf", 12)]
    for s in (1, -1):
        parts += [extrude("Plus", plus, .06, "Leaf", (0, s * .175, .30), bevel=.018), box("Latch", (s * .27, -.185, .47), (.09, .05, .11), "Yellow", .018, 3)]
        for x in (-.355, .355):
            parts.append(ball("Bumper", (x, s * .135, .08), (.075, .075, .075), "Yellow", 14, 8))
    return join(parts, "first_aid_kit")


def shield_bubble():
    """A shield floating in a see-through bubble. The bubble is its own material, so the game can hide the rest or the bubble."""
    def shape(k):
        side = [(0, .27), (.10, .235), (.21, .225), (.215, .05), (.17, -.10), (.09, -.21), (0, -.28)]
        return [(x * k, z * k) for x, z in side + [(-x, z) for x, z in side[-2:0:-1]]]
    star = [((.105 if i % 2 == 0 else .050) * math.sin(math.radians(i * 36)), (.105 if i % 2 == 0 else .050) * math.cos(math.radians(i * 36))) for i in range(10)]
    parts = [extrude("Rim", shape(1), .09, "Trim", (0, 0, .43), bevel=.03), extrude("Face", shape(.80), .13, "Blue", (0, 0, .43), bevel=.03)]
    for turn in (0, 180):
        parts.append(extrude("Star", star, .03, "Yellow", (0, -.066 if turn == 0 else .066, .45), (0, 0, turn), .008))
    parts += [ball("Bubble", (0, 0, .43), (.42, .42, .42), "Bubble", 32, 20), ball("Glint", (-.17, -.265, .64), (.075, .02, .040), "White", 14, 8, (28, 38, -33)),
              ball("Glint", (-.255, -.265, .545), (.022, .012, .022), "White", 10, 6)]
    return join(parts, "shield_bubble")


def smoke_bomb():
    parts = [ball("Bomb", (0, 0, .30), (.30, .30, .30), "Dark", 28, 18), cylinder("Cap", (0, 0, .605), .115, .105, .10, "Yellow", 24, .025),
             tube("Fuse", [((x, 0, z), .024, .024) for x, z in ((0, .63), (.01, .72), (.06, .79), (.13, .81), (.18, .77))], "Wood", 10),
             ball("Glow", (.195, 0, .755), (.042, .042, .042), "Orange", 12, 8), ball("Glint", (-.13, -.215, .45), (.055, .018, .035), "White", 14, 8, (32, 30, -30))]
    # A puff of smoke on the front and back.
    for s in (1, -1):
        for x, z, r in ((0, .30, .095), (.10, .275, .070), (-.10, .275, .070), (.045, .36, .062), (-.05, .35, .056)):
            y = math.sqrt(.30 ** 2 - x ** 2 - (z - .30) ** 2)
            parts.append(ball("Puff", (x, s * (y - .005), z), (r, .028, r), "Smoke", 16, 8, (0, 0, s * math.degrees(math.asin(x / .3)))))
    return join(parts, "smoke_bomb")


def balloons():
    """Three on strings. The origin is the knot, where the hand goes."""
    parts = [ball("Knot", (0, 0, 0), (.026, .026, .026), "Trim", 10, 6)]
    for x, y, z, r, mat in ((-.175, .02, .70, .155, "Red"), (.170, .05, .74, .155, "Blue"), (.01, -.11, .84, .165, "Yellow")):
        skin = ball("Balloon", (0, 0, 0), (r, r, r * 1.15), mat, 20, 14)
        for v in skin.data.vertices:   # narrower towards the neck
            k = 1 - .28 * max(0, -v.co.z / (r * 1.15)) ** 2
            v.co = Vector((x + v.co.x * k, y + v.co.y * k, z + v.co.z))
        neck = z - r * 1.15
        parts += [skin, tube("Neck", [((x, y, neck + .012), .014, .014), ((x, y, neck - .022), .028, .028)], mat, 10),
                  ball("Glint", (x - r * .42, y - r * .74, z + r * .52), (.030, .014, .045), "White", 10, 6, (24, 24, -30)),
                  tube("String", [((x * k, y * k, (neck - .02) * h), .006, .006) for k, h in ((0, 0), (.45, .3), (.85, .7), (1, 1))], "Trim", 6)]
    return join(parts, "balloons")


def air_horn():
    """The can is the grip, so the origin is its middle. The trumpet points towards -Y."""
    parts = [cylinder("Can", (0, 0, -.02), .052, .052, .20, "Red", 22, .016), cylinder("Label", (0, 0, -.025), .0545, .0545, .075, "Trim", 22, .004),
             cylinder("Neck", (0, 0, .095), .040, .026, .04, "Metal", 18, .008), ball("Button", (0, .035, .165), (.032, .032, .022), "Red", 14, 8),
             box("Valve", (0, .005, .130), (.062, .105, .050), "Dark", .018, 3)]
    outside = ((-.03, .026), (-.10, .030), (-.17, .044), (-.23, .075), (-.265, .118), (-.274, .124))
    inside = ((-.274, .120), (-.262, .108), (-.23, .066), (-.17, .034), (-.12, .020))
    bell = tube("Inside", [((0, y, .135), r, r) for y, r in inside], "Orange", 26, cap=False)
    side = bell.data.polygons[0]
    if side.normal.dot(side.center - Vector((0, side.center.y, .135))) > 0:   # seen from the inside
        bell.data.flip_normals()
    parts += [tube("Trumpet", [((0, y, .135), r, r) for y, r in outside], "Yellow", 26, cap=False), bell,
              ball("Throat", (0, -.12, .135), (.024, .012, .024), "Dark", 12, 6)]
    parts.append(ring("Rim", (0, -.273, .135), .122, .012, "Yellow", (90, 0, 0), 26, 8))
    return join(parts, "air_horn")


def giant_fist():
    """Boxing glove that punches towards -Y (forwards in Unity)."""
    parts = [ball("Fist", (0, -.10, .46), (.32, .30, .29), "Red", 28, 16),
             ball("Knuckles", (0, -.24, .52), (.30, .20, .20), "Red", 24, 14),
             ball("Thumb", (-.27, -.13, .42), (.10, .20, .12), "Red", 18, 12, (0, 0, -14)),
             cylinder("Cuff", (0, .24, .44), .22, .245, .26, "Trim", 28, .05, (90, 0, 0)),
             ring("Lace", (0, .16, .44), .222, .03, "Yellow", (90, 0, 0)),
             ring("Edge", (0, .36, .44), .215, .035, "Yellow", (90, 0, 0))]
    return join(parts, "giant_fist")


# ---------- The big pick-ups, which only the Unity game has ----------

def shrunk(obj, k, at=(0, 0, 0), turn=(0, 0, 0)):
    """A bigger model as part of a small one."""
    obj.data.transform(Matrix.Translation(at) @ euler(turn) @ Matrix.Scale(k, 4))
    return obj


def storm_curse():
    """The storm itself, still small enough to carry, with a bolt already on its way out."""
    cloud = shrunk(storm_cloud(), .082, (0, 0, .58))
    bolt = [(.07, .24), (-.13, -.02), (-.02, -.02), (-.08, -.30), (.13, .05), (.03, .05), (.12, .24)]
    return join([cloud, extrude("Bolt", [(x * 1.05, z * 1.05) for x, z in bolt], .07, "Lightning", (0, 0, .24), bevel=.014)], "storm_curse")


def meteor_shower():
    """Three of them in a bunch."""
    parts = [shrunk(meteor(), k, at, turn) for k, at, turn in ((.50, (0, 0, .34), (0, 0, 0)), (.30, (.30, .06, .52), (0, 14, 70)), (.27, (-.30, .03, .60), (0, -12, 150)))]
    return join(parts, "meteor_shower")


def homing_chicken():
    """A hen in flying goggles with a rocket on her back. She flies towards -Y."""
    z = .40
    parts = [tube("Hen", [((0, y, z + lift), a, b) for y, a, b, lift in ((.34, .03, .03, .06), (.30, .12, .12, .04), (.16, .22, .22, .01), (-.04, .25, .25, 0), (-.20, .20, .21, .03), (-.30, .135, .145, .09), (-.36, .125, .13, .13))], "White", 26),
             ball("Head", (0, -.42, z + .18), (.155, .165, .165), "White", 24, 16), ball("Breast", (0, -.12, z - .10), (.17, .20, .16), "Trim", 20, 12),
             tube("Beak", [((0, y, z + h), a, b) for y, h, a, b in ((-.55, .17, .070, .055), (-.64, .155, .050, .040), (-.74, .13, .006, .006))], "Orange", 14),
             ball("Wattle", (0, -.555, z + .055), (.032, .028, .06), "Red", 12, 8)]
    for y, h, r in ((-.33, .345, .055), (-.42, .375, .070), (-.51, .345, .050)):
        parts.append(ball("Comb", (0, y, z + h), (.028, .055, r), "Red", 14, 8))
    strap = ring("Strap", (0, -.45, z + .215), .158, .020, "Dark", (72, 0, 0), 28, 8)
    parts.append(strap)
    for s in (1, -1):
        parts += [ring("Goggle", (s * .075, -.575, z + .225), .062, .020, "Yellow", (90, 0, s * 20), 22, 8), ball("Glass", (s * .075, -.570, z + .225), (.058, .028, .058), "Ice", 16, 10, (0, 0, s * 20)),
                  ball("Pupil", (s * .060, -.598, z + .215), (.022, .012, .030), "Eye", 12, 8),
                  tube("Brow", [((s * .015, -.615, z + .270), .014, .014), ((s * .125, -.585, z + .325), .018, .018)], "Eye", 8),
                  ball("Wing", (s * .27, .0, z + .03), (.045, .21, .12), "White", 18, 12, (-16, 0, s * 20)), ball("Tip", (s * .285, .13, z + .06), (.034, .15, .075), "Trim", 14, 8, (-20, 0, s * 20)),
                  tube("Leg", [((s * .09, .14, z - .19), .022, .022), ((s * .10, .34, z - .24), .018, .018)], "Orange", 10)]
        for a in (-24, 0, 24):
            d = Vector((math.sin(math.radians(a)), math.cos(math.radians(a)), -.1))
            parts.append(tube("Toe", [(Vector((s * .10, .33, z - .24)), .015, .015), (Vector((s * .10, .33, z - .24)) + d * .10, .008, .008)], "Orange", 8))
    up = z + .30   # the rocket
    parts += [tube("Tube", [((0, y, up), r, r) for y, r in ((-.16, .02), (-.12, .060), (-.02, .092), (.06, .098), (.34, .098), (.36, .085))], "Red", 24), ring("Band", (0, .08, up), .099, .016, "Trim", (90, 0, 0), 24, 8),
              cylinder("Nozzle", (0, .385, up), .075, .095, .07, "MetalDark", 22, .01, (90, 0, 0)),
              tube("Flame", [((0, y, up), r, r) for y, r in ((.41, .060), (.48, .085), (.58, .065), (.72, .004))], "Flame", 16), tube("Core", [((0, y, up + .004), r, r) for y, r in ((.41, .035), (.47, .050), (.54, .034), (.62, .003))], "FlameLight", 12)]
    for i in range(3):
        parts.append(box("Fin", (math.sin(math.radians(i * 120 - 120 + 60)) * .13, .30, up + math.cos(math.radians(i * 120 - 120 + 60)) * .13), (.022, .13, .10), "Yellow", .008, 2, (0, i * 120 - 60, 0)))
    return join(parts, "homing_chicken")


def hot_potato():
    """It knows what it's about to do. The fuse burns on top."""
    rnd = random.Random(4)
    spud = ball("Potato", (0, 0, .38), (.30, .25, .36), "Wood", 28, 20, (0, 7, 0))
    for v in spud.data.vertices:
        n = v.co - Vector((0, 0, .38))
        v.co += n * (.05 * math.sin(n.x * 11 + 1) * math.cos(n.z * 9) + .03 * math.sin(n.y * 13))
    parts = [spud]
    for x, z, r in ((.17, .56, .030), (-.20, .30, .034), (.13, .16, .028), (-.10, .62, .024)):
        y = -.25 * math.sqrt(max(0, 1 - (x / .30) ** 2 - ((z - .38) / .36) ** 2))
        for side in (1, -1):
            parts.append(ball("Spot", (x * side, y * side, z), (r, .014, r * .6), "CoatDark", 12, 8))
    for s in (1, -1):
        parts += [ball("Eye", (s * .095, -.232, .44), (.064, .032, .074), "White", 18, 12), ball("Pupil", (s * .078, -.258, .425), (.026, .014, .034), "Eye", 12, 8),
                  tube("Brow", [((s * .02, -.272, .490), .018, .018), ((s * .16, -.225, .555), .022, .022)], "Eye", 10)]
    parts.append(tube("Mouth", [((x, -.262 + abs(x) * .18, z), .016, .020) for x, z in ((-.10, .25), (-.05, .285), (0, .295), (.05, .285), (.10, .25))], "Eye", 10))
    parts += [cylinder("Cap", (.02, 0, .745), .075, .065, .07, "MetalDark", 22, .012),
              tube("Fuse", [((x, 0, z), .022, .022) for x, z in ((.02, .76), (.03, .85), (.08, .92), (.15, .94))], "Trim", 10), ball("Spark", (.17, 0, .935), (.060, .060, .060), "FlameLight", 14, 10)]
    for i in range(5):
        a = math.radians(i * 72)
        parts.append(tube("Ray", [(Vector((.17 + math.cos(a) * .06, 0, .935 + math.sin(a) * .06)), .020, .020), (Vector((.17 + math.cos(a) * .125, 0, .935 + math.sin(a) * .125)), .003, .003)], "Ember", 8))
    return join(parts, "hot_potato")


def earthshaker():
    """A plunger to lean on, with the ground already jumping."""
    parts = [box("Box", (0, 0, .26), (.56, .44, .40), "Red", .06, 4), box("Foot", (0, 0, .06), (.66, .54, .09), "Dark", .03, 3), box("Lid", (0, 0, .47), (.50, .38, .06), "Dark", .02, 3),
             cylinder("Rod", (0, 0, .64), .035, .035, .34, "Metal", 18, .006), tube("Handle", capsule_rings((-.24, 0, .82), (.24, 0, .82), .050, .050, 2), "Yellow", 18)]
    for s in (1, -1):
        for i, r in enumerate((.055, .115, .175)):
            parts.append(tube("Wave", [((math.cos(a) * r, s * .225, .20 + math.sin(a) * r), .017, .017) for a in (math.radians(25 + k * 13) for k in range(11))], "Yellow", 10))
        parts.append(ball("Dot", (0, s * .225, .20), (.028, .020, .028), "Yellow", 12, 8))
    return join(parts, "earthshaker")


def rocket_ride():
    """A firework with a saddle, 2 m long and flying towards -Y. The origin is its middle."""
    body = [(-1.02, .006), (-.98, .05), (-.84, .135), (-.66, .205), (-.46, .235), (.52, .235), (.58, .20)]
    parts = [tube("Nose", [((0, y, 0), r, r) for y, r in body[:5]], "Yellow", 30), tube("Body", [((0, y, 0), r, r) for y, r in body[4:]], "Red", 30),
             ring("Band", (0, -.46, 0), .236, .028, "Trim", (90, 0, 0)), ring("Band2", (0, .40, 0), .236, .028, "Trim", (90, 0, 0)),
             tube("Nozzle", [((0, y, 0), r, r) for y, r in ((.56, .15), (.60, .17), (.74, .215))], "MetalDark", 26),
             tube("Saddle", [((0, y, .20 + lift), .17, .055) for y, lift in ((-.24, .10), (-.18, .06), (0, .03), (.18, .05), (.27, .13))], "Coat", 20),
             tube("Bar", capsule_rings((-.24, -.40, .33), (.24, -.40, .33), .032, .032, 2), "Dark", 14), tube("Stem", [((0, -.42, .18), .030, .030), ((0, -.40, .33), .030, .030)], "Metal", 12)]
    star = [((.12 if i % 2 == 0 else .055) * math.sin(math.radians(i * 36)), (.12 if i % 2 == 0 else .055) * math.cos(math.radians(i * 36))) for i in range(10)]
    for s in (1, -1):
        parts.append(extrude("Star", star, .04, "Yellow", (s * .235, .10, 0), (0, 0, s * 90), .008))
    for i in range(4):
        a = i * 90 + 45
        fin = extrude("Fin", [(0, 0), (.30, .16), (.30, .46), (0, .36)], .045, "Yellow", bevel=.012)   # x is outwards, and z is backwards
        fin.data.transform(Matrix.Rotation(math.radians(a), 4, "Y") @ Matrix.Translation((.20, .24, 0)) @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))
        fin.data.flip_normals()
        parts.append(fin)
    return join(parts, "rocket_ride")


def trick_box():
    """Just like the real thing until you look twice: the question marks are upside down."""
    real = item_box()
    for v in real.data.vertices:
        v.co = Vector((-v.co.x, v.co.y, 1 - v.co.z))   # half a turn about the way it faces
    return join([real], "trick_box")


def magic_mirror():
    """Held by its handle. It shines on both sides."""
    z = .58
    parts = [cylinder("Back", (0, 0, z), .27, .27, .07, "Yellow", 40, .02, (90, 0, 0)), ring("Frame", (0, 0, z), .275, .045, "Yellow", (90, 0, 0), 44, 12),
             tube("Handle", [((0, 0, h), r, r) for h, r in ((.28, .045), (.22, .038), (.08, .042), (.02, .060), (-.02, .035))], "Yellow", 20), ball("Gem", (0, -.01, .285), (.052, .052, .052), "Purple", 16, 10)]
    for s in (1, -1):
        parts += [cylinder("Glass", (0, s * .036, z), .235, .235, .012, "Ice", 40, .004, (90, 0, 0)),
                  tube("Glint", [((-.10, s * .046, z - .10), .012, .006), ((.06, s * .046, z + .13), .020, .006), ((.08, s * .046, z + .16), .010, .006)], "White", 8),
                  tube("Glint2", [((.0, s * .046, z - .13), .008, .005), ((.12, s * .046, z + .06), .012, .005)], "White", 8)]
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        parts.append(ball("Jewel", (math.sin(a) * .318, 0, z + math.cos(a) * .318), (.030, .034, .030), ("Red", "Purple")[i % 2], 12, 8))
    parts += [tube("Wing", [((s * .05, 0, z + .30), .030, .028), ((s * .12, 0, z + .37), .035, .026), ((s * .22, 0, z + .40), .008, .010)], "Yellow", 12) for s in (1, -1)]
    return join(parts, "magic_mirror")


# ---------- Hats. The origin is the runner's neck joint, 0.98 m up. ----------
TOP = .275  # centre of the head above that joint


def crown():
    n, r0, r1 = 7, .262, .315
    parts = [ring("Base", (0, 0, TOP + .175), .275, .035, "Yellow")]
    for i in range(n):
        a = 2 * math.pi * i / n
        d = Vector((math.sin(a), -math.cos(a), 0))
        lo, hi = d * r0 + Vector((0, 0, TOP + .17)), d * r1 + Vector((0, 0, TOP + .44))
        parts.append(tube("Point", [(lo, .135, .026), (lo.lerp(hi, .35), .115, .026), (lo.lerp(hi, .7), .055, .022), (hi, .015, .015)], "Yellow", 16))
        parts.append(ball("Ball", hi, (.034, .034, .034), "Yellow", 12, 8))
        parts.append(ball("Gem", d * (r0 + .035) + Vector((0, 0, TOP + .235)), (.036, .036, .036), ("Red", "Blue", "Purple")[i % 3], 12, 8))
    return join(parts, "crown")


def traffic_cone():
    z = TOP + .16
    prof = lambda t: .325 - .27 * t
    parts = [box("Foot", (0, 0, z), (.86, .86, .07), "Orange", .03, 3)]
    bands = [(0, .30, "Orange"), (.30, .52, "Trim"), (.52, .72, "Orange"), (.72, .86, "Trim"), (.86, 1, "Orange")]
    for t0, t1, mat in bands:
        parts.append(tube("Cone", [((0, 0, z + t * .82), prof(t), prof(t)) for t in (t0, (t0 + t1) / 2, t1)], mat, 32))
    parts.append(ball("Tip", (0, 0, z + .82), (.055, .055, .03), "Orange", 16, 8))
    return join(parts, "traffic_cone")


def propeller_cap():
    z = TOP + .14
    parts = []
    for i in range(6):
        # Six coloured wedges make the dome.
        bm = bmesh.new()
        rows = []
        for r in range(9):
            e = r / 8 * math.pi / 2
            rows.append([bm.verts.new((math.cos(a) * math.cos(e) * .305, math.sin(a) * math.cos(e) * .285, z + math.sin(e) * .33))
                         for a in (math.radians(i * 60 + j * 10) for j in range(7))] if r < 8 else [bm.verts.new((0, 0, z + .33))])
        for a, b in zip(rows, rows[1:]):
            for j in range(6):
                bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]) if len(b) > 1 else (a[j], a[j + 1], b[0]))
        parts.append(finish(bm, "Wedge", ("Red", "Yellow", "Blue")[i % 3]))
    parts += [tube("Band", [((0, 0, z + h), .31 + o, .29 + o) for h, o in ((-.03, -.01), (-.025, .008), (.02, .008), (.025, -.01))], "Dark", 36),
              ball("Peak", (0, -.33, z - .005), (.22, .17, .025), "Red", 24, 8, (-8, 0, 0)),
              tube("Stem", capsule_rings((0, 0, z + .30), (0, 0, z + .42), .022, .022, 1, 2), "Metal", 10),
              ball("Nub", (0, 0, z + .44), (.035, .035, .03), "Yellow", 12, 8)]
    for s in (1, -1):
        parts.append(ball("Blade", (s * .15, 0, z + .43), (.14, .055, .014), "Yellow", 16, 8, (s * 16, 0, 0)))
    return join(parts, "propeller_cap")


def chicken_hat():
    z = TOP + .12
    parts = [tube("Body", [((0, 0, z + h), r, r * .95) for h, r in
                           [(-.02, .29), (.0, .318), (.08, .325), (.18, .30), (.28, .245), (.36, .17), (.41, .08), (.42, .02)]], "White", 32),
             tube("Beak", [((0, -.27, z + .17), .085, .05), ((0, -.33, z + .165), .07, .042), ((0, -.42, z + .15), .012, .012)], "Orange", 16),
             ball("Wattle", (0, -.315, z + .07), (.035, .03, .06), "Red", 14, 10)]
    for y, h, r in ((-.12, .40, .07), (0, .45, .085), (.12, .41, .07)):
        parts.append(ball("Comb", (0, y, z + h), (.035, r, r), "Red", 16, 10))
    for s in (1, -1):
        parts.append(ball("Eye", (s * .125, -.255, z + .23), (.032, .02, .04), "Eye", 14, 8))
        parts.append(ball("Wing", (s * .315, .04, z + .08), (.04, .13, .09), "Trim", 18, 10, (20, 0, 0)))
    return join(parts, "chicken_hat")


def wizard_hat():
    z = TOP + .15
    parts = [tube("Brim", [((0, 0, z + h), r, r) for h, r in ((-.02, .40), (-.012, .47), (.01, .475), (.03, .40), (.05, .30))], "Purple", 40),
             tube("Cone", [((0, y, z + h), r, r) for h, r, y in ((.03, .305, 0), (.15, .25, 0), (.32, .175, .01), (.48, .11, .05), (.60, .055, .12), (.66, .012, .18))], "Purple", 28),
             tube("Band", [((0, 0, z + h), r, r) for h, r in ((.045, .300), (.05, .312), (.11, .288), (.115, .275))], "Yellow", 36)]
    for a, h, r, size in ((0, .22, .222, .06), (75, .30, .186, .045), (-70, .20, .230, .045), (150, .26, .205, .05), (-140, .33, .175, .045)):
        d = Vector((math.sin(math.radians(a)), -math.cos(math.radians(a)), 0))
        pts = [(math.sin(math.radians(k * 36)) * size * (1 if k % 2 == 0 else .48), math.cos(math.radians(k * 36)) * size * (1 if k % 2 == 0 else .48)) for k in range(10)]
        parts.append(extrude("Star", pts, .035, "Yellow", d * r + Vector((0, 0, z + h)), (-18, 0, a), .006))
    return join(parts, "wizard_hat")


def viking_helmet():
    z = TOP + .10
    parts = [tube("Dome", [((0, 0, z + math.sin(e) * .30), math.cos(e) * .318 + .004, math.cos(e) * .298 + .004)
                           for e in (math.radians(k * 10) for k in range(9))], "Metal", 36),
             tube("Rim", [((0, 0, z + h), .325 + o, .305 + o) for h, o in ((-.03, -.01), (-.025, .008), (.045, .008), (.05, -.01))], "Yellow", 36),
             box("Ridge", (0, 0, z + .17), (.06, .60, .30), "Yellow", .03, 3)]
    for i in range(10):
        a = math.radians(i * 36 + 18)
        parts.append(ball("Rivet", (math.cos(a) * .335, math.sin(a) * .315, z + .01), (.022, .022, .022), "Metal", 10, 6))
    for s in (1, -1):
        path = [(.29, .10, .075), (.38, .12, .070), (.47, .17, .060), (.53, .26, .046), (.545, .36, .028), (.53, .44, .006)]
        parts.append(tube("Horn", [((s * x, 0, z + h), r, r) for x, h, r in path], "Trim", 18))
        parts.append(ring("HornBase", (s * .325, 0, z + .11), .074, .020, "Yellow", (0, 80, 0), 24, 10))
    return join(parts, "viking_helmet")


def top_hat():
    z = TOP + .16
    parts = [tube("Brim", [((0, 0, z + h), r, r) for h, r in ((-.015, .36), (-.01, .415), (.012, .418), (.02, .36), (.022, .27))], "Dark", 40),
             tube("Crown", [((0, 0, z + h), r, r) for h, r in ((.0, .275), (.10, .268), (.30, .275), (.44, .298), (.455, .285), (.46, .20))], "Dark", 36),
             tube("Band", [((0, 0, z + h), r, r) for h, r in ((.022, .27), (.026, .286), (.105, .280), (.11, .26))], "Red", 36)]
    return join(parts, "top_hat")


def watermelon_helmet():
    z = TOP + .10
    parts = [tube("Rind", [((0, 0, z + math.sin(e) * .33), math.cos(e) * .335 + .003, math.cos(e) * .315 + .003)
                           for e in (math.radians(k * 9) for k in range(10))], "Leaf", 40),
             tube("Edge", [((0, 0, z + h), .335 + o, .315 + o) for h, o in ((-.035, -.02), (-.03, .0), (.0, .004), (.005, -.02))], "Trim", 40),
             tube("Stalk", [((0, 0, z + .31), .03, .03), ((.01, 0, z + .37), .022, .022), ((.05, 0, z + .41), .02, .02)], "Wood", 10)]
    for i in range(9):
        a0 = i * 40
        pts = []
        for k in range(8):
            e, a = math.radians(4 + k * 10.5), math.radians(a0 + (5 if k % 2 else -5))
            pts.append(((math.cos(a) * math.cos(e) * .334, math.sin(a) * math.cos(e) * .314, z + math.sin(e) * .329), .022 * (1 - k / 11), .012))
        parts.append(tube("Stripe", [(p, w, w) for p, w, _ in pts], "GrassDark", 8))
    return join(parts, "watermelon_helmet")


# ---------- Face accessories. Same origin as hats. ----------

def glasses(name, lens, frame):
    parts = []
    for s in (1, -1):
        parts += [ring("Frame", (s * .108, -.278, TOP + .015), .092, .016, frame, (90, 0, s * 14), 32, 10),
                  ball("Lens", (s * .108, -.280, TOP + .015), (.088, .010, .088), lens, 24, 10, (0, 0, s * 14)) if lens else None,
                  tube("Arm", capsule_rings((s * .198, -.250, TOP + .03), (s * .305, .03, TOP + .01), .014, .014, 2, 2), frame, 10)]
    parts.append(tube("Bridge", capsule_rings((-.024, -.292, TOP + .03), (.024, -.292, TOP + .03), .014, .014, 2, 2), frame, 10))
    return join([p for p in parts if p], name)


def moustache():
    parts = []
    for s in (1, -1):
        path = [(.004, -.275, -.088, .030), (.045, -.280, -.094, .040), (.090, -.268, -.100, .032), (.130, -.250, -.088, .020), (.150, -.240, -.062, .012), (.150, -.236, -.040, .004)]
        parts.append(tube("Half", [((s * x, y, TOP + z), r, r * .8) for x, y, z, r in path], "Hair", 14))
    return join(parts, "moustache")


# ---------- Track markers and scenery ----------

def arch(name, accent, chequered):
    parts = []
    for s in (1, -1):
        parts += [cylinder("Foot", (s * 4.4, 0, .15), .50, .42, .3, "Dark", 28, .06),
                  cylinder("Post", (s * 4.4, 0, 2.2), .22, .22, 4.2, "Trim", 24, .04),
                  ball("Knob", (s * 4.4, 0, 4.95), (.30, .30, .30), "Yellow", 20, 12)]
        for z in (.9, 1.9, 2.9):
            parts.append(cylinder("Band", (s * 4.4, 0, z), .245, .245, .42, accent, 24, .04))
    if chequered:
        cols, rows = 18, 3
        cw = 8.6 / cols
        parts.append(box("Board", (0, 0, 4.15), (8.9, .22, 1.5), accent, .08))
        for c in range(cols):
            for r in range(rows):
                for s in (1, -1):
                    parts.append(box("Check", (-4.3 + (c + .5) * cw, s * .115, 4.15 + (r - 1) * .43), (cw, .03, .43),
                                     "Dark" if (c + r) % 2 else "White", 0))
    else:
        parts.append(box("Board", (0, 0, 4.15), (8.9, .26, 1.1), accent, .10))
        for i in range(-3, 4):
            for s in (1, -1):
                parts.append(extrude("Chevron", [(-.28, -.05), (0, .25), (.28, -.05), (.28, -.28), (0, .02), (-.28, -.28)], .05, "Trim",
                                     (i * 1.15, s * .14, 4.17), bevel=.012))
    return join(parts, name)


def flag():
    parts = [cylinder("Base", (0, 0, .06), .26, .20, .12, "Dark", 24, .03),
             tube("Pole", capsule_rings((0, 0, .1), (0, 0, 2.3), .04, .04, 2), "Trim", 12),
             ball("Top", (0, 0, 2.38), (.09, .09, .09), "Yellow", 16, 10)]
    rings = []
    for i in range(12):
        t = i / 11
        rings.append(((.04 + t * 1.0, math.sin(t * 5) * .09 * t, 1.98 - t * .05), .02, .30 * (1 - t * .45)))
    cloth = tube("Cloth", [(c, b, a) for c, a, b in rings], "Blue", 12, power=5)
    return join(parts + [cloth], "checkpoint_flag")


def tree():
    parts = [tube("Trunk", [((0, 0, 0), .26, .26), ((0, 0, .15), .19, .19), ((.03, 0, .8), .15, .15), ((.0, 0, 1.6), .12, .12)], "Wood", 14)]
    for x, y, z, r, m in [(0, 0, 2.05, .85, "Leaf"), (.52, .1, 1.75, .55, "Leaf"), (-.50, -.12, 1.80, .58, "Leaf"),
                          (.12, -.35, 2.35, .55, "LeafLight"), (-.18, .28, 2.55, .52, "LeafLight")]:
        parts.append(ball("Leaves", (x, y, z), (r, r, r * .88), m, 20, 12))
    return join(parts, "tree_round")


def pine():
    parts = [cylinder("Trunk", (0, 0, .35), .17, .14, .7, "Wood", 14, .02)]
    for i, (z, r, h) in enumerate([(.55, .95, 1.0), (1.15, .76, .95), (1.75, .55, .95)]):
        parts.append(tube("Tier", [((0, 0, z), r * .80, r * .80), ((0, 0, z + .012), r * .96, r * .96), ((0, 0, z + .07), r, r),
                                   ((0, 0, z + h * .5), r * .55, r * .55), ((0, 0, z + h), .05, .05)], "LeafLight" if i == 2 else "Leaf", 18))
    return join(parts, "tree_pine")


def rocks():
    rnd = random.Random(4)
    parts = []
    for x, y, r in [(0, 0, .55), (.62, .12, .34), (-.48, -.28, .26)]:
        o = ball("Rock", (0, 0, 0), (1, 1, 1), "Rock", 9, 6)
        for v in o.data.vertices:
            v.co = Vector((x, y, r * .55)) + v.co * r * rnd.uniform(.85, 1.12)
        for p in o.data.polygons:
            p.use_smooth = False
        parts.append(o)
    return join(parts, "rocks")


def crystal_cluster(name, mat, seed):
    rnd = random.Random(seed)
    parts = [shard((0, 0, -.1), .24, 1.75, mat, (4, -5, 0))]
    for i in range(6):
        a = math.radians(i * 60 + rnd.uniform(-18, 18))
        lean = rnd.uniform(20, 42)
        parts.append(shard((math.cos(a) * .26, math.sin(a) * .26, -.08), rnd.uniform(.10, .17), rnd.uniform(.65, 1.2), mat, (-math.sin(a) * lean, math.cos(a) * lean, 0)))
    parts += [ball("Foot", (math.cos(a) * .36, math.sin(a) * .36, 0), (.3, .26, .16), "SlateDark", 8, 5) for a in (.4, 2.3, 4.2)]
    return join(parts, name)


def toadstool(x, y, h, r, lean=0):
    """Glowing from under the cap."""
    top = (x + lean, y, h)
    parts = [tube("Stalk", [((x, y, 0), r * .34, r * .34), ((x + lean * .3, y, h * .4), r * .2, r * .2), (top, r * .24, r * .24)], "Stalk", 12),
             tube("Cap", [((top[0], y, h - r * .10), r * .9, r * .9), ((top[0], y, h), r, r), ((top[0], y, h + r * .28), r * .86, r * .86),
                          ((top[0], y, h + r * .52), r * .54, r * .54), ((top[0], y, h + r * .62), r * .12, r * .12)], "Cap", 20)]
    for i in range(6):
        a = i * 2.4
        k = .62 if i % 2 else .3
        parts.append(ball("Spot", (top[0] + math.cos(a) * r * k, y + math.sin(a) * r * k, h + r * (.40 if k > .5 else .57)), (r * .14, r * .14, r * .07), "CapLight", 8, 5))
    return parts


def mushroom():
    return join(toadstool(0, 0, 1.5, .8, .12), "mushroom")


def mushrooms():
    return join(toadstool(0, 0, 1.0, .5, .08) + toadstool(.55, .2, .6, .34, .05) + toadstool(-.45, .25, .45, .28, -.05) + toadstool(.1, -.5, .34, .22, .02), "mushrooms")


def stalagmite():
    rnd = random.Random(11)
    parts = []
    for x, y, h, r in [(0, 0, 2.1, .46), (.52, .12, 1.15, .32), (-.42, -.22, .8, .28)]:
        rings = [((x + rnd.uniform(-.03, .03), y, h * t), r * (1 - t) ** .75 * rnd.uniform(.88, 1.1) + .03, r * (1 - t) ** .75 * rnd.uniform(.88, 1.1) + .03) for t in (0, .12, .28, .45, .62, .8, 1)]
        o = tube("Spike", rings, "SlateDark" if h < 2 else "Slate", 9)
        for p in o.data.polygons:
            p.use_smooth = False
        parts.append(o)
    return join(parts, "stalagmite")


def lantern():
    parts = [cylinder("Foot", (0, 0, .05), .22, .18, .1, "DirtDark", 12), tube("Post", capsule_rings((0, 0, .05), (0, 0, 1.6), .065, .055, 2), "Wood", 10),
             tube("Arm", capsule_rings((0, 0, 1.52), (.5, 0, 1.62), .045, .04, 2), "Wood", 10),
             cylinder("Lid", (.46, 0, 1.45), .17, .05, .10, "Dark", 12, .01), cylinder("Light", (.46, 0, 1.28), .11, .12, .24, "Lamp", 12, .02),
             cylinder("Dish", (.46, 0, 1.14), .15, .15, .05, "Dark", 12, .01)]
    return join(parts, "lantern")


def mine_cart():
    """Full of crystals, on a bit of track along Y."""
    parts = [box("Tub", (0, 0, .62), (.86, 1.2, .56), "MetalDark", .05, 2, taper=.84), box("Rim", (0, 0, .90), (.94, 1.28, .09), "Metal", .03, 2), box("Load", (0, 0, .90), (.78, 1.1, .12), "SlateDark", .04, 2)]
    for s in (1, -1):
        parts.append(box("Rail", (s * .36, 0, .05), (.07, 1.9, .09), "Metal", .015, 2))
        for e in (1, -1):
            parts.append(cylinder("Wheel", (s * .38, e * .38, .24), .17, .17, .08, "Dark", 16, .015, (0, 90, 0)))
    parts += [box("Tie", (0, y, .02), (1.0, .16, .06), "Wood", .015, 2) for y in (-.75, -.25, .25, .75)]
    for x, y, h, m, a, b in [(0, .1, .7, "Crystal", 8, -10), (.2, -.25, .5, "CrystalPink", 20, 18), (-.2, -.1, .5, "Crystal", 5, -28), (.1, .38, .45, "CrystalPink", -24, 8)]:
        parts.append(shard((x, y, .88), .11, h, m, (a, b, 0)))
    return join(parts, "mine_cart")


def bones():
    """A skull and what's left of the rest."""
    parts = [ball("Skull", (0, 0, .27), (.27, .30, .25), "Bone", 16, 10), box("Jaw", (0, -.22, .10), (.28, .26, .16), "Bone", .05, 2)]
    parts += [ball("Socket", (s * .11, -.25, .29), (.075, .06, .085), "Eye", 10, 7) for s in (1, -1)]
    parts += bone((.55, .1, .08), .75, 25) + bone((-.5, .15, .08), .7, 110) + bone((.1, .5, .08), .6, 170)
    return join(parts, "bones")


def cloud():
    return join([ball("Puff", (x, y, z), (r, r * .8, r * .72), "White", 20, 12) for x, y, z, r in
                 [(0, 0, 0, 1.2), (1.2, .1, -.18, .85), (-1.25, 0, -.2, .9), (.55, -.2, .55, .8), (-.55, .1, .45, .75), (2.0, 0, -.35, .5), (-2.05, 0, -.38, .5)]],
                "cloud")


def kennel():
    """Doorway towards -Y, big enough for the dog."""
    def arch_shape(w, h):
        r = w / 2
        return [(-r, 0)] + [(-math.cos(a) * r, h - r + math.sin(a) * r) for a in (math.radians(i * 15) for i in range(13))] + [(r, 0)]

    parts = [box("Base", (0, 0, .07), (1.62, 1.92, .14), "MetalDark", .05), box("Walls", (0, 0, .55), (1.36, 1.66, .90), "Red", .06)]
    gable = [(-.67, 0), (.67, 0), (0, .60)]
    parts.append(extrude("Gable", gable, 1.62, "Red", (0, 0, .94), bevel=.03))
    for i in range(1, 4):   # planks
        for s in (1, -1):
            parts.append(box("Plank", (s * .682, 0, .14 + i * .20), (.03, 1.60, .025), "Trim", .008, 2))
    slope = math.degrees(math.atan2(.60, .67))
    for s in (1, -1):
        parts.append(box("Roof", (s * .44, 0, 1.225), (1.14, 1.98, .11), "Blue", .045, 3, rot=(0, s * slope, 0)))
    parts.append(tube("Ridge", capsule_rings((0, -1.0, 1.60), (0, 1.0, 1.60), .075, .075, 1, 3), "Yellow", 12))
    parts += [extrude("Frame", arch_shape(.98, 1.02), .10, "Trim", (0, -.83, .13), bevel=.03),
              extrude("Door", arch_shape(.80, .92), .10, "Eye", (0, -.85, .135), bevel=.01)]
    # A bone over the door.
    parts.append(tube("Bone", capsule_rings((-.13, -.86, 1.29), (.13, -.86, 1.29), .035, .035, 1, 2), "White", 10))
    for x in (-.15, .15):
        for z in (-.035, .035):
            parts.append(ball("Knuckle", (x, -.86, 1.29 + z), (.05, .045, .05), "White", 10, 7))
    return join(parts, "kennel")


GROUPS = {
    "hazards": [hammer, hammer_frame, fan_body, fan_blades, storm_cloud, lightning_bolt, meteor, *traps.PARTS,
                *(lambda s=s, make=make: make(*s) for s in platform_sizes()["spikes"] for make in (traps.spikes, traps.spike_plate))],
    "items": [item_box, banana, freeze_ray, swapper, energy_drink, giant_fist, bow, arrow, pistol, sniper, rope_spear, first_aid_kit, shield_bubble, smoke_bomb, balloons, air_horn,
              storm_curse, meteor_shower, homing_chicken, hot_potato, earthshaker, rocket_ride, trick_box, magic_mirror],
    "hats": [crown, traffic_cone, propeller_cap, chicken_hat, wizard_hat, viking_helmet, top_hat, watermelon_helmet],
    "face": [lambda: glasses("glasses", None, "Dark"), lambda: glasses("sunglasses", "Dark", "Dark"), moustache],
    "scenery": [lambda: arch("start_arch", "Blue", False), lambda: arch("finish_arch", "Red", True), flag, tree, pine, rocks, cloud, kennel,
                lambda: crystal_cluster("crystals", "Crystal", 2), lambda: crystal_cluster("crystal_pink", "CrystalPink", 5), mushroom, mushrooms, stalagmite, lantern, mine_cart, bones],
    "platforms": [lambda s=s, make=make: make(*s) for kind, make in
                  (("grass", grass_platform), ("rock", rock_platform), ("dogs", dogs_platform), ("den", den_platform), ("crumbling", crumbling_platform), ("sliding", sliding_platform), ("wall", wall), *traps.PLATFORMS.items())
                  for s in platform_sizes()[kind]],
}


def lineup(makers, gap, path, turn=0, **view):
    """Render models side by side, each turned by `turn` degrees."""
    reset()
    x, objs = 0, []
    for make in makers:
        o = make()
        o.data.transform(Matrix.Rotation(math.radians(turn), 4, "Z"))
        lo, hi = (min(v.co.x for v in o.data.vertices), max(v.co.x for v in o.data.vertices))
        o.location.x = x - lo
        x += hi - lo + gap
        objs.append(o)
    for o in objs:
        o.location.x -= (x - gap) / 2
    render(path, **view)


def previews(group):
    if group == "items":
        lineup([item_box, banana, freeze_ray, swapper, energy_drink, giant_fist, first_aid_kit, shield_bubble, smoke_bomb, balloons], .35, "items.png",
               target=(0, 0, .42), distance=23, size=(1800, 460), yaw=-14, pitch=12, lens=70)
        lineup([storm_curse, meteor_shower, homing_chicken, hot_potato, earthshaker, rocket_ride, trick_box, magic_mirror], .3, "powers.png", turn=-28,
               target=(0, 0, .42), distance=24, size=(1800, 460), yaw=-14, pitch=12, lens=70)
        lineup([bow, arrow, pistol, sniper, rope_spear, air_horn], .2, "weapons.png", turn=55, target=(0, 0, 0), distance=16, size=(1800, 520), yaw=-8, pitch=12, lens=70)
    elif group == "hats":
        lineup(GROUPS["hats"], .3, "hats.png", target=(0, 0, .78), distance=20, size=(1800, 460), yaw=-10, pitch=10, lens=80)
    elif group == "face":
        lineup(GROUPS["face"], .3, "face.png", target=(0, 0, .28), distance=6, size=(1200, 400), yaw=-14, pitch=6, lens=80)
    elif group == "hazards":
        lineup([hammer_frame, fan_body, fan_blades, flag], .8, "hazards.png", target=(0, 0, 2.1), distance=26, size=(1400, 700), yaw=-18, pitch=10)
        lineup([storm_cloud, lightning_bolt, meteor], 1.5, "storm.png", target=(0, 0, 4), distance=50, size=(1200, 800), yaw=-18, pitch=4)
        lineup([traps.sweeper_hub, traps.saw, traps.cannon, traps.cannon_ball, traps.boulder, traps.geyser, traps.flame_pipe, traps.flame_jet, traps.laser_post, traps.stomper, traps.ram, lambda: traps.spikes(5, 3.8), lambda: traps.spike_plate(5, 3.8)],
               .5, "traps.png", turn=-35, target=(0, 0, .6), distance=78, size=(1900, 560), yaw=-10, pitch=16)
        lineup([lambda make=make: make(5, 5) for make in traps.PLATFORMS.values()], .8, "trap_platforms.png", target=(0, 0, -.5), distance=108, size=(1900, 560), yaw=-14, pitch=30)
    elif group == "platforms":
        lineup([lambda: grass_platform(16, 10), lambda: dogs_platform(16, 10), lambda: crumbling_platform(6, 6), lambda: sliding_platform(8, 8), lambda: wall(16, 1, 7)], 2.0,
               "platforms.png", target=(0, 0, -1.5), distance=112, size=(1400, 700), yaw=-20, pitch=24)
    elif group == "scenery":
        lineup([tree, pine, rocks, kennel, cloud], .6, "scenery.png", target=(0, 0, 1.4), distance=26, size=(1400, 600), yaw=-12, pitch=8)
        lineup(GROUPS["scenery"][-8:] + [lambda: rock_platform(6, 6), lambda: den_platform(12, 10)], .5, "cave.png", target=(0, 0, .6), distance=72, size=(1800, 560), yaw=-14, pitch=16)


if __name__ == "__main__":
    # Pass group names to build only those, e.g. `python props.py items hats`, and `only=kennel,rocks` for single models.
    only = [n for a in sys.argv[1:] if a.startswith("only=") for n in a[5:].split(",")]
    for group in [a for a in sys.argv[1:] if not a.startswith("only=")] or GROUPS:
        if group == "platforms" and not only:  # sizes no map uses any more
            for old in os.listdir(os.path.join(MODELS, group)):
                os.remove(os.path.join(MODELS, group, old))
        for make in GROUPS[group]:
            reset()
            obj = make()
            if only and obj.name not in only:
                continue
            export([obj], f"{group}/{obj.name}.fbx")
            print(f"{group}/{obj.name}: {triangles(obj)} triangles")
        previews(group)
