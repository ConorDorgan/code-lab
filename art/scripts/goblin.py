"""The goblin who trips you up and laughs about it: mesh, skeleton and animations."""
import math
import sys

import bpy
import bmesh
from mathutils import Matrix, Vector

from kit import ball, box, capsule_rings, export, finish, join, render, reset, ring, triangles, tube
from runner import Pose, attach, build_animations, check_animations, flip, rigid, smooth, wave, weigh

# Joint positions in metres. He faces -Y and his left side is +X. The arms rest at 45 degrees, like the runner's, so Pose works on him.
HIP, WAIST, CHEST, NECK = .155, .195, .255, .315
SHOULDER, ELBOW, WRIST = Vector((.085, 0, .285)), Vector((.150, 0, .220)), Vector((.212, 0, .158))
THIGH, KNEE, ANKLE = Vector((.048, 0, .150)), Vector((.052, 0, .095)), Vector((.055, .005, .040))
HEAD, SIZE = Vector((0, -.010, .445)), Vector((.160, .135, .130))
JAW_Z = -.048   # the mouth splits here, measured from the middle of the head


def on_face(x, z, lift=0.0):
    y = math.sqrt(max(0, 1 - (x / SIZE.x) ** 2 - (z / SIZE.z) ** 2)) * SIZE.y
    n = Vector((x / SIZE.x ** 2, -y / SIZE.y ** 2, z / SIZE.z ** 2)).normalized()
    return HEAD + Vector((x, -y, z)) + n * lift


def face_weights(co):
    """The chin and everything drawn on it follows the jaw."""
    d = co - HEAD
    j = smooth((JAW_Z + .012 - d.z - .55 * abs(d.x) ** 1.5) / .024) * smooth((.02 - d.y) / .06)
    return {"Head": 1 - j, "Jaw": j}


def trunk(co):
    a, b = smooth((co.z - .165) / .05), smooth((co.z - .22) / .06)
    return {"Hips": 1 - a, "Spine": a * (1 - b), "Chest": a * b}


def grin():
    """A wide crescent on the face, in a fine grid so it can open."""
    bm, rows = bmesh.new(), []
    for i in range(17):
        u = i / 8 - 1
        top, deep = -.036 + .038 * u * u, .040 * (1 - u * u) + .001
        rows.append([bm.verts.new(on_face(u * .100, top - deep * j / 6, .003)) for j in range(7)])
    for a, b in zip(rows, rows[1:]):
        for j in range(6):
            bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
    o = finish(bm, "Mouth", "Mouth")
    if o.data.polygons[40].normal.y > 0:
        o.data.flip_normals()
    return o


def build_mesh():
    parts = []

    def add(obj, fn):
        parts.append(weigh(obj, fn))

    # A sack of a tunic with a ragged hem, a rope belt and a patch.
    add(tube("Tunic", [((0, 0, z), rx, ry) for z, rx, ry in [
        (.128, .088, .080), (.130, .108, .098), (.155, .104, .095), (.195, .096, .088), (.240, .086, .078), (.285, .074, .064), (.318, .050, .046), (.322, .030, .030)]],
        "Tunic", 20), trunk)
    for i in range(10):
        a = math.radians(i * 36 + 12)
        d = Vector((math.cos(a) * .101, math.sin(a) * .091, 0))
        add(tube("Rag", [(d + Vector((0, 0, .142)), .030, .010), (d * 1.04 + Vector((0, 0, .118)), .020, .009),
                         (d * 1.06 + Vector((0, 0, .092 + .014 * (i % 3))), .003, .003)], "Tunic", 8), rigid("Hips"))
    add(ring("Belt", (0, 0, .190), .097, .011, "Wood", segments=22, sides=8), rigid("Spine"))
    add(ball("BeltKnot", (.02, -.103, .188), (.018, .014, .016), "Wood", 10, 6), rigid("Spine"))
    add(box("Patch", (.045, -.074, .245), (.036, .010, .036), "Yellow", .004, 2, (-12, 8, 26)), rigid("Chest"))
    add(tube("Pants", [((0, 0, z), rx, ry) for z, rx, ry in ((.108, .060, .060), (.115, .080, .076), (.150, .086, .080))], "Dirt", 16), rigid("Hips"))

    add(ball("HeadMesh", HEAD, SIZE, "Goblin", 32, 22), face_weights)
    add(grin(), face_weights)
    # Snaggle teeth, top and bottom.
    for x, w, h in ((-.070, .013, .017), (-.044, .015, .020), (-.014, .016, .017), (.018, .016, .022), (.050, .014, .016), (.074, .010, .014)):
        z = -.036 + .038 * (x / .100) ** 2
        add(tube("Tooth", [(on_face(x, z + .002, .004), w, .006), (on_face(x, z - h * .6, .007), w * .75, .006), (on_face(x + .002, z - h, .007), w * .2, .003)], "White", 8), rigid("Head"))
    for x, h in ((-.034, .016), (.034, .020), (.004, .012)):
        z = -.036 + .038 * (x / .100) ** 2 - .040 * (1 - (x / .100) ** 2)
        add(tube("Tooth", [(on_face(x, z - .002, .004), .011, .006), (on_face(x, z + h, .007), .003, .003)], "White", 8), rigid("Jaw"))
    add(tube("Nose", [(on_face(0, .012, -.02), .030, .028), (on_face(0, .008, .022), .028, .026), (on_face(0, -.004, .062), .021, .020), (on_face(0, -.016, .092), .012, .012), (on_face(0, -.018, .101), .004, .004)],
             "GoblinDark", 14), rigid("Head"))
    for s, side in ((1, "L"), (-1, "R")):
        m = (lambda v: v) if s > 0 else flip
        add(ball("EyeWhite", on_face(s * .058, .040, -.008), (.038, .022, .042 if s > 0 else .036), "Lightning", 18, 10, (0, 0, s * 20)), rigid("Head"))
        add(ball("Pupil", on_face(s * .050, .036, .011), (.012, .008, .017), "Eye", 12, 8, (0, 0, s * 18)), rigid("Head"))
        add(tube("Brow", [(on_face(s * .014, .058, .012), .009, .011), (on_face(s * .055, .083, .013), .012, .014), (on_face(s * .100, .086, .008), .006, .007)], "GoblinDark", 10), rigid(f"Brow.{side}"))
        # Enormous ears, sticking out sideways.
        ear = [(.125, .000, .025, .046, .020), (.165, .010, .045, .058, .022), (.225, .022, .062, .050, .018), (.290, .040, .070, .029, .012), (.350, .060, .058, .004, .004)]
        ear_fn = lambda co, s=s, side=side: (lambda t: {"Head": 1 - t, f"Ear.{side}": t})(smooth((abs(co.x) - .125) / .04))
        add(tube("Ear", [(HEAD + Vector((s * x, y, z)), b, a) for x, y, z, a, b in ear], "Goblin", 14), ear_fn)
        add(tube("EarInner", [(HEAD + Vector((s * x, y - b * .62, z)), b * .55, a * .62) for x, y, z, a, b in ear[1:4]], "Pink", 10), ear_fn)

        sh, el, wr = m(SHOULDER), m(ELBOW), m(WRIST)
        d = (el - sh).normalized()

        def arm(co, el=el, wr=wr, d=d, side=side):
            t, h = smooth((co - el).dot(d) / .05 + .5), smooth(((co - wr).dot(d) + .012) / .024)
            return {f"UpperArm.{side}": 1 - t, f"LowerArm.{side}": t * (1 - h), f"Hand.{side}": t * h}

        add(tube("Arm", capsule_rings(sh, wr, .026, .022, 10, 3), "Goblin", 12), arm)
        add(tube("Sleeve", [(sh + d * x, r, r) for x, r in ((-.035, .024), (-.015, .038), (.02, .041), (.058, .045), (.060, .034))], "Tunic", 14),
            lambda co, sh=sh, d=d, side=side: (lambda t: {"Chest": 1 - t, f"UpperArm.{side}": t})(smooth((co - sh).dot(d) / .05 + .55)))
        hand = rigid(f"Hand.{side}")
        palm = wr + d * .024
        add(ball("Palm", palm, (.034, .027, .030), "Goblin", 14, 9, (0, s * 45, 0)), hand)
        for y in (-.018, .001, .019):
            base = palm + d * .016 + Vector((0, y, 0))
            add(tube("Finger", capsule_rings(base, base + d * .028, .0115, .010, 1, 2), "Goblin", 8), hand)
        add(tube("Thumb", capsule_rings(palm + Vector((0, -.018, .006)), palm + Vector((s * .010, -.040, .010)), .011, .009, 1, 2), "Goblin", 8), hand)

        th, kn, an = m(THIGH), m(KNEE), m(ANKLE)
        add(tube("Leg", [(th.lerp(kn, i / 3), .030, .031) for i in range(4)] + [(kn.lerp(an, i / 3), .028, .028) for i in range(1, 4)], "Goblin", 12),
            lambda co, side=side: (lambda t: {f"UpperLeg.{side}": 1 - t, f"LowerLeg.{side}": t})(smooth((KNEE.z - co.z) / .04 + .5)))
        add(tube("Trouser", [(Vector((s * x, 0, z)), r, r) for x, z, r in ((.040, .165, .034), (.047, .140, .046), (.051, .108, .047), (.051, .105, .034))], "Dirt", 14),
            lambda co, side=side: (lambda t: {"Hips": 1 - t, f"UpperLeg.{side}": t})(smooth((.150 - co.z) / .04 + .35)))
        # Pointy boots that curl up at the toe.
        foot, x = rigid(f"Foot.{side}"), s * .058
        add(tube("Boot", [((x, y, z), a, b) for y, z, a, b in ((.040, .034, .012, .012), (.034, .033, .032, .029), (.0, .036, .042, .034), (-.045, .034, .046, .032),
             (-.085, .036, .038, .030), (-.118, .050, .024, .021), (-.130, .074, .014, .014), (-.122, .094, .008, .008))], "Orange", 14), foot)
        add(ring("Cuff", (x, .008, .066), .032, .012, "Yellow", segments=16, sides=8), foot)
        add(ball("Bobble", (x, -.119, .101), (.014, .014, .014), "Yellow", 10, 6), foot)

    # A floppy hat with a bell.
    top = HEAD.z + .070
    add(tube("Brim", [((0, .006, top + z), .150 * k, .134 * k) for z, k in ((-.012, .84), (-.008, .94), (.006, .97), (.018, .92), (.022, .78))], "Yellow", 28), rigid("Head"))

    def hat(co):
        t = smooth((co.z - top - .045) / .05) if co.x < .05 else 1
        return {"Head": 1 - t, "Hat": t}
    add(tube("HatMesh", [((x, .006 + y, top + z), a, a * .92) for x, y, z, a in [
        (0, 0, .012, .124), (.004, .004, .045, .104), (.020, .012, .080, .074), (.050, .024, .104, .052), (.086, .036, .104, .036), (.112, .044, .080, .022), (.120, .046, .055, .010)]],
        "Red", 20), hat)
    add(ball("Bell", (.122, .052, top + .040), (.021, .021, .021), "Yellow", 14, 9), rigid("Hat"))
    return join(parts, "Goblin")


def build_rig():
    data = bpy.data.armatures.new("GoblinRig")
    rig = bpy.data.objects.new("GoblinRig", data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, head, tail, parent=None):
        b = data.edit_bones.new(name)
        b.head, b.tail = head, tail
        if parent:
            b.parent = data.edit_bones[parent]

    bone("Hips", (0, 0, HIP), (0, 0, WAIST))
    bone("Spine", (0, 0, WAIST), (0, 0, CHEST), "Hips")
    bone("Chest", (0, 0, CHEST), (0, 0, NECK), "Spine")
    bone("Head", (0, 0, NECK), (0, 0, .57), "Chest")
    bone("Jaw", HEAD + Vector((0, .01, -.01)), HEAD + Vector((0, -.13, -.09)), "Head")
    bone("Hat", (.01, .01, HEAD.z + .125), (.10, .04, HEAD.z + .175), "Head")
    for side, m in (("L", lambda v: Vector(v)), ("R", flip)):
        d = (m(WRIST) - m(ELBOW)).normalized()
        bone(f"Shoulder.{side}", m(Vector((.02, 0, .29))), m(SHOULDER), "Chest")
        bone(f"UpperArm.{side}", m(SHOULDER), m(ELBOW), f"Shoulder.{side}")
        bone(f"LowerArm.{side}", m(ELBOW), m(WRIST), f"UpperArm.{side}")
        bone(f"Hand.{side}", m(WRIST), m(WRIST) + d * .05, f"LowerArm.{side}")
        bone(f"UpperLeg.{side}", m(THIGH), m(KNEE), "Hips")
        bone(f"LowerLeg.{side}", m(KNEE), m(ANKLE), f"UpperLeg.{side}")
        bone(f"Foot.{side}", m(ANKLE), m(Vector((.058, -.10, .03))), f"LowerLeg.{side}")
        bone(f"Ear.{side}", m(HEAD + Vector((.14, .005, .03))), m(HEAD + Vector((.30, .04, .07))), "Head")
        bone(f"Brow.{side}", m(on_face(.055, .080, .012)), m(on_face(.055, .110, .012)), "Head")
    bpy.ops.object.mode_set(mode="OBJECT")
    for p in rig.pose.bones:
        p.rotation_mode = "QUATERNION"
    return rig


def face(p, jaw=0, ears=0, brows=0, hat=0):
    """jaw opens the mouth, ears lift, brows go from a scowl (-) to raised (+), hat flops."""
    p.body("Jaw", jaw)
    p.body("Hat", 0, 0, hat)
    for s, side in ((1, "L"), (-1, "R")):
        p.body(f"Ear.{side}", 0, 0, -s * ears)
        p.body(f"Brow.{side}", 0, 0, s * brows)


def crouch(p, deg, out=6):
    """Bend the knees with the feet flat. Lowers the hips to match."""
    drop = (THIGH.z - ANKLE.z) * (1 - math.cos(math.radians(deg)))
    for side in "LR":
        p.leg(side, deg, 2 * deg, -deg, out)
    return -drop


def idle(p, t):
    """Shifty: rubbing his hands together and looking about."""
    p.move(z=crouch(p, 18 + 3 * wave(t)))
    p.body("Spine", 12); p.body("Chest", 8 + 2 * wave(t)); p.body("Head", -14, 26 * wave(t))
    face(p, 5 + 4 * wave(t * 4), 6 * wave(t * 2), -6, 8 * wave(t))
    for s, side in ((1, "L"), (-1, "R")):
        p.arm(side, 52 + 8 * s * wave(t * 4), -8, 88, 10)


def pop_up(p, t):
    """Springs out of the ground with his arms up, then crouches to pounce."""
    up = smooth(t / .38)
    over = math.sin(math.pi * min(1, max(0, (t - .25) / .45)))
    down = smooth((t - .68) / .32)
    z = crouch(p, 30 * down + 8, 10)
    p.move(z=-.68 * (1 - up) + .10 * over + z)
    p.body("Hips", 0, 360 * (1 - smooth(t / .5)))
    p.body("Spine", -8 * over + 14 * down); p.body("Chest", -8 * over + 8 * down); p.body("Head", 6 * over - 16 * down)
    face(p, 26 * over + 8, 30 * over - 10 * (1 - up), 14 * over - 8 * down, -20 * over)
    for side in "LR":
        p.arm(side, 40 * down, 160 * up * (1 - down) + 62 * down, 12 + 50 * down)


def run(p, t):
    """A scuttle: leaning forwards, arms trailing behind."""
    p.move(z=.014 + .030 * abs(wave(t, .1)))
    p.body("Hips", 20, 12 * wave(t)); p.body("Spine", 12, -10 * wave(t)); p.body("Chest", 6, -6 * wave(t)); p.body("Head", -34, 5 * wave(t), 6 * wave(t))
    face(p, 12 + 6 * wave(t * 2), -26 + 14 * wave(t * 2), -4, 24 + 14 * wave(t * 2))
    for side, o in (("L", 0), ("R", .5)):
        a, lift = wave(t, o), max(0, math.cos(2 * math.pi * (t + o)))
        p.leg(side, 16 + 62 * a, 14 + 80 * lift + 20 * max(0, -a), -12 * a, 4)
        p.arm(side, -62 + 14 * a, 34, 20)


def trip(p, t):
    """A slide tackle, boots first."""
    out = smooth(t / .22) * (1 - smooth((t - .78) / .22))
    p.move(y=-.10 * out, z=-.082 * out)
    p.body("Hips", -60 * out, -14 * out); p.body("Spine", 10 * out); p.body("Chest", 10 * out); p.body("Head", 34 * out, 8 * out)
    face(p, 8 + 18 * out, 18 * out, 8 * out, -14 * out)
    p.leg("R", 24 * out, 4 + 6 * (1 - out), -10 * out, 5)
    p.leg("L", 16 * out, 10 + 34 * out, 4 * out, 12)
    p.arm("L", -34 * out, 26 + 34 * out, 24); p.arm("R", 60 * out, 26 + 80 * out, 24)


def laugh(p, t):
    """Points and howls, topples onto his back, kicks his legs, rolls back up."""
    fall = smooth((t - .38) / .12) * (1 - smooth((t - .86) / .12))
    stand = 1 - fall
    ha = abs(wave(t * 6))           # one per "ha"
    kick = wave(t * 5)
    bend = 14 + 14 * ha
    z = crouch(p, bend * stand, 8)
    hop = .035 * ha * stand
    p.move(y=.04 * fall, z=z * stand + hop - .062 * fall + .10 * math.sin(math.pi * fall) + .008 * ha * fall)
    p.body("Hips", -84 * fall, 62 * fall, 13 * wave(t * 3) * fall)   # lies side on, so his face shows
    p.body("Spine", (10 + 12 * ha) * stand + 8 * fall, -8 * stand)
    p.body("Chest", (4 + 8 * ha) * stand + 10 * ha * fall, -8 * stand); p.body("Head", (-20 - 4 * ha) * stand + (20 - 14 * ha) * fall, 12 * stand, 8 * wave(t * 3))
    face(p, 14 + 26 * ha, 24 * ha - 8, 16, 16 * wave(t * 6))
    if fall > .02:
        for s, side in ((1, "L"), (-1, "R")):
            p.leg(side, bend * stand + (66 + 34 * s * kick) * fall, 2 * bend * stand + (52 - 34 * s * kick) * fall, -bend * stand, 14 * fall + 8 * stand)
    # Right arm points at you, left holds his belly. On his back both hold it.
    p.arm("R", (84 + 8 * ha) * stand + 44 * fall, 6 * stand - 4 * fall, 4 * stand + 96 * fall, 0)
    p.arm("L", 40, -6, 98 - 10 * ha, 14)


def shake_fist(p, t):
    """You got away. Stamps and shakes a fist."""
    shake, stamp = wave(t * 4), max(0, wave(t * 2))
    p.move(z=-.004)
    p.body("Spine", 6, 6 * shake); p.body("Chest", 4, 4 * shake); p.body("Head", -10, 0, 7 * shake)
    face(p, 10 + 12 * abs(wave(t * 2)), -26, -20, 12 * shake)
    p.leg("L", 6 + 48 * stamp, 10 + 70 * stamp, -8, 4); p.leg("R", 4, 8, -4, 4)
    p.arm("R", 66, 42, 104 + 22 * shake, 26); p.arm("L", -6, 24, 74, 20)


def fall_over(p, t):
    """Missed, and his own leg takes him down. Ends flat on his face with one foot twitching."""
    spin, down = smooth(t / .32), smooth((t - .22) / .26)
    bounce = math.sin(math.pi * min(1, max(0, (t - .48) / .18)))
    p.move(y=-.03 * down, z=-.018 * down + .07 * math.sin(math.pi * min(1, t / .45)) + .018 * bounce)
    p.body("Hips", 86 * down, 360 * spin); p.body("Spine", 4 * down); p.body("Chest", 0); p.body("Head", -30 * down)
    face(p, 34 * (1 - down) + 8, 26 * (1 - down) - 24 * down, 24, 20)
    twitch = max(0, wave(t * 5)) * smooth((t - .6) / .1)
    p.leg("L", 30 * (1 - down) - 4 * down, 24 + 46 * twitch, 30 * down, 8 + 8 * down); p.leg("R", 60 * spin * (1 - down) - 4 * down, 14, 30 * down, 8 + 8 * down)
    for s, side in ((1, "L"), (-1, "R")):
        p.arm(side, 30 * wave(t * 3, .25 * s) * (1 - down), 30 + 112 * spin, 16)


def hurt_foot(p, t):
    """Kicked a shield. Hops about holding his toe."""
    hop = abs(wave(t * 2))
    p.move(z=.055 * hop - .010 * (1 - hop))
    p.body("Hips", 4, 0, 8 * wave(t * 2)); p.body("Spine", 20); p.body("Chest", 10); p.body("Head", -26, 14 * wave(t * 2), 8 * wave(t * 4))
    face(p, 26 + 12 * hop, -24 + 10 * hop, 22, 24 * wave(t * 2))
    p.leg("R", 78, 92, -20, 10); p.leg("L", 10 + 14 * (1 - hop), 18 + 28 * (1 - hop), -8, -4)
    p.arm("R", 52, 4, 34, 10); p.arm("L", 58, -14, 40, 10)


def squeal(p, t):
    """Hit by something: blown backwards with everything in the air."""
    k = smooth(t / .2)
    p.move(y=.06 * k, z=.14 * math.sin(math.pi * min(1, t * 1.1)))
    p.body("Hips", -34 * k, 540 * smooth(t)); p.body("Spine", -10 * k); p.body("Chest", -8 * k); p.body("Head", 14 * k)
    face(p, 42 * k, 40 * k, 26 * k, -36 * k)
    for s, side in ((1, "L"), (-1, "R")):
        p.leg(side, 48 * k + 22 * wave(t * 3, .25 * s), 30 * k, 0, 24 * k)
        p.arm(side, 20 * wave(t * 4, .25 * s), 30 + 118 * k, 14)


def vanish(p, t):
    """Waves, then spins down into the ground. The game adds the puff."""
    gone = smooth((t - .30) / .70)
    p.body("Hips", 0, 720 * gone * gone); p.move(z=.05 * math.sin(math.pi * min(1, t / .45)) - .74 * gone)
    p.body("Head", -4, 0, 10 * wave(t * 3))
    face(p, 20, 20 - 40 * gone, 12, 20 * gone)
    for side in "LR":
        p.leg(side, 14 * (1 - gone), 24, -8, 3)
        p.arm(side, 10, (138 + 20 * wave(t * 3)) * (1 - gone * .2), 18)


# name: (function, frames at 30 fps)
ANIMATIONS = {"Idle": (idle, 60), "PopUp": (pop_up, 16), "Run": (run, 10), "Trip": (trip, 15), "Laugh": (laugh, 72), "ShakeFist": (shake_fist, 40),
              "FallOver": (fall_over, 42), "HurtFoot": (hurt_foot, 30), "Squeal": (squeal, 14), "Vanish": (vanish, 14)}
LOOPS = ("Idle", "Run", "Laugh", "ShakeFist", "HurtFoot")


def build():
    mesh, rig = build_mesh(), build_rig()
    attach(mesh, rig)
    build_animations(rig, ANIMATIONS)
    return mesh, rig


if __name__ == "__main__":
    reset()
    mesh, rig = build()
    if "--check" in sys.argv:
        check_animations(rig, ANIMATIONS, LOOPS, "check/goblin", target=(0, 0, .33), distance=2.4, yaw=-35)
    rig.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_set(8)
    render("goblin.png", (0, -.02, .32), 2.1, (900, 800), yaw=-22, pitch=8)
    print("triangles", triangles(mesh))
    export([rig, mesh], "characters/goblin.fbx", animated=True)
