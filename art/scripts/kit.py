"""Shared helpers for building the game's models with Blender's Python module."""
import math
import os

import bpy  # must come before bmesh and mathutils
import bmesh
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODELS = os.path.join(ROOT, "models")
PREVIEWS = os.path.join(ROOT, "previews")

# One palette for the whole game, as sRGB hex.
PALETTE = {
    "Skin": "F2B48C", "Shirt": "FF5A4F", "Trim": "FFF4E0", "Shorts": "2F5DA8", "Shoe": "FFFFFF",
    "ShoeAccent": "FFC93C", "Hair": "5B3A29", "Eye": "1E1B26", "White": "FFFFFF", "Mouth": "7A2E35",
    "Grass": "7CCB4B", "GrassDark": "5DAE3C", "Dirt": "B9794A", "DirtDark": "96603B",
    "Stone": "E8C48A", "StoneDark": "C79A5E", "Metal": "C9D2DC", "MetalDark": "6E7B8B",
    "Yellow": "FFC93C", "Red": "F0483E", "Blue": "3FA7F5", "Purple": "9B5DE5", "Pink": "FF7BAC",
    "Orange": "FF8A3D", "Dark": "33363F", "Wood": "C98B55", "Leaf": "4FB06A", "LeafLight": "79CF7F",
    "Ice": "A8E8FF", "Rock": "9AA5B1", "Coat": "B5713C", "CoatDark": "7A4726",
    "Goblin": "4E9F4A", "GoblinDark": "39783A", "Tunic": "8A4FC7",
    "Bubble": "8FD8FF", "Smoke": "D9DEE6", "Storm": "59607A", "StormDark": "3D425A", "Lightning": "FFE66B", "LightningCore": "FFFFFF",
    "Slate": "8F93B5", "SlateLight": "A6AAC9", "SlateDark": "666A90", "SlateDeep": "484B6C", "Moss": "35B59B", "MossDark": "268E7C",
    "Crystal": "4FD8FF", "CrystalPink": "FF6FD0", "Cap": "3FE0B0", "CapLight": "C8FFE9", "Stalk": "E9E2F2", "Lamp": "FFD45E", "Bone": "EFE6D2",
    "Ember": "FF6A2B", "Flame": "FF8A3D", "FlameLight": "FFC93C",
}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30


def material(name):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    srgb = [int(PALETTE[name][i:i + 2], 16) / 255 for i in (0, 2, 4)]
    rgb = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb]
    shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*rgb, 1)
    shader.inputs["Roughness"].default_value = 0.35 if name in ("Metal", "MetalDark", "Eye", "Ice") else 0.7
    if name == "Bubble":   # see-through
        shader.inputs["Alpha"].default_value = .22
        shader.inputs["Roughness"].default_value = .1
        mat.surface_render_method = "BLENDED"
    if name in ("Lightning", "LightningCore", "Ember", "Flame", "FlameLight", "Crystal", "CrystalPink", "Cap", "CapLight", "Lamp"):   # glows
        shader.inputs["Emission Color"].default_value = (*rgb, 1)
        shader.inputs["Emission Strength"].default_value = .6
    mat.diffuse_color = (*rgb, 1)
    return mat


def finish(bm, name, mat, smooth=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    mesh.materials.append(material(mat))
    for p in mesh.polygons:
        p.use_smooth = smooth
    return obj


def tube(name, rings, mat, segments=20, cap=True, power=2.0):
    """Skin a tube over rings of (centre, radius_a, radius_b). Rings face along the path."""
    bm = bmesh.new()
    centres = [Vector(r[0]) for r in rings]
    loops = []
    side = None
    for i, (c, ra, rb) in enumerate(rings):
        d = (centres[min(i + 1, len(rings) - 1)] - centres[max(i - 1, 0)]).normalized()
        if side is None:
            side = Vector((1, 0, 0)) if abs(d.x) < 0.9 else Vector((0, 0, 1))
        a = (side - d * side.dot(d)).normalized()
        side = a  # carry the frame along so curved tubes don't twist
        b = d.cross(a)
        loop = []
        for s in range(segments):
            t = 2 * math.pi * s / segments
            x = math.copysign(abs(math.cos(t)) ** (2 / power), math.cos(t))
            y = math.copysign(abs(math.sin(t)) ** (2 / power), math.sin(t))
            loop.append(bm.verts.new(Vector(c) + a * x * ra + b * y * rb))
        loops.append(loop)
    for l0, l1 in zip(loops, loops[1:]):
        for s in range(segments):
            bm.faces.new((l0[s], l0[(s + 1) % segments], l1[(s + 1) % segments], l1[s]))
    if cap:
        bm.faces.new(loops[0][::-1])
        bm.faces.new(loops[-1])
    return finish(bm, name, mat)


def capsule_rings(a, b, ra, rb, middle=6, steps=4):
    """Rings for a limb from a to b with rounded ends."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    out = []
    for i in range(steps):
        t = (i + 0.35) / steps * math.pi / 2
        out.append((a - d * ra * math.cos(t), ra * math.sin(t), ra * math.sin(t)))
    for i in range(middle + 1):
        t = i / middle
        r = ra + (rb - ra) * t
        out.append((a.lerp(b, t), r, r))
    for i in reversed(range(steps)):
        t = (i + 0.35) / steps * math.pi / 2
        out.append((b + d * rb * math.cos(t), rb * math.sin(t), rb * math.sin(t)))
    return out


def ball(name, centre, radii, mat, segments=24, rings=14, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=1)
    m = Matrix.Translation(centre) @ euler(rot) @ Matrix.Diagonal((*radii, 1))
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return finish(bm, name, mat)


def euler(rot):
    x, y, z = (math.radians(r) for r in rot)
    return Matrix.Rotation(z, 4, "Z") @ Matrix.Rotation(x, 4, "X") @ Matrix.Rotation(y, 4, "Y")


def box(name, centre, size, mat, bevel=0.05, segments=3, rot=(0, 0, 0), taper=1.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        k = taper if v.co.z < 0 else 1
        v.co = Vector((v.co.x * size[0] * k, v.co.y * size[1] * k, v.co.z * size[2]))
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(size) * 0.49),
                        segments=segments, profile=0.5, affect="EDGES")
    bmesh.ops.transform(bm, matrix=Matrix.Translation(centre) @ euler(rot), verts=bm.verts)
    obj = finish(bm, name, mat)
    return weighted_normals(obj)


def cylinder(name, centre, r1, r2, height, mat, segments=24, bevel=0.03, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=r1, radius2=max(r2, 0.001), depth=height)
    if bevel:
        rims = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-5]
        bmesh.ops.bevel(bm, geom=rims, offset=bevel, segments=3, profile=0.5, affect="EDGES")
    bmesh.ops.transform(bm, matrix=Matrix.Translation(centre) @ euler(rot), verts=bm.verts)
    return weighted_normals(finish(bm, name, mat))


def ring(name, centre, major, minor, mat, rot=(0, 0, 0), segments=32, sides=12):
    bm = bmesh.new()
    loops = []
    for i in range(segments):
        a = 2 * math.pi * i / segments
        loops.append([bm.verts.new(((major + minor * math.cos(b)) * math.cos(a),
                                    (major + minor * math.cos(b)) * math.sin(a), minor * math.sin(b)))
                      for b in (2 * math.pi * j / sides for j in range(sides))])
    for i in range(segments):
        for j in range(sides):
            bm.faces.new((loops[i][j], loops[(i + 1) % segments][j],
                          loops[(i + 1) % segments][(j + 1) % sides], loops[i][(j + 1) % sides]))
    bmesh.ops.transform(bm, matrix=Matrix.Translation(centre) @ euler(rot), verts=bm.verts)
    return finish(bm, name, mat)


def extrude(name, points, depth, mat, centre=(0, 0, 0), rot=(0, 0, 0), bevel=0.03):
    """Extrude an XZ outline along Y."""
    bm = bmesh.new()
    front = [bm.verts.new((x, -depth / 2, z)) for x, z in points]
    back = [bm.verts.new((x, depth / 2, z)) for x, z in points]
    n = len(points)
    bm.faces.new(front)
    bm.faces.new(back[::-1])
    for i in range(n):
        bm.faces.new((front[i], back[i], back[(i + 1) % n], front[(i + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=3, profile=0.5, affect="EDGES")
    bmesh.ops.transform(bm, matrix=Matrix.Translation(centre) @ euler(rot), verts=bm.verts)
    return weighted_normals(finish(bm, name, mat))


def weighted_normals(obj):
    mod = obj.modifiers.new("Normals", "WEIGHTED_NORMAL")
    mod.keep_sharp = True
    return obj


def join(objs, name):
    """Apply modifiers and merge parts into one object with its origin at the world origin."""
    deps = bpy.context.evaluated_depsgraph_get()
    for o in objs:
        if o.modifiers:
            mesh = bpy.data.meshes.new_from_object(o.evaluated_get(deps))
            o.modifiers.clear()
            o.data = mesh
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = obj.data.name = name
    return obj


def export(objs, path, animated=False, step=1.0, simplify=0.0):
    """FBX set up so 1 unit is 1 metre and models face +Z in Unity."""
    path = os.path.join(MODELS, path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH", "ARMATURE", "EMPTY"},
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=not animated, add_leaf_bones=False, mesh_smooth_type="FACE",
        bake_anim=animated, bake_anim_use_all_actions=animated, bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=simplify, bake_anim_step=step)


def triangles(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def render(path, target, distance, size=(1000, 750), yaw=-30, pitch=18, lens=55, samples=32, sky="BFE6FF",
           transparent=False):
    """Path-traced preview with a sun and soft sky light."""
    scene = bpy.context.scene
    for o in [o for o in scene.objects if o.type in ("CAMERA", "LIGHT")]:
        bpy.data.objects.remove(o)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    cam.data.lens = lens
    y, p = math.radians(yaw), math.radians(pitch)
    offset = Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * distance
    cam.location = Vector(target) + offset
    cam.rotation_euler = (-offset).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam)
    scene.camera = cam
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 3.2
    sun.data.angle = 0.15
    sun.data.color = (1, 0.95, 0.86)
    sun.rotation_euler = (math.radians(48), 0, math.radians(yaw - 35))
    scene.collection.objects.link(sun)
    world = bpy.data.worlds.get("Sky") or bpy.data.worlds.new("Sky")
    world.use_nodes = True
    c = [(int(sky[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)]
    world.node_tree.nodes["Background"].inputs[0].default_value = (*c, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.85
    scene.world = world
    scene.render.film_transparent = transparent
    scene.render.engine = "CYCLES"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = os.path.join(PREVIEWS, path)
    os.makedirs(os.path.dirname(scene.render.filepath), exist_ok=True)
    bpy.ops.render.render(write_still=True)
