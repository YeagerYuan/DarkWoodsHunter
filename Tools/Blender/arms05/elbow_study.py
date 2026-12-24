"""Isolate elbow deformation. Run once per rig. Does not save any .blend."""
import json
import math
import os
from pathlib import Path

import bpy
from mathutils import Quaternion, Matrix, Vector
from mathutils.bvhtree import BVHTree
import numpy as np

out = Path(os.environ["STUDY05"])
tag = os.environ["MODEL05"]
src = bpy.context.scene
if tag == "MPFB":
    obj, upper, lower = src.objects['Human'], 'upperarm_l', 'lowerarm_l'
elif tag.startswith("04"):
    obj = next(o for o in src.objects if o.get("dwh_arm_studio"))
    upper, lower = 'upperarm.L', 'lowerarm.L'
else:
    obj, upper, lower = src.objects["Arms05_Mesh"], "upperarm_l", "lowerarm_l"
game = obj.find_armature()
for mod in obj.modifiers:
    if mod.type == 'SUBSURF':
        mod.show_viewport = False
    if mod.type == 'CORRECTIVE_SMOOTH' and tag == "04Linear":
        mod.show_viewport = False
    if mod.type == 'ARMATURE' and tag == "04Linear":
        mod.use_deform_preserve_volume = False

bones = game.data.bones
a = bones[upper].matrix_local.to_3x3().col[1]
b = bones[lower].matrix_local.to_3x3().col[1]
origin = bones[lower].head_local
axis = a.cross(b).normalized()
bent = a.angle(b)
joint = game.pose.bones[lower]
if "Arms05_CTRL" in src.objects:
    joint = src.objects["Arms05_CTRL"].pose.bones["forearm_fk.L"]
local_axis = (joint.bone.matrix_local.to_3x3().transposed() @ axis).normalized()
basis = np.array(Matrix((a, axis.cross(a), axis)).transposed())
scale = bones[upper].length
joint.rotation_mode = 'QUATERNION'


def measure(degrees):
    joint.rotation_quaternion = Quaternion(local_axis, math.radians(degrees) - bent)
    bpy.context.view_layer.update()
    check = math.degrees(game.pose.bones[upper].vector.angle(game.pose.bones[lower].vector))
    assert abs(check - degrees) < .01, (check, degrees)
    ob = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = ob.data
    verts = (np.array([v.co for v in mesh.vertices]) - np.array(origin)) @ basis / scale
    tris = np.array([t.vertices[:] for t in mesh.loop_triangles])
    return verts, tris


rest, indices = measure(math.degrees(bent))
radius = np.linalg.norm(rest, axis=1)
radius[abs(rest[:, 2]) > .27] = np.inf  # exclude the torso behind the humerus
faces = indices[(radius[indices] < .63).all(1)]
print("FORMAT", tag, "bones", len(bones), "angle", math.degrees(bent),
      "elbow faces", len(faces), "axis", local_axis)
info = {"initial": math.degrees(bent), "upper_mm": scale * 1000,
        "lower_mm": bones[lower].length * 1000,
        "sample_triangles": len(faces), "intersections": {}}
for angle in (60, 90, 110, 120, 130, 140, 145):
    v, _ = measure(angle)
    tree = BVHTree.FromPolygons(v.tolist(), faces.tolist(), all_triangles=True)
    pairs = [(i, j) for i, j in tree.overlap(tree) if i < j and set(faces[i]).isdisjoint(faces[j])]
    info["intersections"][angle] = len(pairs)
    print('TEST', tag, angle, len(pairs))
    # Retain only the selected surface patch, including for the original whole body.
    selected = indices[(radius[indices] < .88).all(1)]
    ids, remap = np.unique(selected.ravel(), return_inverse=True)
    np.savez_compressed(out / f"{tag}_{angle}.npz",
                        verts=v[ids], faces=remap.reshape(-1, 3).astype(np.int32))
(out / f"{tag}.json").write_text(json.dumps(info, indent=2))
