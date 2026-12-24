"""In-memory regeneration probe. Never save this test over an authored rig."""
import hashlib
import bpy
import addon_utils
import numpy as np
from mathutils import Matrix

assert bpy.app.background
assert addon_utils.enable('rigify', default_set=True)
scene = bpy.context.scene
meta, game, ctrl = [scene.objects[n] for n in ('Arms05_META', 'Arms05', 'Arms05_CTRL')]
assert meta.data.rigify_target_rig == ctrl
if bpy.context.mode != 'OBJECT':
    bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.select_all(action='DESELECT')
meta.hide_set(False)
meta.select_set(True)
bpy.context.view_layer.objects.active = meta
expected = set(ctrl.pose.bones.keys())
old = ctrl.data["rig_id"]
# Rigify clears and recreates the target's bones in place. Detach external
# readers for those intermediate dependency-graph updates, then reconnect.
links = [(k, k.subtarget) for p in game.pose.bones for k in p.constraints if k.target == ctrl]
for constraint, _ in links:
    constraint.target = None
try:
    assert bpy.ops.pose.rigify_generate() == {'FINISHED'}
finally:
    for constraint, source in links:
        constraint.target = ctrl
        constraint.subtarget = source
bpy.context.view_layer.update()
ui = meta.data.rigify_rig_ui
digest = hashlib.sha256(ui.as_string().encode()).hexdigest()
assert digest in bpy.data.texts["05 · 双臂面板.py"].as_string()
assert meta.data.rigify_target_rig == ctrl
print('Target', ctrl.name, 'Control names missing', expected-set(ctrl.pose.bones.keys()))
assert set(ctrl.pose.bones.keys()) == expected
assert all(c.is_valid for b in game.pose.bones for c in b.constraints)
assert all(c.target == ctrl and c.subtarget in ctrl.pose.bones
           for b in game.pose.bones for c in b.constraints if c.target != game)
for side in 'LR':
    p = ctrl.pose.bones['upper_arm_parent.' + side]
    assert p['IK_FK'] == 1 and p['IK_Stretch'] == 0 and p['pole_vector']
    assert p.id_properties_ui('IK_Stretch').as_dict()['default'] == 0
    ctrl.pose.bones['forearm_fk.' + side].rotation_euler.z = 1
bpy.context.view_layer.update()
for side in 'lr':
    a = game.pose.bones['lowerarm_' + side].vector.angle(game.pose.bones['upperarm_' + side].vector)
    print('Bend after regeneration', side, round(np.degrees(a), 4))
    assert abs(np.degrees(a)-69.82) < .01
for side in 'LR':
    p = ctrl.pose.bones['hand_fk.' + side]
    p.rotation_mode = 'QUATERNION'
    p.matrix_basis = Matrix.Rotation(np.radians(75), 4, 'Z')
bpy.context.view_layer.update()
for side in 'lr':
    p = game.pose.bones['wrist_helper_' + side]
    assert 1.32 < p.scale.x < 1.33 and .0056 < p.location.length < .0058
assert len(game.animation_data.drivers) == 8 and all(f.is_valid for f in game.animation_data.drivers)
print('WRIST LEAVES AFTER REGENERATION OK')
assert all(not c.use_stretch for p in ctrl.pose.bones for c in p.constraints if c.type == 'IK')
print('PASSED REGENERATION', old, ctrl.data["rig_id"])
