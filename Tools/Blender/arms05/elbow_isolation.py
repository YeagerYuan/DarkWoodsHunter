"""Isolate the old weight field, using the same bones, geometry and constraints as final 05."""
from pathlib import Path
import os
import json
import runpy
import tempfile

import bpy
import numpy as np

assert bpy.app.background
arm = bpy.context.scene.objects['Arms05']
skin = bpy.context.scene.objects['Arms05_Mesh']
center = np.array(arm.data.bones['lowerarm_l'].head_local)
rest = np.array([v.co for v in skin.data.vertices])
samples = np.flatnonzero(np.linalg.norm(rest - center, axis=1) <= .178)
path = Path(os.environ['EARLY_WEIGHTS05'])
if os.getenv('SAVE_EARLY05'):
    # Archive only the relevant vertex indices and weights. No dependency on the draft rig.
    groups = list(skin.vertex_groups.keys())
    table = np.zeros((len(samples), len(groups)), dtype='f')
    for j, i in enumerate(samples):
        for item in skin.data.vertices[i].groups:
            table[j, item.group] = item.weight
    used = np.flatnonzero(table.max(0) > 0.)
    names = [groups[n] for n in used]
    np.savez_compressed(path, verts=rest[samples], ids=samples, weights=table[:, used], names=names)
    print('ARCHIVED', len(samples), names)
else:
    with np.load(path) as data:
        assert np.array_equal(samples, data['ids'])
        assert np.max(abs(rest[samples] - data['verts'])) < 1e-7
        if bpy.context.mode != 'OBJECT':
            bpy.ops.object.mode_set(mode='OBJECT')
        for group in skin.vertex_groups:
            group.remove(samples.tolist())
        for name, weights in zip(data['names'].tolist(), data['weights'].T):
            group = skin.vertex_groups[name]
            for i, value in zip(samples, weights):
                if value > 0.:
                    group.add([int(i)], float(value), 'REPLACE')
    bpy.context.view_layer.update()
    folder = path.parent
    reference = json.loads((folder / 'Early.json').read_text())
    with tempfile.TemporaryDirectory() as tmp:
        os.environ['STUDY05'], os.environ['MODEL05'] = tmp, 'Mixed'
        state = runpy.run_path(str(Path(__file__).with_name('elbow_study.py')))
        result = json.loads((Path(tmp) / 'Mixed.json').read_text())
        print('Isolated comparison', len(samples), result, flush=True)
        assert reference['intersections'] == result['intersections']
        ids = state['ids']
        inner = np.isin(ids, state['faces'])
        for angle in result['intersections']:
            with (np.load(folder / f'Early_{angle}.npz') as old,
                  np.load(Path(tmp) / f'Mixed_{angle}.npz') as mixed):
                assert np.array_equal(old['faces'], mixed['faces'])
                delta = (old['verts'][inner] - mixed['verts'][inner]) * result['upper_mm']
                maximum = np.max(np.linalg.norm(delta, axis=1))
                print('Maximum difference from draft', angle, round(maximum, 6), 'mm')
                assert maximum < .002, maximum
        print('PASS 05 EARLY WEIGHTS ONLY')
