"""Exports the few models the map editor shows, as GLB files for the web."""
import os
import sys

import bpy

import props
from kit import ROOT, reset
from runner import build, build_animations
import dog
import goblin

OUT = os.path.join(ROOT, "..", "editor", "models")
MODELS = [props.hammer, props.hammer_frame, props.fan_body, props.fan_blades, props.storm_cloud, props.lightning_bolt, props.meteor, props.item_box, props.bow, props.arrow, props.pistol, props.sniper, props.rope_spear, props.banana, props.freeze_ray, props.swapper, props.energy_drink, props.giant_fist,
          props.first_aid_kit, props.shield_bubble, props.smoke_bomb, props.balloons, props.air_horn,
          props.flag, props.tree, props.pine,
          props.rocks, props.cloud, props.kennel, lambda: props.crystal_cluster("crystals", "Crystal", 2), lambda: props.crystal_cluster("crystal_pink", "CrystalPink", 5),
          props.mushroom, props.mushrooms, props.stalagmite, props.lantern, props.mine_cart, props.bones, lambda: props.arch("start_arch", "Blue", False), lambda: props.arch("finish_arch", "Red", True)]


def save(name, animated=False):
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), export_format="GLB", export_yup=True, export_apply=not animated,
                              export_texcoords=False, export_animations=animated, export_animation_mode="ACTIONS",
                              export_optimize_animation_size=True)


if __name__ == "__main__":
    # Pass names to export only those, e.g. `python export_editor.py dog kennel`.
    wanted = sys.argv[1:]
    os.makedirs(OUT, exist_ok=True)
    for make in MODELS:
        reset()
        name = make().name
        if not wanted or name in wanted:
            save(name)
    for name, creature in (("dog", dog), ("goblin", goblin)):
        if not wanted or name in wanted:
            reset()
            creature.build()
            save(name, animated=True)
    if not wanted or "runner" in wanted:
        reset()
        _, rig = build("Spiky")
        build_animations(rig)
        save("runner", animated=True)
