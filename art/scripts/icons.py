"""Renders a transparent icon for every upgrade, pick-up and power card. File names match the ids in core/Runtime, and in Powers.cs for the cards."""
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



# ---------- Power-Up Showdown's own cards ----------

BOLT = [(.06, .40), (-.22, -.04), (-.04, -.04), (-.10, -.40), (.22, .10), (.04, .10), (.14, .40)]


def bullet(x, z, k=1.0, turn=0, y=0.0, tip="Orange"):
    """Standing up, with its middle at the point, and turned to the right by so many degrees."""
    parts = [tube("Case", [((0, 0, h * k), r * k, r * k) for h, r in ((-.42, .15), (-.41, .175), (-.35, .175), (-.34, .145), (-.31, .145), (-.30, .165), (.10, .165), (.11, .15))], "Yellow", 24),
             tube("Tip", [((0, 0, h * k), r * k, r * k) for h, r in ((.08, .148), (.20, .146), (.32, .115), (.41, .06), (.445, .01))], tip, 24)]
    one = join(parts, "Bullet")
    one.rotation_euler = (0, math.radians(turn), 0)
    one.location = (x, y, z)
    return one


def magazine(x=0.0, z=0.0, k=1.0, turn=0, mat="Blue"):
    """A box of bullets with the top two showing."""
    parts = [extrude("Box", [(-.22 * k, .30 * k), (.22 * k, .30 * k), (.30 * k, -.46 * k), (-.14 * k, -.50 * k)], .26 * k, mat, bevel=.05 * k),
             extrude("Foot", [(-.18 * k, -.44 * k), (.34 * k, -.40 * k), (.35 * k, -.53 * k), (-.18 * k, -.57 * k)], .34 * k, "Dark", bevel=.04 * k)]
    for i in range(3):
        parts.append(extrude("Rib", [(-.13 * k, (.16 - .17 * i) * k), (.20 * k, (.16 - .17 * i) * k), (.21 * k, (.09 - .17 * i) * k), (-.12 * k, (.09 - .17 * i) * k)], .05 * k, "Ice", (.012 * i * k, -.14 * k, 0), bevel=.012 * k))
    for h, out in ((.34, 0), (.48, .03)):
        parts.append(tube("Round", [((a * k + out * k, 0, h * k), r * k, r * k) for a, r in ((-.22, .068), (.06, .068), (.14, .060), (.22, .035), (.26, .006))], "Yellow", 16))
    one = join(parts, "Magazine")
    one.rotation_euler = (0, math.radians(turn), 0)
    one.location = (x, 0, z)
    return one


def flame(x, z, k, lean=0.0, y=0.0):
    """A lick of fire going up."""
    shape = ((0, .10), (.12, .19), (.26, .20), (.44, .14), (.62, .065), (.76, .006))
    return [tube("Flame", [((x + lean * h * h, y, z + h * k), r * k, r * k) for h, r in shape], "Ember", 18),
            tube("Core", [((x + lean * h * h * .36, y - .15 * k, z + (.06 + h * .62) * k), r * .55 * k, r * .55 * k) for h, r in shape], "FlameLight", 16)]


def quick_hands():
    return [magazine(.14, .04, .98, 10)] + streaks(-.78, ((.28, 1.2), (.04, 1.6), (-.20, 1.2)), .36)


def itchy_finger():
    """Three shots, one after another."""
    parts = [bullet(.30 - .40 * i, .26 - .26 * i, 1 - .10 * i, 90) for i in range(3)]
    return parts + [tube("Streak", capsule_rings((-.14 - .40 * i, 0, .26 - .26 * i), (-.42 - .40 * i, 0, .26 - .26 * i), .04, .018, 3, 3), "Ice", 10) for i in range(2)]


def bandolier():
    parts, n = [], 7
    for i in range(n):
        a = math.radians(-36 + 72 * i / (n - 1))
        x, z = math.sin(a) * 1.15, 1.02 - math.cos(a) * 1.15
        parts.append(bullet(x, z + .03, .62, -math.degrees(a), -.06, "Red"))
    path = [(math.sin(a) * 1.15, .05, 1.02 - math.cos(a) * 1.15) for a in (math.radians(-46 + 92 * i / 24) for i in range(25))]
    belt = tube("Belt", [(p, .125, .045) for p in path], "Coat", 14, power=4)
    loops = tube("Loop", [((x, -.15, z), .05, .022) for x, _, z in path[2:-2]], "CoatDark", 10, power=4)
    return parts + [belt, loops]


def steady_hands():
    """A target with one neat bunch in the middle."""
    parts = [cylinder("Face", (0, .03 * -i, 0), r, r, .07, mat, 48, .015, (90, 0, 0)) for i, (r, mat) in enumerate(((.66, "Red"), (.50, "White"), (.34, "Red"), (.18, "Yellow")))]
    for x, z in ((-.05, .05), (.06, .02), (-.01, -.07)):
        parts.append(ball("Hole", (x, -.13, z), (.042, .02, .042), "Dark", 14, 8))
    return parts


def dash():
    return [extrude("Chevron", [(a * .95 + x, b * .95) for a, b in ((-.22, .52), (.06, .52), (.34, 0), (.06, -.52), (-.22, -.52), (.06, 0))], .22, mat, bevel=.045)
            for x, mat in ((-.52, "Ice"), (-.04, "Crystal"), (.44, "Blue"))] + streaks(-1.02, ((.24, 1), (-.24, 1)), .30)


def hot_barrel():
    parts = [tube("Barrel", [((h, 0, -.16), r, r) for h, r in ((-.66, .17), (-.64, .19), (.44, .19), (.45, .24), (.64, .24), (.66, .20), (.655, .12), (.50, .11))], "MetalDark", 28, cap=False),
             cylinder("Bore", (.53, 0, -.16), .13, .13, .04, "Dark", 24, .005, (0, 90, 0))]
    for i in range(3):
        parts.append(ring("Glow", (-.34 + .27 * i, 0, -.16), .195, .035, "Ember", (0, 90, 0)))
    return parts + flame(-.38, .02, .72, -.10) + flame(-.02, .04, .96, -.12) + flame(.34, .02, .66, -.10)


def heavy_rounds():
    """One enormous bullet in an iron band."""
    return [bullet(0, 0, 1.45, 14, tip="Red")] + [box("Weight", (-.06, -.02, -.26), (.60, .52, .26), "MetalDark", .05, 4, (0, 14, 0))] + [
        ball("Rivet", (-.06 + .18 * s, -.28, -.26 - .045 * s), (.04, .03, .04), "Yellow", 12, 8) for s in (-1, 1)]


def patched_up():
    """Two plasters crossed."""
    made = []
    for turn, y in ((45, .06), (-45, -.10)):
        parts = [tube("Plaster", capsule_rings((-.46, 0, 0), (.46, 0, 0), .19, .19, 4), "Skin", 28), box("Pad", (0, -.03, 0), (.34, .37, .33), "White", .05, 4)]
        parts += [ball("Hole", (s * (.34 + d), -.165, z), (.026, .02, .026), "Orange", 10, 6) for s in (1, -1) for d in (0, .13) for z in (-.07, .07)]
        one = join(parts, "Plaster")
        one.rotation_euler = (0, math.radians(turn), 0)
        one.location = (0, y, 0)
        made.append(one)
    w, l = .055, .15
    plus = [(-w, l), (w, l), (w, w), (l, w), (l, -w), (w, -w), (w, -l), (-w, -l), (-w, -w), (-l, -w), (-l, w), (-w, w)]
    return made + [extrude("Plus", plus, .07, "Red", (0, -.30, 0), bevel=.012)]


def shock_absorber():
    parts = [cylinder("Rod", (0, 0, 0), .10, .10, 1.10, "Metal", 24, .02), cylinder("Body", (0, 0, -.24), .17, .17, .56, "Dark", 28, .03), coil(0, -.46, .44, .27, 4.6, "Red", .058)]
    for z in (-.52, .50):
        parts.append(cylinder("Seat", (0, 0, z), .35, .35, .09, "Yellow", 36, .03))
    for z in (-.68, .66):
        parts.append(ring("Eye", (0, 0, z), .11, .05, "Metal", (90, 0, 0)))
    return parts


def lunch_break():
    """A burger."""
    bun = tube("Top", [((0, 0, z), r, r) for z, r in ((.10, .50), (.11, .58), (.20, .60), (.34, .53), (.46, .37), (.52, .20), (.54, .02))], "Wood", 40)
    frill = [((.60 + .045 * math.sin(a * 9)) * math.cos(a), (.60 + .045 * math.sin(a * 9)) * math.sin(a), .02 + .03 * math.sin(a * 9 + 1)) for a in (math.radians(i * 5) for i in range(73))]
    parts = [bun, tube("Lettuce", [(p, .05, .045) for p in frill], "LeafLight", 10), cylinder("Green", (0, 0, .02), .58, .58, .06, "Leaf", 40, .02),
             cylinder("Patty", (0, 0, -.12), .58, .58, .18, "CoatDark", 40, .07), cylinder("Base", (0, 0, -.32), .56, .54, .18, "Wood", 40, .07),
             extrude("Cheese", [(-.30, 0), (.30, 0), (0, -.20)], .05, "Yellow", (-.06, -.575, -.03), (8, 0, 0), .012)]
    for a, h in ((-100, .40), (-70, .28), (-120, .27), (-88, .22), (-52, .38), (-135, .38)):
        r = (.53 - (h - .22) * .75)
        parts.append(ball("Seed", (math.cos(math.radians(a)) * r, math.sin(math.radians(a)) * r, h + .03), (.035, .03, .055), "Trim", 10, 8))
    return parts


def thirsty_straw():
    """A tall red drink with a heart on it."""
    heart = []
    for i in range(36):
        t = (i + .5) / 36 * 2 * math.pi
        heart.append((.0125 * 16 * math.sin(t) ** 3, .0125 * (13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))))
    return [tube("Cup", [((0, 0, z), r, r) for z, r in ((-.62, .28), (-.60, .31), (.18, .42))], "Red", 36), cylinder("Lid", (0, 0, .22), .46, .46, .10, "White", 36, .035),
            cylinder("Dome", (0, 0, .30), .36, .30, .08, "White", 36, .03), extrude("Heart", heart, .07, "White", (0, -.385, -.20), (-7, 0, 0), .003),
            tube("Straw", [((x, 0, z), .05, .05) for x, z in ((.02, .30), (.10, .62), (.14, .74), (.24, .80), (.46, .84))], "Yellow", 14),
            ball("Drop", (.56, 0, .66), (.055, .055, .075), "Red", 14, 10)]


def fresh_mag():
    """A full magazine, new out of the box."""
    parts = [magazine(0, -.06, 1.06, 0, "Leaf")]
    for x, z, k in ((.54, .46, .20), (-.52, .10, .15), (.56, -.22, .13)):
        star = [((1 if i % 2 == 0 else .36) * k * math.sin(i * math.pi / 4), (1 if i % 2 == 0 else .36) * k * math.cos(i * math.pi / 4)) for i in range(8)]
        parts.append(extrude("Glint", star, .06, "Yellow", (x, -.1, z), bevel=.012))
    return parts


def headhunter():
    """A surprised head with a crosshair on it."""
    parts = [ball("Head", (0, .10, 0), (.40, .38, .42), "Skin", 32, 20), ball("Hair", (0, .18, .16), (.41, .37, .33), "Hair", 28, 16)]
    for s in (1, -1):
        parts += [ball("White", (s * .15, -.25, .04), (.085, .05, .10), "White", 18, 12), ball("Eye", (s * .15, -.295, .04), (.035, .02, .042), "Eye", 12, 8)]
    parts.append(ball("Mouth", (0, -.25, -.19), (.065, .04, .08), "Mouth", 16, 10))
    parts.append(ring("Ring", (-.13, -.42, .03), .52, .05, "Red", (90, 0, 0), 48))
    for x, z in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        parts.append(tube("Tick", capsule_rings((x * .36 - .13, -.42, z * .36 + .03), (x * .68 - .13, -.42, z * .68 + .03), .045, .045, 2), "Red", 12))
    return parts


def heavy_hitter():
    """A mallet coming down."""
    parts = [tube("Handle", capsule_rings((0, 0, -.72), (0, 0, .20), .065, .065, 3), "Wood", 16), cylinder("Head", (0, 0, .30), .27, .27, .78, "Purple", 32, .05, (0, 90, 0)), ball("End", (0, 0, -.74), (.09, .09, .09), "Dark", 16, 10)]
    parts += [ring("Band", (s * .27, 0, .30), .272, .035, "Yellow", (0, 90, 0)) for s in (1, -1)]
    mallet = join(parts, "Mallet")
    mallet.rotation_euler = (0, math.radians(-38), 0)
    star = [((.34 if i % 2 == 0 else .17) * math.sin(i * math.pi / 8), (.34 if i % 2 == 0 else .17) * math.cos(i * math.pi / 8)) for i in range(16)]
    return [mallet, extrude("Smack", star, .10, "Yellow", (-.60, -.05, .02), bevel=.02)]


def overclocked():
    """A cog with lightning through it."""
    teeth = []
    for i in range(10):
        for d, r in ((-11, .50), (-7, .64), (7, .64), (11, .50)):
            a = math.radians(i * 36 + d)
            teeth.append((math.cos(a) * r, math.sin(a) * r))
    return [extrude("Cog", teeth, .20, "MetalDark", bevel=.03), cylinder("Face", (0, -.10, 0), .40, .40, .06, "Dark", 40, .02, (90, 0, 0)), extrude("Bolt", [(a * 1.5, b * 1.5) for a, b in BOLT], .14, "Yellow", (0, -.22, 0), bevel=.025)]


def hard_hat():
    dome = tube("Dome", [((0, 0, z), r, r * 1.12) for z, r in ((-.08, .50), (.04, .50), (.20, .46), (.34, .36), (.43, .22), (.47, .02))], "Yellow", 40)
    parts = [dome, cylinder("Brim", (0, 0, -.10), .58, .55, .07, "Yellow", 44, .03), ball("Peak", (0, -.46, -.12), (.42, .26, .05), "Yellow", 28, 10)]
    for x, h in ((0, .50), (-.19, .455), (.19, .455)):
        parts.append(tube("Rib", [((x, -math.cos(a) * .565 * (1 - abs(x) * .5), -.04 + math.sin(a) * h), .05, .05) for a in (math.radians(i * 9) for i in range(21))], "Orange", 12))
    return parts + [cylinder("Badge", (0, -.60, .10), .11, .11, .05, "White", 24, .015, (72, 0, 0))]


def afterburner():
    """A jet engine at full blast, going up and to the right."""
    parts = [tube("Body", [((0, 0, z), r, r) for z, r in ((-.20, .22), (-.16, .26), (.10, .31), (.36, .30), (.46, .25), (.47, .20), (.40, .17))], "Blue", 36, cap=False),
             ball("Spinner", (0, 0, .42), (.15, .15, .17), "Yellow", 24, 14), cylinder("Inside", (0, 0, .36), .24, .24, .03, "Dark", 32, .005), ring("Lip", (0, 0, .455), .235, .035, "Metal"), ring("Band", (0, 0, -.02), .288, .028, "White"),
             tube("Nozzle", [((0, 0, z), r, r) for z, r in ((-.34, .17), (-.33, .19), (-.18, .235))], "MetalDark", 32),
             tube("Flame", [((0, 0, z), r, r) for z, r in ((-.33, .14), (-.44, .19), (-.62, .17), (-.86, .09), (-1.06, .006))], "Ember", 24),
             tube("Core", [((0, -.10, z), r, r) for z, r in ((-.34, .08), (-.44, .115), (-.58, .095), (-.74, .04), (-.82, .005))], "FlameLight", 20)]
    jet = join(parts, "Jet")
    jet.rotation_euler = (0, math.radians(42), 0)
    return [jet]


POWERS = [quick_hands, itchy_finger, bandolier, steady_hands, dash, hot_barrel, heavy_rounds, patched_up, shock_absorber, lunch_break, thirsty_straw, fresh_mag, headhunter,
          heavy_hitter, overclocked, hard_hat, afterburner]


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
         "balloons": props.balloons, "air_horn": lambda: tipped(props.air_horn, 10), "lasso": lasso,
         "storm_curse": props.storm_curse, "meteor_shower": props.meteor_shower, "homing_chicken": props.homing_chicken, "hot_potato": props.hot_potato, "earthshaker": props.earthshaker,
         "rocket_ride": lambda: tipped(props.rocket_ride, 35, .72), "trick_box": props.trick_box, "magic_mirror": props.magic_mirror}  # the lasso isn't a pick-up, but is shown with them
ITEM_YAW = {"bow": -70, "freeze_ray": -65, "giant_fist": -50, "pistol": -62, "sniper": -68, "rope_spear": -72, "air_horn": -55, "homing_chicken": -48, "rocket_ride": -62}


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
    jobs = [("upgrades", f.__name__, f) for f in UPGRADES] + [("powers", f.__name__, f) for f in POWERS] + [("items", n, lambda f=f: [f()]) for n, f in ITEMS.items()]
    for folder, name, make in jobs:
        if wanted and name not in wanted:
            continue
        reset()
        icon(name, folder, make(), ITEM_YAW.get(name, -18))
