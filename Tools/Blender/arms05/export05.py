"""Write the bare 05 skin and bind skeleton from an unsaved background copy."""
import bpy
import hashlib
import json
import os
from pathlib import Path

import numpy as np


def fingerprint(game):
    def entry(b):
        return dict(name=b.name, parent=b.parent.name if b.parent else None,
                    path='/'.join([p.name for p in reversed(b.parent_recursive)] + [b.name]),
                    rest_matrix=[list(row) for row in b.matrix_local],
                    tail=list(b.tail_local), deform=b.use_deform)
    return [entry(b) for b in game.data.bones]


def weights(obj):
    names = list(obj.vertex_groups.keys())
    data = np.zeros((len(obj.data.vertices), len(names)), dtype=np.float32)
    for v in obj.data.vertices:
        for a in v.groups:
            data[v.index, a.group] = a.weight
    return names, data


def main():
    assert bpy.app.background, 'Run in a separate background process, never on an open work file.'
    scene = bpy.context.scene
    studio = Path(bpy.data.filepath).parent
    dst = Path(os.getenv('FBX05', studio / '导出/05/Arms05.fbx')).resolve()
    assert dst.suffix.lower() == '.fbx' and not dst.exists() and not dst.with_suffix('.json').exists(), dst
    dst.parent.mkdir(parents=True, exist_ok=True)
    obj, game = (scene.objects[name] for name in ('Arms05_Mesh', 'Arms05'))
    assert obj.find_armature() == game and not bpy.data.objects[game.name].parent
    assert len(game.data.bones) in (56, 58)
    if bpy.context.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    for ob in (obj, game):
        ob.hide_set(False)
        ob.select_set(True)
    bpy.context.view_layer.objects.active = game
    assert set(bpy.context.selected_objects) == {obj, game}
    game.data.pose_position = 'REST'
    # Preserve the current cosmetic mix in the rest surface. Do not export any
    # shape channels or render subdivision, or modify the artist's .blend file.
    if obj.data.shape_keys:
        mix = obj.shape_key_add(name='Export', from_mix=True)
        points = np.empty(len(mix.data) * 3, dtype=np.float32)
        mix.data.foreach_get('co', points)
        obj.shape_key_clear()
        obj.data.vertices.foreach_set('co', points)
        obj.data.update()
    for m in list(obj.modifiers):
        if m.type != 'ARMATURE':
            obj.modifiers.remove(m)
    bpy.context.view_layer.update()
    groups, table = weights(obj)
    assert np.max(np.count_nonzero(table, axis=1)) <= 4
    assert table[table > 0].min() >= .001
    assert np.max(abs(table.sum(1) - 1)) < 1.e-5
    assert 'Root' not in groups and 'spine_03' not in groups
    settings = {
        'use_selection': True, 'object_types': {'MESH', 'ARMATURE'},
        'apply_unit_scale': True, 'global_scale': 1., 'apply_scale_options': 'FBX_SCALE_UNITS',
        'axis_forward': '-Z', 'axis_up': 'Y', 'use_space_transform': True,
        'bake_space_transform': False, 'primary_bone_axis': 'Y', 'secondary_bone_axis': 'X',
        'armature_nodetype': 'NULL', 'use_armature_deform_only': True, 'add_leaf_bones': False,
        'use_mesh_modifiers': False, 'use_subsurf': False, 'use_triangles': True, 'use_tspace': True,
        'bake_anim': False, 'bake_anim_use_all_actions': False, 'bake_anim_use_nla_strips': False,
        'use_custom_props': False, 'embed_textures': False, 'path_mode': 'STRIP',
    }
    result = bpy.ops.export_scene.fbx(filepath=str(dst), **settings)
    assert result == {'FINISHED'}
    settings["object_types"] = sorted(settings["object_types"])
    record = dict(source=Path(bpy.data.filepath).name, version=bpy.app.version_string,
                  fbx_sha256=hashlib.sha256(dst.read_bytes()).hexdigest(),
                  revision=game.get("修订", ""),
                  bake_channels={b.name: ["location", "rotation", "scale"]
                                 for b in game.data.bones if b.name.startswith('wrist_helper_')},
                  export=settings, skeleton=fingerprint(game), weighted_groups=groups,
                  vertex_count=len(table), triangle_count=len(obj.data.loop_triangles))
    dst.with_suffix('.json').write_text(json.dumps(record, indent=2, ensure_ascii=False))
    if 'COMPARE05' in os.environ:
        np.savez_compressed(os.environ['COMPARE05'], weights=table,
                            vertices=np.array([v.co for v in obj.data.vertices]))
    print('FBX WEIGHTS', len(groups), 'vertices', len(table), 'triangles', record["triangle_count"])
    print('EXPORTED', dst)


if __name__ == "__main__":
    main()
