"""The arena's guns, what they shoot and the hands that hold them. They go straight into the Unity project.

`python guns.py` builds everything and `python guns.py kettle grandad` just those. `python guns.py draw <folder>` then `paste <folder>` make previews/guns.png.
`python guns.py icon Sword Bat` draws those for the wardrobe, and without names every one of them. `python guns.py vote` draws the guns for the vote, by name or all of them.

The grip is the origin and the barrel points towards -Y, as in props.py, so the runner's right is -X. A gun is a Body, any moving parts with
their origin where they turn, and three empties: Muzzle (the end of the barrel), Sight (the point the eye lines up with) and Hold (the left hand).
"""
import math
import os
import re
import struct
import subprocess
import sys

import bpy  # noqa: F401  (must come before mathutils)
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

import hands
import runner
import kit
from kit import PALETTE, PREVIEWS, ROOT, ball, box, capsule_rings, cylinder, export, extrude, join, render, reset, ring, triangles, tube

kit.MODELS = os.path.join(ROOT, "..", "unity", "Assets", "models")

PALETTE.update({
    "Ink": "23274A", "Plate": "3A4290", "Cream": "FFF3DA", "HiVis": "FF7A1F", "Lime": "9BE34A", "Pea": "C4F56A", "Pod": "4FA83A", "Cyan": "35C8F0", "Teal": "1FA79A",
    "Steel": "B9C4D4", "Gold": "F2B632", "Copper": "DB7F47", "CopperDark": "A9552E", "Walnut": "8A4B2A", "Gum": "F0628C", "Tooth": "FFF9EC", "Violet": "7B4FD8",
    "Rose": "FF9CC2", "Sky": "8FE3FF", "Post": "E2352F", "Vinyl": "1B1D30", "Scale": "7FB2CC", "Belly": "E8F1F2", "Fin": "4C7F9E", "Coffee": "5A3524", "Bean": "3A2118",
    "Sleeve": "FF5A4F", "Hen": "A03DF0", "HenDark": "7524C4", "HenPale": "C98BFF", "Crust": "D9964A", "Crumb": "FBE0A8",
})


# ---------- Short ways to say where things are. y runs along the gun (minus is forwards) and z is up. ----------

def block(y, z, long, tall, wide, mat, turn=0, bevel=.02, x=0, taper=1.0):
    return box("Block", (x, y, z), (wide, long, tall), mat, bevel, 3, rot=(turn, 0, 0), taper=taper)


def pipe(z, mat, *rings, x=0, sides=20):
    """A round part along the barrel from pairs of (y, radius)."""
    return tube("Pipe", [((x, y, z), r, r) for y, r in rings], mat, sides)


def bore(y, z, r, x=0, mat="Vinyl"):
    """The dark hole at the end of a barrel."""
    return cylinder("Bore", (x, y, z), r, r, .012, mat, 18, .002, (90, 0, 0))


def wheel(y, z, r, thick, mat, x=0, bevel=.008, sides=24):
    """A disc facing sideways."""
    return cylinder("Wheel", (x, y, z), r, r, thick, mat, sides, min(bevel, thick * .4), (0, 90, 0))


def rod(a, b, r, mat, r2=None, sides=10):
    return tube("Rod", capsule_rings(a, b, r, r if r2 is None else r2, 1, 3), mat, sides)


def side(points, wide, mat, x=0, bevel=.012):
    """A flat shape seen from the side, from (y, z) points."""
    return extrude("Side", [(y, z) for y, z in points], wide, mat, (x, 0, 0), (0, 0, 90), bevel)


def grip(mat, butt=None, tall=.19, lean=12, wide=.060, deep=.078):
    """In the middle of the hand that mitten_grip makes, so they all have to be this shape where it is."""
    parts = [block(.02, -.035, deep, tall, wide, mat, lean, .026)]
    if butt:
        parts.append(block(.02 + math.sin(math.radians(lean)) * tall * .53, -.035 - tall * .50, deep + .022, .036, wide + .016, butt, lean, .016))
    return parts


def trigger(mat="Gold", guard=None, y=-.046):
    """Where on_grip has its forefinger, so this has to stay there as well."""
    parts = [tube("Trigger", [((0, y, .052), .011, .013), ((0, y - .012, .018), .011, .013), ((0, y - .006, -.014), .008, .009)], mat, 8)]
    if guard:
        parts.append(tube("Guard", [((0, y - .026 - math.cos(a) * .066, .045 - math.sin(a) * .098), .010, .012) for a in (math.radians(i * 180 / 8) for i in range(9))], guard, 8))
    return parts


def upright(y, low, high, long, wide, mat, x=0, bevel=.003):
    """A block standing between two heights."""
    return block(y, (low + high) / 2, long, high - low, wide, mat, bevel=bevel, x=x)


def rear_sight(y, base, z, mat="Ink"):
    """Two blades with a gap to look through, on a stand if they have far to go. z is the line of sight."""
    parts = both(lambda s: upright(y, max(base, z - .034), z, .016, .010, mat, s * .015))
    foot = max(base, z - .036)
    parts.append(upright(y, foot, max(foot + .008, z - .026), .018, .040, mat))
    return parts + ([upright(y, base, z - .030, .016, .020, mat)] if foot > base else [])


def front_sight(y, base, z, mat="Ink"):
    """A red post. Its tip is where the shot goes."""
    parts = [upright(y, max(base, z - .034), z, .014, .012, "Post")]
    return parts + ([upright(y, base, z - .030, .016, .016, mat)] if z - base > .040 else [])


def both(make):
    """The same thing on each side."""
    return [make(s) for s in (1, -1)]


def gun(name, body, muzzle, sight, hold=None, **moving):
    """Puts a gun together. Each moving part is (parts, the point it turns about)."""
    made = [join(body, "Body")]
    for part, (objs, pivot) in moving.items():
        o = join(objs, part)
        o.data.transform(Matrix.Translation(-Vector(pivot)))
        o.location = pivot
        made.append(o)
    for spot, at in (("Muzzle", muzzle), ("Sight", sight), ("Hold", hold)):
        if at is None:
            continue
        e = bpy.data.objects.new(spot, None)
        bpy.context.scene.collection.objects.link(e)
        e.empty_display_size = .02
        e.location = at
        made.append(e)
    return made


# ---------- Pistols ----------

def peashooter():
    """A pea pod with its peas showing. The open top slides."""
    pod = tube("Pod", [((0, y, .115 + dz), a, b) for y, a, b, dz in ((.175, .006, .006, .050), (.14, .030, .028, .028), (.08, .052, .048, .008), (-.02, .060, .056, 0),
                                                                    (-.12, .052, .050, .004), (-.19, .036, .036, .010), (-.215, .030, .030, .012))], "Pod", 20)
    body = grip("Pod", "Lime", .185) + trigger("Lime", "Pod") + [
        pod, pipe(.127, "Lime", (-.20, .030), (-.29, .028), (-.295, .042), (-.33, .042), (-.335, .034)), bore(-.334, .127, .024),
        tube("Stalk", [((0, .165, .158), .014, .014), ((-.022, .200, .164), .012, .012), ((-.058, .215, .176), .015, .015)], "Pod", 8),
        side([(.175, .150), (.235, .172), (.290, .160), (.240, .128)], .016, "Lime", x=.012, bevel=.005)]
    peas = [ball("Pea", (0, y, .160 - abs(y + .03) * .10), (r, r, r), "Pea", 14, 10) for y, r in ((.085, .032), (.025, .039), (-.045, .042), (-.115, .036))]
    lips = both(lambda s: tube("Lip", [((s * w, y, z), .012, .016) for y, w, z in ((.135, .012, .160), (.08, .040, .158), (-.02, .050, .152), (-.11, .044, .150), (-.17, .012, .154))], "Lime", 8))
    return gun("peashooter", body, (0, -.34, .127), (0, .085, .226), Slide=(peas + lips + rear_sight(.085, .176, .226, "Pod") + front_sight(-.130, .172, .226, "Pod"), (0, 0, .15)))


def grandad():
    """An enormous revolver with a moustache."""
    body = [tube("Grip", [((0, y, z), a, b) for y, z, a, b in ((-.004, .085, .030, .040), (.006, .03, .030, .039), (.019, -.03, .030, .039), (.030, -.085, .032, .042), (.040, -.118, .040, .054), (.044, -.134, .032, .044))], "Walnut", 18, power=2.6),
            block(-.075, .182, .24, .030, .058, "Steel", bevel=.012), block(-.075, .062, .24, .026, .058, "Steel", bevel=.012), block(.045, .125, .060, .145, .066, "Steel", bevel=.022),
            pipe(.150, "Steel", (-.17, .040), (-.46, .036), (-.465, .046), (-.50, .046), (-.505, .038)), bore(-.505, .150, .026),
            block(-.31, .108, .28, .046, .040, "Plate", bevel=.016), block(-.32, .196, .30, .018, .020, "Gold", bevel=.006),
            block(-.475, .212, .028, .042, .014, "Post", bevel=.005)] + trigger("Gold", "Steel")
    for s in (1, -1):   # the moustache
        body.append(tube("Tash", [((s * x, -.480, z), r, r * .8) for x, z, r in ((.004, .100, .016), (.045, .092, .026), (.090, .096, .022), (.122, .120, .012), (.128, .142, .004))], "Cream", 10))
    drum = [cylinder("Drum", (0, -.075, .122), .074, .074, .135, "Plate", 24, .012, (90, 0, 0)), cylinder("Star", (0, -.004, .122), .030, .030, .02, "Gold", 12, .005, (90, 0, 0))]
    for i in range(6):
        a = math.radians(i * 60)
        drum.append(cylinder("Round", (math.cos(a) * .047, -.004, .122 + math.sin(a) * .047), .016, .016, .016, "Gold", 12, .003, (90, 0, 0)))
        a += math.radians(30)
        drum.append(cylinder("Flute", (math.cos(a) * .070, -.105, .122 + math.sin(a) * .070), .013, .013, .085, "Ink", 10, .004, (90, 0, 0)))
    hammer = [side([(.055, .150), (.100, .206), (.135, .206), (.112, .176), (.085, .140)], .026, "Gold", bevel=.008)]
    return gun("grandad", body, (0, -.51, .150), (0, .03, .238), Cylinder=(drum, (0, -.075, .122)), Hammer=(hammer, (0, .070, .160)))


def chatterbox():
    """Wind-up chattering teeth with a trigger."""
    def jaw(up):
        s = 1 if up else -1
        z = .135 + s * .012
        arch = [math.radians(a) for a in range(-90, 91, 18)]
        gum = tube("Gum", [((math.sin(a) * .078, -.135 - math.cos(a) * .105, z + s * .048), .032, .030) for a in arch], "Gum", 12)
        teeth = [box("Tooth", (math.sin(a) * .080, -.135 - math.cos(a) * .110, z + s * .016), (.032, .026, .046), "Tooth", .010, 2, rot=(0, 0, math.degrees(a))) for a in (math.radians(b) for b in (-78, -50, -25, 0, 25, 50, 78))]
        return [gum] + teeth + [block(-.075, z + s * .054, .13, .050, .150, "Gum", bevel=.022)]
    body = grip("Ink", "Gold", .19) + trigger("Gold", "Ink") + jaw(True) + [
        block(.035, .140, .13, .125, .094, "Plate", bevel=.035), pipe(.135, "Ink", (-.05, .026), (-.285, .026)), bore(-.287, .135, .017),
        block(.03, .222, .020, .030, .055, "Gold", bevel=.007)] + rear_sight(.03, .225, .286, "Gold") + front_sight(-.125, .215, .286, "Gold")
    for s in (1, -1):   # googly eyes on top
        body += [ball("Eye", (s * .042, -.105, .236), (.034, .034, .034), "Tooth", 16, 10), ball("Pupil", (s * .044, -.133, .243), (.016, .012, .016), "Vinyl", 10, 7)]
    key = [rod((.045, .055, .14), (.105, .055, .14), .012, "Gold")] + [ring("Key", (.118, .055, .14 + s * .030), .024, .010, "Gold", (90, 0, 0), 16, 8) for s in (1, -1)]
    mag = [block(-.020, -.125, .062, .23, .046, "Steel", 0, .012), block(-.020, -.245, .074, .028, .058, "Gold", 0, .010)]
    # The magazine goes up inside the grip.
    for o in mag:
        o.location = (0, .045, .0)
        o.rotation_euler = (math.radians(12), 0, 0)
    bpy.context.view_layer.update()
    for o in mag:
        o.data.transform(o.matrix_world.copy())
        o.matrix_world = Matrix.Identity(4)
    return gun("chatterbox", body, (0, -.30, .135), (0, .03, .286), Jaw=(jaw(False), (0, .0, .115)), Key=(key, (.08, .055, .14)), Magazine=(mag, (0, .04, -.05)))


def bank_shot():
    """A gumball machine with a barrel."""
    body = grip("Post", "Gold", .19) + trigger("Gold", "Post") + [
        block(-.045, .092, .23, .080, .092, "Post", bevel=.030), cylinder("Collar", (0, -.035, .142), .076, .064, .034, "Gold", 24, .010),
        pipe(.098, "Cream", (-.13, .046), (-.21, .046), (-.255, .058), (-.29, .074), (-.300, .074), (-.305, .062)), bore(-.303, .098, .052),
        ring("Band", (0, -.185, .098), .046, .010, "Post", (90, 0, 0), 20, 8), wheel(.02, .092, .030, .030, "Gold", x=.046), block(.02, .092, .046, .012, .014, "Cream", 35, .004, x=.064),
        wheel(.02, .092, .030, .030, "Gold", x=-.046),
        tube("Strap", [((0, -.035 + math.cos(a) * .106, .222 + math.sin(a) * .110), .012, .006) for a in (math.radians(d) for d in range(-50, 231, 14))], "Gold", 10)]   # over the globe, for the sights
    body += rear_sight(.020, .312, .358, "Post") + front_sight(-.090, .312, .358, "Gold")
    rnd = np.random.default_rng(4)
    colours = ("Yellow", "Cyan", "Lime", "Gum", "HiVis")
    at = []
    while len(at) < 17:   # gumballs, packed loosely
        p = rnd.uniform(-1, 1, 3) * (.062, .062, .046)
        if np.linalg.norm(p) < .062 and all(np.linalg.norm(p - q) > .031 for q in at):
            at.append(p)
    balls = [ball("Gumball", (p[0], -.035 + p[1], .216 + p[2] - .008), (.020, .020, .020), colours[i % 5], 10, 7) for i, p in enumerate(at)]
    globe = [ball("Globe", (0, -.035, .222), (.088, .088, .084), "Bubble", 24, 16)]
    lid = [cylinder("Lid", (0, -.035, .302), .050, .036, .026, "Post", 20, .009)]
    return gun("bank_shot", body, (0, -.31, .098), (0, .02, .358), Globe=(balls + globe + lid, (0, -.035, .14)))


# ---------- Small and quick ----------

def sewing_machine():
    """An old sewing machine, with the needle at the front keeping time."""
    arm = side([(.10, .04), (.10, .195), (.065, .235), (-.20, .235), (-.285, .205), (-.30, .150), (-.30, .055), (-.215, .055), (-.205, .125), (-.165, .150), (-.045, .145), (-.015, .110), (-.015, .04)],
               .088, "Ink", bevel=.022)
    body = grip("Ink", "Gold", .19) + trigger("Gold", "Gold") + [
        arm, block(-.10, .025, .42, .036, .100, "Walnut", bevel=.012), block(-.24, .046, .13, .014, .070, "Steel", bevel=.004),
        pipe(.105, "Steel", (-.29, .024), (-.40, .021), (-.405, .031), (-.44, .031), (-.445, .024)), bore(-.445, .105, .014),
        block(.19, .110, .18, .034, .034, "Steel", 8, .012), block(.285, .095, .036, .135, .062, "Walnut", 0, .014),
        ] + rear_sight(.045, .228, .314, "Gold") + front_sight(-.185, .228, .314, "Gold")
    for s in (1, -1):   # gold scrolls
        body += [tube("Scroll", [((s * .046, -.03 - i * .0165, .195 + math.sin(i * .9) * .016), .005, .005) for i in range(11)], "Gold", 6),
                 wheel(-.252, .165, .022, .008, "Gold", x=s * .046, bevel=.003)]
    hand = [ring("Rim", (-.066, .058, .150), .062, .015, "Post", (0, 90, 0), 24, 8), wheel(.058, .150, .024, .05, "Gold", x=-.058)] + [
        rod((-.066, .058, .150), (-.066, .058 + math.cos(a) * .058, .150 + math.sin(a) * .058), .009, "Post", sides=6) for a in (math.radians(d) for d in (90, 210, 330))]
    spool = [cylinder("Thread", (0, -.065, .267), .026, .026, .032, "Cyan", 16, .006), cylinder("Foot", (0, -.065, .246), .034, .034, .012, "Cream", 16, .004), cylinder("Top", (0, -.065, .287), .034, .034, .012, "Cream", 16, .004)]
    needle = [rod((0, -.325, .20), (0, -.325, .045), .009, "Steel", .003, 8), cylinder("Clamp", (0, -.325, .165), .019, .019, .030, "Gold", 12, .005)]
    return gun("sewing_machine", body, (0, -.45, .105), (0, .045, .314), (0, -.20, .0), Wheel=(hand, (-.066, .058, .150)), Spool=(spool, (0, -.065, .267)), Needle=(needle, (0, -.325, .12)))


def stapler():
    """Office equipment, much too big."""
    top = [side([(.155, .115), (.150, .165), (.10, .196), (-.22, .186), (-.335, .168), (-.375, .135), (-.375, .108), (-.30, .106)], .092, "Post", bevel=.012),
           side([(.02, .187), (-.17, .184), (-.17, .197), (.02, .200)], .050, "Cream", bevel=.005)]
    top += rear_sight(.085, .188, .230) + front_sight(-.340, .155, .230)
    body = grip("Ink", "Post", .19) + trigger("Steel", "Ink") + [
        block(-.10, .086, .50, .040, .066, "Steel", bevel=.010), side([(.165, .035), (.165, .075), (-.34, .062), (-.40, .045), (-.40, .028), (-.02, .030)], .100, "Ink", bevel=.012),
        wheel(.135, .110, .034, .112, "Steel"), block(-.358, .090, .042, .044, .078, "Steel", bevel=.008), bore(-.381, .090, .015), block(-.372, .054, .038, .010, .060, "Steel", bevel=.003)]
    mag = [block(-.09, .098, .40, .020, .030, "Gold", bevel=.003)]
    return gun("stapler", body, (0, -.40, .090), (0, .085, .230), (0, -.21, .005), Slide=(top, (0, .135, .110)), Magazine=(mag, (0, -.09, .098)))


# ---------- Rifles ----------

def foreman():
    """Built on site: a girder, a spirit level and a tape measure."""
    body = grip("Ink", "HiVis", .19) + trigger("Yellow", "Ink") + [
        block(-.055, .105, .28, .105, .078, "HiVis", bevel=.024), block(-.30, .146, .27, .020, .080, "Steel", bevel=.005), block(-.30, .066, .27, .020, .080, "Steel", bevel=.005),
        block(-.30, .106, .27, .070, .022, "Steel", bevel=.004), pipe(.106, "Ink", (-.42, .024), (-.55, .024), (-.555, .038), (-.625, .038), (-.63, .030)), bore(-.631, .106, .020),
        side([(.075, .135), (.075, .075), (.21, .045), (.27, .010), (.295, .012), (.295, .150), (.21, .142)], .056, "HiVis", bevel=.018), block(.300, .080, .026, .160, .064, "Ink", bevel=.011),
        block(-.13, .205, .30, .046, .046, "Yellow", bevel=.010), block(-.13, .174, .16, .024, .030, "Ink", bevel=.006), cylinder("Vial", (0, -.13, .222), .017, .017, .080, "Lime", 14, .006, (90, 0, 0)),
        block(-.268, .238, .016, .034, .012, "Post", bevel=.004)]
    body += both(lambda s: block(.005, .238, .016, .028, .010, "Post", bevel=.003, x=s * .015))
    for y in (-.215, -.275, -.335, -.395):   # rivets
        body += both(lambda s, y=y: wheel(y, .106, .011, .010, "HiVis", x=s * .014, bevel=.003, sides=10))
    tape = [box("Tape", (0, -.178, -.020), (.070, .125, .130), "Yellow", .034, 4), wheel(-.178, -.020, .038, .078, "Ink"), wheel(-.178, -.020, .022, .084, "Steel"),
            block(-.248, -.072, .030, .010, .040, "Cream", bevel=.003), block(-.260, -.082, .008, .026, .040, "Steel", bevel=.002)]
    bolt = [rod((-.03, .015, .125), (-.075, .015, .125), .011, "Steel"), ball("Knob", (-.080, .015, .125), (.017, .017, .017), "Ink", 10, 7)]
    return gun("foreman", body, (0, -.635, .106), (0, .005, .246), (0, -.31, .045), Magazine=(tape, (0, -.13, .05)), Bolt=(bolt, (0, .015, .125)))


def hopscotch():
    """Three sticks of chalk, one above the other, and a playground on the side."""
    body = grip("Plate", "Cream", .18) + trigger("Yellow", "Plate") + [
        side([(.285, .165), (.285, .010), (.245, -.005), (.10, .035), (-.21, .035), (-.25, .070), (-.25, .175), (-.21, .195), (.24, .195)], .080, "Cream", bevel=.024),
        block(.295, .090, .026, .175, .068, "Plate", bevel=.011),
        tube("Handle", [((0, y, z), .015, .018) for y, z in ((.10, .185), (.075, .245), (.03, .262), (-.12, .262), (-.165, .245), (-.19, .185))], "Plate", 10)]
    for i, (mat, z) in enumerate((("Gum", .165), ("Yellow", .115), ("Cyan", .065))):
        far = -.46 - (i == 1) * .035
        body += [pipe(z, mat, (-.23, .024), (far, .022), (far - .008, .019)), bore(far - .008, z, .012), ring("Clip", (0, -.36, z), .024, .008, "Plate", (90, 0, 0), 16, 8)]
    for s in (1, -1):   # hopscotch squares
        for y, z, mat in ((.11, .115, "Gum"), (.045, .115, "Yellow"), (-.02, .147, "Cyan"), (-.02, .083, "Cyan"), (-.085, .115, "Yellow"), (-.15, .147, "Gum"), (-.15, .083, "Gum")):
            body.append(box("Square", (s * .041, y, z), (.008, .052, .052), mat, .003, 2))
    body += [block(-.145, .284, .018, .030, .012, "Post", bevel=.004)] + both(lambda s: block(.06, .278, .018, .024, .010, "Post", bevel=.003, x=s * .014))
    mag = [block(.16, -.050, .085, .165, .048, "Plate", 6, .014), block(.151, -.135, .095, .026, .058, "Yellow", 6, .009)]
    return gun("hopscotch", body, (0, -.50, .115), (0, .06, .288), (0, -.215, .035), Magazine=(mag, (0, .16, .03)))


def jackhammer():
    """Road works. The chisel really does go in and out."""
    body = grip("Ink", "Yellow", .19, 8) + trigger("Post", "Ink") + [
        pipe(.115, "Yellow", (.13, .060), (.12, .084), (-.17, .084), (-.185, .062)), pipe(.115, "Ink", (-.175, .058), (-.30, .058), (-.31, .048)), pipe(.115, "Steel", (-.30, .044), (-.37, .044), (-.375, .034)),
        rod((-.155, .185, .115), (.155, .185, .115), .022, "Ink", sides=12), pipe(.115, "Steel", (.12, .034), (.19, .034)),
        block(-.03, .212, .12, .036, .040, "Ink", bevel=.010), block(-.09, .238, .016, .030, .012, "Post", bevel=.004)]
    body += both(lambda s: rod((s * .095, .185, .115), (s * .165, .185, .115), .030, "Post", sides=12)) + both(lambda s: block(.02, .236, .016, .026, .012, "Post", bevel=.003, x=s * .015))
    body += [ring("Fin", (0, y, .115), .062, .012, "Ink", (90, 0, 0), 22, 8) for y in (-.205, -.235, -.265)] + [ring("Stripe", (0, y, .115), .078, .011, "Ink", (90, 0, 0), 24, 8) for y in (.08, .02, -.04, -.10)]
    body.append(tube("Hose", [((.05, .10, .06), .017, .017), ((.115, .07, .0), .017, .017), ((.125, -.03, -.035), .017, .017), ((.10, -.12, -.005), .017, .017), ((.05, -.15, .06), .017, .017)], "Post", 10))
    chisel = [pipe(.115, "Steel", (-.33, .027), (-.44, .027), (-.445, .036), (-.465, .036), (-.47, .026), (-.53, .024)), side([(-.52, .137), (-.52, .093), (-.60, .108), (-.615, .115), (-.60, .122)], .064, "Steel", bevel=.006)]
    mag = [cylinder("Canister", (0, -.162, -.040), .046, .046, .15, "Post", 20, .016), cylinder("Cap", (0, -.162, -.118), .034, .034, .02, "Ink", 16, .006)]
    return gun("jackhammer", body, (0, -.62, .115), (0, .02, .246), (0, -.25, .045), Slide=(chisel, (0, -.40, .115)), Magazine=(mag, (0, -.162, .03)))


# ---------- Shotguns ----------

def pipe_dream():
    """Whatever was left under the sink."""
    body = grip("CopperDark", "Steel", .19) + trigger("Post", "CopperDark") + [
        pipe(.135, "Copper", (.10, .040), (-.60, .040)), pipe(.135, "Copper", (-.59, .040), (-.615, .052), (-.65, .070), (-.662, .070), (-.665, .058)), bore(-.664, .135, .050),
        pipe(.058, "Copper", (-.05, .026), (-.52, .026)), tube("Bend", [((0, -.50, .058), .026, .026), ((0, -.545, .064), .027, .027), ((0, -.565, .090), .027, .027), ((0, -.565, .130), .026, .026)], "Copper", 16),
        block(-.03, .098, .15, .100, .070, "CopperDark", bevel=.022),
        tube("Stock", [((0, .09, .135), .034, .034), ((0, .15, .130), .034, .034), ((0, .19, .100), .034, .034), ((0, .245, .085), .034, .034), ((0, .28, .085), .034, .034)], "Copper", 16),
        pipe(.085, "Steel", (.27, .046), (.275, .074), (.305, .074), (.31, .062))]
    body += rear_sight(.055, .182, .266, "Steel") + front_sight(-.640, .190, .266, "Steel")
    body += [pipe(.135, "Steel", (y + .018, .040), (y + .015, .054), (y - .015, .054), (y - .018, .040), sides=6) for y in (.055, -.13, -.53)]
    body += [cylinder("Gauge", (-.0, -.045, .205), .036, .036, .022, "Cream", 20, .006, (68, 0, 0)), ring("Rim", (0, -.045, .205), .036, .008, "Gold", (68, 0, 0), 20, 8), rod((0, -.045, .15), (0, -.045, .19), .012, "Gold", sides=8),
             rod((0, -.033, .208), (.016, -.036, .222), .004, "Post", sides=6)]
    tap = [rod((-.03, -.03, .10), (-.085, -.03, .10), .012, "Steel", sides=8), ring("Tap", (-.088, -.03, .10), .036, .011, "Post", (0, 90, 0), 20, 8), wheel(-.03, .10, .014, .020, "Post", x=-.088)] + [
        rod((-.088, -.03, .10), (-.088, -.03 + math.cos(a) * .034, .10 + math.sin(a) * .034), .007, "Post", sides=6) for a in (0, math.pi / 2, math.pi, math.pi * 1.5)]
    pump = [pipe(.058, "Teal", (-.23, .034), (-.235, .048), (-.41, .048), (-.415, .034))] + [ring("Rib", (0, y, .058), .046, .009, "Teal", (90, 0, 0), 20, 8) for y in (-.26, -.29, -.32, -.35, -.38)]
    return gun("pipe_dream", body, (0, -.67, .135), (0, .055, .266), (0, -.32, .015), Pump=(pump, (0, -.32, .058)), Wheel=(tap, (-.088, -.03, .10)))


def terrible_twins():
    """Two fat barrels with two bad tempers."""
    body = [tube("Stock", [((0, y, z), a, b) for y, z, a, b in ((-.02, .105, .050, .046), (.006, .062, .038, .041), (.014, .0, .030, .038), (.031, -.065, .031, .040), (.044, -.105, .040, .050), (.047, -.120, .032, .040))], "Walnut", 18, power=2.5),
            block(-.055, .105, .13, .100, .118, "Ink", bevel=.024), block(-.155, .052, .12, .040, .090, "Walnut", bevel=.018), wheel(-.10, .085, .017, .128, "Gold")] + trigger("Gold", "Ink", -.050)
    body += both(lambda s: side([(-.005, .150), (.030, .190), (.052, .186), (.036, .140)], .018, "Gold", x=s * .030, bevel=.005))
    body += rear_sight(-.035, .148, .230)
    barrels = [block(-.255, .150, .27, .022, .030, "Ink", bevel=.006)] + front_sight(-.395, .120, .230)
    for s, mat in ((1, "Post"), (-1, "Cyan")):
        x = s * .052
        barrels += [pipe(.128, mat, (-.115, .050), (-.37, .048), (-.375, .060), (-.425, .062), (-.432, .052), x=x), bore(-.431, .128, .040, x=x), ring("Hoop", (x, -.20, .128), .049, .009, "Gold", (90, 0, 0), 22, 8),
                    ball("Eye", (x, -.350, .185), (.032, .028, .030), "Tooth", 16, 10), ball("Pupil", (x - s * .006, -.375, .190), (.013, .010, .013), "Vinyl", 10, 7),
                    box("Brow", (x, -.354, .212), (.070, .046, .018), "Ink", .007, 2, rot=(0, s * -24, 0)),
                    tube("Horn", [((x + s * .040, -.40, .168), .016, .016), ((x + s * .066, -.405, .196), .012, .012), ((x + s * .070, -.412, .232), .003, .003)], "Cream", 10)]
    return gun("terrible_twins", body, (0, -.435, .128), (0, -.035, .230), (0, -.207, .032), Barrels=(barrels, (0, -.10, .085)))


# ---------- From a long way off ----------

def long_goodbye():
    """Very, very long, with a luggage label for the trip."""
    body = grip("Ink", "Gold", .19, 14) + trigger("Gold", "Ink") + [
        block(-.10, .100, .36, .080, .070, "Violet", bevel=.026), side([(.06, .125), (.06, .072), (.15, .058), (.19, -.03), (.32, -.045), (.335, -.03), (.335, .135), (.30, .150), (.17, .150), (.15, .118)], .054, "Violet", bevel=.018),
        block(.345, .050, .030, .200, .066, "Gold", bevel=.012), block(.245, .165, .14, .026, .046, "Gold", bevel=.010),
        block(-.36, .088, .20, .050, .054, "Violet", bevel=.018), pipe(.112, "Steel", (-.26, .028), (-.62, .023), (-.625, .030), (-.66, .030), (-.665, .021), (-.96, .019)),
        pipe(.112, "Ink", (-.95, .019), (-.955, .038), (-.995, .042), (-1.00, .026), (-1.015, .026), (-1.02, .042), (-1.055, .044), (-1.06, .032)), bore(-1.061, .112, .019),
        tube("Scope", [((0, y, .232), r, r) for y, r in ((.105, .040), (.10, .052), (.03, .052), (.01, .034), (-.17, .034), (-.21, .058), (-.33, .064), (-.335, .054))], "Ink", 22),
        ring("Gilt", (0, -.315, .232), .063, .008, "Gold", (90, 0, 0), 24, 8), ring("Gilt", (0, .085, .232), .051, .007, "Gold", (90, 0, 0), 22, 8),
        ball("Lens", (0, -.330, .232), (.053, .016, .053), "Sky", 18, 8), ball("EyeLens", (0, .103, .232), (.040, .010, .040), "Sky", 16, 8), cylinder("Dial", (0, -.08, .278), .024, .024, .034, "Gold", 14, .007),
        tube("String", [((.032, -.20, .075), .004, .004), ((.045, -.21, .035), .004, .004), ((.046, -.215, .012), .004, .004)], "Cream", 6), box("Label", (.046, -.215, -.030), (.010, .056, .088), "Cream", .004, 2, rot=(8, 0, 0)),
        box("Stamp", (.052, -.217, -.030), (.006, .036, .010), "Post", .002, 1, rot=(8, 0, 0)), box("Stamp", (.052, -.214, -.050), (.006, .036, .010), "Post", .002, 1, rot=(8, 0, 0))]
    body += [block(y, .172, .030, .064, .032, "Gold", bevel=.009) for y in (-.02, -.14)]
    body += both(lambda s: rod((s * .015, -.44, .075), (s * .060, -.64, .045), .011, "Steel", sides=8)) + both(lambda s: ball("Foot", (s * .062, -.65, .044), (.016, .022, .016), "Ink", 10, 7))
    bolt = [rod((.02, .03, .118), (.085, .035, .100), .012, "Steel", sides=10), ball("Knob", (.094, .036, .096), (.023, .023, .023), "Post", 12, 8)]
    mag = [block(-.135, .040, .085, .085, .044, "Ink", bevel=.012)]
    return gun("long_goodbye", body, (0, -1.065, .112), (0, .11, .232), (0, -.34, .055), Bolt=(bolt, (0, .03, .115)), Magazine=(mag, (0, -.135, .06)))


def woodpecker():
    """The beak is the barrel and the tail is the stock."""
    body = grip("Vinyl", "Post", .18) + trigger("Gold", "Vinyl") + [
        tube("Bird", [((0, y, z), a, b) for y, z, a, b in ((.14, .100, .026, .032), (.10, .104, .044, .052), (-.02, .112, .054, .062), (-.14, .118, .050, .056), (-.21, .128, .046, .050))], "Vinyl", 20),
        tube("Belly", [((0, y, z), a, b) for y, z, a, b in ((.07, .066, .012, .010), (.03, .066, .036, .026), (-.10, .076, .038, .028), (-.19, .092, .030, .022))], "Cream", 14),
        ball("Head", (0, -.265, .140), (.064, .082, .066), "Vinyl", 22, 14),
        pipe(.130, "Gold", (-.31, .040), (-.36, .033), (-.62, .016), (-.66, .013)), pipe(.130, "Steel", (-.655, .021), (-.70, .021), (-.705, .016)), bore(-.706, .130, .011),
        side([(-.345, .170), (-.322, .206), (-.285, .200), (-.272, .222), (-.225, .206), (-.205, .224), (-.150, .206), (-.115, .180), (-.150, .160), (-.250, .160)], .034, "Post", bevel=.010),
        side([(.10, .120), (.30, .185), (.345, .160), (.315, .130), (.345, .095), (.305, .080), (.320, .040), (.27, .038), (.10, .080)], .034, "Vinyl", bevel=.012),
        side([(.13, .105), (.27, .140), (.262, .082), (.13, .092)], .046, "Cream", bevel=.008),
        ring("Hoop", (0, .06, .232), .030, .008, "Steel", (90, 0, 0), 22, 8), ring("Hoop", (0, -.09, .232), .024, .007, "Gold", (90, 0, 0), 20, 8),
        block(-.01, .186, .20, .022, .026, "Steel", bevel=.006), block(.06, .200, .022, .026, .016, "Steel", bevel=.004), block(-.09, .202, .020, .026, .014, "Gold", bevel=.004)]
    for s in (1, -1):
        body += [ball("Cheek", (s * .046, -.275, .118), (.022, .050, .030), "Cream", 14, 9), ball("White", (s * .056, -.285, .158), (.014, .023, .023), "Tooth", 14, 9), ball("Eye", (s * .067, -.290, .160), (.007, .012, .012), "Ink", 10, 7),
                 side([(.06, .125), (.0, .150), (-.13, .140), (-.05, .090), (.05, .090)], .012, "Cream", x=s * .052, bevel=.004)]
    mag = [block(-.152, .030, .070, .115, .040, "Post", -8, .013)]
    bolt = [rod((-.04, .05, .135), (-.080, .05, .135), .010, "Steel", sides=8), ball("Knob", (-.084, .05, .135), (.015, .015, .015), "Post", 10, 7)]
    return gun("woodpecker", body, (0, -.71, .130), (0, .06, .232), (0, -.228, .075), Magazine=(mag, (0, -.152, .07)), Bolt=(bolt, (0, .05, .135)))


# ---------- Things that go off ----------

def rocket(y=0, z=0, size=1):
    """Nose towards -Y, centred on y."""
    k = size
    parts = [tube("Hull", [((0, y + a * k, z), r * k, r * k) for a, r in ((.15, .036), (.145, .046), (-.06, .050), (-.07, .050))], "Cream", 18),
             tube("Nose", [((0, y + a * k, z), r * k, r * k) for a, r in ((-.065, .054), (-.10, .050), (-.15, .032), (-.185, .012), (-.19, .004))], "Post", 18),
             tube("Nozzle", [((0, y + a * k, z), r * k, r * k) for a, r in ((.14, .030), (.185, .040), (.19, .032))], "Ink", 14), ring("Band", (0, y + .03 * k, z), .048 * k, .007 * k, "Plate", (90, 0, 0), 20, 8)]
    for d in (45, 135, 225, 315):
        fin = extrude("Fin", [(.03 * k, .15 * k), (.03 * k, .05 * k), (.095 * k, .13 * k), (.095 * k, .19 * k)], .014 * k, "Post", bevel=.004 * k)
        fin.data.transform(Matrix.Translation((0, y, z)) @ Matrix.Rotation(math.radians(d), 4, "Y") @ Matrix.Rotation(math.radians(-90), 4, "X"))
        parts.append(fin)
    return parts


def special_delivery():
    """A postbox that posts back."""
    box_ = extrude("Postbox", [(-.092, .070), (.092, .070), (.092, .205)] + [(math.cos(a) * .092, .205 + math.sin(a) * .080) for a in (math.radians(d) for d in range(20, 161, 20))] + [(-.092, .205)], .27, "Post", (0, .155, 0), bevel=.014)
    body = grip("Ink", "Post", .20) + trigger("Gold", "Ink") + [
        box_, extrude("Door", [(-.074, .088), (.074, .088), (.074, .200)] + [(math.cos(a) * .074, .200 + math.sin(a) * .066) for a in (math.radians(d) for d in range(20, 161, 20))] + [(-.074, .200)], .020, "Cream", (0, .292, 0), bevel=.007),
        block(.306, .205, .010, .016, .090, "Ink", bevel=.003), pipe(.175, "Plate", (.04, .078), (-.36, .078)), block(-.02, .080, .15, .050, .060, "Ink", bevel=.015)]
    colours = ("Cream", "Post", "Cream", "Plate")
    body += [pipe(.175, colours[i % 4], (-.30 - i * .026, .070), (-.303 - i * .026, .092), (-.323 - i * .026, .092), (-.326 - i * .026, .070), sides=24) for i in range(4)]
    body += [bore(-.392, .175, .070), block(-.235, .090, .14, .044, .064, "Ink", bevel=.016),
             block(-.10, .276, .10, .016, .022, "Ink", bevel=.005), ring("Sight", (0, -.145, .300), .024, .006, "Gold", (90, 0, 0), 18, 8)]
    body += both(lambda s: box("Letter", (s * .094, .15, .165), (.008, .120, .080), "Cream", .003, 2)) + both(lambda s: box("Seal", (s * .099, .15, .163), (.006, .026, .026), "Post", .003, 2))
    flag = [block(.055, .250, .016, .13, .012, "Gold", bevel=.004, x=-.104), block(.090, .298, .075, .046, .012, "Gold", bevel=.005, x=-.104)]
    return gun("special_delivery", body, (0, -.41, .175), (0, .0, .300), (0, -.24, .068), Load=(rocket(-.36, .175, .74), (0, -.36, .175)), Flag=(flag, (-.104, .055, .190)))


def pinball_ball(at=(0, 0, 0), r=.07):
    x, y, z = at
    return [ball("Ball", at, (r, r, r), "Steel", 20, 14), ring("Belt", at, r * .97, r * .13, "Lime", (0, 90, 0), 24, 8), ring("Belt", at, r * .97, r * .13, "Lime", (90, 0, 0), 24, 8)] + [
        ball("Light", (x + s * r * .93, y, z), (r * .22, r * .30, r * .30), "Post", 12, 8) for s in (1, -1)]


def pinball():
    """A fat drum of balls, a spring plunger and bumpers on top."""
    body = grip("Plate", "Gold", .19) + trigger("Gold", "Plate") + [
        block(.06, .118, .10, .125, .078, "Plate", bevel=.028), block(-.115, .218, .29, .022, .070, "Plate", bevel=.008), block(-.10, .030, .26, .026, .060, "Plate", bevel=.010),
        pipe(.150, "Gold", (-.20, .062), (-.36, .062)), pipe(.150, "Post", (-.35, .062), (-.355, .080), (-.40, .080), (-.407, .064)), bore(-.405, .150, .056),
        side([(.09, .150), (.09, .085), (.23, .050), (.265, .055), (.265, .145)], .040, "Plate", bevel=.014), block(.272, .100, .024, .125, .056, "Gold", bevel=.010)]
    for i, (y, mat) in enumerate(((-.21, "Post"), (-.13, "Cyan"), (-.05, "Lime"))):   # bumpers
        body += [cylinder("Bumper", (0, y, .238), .032, .026, .022, "Cream", 18, .006), cylinder("Cap", (0, y, .253), .022, .018, .014, mat, 16, .005)]
    body += rear_sight(.015, .222, .288, "Gold") + front_sight(-.378, .222, .288, "Gold")
    drum = [cylinder("Drum", (0, -.095, .122), .094, .094, .15, "Cream", 28, .014, (90, 0, 0)), cylinder("Hub", (0, -.095, .122), .026, .026, .17, "Gold", 14, .006, (90, 0, 0))]
    for i in range(6):
        a = math.radians(i * 60 + 30)
        for y in (-.168, -.022):
            drum.append(ball("Shot", (math.cos(a) * .060, y, .122 + math.sin(a) * .060), (.025, .018, .025), "Steel", 12, 8))
        drum.append(cylinder("Lamp", (math.cos(a + .52) * .088, -.095, .122 + math.sin(a + .52) * .088), .013, .013, .10, ("Post", "Lime", "Cyan")[i % 3], 8, .004, (90, 0, 0)))
    plunger = [pipe(.150, "Steel", (.09, .011), (.20, .011)), ball("Pull", (0, .205, .150), (.026, .020, .026), "Post", 14, 9)] + [ring("Coil", (0, y, .150), .019, .006, "Gold", (90, 0, 0), 14, 6) for y in (.118, .134, .150, .166)]
    return gun("pinball", body, (0, -.41, .150), (0, .015, .288), (0, -.292, .088), Cylinder=(drum, (0, -.095, .122)), Plunger=(plunger, (0, .15, .150)))


# ---------- Heavy ----------

def coffee_grinder():
    """A hand mill with a bean hopper, a drawer and six spouts."""
    def spun(rings, mat, y=0):
        return tube("Spun", [((0, y, z), r, r) for z, r in rings], mat, 24)
    body = grip("Walnut", "Gold", .19) + trigger("Gold", "Ink") + [
        block(.045, .120, .25, .185, .175, "Walnut", bevel=.020), block(.045, .024, .28, .026, .200, "Coffee", bevel=.009), block(.045, .216, .28, .026, .200, "Coffee", bevel=.009),
        block(.178, .105, .022, .105, .130, "Coffee", bevel=.008), ball("Knob", (0, .197, .105), (.018, .018, .018), "Gold", 12, 8),
        spun(((.225, .070), (.235, .040), (.243, .040), (.268, .095), (.276, .098), (.284, .088)), "Gold", .045),
        ball("Beans", (0, .045, .272), (.086, .086, .028), "Bean", 20, 10),
        pipe(.120, "Gold", (-.07, .070), (-.075, .092), (-.115, .092), (-.12, .070)), tube("Carry", [((0, -.085, .20), .014, .014), ((0, -.087, .262), .015, .015), ((0, -.106, .285), .017, .017), ((0, -.25, .285), .017, .017), ((0, -.268, .262), .014, .014), ((0, -.268, .205), .013, .013)], "Ink", 10),
        ring("Collar", (0, -.265, .120), .086, .014, "Ink", (90, 0, 0), 26, 8), block(-.18, .034, .17, .024, .044, "Ink", bevel=.008)]
    body += rear_sight(.165, .225, .378, "Gold") + front_sight(-.262, .280, .378, "Gold")
    for x, y in ((.05, .06), (-.045, .03), (.01, .095), (-.02, -.01), (.045, .005)):
        body.append(ball("Bean", (x, .02 + y * .6, .298), (.017, .023, .012), "Bean", 10, 7, rot=(0, 0, x * 900)))
    barrels = [cylinder("Axle", (0, -.33, .120), .022, .022, .44, "Ink", 12, .004, (90, 0, 0))]
    for i in range(6):
        a = math.radians(i * 60)
        x, z = math.cos(a) * .054, .120 + math.sin(a) * .054
        barrels += [pipe(z, "Steel", (-.11, .020), (-.56, .020), (-.565, .014), x=x, sides=12), bore(-.565, z, .011, x=x)]
    barrels += [cylinder("Plate", (0, y, .120), .083, .083, .022, "Gold", 26, .006, (90, 0, 0)) for y in (-.36, -.52)]
    crank = [rod((0, .045, .290), (0, .045, .318), .014, "Steel", sides=8), rod((0, .045, .318), (-.076, .045, .322), .013, "Steel", sides=8), cylinder("Handle", (-.080, .045, .340), .020, .017, .040, "Post", 14, .010)]
    return gun("coffee_grinder", body, (0, -.57, .120), (0, .165, .378), (0, -.176, .285), Barrels=(barrels, (0, -.33, .120)), Crank=(crank, (0, .045, .318)))


# ---------- Odd ----------

def kettle():
    """The spout is the barrel. The lid rattles when it boils."""
    def spun(rings, mat):
        return tube("Spun", [((0, -.05, z), r, r) for z, r in rings], mat, 30)
    body = grip("Ink", "Post", .17) + trigger("Gold", "Ink", -.055) + [
        spun(((.060, .100), (.066, .124), (.085, .140), (.125, .146), (.175, .130), (.215, .098), (.232, .074), (.236, .060)), "Teal"), spun(((.050, .108), (.056, .118), (.072, .124), (.078, .112)), "Copper"),
        tube("Spout", [((0, y, z), a, b) for y, z, a, b in ((-.155, .110, .050, .044), (-.215, .125, .042, .036), (-.265, .150, .034, .030), (-.315, .168, .028, .026), (-.40, .172, .025, .025))], "Teal", 18),
        pipe(.172, "Copper", (-.39, .026), (-.395, .037), (-.43, .037), (-.436, .028)), bore(-.436, .172, .019),
        tube("Handle", [((0, -.05 + math.cos(a) * .125, .205 + math.sin(a) * .130), .016, .020) for a in (math.radians(d) for d in range(5, 176, 17))], "Ink", 12),
        ball("Whistle", (0, -.330, .208), (.016, .024, .016), "Post", 12, 8), rod((0, -.33, .19), (0, -.33, .205), .010, "Copper", sides=8)]
    body += rear_sight(.010, .325, .382, "Gold") + front_sight(-.110, .325, .382, "Gold")
    body += both(lambda s: wheel(-.05, .138, .046, .012, "Cream", x=s * .143, bevel=.005)) + both(lambda s: block(-.05, .150, .008, .030, .008, "Post", 25, .003, x=s * .151)) + both(lambda s: ball("Pin", (s * .150, -.05, .138), (.006, .008, .008), "Ink", 8, 6))
    lid = [spun(((.228, .066), (.234, .072), (.246, .066), (.258, .036), (.262, .014)), "Copper"), rod((0, -.05, .26), (0, -.05, .274), .010, "Ink", sides=8), ball("Knob", (0, -.05, .288), (.020, .020, .017), "Post", 14, 9)]
    return gun("kettle", body, (0, -.44, .172), (0, .01, .382), (0, -.212, .078), Lid=(lid, (0, -.05, .235)))


def record(at=(0, 0, 0), r=.13):
    x, y, z = at
    parts = [cylinder("Vinyl", at, r, r, .014, "Vinyl", 36, .004), cylinder("Label", (x, y, z + .002), r * .36, r * .36, .016, "Gum", 24, .003), cylinder("Hole", (x, y, z + .004), r * .07, r * .07, .016, "Cream", 10, .002)]
    parts += [ring("Groove", (x, y, z + .006), r * k, .0028, "Plate", (0, 0, 0), 32, 5) for k in (.55, .72, .88)]
    # A stripe on the label, so it can be seen turning.
    return parts + [box("Stripe", (x + r * .20, y, z + .009), (r * .22, r * .12, .006), "Yellow", .002, 1)]


def disc_jockey():
    """A record deck that lets go of the record."""
    body = grip("Ink", "Violet", .19) + trigger("Gum", "Ink") + [
        block(-.12, .098, .38, .058, .29, "Violet", bevel=.022), block(-.12, .132, .34, .014, .255, "Ink", bevel=.006), block(-.10, .060, .24, .044, .090, "Ink", bevel=.014),
        cylinder("Platter", (0, -.155, .146), .118, .118, .020, "Steel", 32, .006),
        block(-.325, .150, .050, .010, .25, "Steel", bevel=.003), block(-.325, .108, .050, .010, .25, "Steel", bevel=.003),
        tube("Arm", [((-.115, .025, .176), .009, .009), ((-.112, -.05, .182), .009, .009), ((-.085, -.10, .180), .009, .009)], "Steel", 8), box("Needle", (-.080, -.112, .176), (.024, .034, .020), "Post", .006, 2), cylinder("Pivot", (-.115, .032, .156), .023, .023, .042, "Steel", 16, .006),
        side([(.06, .115), (.06, .070), (.20, .035), (.235, .035), (.235, .130), (.20, .130)], .046, "Violet", bevel=.014), block(.242, .083, .024, .115, .060, "Ink", bevel=.010)]
    body += [cylinder("Dial", (x, .038, .148), .015, .013, .022, mat, 12, .004) for x, mat in ((.105, "Gum"), (.062, "Yellow"), (.02, "Cyan"))] + rear_sight(.055, .136, .214, "Yellow") + front_sight(-.330, .150, .214, "Yellow")
    body += both(lambda s: wheel(-.12, .098, .022, .010, "Cyan", x=s * .147, bevel=.004)) + both(lambda s: wheel(-.20, .098, .022, .010, "Gum", x=s * .147, bevel=.004)) + both(lambda s: wheel(-.04, .098, .022, .010, "Yellow", x=s * .147, bevel=.004))
    crate = [block(-.135, .020, .12, .050, .11, "Gum", bevel=.012)] + [block(-.178 + i * .022, -.008, .012, .040, .10, ("Vinyl", "Cyan", "Yellow")[i % 3], bevel=.003) for i in range(5)]
    return gun("disc_jockey", body, (0, -.36, .130), (0, .055, .214), (0, -.252, .069), Record=(record((0, -.155, .164)), (0, -.155, .164)), Magazine=(crate, (0, -.12, .04)))


def bubble_trouble():
    """An upturned bottle of soap, a fan and a wand."""
    def spun(rings, mat):
        return tube("Spun", [((0, -.02, z), r, r) for z, r in rings], mat, 24)
    body = grip("Rose", "Violet", .19) + trigger("Yellow", "Violet") + [
        tube("Shell", [((0, y, .115), a, b) for y, a, b in ((.125, .030, .030), (.11, .058, .058), (.03, .076, .070), (-.10, .076, .070), (-.17, .060, .058), (-.20, .046, .046))], "Rose", 22),
        pipe(.115, "Violet", (-.19, .044), (-.27, .050), (-.275, .062), (-.30, .062), (-.305, .050)), bore(-.303, .115, .044),
        spun(((.170, .040), (.182, .044), (.200, .044), (.206, .036)), "Violet"), spun(((.205, .032), (.218, .050), (.233, .070), (.295, .072), (.309, .056), (.314, .030)), "Bubble"),
        spun(((.208, .028), (.219, .044), (.234, .062), (.268, .064), (.270, .058)), "Cyan"), cylinder("Base", (0, -.02, .316), .044, .038, .018, "Violet", 20, .006)]
    body += rear_sight(.004, .318, .360, "Violet") + front_sight(-.355, .235, .360, "Yellow")
    body += [ball("Fizz", (x, -.02 + y, z), (r, r, r), "Sky", 10, 7) for x, y, z, r in ((.02, .01, .278, .015), (-.03, -.02, .283, .011), (.0, -.035, .295, .009), (.035, -.02, .290, .008))]
    # The wand stands in front of the fan: a big ring with a star of ridges.
    body += [ring("Wand", (0, -.355, .150), .078, .012, "Yellow", (90, 0, 0), 28, 8), rod((0, -.355, .072), (0, -.28, .058), .011, "Yellow", sides=8), rod((0, -.28, .058), (0, -.24, .075), .011, "Yellow", sides=8)]
    body += [ball("Ridge", (math.cos(a) * .078, -.355, .150 + math.sin(a) * .078), (.017, .017, .017), "Yellow", 8, 6) for a in (math.radians(i * 45) for i in range(8))]
    body += both(lambda s: ball("Blob", (s * .070, .02, .120), (.016, .034, .034), "Sky", 14, 9)) + both(lambda s: ball("Blob", (s * .072, -.065, .100), (.014, .024, .024), "Yellow", 12, 8))
    body.append(tube("Film", [((0, -.355, .150), .070, .070), ((0, -.357, .150), .070, .070)], "Bubble", 24))
    fan = [ball("Boss", (0, -.300, .115), (.014, .014, .014), "Yellow", 10, 7)]
    for i in range(3):
        fan.append(box("Blade", (math.cos(i * 2.094) * .024, -.300, .115 + math.sin(i * 2.094) * .024), (.036, .006, .020), "Cream", .002, 1, rot=(0, -math.degrees(i * 2.094), 0)))
    return gun("bubble_trouble", body, (0, -.36, .150), (0, .004, .360), (0, -.215, .066), Fan=(fan, (0, -.300, .115)))


def harpoon(y=0, z=0):
    """Point towards -Y."""
    parts = [pipe(z, "Steel", (y + .28, .013), (y - .26, .013), sides=12), tube("Head", [((0, y + a, z), w, h) for a, w, h in ((-.24, .016, .016), (-.26, .040, .014), (-.33, .030, .012), (-.40, .003, .003))], "Steel", 12),
             ring("Eye", (0, y + .29, z), .022, .008, "Gold", (0, 90, 0), 16, 8), pipe(z, "Post", (y - .205, .013), (y - .21, .022), (y - .24, .022), (y - .245, .013), sides=12)]
    return parts + both(lambda s: tube("Barb", [((s * .020, y - .30, z), .012, .009), ((s * .060, y - .245, z), .010, .008), ((s * .078, y - .195, z), .002, .002)], "Steel", 8))


def captains_hook():
    """Half a ship: planks, brass and a wheel to wind the rope in."""
    body = grip("Walnut", "Gold", .19) + trigger("Gold", "Gold") + [
        side([(.09, .150), (.09, .060), (-.42, .070), (-.455, .095), (-.455, .130), (-.40, .138)], .076, "Wood", bevel=.016),
        side([(.07, .150), (.07, .070), (.20, .035), (.27, -.02), (.305, -.015), (.305, .140), (.23, .150)], .058, "Walnut", bevel=.018), block(.310, .062, .026, .165, .066, "Gold", bevel=.011),
        pipe(.165, "Gold", (.055, .034), (-.44, .034), (-.445, .046), (-.48, .046), (-.486, .036)), bore(-.485, .165, .026)]
    body += [block(y, .110, .030, .100, .086, "Gold", bevel=.008) for y in (-.12, -.30)]
    body += [ring("Sight", (0, -.40, .226), .022, .006, "Post", (90, 0, 0), 16, 8), rod((0, -.40, .195), (0, -.40, .204), .008, "Post", sides=6)]
    body += both(lambda s: block(.03, .222, .014, .034, .010, "Post", bevel=.003, x=s * .014)) + [block(.03, .198, .040, .020, .044, "Gold", bevel=.006)]
    helm = [ring("Helm", (-.090, -.045, .080), .068, .013, "Walnut", (0, 90, 0), 24, 8), wheel(-.045, .080, .022, .050, "Gold", x=-.074), cylinder("Rope", (-.058, -.045, .080), .046, .046, .036, "Cream", 20, .008, (0, 90, 0))]
    for i in range(6):
        a = math.radians(i * 60)
        c, s = math.cos(a), math.sin(a)
        helm += [rod((-.090, -.045, .080), (-.090, -.045 + c * .072, .080 + s * .072), .008, "Walnut", sides=6), rod((-.090, -.045 + c * .082, .080 + s * .082), (-.090, -.045 + c * .104, .080 + s * .104), .012, "Gold", sides=8)]
    return gun("captains_hook", body, (0, -.49, .165), (0, .03, .234), (0, -.24, .045), Load=(harpoon(-.36, .165), (0, -.36, .165)), Wheel=(helm, (-.090, -.045, .080)))


# ---------- To finish with ----------

def wet_kipper():
    """Held by the tail. It leans back over the shoulder a little less than a cricket bat."""
    way = Matrix.Rotation(math.radians(-42), 4, "X")   # nose up
    fish = [tube("Fish", [((0, y, z), a, b) for y, a, b, z in ((.06, .017, .026, 0), (-.06, .020, .030, 0), (-.13, .034, .056, .002), (-.24, .050, .092, .004), (-.36, .055, .102, .002), (-.46, .050, .088, 0), (-.54, .038, .060, -.004), (-.585, .020, .030, -.008), (-.595, .010, .016, -.010))], "Scale", 22),
            tube("Belly", [((0, y, z), a, b) for y, a, b, z in ((-.12, .012, .012, -.038), (-.18, .034, .036, -.044), (-.30, .046, .050, -.058), (-.42, .044, .046, -.052), (-.52, .030, .030, -.036), (-.56, .012, .012, -.026))], "Belly", 16),
            extrude("Tail", [(.045, .018), (.120, .100), (.165, .105), (.130, .0), (.165, -.105), (.120, -.100), (.045, -.018)], .020, "Fin", rot=(0, 0, 90), bevel=.007),
            extrude("Back", [(-.20, .080), (-.24, .150), (-.285, .125), (-.32, .165), (-.36, .130), (-.40, .150), (-.43, .085)], .018, "Fin", rot=(0, 0, 90), bevel=.006),
            extrude("Under", [(-.22, -.080), (-.20, -.130), (-.28, -.095)], .016, "Fin", rot=(0, 0, 90), bevel=.005),
            tube("Lip", [((math.sin(a) * .024, -.585 - math.cos(a) * .012, -.016), .010, .009) for a in (math.radians(d) for d in range(-90, 91, 30))], "Gum", 8)]
    for s in (1, -1):
        fish += [ball("White", (s * .038, -.500, .022), (.016, .028, .028), "Tooth", 16, 10), extrude("Flipper", [(-.30, -.020), (-.20, -.055), (-.21, .0), (-.29, .015)], .012, "Fin", (s * .058, 0, 0), (0, 0, 90), .004),
                 tube("Gill", [((s * .050, -.440 + math.cos(a) * .018, math.sin(a) * .055), .005, .006) for a in (math.radians(d) for d in range(-75, 76, 25))], "Fin", 6)]
        for turn in (45, -45):   # it has seen better days
            fish.append(box("Cross", (s * .054, -.502, .022), (.006, .036, .009), "Vinyl", .002, 1, rot=(turn, 0, 0)))
        for y, z in ((-.18, .02), (-.24, .045), (-.24, -.005), (-.30, .02), (-.30, .065), (-.36, .045), (-.36, -.005)):
            fish.append(ball("Scale", (s * .048, y, z), (.009, .017, .017), "Fin", 8, 6))
    for o in fish:
        o.data.transform(way)
    tip = way @ Vector((0, -.50, 0))
    return gun("wet_kipper", fish, tuple(tip), (0, 0, .45))


def rubber_chicken():
    """Held by the legs. The Flops hang from each other, and GunModel lets them swing: the body, then the neck, then the head."""
    way = Matrix.Rotation(math.radians(-90), 4, "X")   # straight up out of the hand, like a bat
    legs = []
    for s in (1, -1):
        legs.append(rod((s * .012, .085, 0), (s * .020, -.150, .004), .017, "Gold", .015))   # close together, to fill the hand
        for turn in (-34, 0, 34):   # its toes stick out behind the hand
            a = math.radians(turn)
            legs.append(rod((s * .016, .088, 0), (s * .022 + math.sin(a) * .060, .10 + math.cos(a) * .058, -.012), .012, "Gold", .007, 8))
    body = [tube("Hen", [((0, y, z), a, b) for y, a, b, z in ((-.090, .020, .020, .0), (-.105, .058, .060, -.002), (-.150, .092, .096, -.006), (-.215, .104, .110, -.008), (-.280, .090, .094, .0),
                                                             (-.330, .064, .066, .010), (-.360, .046, .046, .014), (-.372, .020, .020, .014))], "Hen", 22),
            tube("Breast", [((0, y, z), a, b) for y, a, b, z in ((-.130, .020, .016, -.078), (-.180, .062, .040, -.088), (-.240, .068, .044, -.084), (-.300, .044, .030, -.058), (-.325, .012, .010, -.040))], "HenPale", 16)]
    for x, lean in ((0, 0), (.030, 20), (-.030, -20)):   # tail feathers, standing up
        body.append(box("Tail", (x * 1.5, -.105, .125 - abs(x)), (.020, .046, .110), "HenDark", .009, 2, rot=(-28, lean, 0)))
    for s in (1, -1):
        body += [ball("Wing", (s * .104, -.215, .008), (.022, .082, .056), "HenDark", 18, 12, rot=(12, 0, s * -10)),
                 ball("Tip", (s * .118, -.150, -.010), (.014, .046, .026), "HenDark", 14, 8, rot=(18, 0, s * 14))]
    neck = [tube("Neck", [((0, y, z), a, a) for y, a, z in ((-.335, .020, .014), (-.345, .046, .014), (-.390, .041, .020), (-.440, .038, .026), (-.470, .036, .030), (-.480, .016, .030))], "Hen", 18)]
    neck += [ring("Ruff", (0, -.352, .014), .044, .013, "HenPale", (90, 0, 0), 20, 8)]
    head = [ball("Head", (0, -.505, .036), (.056, .058, .056), "Hen", 22, 14), ball("Under", (0, -.522, -.030), (.017, .017, .034), "Post", 12, 8), ball("Under", (0, -.550, -.020), (.013, .013, .026), "Post", 12, 8),
            tube("Beak", [((0, y, z), a, b) for y, a, b, z in ((-.545, .030, .022, .040), (-.585, .020, .014, .036), (-.622, .004, .004, .026))], "Gold", 12),
            tube("Jaw", [((0, y, z), a, b) for y, a, b, z in ((-.545, .024, .012, .010), (-.575, .015, .008, -.002), (-.596, .003, .003, -.010))], "HiVis", 10)]
    head += [ball("Comb", (0, y, z), (.013, .020, h), "Post", 12, 8) for y, z, h in ((-.475, .096, .026), (-.505, .106, .034), (-.535, .092, .024))]
    for s in (1, -1):
        head += [ball("White", (s * .044, -.525, .056), (.017, .022, .024), "Tooth", 14, 10), ball("Pupil", (s * .056, -.536, .056), (.008, .010, .011), "Vinyl", 10, 8)]
    for o in body + neck + head:
        o.data.transform(way @ Matrix.Translation((0, -.036, 0)))   # clear of the hand
    for o in legs:
        o.data.transform(way)
    at = lambda y, z: tuple(way @ Vector((0, y, z)))
    return gun("rubber_chicken", legs, at(-.536, .03), (0, 0, .45), Flop1=(body, at(-.131, 0)), Flop2=(neck, at(-.381, .012)), Flop3=(head, at(-.506, .030)))


# ---------- What the chicken can be swapped for. Held like it: the handle is at the origin, as thick as hand_club closes, and up is away from the hand. ----------

def lathe(name, profile, mat, at=(0, 0, 0), rot=(0, 0, 0), sides=32):
    """Turned on its own z axis, from (radius, height) points. A radius of 0 closes an end."""
    bm = bmesh.new()
    loops = [[bm.verts.new((r * math.cos(a), r * math.sin(a), h)) for a in (math.tau * i / sides for i in range(sides))] if r > 1e-5 else [bm.verts.new((0, 0, h))] for r, h in profile]
    for a, b in zip(loops, loops[1:]):
        for i in range(sides):
            j = (i + 1) % sides
            corners = [a[i], a[j], b[j], b[i]] if len(a) > 1 and len(b) > 1 else [a[0], b[j], b[i]] if len(b) > 1 else [a[i], a[j], b[0]]
            bm.faces.new(corners)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(at) @ kit.euler(rot), verts=bm.verts)
    return kit.weighted_normals(kit.finish(bm, name, mat))


def cushion(name, outline, deep, mat, y=0, soft=.012):
    """A flat shape in the (x, z) plane like extrude's, with round edges that don't mind a curvy outline."""
    points, n = [Vector((x, 0, z)) for x, z in outline], len(outline)
    out = []
    for i in range(n):
        along = (points[(i + 1) % n] - points[i - 1]).normalized()
        out.append(Vector((along.z, 0, -along.x)))
    middle = sum(points, Vector()) / n
    if sum((p - middle).dot(o) for p, o in zip(points, out)) < 0:
        out = [-o for o in out]
    bm = bmesh.new()
    loops = []
    turns = [math.radians(a) for a in (0, 30, 60, 90)]
    for inset, at in [(soft * (1 - math.sin(a)), -deep / 2 + soft * (1 - math.cos(a))) for a in turns] + [(soft * (1 - math.sin(a)), deep / 2 - soft * (1 - math.cos(a))) for a in reversed(turns)]:
        loops.append([bm.verts.new(p - o * inset + Vector((0, y + at, 0))) for p, o in zip(points, out)])
    for a, b in zip(loops, loops[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(loops[0])
    bm.faces.new(loops[-1][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return kit.weighted_normals(kit.finish(bm, name, mat))


def stick(mat, *rings, sides=24):
    """A round handle straight up, from (height, radius) pairs, closed at both ends."""
    return lathe("Stick", [(0, rings[0][0])] + [(r, z) for z, r in rings] + [(0, rings[-1][0])], mat, sides=sides)


def rounded(half, tall, r=.010):
    """A lathe profile for a disc or a drum with soft edges, half as wide as it is across."""
    turn = [(half - r + r * math.cos(a), tall / 2 - r + r * math.sin(a)) for a in (math.radians(i * 22.5) for i in range(5))]
    return [(0, -tall / 2)] + [(x, -z) for x, z in reversed(turn)] + turn + [(0, tall / 2)]


def club(name, parts, top=.60):
    return gun(name, parts, (0, 0, top), (0, 0, .45))


def club_sword():
    blade = [(-.046, .140), (.046, .140), (.049, .30), (.047, .54), (0, .655), (-.047, .54), (-.049, .30)]
    parts = [side(blade, .026, "Steel", bevel=.0115), side([(-.013, .145), (.013, .145), (.012, .50), (0, .55), (-.012, .50)], .032, "Scale", bevel=.003)]
    parts += [stick("Post", (-.072, .024), (-.060, .027), (.095, .027), (.110, .024))]
    parts += [ring("Wrap", (0, 0, z), .0265, .0042, "Gold", (14, 0, 0), 24, 8) for z in (-.050, -.025, 0, .025, .050, .075)]
    parts += [lathe("Guard", [(0, -.125), (.021, -.124), (.026, -.110), (.021, -.085), (.019, 0), (.021, .085), (.026, .110), (.021, .124), (0, .125)], "Gold", (0, 0, .127), (90, 0, 0), 20),
              ball("End", (0, -.128, .131), (.027, .027, .027), "Gold", 18, 12), ball("End", (0, .128, .131), (.027, .027, .027), "Gold", 18, 12),
              ball("Middle", (0, 0, .131), (.034, .040, .030), "Gold", 20, 12), ball("Pommel", (0, 0, -.092), (.036, .036, .032), "Gold", 20, 14)]
    parts += [ball("Gem", (s * .030, 0, .133), (.012, .019, .017), "Cyan", 16, 10) for s in (1, -1)]
    return club("club_sword", parts, .65)


def club_bat():
    parts = [stick("Wood", (.10, .0270), (.18, .0295), (.26, .038), (.34, .050), (.42, .0585), (.52, .0620), (.60, .0610), (.632, .0560), (.648, .0440), (.655, .022), sides=32),
             lathe("Knob", [(0, -.108), (.026, -.107), (.040, -.100), (.043, -.090), (.038, -.079), (.028, -.072), (0, -.070)], "Wood", sides=32), stick("Ink", (-.080, .0272), (.118, .0282), (.124, .0270))]
    parts += [ring("Tape", (0, 0, -.066 + .023 * i), .0266, .0040, "Plate", (16, 0, 0), 24, 8) for i in range(8)]
    parts += [lathe("Stripe", [(a - .003, z - .0005), (a + .0014, z), (b + .0014, z + w), (b - .003, z + w + .0005)], "Post", sides=32) for a, b, z, w in ((.0505, .0536, .343, .024), (.0549, .0562, .381, .012))]
    return club("club_bat", parts, .65)


def club_roller():
    """It has paint on, and the paint runs."""
    top, half = .455, .135
    wire = [(0, 0, .11), (0, 0, .205), (.008, 0, .232), (.030, 0, .247), (.150, 0, .262), (.172, 0, .274), (.182, 0, .298), (.182, 0, top - .035), (.176, 0, top - .012), (.158, 0, top), (.10, 0, top)]
    parts = [stick("HiVis", (-.098, .022), (-.090, .030), (-.060, .0325), (-.030, .0285), (.030, .0285), (.070, .0315), (.110, .027), (.128, .020), (.134, .012)),
             ring("Collar", (0, 0, .100), .0275, .006, "Ink", (0, 0, 0), 24, 8), ring("Collar", (0, 0, -.080), .0300, .005, "Ink", (0, 0, 0), 24, 8),
             tube("Wire", [(p, .0105, .0105) for p in wire], "Steel", 12)]
    parts += [lathe("Roller", rounded(.066, half * 2, .020), "Cyan", (0, 0, top), (0, 90, 0), 36)]
    parts += [lathe("Cap", rounded(.046, .016, .006), "Cream", (s * (half + .002), 0, top), (0, 90, 0), 28) for s in (1, -1)]
    for x, y, long, r in ((-.098, -.030, .090, .015), (-.052, .036, .050, .013), (.000, -.034, .060, .014), (.040, -.028, .115, .016), (.082, .034, .075, .014), (-.010, .044, .105, .015)):
        a = top - .045
        parts.append(tube("Run", [((x, y * 1.35, a + .030), r * .9, r * .9), ((x, y * 1.25, a), r, r), ((x, y * 1.12, a - long * .6), r * .62, r * .62), ((x, y * 1.1, a - long * .85), r * .9, r * .9), ((x, y * 1.1, a - long), r * .8, r * .8), ((x, y * 1.1, a - long - r * .7), r * .2, r * .2)], "Cyan", 12))
    return club("club_roller", parts, .52)


def club_pan():
    """Its bottom does the hitting, so its owner sees what's for breakfast."""
    z, turn = .445, (-90, 0, 0)   # the profile's up is its owner's way
    parts = [stick("Ink", (-.095, .020), (-.088, .028), (-.050, .0305), (.060, .0285), (.120, .024), (.150, .019)), ring("Hole", (0, 0, -.106), .016, .006, "Steel", (0, 90, 0), 20, 8),
             tube("Arm", [((0, 0, .135), .017, .012), ((0, 0, .20), .017, .011), ((0, .004, .262), .024, .011), ((0, .012, .290), .034, .010)], "Steel", 14),
             lathe("Pan", [(0, -.034), (.120, -.034), (.133, -.029), (.143, -.016), (.163, .027), (.167, .032), (.166, .037), (.159, .038), (.154, .032), (.136, -.008), (.126, -.018), (0, -.019)], "Vinyl", (0, 0, z), turn, 44),
             lathe("Inside", [(0, -.0195), (.120, -.0185), (.128, -.012), (.120, -.0165), (0, -.0165)], "MetalDark", (0, 0, z), turn, 40)]
    edge = [(.083 + .012 * math.sin(3 * a + .6) + .009 * math.sin(5 * a)) for a in (math.tau * i / 40 for i in range(40))]
    white = extrude("White", [(edge[i] * math.cos(math.tau * i / 40) - .006, edge[i] * math.sin(math.tau * i / 40) + z - .004) for i in range(40)], .018, "Tooth", (0, -.006, 0), bevel=.006)
    parts += [white, ball("Yolk", (.010, .004, z + .010), (.036, .022, .036), "Yellow", 24, 14), ball("Shine", (.022, .021, z + .024), (.008, .005, .007), "Tooth", 10, 8)]
    return club("club_pan", parts, .60)


def club_plunger():
    parts = [stick("Wood", (-.105, .020), (-.098, .027), (-.085, .030), (.30, .0285), (.43, .0275)),
             lathe("Cup", [(0, .400), (.034, .400), (.040, .407), (.041, .430), (.046, .445), (.075, .462), (.108, .490), (.127, .525), (.133, .560), (.141, .572), (.143, .582), (.137, .590), (.126, .588), (.118, .560), (.108, .525), (.080, .492), (0, .480)], "Post", sides=40),
             ring("Lip", (0, 0, .417), .040, .008, "Post", (0, 0, 0), 32, 10), ring("Fold", (0, 0, .500), .115, .006, "Post", (0, 0, 0), 36, 8),
             ring("Band", (0, 0, .250), .0275, .004, "Cream", (0, 0, 0), 24, 8), ring("Band", (0, 0, .268), .0275, .004, "Cream", (0, 0, 0), 24, 8)]
    return club("club_plunger", parts, .58)


def club_baguette():
    def bend(z):
        return .030 * ((z - .10) / .5) ** 2 if z > .10 else 0
    rings = ((-.100, .008), (-.094, .020), (-.070, .028), (0, .0290), (.08, .0295), (.13, .036), (.19, .049), (.27, .058), (.38, .061), (.50, .056), (.58, .043), (.625, .027), (.645, .010))
    parts = [tube("Bread", [((0, bend(z), z), r, r * .92) for z, r in rings], "Crust", 28)]
    for i, z in enumerate((.185, .275, .365, .455, .540)):   # cut across on a slant, and they opened in the oven
        r = .050 if z < .2 or z > .5 else .058
        for front in (1, -1):
            parts.append(ball("Cut", (0, bend(z) + front * r * .72, z), (.040 * r / .058, .020, .017), "Crumb", 18, 10, rot=(0, front * 32, 0)))
    wrap = ((-.056, .0300), (0, .0310), (.080, .0318), (.130, .0385), (.168, .0480))
    parts += [lathe("Paper", [(r - .004, z) for z, r in wrap[:1]] + [(r, z) for z, r in wrap] + [(wrap[-1][1] - .005, .167)], "Cream", sides=28)]
    parts += [lathe("Stripe", [(a, z), (a + .0022, z + .002), (b + .0022, z + .012), (b, z + .014)], "Post", sides=28) for a, b, z in ((.0358, .0382, .112), (.0410, .0445, .140))]
    return club("club_baguette", parts, .62)


def club_guitar():
    """By the neck, so it's upside down. The strings are on its owner's side."""
    low, high = .285, .650
    spots = ((0, .030), (.03, .070), (.09, .097), (.18, .106), (.28, .100), (.38, .084), (.46, .080), (.56, .100), (.68, .131), (.80, .139), (.90, .122), (.97, .078), (1, .030))
    ts = np.linspace(0, 1, 25)
    half = np.interp(ts, [a for a, _ in spots], [b for _, b in spots])
    outline = [(float(w), low + (high - low) * float(t)) for t, w in zip(ts, half)]
    outline += [(-x, z) for x, z in reversed(outline)]
    inner = [(x * .90, .4675 + (z - .4675) * .93) for x, z in outline]
    parts = [cushion("Body", outline, .070, "Post"), cushion("Top", inner, .008, "Crust", .034, .003),
             cylinder("Hole", (0, .038, .405), .036, .036, .006, "Vinyl", 28, .002, (90, 0, 0)), ring("Rose", (0, .039, .405), .038, .005, "Cream", (90, 0, 0), 30, 8),
             box("Bridge", (0, .042, .540), (.078, .014, .020), "Walnut", .005), box("Saddle", (0, .049, .538), (.056, .006, .006), "Tooth", .002)]
    parts += [stick("Walnut", (-.075, .020), (-.068, .026), (0, .0275), (.20, .0285), (.30, .030)), box("Board", (0, .025, .145), (.046, .016, .440), "Vinyl", .005)]
    parts += [box("Fret", (0, .0335, z), (.044, .003, .004), "Gold", .001) for z in (.085, .135, .182, .226, .266, .302, .334)]
    parts += [extrude("Head", [(-.024, -.062), (.024, -.062), (.041, -.090), (.036, -.180), (.012, -.192), (-.012, -.192), (-.036, -.180), (-.041, -.090)], .026, "Walnut", (0, .004, 0), bevel=.007)]
    for s in (1, -1):
        for z in (-.098, -.130, -.162):
            parts += [cylinder("Peg", (s * .046, .004, z), .005, .005, .022, "Steel", 10, .001, (0, 90, 0)), ball("Key", (s * .061, .004, z), (.009, .007, .012), "Cream", 12, 8)]
    parts += [rod((x * .7, .036, -.075), (x, .051, .536), .0016, "Steel", sides=6) for x in (-.0165, -.0055, .0055, .0165)]
    return club("club_guitar", parts, .62)


def club_hammer():
    """The toy sort that squeaks."""
    z = .500
    fold = lambda y, r: [(r - .012, y - .012), (r, y - .004), (r, y + .004), (r - .012, y + .012)]
    bellows = [(0, .060)] + [p for i in range(3) for p in fold(.074 + .024 * i, .083)] + [(0, .134)]
    parts = [stick("Yellow", (-.105, .020), (-.098, .030), (-.080, .033), (-.055, .0285), (.055, .0285), (.090, .0265), (.45, .0265)),
             ring("Collar", (0, 0, .412), .030, .010, "Yellow", (0, 0, 0), 28, 10), lathe("Middle", rounded(.082, .136, .012), "Cyan", (0, 0, z), (90, 0, 0), 36)]
    for turn in (90, -90):
        parts += [lathe("Bellows", bellows, "Yellow", (0, 0, z), (turn, 0, 0), 36), lathe("Face", [(a, b + .156) for a, b in rounded(.098, .052, .018)], "Post", (0, 0, z), (turn, 0, 0), 40)]
    parts += [extrude("Star", [((.052 if i % 2 == 0 else .024) * math.sin(math.pi * i / 5), (.052 if i % 2 == 0 else .024) * math.cos(math.pi * i / 5)) for i in range(10)], .010, "Yellow", (s * .081, 0, z), (0, 0, 90), .002) for s in (1, -1)]
    return club("club_hammer", parts, .58)


def club_lollipop():
    z = .470
    parts = [stick("Cream", (-.105, .018), (-.098, .0265), (-.085, .0285), (.36, .0280)), lathe("Sweet", rounded(.158, .062, .026), "Gum", (0, 0, z), (90, 0, 0), 48)]
    for face in (1, -1):
        swirl = []
        for i in range(64):
            t = i / 63
            r, a = .006 + .136 * t, 2.6 * math.tau * t
            fat = .0155 * min(1, .5 + t * 2, (1 - t) * 9 + .25)
            swirl.append(((face * r * math.cos(a), face * .0265, z + r * math.sin(a)), fat, fat * .9))
        parts.append(tube("Swirl", swirl, "Tooth", 12))
    parts += [ball("Knot", (0, .034, .300), (.018, .014, .016), "Violet", 14, 10)]
    for s in (1, -1):
        parts += [ball("Bow", (s * .044, .034, .311), (.036, .012, .024), "Violet", 18, 10, rot=(0, s * -24, 0)), ball("Tail", (s * .020, .034, .268), (.010, .007, .034), "Violet", 12, 8, rot=(0, s * -22, 0))]
    parts += [ring("Ribbon", (0, 0, .300), .028, .007, "Violet", (0, 0, 0), 24, 8)]
    return club("club_lollipop", parts, .60)


def club_hockey():
    """An ice hockey stick, taped at both ends."""
    blade = [(-.030, .520), (.026, .512), (.060, .560), (.215, .600), (.232, .620), (.226, .660), (.200, .672), (.030, .640), (-.016, .610)]
    parts = [stick("Ink", (-.105, .020), (-.098, .030), (-.080, .031), (-.072, .0285), (.098, .0285), (.104, .026)),
             tube("Shaft", [((0, 0, .10), .0265, .020), ((0, 0, .30), .0265, .019), ((-.002, 0, .55), .027, .017)], "Post", 20, power=3.5),
             cushion("Blade", blade, .028, "Cream", soft=.010)]
    parts += [box("Tape", (.070 + .040 * i, 0, .607 + .010 * i), (.026, .036, .078), "Ink", .006, 2, (0, -14, 0)) for i in range(4)]
    parts += [ring("Wrap", (0, 0, -.060 + .024 * i), .0280, .0040, "Plate", (16, 0, 0), 24, 8) for i in range(7)]
    parts += [box("Stripe", (0, 0, z), (.056, .043, .016), "Cream", .004, 2) for z in (.210, .240)]
    return club("club_hockey", parts, .62)


def club_racket():
    z, a, b, n = .480, .128, .160, 44
    rim = [(math.sin(math.tau * i / n) * a, 0, z - math.cos(math.tau * i / n) * b) for i in range(n + 1)]
    parts = [stick("Ink", (-.105, .026), (-.100, .0335), (-.085, .0330), (-.072, .0285), (.120, .0275), (.126, .024)), tube("Rim", [(p, .0135, .0165) for p in rim], "Cyan", 14)]
    parts += [ring("Wrap", (0, 0, -.060 + .025 * i), .0275, .0042, "Plate", (16, 0, 0), 24, 8) for i in range(8)]
    for s in (1, -1):
        parts.append(tube("Throat", [((s * x, 0, h), .0135, .0155) for x, h in ((.008, .115), (.016, .190), (.040, .270), (.072, .345))], "Cyan", 12))
    for i in range(-5, 6):
        x = i * .0215
        half = b * math.sqrt(1 - (x / a) ** 2)
        parts.append(rod((x, 0, z - half), (x, 0, z + half), .0021, "Tooth", sides=6))
    for i in range(-6, 7):
        h = i * .0225
        half = a * math.sqrt(1 - (h / b) ** 2)
        parts.append(rod((-half, 0, z + h), (half, 0, z + h), .0021, "Tooth", sides=6))
    parts.append(box("Damper", (0, 0, z - b + .034), (.030, .014, .016), "Yellow", .004, 2))
    return club("club_racket", parts, .62)


def club_umbrella():
    """Rolled up, by the end that goes on the ground, so the crook does the hitting."""
    folds, rows = 8, []
    for h, r in ((.090, .0285), (.110, .034), (.20, .046), (.32, .054), (.41, .050), (.44, .036), (.446, .016)):
        rows.append([Vector((math.cos(t) * r * (1 + .17 * math.cos(folds * t + h * 9)), math.sin(t) * r * (1 + .17 * math.cos(folds * t + h * 9)), h)) for t in (math.tau * i / 64 for i in range(64))])
    from clothes import sheet
    parts = [stick("Ink", (-.120, .010), (-.108, .020), (-.100, .0270), (.095, .0285), (.100, .026)), sheet("Cloth", rows, "Violet"), ring("Strap", (0, 0, .300), .056, .007, "Yellow", (0, 0, 0), 32, 8),
             ball("Popper", (0, -.064, .300), (.011, .007, .011), "Gold", 12, 8), tube("Shaft", [((0, 0, .43), .012, .012), ((0, 0, .520), .012, .012)], "Steel", 14)]
    crook = [(0, 0, .500), (0, 0, .575)] + [(.055 - .055 * math.cos(a), 0, .585 + .060 * math.sin(a)) for a in (math.radians(d) for d in range(10, 181, 14))] + [(.110, 0, .555)]
    parts += [tube("Crook", [(p, .0235, .0235) for p in crook], "Walnut", 18), ball("End", (.110, 0, .552), (.0265, .0265, .020), "Gold", 16, 10), ring("Collar", (0, 0, .512), .022, .007, "Gold", (0, 0, 0), 24, 8)]
    return club("club_umbrella", parts, .60)


CLUBS = {"Chicken": (rubber_chicken, False), "Sword": (club_sword, False), "Bat": (club_bat, False), "Roller": (club_roller, False), "Pan": (club_pan, True), "Plunger": (club_plunger, False),
         "Baguette": (club_baguette, True), "Guitar": (club_guitar, True), "Hammer": (club_hammer, False), "Lollipop": (club_lollipop, True),
         "Hockey": (club_hockey, False), "Racket": (club_racket, False), "Umbrella": (club_umbrella, False)}   # as in Style.cs, and whether its best side is its owner's


def club_icon(name):
    """Its picture in the wardrobe, see-through round the edges: leaning over, with the handle at the bottom left."""
    make, back = CLUBS[name]
    reset()
    objs = [o for o in make() if o.type == "MESH"]
    lean = Matrix.Rotation(math.radians(-42 if back else 42), 4, "Y")
    for o in objs:
        o.data.transform(lean @ Matrix.Rotation(math.radians(0 if back else {"Sword": 72, "Hammer": 62, "Chicken": 50}.get(name, 0)), 4, "Z") @ Matrix.Translation(o.location))
        o.location = (0, 0, 0)
    spots = np.array([v.co for o in objs for v in o.data.vertices])
    low, high = spots.min(0), spots.max(0)
    far = max(high[0] - low[0], high[2] - low[2]) * 1.10
    render(os.path.join(ROOT, "..", "unity", "Assets", "icons", "looks", f"Melee_{name}.png"), tuple((low + high) / 2), far * 100 / 36, (256, 256), yaw=180 if back else 0, pitch=8, lens=100, samples=48, transparent=True)



def gun_icon(make):
    """Its picture for the vote: side on and nose up a little, pointing right."""
    reset()
    objs = [o for o in make() if o.type == "MESH"]
    lean = Matrix.Rotation(math.radians(-14), 4, "Y") @ Matrix.Rotation(math.radians(90 + 16), 4, "Z")
    for o in objs:
        o.data.transform(lean @ Matrix.Translation(o.location))
        o.location = (0, 0, 0)
    spots = np.array([v.co for o in objs for v in o.data.vertices])
    low, high = spots.min(0), spots.max(0)
    far = max(high[0] - low[0], (high[2] - low[2]) * 8 / 5) * 1.06
    render(os.path.join(ROOT, "..", "unity", "Assets", "icons", "guns", f"{make.__name__}.png"), tuple((low + high) / 2), far * 100 / 36, (640, 400), yaw=0, pitch=10, lens=100, samples=40, transparent=True)


# ---------- What they shoot, and the hands ----------

def alone(name, parts):
    return [join(parts, name)]


def staple(size=1):
    k = size
    return [rod((-.05 * k, 0, 0), (.05 * k, 0, 0), .011 * k, "Steel", sides=8)] + [tube("Leg", [((s * .05 * k, 0, 0), .011 * k, .011 * k), ((s * .05 * k, -.075 * k, 0), .011 * k, .011 * k), ((s * .05 * k, -.10 * k, 0), .002, .002)], "Steel", 8) for s in (1, -1)]


# What the left hand brings when it reloads, for Reload.cs. Rounds point towards -Y like the guns, and the rest stand up. The hand closes round the origin.

def prop_round():
    return [cylinder("Case", (0, .010, 0), .016, .016, .060, "Gold", 16, .003, (90, 0, 0)), cylinder("Rim", (0, .040, 0), .019, .019, .007, "Gold", 16, .002, (90, 0, 0)),
            tube("Bullet", [((0, y, 0), r, r) for y, r in ((-.018, .0145), (-.034, .0140), (-.046, .009), (-.051, .002))], "Copper", 14)]


def prop_shell(mat="Post"):
    return [cylinder("Hull", (0, -.008, 0), .030, .030, .090, mat, 20, .005, (90, 0, 0)), cylinder("Brass", (0, .042, 0), .0315, .0315, .024, "Gold", 20, .003, (90, 0, 0)),
            cylinder("Rim", (0, .055, 0), .035, .035, .006, "Gold", 20, .002, (90, 0, 0))]


def prop_beans():
    """A sack of coffee, open at the top."""
    sack = tube("Sack", [((0, 0, z), a, b) for z, a, b in ((-.105, .030, .026), (-.100, .062, .050), (-.060, .076, .062), (.0, .070, .058), (.055, .060, .050), (.085, .046, .040), (.100, .056, .050), (.118, .066, .058))], "Cream", 22)
    return [sack, ring("Tie", (0, 0, .084), .047, .007, "Post", (0, 0, 0), 20, 8), ball("Beans", (0, 0, .112), (.056, .049, .016), "Bean", 16, 8),
            box("Label", (0, .060, -.020), (.070, .010, .070), "Copper", .004, 2), ball("Bean", (0, .068, -.020), (.016, .007, .024), "Bean", 12, 8)]


def prop_jug():
    """A measuring jug. Its spout is towards the runner's right."""
    return [tube("Jug", [((0, 0, z), r, r) for z, r in ((-.090, .040), (-.086, .056), (-.02, .060), (.06, .066), (.088, .070), (.092, .066))], "Bubble", 24),
            tube("Water", [((0, 0, z), r, r) for z, r in ((-.080, .040), (-.078, .050), (-.02, .054), (.045, .058), (.048, .050))], "Cyan", 22),
            ring("Lip", (0, 0, .090), .068, .007, "Cream", (0, 0, 0), 24, 8), ball("Spout", (-.070, 0, .084), (.022, .020, .014), "Cream", 12, 8),
            tube("Ear", [((.062, 0, .060), .010, .012), ((.105, 0, .050), .010, .012), ((.112, 0, .0), .010, .012), ((.095, 0, -.045), .010, .012), ((.056, 0, -.050), .010, .012)], "Cream", 10)]


def prop_soap():
    """Washing-up liquid with a squirty top."""
    return [tube("Bottle", [((0, 0, z), a, b) for z, a, b in ((-.095, .030, .024), (-.090, .046, .034), (.0, .048, .036), (.040, .040, .032), (.062, .024, .022), (.066, .018, .018))], "Yellow", 20),
            cylinder("Collar", (0, 0, .074), .022, .022, .018, "Violet", 16, .004), cylinder("Nozzle", (0, 0, .096), .013, .007, .030, "Violet", 12, .003),
            box("Label", (0, .034, -.030), (.056, .010, .060), "Cream", .004, 2), ball("Bubble", (.008, .041, -.026), (.013, .005, .013), "Sky", 12, 8), ball("Bubble", (-.012, .041, -.040), (.008, .005, .008), "Sky", 10, 7)]


def sleeve(hand, toward, sleeve_at=.20):
    """A wristband and a rolled sleeve for a hand's forearm, which starts at its wrist."""
    d, o = Vector(toward).normalized(), Vector(hand.out((0, 0, 0)))
    cuff = [(-.016, .049), (-.019, .056), (-.012, .063), (0, .066), (.016, .067), (.030, .066), (.10, .068), (.30, .074), (.55, .080)]
    return [tube("Sleeve", [(o + d * (sleeve_at + x), r, r) for x, r in cuff], "Sleeve", 28),
            tube("Trim", [(o + d * (sleeve_at + x), r, r) for x, r in ((-.024, .050), (-.027, .058), (-.022, .066), (-.008, .070), (.010, .070), (.022, .068), (.024, .060))], "Cream", 28),
            tube("Band", [(o + d * x, r, r) for x, r in ((.046, .030), (.045, .037), (.049, .0415), (.058, .043), (.070, .0435), (.079, .0425), (.083, .038), (.082, .030))], "Yellow", 28)]


BIG = 1.35   # how much bigger than life these hands are, so they can close round things this chunky. Grips.cs and GunView.cs allow for it


def grown(parts):
    """A hand is posed and covered life size, and then made bigger about what it holds."""
    for o in parts:
        o.data.transform(Matrix.Scale(BIG, 4) @ o.matrix_basis)
        o.matrix_basis = Matrix()
    return parts


def around(parts):
    """These parts as something for a hand to close round. They're gone afterwards."""
    bpy.context.view_layer.update()
    solid = hands.Solid([o for o in parts if o.type == "MESH"], BIG)
    for o in parts:
        bpy.data.objects.remove(o)
    return solid


def fist(solid, radius, knuckles, thumb, left=False, middle=(0, .072, -.0165)):
    """A hand closed right round a handle, the thumb over the fingers. thumb is the way the handle runs, and radius about how thick it is."""
    hand = hands.Hand(knuckles, thumb, middle=middle, left=left).seat(solid).close(solid)
    handle = hands.bar(radius, thumb)
    return hand.thumb((.032, .028, -.046), (.036, .046, -.076), (.030, .080, -.084), on=lambda p: np.minimum(handle(p), hand.fist(p)))


def wrist(hand):
    """Where arm_bare joins, for Grips.cs and GunView.cs."""
    at = hand.out((0, 0, 0)) * BIG
    print(f"    wrist in Unity ({-at[0]:.3f}f, {at[2]:.3f}f, {-at[1]:.3f}f)")
    return hand


def whole(name, hand, way):
    """For first person: the hand runs into its arm."""
    hand.arm(way, .24)
    return alone(name, grown([hand.mesh()] + sleeve(hand, way)))


def only(name, hand, _):
    """For a runner seen from outside: no arm, and an empty where theirs joins."""
    made = alone(name, grown([hand.mesh(keep=3000)]))
    e = bpy.data.objects.new("Wrist", None)
    bpy.context.scene.collection.objects.link(e)
    e.empty_display_size, e.location = .02, Vector(hand.out((0, 0, 0))) * BIG
    return made + [e]


def on_grip():
    """The right hand closed round a gun's grip with a finger on the trigger, and the way its arm runs: back and down."""
    lean = math.radians(12)
    handle, pulled, turn = around(grip("Ink")), around(grip("Ink") + trigger("Ink")), math.radians(50)
    hand = hands.Hand((math.sin(turn), -math.cos(turn), 0), (0, -math.sin(lean), math.cos(lean)), (0, .004, -.035), (0, .068, -.0165)).seat(handle)
    hand.close(handle).close(pulled, only=(0,), most=(60, 70, 50))
    hand.thumb((-.0331, .0444, -.0088), (-.0022, .0587, -.0087), (.0235, .0547, -.0085), world=True)   # low enough to be clear of the back of every gun
    return hand, (-.10, .80, -.46)


def on_tail():
    """The right hand round the kipper, which leans back as wet_kipper has it."""
    a = math.radians(42)
    way, tail = Vector((0, -math.cos(a), math.sin(a))), around(wet_kipper())
    return fist(tail, .024 / BIG, (.62, -.78 * math.sin(a), -.78 * math.cos(a)), way, middle=(.01, .072, -.0165)), (-.16, .78, -.50)


def club_hand(left):
    turn, tip, s = math.radians(38), math.radians(14), -1 if left else 1
    handle = around([stick("Wood", (-.20, .0285), (.20, .0285))])
    return wrist(fist(handle, .0285 / BIG, (math.sin(turn) * math.cos(tip) * s, -math.cos(turn) * math.cos(tip), math.sin(tip)), (0, 0, 1), left=left))


def hand_club():
    """The left hand closed round a club's handle. It turns with it, and arm_bare joins it at the wrist."""
    return alone("hand_club", grown([club_hand(True).mesh()]))


def hold_bar():
    """The right one closed tight, round a handle or a string."""
    return alone("hold_bar", grown([club_hand(False).mesh()]))


def hold_club():
    """The right one round a club's handle, which runs slantwise across the palm as people really hold them, so the club goes on the way the arm does and the
    wrist stays straight. ClubSwing.cs says how far the wrist may bend, and turns the hand round the handle to suit the arm."""
    tip, handle = math.radians(42), around([stick("Wood", (-.20, .0285), (.20, .0285))])
    return only("hold_club", wrist(fist(handle, .0285 / BIG, (0, -math.cos(tip), math.sin(tip)), (0, 0, 1))), None)


def grip_hand(thing, turn, at, knuckle=.055, rise=.004):
    """The right hand closed round something wide and upright at the origin. turn is how far round it the knuckles have gone from straight ahead, in
    degrees, and the thumb goes round the back of it, where its owner sees it."""
    a = math.radians(turn)
    hand = hands.Hand((math.sin(a), -math.cos(a), 0), (0, 0, 1), at=at, middle=(0, knuckle, -.0165)).hold(thing)
    back = .2 - float(thing(np.array(((0, .2, .03),)))[0])   # how far towards its owner it reaches
    return hand.thumb((-.018, back + .020, .028 + rise), (.018, back + .016, .040 + rise), (.060, back - .030, .040 + rise), on=thing, world=True)


def hold_can():
    return alone("hold_can", grown([wrist(grip_hand(hands.bar(.052 / BIG), 30, (-.050 / BIG, .012, 0))).mesh()]))


def hold_ball():
    return alone("hold_ball", grown([wrist(grip_hand(hands.globe(.078 / BIG), 26, (-.076 / BIG, .016, 0), rise=-.012)).mesh()]))


def arm_bare():
    """An arm from the wrist at the origin, straight back."""
    hand = hands.Hand((0, -1, 0), (-1, 0, 0), left=True)
    skin = tube("Forearm", [((0, y, 0), r, r) for y, r in ((-.0275, .006), (-.025, .0145), (-.018, .0215), (-.009, .026), (0, .0278), (.03, .0285), (.07, .0325), (.13, .039), (.20, .044), (.24, .046))], "Skin", 28)
    return alone("arm_bare", grown([skin] + sleeve(hand, (0, 1, 0))))


def under(solid, along=0, aside=0, tilt=0, turn=0):
    """Palm up under the front of a gun, the fingers up its far side and the thumb up this one. For a front that's too wide for that, along is metres towards the
    muzzle, aside metres towards its owner's left, tilt how far down the fingers point and turn how far forwards, in degrees."""
    a, t = math.radians(25 + turn), math.radians(tilt)
    way, spot = Vector((-math.cos(a) * math.cos(t), -math.sin(a) * math.cos(t), -math.sin(t))), Vector((aside, -along, 0)) / BIG
    hand = hands.Hand(way, (math.sin(a), -math.cos(a), 0), at=spot, middle=(0, .066, -.0165), left=True).seat(solid).close(solid)
    return hand.thumb(*(Vector(p) + spot for p in ((.062, -.040, .016), (.064, -.060, .050), (.054, -.080, .080))), on=solid, world=True), (.42, .70, -.52)


def over(solid):
    """From the side round a handle that runs along the top, with the fingers over it."""
    hand = hands.Hand((-.62, -.10, .78), (0, 1, 0), middle=(0, .070, -.0165), left=True).seat(solid).close(solid)
    return hand.thumb((.0573, .0339, .0038), (.0838, .0516, -.0080), (.0898, .0697, -.0258)), (.50, .62, -.60)


OVER = {"coffee_grinder"}
# Where the hand goes under the fronts that are too wide to reach round from the middle: see under.
FRONTS = {"disc_jockey": (-.015, -.02, 5, -2.5), "kettle": (.015, -.02, 0, -20), "pinball": (0, .010, 0, -11), "special_delivery": (0, .003, 35, -20), "terrible_twins": (0, -.013, 40, -11)}


def on_front(make):
    """The left hand closed round one gun where its Hold is, and the way its arm runs."""
    parts = make()
    hold = next(o for o in parts if o.name.startswith("Hold")).location.copy()
    for o in parts:
        o.location -= hold
    return over(around(parts)) if make.__name__ in OVER else under(around(parts), *FRONTS.get(make.__name__, ()))


def arm_fist():
    """The left hand loosely closed, knuckles forwards and the thumb across them, with its arm straight behind it. GunView turns both arms over to make the right one."""
    hand = hands.Hand((0, -1, 0), (-.34, 0, .94), middle=(0, .068, -.020), left=True).curl((78, 100, 62), (78, 100, 58), (78, 100, 56), (80, 98, 52))
    hand.thumb((.040, .062, -.012), (.030, .096, -.018), (.006, .112, -.030), on=hand.fist).arm((0, 1, 0), .24)
    return alone("arm_fist", grown([hand.mesh()] + sleeve(hand, (0, 1, 0))))


LOOSE = ((25, 34, 22), (28, 36, 23), (32, 40, 26), (38, 44, 28))   # how the fingers bend in the model itself: a hand nobody's thinking about, a little more closed towards the small finger


def arm_loose():
    """A relaxed left hand on its arm, with bones in the wrist and every finger. LooseHand.cs moves them: open, closed and everything in between. Each bone is
    named after its finger from the forefinger, 0 to 3, and its joint from the knuckle, a to c. The fingers are spread so their skin doesn't touch, or it would
    tear when they move; LooseHand brings them together."""
    hand = hands.Hand((0, -1, 0), (-.34, 0, .94), middle=(0, .068, -.020), left=True).curl(*LOOSE, splay=(17, 5, -7, -20))
    hand.thumb((.046, .050, -.018), (.056, .080, -.030), (.054, .104, -.042)).arm((0, 1, 0), .24)
    rig = bpy.data.objects.new("LooseRig", bpy.data.armatures.new("LooseRig"))
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, head, tail, parent=None):
        b = rig.data.edit_bones.new(name)
        b.head, b.tail = (Vector(hand.out(p)) * BIG for p in (head, tail))
        b.parent = rig.data.edit_bones[parent] if parent else None

    bone("Arm", hand.fore[0], (0, 0, 0))
    bone("Palm", (0, 0, 0), (0, .070, 0), "Arm")
    paths = {f"Finger{i}": f for i, f in enumerate(hand.fingers)}
    paths["Thumb"] = hand.thumbs
    for name, path in paths.items():
        for j, joint in enumerate("abc"):
            bone(name + joint, path[j], path[j + 1], name + "abc"[j - 1] if j else "Palm")
    bpy.ops.object.mode_set(mode="OBJECT")

    def along(p, path):
        """How far p is from a finger's middle, and how far past each joint."""
        d = [b - a for a, b in zip(path, path[1:])]
        t = [(p - a) @ b / (b @ b) for a, b in zip(path, d)]
        far = [np.linalg.norm(p - a - b * min(1, max(0, k))) for a, b, k in zip(path, d, t)]
        i = int(np.argmin(far))
        longs = [np.linalg.norm(b) for b in d]
        gone = sum(longs[:i]) + longs[i] * (t[i] if i == 0 else min(1, max(0, t[i])))
        return far[i], gone, longs

    def weights(co):
        p = hand.into(co)
        name, (_, gone, longs) = min(((n, along(p, f)) for n, f in paths.items()), key=lambda found: found[1][0])
        on = [runner.smooth((gone - at + soft) / (2 * soft)) for at, soft in ((0, .013 if name != "Thumb" else .016), (longs[0], .009), (longs[0] + longs[1], .008))]
        bends = runner.smooth((p[1] + .030) / .050)   # the wrist
        if p[1] < .020:
            return {"Arm": 1 - bends, "Palm": bends}
        return {"Palm": 1 - on[0], name + "a": on[0] * (1 - on[1]), name + "b": on[0] * on[1] * (1 - on[2]), name + "c": on[0] * on[1] * on[2]}

    skin = runner.weigh(join([hand.mesh(fine=.0030, keep=60000)], "Hand"), weights)
    parts = grown([skin] + [runner.weigh(o, lambda _: {"Arm": 1}) for o in sleeve(hand, (0, 1, 0))])
    made = join(parts, "arm_loose")
    runner.attach(made, rig)
    return [made, rig]


def arm_open():
    """The left hand flat on something, its fingers just over the origin, with the arm straight behind it."""
    hand = hands.Hand((0, -1, 0), (-1, 0, 0), middle=(0, .150, -.012), left=True).curl(6, 20, 20, splay=(7, 1, -5, -13))
    hand.thumb((.052, .046, -.016), (.076, .070, -.020), (.090, .090, -.024)).arm((0, 1, 0), .24)
    return alone("arm_open", grown([hand.mesh()] + sleeve(hand, (0, 1, 0))))


GUNS = [peashooter, grandad, chatterbox, bank_shot, sewing_machine, stapler, foreman, hopscotch, jackhammer, pipe_dream, terrible_twins,
        long_goodbye, woodpecker, special_delivery, pinball, coffee_grinder, kettle, disc_jockey, bubble_trouble, captains_hook, wet_kipper, rubber_chicken]
ONE_HANDED = {"peashooter", "grandad", "chatterbox", "bank_shot", "wet_kipper", "rubber_chicken"}
# mitten_ is for first person and hand_ for outside. Grip is the right hand on all of them but the kipper, and the others are the left on each.
HELD = {"grip": on_grip, "kipper": on_tail, **{make.__name__: lambda make=make: on_front(make) for make in GUNS if make.__name__ not in ONE_HANDED}}
OTHERS = {
    **{kind + name: lambda kind=kind, name=name, pose=pose: (whole if kind == "mitten_" else only)(kind + name, *pose()) for kind in ("mitten_", "hand_") for name, pose in HELD.items()},
    "shot_rocket": lambda: alone("shot_rocket", rocket()), "shot_pinball": lambda: alone("shot_pinball", pinball_ball()), "shot_disc": lambda: alone("shot_disc", record(r=.16)),
    "shot_staple": lambda: alone("shot_staple", staple()), "shot_harpoon": lambda: alone("shot_harpoon", harpoon()),
    **{make.__name__: lambda make=make: alone(make.__name__, make()) for make in (prop_round, prop_shell, prop_beans, prop_jug, prop_soap)},
    "prop_shell_blue": lambda: alone("prop_shell_blue", prop_shell("Cyan")),
    "arm_fist": arm_fist, "arm_loose": arm_loose, "arm_open": arm_open, "hand_club": hand_club, "arm_bare": arm_bare,
    "hold_can": hold_can, "hold_ball": hold_ball, "hold_bar": hold_bar, "hold_club": hold_club,
    **{make.__name__: make for make, _ in CLUBS.values() if make is not rubber_chicken},
}
CARRY, GUN_VIEW = (.15, -.20, .54), 50   # as in GunDef and GunView: the grip's place from the eye in metres (right, up, forwards), and the picture's height in degrees


def carried(name):
    """Where GunCatalog says this one is held."""
    text = open(os.path.join(ROOT, "..", "unity", "Assets", "Scripts", "Race", "Arena", "Guns", "GunCatalog.cs")).read()
    found = re.search(r"Carry = new Vector3\(([^)]*)\)", text.split(f'Id = "{name}"')[1].split("new GunDef")[0])
    return tuple(float(n.strip(" f")) for n in found.group(1).split(",")) if found else CARRY


def shoot(path, eye, at, size, fov):
    """A quick render looking from one point at another. `fov` is the picture's height in degrees."""
    render(path, (0, 0, 0), 1, (8, 8), samples=1)   # for its light and sky
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.cycles.samples = 12
    cam = bpy.context.scene.camera
    cam.location = eye
    cam.rotation_euler = (Vector(at) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(fov)
    cam.data.clip_start = .02
    bpy.ops.render.render(write_still=True)


def pixels(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    out = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]
    bpy.data.images.remove(img)
    return out


def sheet(names, folder):
    """Each gun from the side, as its owner sees it, and down the sights."""
    side_size, own_size = (440, 280), (448, 280)
    for make in [g for g in GUNS if not names or g.__name__ in names]:
        name = make.__name__
        reset()
        objs = make()
        low = [o.matrix_world @ Vector(c) for o in objs if o.type == "MESH" for c in o.bound_box]
        ys, zs = [v.y for v in low], [v.z for v in low]
        far = max(max(ys) - min(ys), (max(zs) - min(zs)) * 1.6, .55)
        middle = Vector((0, (max(ys) + min(ys)) / 2, (max(zs) + min(zs)) / 2))
        label = bpy.data.curves.new("Label", "FONT")
        label.body, label.size, label.align_x = name.replace("_", " "), far * .075, "CENTER"
        text = bpy.data.objects.new("Label", label)
        bpy.context.scene.collection.objects.link(text)
        text.location = middle + Vector((-.02, 0, -far * .36))
        text.rotation_euler = (math.radians(90), 0, math.radians(-90))
        label.materials.append(kit.material("Ink"))
        shoot(os.path.join(folder, f"{name}_side.png"), middle + Vector((-far * 2.6, -far * .7, far * .55)), middle, side_size, 21)
        bpy.data.objects.remove(text)
        OTHERS["mitten_kipper" if name == "wet_kipper" else "mitten_grip"]()
        hold = next((o for o in objs if o.name.startswith("Hold")), None)
        if hold and name not in ONE_HANDED:
            for o in OTHERS["mitten_" + name]():
                o.location = hold.location
        right, up, ahead = carried(name)
        back = max(ys)
        eye = Vector((right, ahead, -up))
        shoot(os.path.join(folder, f"{name}_own.png"), eye, eye + Vector((0, -1, 0)), own_size, GUN_VIEW)
        eye = next(o for o in objs if o.name.startswith("Sight")).location + Vector((0, 0, 0))
        eye.y = max(eye.y + .34, back + .16)
        shoot(os.path.join(folder, f"{name}_aim.png"), eye, eye + Vector((0, -1, 0)), own_size, GUN_VIEW)
        print("drew", name, flush=True)


def paste(folder, path, across=3):
    cells = [np.concatenate([pixels(os.path.join(folder, f"{g.__name__}_{view}.png")) for view in ("side", "own", "aim")], axis=1) for g in GUNS]
    cells += [np.ones_like(cells[0])] * (-len(cells) % across)   # fills up the last row
    rows = [np.concatenate(cells[i:i + across], axis=1) for i in range(0, len(cells), across)]
    whole = np.concatenate(rows, axis=0)[::-1]
    h, w, _ = whole.shape
    img = bpy.data.images.new("Sheet", w, h)
    img.pixels = whole.ravel()
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()


STEP, EDGE = .010, .035   # metres between the points of a solid, and how far past the part they go


def solid(objs, pivot=(0, 0, 0)):
    """How far off the skin of something points all round it are, for GunSolids.cs, in Unity's axes. Less than nothing is inside."""
    verts = np.array([o.matrix_world @ v.co for o in objs for v in o.data.vertices])
    shape = hands.Solid(objs, 1.0, 10)
    low, high = verts.min(0) - EDGE, verts.max(0) + EDGE
    low, high = np.array((-high[0], low[2], -high[1])), np.array((-low[0], high[2], -low[1]))
    many = np.ceil((high - low) / STEP).astype(int) + 1
    spots = low + np.stack(np.meshgrid(*[np.arange(n) for n in many], indexing="ij"), -1).reshape(-1, 3) * STEP
    theirs = [Vector((-x, -z, y)) for x, y, z in spots]
    off = np.array([shape.tree.find_nearest(p)[3] for p in theirs])
    within = np.array([shape.holds(p) for p in theirs])
    # Parts are made of pieces that overlap, so the nearest skin to somewhere inside may be inside as well: what counts is the way out.
    tree = KDTree(int((~within).sum()))
    for p in np.array(theirs)[~within]:
        tree.insert(p, 0)
    tree.balance()
    for i in np.nonzero(within)[0]:
        off[i] = STEP * .5 - max(tree.find(theirs[i])[2], STEP * .5)
    px, py, pz = pivot
    return struct.pack("<7f3i", -px, pz, -py, *low, STEP, *(int(n) for n in many)) + np.clip(np.round(off * 2000), -127, 127).astype(np.int8).tobytes()


def solids(names, path):
    """All of these in one file: each gun's parts as gun/Part, and what the left hand brings by its model's name."""
    made = []
    for name in names:
        reset()
        if name == "grip":   # the other hand, which is in the way too
            made.append(("hand_grip", solid(only("hand_grip", *on_grip())[:1])))
        elif name in OTHERS:
            made.append((name, solid([o for o in OTHERS[name]() if o.type == "MESH"])))
        else:
            parts = [o for o in next(g for g in GUNS if g.__name__ == name)() if o.type == "MESH"]
            bpy.context.view_layer.update()
            made += [(f"{name}/{o.name.split('.')[0]}", solid([o], o.location)) for o in parts]
        print("solid", name, flush=True)
    with open(path, "wb") as f:
        f.write(struct.pack("<i", len(made)))
        for name, data in made:
            f.write(bytes([len(name)]) + name.encode() + data)


SOLID = [g.__name__ for g in GUNS if g not in (wet_kipper, rubber_chicken)] + ["grip", "prop_round", "prop_shell", "prop_shell_blue", "prop_beans", "prop_jug", "prop_soap", "shot_rocket", "shot_disc", "shot_harpoon"]


if __name__ == "__main__":
    said = sys.argv[1:]
    if said and said[0] == "solids":   # solids: what hands keep out of while they reload. Run it after changing a gun
        if len(said) > 1:
            solids(said[2:], said[1])
            sys.exit()
        out = os.path.join(ROOT, "..", "unity", "Assets", "models", "guns", "solids.bytes")
        bits = [f"{out}.{i}" for i in range(4)]   # four at once
        if any([p.wait() for p in [subprocess.Popen([sys.executable, __file__, "solids", bit, *SOLID[i::4]]) for i, bit in enumerate(bits)]]):
            sys.exit("One of them failed.")
        made = [open(bit, "rb").read() for bit in bits]
        with open(out, "wb") as f:
            f.write(struct.pack("<i", sum(struct.unpack_from("<i", m)[0] for m in made)) + b"".join(m[4:] for m in made))
        for bit in bits:
            os.remove(bit)
        sys.exit()
    if said and said[0] in ("draw", "paste"):   # draw <folder> [guns]: the pictures. paste <folder>: all of them on one sheet.
        folder = os.path.abspath(said[1])
        os.makedirs(folder, exist_ok=True)
        if said[0] == "draw":
            sheet(said[2:], folder)
        else:
            reset()
            paste(folder, os.path.join(PREVIEWS, "guns.png"))
        sys.exit()
    if said and said[0] == "icon":   # icon [Sword Bat]: what's in the wardrobe
        for name in said[1:] or CLUBS:
            club_icon(name)
        sys.exit()
    if said and said[0] == "vote":   # vote [kettle grandad]: what's voted on
        for make in GUNS:
            if make.__name__ in said[1:] or not said[1:]:
                gun_icon(make)
        sys.exit()
    for name, make in [(g.__name__, g) for g in GUNS] + list(OTHERS.items()):
        if said and name not in said:
            continue
        reset()
        objs = make()
        export(objs, f"guns/{name}.fbx", animated=any(o.type == "ARMATURE" for o in objs))
        meshes = [o for o in objs if o.type == "MESH"]
        print(f"guns/{name}: {sum(triangles(o) for o in meshes)} triangles, {len(meshes)} meshes, {sum(len(o.data.materials) for o in meshes)} colours")
