"""Rigify recipes for the 48 primary joints. No controls are added on the result by hand."""
from pathlib import Path
import bpy

from skeleton import activate, CTRL


def text_block(name, source):
    block = bpy.data.texts.get(name) or bpy.data.texts.new(name)
    block.clear()
    block.write(source)
    block.cursor_set(0)
    block.use_fake_user = True
    return block


def generate(meta):
    from rigify.utils.layers import ControlLayersOption
    activate(meta)
    data = meta.data
    data.rigify_rig_basename = CTRL
    data.rigify_finalize_script = text_block('05 · 控制器默认值.py',
                                            Path(__file__).with_name('rigify_finish.py').read_text())
    for side in ('.L', '.R'):
        for key in ("FK", "Tweaks", "Details"):
            data.collections.new(key + side)
    groups = data.collections
    for c in groups:
        role = c.name.split('.')[0]
        row, title = {
            'Center': (1, '胸骨'), 'Shoulder': (2, '锁骨'), 'FK': (3, 'FK'),
            'IK': (4, 'IK'), 'Palm': (5, '手掌'), 'Fingers': (6, '手指'),
            'Details': (7, '指节'), 'Tweaks': (8, '微调'),
        }[role]
        c.rigify_ui_row = row
        c.rigify_ui_title = title + (' ' + c.name[-1] if '.' in c.name else '')
    for p in meta.pose.bones:
        name = p.name
        config = p.rigify_parameters
        side = name[-2:]
        if name == 'spine_03' or name.startswith('clavicle.'):
            p.rigify_type = 'basic.super_copy'
            config.make_control, config.make_deform = True, False
            config.make_widget = name == 'spine_03'
        elif name.startswith('upper_arm.'):
            p.rigify_type = 'limbs.arm'
            config.rotation_axis, config.auto_align_extremity = 'z', False
            config.segments = config.bbones = 1
            config.limb_uniform_scale = False
            ControlLayersOption.FK.set(config, [groups['FK' + side]])
            ControlLayersOption.TWEAK.set(config, [groups['Tweaks' + side]])
        elif name.startswith('palm.01.'):
            p.rigify_type = 'limbs.super_palm'
            config.palm_rotation_axis = 'Z'
            config.palm_both_sides = False
            config.make_extra_control = True
        elif name.startswith(('thumb.01.', 'f_')) and '.01.' in name:
            p.rigify_type = 'limbs.super_finger'
            config.primary_rotation_axis = 'Z'
            config.bbones = 1
            config.make_extra_ik_control = False
            ControlLayersOption.TWEAK.set(config, [groups['Details' + side]])

    result = bpy.ops.pose.rigify_generate()
    assert result == {'FINISHED'}, result
    ctrl = data.rigify_target_rig
    assert ctrl and ctrl.data.get('rig_id')
    ctrl.name = CTRL
    ctrl.data.name = CTRL
    print("Controller:", ctrl.name, len(ctrl.pose.bones), "bones")
    print("Animators:", [p.name for p in ctrl.pose.bones
                           if not p.name.startswith(('DEF-', 'MCH-', 'ORG-')) and not p.name.endswith('.R')])
    return ctrl
