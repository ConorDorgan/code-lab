"""Turns a model sent from the game's model workshop into one the game can use. docs/WORKSHOP.md is the whole job.

    python workshop.py                              what's waiting
    python workshop.py <id>                         make it, look at it, and change nothing in the game
    python workshop.py <id> --to items/energy_drink put it in unity/Assets/models
    --most 8000   no more triangles than this
"""
import argparse
import glob
import json
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
INBOX = os.path.join(ROOT, "workshop")
GAME = os.path.join(ROOT, "unity", "Assets", "models")


def waiting():
    for path in sorted(glob.glob(os.path.join(INBOX, "*", "request.json"))):
        with open(path, encoding="utf-8") as f:
            r = json.load(f)
        r["Id"] = os.path.basename(os.path.dirname(path))
        yield r


def show(r):
    goes = f"replaces {r['Replaces']}" if r["Replaces"] else f"new: {r['Kind']}"
    print(f"[{r['State']}] {r['Id']} ({r['Name']}, {r['File']}, {r['Triangles']} triangles), {goes}")
    print("   size {x:.2f} x {y:.2f} x {z:.2f} m".format(**r["Whole"]))
    for line in r["Notes"].splitlines():
        print("   | " + line)


def bring_in(path):
    import bpy
    before = set(bpy.data.objects)
    if path.endswith(".glb"):
        bpy.ops.import_scene.gltf(filepath=path)
    elif path.endswith(".obj"):
        bpy.ops.wm.obj_import(filepath=path)
    else:
        bpy.ops.import_scene.fbx(filepath=path)
    bpy.context.view_layer.update()
    return [o for o in bpy.data.objects if o not in before]


def one_mesh(objects, name):
    """Everything that can be seen, as it stands, in one object with nothing left to work out."""
    import bpy
    from mathutils import Matrix
    seen = bpy.context.evaluated_depsgraph_get()
    made = []
    for o in objects:
        if o.type != "MESH" or o.name.startswith("Icosphere") or not o.data.polygons:   # the importer's bone shape
            continue
        mesh = bpy.data.meshes.new_from_object(o.evaluated_get(seen), preserve_all_data_layers=True, depsgraph=seen)
        mesh.transform(o.matrix_world)
        if o.matrix_world.determinant() < 0:
            mesh.flip_normals()
        copy = bpy.data.objects.new("part", mesh)
        bpy.context.scene.collection.objects.link(copy)
        if mesh.uv_layers:   # or joining would keep them apart
            mesh.uv_layers.active.name = "UVMap"
        made.append(copy)
    for o in objects:
        bpy.data.objects.remove(o)
    assert made, "nothing in it to show"
    bpy.ops.object.select_all(action="DESELECT")
    for o in made:
        o.select_set(True)
    bpy.context.view_layer.objects.active = made[0]
    if len(made) > 1:
        bpy.ops.object.join()
    whole = bpy.context.view_layer.objects.active
    whole.name = whole.data.name = name
    whole.matrix_world = Matrix.Identity(4)
    return whole


def in_blender(r):
    """The request's place, which is for Unity's axes, for Blender's: Unity's (x, y, z) is Blender's (-x, z, -y)."""
    from mathutils import Matrix, Quaternion, Vector
    across = Matrix(((-1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))
    t, at = r["Turned"], r["At"]
    place = Matrix.Translation(Vector((at["x"], at["y"], at["z"]))) @ Quaternion((t["w"], t["x"], t["y"], t["z"])).to_matrix().to_4x4() @ Matrix.Scale(r["Scale"], 4)
    return across.inverted() @ place @ across


def pictures(obj, folder, name):
    """Saves its pictures beside the model, where Unity finds them, and drops everything it wouldn't understand."""
    import bpy
    saved = {}
    for slot in obj.material_slots:
        if not slot.material or not slot.material.use_nodes:
            continue
        for node in slot.material.node_tree.nodes:
            if node.type != "TEX_IMAGE" or not node.image or not node.image.has_data and not node.image.packed_file and not os.path.exists(bpy.path.abspath(node.image.filepath)):
                continue
            image = node.image
            if image.name not in saved:
                plain = re.sub(r"[^a-z0-9]+", "_", os.path.splitext(image.name)[0].lower()).strip("_") or "picture"
                path = os.path.join(folder, f"{name}_{plain}.png")
                image.file_format = "PNG"
                image.save(filepath=path)
                image.filepath = path
                if image.packed_file:
                    image.unpack(method="REMOVE")
                image.source = "FILE"
                saved[image.name] = path
    return list(saved.values())


def picture(obj, path):
    import bpy
    from mathutils import Vector
    pts = [Vector(c) for c in obj.bound_box]
    middle, big = sum(pts, Vector()) / 8, max(obj.dimensions)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.color_type = "TEXTURE"
    scene.render.resolution_x = scene.render.resolution_y = 600
    camera = bpy.data.objects.new("Eye", bpy.data.cameras.new("Eye"))
    scene.collection.objects.link(camera)
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = big * 1.6
    camera.data.clip_start, camera.data.clip_end = big * .01, big * 10
    away = Vector((-.8, -1.5, .7)).normalized()
    camera.location = middle + away * big * 4
    camera.rotation_euler = away.to_track_quat("Z", "Y").to_euler()
    scene.camera = camera
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(camera)


def make(r, to, most):
    import bpy
    from kit import export, reset, triangles
    reset()
    name = os.path.basename(to) if to else r["Id"]
    folder = os.path.dirname(os.path.join(GAME, to)) if to else os.path.join(INBOX, r["Id"], "made")
    assert os.path.isdir(folder) or not to, f"no such folder: {folder}"
    os.makedirs(folder, exist_ok=True)

    # The empties of the model it replaces say where the barrel ends, where hands go and so on.
    marks, parts = [], []
    old = next(iter(glob.glob(os.path.join(GAME, "*", r["Replaces"] + ".fbx"))), None) if r["Replaces"] else None
    if old:
        for o in bring_in(old):
            if o.type == "EMPTY":
                marks.append(o)
            else:
                parts.append(o.name)
                bpy.data.objects.remove(o)
    whole = one_mesh(bring_in(os.path.join(INBOX, r["Id"], r["File"])), "Body" if marks else name)
    whole.data.transform(in_blender(r))
    bpy.context.view_layer.update()
    count = triangles(whole)
    if most and count > most:
        fewer = whole.modifiers.new("Fewer", "DECIMATE")
        fewer.ratio = most / count
        bpy.context.view_layer.objects.active = whole
        bpy.ops.object.modifier_apply(modifier="Fewer")
        count = triangles(whole)
    bpy.context.view_layer.update()

    size, asked = whole.dimensions, r["Whole"]
    print(f"{name}: {size.x:.3f} x {size.z:.3f} x {size.y:.3f} m, {count} triangles, colours {[s.name for s in whole.material_slots]}")
    # Unity measured the turned box, which is never smaller than the model.
    for mine, theirs, side in ((size.x, asked["x"], "wide"), (size.z, asked["y"], "high"), (size.y, asked["z"], "deep")):
        assert mine <= theirs * 1.02 + .002, f"{mine:.3f} m {side}, but the workshop showed {theirs:.3f} m"
    saved = pictures(whole, folder, name)
    picture(whole, os.path.join(INBOX, r["Id"], "made.png"))
    path = os.path.join(folder, name + ".fbx")
    export([whole, *marks], path)
    print("made", path)
    for p in saved:
        print("made", p)
    if marks:
        print("kept the marks", [m.name for m in marks])
    if len(parts) > 1:
        print("the old one had parts of its own, which may have moved:", parts)


if __name__ == "__main__":
    ask = argparse.ArgumentParser()
    ask.add_argument("id", nargs="?")
    ask.add_argument("--to")
    ask.add_argument("--most", type=int, default=0)
    said = ask.parse_args()
    if said.id:
        make(next(r for r in waiting() if r["Id"] == said.id), said.to, said.most)
    else:
        for request in waiting():
            show(request)
