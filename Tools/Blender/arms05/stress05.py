"""Exercise crossed joint motions and cosmetic limits without modifying the saved master."""
from itertools import product
import json
import math
import os
from pathlib import Path

import bpy
from mathutils import Euler, Matrix
from mathutils.bvhtree import BVHTree
import numpy as np

assert bpy.app.background
scene = bpy.context.scene
ns = {}
exec(compile(bpy.data.texts['05 · 双臂面板.py'].as_string(), 'studio05.py', 'exec'), ns)
set_pose = ns['set_pose']
obj = scene.objects['Arms05_Mesh']
control = scene.objects['Arms05_CTRL'].pose.bones
keys = list(obj.data.shape_keys.key_blocks)[1:]
tri = np.array([t.vertices[:] for t in obj.data.loop_triangles])
polys = tri.tolist()
v = np.zeros((len(obj.data.vertices), 3), dtype='f')
record = {'motion_cases': 0, 'shape_cases': 0, 'issues': [], 'seed': 507}
record['limits'] = {k.name: [k.slider_min, k.slider_max] for k in keys}


def inspect(group, name, args):
    bpy.context.view_layer.update()
    mesh = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    assert len(mesh.vertices) == len(v)
    mesh.vertices.foreach_get('co', v.ravel())
    assert np.isfinite(v).all()
    tree = BVHTree.FromPolygons(v.tolist(), polys, all_triangles=True)
    hits = [(i, j) for i, j in tree.overlap(tree) if i < j and set(tri[i]).isdisjoint(tri[j])]
    record[group + '_cases'] += 1
    if hits:
        problem = dict(group=group, pose=name, setting=args, pairs=len(hits), examples=hits[:3])
        print('Issue', problem, flush=True)
        record['issues'].append(problem)


for name in ('REST', 'PINCH', 'FIST'):
    set_pose(name)
    for flex, twist, angle in product([0, 85, 117, 132], [-85, 0, 85], [-45, 0, 45]):
        for side, sign in [('.L', 1), ('.R', -1)]:
            control['forearm_fk' + side].matrix_basis = Matrix.Rotation(math.radians(flex), 4, 'Z')
            rot = Euler((0, sign * math.radians(twist), math.radians(angle)), 'YZX')
            control['hand_fk' + side].matrix_basis = rot.to_matrix().to_4x4()
        inspect('motion', name, [flex, twist, angle])
print('Motion tests', record['motion_cases'], flush=True)
rng = np.random.default_rng(record['seed'])
low = np.array([k.slider_min for k in keys])
high = np.array([k.slider_max for k in keys])
for name in ns['POSES']:
    set_pose(name)
    cases = [low, high, *np.diag(low), *np.diag(high)]
    cases.extend(np.where(rng.random(len(keys)) < .5, low, high) for _ in range(20))
    for row in cases:
        for key, value in zip(keys, row):
            key.value = value
        inspect('shape', name, row.tolist())
    print('Shape tests', name, record['shape_cases'], flush=True)
if 'STRESS05' in os.environ:
    Path(os.environ['STRESS05']).write_text(json.dumps(record, indent=2, ensure_ascii=False))
assert not record['issues'], len(record['issues'])
print('PASS 05 COMBINATIONS')
