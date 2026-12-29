"""The playable runner: mesh, skeleton and animations."""
import math
import sys

import bpy
from mathutils import Matrix, Vector

from kit import (PALETTE, ball, box, capsule_rings, export, join, material, render, reset, ring, triangles, tube)

# Joint positions in metres. The runner faces -Y and its left side is +X.
HIP, WAIST, CHEST, NECK, HEAD_TOP = 0.50, 0.62, 0.82, 0.98, 1.62
SHOULDER = Vector((0.225, 0, 0.90))
ELBOW = Vector((0.375, 0, 0.75))
WRIST = Vector((0.515, 0, 0.61))
THIGH = Vector((0.115, 0, 0.50))
KNEE = Vector((0.125, -0.005, 0.30))
ANKLE = Vector((0.13, 0.01, 0.10))
HEAD = Vector((0, -0.01, 1.255))
GRIP = 0.09   # from the wrist to the middle of whatever the hand is holding


def flip(v):
    return Vector((-v.x, v.y, v.z))


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def weigh(obj, fn):
    """Skin an object: fn(position) returns {bone: weight}."""
    for v in obj.data.vertices:
        for bone, w in fn(v.co).items():
            if w > 0.001:
                g = obj.vertex_groups.get(bone) or obj.vertex_groups.new(name=bone)
                g.add([v.index], w, "REPLACE")
    return obj


def rigid(bone):
    return lambda co: {bone: 1}


def limb(a, joint, upper, lower, width):
    """Blend from one bone to the next around a joint."""
    d = (joint - a).normalized()

    def fn(co):
        t = smooth((co - joint).dot(d) / width + 0.5)
        return {upper: 1 - t, lower: t}
    return fn


def torso(co):
    a = smooth((co.z - 0.54) / 0.14)
    b = smooth((co.z - 0.70) / 0.16)
    return {"Hips": 1 - a, "Spine": a * (1 - b), "Chest": a * b}


def build_mesh():
    parts = []

    def add(obj, fn):
        parts.append(weigh(obj, fn))

    # Torso: a pear-shaped shirt over shorts.
    add(tube("Shirt", [((0, 0, z), rx, ry) for z, rx, ry in [
        (0.545, .185, .150), (0.55, .205, .168), (0.57, .212, .175), (0.63, .212, .178), (0.70, .207, .172),
        (0.77, .205, .163), (0.84, .205, .152), (0.90, .192, .138), (0.945, .150, .115), (0.975, .100, .090),
        (0.985, .080, .075)]], "Shirt", 28, power=2.25), torso)
    add(ring("Collar", (0, 0, 0.968), 0.098, 0.018, "Trim"), rigid("Chest"))
    add(ring("Hem", (0, 0, 0.560), 0.196, 0.014, "Trim"), torso)
    add(tube("Pelvis", [((0, 0, z), rx, ry) for z, rx, ry in [
        (0.425, .090, .085), (0.43, .130, .120), (0.45, .172, .142), (0.49, .194, .158), (0.54, .198, .160),
        (0.60, .196, .158)]], "Shorts", 28, power=2.3), torso)
    add(tube("Neck", [((0, 0, 0.93), .07, .07), ((0, 0, 1.06), .075, .075)], "Skin", 16), rigid("Head"))

    # A racing bib on the chest and back, wrapped to the shirt.
    for sign, name in ((-1, "Bib"), (1, "BibBack")):
        bib = tube(name, [((0, sign * y, z), w, 0.012) for z, w, y in [
            (0.660, .095, .177), (0.665, .112, .178), (0.74, .118, .171), (0.82, .112, .163), (0.825, .095, .162)]],
            "Trim", 24, power=6)
        for v in bib.data.vertices:
            v.co.y -= sign * 0.55 * v.co.x ** 2 / 0.2
        add(bib, torso)

    for s, side in ((1, "L"), (-1, "R")):
        m = (lambda v: v) if s > 0 else flip
        sh, el, wr = m(SHOULDER), m(ELBOW), m(WRIST)
        th, kn, an = m(THIGH), m(KNEE), m(ANKLE)
        d_arm = (el - sh).normalized()

        # Arms.
        def arm(co, sh=sh, el=el, wr=wr, side=side, d=d_arm):
            if (co - wr).dot(d) > -0.03:
                t = smooth(((co - wr).dot(d) + 0.03) / 0.05)
                return {f"LowerArm.{side}": 1 - t, f"Hand.{side}": t}
            return limb(sh, el, f"UpperArm.{side}", f"LowerArm.{side}", 0.11)(co)

        def sleeve(co, sh=sh, side=side, d=d_arm):
            t = smooth((co - sh).dot(d) / 0.10 + 0.55)
            return {"Chest": 1 - t, f"UpperArm.{side}": t}

        add(tube("Arm", capsule_rings(sh, wr, .062, .054, middle=14), "Skin", 18), arm)
        add(tube("Sleeve", [(sh + d_arm * x, r, r) for x, r in [
            (-.075, .045), (-.05, .074), (-.02, .088), (.02, .092), (.07, .090), (.115, .088), (.118, .070)]],
            "Shirt", 20), sleeve)
        add(ring("Cuff", sh + d_arm * 0.112, 0.080, 0.013, "Trim", rot=(0, s * 135, 0), segments=24), sleeve)
        add(ring("Wristband", wr - d_arm * 0.045, 0.052, 0.019, "ShoeAccent", rot=(0, s * 135, 0), segments=20),
            rigid(f"LowerArm.{side}"))

        # Mitten hands: palm, thumb and three soft finger bumps.
        hand = f"Hand.{side}"
        tilt = (0, s * 45, 0)
        palm = wr + d_arm * 0.055
        add(ball("Palm", palm, (.080, .062, .070), "Skin", 20, 12, tilt), rigid(hand))
        for i, y in enumerate((-.036, 0, .036)):
            base = palm + d_arm * 0.035 + Vector((0, y, 0))
            add(tube("Finger", capsule_rings(base, base + d_arm * (0.052 if i == 1 else 0.044), .029, .025, 2, 3), "Skin", 12),
                rigid(hand))
        up = Vector((s * 0.7071, 0, 0.7071))
        tb = palm + Vector((0, -.045, 0)) - d_arm * 0.005
        add(tube("Thumb", capsule_rings(tb, tb + Vector((0, -.040, 0)) + d_arm * 0.022 + up * 0.012, .028, .025, 2, 3), "Skin", 12),
            rigid(hand))

        # Legs.
        def leg(co, th=th, kn=kn, an=an, side=side):
            t = smooth((kn.z - co.z) / 0.11 + 0.5)
            return {f"UpperLeg.{side}": 1 - t, f"LowerLeg.{side}": t}

        def short(co, side=side):
            t = smooth((0.50 - co.z) / 0.12 + 0.35)
            return {"Hips": 1 - t, f"UpperLeg.{side}": t}

        add(tube("Leg", [(th.lerp(kn, i / 6), .086 - .012 * i / 6, .086 - .012 * i / 6) for i in range(7)] +
                 [(kn.lerp(an, i / 6), .074 - .012 * i / 6, .075 - .012 * i / 6) for i in range(1, 7)], "Skin", 18), leg)
        add(tube("ShortsLeg", [(Vector((s * x, 0, z)), r, r * 1.08) for x, z, r in [
            (.095, .545, .080), (.100, .52, .108), (.108, .48, .118), (.116, .43, .121), (.122, .375, .124),
            (.123, .365, .122), (.123, .363, .100)]], "Shorts", 22), short)
        add(ring("ShortsTrim", (s * .1225, 0, .374), .126, .014, "Trim", segments=24), short)
        add(tube("Sock", [(Vector((s * .13, .01, z)), r, r) for z, r in
                          [(.09, .074), (.14, .078), (.190, .080), (.200, .088), (.222, .088), (.230, .080), (.231, .060)]], "Trim", 18),
            rigid(f"LowerLeg.{side}"))

        # Chunky trainers: upper, sole, toe cap and stripe.
        foot = f"Foot.{side}"
        x = s * .135
        shoe = ball("Shoe", (x, -.040, .080), (.093, .165, .082), "Shoe", 24, 14)
        for v in shoe.data.vertices:
            v.co.z = max(v.co.z, .035)
            if v.co.y > 0.0 and v.co.z > .08:
                v.co.z += (v.co.z - .08) * 0.35 * smooth(v.co.y / .08)
        add(shoe, rigid(foot))
        add(tube("Sole", [((x, -.040, z), r * .100, r * .175) for z, r in
                          [(.004, .88), (.008, .97), (.020, 1), (.042, 1), (.050, .96)]], "ShoeAccent", 28, power=2.3), rigid(foot))
        add(ball("ToeCap", (x, -.128, .062), (.078, .080, .052), "ShoeAccent", 20, 10), rigid(foot))
        for y in (-.075, -.045):
            add(tube("Lace", capsule_rings((x - .032, y, .150 + (y + .075) * .35), (x + .032, y, .150 + (y + .075) * .35), .010, .010, 2, 2), "Shirt", 8),
                rigid(foot))

    # Head: slightly squared egg with full cheeks.
    head = ball("HeadMesh", (0, 0, 0), (1, 1, 1), "Skin", 36, 24)
    for v in head.data.vertices:
        n = v.co.copy()
        p = 2.35
        k = (abs(n.x) ** p + abs(n.y) ** p + abs(n.z) ** p) ** (-1 / p)
        n *= k
        cheek = 1 + 0.07 * math.exp(-((n.z + 0.35) / 0.4) ** 2)
        v.co = HEAD + Vector((n.x * .275 * cheek, n.y * .250 * cheek, n.z * .270))
    H = rigid("Head")
    add(head, H)

    def on_face(x, z, lift=0.0):
        """Front surface point of the head at the given x and z offset."""
        nx, nz = x / .275, z / .270
        for _ in range(3):
            cheek = 1 + 0.07 * math.exp(-((nz + 0.35) / 0.4) ** 2)
            nx = x / .275 / cheek
        ny = max(0.0, 1 - abs(nx) ** 2.35 - abs(nz) ** 2.35) ** (1 / 2.35)
        return HEAD + Vector((x, -ny * .250 * cheek - lift, z))

    for s in (1, -1):
        add(ball("Ear", HEAD + Vector((s * .283, .015, -.035)), (.036, .050, .062), "Skin", 14, 10), H)
        add(ball("EyeWhite", on_face(s * .095, .020, -.012), (.066, .030, .084), "White", 20, 12, (0, 0, s * 12)), H)
        add(ball("Pupil", on_face(s * .084, .014, .012), (.037, .016, .052), "Eye", 18, 10, (0, 0, s * 10)), H)
        add(ball("Glint", on_face(s * .084 + .014, .036, .026), (.012, .007, .015), "White", 10, 8), H)
        brow = tube("Brow", capsule_rings(on_face(s * .050, .118, .004), on_face(s * .140, .128, .002), .017, .013, 4, 3), "Hair", 10)
        add(brow, H)
        add(ball("Cheek", on_face(s * .170, -.075, -.010), (.040, .016, .026), "Pink", 14, 8, (0, 0, s * 35)), H)
    add(ball("Nose", on_face(0, -.045, .006), (.036, .034, .029), "Skin", 16, 10), H)
    # Open grin with teeth.
    grin = [(math.cos(t) * .074, -.105 - max(0, math.sin(t)) * .060) for t in [i * math.pi / 14 for i in range(15)]]
    mouth_bm_pts = [on_face(x, z, .004) for x, z in grin]
    add(surface_patch("Mouth", mouth_bm_pts, "Mouth"), H)
    teeth = [on_face(x, z, .009) for x, z in [(.058, -.108), (.050, -.126), (.02, -.131), (-.02, -.131), (-.050, -.126), (-.058, -.108)]]
    add(surface_patch("Teeth", teeth, "White"), H)

    return join(parts, "Body")


def hair_cap(front=.60, back=-.35, size=1.075):
    """Hair that hugs the skull. front and back set how low the hairline sits (1 = crown, -1 = chin)."""
    hair = ball("Hair", (0, 0, 0), (1, 1, 1), "Hair", 40, 28)
    for v in hair.data.vertices:
        n = v.co.copy()
        n *= (abs(n.x) ** 2.35 + abs(n.y) ** 2.35 + abs(n.z) ** 2.35) ** (-1 / 2.35)
        line = front if n.y < 0 else front + (back - front) * smooth(n.y / 0.75)
        k = size if n.z > line else 0.93
        v.co = HEAD + Vector((n.x * .275 * k, n.y * .250 * k, n.z * .270 * k))
    return hair


def sweatband():
    return tube("Sweatband", [(HEAD + Vector((0, 0, z)), rx, ry) for z, rx, ry in [
        (.128, .255, .230), (.131, .268, .243), (.150, .272, .247), (.172, .266, .242), (.182, .255, .232), (.184, .235, .212)]],
        "Shirt", 40, power=2.35)


def spiky():
    parts = [hair_cap(), sweatband()]
    for x, y, z, r, lean in [(.0, -.13, .275, .085, -.10), (.085, -.10, .265, .072, -.06), (-.085, -.10, .265, .072, -.06),
                             (.045, .0, .295, .075, .0), (-.050, .02, .29, .075, .0)]:
        base = HEAD + Vector((x, y, z - .045))
        parts.append(tube("Tuft", [(base + Vector((x * .25 * t, lean * t * t, .150 * t)), r * (1 - t ** 1.5) + .004, r * (1 - t ** 1.5) + .004)
                                   for t in (0, .15, .3, .45, .6, .75, .88, .97, 1)], "Hair", 14))
    return parts


def ponytail():
    tail = [(.13, .22, .045), (.20, .33, .070), (.30, .38, .092), (.39, .33, .098), (.44, .21, .085), (.45, .08, .055), (.44, 0, .012)]
    return [hair_cap(.62, -.30), ring("Tie", HEAD + Vector((0, .155, .262)), .056, .022, "Shirt", (-32, 0, 0), 20, 10),
            tube("Tail", [(HEAD + Vector((0, y, z)), w, w * .9) for y, z, w in tail], "Hair", 18),
            ball("Fringe", HEAD + Vector((.09, -.205, .185)), (.13, .055, .060), "Hair", 20, 10, (0, 18, 10)),
            ball("Fringe", HEAD + Vector((-.11, -.200, .190)), (.11, .055, .055), "Hair", 20, 10, (0, -20, -12))]


def afro():
    parts = [ball("Puff", HEAD + Vector((0, .09, .19)), (.36, .315, .285), "Hair", 32, 20)]
    for i in range(22):
        a, e = i * 2.4, math.asin(.05 + .92 * i / 22)
        d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))
        parts.append(ball("Curl", HEAD + Vector((d.x * .315, .09 + d.y * .27, .19 + d.z * .235)), (.095, .095, .095), "Hair", 12, 8))
    return parts


def bob():
    hair = ball("Hair", (0, 0, 0), (1, 1, 1), "Hair", 44, 32)
    for v in hair.data.vertices:
        n = v.co.copy()
        n *= (abs(n.x) ** 2.35 + abs(n.y) ** 2.35 + abs(n.z) ** 2.35) ** (-1 / 2.35)
        line = .50 if n.y < -.38 else -.72
        flare = 1 + .10 * smooth((.2 - n.z) / .9)
        k = 1.17 * flare if n.z > line else 0.92
        v.co = HEAD + Vector((n.x * .275 * k, n.y * .250 * k, n.z * .270 * min(k, 1.12)))
    return [hair, box("Clip", HEAD + Vector((.225, -.185, .165)), (.10, .03, .035), "ShoeAccent", .012, 3, (0, 25, 42))]


def buns():
    parts = [hair_cap(.58, -.40)]
    for s in (1, -1):
        parts.append(ball("Bun", HEAD + Vector((s * .195, .02, .285)), (.105, .105, .100), "Hair", 20, 14))
        parts.append(ring("Tie", HEAD + Vector((s * .155, .02, .225)), .066, .020, "Shirt", (0, s * 35, 0), 20, 10))
    return parts


def mohawk():
    parts = []
    for i in range(9):
        e = math.radians(50 + i * 15)
        d = Vector((0, -math.cos(e), math.sin(e)))
        base = HEAD + Vector((0, d.y * .225, d.z * .245))
        h = .19 + .05 * math.sin(i / 8 * math.pi)
        parts.append(tube("Spike", [(base + d * h * t, .042 * (1 - t ** 2) + .006, .070 * (1 - t ** 2) + .006)
                                    for t in (0, .2, .4, .6, .8, .95, 1)], "Hair", 14))
    return parts


HAIR = {"Spiky": spiky, "Ponytail": ponytail, "Afro": afro, "Bob": bob, "Buns": buns, "Mohawk": mohawk}


def build_hair(style):
    parts = [weigh(p, rigid("Head")) for p in HAIR[style]()]
    return join(parts, f"Hair_{style}")


def surface_patch(name, points, mat):
    import bmesh
    from kit import finish
    bm = bmesh.new()
    centre = bm.verts.new(sum(points, Vector()) / len(points) + Vector((0, -.003, 0)))
    vs = [bm.verts.new(p) for p in points]
    for a, b in zip(vs, vs[1:] + vs[:1]):
        bm.faces.new((centre, a, b))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    obj = finish(bm, name, mat)
    if obj.data.polygons[0].normal.y > 0:
        obj.data.flip_normals()
    return obj


def build_rig():
    data = bpy.data.armatures.new("RunnerRig")
    rig = bpy.data.objects.new("RunnerRig", data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, head, tail, parent=None):
        b = data.edit_bones.new(name)
        b.head, b.tail = head, tail
        if parent:
            b.parent = data.edit_bones[parent]
            b.use_connect = (Vector(head) - b.parent.tail).length < 1e-4

    bone("Hips", (0, 0, HIP), (0, 0, WAIST))
    bone("Spine", (0, 0, WAIST), (0, 0, CHEST - .04), "Hips")
    bone("Chest", (0, 0, CHEST - .04), (0, 0, NECK), "Spine")
    bone("Head", (0, 0, NECK), (0, 0, HEAD_TOP), "Chest")
    for side, m in (("L", lambda v: Vector(v)), ("R", flip)):
        d = (m(WRIST) - m(ELBOW)).normalized()
        bone(f"Shoulder.{side}", m(Vector((.06, 0, .93))), m(SHOULDER), "Chest")
        bone(f"UpperArm.{side}", m(SHOULDER), m(ELBOW), f"Shoulder.{side}")
        bone(f"LowerArm.{side}", m(ELBOW), m(WRIST), f"UpperArm.{side}")
        bone(f"Hand.{side}", m(WRIST), m(WRIST) + d * .12, f"LowerArm.{side}")
        bone(f"UpperLeg.{side}", m(THIGH), m(KNEE), "Hips")
        bone(f"LowerLeg.{side}", m(KNEE), m(ANKLE), f"UpperLeg.{side}")
        bone(f"Foot.{side}", m(ANKLE), m(Vector((.13, -.14, .03))), f"LowerLeg.{side}")
    bpy.ops.object.mode_set(mode="OBJECT")
    for p in rig.pose.bones:
        p.rotation_mode = "QUATERNION"
    return rig


class Pose:
    """Sets bone rotations in character space. Angles are degrees; forward swings are positive."""

    def __init__(self, rig):
        self.rig = rig
        for p in rig.pose.bones:
            p.rotation_quaternion = (1, 0, 0, 0)
            p.location = (0, 0, 0)

    def turn(self, bone, matrix):
        rest = self.rig.data.bones[bone].matrix_local.to_3x3()
        self.rig.pose.bones[bone].rotation_quaternion = (rest.inverted() @ matrix @ rest).to_quaternion()

    def body(self, bone, lean=0, twist=0, tilt=0):
        """lean = forward, twist = turn to the left, tilt = tip to the left."""
        R = Matrix.Rotation
        self.turn(bone, R(math.radians(twist), 3, "Z") @ R(math.radians(lean), 3, "X") @ R(math.radians(tilt), 3, "Y"))

    def move(self, x=0, y=0, z=0):
        rest = self.rig.data.bones["Hips"].matrix_local.to_3x3()
        self.rig.pose.bones["Hips"].location = rest.inverted() @ Vector((x, y, z))

    def leg(self, side, swing=0, knee=0, foot=0, out=0):
        R = Matrix.Rotation
        s = 1 if side == "L" else -1
        self.turn(f"UpperLeg.{side}", R(math.radians(-swing), 3, "X") @ R(math.radians(-s * out), 3, "Y"))
        self.turn(f"LowerLeg.{side}", R(math.radians(knee), 3, "X"))
        self.turn(f"Foot.{side}", R(math.radians(foot), 3, "X"))

    def arm(self, side, swing=0, raise_=0, elbow=0, hand=0):
        """raise_ lifts the arm sideways: 0 hangs straight down, 90 points outwards, 180 straight up."""
        R = Matrix.Rotation
        s = 1 if side == "L" else -1
        self.turn(f"UpperArm.{side}", R(math.radians(-swing), 3, "X") @ R(math.radians(s * (45 - raise_)), 3, "Y"))
        d = (ELBOW - SHOULDER).normalized() if s > 0 else flip(ELBOW - SHOULDER).normalized()
        axis = d.cross(Vector((0, -1, 0)))
        self.turn(f"LowerArm.{side}", R(math.radians(elbow), 3, axis))
        self.turn(f"Hand.{side}", R(math.radians(hand), 3, axis))


    def moved(self, bone):
        """Where a bone's pose takes the character space around it."""
        b, p = self.rig.data.bones[bone], self.rig.pose.bones[bone]
        rest = b.matrix_local
        own = rest @ Matrix.LocRotScale(p.location, p.rotation_quaternion, None) @ rest.inverted()
        return self.moved(b.parent.name) @ own if b.parent else own

    def reach(self, side, target, elbow, hold=None):
        """Put what the hand is gripping at `target`, with the elbow bent towards `elbow`. Pose the body first.
        hold = (where the fingers point, where the thumb points) keeps the hand level however the arm bends."""
        m = (lambda v: v) if side == "L" else flip
        sh, el, wr = m(SHOULDER), m(ELBOW), m(WRIST)
        rest_d = (el - sh).normalized()
        rest_n = rest_d.cross(Vector((0, -1, 0)))

        def frame(d, n):
            return Matrix((d, n, d.cross(n))).transposed()

        t = self.moved(f"Shoulder.{side}").inverted() @ Vector(target)
        bend = self.moved(f"Shoulder.{side}").to_3x3().inverted() @ Vector(elbow)
        a, b = (el - sh).length, (wr - el).length + GRIP
        far = (t - sh).normalized()
        c = min((t - sh).length, (a + b) * .999)
        along = (a * a - b * b + c * c) / (2 * c)
        up = (bend - far * bend.dot(far)).normalized()
        elbow_at = sh + far * along + up * math.sqrt(max(0, a * a - along * along))
        d1, d2 = (elbow_at - sh).normalized(), (sh + far * c - elbow_at).normalized()
        n = d1.cross(d2).normalized()
        self.turn(f"UpperArm.{side}", frame(d1, n) @ frame(rest_d, rest_n).transposed())
        self.turn(f"LowerArm.{side}", Matrix.Rotation(d1.angle(d2), 3, rest_n))
        if hold:
            fingers, thumb = (Vector(v).normalized() for v in hold)
            want = frame(fingers, fingers.cross(thumb).normalized()) @ frame(rest_d, rest_n).transposed()
            self.turn(f"Hand.{side}", self.moved(f"LowerArm.{side}").to_3x3().inverted() @ want)


def wave(t, offset=0.0):
    return math.sin(2 * math.pi * (t + offset))


def idle(p, t):
    b = wave(t)
    p.move(z=-.012 + .010 * b)
    p.body("Spine", 2 + 1.5 * b); p.body("Chest", 1.5 * b); p.body("Head", -2 - 2 * wave(t, -.1), 5 * wave(t, .1))
    for s in "LR":
        p.leg(s, 7, 13, -6, 3)
        p.arm(s, 6 + 3 * b, 17 + 2 * b, 28, 8)


# One leg through a stride: (time, swing, knee, foot). Positive swing is forward, positive foot points the toes down.
STRIDE = ((.00, 42, 18, 0),     # the heel lands
          (.09, 24, 36, -22),   # sinks onto it, foot flat
          (.20, -12, 26, -36),  # the body passes over
          (.32, -48, 12, 2),    # pushes off the toes, leg long
          (.46, -40, 80, 24),   # heel kicks up behind
          (.62, 14, 112, 14),
          (.76, 68, 102, -18),  # knee drives up and forward
          (.89, 66, 48, -20))   # reaches for the next step


def looped(keys, t):
    """A smooth curve through keys that repeats every 1."""
    t %= 1
    n = len(keys)
    i = max(k for k in range(n) if keys[k][0] <= t)

    def key(j):
        return keys[j % n][0] + j // n, keys[j % n][1:]

    (t0, a), (t1, b), (t2, c), (t3, d) = (key(i + j) for j in (-1, 0, 1, 2))
    u, h = (t - t1) / (t2 - t1), t2 - t1
    out = []
    for w, x, y, z in zip(a, b, c, d):
        m1, m2 = (y - w) / (t2 - t0) * h, (z - x) / (t3 - t1) * h
        out.append((2 * u**3 - 3 * u**2 + 1) * x + (u**3 - 2 * u**2 + u) * m1 + (3 * u**2 - 2 * u**3) * y + (u**3 - u**2) * m2)
    return out


def run(p, t):
    """Big bounding strides: both feet leave the ground between steps."""
    twist = math.cos(2 * math.pi * (t - .02))            # 1 with the left leg forward
    bounce = -math.cos(4 * math.pi * (t - .10))          # -1 as each foot takes the weight, 1 in the air
    late = -math.cos(4 * math.pi * (t - .15))            # the head and arms follow a moment behind
    p.body("Hips", 9 - 2 * bounce, -10 * twist, 4 * math.sin(2 * math.pi * (t + .03)))
    p.move(z=.018 + .045 * bounce)
    p.body("Spine", 6 - 3 * bounce, 9 * twist, -3 * math.sin(2 * math.pi * (t + .03)))
    p.body("Chest", 3 - 2 * late, 13 * twist); p.body("Head", -15 + 4 * late, -10 * twist)
    for s, o in (("L", 0), ("R", .5)):
        swing, knee, foot = looped(STRIDE, t + o)
        p.leg(s, swing, knee, foot, 3)
        back = math.cos(2 * math.pi * (t + o - .04))     # each arm goes against its own leg
        p.arm(s, 4 - 54 * back, 24 + 5 * late, 84 - 20 * back, 10)


def jump(p, t):
    k = smooth(t * 1.6)
    p.body("Hips", 6 * k); p.body("Spine", 10 - 14 * k); p.body("Chest", 6 - 12 * k); p.body("Head", -8 * k)
    p.move(z=-.12 * (1 - k))
    p.leg("L", 30 + 45 * k, 60 + 35 * k, 10); p.leg("R", 30 - 50 * k, 60 - 25 * k, 35 * k)
    p.arm("L", -30 + 60 * k, 20 + 120 * k, 35); p.arm("R", -30 + 60 * k, 20 + 95 * k, 50)


def fall(p, t):
    f = wave(t)
    p.body("Spine", 6 + 3 * f); p.body("Chest", 4); p.body("Head", 8, 4 * f)
    for s, o in (("L", 0), ("R", .5)):
        w = wave(t, o)
        p.leg(s, 18 + 20 * w, 45 - 15 * w, 20, 8)
        p.arm(s, 25 * wave(t, o + .25), 125 + 22 * w, 25)


def shove(p, t):
    wind = smooth(t / .25) * (1 - smooth((t - .25) / .15))
    hit = smooth((t - .25) / .15) * (1 - smooth((t - .60) / .40))
    p.body("Hips", 16 * hit - 6 * wind); p.move(y=-.10 * hit + .05 * wind, z=-.05 * hit - .03 * wind)
    p.body("Spine", 12 * hit - 12 * wind); p.body("Chest", 8 * hit - 10 * wind); p.body("Head", -24 * hit + 10 * wind)
    p.leg("L", 8 + 34 * hit, 14 + 26 * hit, -4); p.leg("R", 6 - 34 * hit - 6 * wind, 14 + 6 * hit + 18 * wind, 18 * hit)
    for s in "LR":
        p.arm(s, 8 + 112 * hit - 18 * wind, 18 + 6 * hit, 30 + 90 * wind - 22 * hit, 12 - 62 * hit)


def stumble(p, t):
    k = smooth(t / .2)
    f = wave(t * 2)
    p.body("Hips", -28 * k, 10 * f); p.move(y=.05 * k, z=-.04 * k)
    p.body("Spine", -12 * k, 8 * f); p.body("Chest", -10 * k); p.body("Head", 24 * k, -10 * f)
    for s, o in (("L", 0), ("R", .5)):
        w = wave(t * 2, o)
        p.leg(s, (42 + 26 * w) * k, (35 - 22 * w) * k, -12 * k, 8 * k)
        p.arm(s, 45 * wave(t * 2, o + .25) * k, 20 + 105 * k + 20 * w * k, 20)


def victory(p, t):
    hop = abs(wave(t))
    crouch = (1 - hop) ** 3
    p.move(z=.16 * hop - .07 * crouch)
    p.body("Spine", -6 + 8 * crouch); p.body("Chest", -6); p.body("Head", -6 + 6 * crouch, 10 * wave(t / 1, .25))
    for s, o in (("L", 0), ("R", .5)):
        p.leg(s, 12 + 30 * crouch + 18 * hop * (1 if (s == "L") == (t < .5) else -.4), 12 + 62 * crouch + 40 * hop, -14 * crouch + 20 * hop, 6)
        p.arm(s, 6, 132 + 12 * wave(t * 2, o), 10 + 12 * hop)


def dive_pose(p, k, flutter=0.0, down=0.0):
    """Superman pose. k blends in from upright, down lowers the belly to the floor."""
    p.move(z=-.33 * down)
    p.body("Hips", 84 * k); p.body("Spine", -8 * k); p.body("Chest", -8 * k); p.body("Head", -52 * k, 6 * flutter)
    for s, o in (("L", 1), ("R", -1)):
        p.leg(s, -4 * k + 9 * flutter * o, (14 + 9 * flutter * o) * k, 45 * k, 7 * k)
        p.arm(s, 4 * flutter * o, 20 + 138 * k, 10, 0)


def dive(p, t):
    k = smooth(t / .7)
    dive_pose(p, k)
    p.move(z=.10 * math.sin(math.pi * min(1, t)))


def belly_slide(p, t):
    dive_pose(p, 1, wave(t), 1)


def get_up(p, t):
    k = 1 - smooth(t)
    push = math.sin(math.pi * min(1, t * 1.2)) if t < .83 else 0
    p.move(z=-.33 * k - .10 * push)
    p.body("Hips", 84 * k); p.body("Spine", -8 * k + 14 * push); p.body("Chest", -8 * k); p.body("Head", -52 * k)
    p.leg("L", 78 * push + 7 * (1 - k), 14 * k + 88 * push + 13 * (1 - k), 45 * k - 6 * (1 - k), 5)
    p.leg("R", 30 * push + 7 * (1 - k), 14 * k + 80 * push + 13 * (1 - k), 45 * k - 6 * (1 - k), 5)
    for s in "LR":
        p.arm(s, 70 * push + 6 * (1 - k), 17 + 141 * k * (1 - push), 10 + 40 * push + 18 * (1 - k), -30 * push)


def ledge_hang(p, t):
    f = wave(t)
    p.move(z=.008 * f)
    p.body("Hips", 0, 0, 2.5 * f); p.body("Head", -14 + 3 * f)
    for s, o in (("L", 1), ("R", -1)):
        p.leg(s, 8 + 12 * f * o, 18 - 10 * f * o, 24, 3)
        p.arm(s, 152, 12, 8, -40)


def ledge_climb(p, t):
    up, over = smooth(t / .65), smooth((t - .55) / .45)
    tuck = up * (1 - over)
    p.body("Hips", 34 * tuck); p.body("Spine", 16 * tuck); p.body("Head", -14 * (1 - over) - 20 * tuck)
    p.move(z=-.10 * tuck)
    p.leg("L", 8 + 84 * tuck, 18 + 84 * tuck, 24 * (1 - up) - 6 * over, 5)
    p.leg("R", 8 + 22 * tuck, 18 + 50 * tuck, 24 * (1 - up) - 6 * over, 5)
    for s in "LR":
        p.arm(s, 152 * (1 - up) + 26 * tuck + 6 * over, 14, 8 + 20 * over + 10 * tuck, -40 * (1 - over) - 25 * tuck)


def bow_shoot(p, t):
    """Draw, loose, recover. Only the upper body matters, so the game can play it over running."""
    up = smooth(t / .25) * (1 - smooth((t - .8) / .2))
    draw = smooth(t / .4) * (1 - smooth((t - .48) / .08))
    p.body("Spine", 4, -18 * up); p.body("Chest", 0, -22 * up); p.body("Head", -4, 38 * up)
    for s in "LR":
        p.leg(s, 7, 13, -6, 3)
    p.arm("L", 6 + 84 * up, 17 + 6 * up, 28 * (1 - up), 0)
    p.arm("R", 6 + 80 * up, 17 + 50 * up * draw, 28 + 100 * draw * up, 0)


def pitch_up(deg):
    """How a hand holding a gun points when the barrel is tipped up."""
    a = math.radians(deg)
    return (0, -math.cos(a), math.sin(a)), (0, math.sin(a), math.cos(a))


def pistol(p, breath=0.0, kick=0.0):
    """One arm out straight, the other tucked in. Only the upper body matters in all of these."""
    p.move(z=-.012)
    p.body("Spine", 5 - 6 * kick, 12); p.body("Chest", 3 - 6 * kick, 18); p.body("Head", -5 + 4 * kick, -27)
    for s in "LR":
        p.leg(s, 7, 13, -6, 3)
    p.arm("L", -14 - 10 * kick, 34 + 14 * kick, 74, 8)
    p.reach("R", (-.150, -.50 + .06 * kick, 1.010 + .006 * breath + .11 * kick), (-.5, .2, -1), pitch_up(34 * kick))


def pistol_aim(p, t):
    pistol(p, wave(t))


def kick_curve(t, peak):
    return smooth(t / peak) * (1 - smooth((t - peak) / (1 - peak)))


def pistol_shoot(p, t):
    pistol(p, 0, kick_curve(t, .16))


def rifle(p, breath=0.0, kick=0.0):
    """Side on, stock in the shoulder, cheek towards the scope."""
    p.move(z=-.012)
    p.body("Spine", 5 - 12 * kick, -14); p.body("Chest", 3 - 14 * kick, -24); p.body("Head", -1 + 16 * kick, 34, -9)
    for s in "LR":
        p.leg(s, 7, 13, -6, 3)
    y, z = .10 * kick, .005 * breath + .06 * kick
    a = math.radians(18 * kick)
    p.reach("R", (-.215, -.235 + y, .895 + z), (-1, .1, -.45), pitch_up(18 * kick))
    p.reach("L", (-.160, -.235 + y - .27 * math.cos(a), .885 + z + .27 * math.sin(a)), (.5, 0, -1))


def rifle_aim(p, t):
    rifle(p, wave(t))


def rifle_shoot(p, t):
    rifle(p, 0, kick_curve(t, .14))


def spear(p, breath=0.0, back=0.0, throw=0.0, follow=0.0):
    """Spear held level over the shoulder. back winds up, throw brings it past the ear, follow drops the empty hand. All 0 to 1."""
    p.move(z=-.012)
    p.body("Spine", 2 - 8 * back + 14 * throw, -8 - 10 * back + 20 * throw)
    p.body("Chest", -2 - 8 * back + 14 * throw, -10 - 14 * back + 32 * throw)
    p.body("Head", 8 * back - 20 * throw, 16 + 22 * back - 46 * throw)
    for s in "LR":
        p.leg(s, 7, 13, -6, 3)
    p.arm("L", 30 + 52 * back - 60 * throw, 30 + 12 * back, 44 - 30 * back + 30 * throw)
    y, z = .08 + .17 * back - .50 * throw, 1.18 + .006 * breath - .02 * back - .06 * throw - .22 * follow
    p.reach("R", (-.43 + .05 * throw + .14 * follow, y, z), (-.9, .5, -.6), ((0, .15 - 1.6 * follow, 1), (1, 0, 0)))


def spear_aim(p, t):
    spear(p, wave(t))


def spear_throw(p, t):
    """The spear leaves the hand at t = 0.45."""
    throw = smooth((t - .28) / .20) * (1 - smooth((t - .62) / .38))
    follow = smooth((t - .46) / .14) * (1 - smooth((t - .66) / .34))
    spear(p, 0, smooth(t / .26) * (1 - smooth((t - .28) / .16)), throw, follow)


def wall_run(p, t, side):
    """side is where the wall is: 1 for the runner's left, -1 for the right. Feet reach the wall, body leans away from it."""
    run(p, t)
    p.body("Hips", 12, 9 * wave(t), -22 * side)
    p.body("Head", -18, 8 * wave(t), 14 * side)
    near, away = ("L", "R") if side > 0 else ("R", "L")
    p.arm(near, 10 + 12 * wave(t), 88, 18, -20)
    p.arm(away, 20 * wave(t), 62, 40, 8)


def wall_run_left(p, t):
    wall_run(p, t, 1)


def wall_run_right(p, t):
    wall_run(p, t, -1)


# name: (function, frames at 30 fps)
ANIMATIONS = {"BowShoot": (bow_shoot, 15), "Dive": (dive, 8), "BellySlide": (belly_slide, 12), "GetUp": (get_up, 10),
              "LedgeHang": (ledge_hang, 45), "LedgeClimb": (ledge_climb, 14),
              "Idle": (idle, 60), "Run": (run, 16), "WallRunLeft": (wall_run_left, 13), "WallRunRight": (wall_run_right, 13), "Jump": (jump, 12), "Fall": (fall, 20),
              "Shove": (shove, 16), "Stumble": (stumble, 24), "Victory": (victory, 28),
              "PistolAim": (pistol_aim, 45), "PistolShoot": (pistol_shoot, 10), "RifleAim": (rifle_aim, 45), "RifleShoot": (rifle_shoot, 18),
              "SpearAim": (spear_aim, 45), "SpearThrow": (spear_throw, 22)}


LOOPS = ("Idle", "Run", "Fall", "Victory", "BellySlide", "LedgeHang", "WallRunLeft", "WallRunRight",
         "PistolAim", "RifleAim", "SpearAim")


def build_animations(rig, clips=ANIMATIONS):
    rig.animation_data_create()
    for name, (fn, frames) in clips.items():
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.animation_data.action = action
        for f in range(frames + 1):
            fn(Pose(rig), f / frames)
            for p in rig.pose.bones:
                p.keyframe_insert("rotation_quaternion", frame=f)
            rig.pose.bones["Hips"].keyframe_insert("location", frame=f)
        action.frame_range  # evaluates the range before export


def build(hair="Spiky"):
    """One runner as a single mesh. hair is a key of HAIR, or None for bald."""
    mesh = build_mesh()
    if hair:
        mesh = join([mesh, build_hair(hair)], "Runner")
    rig = build_rig()
    attach(mesh, rig)
    return mesh, rig


def attach(mesh, rig):
    mesh.parent = rig
    mesh.modifiers.new("Rig", "ARMATURE").object = rig


def check_animations(rig, clips=ANIMATIONS, loops=LOOPS, folder="check", **view):
    """Render four frames of every animation for a visual check."""
    view = {"target": (0, 0, .85), "distance": 5.2, "size": (320, 320), "yaw": -55, "pitch": 8, "samples": 12, **view}
    only = sys.argv[sys.argv.index("--check") + 1:]
    for name, (_, frames) in clips.items():
        if only and name not in only:
            continue
        rig.animation_data.action = bpy.data.actions[name]
        for i in range(4):
            bpy.context.scene.frame_set(round(frames * (i / 4 if name in loops else i / 3)))
            render(f"{folder}/{name}_{i}.png", **view)


def line_up_hair():
    colours = ["5B3A29", "E8B04A", "2B2430", "C8553D", "3FA7F5", "7ED957"]
    skins = ["F2B48C", "F6C9A6", "8D5A3B", "FAD7BD", "D99A6C", "5E3B28"]
    for i, style in enumerate(HAIR):
        mesh, rig = build(style)
        for slot, colour in (("Hair", colours[i]), ("Skin", skins[i])):
            PALETTE[slot + style] = colour
            for j, m in enumerate(mesh.data.materials):
                if m.name == slot:
                    mesh.data.materials[j] = material(slot + style)
        idle(Pose(rig), .2)
        rig.location.x = (i - 2.5) * 1.0
        rig.rotation_euler.z = math.radians(-22)


if __name__ == "__main__":
    if "--hair" in sys.argv:
        reset()
        line_up_hair()
        render("hairstyles.png", (0, 0, .85), 11, (1600, 560), yaw=0, pitch=7, lens=65)
        sys.exit()
    reset()
    build()
    render("runner.png", (0, 0, .82), 3.9, (900, 1000), yaw=-28, pitch=8)
    reset()
    # Export the body and every hairstyle separately so the game can switch between them.
    rig = build_rig()
    meshes = [build_mesh()] + [build_hair(style) for style in HAIR]
    for m in meshes:
        attach(m, rig)
    build_animations(rig)
    if "--check" in sys.argv:
        check_animations(rig)
    print("triangles", {m.name: triangles(m) for m in meshes})
    export([rig] + meshes, "characters/runner.fbx", animated=True)
