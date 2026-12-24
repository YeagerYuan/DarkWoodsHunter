"""Test Unity BakeMesh triangles without relying on the Blender scene's own geometry."""
import os
from pathlib import Path

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

assert bpy.app.background
folder = Path(os.environ['UNITY_FIXTURE05'])
names = np.load(os.environ['POSE_DATA05'])['poses']
faces = np.fromfile(folder / 'Triangles.bin', dtype='<i4').reshape(-1, 3)
assert len(faces) == 35372 and len(np.unique(faces)) == 17758
for prefix in ('Mesh', 'Clip'):
    if prefix == 'Clip' and not (folder / 'Assets/BakeProbe05.fbx').exists():
        continue
    results = []
    for i, name in enumerate(names):
        v = np.fromfile(folder / f'{prefix}_{i:02d}.bin', dtype='<f4').reshape(-1, 3)
        assert len(v) == 17758 and np.isfinite(v).all()
        tree = BVHTree.FromPolygons(v.tolist(), faces.tolist(), all_triangles=True)
        hits = [(a, b) for a, b in tree.overlap(tree) if a < b and set(faces[a]).isdisjoint(faces[b])]
        print('Unity surface', prefix, name, 'overlaps', len(hits))
        results.append(len(hits))
    assert not sum(results) and len(results) == 12
    print('PASS 05 UNITY SURFACES', prefix)
