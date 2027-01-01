"""Everything the runner can wear: outfits, faces, hair, hats and bits for the face. runner.py puts them all on one skeleton, so the game
shows one of each. The names have to match unity/Assets/Scripts/Race/Style.cs.

Materials the game colours: Shirt (main colour), Shorts (second colour), Skin, Hair and Eye. Nothing else should use those.
    python clothes.py sheet     previews/outfits.png, faces.png, hairstyles.png, wardrobe.png
    python clothes.py icons     the pictures on the character screen
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

import props
from kit import (PALETTE, ROOT, ball, box, capsule_rings, cylinder, extrude, join, render, reset, ring, tube)
from runner import (ANKLE, ELBOW, HEAD, KNEE, SHOULDER, THIGH, WRIST, Pose, attach, build_rig, flip, hair_cap, hang, heel_to_toe, idle, limb, rigid, smooth, surface_patch, sweatband, torso, weigh)
import runner

PALETTE.update({"HiVis": "FF7A1F", "Silver": "DDE5EE", "Denim": "3C6EA8", "Leather": "7A4A2B", "Black": "23253A", "Sole": "F4EFE4", "Tongue": "F0628C", "Lip": "D9485F", "Freckle": "C9825C"})

SIDES = ((1, "L"), (-1, "R"))
UP = Vector((0, 0, 1))
TORSO = [(0.545, .185, .150), (0.55, .205, .168), (0.57, .212, .175), (0.63, .212, .178), (0.70, .207, .172), (0.77, .205, .163), (0.84, .205, .152),
         (0.90, .192, .138), (0.945, .150, .115), (0.975, .100, .090), (0.985, .080, .075)]


# ---------- Where things are, and which bones they follow ----------

def side(s):
    m = (lambda v: Vector(v)) if s > 0 else flip
    return [m(v) for v in (SHOULDER, ELBOW, WRIST, THIGH, KNEE, ANKLE)]


def arm_weight(s, name):
    sh, el, wr = side(s)[:3]
    d = (el - sh).normalized()
    bend = limb(sh, el, f"UpperArm.{name}", f"LowerArm.{name}", 0.11)

    def fn(co):
        t = smooth((co - sh).dot(d) / 0.10 + 0.55)
        if t >= 1:
            return bend(co)
        return {"Chest": 1 - t, f"UpperArm.{name}": t}
    return fn


def leg_weight(s, name):
    kn = side(s)[4]

    def fn(co):
        top = smooth((0.50 - co.z) / 0.12 + 0.35)
        t = smooth((kn.z - co.z) / 0.11 + 0.5)
        return {"Hips": 1 - top, f"UpperLeg.{name}": top * (1 - t), f"LowerLeg.{name}": top * t}
    return fn


def girth(z, grow=0.0):
    """How wide and deep the body is at a height."""
    z = min(max(z, TORSO[1][0]), TORSO[-1][0])
    for (z0, a0, b0), (z1, a1, b1) in zip(TORSO, TORSO[1:]):
        if z <= z1:
            t = (z - z0) / (z1 - z0)
            return a0 + (a1 - a0) * t + grow, b0 + (b1 - b0) * t + grow
    return TORSO[-1][1] + grow, TORSO[-1][2] + grow


def chest(x, z, lift=0.0, back=False):
    """A place on the front of the body, or the back."""
    rx, ry = girth(z)
    y = ry * max(0, 1 - abs(x / rx) ** 2.25) ** (1 / 2.25) + lift
    return Vector((x, y if back else -y, z))


class Kit:
    """Collects parts that already know which bones they follow."""

    def __init__(self):
        self.parts = []

    def add(self, obj, fn=torso):
        self.parts.append(weigh(obj, fn))
        return self

    def done(self, name):
        return join(self.parts, name)

    # ---------- Tops ----------

    def top(self, mat, grow=0.0, low=.545, collar="Trim", hem="Trim"):
        rings = [(z, a + grow, b + grow) for z, a, b in TORSO if z >= low]
        if low < .545:
            rings = [(low, .190 + grow, .155 + grow), (low + .006, .208 + grow, .172 + grow)] + [(z, a + grow, b + grow) for z, a, b in TORSO[2:]]
        self.add(tube("Shirt", [((0, 0, z), a, b) for z, a, b in rings], mat, 28, power=2.25))
        if collar:
            self.add(ring("Collar", (0, 0, .968), .098 + grow * .5, .018, collar), rigid("Chest"))
        if hem:
            self.add(ring("Hem", (0, 0, low + .015), .196 + grow, .014, hem))
        return self

    def short_sleeves(self, mat, cuff="Trim", grow=0.0):
        for s, n in SIDES:
            sh, el, wr = side(s)[:3]
            d = (el - sh).normalized()
            self.add(tube("Sleeve", [(sh + d * x, r + grow, r + grow) for x, r in [(-.075, .045), (-.05, .074), (-.02, .088), (.02, .092), (.07, .090), (.115, .088), (.118, .070)]], mat, 20), arm_weight(s, n))
            if cuff:
                self.add(ring("Cuff", sh + d * .112, .080 + grow, .013, cuff, rot=(0, s * 135, 0), segments=24), arm_weight(s, n))
        return self

    def long_sleeves(self, mat, cuff="Trim", loose=0.0, cuff_thick=.018):
        for s, n in SIDES:
            sh, el, wr = side(s)[:3]
            d, far = (wr - sh).normalized(), (wr - sh).length
            ends = [(-.075, .045), (-.05, .074), (-.02, .090)]
            along = [(far * t, .092 - .014 * t + loose * math.sin(t * math.pi)) for t in (.06, .15, .25, .35, .42, .48, .54, .60, .68, .78, .88)]
            self.add(tube("Sleeve", [(sh + d * x, r, r) for x, r in ends + along + [(far - .030, .074), (far - .026, .058)]], mat, 20), arm_weight(s, n))
            if cuff:
                self.add(ring("Cuff", wr - d * .034, .066, cuff_thick, cuff, rot=(0, s * 135, 0), segments=22), rigid(f"LowerArm.{n}"))
        return self

    def gloves(self, mat, cuff=None):
        """The same mittens as the hands, a little bigger."""
        for s, n in SIDES:
            sh, el, wr = side(s)[:3]
            d = (el - sh).normalized()
            palm = wr + d * .055
            up = Vector((s * .7071, 0, .7071))
            hand = rigid(f"Hand.{n}")
            self.add(ball("Palm", palm, (.088, .070, .078), mat, 20, 12, (0, s * 45, 0)), hand)
            for i, y in enumerate((-.036, 0, .036)):
                base = palm + d * .035 + Vector((0, y, 0))
                self.add(tube("Finger", capsule_rings(base, base + d * (.054 if i == 1 else .046), .036, .032, 2, 3), mat, 12), hand)
            tb = palm + Vector((0, -.045, 0)) - d * .005
            self.add(tube("Thumb", capsule_rings(tb, tb + Vector((0, -.042, 0)) + d * .022 + up * .012, .035, .032, 2, 3), mat, 12), hand)
            if cuff:
                self.add(tube("GloveCuff", [(wr + d * x, r, r) for x, r in ((-.075, .066), (-.070, .082), (-.02, .076), (.0, .070), (.004, .055))], cuff, 20), rigid(f"LowerArm.{n}"))
        return self

    # ---------- Bottoms ----------

    def pelvis(self, mat, grow=0.0):
        return self.add(tube("Pelvis", [((0, 0, z), a + grow, b + grow) for z, a, b in [(.425, .090, .085), (.43, .130, .120), (.45, .172, .142), (.49, .194, .158), (.54, .198, .160), (.60, .196, .158)]], mat, 28, power=2.3))

    def shorts(self, mat, trim="Trim"):
        self.pelvis(mat)
        for s, n in SIDES:
            self.add(tube("ShortsLeg", [(Vector((s * x, 0, z)), r, r * 1.08) for x, z, r in [
                (.095, .545, .080), (.100, .52, .108), (.108, .48, .118), (.116, .43, .121), (.122, .375, .124), (.123, .365, .122), (.123, .363, .100)]], mat, 22), leg_weight(s, n))
            if trim:
                self.add(ring("ShortsTrim", (s * .1225, 0, .374), .126, .014, trim, segments=24), leg_weight(s, n))
        return self

    def trousers(self, mat, cuff=None, loose=0.0, low=.135):
        self.pelvis(mat)
        rings = [(.095, .545, .080), (.100, .52, .108), (.108, .48, .117), (.114, .43, .114), (.120, .38, .108), (.123, .345, .104), (.125, .315, .101), (.126, .285, .099), (.127, .25, .096), (.129, .20, .094 + loose)]
        rings = [r for r in rings if r[1] > low + .03] + [(.130, low + .012, .092 + loose), (.130, low, .090 + loose), (.130, low - .002, .070)]
        for s, n in SIDES:
            self.add(tube("TrouserLeg", [(Vector((s * x, .004, z)), r, r * 1.06) for x, z, r in rings], mat, 22), leg_weight(s, n))
            if cuff:
                self.add(ring("TrouserCuff", (s * .130, .004, low + .012), .088 + loose, .017, cuff, segments=22), rigid(f"LowerLeg.{n}"))
        return self

    # ---------- Feet ----------

    def socks(self, mat="Trim", high=.222):
        for s, n in SIDES:
            self.add(tube("Sock", [(Vector((s * .13, .01, z)), r, r) for z, r in [(.09, .074), (.14, .078), (high - .032, .080), (high - .022, .088), (high, .088), (high + .008, .080), (high + .009, .060)]], mat, 18), rigid(f"LowerLeg.{n}"))
        return self

    def shoes(self, mat="Shoe", accent="ShoeAccent", lace="Shirt", toe=True):
        for s, n in SIDES:
            x, foot = s * .135, heel_to_toe(n)
            shoe = ball("Shoe", (x, -.040, .080), (.093, .165, .082), mat, 24, 14)
            for v in shoe.data.vertices:
                v.co.z = max(v.co.z, .035)
                if v.co.y > 0 and v.co.z > .08:
                    v.co.z += (v.co.z - .08) * .35 * smooth(v.co.y / .08)
            self.add(shoe, foot)
            self.add(tube("Sole", [((x, -.040, z), r * .100, r * .175) for z, r in [(.004, .88), (.008, .97), (.020, 1), (.042, 1), (.050, .96)]], accent, 28, power=2.3), foot)
            if toe:
                self.add(ball("ToeCap", (x, -.128, .062), (.078, .080, .052), accent, 20, 10), foot)
            if lace:
                for y in (-.075, -.045):
                    z = .150 + (y + .075) * .35
                    self.add(tube("Lace", capsule_rings((x - .032, y, z), (x + .032, y, z), .010, .010, 2, 2), lace, 8), foot)
        return self

    def boots(self, mat, sole, high=.24, cuff=None, toe=None):
        self.shoes(mat, sole, None, False)
        for s, n in SIDES:
            shin = rigid(f"LowerLeg.{n}")
            self.add(tube("Shaft", [(Vector((s * .132, .012, z)), r, r * 1.04) for z, r in [(.07, .080), (.11, .090), (.16, .096), (high - .02, .106), (high, .108), (high + .003, .085)]], mat, 22), shin)
            if cuff:
                self.add(tube("BootCuff", [(Vector((s * .132, .012, high + dz)), r, r * 1.04) for dz, r in [(-.045, .100), (-.042, .118), (.0, .124), (.010, .120), (.012, .09)]], cuff, 22), shin)
            if toe:
                self.add(ball("ToeCap", (s * .135, -.128, .062), (.080, .082, .056), toe, 20, 10), heel_to_toe(n))
        return self

    def bare_feet(self):
        for s, n in SIDES:
            x, foot = s * .132, heel_to_toe(n)
            f = ball("BareFoot", (x, -.035, .052), (.070, .135, .056), "Skin", 20, 12)
            for v in f.data.vertices:
                v.co.z = max(v.co.z, .006)
            self.add(f, foot)
            self.add(ball("Heel", (x, .035, .070), (.062, .062, .066), "Skin", 16, 10), foot)
            for i, (dx, r) in enumerate(((-.044, .030), (-.008, .024), (.022, .022), (.048, .019))):
                self.add(ball("Toe", (x + s * dx, -.158 + i * .012, .030), (r, r * 1.2, r), "Skin", 12, 8), foot)
        return self

    # ---------- Details ----------

    def belt(self, mat="Leather", buckle="Yellow", z=.575, grow=.006):
        a, b = girth(z, grow)
        self.add(tube("Belt", [((0, 0, z + dz), a + g, b + g) for dz, g in ((-.026, -.012), (-.024, .004), (.024, .004), (.026, -.012))], mat, 30, power=2.25))
        if buckle:
            self.add(box("Buckle", chest(0, z, .010 + grow), (.075, .022, .060), buckle, .010, 3))
        return self

    def buttons(self, mat, zs, x=0.0, lift=.004, size=.016):
        for z in zs:
            for dx in ((x, -x) if x else (0,)):
                self.add(ball("Button", chest(dx, z, lift), (size, size * .6, size), mat, 12, 8))
        return self

    def patch(self, points, mat, lift=.006, back=False, name="Patch"):
        """A flat shape from (x, z) corners that follows the body, thick enough to have an edge."""
        middle = sum((Vector(p) for p in points), Vector((0, 0))) / len(points)
        rings = []
        for scale, up in ((1, -.012), (1, lift * .6), (.94, lift), (.5, lift + .001), (.02, lift + .001)):
            rings.append([chest(middle.x + (x - middle.x) * scale, middle.y + (z - middle.y) * scale, up, back) for x, z in points])
        self.add(sheet(name, rings, mat, back))
        return self


def sheet(name, rings, mat, flip_it=False):
    """Skins loops of the same number of points, and closes both ends."""
    import bmesh
    from kit import finish
    bm = bmesh.new()
    loops = [[bm.verts.new(p) for p in loop] for loop in rings]
    n = len(loops[0])
    for a, b in zip(loops, loops[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(loops[0][::-1])
    bm.faces.new(loops[-1])
    return finish(bm, name, mat)


def rounded(x0, x1, z0, z1, r=.02, steps=4):
    """The corners of a rounded box."""
    out = []
    for cx, cz, a0 in ((x1 - r, z1 - r, 0), (x0 + r, z1 - r, 90), (x0 + r, z0 + r, 180), (x1 - r, z0 + r, 270)):
        out += [(cx + math.cos(math.radians(a0 + 90 * i / steps)) * r, cz + math.sin(math.radians(a0 + 90 * i / steps)) * r) for i in range(steps + 1)]
    return out


def star(size, cx=0.0, cz=0.0, points=5, inner=.48):
    return [(cx + math.sin(math.pi * k / points) * size * (1 if k % 2 == 0 else inner), cz + math.cos(math.pi * k / points) * size * (1 if k % 2 == 0 else inner)) for k in range(points * 2)]


# ---------- Outfits ----------

def racer(k):
    k.top("Shirt").shorts("Shorts").short_sleeves("Shirt").socks().shoes()
    for sign, name in ((-1, "Bib"), (1, "BibBack")):
        bib = tube(name, [((0, sign * y, z), w, .012) for z, w, y in [(.660, .095, .177), (.665, .112, .178), (.74, .118, .171), (.82, .112, .163), (.825, .095, .162)]], "Trim", 24, power=6)
        for v in bib.data.vertices:
            v.co.y -= sign * .55 * v.co.x ** 2 / .2
        k.add(bib)
    for s, n in SIDES:
        sh, el, wr = side(s)[:3]
        k.add(ring("Wristband", wr - (el - sh).normalized() * .045, .052, .019, "ShoeAccent", rot=(0, s * 135, 0), segments=20), rigid(f"LowerArm.{n}"))


def hoodie(k):
    k.top("Shirt", .014, .520, None, None).long_sleeves("Shirt", "Trim", .010, .021).trousers("Shorts", "Trim", .006).shoes()
    k.add(ring("Ribbing", (0, 0, .532), .204, .020, "Trim"))
    k.patch([(-.115, .575), (.115, .575), (.120, .640), (.070, .705), (-.070, .705), (-.120, .640)], "Trim", .022, name="Pocket")
    # The hood lies in folds behind the neck.
    k.add(tube("Hood", [((x, y, z), r, r * .8) for x, y, z, r in [(math.sin(a) * .128, .010 + -math.cos(a) * .105, .965 + (.022 if abs(a) > 1.6 else .0), .034 + .016 * (1 - math.cos(a)) / 2) for a in (math.radians(d) for d in range(-165, 166, 15))]], "Shirt", 12), rigid("Chest"))
    k.add(ball("HoodBack", (0, .150, .905), (.125, .062, .090), "Shirt", 24, 14), rigid("Chest"))
    for s in (1, -1):
        k.add(tube("String", [(chest(s * .038, z, .020), .008, .008) for z in (.940, .90, .86, .82)], "Trim", 8))
        k.add(ball("Knot", chest(s * .038, .812, .020), (.012, .012, .016), "Trim", 10, 8))


def dungarees(k):
    k.top("Shorts", collar="Shorts", hem=None).short_sleeves("Shorts", "Trim").trousers("Shirt", "Trim", .008).shoes()
    k.add(tube("Waist", [((0, 0, z), a, b) for z, a, b in ((.54, .200, .163), (.545, .218, .182), (.62, .220, .186), (.655, .220, .185), (.660, .205, .170))], "Shirt", 30, power=2.25))
    k.patch(rounded(-.118, .118, .64, .840, .022), "Shirt", .013, name="BibFront").patch(rounded(-.066, .066, .700, .800, .018), "Trim", .020, name="BibPocket")
    for s in (1, -1):
        over = [chest(s * .098, .815, .014), chest(s * .102, .87, .013), chest(s * .104, .905, .016), Vector((s * .108, -.055, .962)), Vector((s * .108, .0, .974)), Vector((s * .106, .055, .960)),
                chest(s * .098, .90, .014, True), chest(s * .078, .82, .012, True), chest(s * .050, .74, .012, True), chest(s * .030, .655, .012, True)]
        k.add(tube("Strap", [(p, .026, .010) for p in over], "Shirt", 10, power=3))
        k.add(ball("Button", chest(s * .098, .812, .026), (.020, .012, .020), "Yellow", 14, 8))


def dress(k):
    k.top("Shirt", .002, collar="Trim", hem=None).short_sleeves("Shirt", "Trim", .004).socks("Trim", .250).shoes("Shorts", "Sole", "Trim", False)
    k.pelvis("Trim")

    def swing(co):
        """The skirt follows the hips, and each thigh a little."""
        t = smooth((.56 - co.z) / .22) * .55
        left = smooth(co.x / .16 + .5)
        return {"Hips": 1 - t, "UpperLeg.L": t * left, "UpperLeg.R": t * (1 - left)}
    n, rows = 48, []
    for z, a, b, wave in ((.635, .216, .182, 0), (.60, .232, .200, .002), (.54, .262, .236, .006), (.47, .296, .272, .012), (.40, .322, .300, .018), (.372, .328, .306, .020), (.366, .318, .296, .020), (.41, .296, .274, .014), (.52, .235, .205, .004)):
        rows.append([Vector((math.cos(t) * (a + wave * math.cos(t * 12)), math.sin(t) * (b + wave * math.cos(t * 12)), z)) for t in (2 * math.pi * i / n for i in range(n))])
    k.add(sheet("Skirt", rows, "Shirt"), swing)
    k.add(tube("SkirtEdge", [((0, 0, z), a, b) for z, a, b in ((.358, .322, .300), (.360, .340, .318), (.380, .338, .316), (.383, .320, .298))], "Trim", 48), swing)
    k.belt("Shorts", None, .640, .006)
    for s in (1, -1):
        k.add(ball("Bow", chest(s * .042, .640, .020) + Vector((0, .0, .004)), (.044, .018, .032), "Shorts", 16, 10, (0, s * -14, 0)))
    k.add(ball("BowKnot", chest(0, .640, .026), (.018, .018, .020), "Shorts", 12, 8))


def suit(k):
    k.top("Shirt", .008, .515, None, None).long_sleeves("Shirt", "Trim", 0, .013).trousers("Shirt", None).shoes("Black", "Black", None, False)
    k.patch([(-.066, .955), (.066, .955), (.050, .86), (0, .735), (-.050, .86)], "White", .012, name="ShirtFront")
    for s in (1, -1):
        k.patch([(s * .064, .958), (s * .112, .935), (s * .120, .870), (s * .092, .860), (s * .098, .840), (s * .010, .715), (s * .004, .735), (s * .046, .86)][::s], "Black", .017, name="Lapel")
        k.add(box("CollarTip", chest(s * .036, .942, .024), (.056, .016, .040), "White", .008, 2, (0, s * 28, s * 14)))
        k.patch(rounded(*sorted((s * .070, s * .150)), .605, .622, .006, 2), "Black", .016, name="Flap")
    k.add(ball("Knot", chest(0, .925, .024), (.024, .018, .020), "Shorts", 14, 10))
    k.patch([(-.013, .915), (.013, .915), (.028, .79), (0, .755), (-.028, .79)], "Shorts", .024, name="Tie")
    k.patch(rounded(.085, .135, .845, .860, .005, 2), "White", .018, name="Hanky")
    k.buttons("Black", (.690, .640), lift=.014)
    k.add(ring("Neck", (0, 0, .974), .090, .016, "White"), rigid("Chest"))


def builder(k):
    k.top("Shirt", collar="Shirt", hem=None).short_sleeves("Shirt", "Shirt").trousers("Shorts", "Shorts").boots("Leather", "Black", .175, None, "Yellow").belt("Leather", "Yellow", .572, .008)
    a = [(z, x + .014, y + .014) for z, x, y in TORSO if .59 < z < .96]
    # An open waistcoat: most of the way round, with a gap down the front.
    rows = []
    angles = [math.radians(d) for d in range(-68, 249, 8)]
    for inner in (False, True):
        for z, rx, ry in [(.605, .226, .191)] + a + [(.955, .148, .118)]:
            loop = []
            for t in angles:
                c, s_ = math.cos(t), math.sin(t)
                g = -.012 if inner else 0
                loop.append(Vector((math.copysign(abs(c) ** (2 / 2.25), c) * (rx + g), math.copysign(abs(s_) ** (2 / 2.25), s_) * (ry + g), z)))
            rows.append(loop)
    n = len(rows) // 2
    k.add(shell("Vest", rows[:n], rows[n:], "HiVis"))
    for z in (.665, .775):
        outer = [(zz, *girth(zz, .018)) for zz in (z - .019, z + .019)]
        o = [[Vector((math.copysign(abs(math.cos(t)) ** (2 / 2.25), math.cos(t)) * (rx), math.copysign(abs(math.sin(t)) ** (2 / 2.25), math.sin(t)) * ry, zz)) for t in angles] for zz, rx, ry in outer]
        i = [[Vector((p.x * .95, p.y * .95, p.z)) for p in row] for row in o]
        k.add(shell("Stripe", o, i, "Silver"))
    k.add(box("Pouch", (.205, -.060, .520), (.050, .100, .095), "Leather", .015, 3), rigid("Hips"))
    k.add(tube("Handle", capsule_rings((.215, -.070, .53), (.215, -.070, .625), .012, .012, 2, 2), "Wood", 8), rigid("Hips"))
    k.add(box("HammerHead", (.215, -.070, .635), (.030, .085, .030), "Metal", .008, 2), rigid("Hips"))


def shell(name, outer, inner, mat):
    """A bent sheet with a thickness, from rows of points that don't go all the way round."""
    import bmesh
    from kit import finish
    bm = bmesh.new()
    o = [[bm.verts.new(p) for p in row] for row in outer]
    i = [[bm.verts.new(p) for p in row] for row in inner]
    for grid in (o, i):
        for a, b in zip(grid, grid[1:]):
            for j in range(len(a) - 1):
                bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
    for j in range(len(o[0]) - 1):
        for r in (0, -1):
            bm.faces.new((o[r][j], o[r][j + 1], i[r][j + 1], i[r][j]))
    for r in range(len(o) - 1):
        for e in (0, -1):
            bm.faces.new((o[r][e], o[r + 1][e], i[r + 1][e], i[r][e]))
    return finish(bm, name, mat)


def karate(k):
    k.top("Shirt", .012, .470, None, None).trousers("Shirt", "Shirt", .014, .170).bare_feet()
    for s, n in SIDES:   # wide sleeves that stop short
        sh, el, wr = side(s)[:3]
        d = (wr - sh).normalized()
        k.add(tube("Sleeve", [(sh + d * x, r, r) for x, r in [(-.075, .05), (-.05, .080), (-.02, .096), (.05, .100), (.12, .103), (.17, .107), (.21, .111), (.27, .116), (.273, .10), (.24, .085)]], "Shirt", 22), arm_weight(s, n))
        k.add(ring("SleeveEdge", sh + d * .262, .112, .010, "Trim", rot=(0, s * 135, 0), segments=24), arm_weight(s, n))
    k.patch([(-.055, .962), (.055, .962), (.038, .86), (0, .785), (-.038, .86)], "Skin", .013, name="Neckline")
    for s, z1 in ((1, .640), (-1, .700)):
        line = [(s * .066, .960), (s * .056, .90), (s * .030, .83), (-s * .006, .76), (-s * .040, .70)] + ([(-s * .066, .64)] if s > 0 else [])
        k.add(tube("Lapel", [(chest(x, z, .016 + (.005 if s > 0 else 0)), .008, .024) for x, z in line], "Trim", 10, power=3))
    k.belt("Shorts", None, .610, .018)
    k.add(ball("BeltKnot", chest(0, .610, .034), (.032, .022, .028), "Shorts", 14, 10))
    for s in (1, -1):
        k.add(tube("BeltEnd", [(chest(s * x, z, l), .007, .022) for x, z, l in ((.010, .605, .034), (.035, .565, .036), (.050, .52, .034), (.058, .47, .036))], "Shorts", 10, power=3), hang("Sash", .1))


def pirate(k):
    k.top("Trim", collar=None, hem=None).long_sleeves("Trim", "Trim", .016, .024).trousers("Shorts", None, .010).boots("Leather", "Black", .245, "Leather")
    for z in (.665, .735, .805, .875):   # stripes
        a, b = girth(z, .003)
        k.add(tube("Stripe", [((0, 0, z + dz), a + g, b + g) for dz, g in ((-.018, -.010), (-.017, .0), (.017, .0), (.018, -.010))], "Black", 28, power=2.25))
    angles = [math.radians(d) for d in range(-50, 231, 8)]
    o = [[Vector((math.copysign(abs(math.cos(t)) ** (2 / 2.25), math.cos(t)) * rx, math.copysign(abs(math.sin(t)) ** (2 / 2.25), math.sin(t)) * ry, z)) for t in angles]
         for z, rx, ry in [(.44, .240, .205), (.50, .228, .194), (.56, .222, .188), (.63, .228, .194), (.70, .223, .188), (.77, .221, .179), (.84, .221, .168), (.90, .208, .154), (.945, .162, .128)]]
    i = [[Vector((p.x * .93, p.y * .93, p.z)) for p in row] for row in o]
    k.add(shell("Waistcoat", o, i, "Shirt"))
    for end in (0, -1):
        k.add(tube("Edge", [(row[end], .010, .010) for row in o], "Yellow", 8))
    k.belt("Shorts", None, .600, .020).belt("Leather", "Yellow", .572, .024)
    k.add(ring("NeckScarf", (0, 0, .966), .100, .024, "Shirt"), rigid("Chest"))
    k.add(ball("ScarfKnot", (0, -.120, .945), (.030, .022, .026), "Shirt", 14, 10), rigid("Chest"))


def astronaut(k):
    k.top("Shirt", .022, .520, None, None).long_sleeves("Shirt", None, .010).trousers("Shirt", None, .012).boots("Trim", "Metal", .215, "Metal").gloves("Trim", "Metal")
    k.add(ring("NeckRing", (0, 0, .972), .112, .030, "Metal"), rigid("Chest"))
    k.belt("Metal", None, .580, .022)
    k.add(box("Panel", chest(0, .770, .030), (.190, .060, .130), "Trim", .020, 3))
    for x, z, mat in ((-.055, .800, "Red"), (0, .800, "Yellow"), (.055, .800, "Leaf")):
        k.add(ball("Light", chest(0, z, .062) + Vector((x, 0, 0)), (.018, .012, .018), mat, 12, 8))
    k.add(box("Screen", chest(0, .748, .060) , (.130, .012, .040), "Black", .006, 2))
    k.add(box("Pack", (0, .235, .770), (.270, .130, .300), "Trim", .040, 4))
    for s, n in SIDES:
        k.add(cylinder("Tank", (s * .075, .310, .770), .050, .050, .250, "Metal", 18, .030))
        sh, el, wr = side(s)[:3]
        k.add(ring("ArmStripe", sh + (el - sh).normalized() * .08, .094, .014, "Shorts", rot=(0, s * 135, 0), segments=24), arm_weight(s, n))
        k.add(tube("Hose", [(Vector((s * x, y, z)), .016, .016) for x, y, z in ((.070, -.200, .735), (.130, -.215, .690), (.205, -.130, .680), (.235, .0, .700), (.200, .130, .730), (.120, .215, .740))], "Metal", 10))


def hero(k):
    k.top("Shirt", .004, collar=None, hem=None).long_sleeves("Shirt", None).trousers("Shirt").boots("Shorts", "Shorts", .235, "Shorts").gloves("Shorts", "Shorts")
    k.add(tube("Briefs", [((0, 0, z), a, b) for z, a, b in ((.418, .10, .10), (.424, .145, .135), (.45, .188, .160), (.49, .208, .175), (.545, .212, .178), (.57, .210, .176))], "Shorts", 28, power=2.3), lambda co: {"Hips": 1})
    k.belt("Yellow", "Yellow", .575, .010)
    k.patch(star(.090, 0, .785), "Yellow", .012, name="Emblem")

    n, o = 19, []
    for z, half, back, fold in ((.965, .115, .085, .0), (.93, .165, .125, .003), (.86, .200, .180, .006), (.74, .225, .215, .010), (.60, .250, .245, .015), (.46, .275, .275, .020), (.34, .295, .300, .024), (.30, .298, .306, .025)):
        o.append([Vector(((j / (n - 1) * 2 - 1) * half, back - .085 * abs(j / (n - 1) * 2 - 1) ** 2.4 * (back / .2) + fold * math.cos((j / (n - 1)) * math.pi * 6), z)) for j in range(n)])
    k.add(shell("Cape", o, [[p + Vector((0, -.014, 0)) for p in row] for row in o], "Shorts"), hang("Cape", .2))
    k.add(ring("CapeCollar", (0, .0, .962), .108, .022, "Shorts"), rigid("Chest"))
    for s in (1, -1):
        k.add(ball("Clasp", (s * .075, -.105, .945), (.020, .014, .020), "Yellow", 12, 8), rigid("Chest"))


def knight(k):
    k.top("Metal", .020, .560, None, None).long_sleeves("MetalDark", None).trousers("MetalDark").boots("Metal", "MetalDark", .220, "Metal").gloves("Metal", "Metal")
    k.add(ring("Gorget", (0, 0, .968), .108, .028, "Metal"), rigid("Chest"))
    front = [(-.120, .90), (.120, .90), (.128, .80), (.120, .62), (-.120, .62), (-.128, .80)]
    k.patch(front, "Shirt", .030, name="Tabard").patch(front, "Shirt", .030, True, "TabardBack")
    k.patch(star(.070, 0, .790, 4, .42), "Yellow", .038, name="Crest")
    k.belt("Leather", "Yellow", .605, .034)

    def skirt(co):
        t = smooth((.56 - co.z) / .2) * .5
        left = smooth(co.x / .16 + .5)
        return {"Hips": 1 - t, "UpperLeg.L": t * left, "UpperLeg.R": t * (1 - left)}
    for sign in (-1, 1):
        o = [[Vector((x * w, sign * (d - .9 * (x * w) ** 2), z)) for x in (-1, -.6, -.2, .2, .6, 1)] for z, w, d in ((.60, .120, .210), (.52, .128, .222), (.44, .136, .236), (.37, .142, .246))]
        k.add(shell("TabardSkirt", o, [[p - Vector((0, sign * .014, 0)) for p in row] for row in o], "Shirt"), skirt)
        k.add(tube("TabardEdge", [(p, .010, .010) for p in o[-1]], "Yellow", 8), skirt)
    for s, n in SIDES:
        sh, el, wr, th, kn, an = side(s)
        d = (el - sh).normalized()
        k.add(ball("Pauldron", sh + Vector((s * .010, 0, .020)), (.118, .118, .098), "Metal", 24, 14, (0, s * 30, 0)), lambda co, n=n: {"Chest": .35, f"UpperArm.{n}": .65})
        k.add(ring("PauldronEdge", sh + d * .055, .108, .013, "Yellow", rot=(0, s * 135, 0), segments=26), arm_weight(s, n))
        k.add(ball("Elbow", el + Vector((0, .012, 0)), (.092, .092, .092), "Metal", 18, 12), limb(sh, el, f"UpperArm.{n}", f"LowerArm.{n}", .11))
        k.add(ball("KneeCap", kn + Vector((0, -.055, .0)), (.078, .070, .078), "Metal", 18, 12), leg_weight(s, n))


def dino(k):
    k.top("Shirt", .024, .500, None, None).long_sleeves("Shirt", None, .012).trousers("Shirt", None, .022, .100).gloves("Shirt")
    k.patch([(math.sin(t) * .135, .735 + math.cos(t) * .180) for t in (math.radians(d) for d in range(0, 360, 15))], "Trim", .028, name="Belly")
    for z in (.62, .69, .76, .83):
        half = .110 * math.sqrt(max(0, 1 - ((z - .735) / .19) ** 2))
        k.add(tube("BellyLine", [(chest(x * half, z - .010 * (1 - x * x), .030), .006, .006) for x in (-1, -.6, -.2, .2, .6, 1)], "ShoeAccent", 6))
    for s, n in SIDES:
        x, foot = s * .135, heel_to_toe(n)
        f = ball("DinoFoot", (x, -.045, .075), (.108, .175, .085), "Shirt", 24, 14)
        for v in f.data.vertices:
            v.co.z = max(v.co.z, .006)
        k.add(f, foot)
        for dx in (-.055, 0, .055):
            k.add(tube("Claw", [((x + dx, y, z), r, r) for y, z, r in ((-.165, .045, .026), (-.200, .040, .022), (-.232, .026, .010), (-.242, .020, .002))], "Trim", 10), foot)
    tail = [((0, .10, .56), .150, .130), ((0, .20, .50), .135, .120), ((0, .31, .43), .110, .100), ((0, .42, .375), .082, .076), ((0, .53, .350), .055, .052), ((0, .62, .355), .030, .030), ((0, .68, .37), .006, .006)]
    k.add(tube("Tail", tail, "Shirt", 20), hang("DinoTail", .3))

    def spike(at, way, size, fn):
        k.add(tube("Spike", [(at + way * size * t, size * .20 * (1 - t) + .003, size * .62 * (1 - t) + .003) for t in (-.25, 0, .3, .6, .85, 1)], "Shorts", 12), fn)
    for z, size in ((.92, .075), (.83, .095), (.73, .105), (.63, .100)):
        spike(chest(0, z, .020, True), Vector((0, 1, .25)).normalized(), size, torso)
    for (c, a, b), size in zip(tail[1:5], (.090, .078, .062, .046)):
        spike(Vector(c) + Vector((0, .02, b * .9)), Vector((0, .35, 1)).normalized(), size, hang("DinoTail", .3))
    k.add(ring("NeckRoll", (0, 0, .966), .105, .034, "Shirt"), rigid("Chest"))


OUTFITS = {"Racer": racer, "Hoodie": hoodie, "Dungarees": dungarees, "Dress": dress, "Suit": suit, "Builder": builder, "Karate": karate, "Pirate": pirate, "Astronaut": astronaut, "Hero": hero, "Knight": knight, "Dino": dino}


# ---------- Faces ----------

def on_face(x, z, lift=0.0):
    """A place on the front of the head, from its middle."""
    nz = z / .270
    cheek = 1 + .07 * math.exp(-((nz + .35) / .4) ** 2)
    ny = max(0.0, 1 - abs(x / .275 / cheek) ** 2.35 - abs(nz) ** 2.35) ** (1 / 2.35)
    return HEAD + Vector((x, -ny * .250 * cheek - lift, z))


class Face(Kit):
    def put(self, obj):
        return self.add(obj, rigid("Head"))

    def eye(self, s, tall=.084, pupil=(.037, .052), look=(0, 0), lid=0.0, lid_turn=0):
        self.put(ball("EyeWhite", on_face(s * .095, .020, -.012), (.066, .030, tall), "White", 20, 12, (0, 0, s * 12)))
        px, pz = s * .084 + look[0], .014 + look[1]
        self.put(ball("Pupil", on_face(px, pz, .012), (pupil[0], .016, pupil[1]), "Eye", 18, 10, (0, 0, s * 10)))
        self.put(ball("Glint", on_face(px + .014, pz + pupil[1] * .42, .026), (.012, .007, .015), "White", 10, 8))
        if lid > 0:   # how much of the eye it covers
            o = ball("Lid", (0, 0, 0), (1, 1, 1), "Skin", 22, 16)
            cut = 1 - 2 * lid
            for v in o.data.vertices:
                v.co.z = max(v.co.z, cut)
            o.data.transform(Matrix.Translation(on_face(s * .095, .020, -.010)) @ Matrix.Rotation(math.radians(s * 12), 4, "Z") @ Matrix.Rotation(math.radians(s * lid_turn), 4, "Y") @ Matrix.Diagonal((.073, .046, tall + .006, 1)))
            self.put(o)
        return self

    def closed(self, s, up=True):
        """A happy or sleepy curve instead of an eye."""
        k = 1 if up else -1
        self.put(tube("Closed", [(on_face(s * .095 + x, .012 + k * (.030 - 11 * x * x), .004), r, r) for x, r in ((-.058, .006), (-.040, .012), (-.018, .014), (.0, .014), (.018, .014), (.040, .012), (.058, .006))], "Eye", 10))
        return self

    def brow(self, s, inner=.118, outer=.128, thick=.017):
        self.put(tube("Brow", capsule_rings(on_face(s * .050, inner, .004), on_face(s * .140, outer, .002), thick, thick * .76, 4, 3), "Hair", 10))
        return self

    def cheeks(self, mat="Pink"):
        for s in (1, -1):
            self.put(ball("Cheek", on_face(s * .170, -.075, -.010), (.040, .016, .026), mat, 14, 8, (0, 0, s * 35)))
        return self

    def grin(self, wide=.074, deep=.060, teeth=True, z=-.105, tongue=False):
        pts = [(math.cos(t) * wide, z - max(0, math.sin(t)) * deep) for t in (i * math.pi / 14 for i in range(15))]
        self.put(surface_patch("Mouth", [on_face(x, y, .004) for x, y in pts], "Mouth"))
        if teeth:
            k = wide / .074
            self.put(surface_patch("Teeth", [on_face(x * k, y + z + .105, .009) for x, y in [(.058, -.108), (.050, -.126), (.02, -.131), (-.02, -.131), (-.050, -.126), (-.058, -.108)]], "White"))
        if tongue:
            self.put(ball("Tongue", on_face(.012, z - deep * .95, .006), (.030, .022, .036), "Tongue", 16, 10))
        return self

    def line(self, points, mat="Mouth", r=.010):
        self.put(tube("MouthLine", [(on_face(x, z, .004), r if 0 < i < len(points) - 1 else r * .5, r if 0 < i < len(points) - 1 else r * .5) for i, (x, z) in enumerate(points)], mat, 10))
        return self


def happy(f):
    f.eye(1).eye(-1).brow(1).brow(-1).cheeks().grin()


def smile(f):
    f.eye(1).eye(-1).brow(1, .132, .128, .014).brow(-1, .132, .128, .014).cheeks().line([(x, -.128 + 5.2 * x * x) for x in (-.070, -.05, -.025, 0, .025, .05, .070)])


def wink(f):
    f.eye(1, look=(.004, 0)).closed(-1).brow(1, .134, .146).brow(-1, .104, .100).cheeks().grin(.066, .058, True, tongue=True)


def cool(f):
    f.eye(1, lid=.42).eye(-1, lid=.42).brow(1, .100, .108).brow(-1, .128, .142).line([(-.052, -.128), (-.02, -.130), (.02, -.124), (.050, -.108), (.070, -.090)])


def grumpy(f):
    f.eye(1, .074, lid=.30, lid_turn=-16).eye(-1, .074, lid=.30, lid_turn=-16).brow(1, .074, .130, .021).brow(-1, .074, .130, .021)
    f.line([(x, -.112 - 5.0 * x * x) for x in (-.062, -.045, -.022, 0, .022, .045, .062)], r=.011)


def shocked(f):
    f.eye(1, .098, (.022, .028)).eye(-1, .098, (.022, .028)).brow(1, .158, .150, .014).brow(-1, .158, .150, .014).cheeks()
    pts = [(math.cos(t) * .036, -.138 + math.sin(t) * .044) for t in (2 * math.pi * i / 18 for i in range(18))]
    f.put(surface_patch("Mouth", [on_face(x, z, .006) for x, z in pts], "Mouth"))


def sleepy(f):
    f.closed(1, False).closed(-1, False).brow(1, .100, .092, .014).brow(-1, .100, .092, .014).cheeks()
    pts = [(math.cos(t) * .022, -.128 + math.sin(t) * .018) for t in (2 * math.pi * i / 14 for i in range(14))]
    f.put(surface_patch("Mouth", [on_face(x, z, .006) for x, z in pts], "Mouth"))


def lashes(f):
    f.eye(1, .088, (.040, .056)).eye(-1, .088, (.040, .056)).brow(1, .136, .134, .010).brow(-1, .136, .134, .010).cheeks()
    for s in (1, -1):
        f.put(tube("Liner", [(on_face(s * x, z, .018), r, r) for x, z, r in ((.038, .072, .004), (.065, .098, .009), (.098, .106, .011), (.130, .092, .010), (.152, .066, .007))], "Eye", 8))
        for x, z, dx, dz in ((.118, .098, .018, .026), (.140, .080, .026, .020), (.153, .060, .030, .010)):
            a = on_face(s * x, z, .016)
            f.put(tube("Lash", [(a, .008, .008), (a + Vector((s * dx * .6, -.006, dz * .7)), .006, .006), (a + Vector((s * dx, -.004, dz)), .001, .001)], "Eye", 6))
    f.grin(.056, .040, True, -.110)


FACES = {"Happy": happy, "Smile": smile, "Wink": wink, "Cool": cool, "Grumpy": grumpy, "Shocked": shocked, "Sleepy": sleepy, "Lashes": lashes}


# ---------- Hair. The first six are in runner.py. ----------

def fringe(points):
    return [ball("Fringe", HEAD + Vector((x, y, z)), (a, b, c), "Hair", 20, 10, (0, t, u)) for x, y, z, a, b, c, t, u in points]


def short():
    return [hair_cap(.56, -.42, 1.085)] + fringe([(.10, -.200, .185, .125, .060, .055, 20, 12), (-.02, -.215, .200, .120, .060, .055, 14, 0), (-.135, -.185, .200, .095, .060, .052, -18, -16)])


def quiff():
    parts = [hair_cap(.62, -.38, 1.07)]
    for x, r in ((-.105, .070), (-.045, .088), (.030, .094), (.100, .074)):
        parts.append(tube("Quiff", [(HEAD + Vector((x + dx, y, z)), r * k, r * k * .85) for dx, y, z, k in
                                    ((0, .06, .235, .5), (0, -.05, .265, .85), (.004, -.150, .275, 1), (.010, -.215, .315, .95), (.018, -.225, .375, .70), (.024, -.190, .405, .30), (.024, -.175, .410, .03))], "Hair", 14))
    return parts


def long():
    parts = [hair_cap(.56, -.70, 1.10)]
    n, o = 21, []
    for z, half, y, bend in ((.12, .285, .13, .20), (.0, .305, .16, .24), (-.12, .310, .185, .24), (-.26, .300, .205, .20), (-.40, .280, .215, .16), (-.52, .245, .212, .12), (-.57, .20, .205, .10)):
        o.append([HEAD + Vector(((j / (n - 1) * 2 - 1) * half, y - bend * abs(j / (n - 1) * 2 - 1) ** 2.2 + .012 * math.cos(j / (n - 1) * math.pi * 8), z)) for j in range(n)])
    parts.append(shell("Back", o, [[p + Vector((0, -.055, 0)) for p in row] for row in o], "Hair"))
    return parts + fringe([(.115, -.190, .180, .150, .062, .060, 28, 16), (-.115, -.190, .180, .150, .062, .060, -28, -16)])


def curly():
    parts = [hair_cap(.54, -.45, 1.08)]
    rng = [(i * 2.39996, 1 - (i + .5) / 46 * 1.15) for i in range(46)]
    for a, h in rng:
        r = math.sqrt(max(0, 1 - h * h))
        d = Vector((math.cos(a) * r, math.sin(a) * r, h))
        if d.y < -.35 and h < .58 or h < -.05 and d.y < .25:
            continue
        parts.append(ball("Curl", HEAD + Vector((d.x * .285, d.y * .262 + .008, d.z * .285)), (.072, .072, .068), "Hair", 12, 8))
    return parts


def braids():
    parts = [hair_cap(.56, -.50, 1.08)] + fringe([(.105, -.195, .185, .135, .058, .055, 26, 14), (-.105, -.195, .185, .135, .058, .055, -26, -14)])
    for s in (1, -1):
        for i in range(6):
            k = 1 - i * .09
            parts.append(ball("Plait", HEAD + Vector((s * (.285 + .030 * math.sin(i * .6)), -.02 - .010 * i + (.014 if i % 2 else -.014), -.075 - i * .072)), (.060 * k, .056 * k, .050), "Hair", 14, 9, (0, 25 if i % 2 else -25, 0)))
        parts.append(ring("Tie", HEAD + Vector((s * .292, -.072, -.492)), .028, .016, "Shirt", (0, 0, 0), 16, 8))
        parts.append(tube("End", [(HEAD + Vector((s * .292, -.072 - d * .1, -.49 - d)), r, r) for d, r in ((0, .024), (.035, .038), (.07, .026), (.09, .004))], "Hair", 12))
    return parts


def skull(n, lift=0.0):
    """The place on the head in a direction from its middle, or that far off it. It's the shape of HeadMesh in runner.py."""
    n = n * (abs(n.x) ** 2.35 + abs(n.y) ** 2.35 + abs(n.z) ** 2.35) ** (-1 / 2.35)
    cheek = 1 + .07 * math.exp(-((n.z + .35) / .4) ** 2)
    p = Vector((n.x * .275 * cheek, n.y * .250 * cheek, n.z * .270))
    return HEAD + p + p.normalized() * lift


def steps(at, points):
    """Goes smoothly from one (place, value) to the next."""
    for (a, v), (b, w) in zip(points, points[1:]):
        if at < b:
            return v + (w - v) * smooth((at - a) / (b - a))
    return points[-1][1]


def fitted(name, mat, edge, lift, crown=(0, .30, .95), rays=96, rings=40):
    """Something that fits the head closely, in rings out from the crown. edge(degrees round from the front) is how low it comes, from 1 at the top of
    the head to -1. lift(how far out from the crown in degrees, degrees round the crown, degrees left to the edge) is how thick it is."""
    import bmesh
    from kit import finish
    top = Vector(crown).normalized()
    ahead = (Vector((0, -1, 0)) - top * -top.y).normalized()
    left = ahead.cross(top)

    def way(out, turn):
        return top * math.cos(out) + (ahead * math.cos(turn) + left * math.sin(turn)) * math.sin(out)

    def inside(n):
        return n.z > edge(math.degrees(math.atan2(abs(n.x), -n.y)))
    bm = bmesh.new()
    middle = bm.verts.new(skull(top, lift(0, 0, 90)))
    loops = [[] for _ in range(rings + 1)]
    for i in range(rays):
        turn = 2 * math.pi * i / rays
        far = math.radians(10)
        while far < 2.6 and inside(way(far + .002, turn)):
            far += .002
        for j in range(1, rings + 1):
            out = far * j / rings
            loops[j - 1].append(bm.verts.new(skull(way(out, turn), lift(math.degrees(out), math.degrees(turn), math.degrees(far - out)))))
        loops[rings].append(bm.verts.new(skull(way(far + .01, turn), -.012)))   # tucked in
    for i in range(rays):
        k = (i + 1) % rays
        bm.faces.new((middle, loops[0][i], loops[0][k]))
        for a, b in zip(loops, loops[1:]):
            bm.faces.new((a[i], b[i], b[k], a[k]))
    return finish(bm, name, mat)


def hairline(round_):
    """A fresh line-up: straight across the front, square at the temples, and round the ears."""
    return steps(round_, [(0, .50), (43, .50), (57, .03), (71, .02), (81, .19), (100, .19), (118, -.36), (180, -.42)])


def waves():
    """360 waves: cut close, and brushed out from the crown in ripples."""
    def lift(out, turn, to_edge):
        wobble = 2.4 * math.sin(math.radians(turn * 7)) + 1.2 * math.sin(math.radians(turn * 13 + 40))
        ripple = math.sin(math.radians((out + wobble * smooth(out / 40)) * 360 / 11.5))
        return .016 + .0065 * ripple * smooth(out / 8) * smooth(to_edge / 3) - .006 * smooth(1 - to_edge / 2)
    return [fitted("Waves", "Hair", hairline, lift, rays=104, rings=72)]


def cornrows():
    """Plaits tight to the head from front to back, with the scalp between them, and short ends at the neck."""
    import bmesh
    from kit import euler, finish
    parts = []
    for row in range(-4, 5):
        across = math.radians(row * 16.5)
        start = steps(abs(row), [(0, 36), (2, 38), (3, 44), (4, 56)])
        end = 207 - abs(row) * 3

        def at(turn, lift=0.0):
            a = across * (1 - .22 * smooth((turn - 110) / 90))   # they draw in towards the neck
            e = math.radians(turn)
            return skull(Vector((math.sin(a), -math.cos(e) * math.cos(a), math.sin(e) * math.cos(a))), lift)
        turn, bm = start, bmesh.new()
        while turn < end:
            p = at(turn, .006)
            along = (at(turn + 2) - at(turn - 2)).normalized()
            up = (p - HEAD).normalized()
            over = along.cross(up).normalized()
            up = over.cross(along)
            thin = .72 + .28 * smooth((turn - start) / 14)
            for s in (1, -1):   # each link of a plait is a V
                place = Matrix.Translation(p + over * s * .0135 * thin) @ Matrix((over, along, up)).transposed().to_4x4() @ euler((0, 0, -s * 32))
                bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=1, matrix=place @ Matrix.Diagonal((.019 * thin, .031, .025 * thin, 1)))
            turn += .037 / (at(turn + 1) - at(turn)).length
        # What's inside the head is never seen.
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if all((v.co - HEAD).length < (skull((v.co - HEAD).normalized()) - HEAD).length for v in f.verts)], context="FACES")
        parts.append(finish(bm, "Row", "Hair"))
        if abs(row) > 3:
            continue
        p = at(end)
        out = Vector((p.x * .25, .05, 0))
        for i in range(4):
            q = p + Vector((0, .014, -.010)) + out * (i / 3) ** .7 * .8 + Vector((0, 0, -.034 * i))
            parts.append(ball("Hang", q, (.023 - .002 * i, .022 - .002 * i, .025), "Hair", 8, 6, (0, 24 if i % 2 else -24, 0)))
        parts.append(tube("Hang", [(q + Vector((0, 0, -d)), r, r) for d, r in ((.014, .012), (.017, .021), (.034, .021), (.037, .012))], "Shirt", 10))
        parts.append(ball("Hang", q + Vector((0, 0, -.045)), (.014, .014, .016), "Hair", 8, 6))
    return parts


def under():
    """What shows below a hat with short hair."""
    o = hair_cap(.42, -.42, 1.045)
    for v in o.data.vertices:
        v.co.z = min(v.co.z, HEAD.z + .150)
    return [o]


def under_long():
    """What shows below a hat with hair that hangs down."""
    n, o = 25, []
    for z, k in ((.13, 1.05), (.05, 1.07), (-.05, 1.09), (-.16, 1.10), (-.25, 1.10), (-.30, 1.04)):
        o.append([HEAD + Vector((math.cos(t) * .285 * k, math.sin(t) * .262 * k + .010, z)) for t in (math.radians(-22 + 224 * j / (n - 1)) for j in range(n))])
    return under() + [shell("Hang", o, [[HEAD + (p - HEAD) @ Matrix.Diagonal((.84, .84, 1)) for p in row] for row in o], "Hair")]


def under_tied():
    """What shows below a durag with hair that hangs down: it comes out from under the back."""
    n, o = 25, []
    for z, k, deep in ((.02, .98, .245), (-.06, 1.0, .245), (-.12, 1.05, .232), (-.19, 1.08, .212), (-.26, 1.08, .202), (-.31, 1.03, .195)):
        o.append([HEAD + Vector((math.cos(t) * .285 * k, math.sin(t) * deep + .010, z)) for t in (math.radians(4 + 172 * j / (n - 1)) for j in range(n))])
    return under() + [shell("Hang", o, [[HEAD + (p - HEAD) @ Matrix.Diagonal((.84, .84, 1)) for p in row] for row in o], "Hair")]


HAIR = {**runner.HAIR, "Short": short, "Quiff": quiff, "Long": long, "Curly": curly, "Braids": braids, "Cornrows": cornrows, "Waves": waves, "Under": under, "UnderLong": under_long, "UnderTied": under_tied}


# ---------- Hats and bits for the face. Their origin is the neck, 0.98 m up. ----------

TOP = props.TOP


def cap():
    z = TOP + .10
    parts = [tube("Dome", [((0, .005, z + math.sin(e) * .285), math.cos(e) * .312 + .004, math.cos(e) * .290 + .004) for e in (math.radians(d) for d in range(0, 90, 10))], "Shirt", 36),
             tube("Band", [((0, .005, z + h), .314 + o, .292 + o) for h, o in ((-.025, -.012), (-.022, .002), (.022, .004), (.026, -.01))], "Shorts", 36), ball("Button", (0, .005, z + .290), (.026, .026, .016), "Shorts", 12, 8)]
    peak = ball("Peak", (0, -.300, z + .040), (.215, .215, .026), "Shorts", 28, 10, (-9, 0, 0))
    for v in peak.data.vertices:
        v.co.z -= .8 * v.co.x ** 2
    front = extrude("Badge", star(.060), .020, "Trim", (0, -.268, z + .135), (-28, 0, 0), .005)
    return join(parts + [peak, front], "cap")


def beanie():
    z = TOP + .10
    parts = [tube("Knit", [((0, .008, z + h), r * 1.04, r) for h, r in ((.02, .298), (.10, .300), (.18, .280), (.25, .232), (.30, .160), (.325, .075), (.33, .01))], "Shirt", 36),
             tube("Fold", [((0, .008, z + h), r * 1.04, r) for h, r in ((-.045, .290), (-.040, .312), (.0, .320), (.050, .318), (.058, .295))], "Shorts", 36)]
    for i in range(26):
        a = 2 * math.pi * i / 26
        parts.append(tube("Rib", [((math.cos(a) * .331, .008 + math.sin(a) * .318, z + h), .011, .011) for h in (-.036, .0, .046)], "Shorts", 6))
    for i in range(16):
        h = 1 - (i + .5) / 8
        r = math.sqrt(1 - h * h)
        parts.append(ball("Pom", (math.cos(i * 2.4) * r * .045, .008 + math.sin(i * 2.4) * r * .045, z + .375 + h * .042), (.040, .040, .040), "Trim", 10, 7))
    return join(parts, "beanie")


def cowboy_hat():
    z = TOP + .135
    n = 48
    brim = []
    for r, h in ((.27, .02), (.36, .0), (.46, -.004), (.475, .008), (.46, .020), (.36, .024), (.27, .035)):
        brim.append([Vector((math.cos(t) * r, math.sin(t) * r * .92, z + h + .19 * max(0, abs(math.cos(t)) * r / .47 - .45) ** 1.6 * 1.6)) for t in (2 * math.pi * i / n for i in range(n))])
    parts = [sheet("Brim", brim, "Leather")]
    crown = tube("Crown", [((0, 0, z + h), a, b) for h, a, b in ((.01, .285, .265), (.09, .272, .252), (.18, .250, .238), (.26, .215, .215), (.30, .170, .180), (.31, .10, .11))], "Leather", 40)
    for v in crown.data.vertices:   # the dent along the top
        if v.co.z > z + .15:
            v.co.z -= .070 * math.exp(-(v.co.x / .055) ** 2) * smooth((v.co.z - z - .15) / .12)
    parts += [crown, tube("Band", [((0, 0, z + h), a, a * .93) for h, a in ((.022, .280), (.026, .294), (.072, .288), (.076, .272))], "Shirt", 40),
              extrude("Star", star(.050), .022, "Yellow", (0, -.272, z + .055), (-6, 0, 0), .005)]
    return join(parts, "cowboy_hat")


def durag():
    """Tied at the back, with the flap down the neck and two long ends."""
    def edge(round_):
        return steps(round_, [(0, .47), (45, .45), (72, .32), (100, .22), (122, -.34), (180, -.44)])

    def lift(out, turn, to_edge):
        seam = .010 * math.exp(-(math.sin(math.radians(turn)) * math.sin(math.radians(out)) / .030) ** 2) * smooth(to_edge / 12)   # down the middle, front to back
        return .030 + seam
    parts = [fitted("Cap", "Shirt", edge, lift, rays=96, rings=36)]
    # The band goes over the forehead and down behind the ears to the knot.
    knot = Vector((0, .300, -.075))
    for s in (1, -1):
        path = []
        for i in range(25):
            t = i / 24
            round_ = t * 178 - 2   # the two halves cross at the front
            z = steps(round_, [(0, .48), (45, .46), (100, .26), (176, -.26)])
            flat = math.sqrt(1 - z * z)
            a = math.radians(round_)
            path.append(Vector((s * math.sin(a) * flat, -math.cos(a) * flat, z)))
        o, i_ = [], []
        for w, k in ((-.115, .024), (-.100, .036), (0, .040), (.100, .036), (.115, .024)):
            o.append([skull((n + UP * w).normalized(), k) for n in path])
            i_.append([skull((n + UP * w).normalized(), .016) for n in path])
        parts.append(shell("Band", o, i_, "Shorts"))
    parts.append(ball("Knot", HEAD + knot, (.050, .034, .042), "Shorts", 16, 10))
    # The flap, in soft folds.
    n, o = 21, []
    for z, half, y in ((-.050, .205, .272), (-.11, .205, .290), (-.17, .200, .300), (-.24, .192, .306), (-.31, .180, .308), (-.37, .160, .306)):
        fold = .013 * smooth((-.08 - z) / .2)
        o.append([HEAD + Vector(((j / (n - 1) * 2 - 1) * half, y - .115 * abs(j / (n - 1) * 2 - 1) ** 2.2 + fold * math.cos(j / (n - 1) * math.pi * 6), z)) for j in range(n)])
    parts.append(shell("Flap", o, [[p + Vector((0, -.016, 0)) for p in row] for row in o], "Shirt"))
    for s in (1, -1):
        o = []
        for d, x, y, w in ((0, .012, .022, .020), (.05, .036, .032, .030), (.14, .056, .036, .036), (.26, .072, .038, .040), (.38, .086, .036, .045), (.46, .092, .034, .048)):
            o.append([HEAD + knot + Vector((s * x + e * w, y + .006 * math.cos(e * 2), -d - .020 * e * s * (d > .4))) for e in (-1, -.5, 0, .5, 1)])
        parts.append(shell("End", o, [[p + Vector((0, -.012, 0)) for p in row] for row in o], "Shorts"))
    o = join(parts, "durag")
    o.data.transform(Matrix.Translation((0, 0, -.98)))
    return o


def beard():
    parts = []
    for a, z, r in [(d, z, r) for d, z, r in ((-72, -.075, .050), (-60, -.120, .062), (-46, -.165, .068), (-30, -.205, .072), (-14, -.228, .076), (0, -.236, .080), (14, -.228, .076), (30, -.205, .072), (46, -.165, .068), (60, -.120, .062), (72, -.075, .050))]:
        t = math.radians(a)
        parts.append(ball("Tuft", (math.sin(t) * .262, -.012 - math.cos(t) * .222, TOP + z), (r, r * .75, r * .95), "Hair", 14, 10, (0, 0, a)))
    for s in (1, -1):
        parts.append(tube("Half", [((s * x, y, TOP + z), r, r * .8) for x, y, z, r in [(.004, -.272, -.086, .026), (.045, -.276, -.088, .032), (.090, -.262, -.100, .030), (.120, -.246, -.125, .024)]], "Hair", 12))
    return join(parts, "beard")


def eyepatch():
    at = on_face(-.095, .020, .030) - Vector((0, 0, .98))
    parts = [ball("Patch", at, (.082, .020, .088), "Vinyl", 22, 12, (0, 0, -14))]
    band = [Vector((math.cos(t) * .290, math.sin(t) * .264 - .010, TOP + .045 + .070 * math.cos(t))) for t in (2 * math.pi * i / 40 for i in range(41))]
    parts.append(tube("Band", [(p, .010, .010) for p in band], "Vinyl", 8, cap=False))
    return join(parts, "eyepatch")


def red_nose():
    return join([ball("Nose", (0, -.292, TOP - .040), (.056, .054, .054), "Red", 20, 14), ball("Shine", (.018, -.338, TOP - .018), (.012, .007, .012), "White", 10, 8)], "red_nose")


def freckles():
    parts = []
    for s in (1, -1):
        for x, z in ((.105, -.062), (.135, -.045), (.140, -.082), (.170, -.050), (.112, -.098)):
            parts.append(ball("Freckle", on_face(s * x, z, .000) - Vector((0, 0, .98)), (.010, .006, .010), "Freckle", 8, 6))
    return join(parts, "freckles")


PALETTE["Vinyl"] = "1B1D30"
HATS = {"Crown": props.crown, "Cone": props.traffic_cone, "Propeller": props.propeller_cap, "Chicken": props.chicken_hat, "Wizard": props.wizard_hat, "Viking": props.viking_helmet, "Topper": props.top_hat,
        "Melon": props.watermelon_helmet, "Cap": cap, "Beanie": beanie, "Cowboy": cowboy_hat, "Durag": durag}
EXTRAS = {"Glasses": lambda: props.glasses("glasses", None, "Dark"), "Shades": lambda: props.glasses("sunglasses", "Dark", "Dark"), "Moustache": props.moustache, "Beard": beard, "Eyepatch": eyepatch, "Nose": red_nose, "Freckles": freckles}


# ---------- Making them ----------

def outfit(name):
    k = Kit()
    OUTFITS[name](k)
    return k.done(f"Outfit_{name}")


def face(name):
    f = Face()
    FACES[name](f)
    return f.done(f"Face_{name}")


def flow(name, part):
    """The bones a piece of hair follows. What lies on the skull keeps still."""
    kind = part.name.split(".")[0]
    if name == "Ponytail" and kind == "Tail":
        return hang("Tail")
    if name == "Braids" and kind in ("Plait", "Tie", "End"):
        return hang("Plait.L" if part.data.vertices[0].co.x > 0 else "Plait.R", .2)
    if kind in ("Back", "Hang"):
        return hang("HairBack", .3)
    if name == "Bob" and kind == "Hair":   # only the ends, at the back and sides
        swing = hang("HairBack", .3)

        def ends(co):
            k = .6 * smooth((1.16 - co.z) / .14) * smooth((co.y + .10) / .20)
            w = {b: v * k for b, v in swing(co).items()}
            w["Head"] = w.get("Head", 0) + 1 - k
            return w
        return ends
    return rigid("Head")


def hair(name):
    return join([weigh(p, flow(name, p)) for p in HAIR[name]()], f"Hair_{name}")


def tied(co):
    """A durag's flap and ends swing with any hair below them, and the rest keeps still."""
    k = smooth((co.y - .17) / .05) * smooth((1.185 - co.z) / .06)
    w = {b: v * k for b, v in hang("HairBack", .3)(co).items()}
    w["Head"] = w.get("Head", 0) + 1 - k
    return w


def on_head(kind, name, make):
    o = make()
    o.data.transform(Matrix.Translation((0, 0, .98)))
    for i, m in enumerate(o.data.materials):   # its own eyes, not the runner's
        if m.name == "Eye":
            o.data.materials[i] = runner.material("Vinyl")
    weigh(o, hang("HatTip", .3) if name == "Wizard" else tied if name == "Durag" else rigid("Head"))
    o.name = o.data.name = f"{kind}_{name}"
    return o


def hat(name):
    return on_head("Hat", name, HATS[name])


def extra(name):
    return on_head("Extra", name, EXTRAS[name])


def everything():
    return [face(n) for n in FACES] + [outfit(n) for n in OUTFITS] + [hair(n) for n in HAIR] + [hat(n) for n in HATS] + [extra(n) for n in EXTRAS]


LONG = ("Long", "Bob", "Braids", "Ponytail")


def dressed(outfit_="Racer", face_="Happy", hair_="Spiky", hat_=None, extra_=None, turn=-22, x=0.0, colours=None):
    """A whole runner, for pictures."""
    for slot, colour in (colours or {}).items():
        PALETTE[slot] = colour
    if hat_ and hat_ != "Crown" and hair_ not in (None, "Mohawk"):
        hair_ = ("UnderTied" if hat_ == "Durag" else "UnderLong") if hair_ in LONG else "Under"
    parts = [runner.build_body(), face(face_)] + ([outfit(outfit_)] if outfit_ else []) + ([hair(hair_)] if hair_ else []) + ([hat(hat_)] if hat_ else []) + ([extra(extra_)] if extra_ else [])
    if colours:   # each has its own, so they can stand together
        for o in parts:
            for i, m in enumerate(o.data.materials):
                if m.name in colours:
                    PALETTE[m.name + str(x)] = colours[m.name]
                    o.data.materials[i] = runner.material(m.name + str(x))
    mesh = join(parts, "Dressed")
    rig = build_rig()
    attach(mesh, rig)
    idle(Pose(rig), .2)
    rig.location.x = x
    rig.rotation_euler.z = math.radians(turn)
    return mesh, rig


LOOKS = [("FF5A4F", "2F5DA8", "F2B48C", "5B3A29"), ("3CB4F0", "3A4290", "8D5A3B", "2B2430"), ("FFC93C", "E2352F", "F6C9A6", "E8B04A"), ("F0628C", "7B4FD8", "FAD7BD", "C8553D"), ("23274A", "E2352F", "5E3B28", "1B1D30"), ("3ECF5A", "3C5A8A", "D99A6C", "5B3A29")]


def colours_for(i):
    return dict(zip(("Shirt", "Shorts", "Skin", "Hair"), LOOKS[i % len(LOOKS)]))


def pictures(which):
    """Everything side by side, to look over."""
    rows = {"outfits": [dict(outfit_=n, hair_=h) for n, h in zip(OUTFITS, ("Spiky", "Short", "Braids", "Long", "Quiff", "Curly", "Buns", "Ponytail", "Short", "Quiff", "Bob", "Afro"))],
            "backs": [dict(outfit_=n, hair_="Short", turn=160) for n in OUTFITS],
            "faces": [dict(face_=n, hair_=h) for n, h in zip(FACES, ("Spiky", "Short", "Quiff", "Curly", "Mohawk", "Buns", "Short", "Long"))],
            "hairstyles": [dict(hair_=n) for n in HAIR if not n.startswith("Under")],
            "wardrobe": [dict(hat_=n, hair_=h, extra_=e) for n, h, e in zip(HATS, ("Spiky", "Short", "Long", "Bob", "Afro", "Braids", "Short", "Long", "Ponytail", "Short", "Braids", "Waves"), (None, "Glasses", "Shades", "Moustache", "Beard", "Eyepatch", "Nose", "Freckles", None, None, None, None))]}[which]
    reset()
    step = {"faces": .75, "hairstyles": .85, "wardrobe": 1.05}.get(which, 1.0)
    for i, look in enumerate(rows):
        dressed(**look, x=(i - (len(rows) - 1) / 2) * step, colours=colours_for(i))
    wide = len(rows) * step
    head = which in ("faces", "hairstyles", "wardrobe")
    size = (2000, int(2000 * (.95 if head else 1.95) / wide))
    if head:
        size = (2000, int(2000 * (1.25 if which == "wardrobe" else 1.0) / wide))
    lens = 80
    render(f"{which}.png", (0, 0, 1.38 if which == "wardrobe" else 1.27 if head else .84), wide * lens / 36, size, yaw=0, pitch=4, lens=lens, samples=24)


def icons(jobs):
    """One picture for each tile, see-through round the edges."""
    folder = os.path.join(ROOT, "..", "unity", "Assets", "icons", "looks")
    for kind, name in jobs:
        reset()
        look = {"Outfit": dict(outfit_=name, hair_=None, turn=-24), "Face": dict(face_=name, hair_=None, outfit_=None, turn=-12), "Hair": dict(hair_=name, outfit_=None, turn=-24),
                "Hat": dict(hat_=name, hair_="Short", outfit_=None, turn=-20), "Extra": dict(extra_=name, hair_=None, outfit_=None, turn=-16)}[kind]
        mesh, rig = dressed(**look)
        body = [v for v in mesh.data.vertices]
        on_top = {"Head"} | {b for d, (parent, _) in runner.DANGLES.items() if parent == "Head" for b in runner.links(d)}
        if kind != "Outfit":   # only the head
            import bmesh
            groups = {g.index: g.name for g in mesh.vertex_groups}
            bm = bmesh.new()
            bm.from_mesh(mesh.data)
            bmesh.ops.delete(bm, geom=[v for v, src in zip(bm.verts, body) if groups[max(src.groups, key=lambda g: g.weight).group] not in on_top], context="VERTS")
            bm.to_mesh(mesh.data)
            bm.free()
        target, far = {"Outfit": ((0, 0, .60), 1.42), "Face": ((0, 0, 1.25), .76), "Hair": ((0, .02, 1.27), 1.02), "Hat": ((0, 0, 1.42), 1.22), "Extra": ((0, 0, 1.25), .76)}[kind]
        if kind == "Hair" and name in ("Long", "Braids"):
            target = (0, .02, 1.12)
        if name in ("Cone", "Wizard"):   # taller than the rest
            target, far = (0, 0, 1.55), 1.6
        if kind == "Outfit":   # the head goes, so the clothes fill the tile
            import bmesh
            groups = {g.index: g.name for g in mesh.vertex_groups}
            bm = bmesh.new()
            bm.from_mesh(mesh.data)
            bmesh.ops.delete(bm, geom=[v for v, src in zip(bm.verts, body) if groups[max(src.groups, key=lambda g: g.weight).group] in on_top], context="VERTS")
            bm.to_mesh(mesh.data)
            bm.free()
            target, far = (0, .02, .50), 1.12
        render(os.path.join(folder, f"{kind}_{name}.png"), target, far * 100 / 36, (256, 256), yaw=0, pitch=6, lens=100, samples=32, transparent=True)


def jobs():
    return [("Outfit", n) for n in OUTFITS] + [("Face", n) for n in FACES] + [("Hair", n) for n in HAIR if not n.startswith("Under")] + [("Hat", n) for n in HATS] + [("Extra", n) for n in EXTRAS]


if __name__ == "__main__":
    said = sys.argv[1:]
    if said[:1] == ["sheet"]:
        for which in said[1:] or ("outfits", "faces", "hairstyles", "wardrobe"):
            pictures(which)
    elif said[:1] == ["icons"]:   # icons [part of] [how many parts]
        part, parts = (int(said[1]), int(said[2])) if len(said) > 2 else (0, 1)
        icons(jobs()[part::parts])
    elif said[:1] == ["icon"]:   # icon Hat_Cone Hat_Wizard
        icons([tuple(n.split("_")) for n in said[1:]])
