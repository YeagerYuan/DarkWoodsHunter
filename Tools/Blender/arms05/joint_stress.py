"""Exercise both joints under mixed motion, axis order and shape extremes."""
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix
from mathutils.bvhtree import BVHTree
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from studio05 import set_pose

assert bpy.app.background
set_pose('REST')
scene = bpy.context.scene
mesh = scene.objects['Arms05_Mesh']
controls = scene.objects['Arms05_CTRL'].pose.bones
bones = scene.objects['Arms05'].data.bones
keys = list(mesh.data.shape_keys.key_blocks)[1:]
rest = np.array([v.co for v in mesh.data.vertices])
tri = np.array([f.vertices[:] for f in mesh.data.loop_triangles])
positions = np.empty_like(rest, dtype='f')
low = np.array([k.slider_min for k in keys])
high = np.array([k.slider_max for k in keys])
initial = math.degrees(bones['upperarm_l'].vector.angle(bones['lowerarm_l'].vector))


def region(joint, radius):
    # Check contiguous local patches of both arms, including contact across the elbow.
    distance = np.minimum.reduce([np.linalg.norm(rest - np.array(bones[joint + s].head_local), axis=1)
                                  for s in ('_l', '_r')])
    faces = tri[(distance[tri] < radius).all(axis=1)]
    ids, inverse = np.unique(faces.ravel(), return_inverse=True)
    polys = inverse.reshape(-1, 3).tolist()

    def collisions():
        tree = BVHTree.FromPolygons(positions[ids].tolist(), polys, all_triangles=True)
        return sum(1 for a, b in tree.overlap(tree) if a < b and set(polys[a]).isdisjoint(polys[b]))

    return collisions


def turn(deg, axis):
    return Matrix.Rotation(math.radians(deg), 4, axis)


elbows, wrists = region('lowerarm', .179), region('hand', .073)
rng = np.random.default_rng(819)
count = 1000
for sample in range(count):
    if sample < 180:
        mix = [np.zeros(len(keys)), high, low][sample % 3]
    else:
        mix = np.where(rng.random(len(keys)) < .5, low, high)
    for key, value in zip(keys, mix):
        key.value = value
    angle = float(rng.choice([150., 149., 147., 145., 144.52, 150., 150., rng.uniform(0., 150.)]))
    twist = float(rng.choice([rng.uniform(-90, 90), 85, -85]))
    shoulder = float(rng.uniform(-85, 85))
    flex = float(rng.choice([rng.uniform(-75., 80.), 75., -70.]))
    side_bend = float(rng.uniform(-20, 20))
    for side, sign in [('.L', 1), ('.R', -1)]:
        controls['upper_arm_fk' + side].matrix_basis = turn(sign * shoulder, 'Y')
        controls['forearm_fk' + side].matrix_basis = turn(angle - initial, 'Z')
        swing = turn(flex, 'Z') @ turn(sign * side_bend, 'X')
        roll = turn(sign * twist, 'Y')
        controls['hand_fk' + side].matrix_basis = swing @ roll if sample % 2 else roll @ swing
    bpy.context.view_layer.update()
    evaluated = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
    evaluated.data.vertices.foreach_get('co', positions.ravel())
    assert np.isfinite(positions).all()
    e, w = elbows(), wrists()
    assert not (e or w), (sample, angle, twist, shoulder, flex, side_bend, e, w)
print('PASS 05 BILATERAL ELBOW AND WRIST', count, 'mixed cases, seed 819')
