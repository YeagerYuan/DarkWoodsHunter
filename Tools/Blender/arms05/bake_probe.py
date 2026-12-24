"""Exercise real FBX curve baking in memory. Only write a disposable regression clip."""
import json
import os
from pathlib import Path
import sys

import bpy
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from studio05 import set_pose

assert bpy.app.background and not bpy.data.actions
dst = Path(os.environ['PROBE05']).resolve()
assert dst.name == 'BakeProbe05.fbx' and not dst.exists()
out = Path(os.environ['FBX05']).resolve()
settings = json.loads(out.with_suffix('.json').read_text())['export']
settings.update(object_types={'MESH', 'ARMATURE'}, bake_anim=True, bake_anim_simplify_factor=0.,
                bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True,
                bake_anim_step=1., bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False)
reference = np.load(os.environ['POSE_DATA05'])
scene = bpy.context.scene
ctrl, game, skin = [scene.objects[n] for n in ('Arms05_CTRL', 'Arms05', 'Arms05_Mesh')]
scene.frame_start, scene.frame_end = 1, len(reference['poses'])
scene.render.fps, scene.render.fps_base = 30, 1.
if bpy.context.mode != 'OBJECT':
    bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.select_all(action='DESELECT')
for ob in [game, skin]:
    ob.hide_set(False)
    ob.select_set(True)
bpy.context.view_layer.objects.active = game
assert set(bpy.context.selected_objects) == {game, skin}
skin.shape_key_clear()
for m in list(skin.modifiers):
    if m.type != 'ARMATURE':
        skin.modifiers.remove(m)
# The twelve discontinuous samples exercise both directions and pure twist.
# Key only the authoring controls. Leave support bones fully evaluated so
# it is the FBX exporter that must bake their drivers and constraints.
for frame, key in enumerate(reference['poses'], 1):
    scene.frame_set(frame)
    set_pose(str(key))
    for bone in ctrl.pose.bones:
        if bone.name.startswith(('ORG-', 'DEF-', 'MCH-', 'VIS_')):
            continue
        rotation = {'QUATERNION': 'rotation_quaternion',
                    'AXIS_ANGLE': 'rotation_axis_angle'}.get(bone.rotation_mode, 'rotation_euler')
        bone.keyframe_insert(data_path=rotation, frame=frame)
for frame, key in enumerate(reference['poses'], 1):
    scene.frame_set(frame)
    actual = np.array([game.matrix_world @ game.pose.bones[n].matrix for n in reference['names']])
    error = np.abs(actual - reference[key]).max()
    assert error < 2e-5, (key, error)
    print('Control sample', key, 'matrix delta', error)
scene.frame_set(1)
assert bpy.ops.export_scene.fbx(filepath=str(dst), **settings) == {'FINISHED'}
print('PASS 05 FBX TEST CLIP', scene.frame_end, 'samples')
