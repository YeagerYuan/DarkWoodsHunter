"""Isolate the wrist helper's effect and scan elbow flexion at one-degree intervals."""
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix
from mathutils.bvhtree import BVHTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
from export05 import weights
from studio05 import set_pose

assert bpy.app.background
set_pose('REST')
obj = bpy.data.objects['Arms05_Mesh']
bones = bpy.data.objects['Arms05'].pose.bones
controls = bpy.data.objects['Arms05_CTRL'].pose.bones
rest = np.array([v.co for v in obj.data.vertices])
groups, field = weights(obj)
edges = np.array([e.vertices[:] for e in obj.data.edges])
tris = np.array([t.vertices[:] for t in obj.data.loop_triangles])


def xyz():
    bpy.context.view_layer.update()
    pts = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.vertices
    result = np.empty_like(rest, dtype='f')
    pts.foreach_get('co', result.ravel())
    return result.astype(float)


def moved(name):
    p = bones[name]
    mat = np.array(p.matrix @ p.bone.matrix_local.inverted())
    return rest @ mat[:3, :3].T + mat[:3, 3]


def lengths(points):
    return np.linalg.norm(points[near[:, 0]] - points[near[:, 1]], axis=1)


wrist = np.array(bones['hand_l'].bone.head_local)
radius = np.linalg.norm(rest - wrist, axis=1)
near = edges[(radius[edges] < .05).all(axis=1)]
ref = lengths(rest)
frame = np.array(bones['hand_l'].bone.matrix_local)[:3, :3]
distance = (rest - wrist) @ frame[:, 1]
e0, e1 = near.T
crossing = distance[e0] * distance[e1] < 0.
e0, e1 = e0[crossing], e1[crossing]
blend = distance[e0] / (distance[e0] - distance[e1])


def thickness(points, angle):
    # Same material ring in the bind and posed meshes, viewed in the half-angle frame.
    ring = points[e0] + blend[:, None] * (points[e1] - points[e0])
    half = np.array(Matrix.Rotation(math.radians(angle * .5), 3, 'Z'))
    return np.ptp(ring @ frame @ half[:, 0]) * 1000


initial_thickness = thickness(rest, 0)
print('Wrist neutral section mm', round(initial_thickness, 3))
mix = field[:, groups.index('wrist_helper_l'), None]
print('Wrist edges within 50 mm:', len(near))
for angle in (-80, -70, -60, 60, 75, 80):
    controls['hand_fk.L'].matrix_basis = Matrix.Rotation(math.radians(angle), 4, 'Z')
    pose = xyz()
    # Keep all other influences. Assign the helper share in equal parts to its two endpoints.
    split = (moved('hand_l') + moved('lowerarm_twist_02_l')) / 2
    no_helper = pose + mix * (split - moved('wrist_helper_l'))
    thickness_mm = thickness(pose, angle)
    print('Wrist section mm', angle, round(thickness_mm, 3))
    assert initial_thickness <= thickness_mm < 1.23 * initial_thickness
    before = lengths(no_helper) / ref
    after = lengths(pose) / ref
    print(f'Wrist {angle:+d} deg. Min edge length / bind length: split {min(before):.4f}, helper {min(after):.4f}')
    assert min(after) > min(before)

set_pose('REST')
a, b = [bones[k+'_l'] for k in ('upperarm','lowerarm')]
initial = a.vector.angle(b.vector)
elbow = np.array(b.bone.head_local)
region = np.linalg.norm(rest - elbow, axis=1)
faces = tris[(region[tris] < .17).all(axis=1)]
for angle in range(151):
    controls['forearm_fk.L'].matrix_basis = Matrix.Rotation(math.radians(angle)-initial, 4, 'Z')
    p = xyz()
    actual = math.degrees(a.vector.angle(b.vector))
    assert abs(actual-angle) < .05, (angle, actual)
    tree = BVHTree.FromPolygons(p.tolist(), faces.tolist(), all_triangles=True)
    hits = [(i,j) for i,j in tree.overlap(tree) if i < j and set(faces[i]).isdisjoint(faces[j])]
    assert not hits, (angle, len(hits))
print('PASS 05 WRIST AND ELBOW 0..150 DEGREES, 151 SAMPLES, NO NONADJACENT INTERSECTIONS')
