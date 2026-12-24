"""Sample the same left arm pose in each of the three size variants."""
import math
import os
from pathlib import Path
import sys

import bpy
from mathutils import Matrix
import numpy as np

sys.path.insert(0,str(Path(__file__).resolve().parent))
from studio05 import set_pose

assert bpy.app.background
base = Path(os.environ['STUDY05'])
tag = os.environ['TAG']
assert tag in ('source', 'balanced', 'median')
scene = bpy.context.scene
skin = scene.objects['Arms05_Mesh']
set_pose('REST')
forearm = scene.objects['Arms05_CTRL'].pose.bones['forearm_fk.L']
forearm.matrix_basis = Matrix.Rotation(math.radians(12), 4, 'Z')
bpy.context.view_layer.update()
bones = scene.objects['Arms05'].pose.bones
upper, fore, hand = (bones[key + '_l'] for key in ('upperarm', 'lowerarm', 'hand'))
x = upper.vector.normalized()
z = x.cross(fore.vector).normalized()
rotation = Matrix.Rotation(math.radians(-12), 3, 'Z') @ Matrix((x, z.cross(x), z))


def project(points):
    return (np.array(points) - np.array(upper.head)) @ np.array(rotation).T * 1000.


mesh = skin.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
vertices = np.array([p.co for p in mesh.vertices])
faces = np.array([p.vertices[:] for p in mesh.polygons if vertices[p.vertices[0],0] < 0])
ids, remap = np.unique(faces.ravel(), return_inverse=True)
joints = project([upper.head, fore.head, hand.head])
np.savez_compressed(base / (tag + '_size.npz'), v=project(vertices[ids]),
                    f=remap.reshape(-1, 4).astype('i'), joints=joints)
print('SAMPLED', tag, np.linalg.norm(np.diff(joints, axis=0), axis=1))
