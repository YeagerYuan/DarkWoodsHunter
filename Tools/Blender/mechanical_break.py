"""Blender -b --factory-startup -P Tools/Blender/mechanical_break.py
Rebuild the editable breakup study and Unity's local rigid tracks. No mesh export.
"""
import json
import math
import re
import struct
from pathlib import Path

import bpy
import bmesh
from mathutils import Matrix, Quaternion, Vector

ROOT = Path(__file__).resolve().parents[2]
GAME = ROOT / "Assets/DarkWoods/Game"
OUT = ROOT / "Logs/Memory122803"
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 24
scene.frame_start, scene.frame_end = 1, 51
axes = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))


def pose(data):
    x, y, z, qx, qy, qz, qw, *scale = data
    return Matrix.LocRotScale(Vector((x, -z, y)), Quaternion((qw, qx, -qz, qy)),
                               Vector((scale[0], scale[2], scale[1]) if scale else (1, 1, 1)))


def binary(name):
    """Rebuild the first pose using the same parent order as MarineRig and DeviceImporter."""
    rig = name.startswith("MR")
    objs = {}
    matrices = []
    with (GAME / "Resources" / name).open("rb") as f:
        def read(fmt):
            fmt = "<" + fmt
            return struct.unpack(fmt, f.read(struct.calcsize(fmt)))

        magic, count, frames = read("III")
        assert magic == (0x52494731 if rig else 0x31505744)
        if not rig:
            read("I")
        for _ in range(count):
            if rig:
                parent, = read("i")
            part = f.read(read("B")[0]).decode()
            if not rig:
                parent, _, frames = read("i?i")
            stride = 7 if rig else 10
            matrix = pose(read(f"{stride}f"))
            f.seek((frames - 1) * stride * 4, 1)
            if parent >= 0:
                matrix = matrices[parent] @ matrix
            matrices.append(matrix)
            n, *indices = read("ii" if rig else "iii")
            block = 28 if rig else 32
            vertices = [(x, -z, y) for x, y, z in struct.iter_unpack(
                "<3f16x" if rig else "<3f20x", f.read(n * block))]
            faces = [(a, c, b) for a, b, c in struct.iter_unpack("<3I", f.read(sum(indices) * 4))]
            mesh = bpy.data.meshes.new(part)
            mesh.from_pydata(vertices, [], faces)
            obj = bpy.data.objects.new(part, mesh)
            scene.collection.objects.link(obj)
            obj.matrix_world = matrix
            objs[part] = obj
    return objs


def bike():
    # The three bike data assets reference the same primitive assembly.
    src = (GAME / "Prefabs/SharedBike.prefab").read_text(encoding="utf-8-sig")
    chunks = re.split(r"--- !u!\d+ &", src)[1:]
    parts = {c.splitlines()[0]: c for c in chunks}
    output = {}
    for body in chunks:
        if not body.splitlines()[1].startswith("MeshFilter:"):
            continue
        game = parts[re.search(r"m_GameObject: {fileID: (\d+)", body)[1]]
        tr = parts[re.search(r"component: {fileID: (\d+)", game)[1]]
        name = re.search(r"m_Name: (.+)", game)[1]
        if name.startswith('"'):
            name = json.loads(name)
        if name == "头部弱点":
            continue
        def values(key):
            line = re.search(key + r": {(.+)}", tr)[1]
            return [float(x.split(": ")[1]) for x in line.split(", ")]
        m = Matrix.Identity(4)
        group = "Basket" if name == "前车筐" else "Body"
        while True:
            m = pose(values("m_LocalPosition") + values("m_LocalRotation") + values("m_LocalScale")) @ m
            if "m_Father: {fileID: 0}" in tr:
                break
            tr = parts[re.search(r"m_Father: {fileID: (\d+)", tr)[1]]
            parent = parts[re.search(r"m_GameObject: {fileID: (\d+)", tr)[1]]
            if "m_Name: Wheel" in parent:
                group = re.search("m_Name: (Wheel.+)", parent)[1]
        if "fileID: 10206" in body:
            bpy.ops.mesh.primitive_cylinder_add(radius=.5, depth=2)
        else:
            bpy.ops.mesh.primitive_cube_add(size=1)
        obj = bpy.context.object
        obj.name, obj.matrix_world = name, m
        output[obj.name] = obj
        obj["group"] = group
    return output


def fbx(path):
    bpy.ops.import_scene.fbx(filepath=str(GAME / "Art" / (path + ".fbx")))
    return {o.name: o for o in bpy.context.selected_objects if o.type == "MESH"}


# Translation impulse (m/s), tumbling axis in degrees/s and release delay in frames.
# A single launch direction would hide the difference between the paired fins, brakes,
# cast turret plates, and the four sequentially unlocking petals.
studies = {
    "Bike": (bike, {
        "Body": ((.44, 1.18, -.23), (-65, 52, 174), 0),
        "WheelFront": ((1.86, 2.72, 1.32), (-817, 77, 190), 0),
        "WheelRear": ((-1.45, 2.1, -1.62), (637, -58, -113), 2),
        "Basket": ((-.91, 3.11, .96), (330, -337, 144), 1)}),
    "Ray": (lambda: binary("MR02.bytes"), {
        "Body": ((.12, .62, -.68), (-105, -24, 83), 0),
        "Port": ((-2.61, 1.61, -.45), (98, -164, -373), 0),
        "Starboard": ((2.74, 2.08, .34), (-67, 116, 284), 1),
        "Caudal": ((-.36, .4, -1.93), (-306, -131, 45), 2)}),
    "Mill": (lambda: fbx("P15/PowerMill"), {
        "Base": ((0, 0, 0), (0, 0, 0), 0),
        "Rotor": ((-.72, 2.29, -.45), (-116, 205, 55), 2),
        "Hatch": ((-.35, 1.32, 2.33), (361, 20, -45), 0),
        **{f"Gate{i}{side}": ((s * (2.3 + i * .22), 2 + i * .44, 1.7 * (1 - i * 2)),
                                (473, s * 237, -325), i)
           for i in (0, 1) for side, s in (("A", -1), ("B", 1))}}),
    "Rat": (lambda: fbx("GroundDrones/Rat"), {
        "Body": ((.25, 1.94, -.67), (392, 58, 188), 0),
        "Drive": ((-1.36, 2.45, -.59), (-705, 241, -118), 0),
        "Steer": ((1.62, 1.67, .84), (605, -245, 93), 1)}),
    "Sweeper": (lambda: fbx("GroundDrones/Sweeper"), {
        "Body": ((.36, 1.92, .2), (-235, 313, 154), 0),
        "BrushL": ((-1.83, 1.81, .81), (135, -910, -144), 1),
        "BrushR": ((1.72, 2.24, .99), (-150, 810, 131), 0)}),
    "Pod": (lambda: binary("Devices/Pod.dwprop"), {
        "Keel": ((-.16, -.11, -.29), (-47, 11, 31), 0),
        "Crown": ((.54, 3.7, .61), (192, 434, 135), 0),
        **{f"Petal{i}": ((x * 2.65, 2.64 + .15 * i, z * 2.65), (z * 329, 140, x * -368), i % 2)
           for i, (x, z) in enumerate(((-1, 1), (-1, -1), (1, -1), (1, 1)))},
        "Latch0": ((-.86, 3.27, 3.12), (610, -170, 207), 0),
        "Latch2": ((.78, 3.56, -3.17), (-455, 221, 106), 0)})}


def group_for(model, name, obj):
    if model == "Bike":
        return obj["group"]
    if model == "Ray":
        return next((k for k in ("Starboard", "Port", "Caudal") if name.startswith(k)), "Body")
    if model == "Mill" and (name.startswith("Lens") or name == "Signal"):
        return "Rotor"
    return name if name in studies[model][1] else "Body"


tracks = []
for idx, (name, (load, spec)) in enumerate(studies.items()):
    objs = load()
    bpy.context.view_layer.update()
    location = Vector((idx * 7, 0, dict(Ray=3, Pod=1.2, Rat=.13, Sweeper=.1).get(name, 0)))
    collection = bpy.data.collections.new(name)
    scene.collection.children.link(collection)
    for group, (velocity, spin, delay) in spec.items():
        members = [o for k, o in objs.items() if group_for(name, k, o) == group]
        assert members, (name, group, list(objs))
        bounds = [o.matrix_world @ Vector(v) for o in members for v in o.bound_box]
        mid = Vector((min(v) + max(v)) / 2 for v in zip(*bounds))
        origin = mid + location
        pivot = bpy.data.objects.new(name + "." + group, None)
        collection.objects.link(pivot)
        pivot.empty_display_size = .075
        pivot.rotation_mode = 'QUATERNION'
        for o in members:
            matrix = o.matrix_world.copy()
            # Neutral, self-contained motion study. The game reuses its live
            # materials and geometry, including per-instance paint overrides.
            mat = bpy.data.materials.get(group) or bpy.data.materials.new(group)
            mat.diffuse_color = ((.19, .29, .31, 1) if group in ("Body", "Base", "Keel", "Rotor")
                                 else (.68, .39, .12, 1))
            o.data.materials.clear()
            o.data.materials.append(mat)
            if name in ("Ray", "Pod"):
                bm = bmesh.new()
                bm.from_mesh(o.data)
                bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.000001)
                bmesh.ops.dissolve_degenerate(bm, edges=list(bm.edges), dist=.000001)
                bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
                bm.to_mesh(o.data)
                bm.free()
            if name == "Bike":
                o.data.transform(Matrix.Diagonal((*matrix.to_scale(), 1)))
                matrix = Matrix.LocRotScale(matrix.translation, matrix.to_quaternion(), Vector((1, 1, 1)))
            o.parent = pivot
            matrix.translation -= mid
            o.matrix_local = matrix
            for old in list(o.users_collection):
                old.objects.unlink(o)
            collection.objects.link(o)
        axis = axes @ Vector(spin)
        impulse = axes @ Vector(velocity)
        angle = math.radians(axis.length)
        # Recoil, release and free rotation. Unity takes over at frame 9 for
        # local ground contact, using the final derivative of the Blender curves.
        for f in range(51):
            t = max(0, f - delay) / 24
            turn = t - .047 * (1 - math.exp(-t * 21))
            pivot.rotation_quaternion = Quaternion(axis.normalized(), angle * turn) if angle else Quaternion()
            delta = impulse * t
            if angle:
                delta.z -= 4.905 * t * t
            if f > 8:
                delta.z = max(delta.z, -origin.z + .1)
            pivot.location = origin + delta
            pivot.scale = (min(1, max(0, (50 - f) / 9)),) * 3
            for channel in ("location", "rotation_quaternion", "scale"):
                pivot.keyframe_insert(channel, frame=1 + f)
        pivot["start"] = tuple(origin)
        tracks.append(pivot.name)
    print("STUDY", name, len(objs), "meshes,", len(spec), "tracks")

scene.frame_set(1)
for mat in list(bpy.data.materials):
    if not mat.users:
        bpy.data.materials.remove(mat)
source = OUT / "MechanicalBreak.blend"
bpy.ops.wm.save_as_mainfile(filepath=str(source), compress=True)
bpy.ops.wm.open_mainfile(filepath=str(source))
scene = bpy.context.scene
data = bytearray(struct.pack("<4siii", b"BRK1", len(tracks), 9, scene.render.fps))
for key in tracks:
    pivot = bpy.data.objects[key]
    assert pivot.children
    data.extend(struct.pack("B", len(key)) + key.encode())
    for frame in range(1, 10):
        scene.frame_set(frame)
        x, y, z = pivot.location - Vector(pivot["start"])
        q = pivot.rotation_quaternion
        assert abs(q.magnitude - 1) < 1e-4 and all(math.isfinite(v) for v in (x, y, z, *q))
        if frame == 1:
            assert abs(x) + abs(y) + abs(z) < .0001
        data.extend(struct.pack("<7f", x, z, -y, q.x, q.z, -q.y, q.w))
(GAME / "Resources/MechanicalBreak.bytes").write_bytes(data)
print("REOPEN PASS", len(tracks), "tracks", len(data), "bytes")
