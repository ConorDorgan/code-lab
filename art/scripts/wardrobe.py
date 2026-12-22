"""Renders runners wearing every hat and face accessory, to check the fit."""
import math

import bpy
from mathutils import Matrix

import props
from kit import render, reset
from runner import Pose, build, idle

reset()
faces = props.GROUPS["face"]
hats = props.GROUPS["hats"]
for i, make in enumerate(hats):
    # Closed hats hide the hair; the crown leaves it showing.
    mesh, rig = build("Spiky" if make is props.crown else None)
    idle(Pose(rig), .2)
    bpy.context.view_layer.update()
    bone = rig.data.bones["Head"]
    for part in [make()] + ([faces[i % 3]()] if i % 2 else []):
        part.location = (0, 0, .98)
        part.parent, part.parent_type, part.parent_bone = rig, "BONE", "Head"
        part.matrix_parent_inverse = (bone.matrix_local @ Matrix.Translation((0, bone.length, 0))).inverted()
    rig.location.x = (i - (len(hats) - 1) / 2) * 1.05
    rig.rotation_euler.z = math.radians(-24)
render("wardrobe.png", (0, 0, 1.1), 15, (1800, 560), yaw=0, pitch=6, lens=58)
