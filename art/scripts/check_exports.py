"""Re-imports exported files and checks size, skeleton and animations survived."""
import os

import bpy

from kit import MODELS, ROOT, reset, triangles
from runner import ANIMATIONS, game_clips
import clothes
import dog
import goblin

WORN = ("Outfit_", "Face_", "Hair_", "Hat_", "Extra_")
WEB = os.path.join(ROOT, "..", "editor", "models")
TIPS = {"arrow": 0, "pistol": -.335, "sniper": -.87, "rope_spear": -.86, "air_horn": -.285}   # how far forward each one points


def load(path):
    reset()
    if path.endswith(".glb"):
        bpy.ops.import_scene.gltf(filepath=os.path.join(WEB, path))
        for o in [o for o in bpy.data.objects if o.name.startswith("Icosphere")]:   # the importer's bone shape
            bpy.data.objects.remove(o)
    else:
        bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, path))
    bpy.context.view_layer.update()
    return next(o for o in bpy.context.scene.objects if o.type == "MESH" and not o.name.startswith(WORN))


def bounds(o):
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    return [(min(p[i] for p in pts), max(p[i] for p in pts)) for i in range(3)]


def check_clips(clips, file):
    names = {part for a in bpy.data.actions for part in a.name.split("|")}
    assert not set(clips) - names, f"{file}: missing {set(clips) - names}"


def check_weights(mesh, file):
    loose = [v.index for v in mesh.data.vertices if not .99 < sum(g.weight for g in v.groups) < 1.01]
    assert not loose, f"{file}: {len(loose)} vertices have bad weights"


for file in ("characters/dog.fbx", "dog.glb"):
    mesh = load(file)
    x, y, z = bounds(mesh)
    assert .75 < z[1] < .82 and abs(z[0]) < .01, f"{file}: height {z}"
    assert y[0] < -.55 and y[1] < .40, f"{file}: faces the wrong way, {y}"
    assert triangles(mesh) < 2500, f"{file}: {triangles(mesh)} triangles"
    assert "Coat" in [m.name.split(".")[0] for m in mesh.data.materials], f"{file}: no Coat material"
    check_clips(dog.ANIMATIONS, file)
    check_weights(mesh, file)
for file in ("characters/goblin.fbx", "goblin.glb"):
    mesh = load(file)
    x, y, z = bounds(mesh)
    assert .58 < z[1] < .70 and abs(z[0]) < .02 and y[0] < -.20 and y[1] < .18, f"{file}: size {x} {y} {z}"
    check_clips(goblin.ANIMATIONS, file)
    check_weights(mesh, file)
load("runner.glb")
check_clips(ANIMATIONS, "runner.glb")

mesh = load("characters/runner.fbx")
x, y, z = bounds(mesh)
wanted = [f"{kind}_{n}" for kind, names in (("Outfit", clothes.OUTFITS), ("Face", clothes.FACES), ("Hair", clothes.HAIR), ("Hat", clothes.HATS), ("Extra", clothes.EXTRAS)) for n in names]
missing = [n for n in wanted if n not in bpy.data.objects]
assert not missing, f"missing clothes {missing}"
for n in wanted:
    check_weights(bpy.data.objects[n], n)
assert 1.4 < z[1] - z[0] < 1.9, f"runner height {z}"
names = {a.name.split("|")[-1] if "|" in a.name else a.name for a in bpy.data.actions}
found = {n for n in game_clips() if any(n in a.name.split("|") for a in bpy.data.actions)}
assert found == set(game_clips()), f"animations {names}"
check_weights(mesh, "runner.fbx")
count, web = 3, set(f[:-4] for f in os.listdir(WEB)) - {"runner", "dog", "goblin"}
for folder in sorted(os.listdir(MODELS)):
    for file in sorted(os.listdir(os.path.join(MODELS, folder))):
        if folder == "characters":
            continue
        o = load(f"{folder}/{file}")
        x, y, z = bounds(o)
        count += 1
        if file[:-4] in TIPS:
            assert abs(y[0] - TIPS[file[:-4]]) < .02 and y[1] > .05, f"{file}: points the wrong way, {y}"
        if file[:-4] in web:   # the web copy has to match
            web.remove(file[:-4])
            other = bounds(load(file[:-4] + ".glb"))
            assert all(abs(a - b) < .01 for p, q in zip((x, y, z), other) for a, b in zip(p, q)), f"{file}: web copy differs, {other}"
        if folder == "platforms":
            w, l, *h = map(int, file[:-4].split("_")[1].split("x"))
            assert abs(x[1] - x[0] - w) < .15 and abs(y[1] - y[0] - l) < .15, f"{file}: {x} {y}"
            assert abs(z[1]) < .04, f"{file}: top at {z[1]}"
            assert not h or abs(z[0] + h[0]) < .04, f"{file}: bottom at {z[0]}"
assert not web, f"web models with no FBX: {web}"
print(f"OK: {count} models, animations: {sorted(found)}")
