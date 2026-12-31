"""Renders a transparent icon for every upgrade and pick-up. File names match the ids in core/Runtime."""
import math
import os
import sys

import bpy  # must come before bmesh and mathutils
import bmesh
from mathutils import Matrix, Vector

import props
from kit import ROOT, ball, box, capsule_rings, cylinder, extrude, finish, join, render, reset, ring, tube


def shoe(main="Shoe", accent="ShoeAccent", x=0.0, z=0.0, k=1.0, tall=False):
    """A side-on trainer (or boot) pointing left."""
    def p(a, b, c):
        return (x + a * k, b * k, z + c * k)
    parts = [ball("Upper", p(-.05, 0, .10), (.46 * k, .20 * k, .20 * k), main),
             ball("Heel", p(.24, 0, .16), (.21 * k, .19 * k, .24 * k), main),
             ball("Toe", p(-.36, 0, .03), (.20 * k, .19 * k, .15 * k), accent),
             box("Sole", p(-.04, 0, -.10), (1.06 * k, .42 * k, .13 * k), accent, .06 * k, 4)]
    if tall:
        parts += [tube("Shaft", [(p(.24, 0, c), r * k, r * k) for c, r in ((.10, .18), (.30, .20), (.52, .21), (.60, .20))], main, 24),
                  ring("Cuff", p(.24, 0, .60), .19 * k, .055 * k, accent)]
    else:
        parts += [ring("Collar", p(.24, 0, .36), .14 * k, .045 * k, accent)]
    for i in range(3):
        parts.append(tube("Lace", capsule_rings(p(-.16 + i * .09, -.13, .27 + i * .03), p(-.16 + i * .09, .13, .27 + i * .03), .025 * k, .025 * k, 2, 2), accent, 8))
    return parts


def arrow_up(x, z, k, mat, y=0.0):
    pts = [(-.30, .0), (0, .34), (.30, .0), (.13, .0), (.13, -.34), (-.13, -.34), (-.13, .0)]
    return extrude("Arrow", [(a * k, b * k) for a, b in pts], .16 * k, mat, (x, y, z), bevel=.03 * k)


def chevron(x, z, k, mat, turn=0):
    pts = [(-.40, -.16), (0, .20), (.40, -.16), (.40, -.38), (0, -.04), (-.40, -.38)]
    return extrude("Chevron", [(a * k, b * k) for a, b in pts], .18 * k, mat, (x, 0, z), (0, turn, 0), .04 * k)


def streaks(x, zs, length=.34, mat="Yellow"):
    return [tube("Streak", capsule_rings((x, 0, z), (x + length * f, 0, z), .035, .02, 3, 3), mat, 10) for z, f in zs]


def glove(x=0.0, z=0.0, k=1.0, mat="Skin"):
    """An open hand, palm to the camera."""
    def p(a, b, c):
        return Vector((x + a * k, b * k, z + c * k))
    parts = [ball("Palm", p(0, 0, 0), (.26 * k, .13 * k, .27 * k), mat)]
    for a, h in ((-.17, .40), (0, .47), (.17, .40)):
        parts.append(tube("Finger", capsule_rings(p(a * .9, 0, .14), p(a * 1.25, 0, h), .092 * k, .085 * k, 3), mat, 16))
    parts.append(tube("Thumb", capsule_rings(p(.16, 0, -.06), p(.38, -.02, .10), .09 * k, .08 * k, 3), mat, 16))
    return parts


def coil(x, z0, z1, r, turns, mat, w=.035):
    n = int(turns * 14)
    return tube("Coil", [((x + math.cos(i / 14 * 2 * math.pi) * r, math.sin(i / 14 * 2 * math.pi) * r, z0 + (z1 - z0) * i / n), w, w)
                         for i in range(n + 1)], mat, 10)


def quick_feet():
    return shoe(x=-.08) + streaks(.56, ((.30, .7), (.10, 1), (-.10, .8)))


def spring_socks():
    return [tube("Sock", [((.12, 0, .62), .19, .19), ((.12, 0, .30), .175, .175), ((.10, 0, .10), .18, .18), ((.02, 0, -.04), .18, .18),
                          ((-.16, 0, -.10), .165, .16), ((-.32, 0, -.11), .14, .13), ((-.42, 0, -.11), .05, .05)], "Trim", 26),
            ring("Stripe1", (.12, 0, .55), .185, .04, "Red"), ring("Stripe2", (.12, 0, .42), .180, .04, "Red"),
            coil(.02, -.62, -.26, .20, 3, "Metal", .04), box("Pad", (.02, 0, -.66), (.56, .5, .08), "MetalDark", .03)]


def air_legs():
    parts = shoe(z=-.08)
    for i, (l, a) in enumerate(((.52, 30), (.42, 8), (.30, -16))):
        d = Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a))))
        c = Vector((.30, -.24, .12)) + d * l * .5
        parts.append(ball("Feather", c, (l * .55, .05, .085), "Ice", 20, 10, (0, -a, 0)))
    return parts


def gym_membership():
    parts = [tube("Bar", capsule_rings((-.62, 0, 0), (.62, 0, 0), .055, .055, 2), "Metal", 16)]
    for s in (1, -1):
        parts += [cylinder("Big", (s * .36, 0, 0), .36, .36, .16, "Red", 32, .05, (0, 90, 0)),
                  cylinder("Small", (s * .51, 0, 0), .25, .25, .12, "Dark", 32, .04, (0, 90, 0))]
    return parts


def quick_recovery():
    outline = []
    for i in range(48):
        t = (i + .5) / 48 * 2 * math.pi
        outline.append((.036 * 16 * math.sin(t) ** 3, .036 * (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))))
    # Puff the outline up by shrinking it towards the middle at the front and back.
    bm = bmesh.new()
    loops = []
    for j in range(1, 14):
        a = j / 14 * math.pi
        loops.append([bm.verts.new((x * math.sin(a) ** .5, -math.cos(a) * .24, (z - .05) * math.sin(a) ** .5 + .05)) for x, z in outline])
    for p, q in zip(loops, loops[1:]):
        for k in range(48):
            bm.faces.new((p[k], p[(k + 1) % 48], q[(k + 1) % 48], q[k]))
    for loop in (loops[0], loops[-1]):
        mid = bm.verts.new((0, loop[0].co.y, .05))
        for k in range(48):
            bm.faces.new((mid, loop[k], loop[(k + 1) % 48]))
    w, l = .065, .22
    plus = [(-w, l), (w, l), (w, w), (l, w), (l, -w), (w, -w), (w, -l), (-w, -l), (-w, -w), (-l, -w), (-l, w), (-w, w)]
    return [finish(bm, "Heart", "Red"), extrude("Plus", plus, .12, "White", (0, -.24, .06), bevel=.015)]


def racing_shoes():
    parts = shoe("Red", "Yellow", x=-.10)
    for z, l, w in ((.22, .46, .13), (.02, .60, .16)):
        parts.append(tube("Flame", [((.36 + l * f, 0, z + .05 * math.sin(f * 5)), w * r, w * r) for f, r in ((0, .6), (.2, 1), (.5, .75), (.8, .35), (1, .05))], "Orange", 16))
        parts.append(tube("Core", [((.40 + l * .6 * f, -.09, z + .02), w * .6 * r, w * .6 * r) for f, r in ((0, .6), (.3, 1), (.7, .6), (1, .05))], "Yellow", 14))
    return parts


def long_arms():
    path = [(-.62, -.42), (-.34, -.46), (-.10, -.30), (-.16, -.06), (.06, .08), (.24, .10)]
    parts = [tube("Arm", [((x, 0, z), .095, .095) for x, z in path], "Skin", 18), ring("Cuff", (-.50, 0, -.45), .11, .045, "ShoeAccent", (0, 90, 0))]
    hand = join(glove(0, 0, .72), "Glove")
    hand.rotation_euler = (0, math.radians(68), 0)
    hand.location = (.42, 0, .13)
    return parts + [hand]


def itchy_palms():
    parts = glove(0, -.10, 1.05)
    for x, z, k in ((-.50, .30, 1), (.56, .42, 1.1), (-.46, -.30, .8), (.50, -.30, .8)):
        bolt = [(.03, .20), (-.11, -.02), (-.02, -.02), (-.05, -.20), (.11, .05), (.02, .05), (.07, .20)]
        parts.append(extrude("Bolt", [(a * k, b * k) for a, b in bolt], .07, "Yellow", (x, 0, z), (0, x * 40, 0), .014))
    return parts


def heavy_boots():
    return shoe("MetalDark", "Dark", tall=True, z=-.16) + [ball("Rivet", (-.05 + .16 * i, -.21, .02 - .16), (.035, .03, .035), "Yellow", 12, 8) for i in range(-1, 3)]


def big_pockets():
    parts = [box("Pack", (0, 0, 0), (.82, .42, .96), "Orange", .18, 5), box("Pocket", (0, -.24, -.20), (.56, .20, .38), "Yellow", .08, 4),
             box("Flap", (0, -.18, .24), (.72, .22, .34), "Red", .09, 4), box("Buckle", (0, -.31, .10), (.13, .05, .15), "Metal", .03, 3),
             tube("Handle", [((math.cos(a) * .16, 0, .46 + math.sin(a) * .16), .035, .035) for a in (math.radians(i * 20) for i in range(10))], "Dark", 10)]
    for s in (1, -1):
        parts.append(box("Side", (s * .44, 0, -.22), (.16, .30, .36), "Yellow", .06, 3))
    return parts


def double_jump():
    return [chevron(0, .28, 1.05, "Yellow"), chevron(0, -.14, 1.05, "Orange"), ball("Puff", (-.24, 0, -.56), (.17, .12, .12), "White"),
            ball("Puff", (.24, 0, -.56), (.17, .12, .12), "White"), ball("Puff", (0, 0, -.52), (.20, .14, .14), "White")]


def shockwave():
    parts = [ring("Outer", (0, 0, 0), .62, .055, "Blue", (62, 0, 0), 48), ring("Middle", (0, 0, 0), .42, .05, "Ice", (62, 0, 0), 40)]
    star = [((.34 if i % 2 == 0 else .17) * math.sin(i * math.pi / 8), (.34 if i % 2 == 0 else .17) * math.cos(i * math.pi / 8)) for i in range(16)]
    return parts + [extrude("Burst", star, .14, "Yellow", (0, -.10, .14), bevel=.02)]


def umbrella():
    parts = []
    for i in range(8):
        bm = bmesh.new()
        rows = []
        for j in range(8):
            e = j / 7 * math.radians(82)
            row = []
            for k in range(7):
                a = math.radians(i * 45 + k * 7.5)
                dip = .07 * math.sin(e) ** 4 * math.sin(k / 6 * math.pi)  # scalloped hem
                row.append(bm.verts.new((math.sin(e) * .66 * math.cos(a), math.sin(e) * .66 * math.sin(a), .08 + math.cos(e) * .46 + dip)))
            rows.append(row)
        for p, q in zip(rows, rows[1:]):
            for k in range(6):
                bm.faces.new((p[k], p[k + 1], q[k + 1], q[k]))
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        parts.append(finish(bm, "Panel", "Pink" if i % 2 else "Trim"))
    pole = [(0, .60), (0, .20), (0, -.20), (0, -.48), (.02, -.58), (.09, -.65), (.18, -.63), (.22, -.55)]
    return parts + [tube("Pole", [((x, 0, z), .032, .032) for x, z in pole], "Wood", 12)]


def moon_boots():
    outer = [(math.cos(a) * .66, math.sin(a) * .66) for a in (math.radians(50 + i * 13) for i in range(21))]
# The inner circle passes through both tips of the outer arc.
    inner = [(.30 + math.cos(a) * .521, math.sin(a) * .521) for a in (math.radians(283.8 - i * 207.6 / 20) for i in range(1, 20))]
    return [extrude("Moon", outer + inner, .16, "Yellow", (-.04, .30, .02), bevel=0)] + shoe("Trim", "Purple", x=.12, z=-.28, k=.78, tall=True)


def grappling_hook():
    parts = [tube("Shank", capsule_rings((0, 0, -.42), (0, 0, .34), .055, .055, 3), "Metal", 14), ring("Eye", (0, 0, .45), .10, .038, "Metal", (90, 0, 0))]
    for d in (Vector((1, 0, 0)), Vector((-1, 0, 0)), Vector((0, -1, 0))):
        path = [(0, -.42, .055), (.14, -.52, .058), (.32, -.46, .055), (.42, -.28, .048), (.44, -.12, .010)]
        parts.append(tube("Claw", [(d * r + Vector((0, 0, z)), w, w) for r, z, w in path], "Metal", 14))
    rope = [(.0, .55), (.12, .64), (.32, .60), (.40, .42), (.56, .34), (.66, .46)]
    return parts + [tube("Rope", [((x, .02, z), .042, .042) for x, z in rope], "Wood", 12)]


def rocket_legs():
    parts = [tube("Body", [((0, 0, z), r, r) for z, r in ((-.36, .15), (-.33, .20), (-.10, .245), (.15, .24), (.34, .18))], "Trim", 32),
             tube("Nose", [((0, 0, z), r, r) for z, r in ((.33, .184), (.46, .13), (.58, .06), (.63, .01))], "Red", 32),
             ring("Window", (0, -.225, .10), .095, .03, "Red", (90, 0, 0)), ball("Glass", (0, -.215, .10), (.09, .04, .09), "Ice"),
             tube("Flame", [((0, 0, z), r, r) for z, r in ((-.36, .13), (-.46, .16), (-.60, .10), (-.74, .01))], "Orange", 20),
             tube("Core", [((0, -.08, z), r, r) for z, r in ((-.38, .08), (-.46, .10), (-.56, .05), (-.62, .01))], "Yellow", 16)]
    for x, y in ((.24, 0), (-.24, 0), (0, -.24)):
        flat = [(0, .12), (.20, -.10), (.20, -.30), (0, -.18)]
        turn = {(.24, 0): 0, (-.24, 0): 180, (0, -.24): -90}[(x, y)]
        parts.append(extrude("Fin", flat, .07, "Red", (x * .85, y * .85, -.12), (0, 0, turn), .02))
    return parts


def trampoline_butt():
    parts = [ring("Rim", (0, 0, -.30), .60, .075, "Blue", segments=40), cylinder("Mat", (0, 0, -.30), .56, .56, .04, "Dark", 40, .01)]
    for a in (40, 140, 220, 320):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        parts.append(tube("Leg", capsule_rings((c * .56, s * .56, -.34), (c * .60, s * .60, -.66), .04, .04, 2), "Metal", 10))
    return parts + [arrow_up(0, .28, .95, "Yellow")]


def second_breakfast():
    """A fried egg and bacon on a plate."""
    egg = [((.36 + .05 * math.sin(3 * a) + .03 * math.cos(5 * a)) * math.cos(a) + .12, (.33 + .04 * math.cos(2 * a)) * math.sin(a) + .08) for a in (math.radians(i * 12) for i in range(30))]
    parts = [cylinder("Plate", (0, 0, 0), .72, .72, .07, "Blue", 48, .03, (90, 0, 0)), cylinder("Well", (0, -.03, 0), .56, .56, .06, "Ice", 48, .02, (90, 0, 0)),
             extrude("White", egg, .09, "White", (0, -.10, 0), bevel=.035), ball("Yolk", (.10, -.15, .09), (.16, .11, .16), "Yellow")]
    for k in range(2):
        for w, mat, out in ((.075, "Red", 0), (.024, "White", -.02)):
            path = [(-.50 + .13 * i, -.10 + out, -.26 - .15 * k + .04 * (-1) ** i + .02 * i) for i in range(8)]
            parts.append(tube("Bacon", [(p, w, w) for p in path if p[0] ** 2 + p[2] ** 2 < .42], mat, 10))
    return parts


def iron_pants():
    """Riveted metal shorts."""
    shorts = [(-.50, .40), (.50, .40), (.62, -.46), (.12, -.50), (0, -.06), (-.12, -.50), (-.62, -.46)]
    parts = [extrude("Shorts", shorts, .40, "Metal", (0, 0, 0), bevel=.09), box("Belt", (0, 0, .42), (1.08, .46, .15), "MetalDark", .05, 4),
             box("Buckle", (0, -.25, .42), (.24, .08, .20), "Yellow", .04, 3)]
    for x, z in ((-.40, .20), (.40, .20), (-.46, -.05), (.46, -.05), (-.50, -.32), (.50, -.32), (-.24, -.36), (.24, -.36)):
        parts.append(ball("Rivet", (x, -.21, z), (.05, .04, .05), "Yellow", 14, 8))
    return parts


def fast_healer():
    """A sticking plaster with speed streaks."""
    parts = [tube("Plaster", capsule_rings((-.36, 0, 0), (.36, 0, 0), .24, .24, 4), "Skin", 28), box("Pad", (0, -.04, 0), (.36, .46, .40), "White", .05, 4),
             box("Up", (0, -.27, 0), (.09, .05, .26), "Red", .02, 3), box("Across", (0, -.275, 0), (.26, .05, .09), "Red", .02, 3)]
    for x in (-.40, .40):
        for z in (-.09, .09):
            parts.append(ball("Hole", (x, -.21, z), (.028, .02, .028), "Orange", 10, 6))
    plaster = join(parts, "Plaster")
    plaster.rotation_euler = (0, math.radians(-32), 0)
    return [plaster] + [tube("Streak", capsule_rings((x, 0, z), (x + l, 0, z - l * .62), .04, .02, 3, 3), "Yellow", 10) for x, z, l in ((-.02, .62, .34), (.26, .62, .28), (-.62, .02, .28))]


def stiff_upper_lip():
    """A smart moustache over a firm mouth."""
    parts = []
    for s in (1, -1):
        path = [(.02, .16, .07), (.14, .20, .15), (.30, .14, .16), (.46, .08, .12), (.58, .16, .08), (.62, .28, .05), (.54, .36, .015)]
        parts.append(tube("Half", [((s * x, 0, z), r, r) for x, z, r in path], "Dark", 20))
    parts.append(tube("Upper", [((x, 0, -.20 + .05 * math.cos(x * 9)), r, r) for x, r in ((-.32, .02), (-.2, .07), (-.08, .09), (0, .075), (.08, .09), (.2, .07), (.32, .02))], "Red", 18))
    parts.append(tube("Lower", [((x, 0, -.35 - .02 * math.cos(x * 5)), r, r) for x, r in ((-.27, .02), (-.14, .085), (0, .105), (.14, .085), (.27, .02))], "Red", 18))
    return parts


def lucky_clover():
    """Four heart-shaped leaves."""
    parts = [tube("Stem", [((x, .03, z), .04, .04) for x, z in ((0, 0), (.04, -.24), (.14, -.46), (.30, -.62))], "GrassDark", 12)]
    heart = []
    for i in range(36):
        t = (i + .5) / 36 * 2 * math.pi
        heart.append((.0215 * 16 * math.sin(t) ** 3, .0215 * (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)) + .37))
    for k in range(4):
        a = math.radians(45 + 90 * k)
        parts.append(extrude("Leaf", [(x * math.cos(a) + z * math.sin(a), z * math.cos(a) - x * math.sin(a)) for x, z in heart], .13, "Leaf", (0, 0, .06), bevel=.012))
    return parts + [ball("Middle", (0, -.07, .06), (.07, .05, .07), "Yellow")]


UPGRADES = [quick_feet, spring_socks, air_legs, gym_membership, quick_recovery, racing_shoes, long_arms, itchy_palms, heavy_boots,
            big_pockets, double_jump, shockwave, umbrella, moon_boots, grappling_hook, rocket_legs, trampoline_butt,
            second_breakfast, iron_pants, fast_healer, stiff_upper_lip, lucky_clover]


def bow_and_arrow():
    """The arrow nocked on the string."""
    parts = [props.bow(), props.arrow()]
    parts[1].location.y = -.34
    return join(parts, "bow_and_arrow")


def lasso():
    """A coil with its loop open above it."""
    def round_(cx, cz, r, start, sweep, n, squash=1.0, y=0.0, drift=0.0):
        return [(cx + math.cos(start + sweep * i / n) * r, y + drift * i / n, cz + math.sin(start + sweep * i / n) * r * squash) for i in range(n + 1)]
    path = round_(-.04, -.34, .30, math.radians(70), 2 * math.pi * 3.72, 110, .80, -.16, .30)
    path += [(.33, .10, -.18), (.42, .02, -.02), (.40, -.02, .12)]
    path += round_(-.02, .36, .46, math.radians(-28), 2 * math.pi, 48, .58)
    return join([tube("Rope", [(p, .030, .030) for p in path], "Wood", 14), ball("Knot", path[-1], (.065, .060, .060), "Orange", 18, 12)], "lasso")

def tipped(make, angle, length=1.0):
    """Point a long item up at an angle, and shorten it, so it fills a square picture."""
    obj = make()
    obj.data.transform(Matrix.Diagonal((1, length, 1, 1)))
    obj.data.transform(Matrix.Rotation(math.radians(-angle), 4, "X"))
    return obj


ITEMS = {"banana": props.banana, "freeze_ray": props.freeze_ray, "swap": props.swapper, "energy_drink": props.energy_drink, "giant_fist": props.giant_fist, "bow": bow_and_arrow,
         "pistol": lambda: tipped(props.pistol, 12), "sniper": lambda: tipped(props.sniper, 32, .68), "rope_spear": lambda: tipped(props.rope_spear, 42, .50),
         "first_aid_kit": props.first_aid_kit, "shield_bubble": props.shield_bubble, "smoke_bomb": props.smoke_bomb,
         "balloons": props.balloons, "air_horn": lambda: tipped(props.air_horn, 10), "lasso": lasso}  # the lasso isn't a pick-up, but is shown with them
ITEM_YAW = {"bow": -70, "freeze_ray": -65, "giant_fist": -50, "pistol": -62, "sniper": -68, "rope_spear": -72, "air_horn": -55}


def icon(name, folder, objs, yaw=-18):
    """Frame the model so it fills the picture whatever its size."""
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    centre = (lo + hi) / 2
    radius = max((p - centre).length for p in pts)
    render(os.path.join(ROOT, "icons", folder, name + ".png"), centre, radius * 6.4, (512, 512), yaw=yaw, pitch=14, lens=100,
           samples=40, transparent=True)


if __name__ == "__main__":
    # Pass ids to render only those, e.g. `python icons.py moon_boots banana`.
    wanted = sys.argv[1:]
    jobs = [("upgrades", f.__name__, f) for f in UPGRADES] + [("items", n, lambda f=f: [f()]) for n, f in ITEMS.items()]
    for folder, name, make in jobs:
        if wanted and name not in wanted:
            continue
        reset()
        icon(name, folder, make(), ITEM_YAW.get(name, -18))
