"""The guard dog: mesh, skeleton and animations. Kept light, because a whole pack is drawn at once."""
import math
import sys

import bpy
from mathutils import Matrix, Vector

from kit import ball, export, join, render, reset, ring, triangles, tube
from runner import Pose, attach, build_animations, check_animations, flip, rigid, smooth, wave, weigh

# Joint positions in metres. The dog faces -Y and its left side is +X, like the runner.
NECK = Vector((0, -.20, .43))
HEAD = Vector((0, -.31, .555))
JAW = Vector((0, -.35, .475))
TAIL = Vector((0, .25, .41))
LEGS = {"Front": Vector((.115, -.15, .30)), "Back": Vector((.110, .19, .30))}
KNEE_Z, FOOT_Z = .17, .045


def trunk(co):
    t = smooth((.10 - co.y) / .16)
    n = smooth((-.17 - co.y) / .12) * smooth((co.z - .30) / .12)
    return {"Hips": 1 - t, "Chest": t * (1 - n), "Head": t * n}


def build_mesh():
    parts = []

    def add(obj, fn):
        parts.append(weigh(obj, fn))

    # Barrel chest, narrow hips, thick neck.
    add(tube("Body", [((0, y, z), rx, rz) for y, z, rx, rz in [
        (.285, .375, .045, .045), (.265, .37, .105, .100), (.19, .36, .140, .125), (.08, .35, .150, .135), (-.04, .35, .175, .165),
        (-.14, .37, .185, .175), (-.215, .42, .155, .150), (-.27, .48, .130, .120)]], "Coat", 12), trunk)
    add(ball("Belly", (0, -.135, .325), (.130, .120, .150), "Trim", 8, 5), rigid("Chest"))
    add(ring("Collar", (0, -.215, .445), .150, .026, "Red", (52, 0, 0), 14, 5), rigid("Chest"))
    for a in (-60, -20, 20, 60, 100, -100):
        r, tilt = math.radians(a), Matrix.Rotation(math.radians(52), 3, "X")
        d = tilt @ Vector((math.sin(r), -math.cos(r), 0))
        c = Vector((0, -.215, .445))
        add(tube("Spike", [(c + d * .165, .024, .024), (c + d * .222, .003, .003)], "Metal", 6, cap=False), rigid("Chest"))

    H, J = rigid("Head"), rigid("Jaw")
    head = ball("Skull", HEAD, (.185, .160, .165), "Coat", 14, 8)
    for v in head.data.vertices:   # wide jowls, flatter top
        k = 1 + .16 * smooth((HEAD.z + .02 - v.co.z) / .12)
        v.co.x *= k
    add(head, H)
    add(ball("Muzzle", (0, -.455, .520), (.118, .115, .068), "Trim", 12, 7), H)
    add(ball("Nose", (0, -.560, .562), (.048, .032, .034), "Eye", 8, 6), H)
    # Underbite: the jaw sticks out past the muzzle, with two big fangs outside the lip.
    add(ball("JawMesh", (0, -.460, .448), (.126, .135, .042), "Trim", 12, 6), J)
    add(ball("Mouth", (0, -.450, .470), (.104, .108, .028), "Mouth", 10, 5), J)
    add(tube("Tongue", [((.030, y, z), w, .010) for y, z, w in [
        (-.40, .496, .035), (-.52, .500, .040), (-.597, .487, .042), (-.622, .445, .040), (-.624, .405, .022)]], "Pink", 6), J)
    for s in (1, -1):
        add(tube("Fang", [((s * .083, -.533, .462), .021, .021), ((s * .085, -.545, .505), .017, .017), ((s * .080, -.546, .548), .002, .002)],
                 "White", 6, cap=False), J)
        add(ball("EyeWhite", (s * .075, -.438, .615), (.052, .032, .056), "White", 10, 6, (0, 0, s * 18)), H)
        add(ball("Pupil", (s * .066, -.466, .607), (.020, .012, .026), "Eye", 8, 5, (0, 0, s * 18)), H)
        add(tube("Brow", [(Vector((s * .020, -.476, .640)), .013, .016), (Vector((s * .078, -.476, .668)), .018, .022),
                          (Vector((s * .135, -.440, .688)), .010, .012)], "Eye", 6), rigid(f"Brow.{'L' if s > 0 else 'R'}"))
        # Ears stand up, then flop over at the tip.
        add(tube("Ear", [((s * x, y, z), a, b) for x, y, z, a, b in [
            (.105, -.270, .665, .050, .028), (.150, -.265, .735, .054, .026), (.200, -.275, .765, .046, .022), (.248, -.290, .735, .030, .016),
            (.262, -.298, .700, .006, .006)]], "CoatDark", 6), rigid(f"Ear.{'L' if s > 0 else 'R'}"))
        for end, hip in LEGS.items():
            side = "L" if s > 0 else "R"
            x, y = s * hip.x, hip.y
            thick = 1.0 if end == "Front" else 1.12
            upper, lower = f"{end}Upper.{side}", f"{end}Lower.{side}"

            def leg(co, upper=upper, lower=lower):
                t = smooth((KNEE_Z - co.z) / .07 + .5)
                return {upper: 1 - t, lower: t}

            add(tube("Leg", [((x, y, z), r, r) for z, r in [
                (.375, .030 * thick), (.35, .066 * thick), (.28, .072 * thick), (.205, .057), (.17, .052), (.13, .049), (.05, .050)]], "Coat", 8), leg)
            paw = ball("Paw", (x, y - .022, .040), (.066, .082, .046), "Trim", 8, 5)
            for v in paw.data.vertices:
                v.co.z = max(v.co.z, .004)
            add(paw, rigid(f"{end}Foot.{side}"))

    def tail(co):
        t = smooth((co.z - .50) / .06)
        return {"Tail": 1 - t, "TailTip": t}
    add(tube("TailMesh", [((0, y, z), r, r) for y, z, r in [
        (.22, .395, .042), (.29, .430, .040), (.335, .495, .034), (.350, .570, .026), (.335, .625, .006)]], "Coat", 8), tail)
    return join(parts, "Dog")


def build_rig():
    data = bpy.data.armatures.new("DogRig")
    rig = bpy.data.objects.new("DogRig", data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, head, tail, parent=None):
        b = data.edit_bones.new(name)
        b.head, b.tail = head, tail
        if parent:
            b.parent = data.edit_bones[parent]

    bone("Hips", (0, .20, .37), (0, .04, .37))
    bone("Chest", (0, .04, .37), NECK, "Hips")
    bone("Head", NECK, (0, -.36, .70), "Chest")
    bone("Jaw", JAW, (0, -.58, .45), "Head")
    bone("Tail", TAIL, (0, .34, .53), "Hips")
    bone("TailTip", (0, .34, .53), (0, .34, .63), "Tail")
    for side, m in (("L", lambda v: Vector(v)), ("R", flip)):
        bone(f"Ear.{side}", m(Vector((.10, -.27, .665))), m(Vector((.17, -.27, .76))), "Head")
        bone(f"Brow.{side}", m(Vector((.078, -.44, .665))), m(Vector((.078, -.44, .72))), "Head")
        for end, hip in LEGS.items():
            knee = Vector((hip.x, hip.y, KNEE_Z))
            bone(f"{end}Upper.{side}", m(hip), m(knee), "Chest" if end == "Front" else "Hips")
            bone(f"{end}Lower.{side}", m(knee), m(Vector((hip.x, hip.y, FOOT_Z))), f"{end}Upper.{side}")
            bone(f"{end}Foot.{side}", m(Vector((hip.x, hip.y, FOOT_Z))), m(Vector((hip.x, hip.y - .08, .03))), f"{end}Lower.{side}")
    bpy.ops.object.mode_set(mode="OBJECT")
    for p in rig.pose.bones:
        p.rotation_mode = "QUATERNION"
    return rig


# On all fours, Pose.body's lean tips the nose down, and lifts the tail. Pose.move shifts the whole dog.

def leg(p, end, side, swing=0, knee=0, out=0, paw=0):
    """swing is forwards, knee folds the paw back, paw tips the toes down."""
    s = 1 if side == "L" else -1
    R = Matrix.Rotation
    p.turn(f"{end}Upper.{side}", R(math.radians(-swing), 3, "X") @ R(math.radians(-s * out), 3, "Y"))
    p.turn(f"{end}Lower.{side}", R(math.radians(knee), 3, "X"))
    p.turn(f"{end}Foot.{side}", R(math.radians(paw), 3, "X"))


def face(p, jaw=0, ears=0, flop=0, brows=0):
    """jaw opens the mouth, ears folds them back, flop tips them sideways, brows turns a glare into worry."""
    p.body("Jaw", jaw)
    for s, side in ((1, "L"), (-1, "R")):
        p.body(f"Ear.{side}", -ears, 0, s * flop)
        p.body(f"Brow.{side}", 0, 0, s * brows)


def stand(p, down=0.0, swing=0.0):
    """Bend all four legs so the paws stay put while the body drops by `down` metres."""
    bend = math.degrees(math.acos(max(-1, min(1, 1 - down / (LEGS["Front"].z - FOOT_Z)))))
    for side in "LR":
        for end in LEGS:
            leg(p, end, side, bend + swing, 2 * bend, 0, -bend - swing)


def idle(p, t):
    """Panting and glaring, with a slow wag."""
    pant = wave(t * 6)
    p.move(z=-.012 + .006 * wave(t))
    stand(p, .012 - .006 * wave(t))
    p.body("Chest", 1.5 * wave(t)); p.body("Head", 3 + 2 * wave(t, .1), 9 * wave(t, .2), 5 * wave(t, .3))
    face(p, 13 + 5 * pant, 0, 4 * wave(t * 2))
    p.body("Tail", 0, 0, 16 * wave(t * 2)); p.body("TailTip", 0, 0, 18 * wave(t * 2, -.12))


def run(p, t):
    """A bounding gallop: back legs drive, front legs reach."""
    reach = wave(t)
    p.move(z=.035 * wave(t, .12) + .035)
    p.body("Hips", -8 * wave(t, .18)); p.body("Chest", 12 * wave(t, .30)); p.body("Head", -6 * wave(t, .20) + 4)
    face(p, 24 + 8 * reach, 30 + 22 * wave(t, .4), 6)
    for side, lag in (("L", 0), ("R", -.07)):
        f, b = wave(t, lag), wave(t, lag + .5)
        leg(p, "Front", side, 58 * f, 12 + 52 * max(0, wave(t, lag + .25)))
        leg(p, "Back", side, 10 + 56 * b, 12 + 60 * max(0, wave(t, lag + .75)))
    p.body("Tail", -28 + 14 * wave(t, .1)); p.body("TailTip", -16 + 18 * wave(t, -.05))


def lunge(p, t):
    """Crouch, spring with the mouth wide open, snap shut, land."""
    wind = smooth(t / .25) * (1 - smooth((t - .25) / .12))
    leap = smooth((t - .25) / .15) * (1 - smooth((t - .62) / .25))
    bite = smooth((t - .22) / .16) * (1 - smooth((t - .50) / .06))
    p.move(y=.07 * wind - .16 * leap, z=-.045 * wind + .11 * leap)
    p.body("Hips", 4 * wind - 24 * leap); p.body("Chest", 6 * wind - 4 * leap); p.body("Head", -8 * wind + 12 * leap)
    face(p, 8 + 46 * bite, 35 * wind + 25 * leap)
    stand(p, .075 * wind + .004)
    if leap > .001:
        crouch = math.degrees(math.acos(1 - (.075 * wind + .004) / .255))
        for side in "LR":
            leg(p, "Front", side, crouch + 62 * leap, 2 * crouch + 22 * leap, 7 * leap)
            leg(p, "Back", side, crouch - 38 * leap, 2 * crouch + 26 * leap)
    p.body("Tail", 12 * wind - 30 * leap); p.body("TailTip", -20 * leap)


def bark(p, t):
    """Two barks, each one kicking the front half off the ground."""
    b = abs(math.sin(2 * math.pi * t)) ** 1.6 * (1 if t < .5 else .8)
    p.body("Hips", -9 * b); p.move(z=.012 * b, y=.02 * b)
    p.body("Chest", -4 * b); p.body("Head", -16 * b)
    face(p, 6 + 42 * b, 26 * b, -8 * b)
    for side in "LR":
        leg(p, "Front", side, 14 * b, 16 * b, 5 * b, 10 * b)
        leg(p, "Back", side, -9 * b, 0, 0, 18 * b)
    p.body("Tail", 14 * b); p.body("TailTip", 10 * b)


def scared(p, t):
    """Cowering and shaking, tail tucked under, looking up."""
    shake = wave(t * 8)
    p.move(x=.006 * shake, y=.02, z=-.077)
    p.body("Hips", -4, 0, 1.2 * shake); p.body("Chest", 12); p.body("Head", 6 + 3 * wave(t), 14 * wave(t, .1), 4 * shake)
    face(p, 5 + 5 * abs(shake), 62, 26, 55)
    for side in "LR":
        leg(p, "Front", side, 58, 100, 4, -50)
        leg(p, "Back", side, 48, 96, 4, -44)
    p.body("Tail", -135); p.body("TailTip", -60 + 6 * shake)


# name: (function, frames at 30 fps)
ANIMATIONS = {"Idle": (idle, 60), "Run": (run, 13), "Lunge": (lunge, 18), "Bark": (bark, 20), "Scared": (scared, 40)}
LOOPS = ("Idle", "Run", "Scared")


def build():
    mesh, rig = build_mesh(), build_rig()
    attach(mesh, rig)
    build_animations(rig, ANIMATIONS)
    return mesh, rig


if __name__ == "__main__":
    reset()
    mesh, rig = build()
    if "--check" in sys.argv:
        check_animations(rig, ANIMATIONS, LOOPS, "check/dog", target=(0, -.05, .40), distance=3.3)
    rig.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_set(8)
    render("dog.png", (0, -.08, .38), 2.5, (900, 800), yaw=-35, pitch=10)
    print("triangles", triangles(mesh))
    export([rig, mesh], "characters/dog.fbx", animated=True)
