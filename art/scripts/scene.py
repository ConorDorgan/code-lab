"""Renders a mock race built from the exported parts, to judge the overall look."""
import math

import bpy
from mathutils import Matrix

from kit import PALETTE, material, render, reset
from props import (arch, chicken_hat, cloud, crown, crumbling_platform, energy_drink, flag, grass_platform, hammer,
                   hammer_frame, item_box, pine, propeller_cap, rocks, sliding_platform, traffic_cone, tree, banana)
from runner import Pose, build, fall, run, shove, stumble


def put(obj, x, y, z, turn=0, scale=1.0):
    obj.location = (x, y, z)
    obj.rotation_euler = (0, 0, math.radians(turn))
    obj.scale = (scale,) * 3
    return obj


def racer(anim, t, x, y, z, turn, shirt, skin, hat=None, hair=None):
    mesh, rig = build(hair)
    for slot, name, colour in (("Shirt", f"Shirt{shirt}", shirt), ("Skin", f"Skin{skin}", skin)):
        PALETTE[name] = colour
        for i, m in enumerate(mesh.data.materials):
            if m.name == slot:
                mesh.data.materials[i] = material(name)
    anim(Pose(rig), t)
    put(rig, x, y, z, turn)
    if hat:
        h = hat()
        h.location = (0, 0, .98)
        bpy.context.view_layer.update()
        h.parent = rig
        h.parent_type = "BONE"
        h.parent_bone = "Head"
        bone = rig.data.bones["Head"]
        h.matrix_parent_inverse = (bone.matrix_local @ Matrix.Translation((0, bone.length, 0))).inverted()


reset()
# The track runs towards the camera (-Y).
put(grass_platform(10, 6), 0, 14, 0); put(arch("start_arch", "Blue", False), 0, 14.5, 0)
put(grass_platform(4, 9), 0, 6.5, 0)
put(hammer_frame(), 0, 6.5, 0)
h = put(hammer(), 0, 6.5, 4); h.rotation_euler = (0, math.radians(38), 0)
put(crumbling_platform(3, 4), 1.0, -2.5, 0)
put(sliding_platform(4, 5), -2.8, -3.6, -.2)
put(grass_platform(6, 6), .3, -10.4, -.3)
put(flag(), 2.6, -9.0, -.3)
put(item_box(), -1.5, -10.6, .1, 20)
put(banana(), 1.7, -11.6, -.3, 30)
put(energy_drink(), -2.9, -3.2, .15, 20, 1.1)
for x, y, z, s, f in [(-8.5, 6, -.8, 1.25, tree), (8.8, 3, -1.2, 1.4, tree), (-7.6, 2.4, -.8, 1.3, pine), (8, -.4, -1.2, 1.2, pine),
                      (-9.6, 3.6, -.8, 1.1, pine), (9.6, 5.4, -1.2, 1.6, pine), (-7.4, 5, -.8, .9, rocks), (7.6, 1.6, -1.2, 1.1, rocks)]:
    put(f(), x, y, z, 40 * x, s)
put(grass_platform(6, 8), -8.4, 4, -.8); put(grass_platform(6, 9), 8.7, 2.5, -1.2)
for x, y, z, s in [(-13, 26, 5, 1.7), (12, 30, 7, 2.2), (0, 40, 10, 2.4), (-9, -4, -5, 1.6), (9, -8, -5, 1.8), (18, 16, 1, 1.5), (-20, 14, 0, 1.8)]:
    put(cloud(), x, y, z, 0, s)

racer(run, .28, .3, -10.6, -.27, 4, "FF5A4F", "F2B48C", crown, "Spiky")
racer(fall, .2, 1.1, -5.6, .95, -6, "3FA7F5", "8D5A3B", propeller_cap)
racer(shove, .45, -.75, 2.9, 0, 72, "FFC93C", "D99A6C", chicken_hat)
racer(stumble, .45, .95, 2.4, .35, 250, "9B5DE5", "F6C9A6", traffic_cone)
racer(run, .75, -2.4, -4.6, -.18, 5, "4FB06A", "5E3B28", hair="Afro")
racer(run, .30, .8, 9.6, 0, 0, "FF7BAC", "F2B48C", hair="Buns")
render("race.png", (0, -3.4, .75), 17.5, (1600, 900), yaw=-24, pitch=17, lens=40, samples=48, sky="9FD8FF")
