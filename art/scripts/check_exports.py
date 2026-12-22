"""Re-imports exported files and checks size, skeleton and animations survived."""
import os

import bpy

from kit import MODELS, reset
from runner import ANIMATIONS, HAIR


def load(path):
    reset()
    bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, path))
    bpy.context.view_layer.update()
    return next(o for o in bpy.context.scene.objects if o.type == "MESH" and not o.name.startswith("Hair_"))


def bounds(o):
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    return [(min(p[i] for p in pts), max(p[i] for p in pts)) for i in range(3)]


mesh = load("characters/runner.fbx")
x, y, z = bounds(mesh)
missing = [h for h in HAIR if f"Hair_{h}" not in bpy.data.objects]
assert not missing, f"missing hair {missing}"
assert 1.4 < z[1] - z[0] < 1.9, f"runner height {z}"
names = {a.name.split("|")[-1] if "|" in a.name else a.name for a in bpy.data.actions}
found = {n for n in ANIMATIONS if any(n in a.name.split("|") for a in bpy.data.actions)}
assert found == set(ANIMATIONS), f"animations {names}"
loose = [v.index for v in mesh.data.vertices if not .99 < sum(g.weight for g in v.groups) < 1.01]
assert not loose, f"{len(loose)} vertices have bad weights"
count = 1
for folder in sorted(os.listdir(MODELS)):
    for file in sorted(os.listdir(os.path.join(MODELS, folder))):
        if folder == "characters":
            continue
        o = load(f"{folder}/{file}")
        x, y, z = bounds(o)
        count += 1
        if folder == "platforms":
            w, l, *h = map(int, file[:-4].split("_")[1].split("x"))
            assert abs(x[1] - x[0] - w) < .15 and abs(y[1] - y[0] - l) < .15, f"{file}: {x} {y}"
            assert abs(z[1]) < .04, f"{file}: top at {z[1]}"
            assert not h or abs(z[0] + h[0]) < .04, f"{file}: bottom at {z[0]}"
print(f"OK: {count} models, animations: {sorted(found)}")
