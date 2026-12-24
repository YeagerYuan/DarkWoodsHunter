"""05 双臂工作室 · 在独立的 Blender 会话中使用。"""
import hashlib
import json
import math

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

CTRL = "Arms05_CTRL"
GAME = "Arms05"
SKIN = "Arms05_Mesh"
META = "Arms05_META"

# Static inspection poses in degrees. No animation data or pose library is needed.
FINGER_POSES = {
    'FIST': {
        'index': [(-2.5, -2, 63), 84, 44],
        'middle': [69, 91, 50],
        'ring': [(3.55, .35, 68), 91, 50],
        'pinky': [(1.5, .6, 66), 85, 45],
        'thumb': [(-23.5, -10, 6), 30, 58],
    },
    'PINCH': {
        'index': [(-2, 0, 30), 39.4, 18],
        'middle': [12, 23, 13],
        'ring': [16, 30, 16],
        'pinky': [17, 31, 14],
        'thumb': [(-14, 3, 6), 23, 16],
    },
    'RELAX': {
        'index': [8, 16, 5], 'middle': [13, 21, 9],
        'ring': [17, 25, 12], 'pinky': [22, 30, 13],
        'thumb': [(-5, 0, 3), 8, 10],
    },
}
CUPPING = {'FIST': (2.5, 6), 'PINCH': (1.5, 4), 'RELAX': (1, 3)}
POSES = {
    'REST': '静置', 'RELAX': '放松', 'FIST': '握拳', 'PINCH': '拇指对掌',
    'FLEX': '屈腕', 'EXTEND': '伸腕', 'PRONATE': '旋前', 'SUPINATE': '旋后',
    'ELBOW': '深屈肘', 'CUP': '掌弓', 'REACH': '双臂前伸', 'CHECK': '组合检查',
}


def side_rotation(value, side, fraction):
    x, y, z = value if isinstance(value, (tuple, list)) else (0, 0, value)
    sign = 1 if side == 'L' else -1
    return Euler(tuple(math.radians(a * fraction) for a in (sign * x, sign * y, z)), 'XYZ')


def inspection_pose(upper, lower, sign):
    # A close, bent-arm view with the wrist below the eye line. Solve only
    # the review pose, then write rotations onto Rigify FK controls.
    s = upper.head_local
    to_hand = Vector((-.161 * sign, .36, .039)) - s
    dist, u, f = to_hand.length, upper.length, lower.length
    direction = to_hand.normalized()
    along = (u*u - f*f + dist*dist) / (2*dist)
    side = Vector((-.48 * sign, 0, -1.))
    side = (side - direction * direction.dot(side)).normalized()
    humerus = direction * along + side * math.sqrt(max(0., u*u - along*along))
    forearm = to_hand - humerus
    axis = humerus.cross(forearm).normalized()
    y = humerus.normalized()
    target = Matrix((y.cross(axis), y, axis)).transposed()
    initial = upper.matrix_local.to_3x3()
    flexion = humerus.angle(forearm) - initial.col[1].angle(lower.matrix_local.to_3x3().col[1])
    return (initial.transposed() @ target).to_quaternion(), math.degrees(flexion)


def set_pose(key, fraction=1.0):
    """Reset only the controls of this rig. Never create keys or change the timeline."""
    ctrl = bpy.data.objects[CTRL]
    pose = ctrl.pose.bones
    for p in pose:
        if not p.name.startswith(('ORG-', 'DEF-', 'MCH-', 'VIS_')):
            p.matrix_basis = Matrix.Identity(4)
        if 'IK_FK' in p:
            p['IK_FK'] = 1.
            p['IK_Stretch'] = 0.
    for side in 'LR':
        suffix = '.' + side
        ctrl.data.collections["FK" + suffix].is_visible = True
        ctrl.data.collections["IK" + suffix].is_visible = False

        def rotate(name, value, fac=fraction):
            bone = pose[name + suffix]
            bone.matrix_basis = side_rotation(value, side, fac).to_matrix().to_4x4()

        fingers = key
        if key in {'REACH', 'CHECK'}:
            # Aim in the viewing frame using only FK controls for this neutral study.
            sign = 1 if side == 'L' else -1
            shoulder = pose["upper_arm_fk" + suffix]
            base = shoulder.bone.matrix_local.to_3x3()
            aim = Vector((-.18 * sign, .96, -.175)).normalized()
            q = base.col[1].rotation_difference(aim)
            q = Quaternion().slerp(q, fraction)
            shoulder.matrix_basis = (base.transposed() @ q.to_matrix() @ base).to_4x4()
            rotate("forearm_fk", 22)
            if key == 'CHECK':
                fingers = 'FIST' if side == 'L' else 'PINCH'
                target, flex = inspection_pose(shoulder.bone, pose['forearm_fk' + suffix].bone, sign)
                shoulder.matrix_basis = Quaternion().slerp(target, fraction).to_matrix().to_4x4()
                rotate("forearm_fk", flex)
                rotate("hand_fk", (0, -72, 6))
            else:
                fingers = 'RELAX'
        if key in {'FLEX', 'EXTEND'}:
            rotate('hand_fk', 75 if key == 'FLEX' else -70)
        if key in {'PRONATE', 'SUPINATE'}:
            rotate('hand_fk', (0, 85 if key == 'PRONATE' else -85, 0))
        if key == 'ELBOW':
            rotate('forearm_fk', 132)
            fingers = 'RELAX'
        if key == 'CUP':
            rotate('palm', 15)
        if fingers in FINGER_POSES:
            for i, deg in enumerate(CUPPING[fingers], 3):
                rotate(f'palm.0{i}_fk', deg)
            for digit, rotations in FINGER_POSES[fingers].items():
                prefix = 'thumb' if digit == 'thumb' else 'f_' + digit
                for i, turn in enumerate(rotations, 1):
                    # Close the thumb last, after the four finger pads have cleared its path.
                    f = fraction
                    if fingers == 'FIST':
                        if digit != 'thumb':
                            f = min(1., fraction / .87)
                        elif i == 1:
                            x, y, z = turn
                            turn = (x * min(1., fraction / .60),
                                    y * min(1., fraction / .77),
                                    z * max(0., (fraction - .6) / .4))
                            f = 1.
                        else:
                            f = max(0., (fraction - .6) / .4)
                    rotate(f'{prefix}.0{i}', turn, f)
    ctrl.update_tag()
    bpy.context.view_layer.update()


# Filled by build.py from this specific Rigify generation. Never run unverified text.
UI_HASH = "GENERATED_UI_SHA256"


def ensure_snap(rig):
    rig_id = rig.data["rig_id"]
    attr = 'rigify_limb_ik2fk_' + rig_id
    if attr in dir(bpy.ops.pose):
        return
    for text in bpy.data.texts:
        if hashlib.sha256(text.as_string().encode('utf-8')).hexdigest() == UI_HASH:
            exec(compile(text.as_string(), text.name, 'exec'), {"__name__": "arms05_rig_ui"})
            return
    raise RuntimeError('先在文本编辑器运行这次生成的 Rigify UI 脚本。')


def snap(side, use_ik):
    rig = bpy.data.objects[CTRL]
    if bpy.context.object != rig or bpy.context.mode != 'POSE':
        raise RuntimeError("先选中控制骨架并进入姿态模式")
    ensure_snap(rig)
    suffix = '.' + side
    prop = rig.pose.bones['upper_arm_parent' + suffix]
    if prop['IK_FK'] == float(not use_ik):
        rig.data.collections['FK' + suffix].is_visible = not use_ik
        rig.data.collections['IK' + suffix].is_visible = use_ik
        return

    def names(*args):
        return json.dumps([n + suffix for n in args])

    fk = names('upper_arm_fk', 'forearm_fk', 'hand_fk')
    ik = names('upper_arm_ik', 'MCH-forearm_ik', 'MCH-upper_arm_ik_target')
    controls = names('upper_arm_ik', 'upper_arm_ik_target', 'hand_ik')
    identity = rig.data["rig_id"]
    if use_ik:
        op = getattr(bpy.ops.pose, 'rigify_limb_ik2fk_' + identity)
        res = op(prop_bone=prop.name, fk_bones=fk, ik_bones=ik, ctrl_bones=controls,
                 tail_bones="[]", extra_ctrls="[]")
    else:
        op = getattr(bpy.ops.pose, 'rigify_generic_snap_' + identity)
        res = op(output_bones=fk, input_bones=ik, ctrl_bones=controls)
    if res != {'FINISHED'}:
        raise RuntimeError("Rigify 没能对齐姿态")
    prop['IK_FK'] = float(not use_ik)
    rig.data.collections['FK' + suffix].is_visible = not use_ik
    rig.data.collections['IK' + suffix].is_visible = use_ik
    if bpy.context.scene.tool_settings.use_keyframe_insert_auto:
        prop.keyframe_insert(data_path='["IK_FK"]', group=prop.name)
    rig.update_tag()
    bpy.context.view_layer.update()


def capture(ctrl):
    result = {}
    for p in ctrl.pose.bones:
        if not p.name.startswith(('ORG-', 'DEF-', 'MCH-', 'VIS_')):
            result[p.name] = {'matrix': [list(r) for r in p.matrix_basis],
                              'props': {k: p[k] for k in ('IK_FK', 'IK_Stretch') if k in p}}
    return json.dumps([result, {c.name: c.is_visible for c in ctrl.data.collections_all}])


def restore(ctrl, snapshot):
    data, layers = json.loads(snapshot)
    for name, info in data.items():
        if name not in ctrl.pose.bones:
            continue
        p = ctrl.pose.bones[name]
        p.matrix_basis = Matrix(info['matrix'])
        for k, value in info['props'].items():
            p[k] = value
    for c in ctrl.data.collections_all:
        if c.name in layers:
            c.is_visible = layers[c.name]
    ctrl.update_tag()
    bpy.context.view_layer.update()


def show_rig(context, mode):
    if context.object and context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    obj = context.scene.objects[mode]
    for name in (GAME, CTRL, META):
        context.scene.objects[name].hide_set(name != mode)
    obj.hide_set(False)
    obj.select_set(True)
    context.view_layer.objects.active = obj
    if mode == CTRL:
        bpy.ops.object.mode_set(mode='POSE')
    for area in context.screen.areas if context.screen else ():
        if area.type == 'VIEW_3D':
            area.spaces.active.overlay.show_overlays = mode != SKIN


def camera_view(context, index):
    scene = context.scene
    cameras = {c.get("dwh_view"): c for c in scene.objects if c.type == 'CAMERA' and c.get('dwh_view')}
    cameras[13] = next(c for c in scene.objects if c.get("dwh_arm_fps"))
    cam = cameras[index]
    scene.camera = cam
    for area in context.screen.areas if context.screen else ():
        if area.type != 'VIEW_3D':
            continue
        space = area.spaces.active
        space.camera = cam
        region = space.region_3d
        region.view_perspective = 'CAMERA'
        region.view_camera_zoom = 4
        region.view_camera_offset = (.079, 0)
        area.tag_redraw()


def static_check(context, key):
    ctrl = context.scene.objects[CTRL]
    animation = ctrl.animation_data
    if animation and (animation.action or any(t.strips for t in animation.nla_tracks)):
        raise RuntimeError("控制器上有动画，请在无动画的母版中试姿。")
    scene = context.scene
    if key == 'RETURN':
        if '_arms05_before' in scene:
            restore(ctrl, scene['_arms05_before'])
            del scene['_arms05_before']
        show_rig(context, CTRL)
        camera_view(context, 3)
        return
    if '_arms05_before' not in scene:
        scene['_arms05_before'] = capture(ctrl)
    set_pose(key)
    show_rig(context, SKIN)
    camera_view(context, {'REST': 3, 'RELAX': 1, 'REACH': 13, 'CHECK': 13,
                          'FIST': 14, 'PINCH': 15, 'ELBOW': 16,
                          'PRONATE': 17, 'SUPINATE': 17, 'FLEX': 18,
                          'EXTEND': 18, 'CUP': 19}[key])


class ARMS05_OT_display(bpy.types.Operator):
    bl_idname = 'arms05.display'
    bl_label = '切换双臂工作视图'
    bl_options = {'REGISTER', 'UNDO'}
    task: bpy.props.StringProperty(options={'SKIP_SAVE'})
    value: bpy.props.StringProperty(options={'SKIP_SAVE'})

    def execute(self, context):
        try:
            if self.task == 'POSE':
                static_check(context, self.value)
            elif self.task == 'CAM':
                camera_view(context, int(self.value))
            elif self.task == 'DISPLAY':
                show_rig(context, self.value)
            elif self.task == 'SNAP':
                show_rig(context, CTRL)
                side = self.value[0]
                ik = self.value[1:] == 'IK'
                snap(side, ik)
                rig = bpy.data.objects[CTRL]
                for b in rig.pose.bones:
                    b.select = False
                rig.data.bones.active = rig.data.bones[('hand_ik.' if ik else 'hand_fk.') + side]
                rig.pose.bones[rig.data.bones.active.name].select = True
            elif self.task == 'DETAILS':
                collections = context.scene.objects[CTRL].data.collections
                active = not collections['Details.L'].is_visible
                for side in 'LR':
                    collections['Details.' + side].is_visible = active
                show_rig(context, CTRL)
            return {'FINISHED'}
        except (ValueError, KeyError, RuntimeError) as exc:
            self.report({'WARNING'}, str(exc))
            return {'CANCELLED'}


def button(layout, label, task, value, active=False):
    op = layout.operator('arms05.display', text=label, depress=active)
    op.task = task
    op.value = str(value)


class ARMS05_PT_main(bpy.types.Panel):
    bl_label = "05   /   双臂工作室 · 腕肘修订"
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = '双臂 05'

    @classmethod
    def poll(cls, context):
        return all(n in context.scene.objects for n in (CTRL, GAME, META, SKIN))

    def draw(self, context):
        s = context.scene
        ui = self.layout
        ctrl = s.objects[CTRL]
        obj = s.objects[SKIN]
        ui.label(text=f'上臂 {obj["upperarm_mm"]:.1f}   前臂 {obj["lowerarm_mm"]:.1f}  mm')
        row = ui.row(align=True)
        for name, label in [(CTRL, '控制器'), (GAME, '游戏骨'), (SKIN, '纯模型')]:
            button(row, label, 'DISPLAY', name, context.object == s.objects[name])
        box = ui.box()
        box.label(text='手臂控制   ·   对齐后切换')
        for side, caption in [('L', '左臂'), ('R', '右臂')]:
            fk = ctrl.pose.bones['upper_arm_parent.' + side]['IK_FK']
            row = box.row(align=True)
            row.label(text=caption)
            button(row, 'FK', 'SNAP', side + 'FK', fk > .999)
            button(row, 'IK', 'SNAP', side + 'IK', fk < .001)
        button(box, '显示逐节手指控制', 'DETAILS', '',
               ctrl.data.collections['Details.L'].is_visible)
        ui.label(text='变形检查   ·   仅试姿，不打帧')
        col = ui.column(align=True)
        for i, (key, label) in enumerate(POSES.items()):
            if i % 2 == 0:
                row = col.row(align=True)
            button(row, label, "POSE", key)
        if '_arms05_before' in s:
            button(ui, '回到试姿前', 'POSE', 'RETURN')
        ui.label(text='取景   ·   保持当前动作')
        for group in [[(3, '双臂'), (1, '左手背'), (2, '右手心')],
                      [(19, '左手心'), (16, '肘部'), (13, '眼位')]]:
            row = ui.row(align=True)
            for i, label in group:
                button(row, label, 'CAM', i)


def get_strength(node):
    lo, hi = node.get('dwh_min', 0.), node.get('dwh_max', 1.)
    return (node.outputs[0].default_value - lo) / (hi - lo) if hi > lo else 0.


def set_strength(node, value):
    if 'dwh_default' in node:
        lo, hi = node.get('dwh_min', 0.), node.get('dwh_max', 1.)
        node.outputs[0].default_value = lo + (hi - lo) * value


class ARMS05_PT_surface(bpy.types.Panel):
    bl_label = '形体与材质'
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = '双臂 05'
    bl_options = {'DEFAULT_CLOSED'}

    @classmethod
    def poll(cls, context):
        return ARMS05_PT_main.poll(context)

    def draw(self, context):
        obj = context.scene.objects[SKIN]
        col = self.layout.column(align=True)
        col.label(text='只保留不移动关节的形体调节')
        for key in list(obj.data.shape_keys.key_blocks)[1:]:
            col.prop(key, 'value', text=key.name.split(' · ')[-1], slider=True)
        for mat in obj.data.materials:
            col = self.layout.column(align=True)
            col.label(text=mat.name)
            for n in mat.node_tree.nodes:
                if 'dwh_default' in n and n.label.startswith('调节 · '):
                    name = n.label.split(' · ')[-1]
                    if n.type == 'RGB':
                        row = col.row()
                        row.label(text=name)
                        row.prop(n.outputs[0], 'default_value', text='')
                    elif n.type == 'VALUE':
                        col.prop(n, 'arms05_factor', text=name, slider=True)


def show_panel():
    if not bpy.context.screen or not ARMS05_PT_main.poll(bpy.context):
        return
    for area in bpy.context.screen.areas:
        if area.type == 'VIEW_3D':
            area.spaces.active.show_region_ui = True
            region = next((r for r in area.regions if r.type == 'UI'), None)
            if region and hasattr(region, 'active_panel_category'):
                try:
                    region.active_panel_category = '双臂 05'
                except (ValueError, RuntimeError, TypeError):
                    pass
            area.tag_redraw()


def register():
    classes = (ARMS05_OT_display, ARMS05_PT_main, ARMS05_PT_surface)
    for cls in reversed(classes):
        old = getattr(bpy.types, cls.__name__, None)
        if old:
            bpy.utils.unregister_class(old)
    bpy.types.ShaderNodeValue.arms05_factor = bpy.props.FloatProperty(
        name="材质强度", min=0, max=1, get=get_strength, set=set_strength, options=set())
    for cls in classes:
        bpy.utils.register_class(cls)
    if not bpy.app.background:
        bpy.app.timers.register(show_panel, first_interval=.65)


if __name__ == '__main__':
    register()
