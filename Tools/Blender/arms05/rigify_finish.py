"""Rigify generation hook. This also runs on re-generating the same Target Rig."""
import bpy

rig = bpy.context.object
assert rig.type == "ARMATURE" and rig.data.get("rig_id")
rig.show_in_front = True
rig.data.display_type = 'STICK'
for bone in rig.pose.bones:
    # The Rigify property limits reach but the internal IK solver can still
    # shorten the two spans under flexion. Switch both off on every rebuild.
    bone.ik_stretch = 0
    for constraint in bone.constraints:
        if constraint.type == 'IK':
            constraint.use_stretch = False
    if 'IK_Stretch' in bone:
        bone['pole_vector'] = True
        bone.id_properties_ui('pole_vector').update(default=True)
        for key, value in (('IK_Stretch', 0.0), ('IK_FK', 1.0)):
            bone[key] = value
            bone.id_properties_ui(key).update(default=value)
    if bone.name.startswith(('ORG-', 'DEF-', 'MCH-')):
        continue
    name = bone.name
    if name not in {"root", "spine_03"} and not any(x in name for x in ("_ik", "_tweak", "pole")):
        bone.lock_location = (True,) * 3
    if 'master' not in name:
        bone.lock_scale = (True,) * 3
    if name.startswith("forearm_fk."):
        bone.rotation_mode = 'XYZ'
        bone.lock_rotation = (True, True, False)
    if name.startswith(('thumb.', 'f_')) and 'master' not in name:
        bone.rotation_mode = 'XYZ'
        if '.02.' in name or '.03.' in name:
            bone.lock_rotation = (True, True, False)
    if name.endswith('.L'):
        bone.bone.color.palette = 'THEME04'
    elif name.endswith('.R'):
        bone.bone.color.palette = 'THEME03'
    else:
        bone.bone.color.palette = 'THEME06'
    if name.startswith(('palm.', 'f_', 'thumb.')) and 'master' not in name:
        bone.custom_shape_scale_xyz = (.76,) * 3
    if name == "spine_03":
        bone.custom_shape_scale_xyz = (.68,) * 3
for group in rig.data.collections_all:
    group.is_visible = group.name.split('.')[0] not in {'IK', 'Details', 'Tweaks', 'MCH', 'ORG', 'DEF'}
rig.update_tag()
bpy.context.view_layer.update()

# Keep the built-in session panel paired with the newly generated Rigify UI.
# The first build creates the panel later, when the generation operator returns.
panel = bpy.data.texts.get("05 · 双臂面板.py")
if panel:
    import hashlib
    import re
    rig_id = rig.data['rig_id']
    ui = next((block for block in bpy.data.texts
               if f'rig_id = "{rig_id}"' in block.as_string() and block.use_module), None)
    if ui:
        ui.use_module = False
        sha = hashlib.sha256(ui.as_string().encode("utf-8")).hexdigest()
        code = re.sub(r'(?m)^UI_HASH = "[a-f0-9]{64}"$', f'UI_HASH = "{sha}"', panel.as_string())
        panel.clear()
        panel.write(code)
        panel.cursor_set(0)
