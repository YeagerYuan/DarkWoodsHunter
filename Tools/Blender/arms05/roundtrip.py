"""Read the exported FBX into a clean scene and compare with the Blender master."""
import json
import os
from pathlib import Path

import bpy
import numpy as np
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree


def compare_poses(game, obj, groups, weights, vertices, order):
    """Replay baked matrices on the serialized triangles. No Rigify or modifiers."""
    capture = np.load(os.environ['POSE_DATA05'])
    slots = [capture['names'].tolist().index(n) for n in groups]
    bind = np.array([game.matrix_world @ game.data.bones[n].matrix_local for n in groups])
    inverse = np.linalg.inv(bind)
    tri = np.array([tuple(t.vertices) for t in obj.data.loop_triangles])
    rows, columns = np.where(weights > 0)
    influence = weights[rows, columns, None]
    source = np.column_stack((vertices, np.ones(len(order))))[rows]
    for key in capture['poses'].tolist():
        transform = capture[key][slots] @ inverse
        contribution = np.einsum('nij,nj->ni', transform[columns, :3], source) * influence
        skinned = np.zeros_like(vertices)
        np.add.at(skinned, rows, contribution)
        error_mm = np.linalg.norm(skinned - capture[key + '_vertices'][order], axis=1).max() * 1.e3
        tree = BVHTree.FromPolygons(skinned.tolist(), tri.tolist(), all_triangles=True)
        pairs = [(i, j) for i, j in tree.overlap(tree) if i < j and set(tri[i]).isdisjoint(tri[j])]
        print(f'{key:<12} LBS max error {error_mm:.6f} mm, nonadjacent overlaps {len(pairs)}', flush=True)
        assert error_mm < .01 and not pairs, (key, error_mm, len(pairs))
    print('PASSED FBX LINEAR SKINNING', len(capture['poses']))


def main():
    assert bpy.app.background
    fbx = Path(os.environ['FBX05'])
    reference = json.loads(fbx.with_suffix('.json').read_text())
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx), use_anim=True, use_image_search=False,
                             automatic_bone_orientation=False, ignore_leaf_bones=False)
    scene = bpy.context.scene
    print("Objects", [(o.name, o.type, tuple(o.scale)) for o in scene.objects])
    game, = [o for o in scene.objects if o.type == 'ARMATURE']
    obj, = [o for o in scene.objects if o.type == 'MESH']
    print('Data', len(game.data.bones), len(obj.data.vertices), len(obj.data.polygons),
          len(obj.vertex_groups), len(bpy.data.actions))
    assert len(scene.objects) == 2 and obj.find_armature() == game
    assert not bpy.data.actions and not obj.data.shape_keys
    assert len(obj.data.uv_layers) == 1
    assert len(obj.data.loop_triangles) == reference['triangle_count']
    assert set(game.data.bones.keys()) == {b['name'] for b in reference['skeleton']}
    errors = []
    for b in reference['skeleton']:
        bone = game.data.bones[b['name']]
        path = '/'.join([p.name for p in reversed(bone.parent_recursive)] + [bone.name])
        assert path == b['path'], path
        errors.append(abs(np.array(game.matrix_world @ bone.matrix_local) - b['rest_matrix']).max())
    print('Max rest matrix error', max(errors))
    groups = reference['weighted_groups']
    table = np.zeros((len(obj.data.vertices), len(groups)))
    for v in obj.data.vertices:
        for a in v.groups:
            if a.weight > 0:
                table[v.index, groups.index(obj.vertex_groups[a.group].name)] = a.weight
    counts = np.count_nonzero(table, axis=1)
    assert counts.min() >= 1 and counts.max() <= 4
    assert np.max(abs(table.sum(1)-1)) < 1e-5
    source = np.load(os.environ["COMPARE05"])
    vertices = np.array([obj.matrix_world @ v.co for v in obj.data.vertices])
    kd = KDTree(len(source['vertices']))
    for i, p in enumerate(source['vertices']):
        kd.insert(p, i)
    kd.balance()
    matches = [kd.find(p) for p in vertices]
    order = np.array([i for _, i, _ in matches])
    geometry = max(d for _, _, d in matches)
    influence = abs(table-source['weights'][order]).max()
    print('Max position error, m', geometry, 'weight error', influence, 'mapped', len(set(order)))
    assert len(set(order)) == reference['vertex_count']
    assert max(errors) < 1e-4 and geometry < 2e-6 and influence < 1e-5
    print('PASSED BIND FBX ROUNDTRIP')
    if 'POSE_DATA05' in os.environ:
        compare_poses(game, obj, groups, table, vertices, order)


if __name__ == "__main__":
    main()
