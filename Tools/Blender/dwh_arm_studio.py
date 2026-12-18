# SPDX-License-Identifier: GPL-3.0-or-later
"""Blender add-on, also runnable from the Text Editor in the arm study."""

bl_info = {
    "name": "Dark Woods Hunter · 双臂调整",
    "author": "Dark Woods Hunter",
    "version": (1, 1, 0),
    "blender": (4, 2, 0),
    "location": "3D 视图 > N > 双臂",
    "description": "调整双臂比例、手指、姿势及材质，保存和对比两套参数",
    "category": "3D View",
}

import json
import math

import bpy
from bpy.props import BoolProperty, EnumProperty, FloatProperty, StringProperty
from mathutils import Quaternion


_GROUPS = ("臂部", "手部", "手指", "姿势")
_PREFIX = "调节 · "
_SLOT = "_dwh_arm_snapshot_"
_SHOULDERS = {"REST": ("自然", 3), "REACH": ("前伸", 11), "RAISE": ("抬臂", 12)}


def _model(context):
    """Don't silently pick a different model when several studies are open."""
    active = context.active_object
    candidates = [o for o in context.scene.objects
                  if o.type == 'MESH' and o.get("dwh_arm_studio") == 1]
    if active in candidates:
        return active
    return candidates[0] if len(candidates) == 1 else None


def _views(scene):
    return sorted((o for o in scene.objects if o.type == 'CAMERA' and
                   isinstance(o.get("dwh_view"), (int, float))),
                  key=lambda o: (o["dwh_view"], o.name))


def _controls(obj):
    """Yield group, stable ID, display name, RNA owner, property, default."""
    keys = obj.data.shape_keys
    allowed = obj.get("dwh_arm_keys")
    if keys and keys.use_relative and keys.is_editable:
        for key in keys.key_blocks:
            if key == keys.reference_key or (allowed is not None and key.name not in allowed):
                continue
            section, _, name = key.name.partition(" · ")
            if section in _GROUPS and name:
                yield section, key.name, name, key, "value", 0.0

    seen = set()
    for index, slot in enumerate(obj.material_slots):
        mat = slot.material
        if not mat or mat in seen or not mat.node_tree or not mat.is_editable:
            continue
        seen.add(mat)
        for node in mat.node_tree.nodes:
            if (node.bl_idname not in {"ShaderNodeValue", "ShaderNodeRGB"} or
                    not node.label.startswith(_PREFIX) or "dwh_default" not in node):
                continue
            name = node.label[len(_PREFIX):]
            default = node["dwh_default"]
            if node.bl_idname == "ShaderNodeRGB":
                default = list(default)
                if len(default) == 3:
                    default.append(1.0)
            yield mat.name, f"材质/{index}/{name}", name, node.outputs[0], "default_value", default


def _values(controls):
    values = {}
    for _, uid, _, owner, prop, default in controls:
        value = getattr(owner, prop)
        values[uid] = list(value) if isinstance(default, list) else value
    return json.dumps(values, sort_keys=True, ensure_ascii=False)


def _apply(controls, saved=None):
    # Snapshots live on the mesh object. Only write values to known controls,
    # even when the file contains old or manually edited snapshot data.
    updates = []
    for _, uid, _, owner, prop, default in controls:
        if saved is not None and uid not in saved:
            continue
        value = default if saved is None else saved[uid]
        if isinstance(default, list):
            if not isinstance(value, list) or len(value) != 4 or not all(map(math.isfinite, value)):
                raise ValueError
        elif not math.isfinite(value):
            raise ValueError
        updates.append((owner, prop, value))
    if not updates:
        raise ValueError
    for owner, prop, value in updates:
        setattr(owner, prop, value)


class DWHARM_OT_settings(bpy.types.Operator):
    bl_idname = "dwharm.settings"
    bl_label = "双臂参数"
    bl_options = {'UNDO'}

    action: EnumProperty(items=[
        ('STORE', "记录", "以当前参数覆盖此槽，保存工程时一并保存"),
        ('LOAD', "应用", "恢复记录的形态和材质参数"),
        ('RESET', "复原", "恢复模型初值，保留 A 和 B 两份记录"),
    ])
    slot: EnumProperty(items=[('A', "A", ""), ('B', "B", "")])
    section: StringProperty()

    @classmethod
    def description(cls, context, properties):
        if properties.action == 'RESET':
            return "恢复" + (properties.section or "全部形态和材质") + "的初值，保留 A、B 记录"
        if properties.action == 'LOAD':
            return "应用 " + properties.slot + " 中的形态和材质"
        return "将当前形态和材质存入 " + properties.slot + "，覆盖此槽的旧记录"

    @classmethod
    def poll(cls, context):
        obj = _model(context)
        return obj is not None and obj.is_editable and context.mode == 'OBJECT'

    def execute(self, context):
        obj = _model(context)
        key = _SLOT + self.slot
        controls = list(_controls(obj))
        if self.action == 'STORE':
            obj[key] = _values(controls)
            self.report({'INFO'}, f"已记录 {self.slot}，保存工程后可保留")
        else:
            try:
                if self.action == 'LOAD':
                    saved = json.loads(obj.get(key, ""))
                    if not isinstance(saved, dict):
                        raise ValueError
                    _apply(controls, saved)
                else:
                    _apply(c for c in controls if not self.section or c[0] == self.section)
            except (ValueError, TypeError, OverflowError):
                self.report({'WARNING'}, "找不到匹配的参数或记录无效")
                return {'CANCELLED'}
        return {'FINISHED'}


def _show_camera(context, cam):
    space = context.space_data
    context.scene.camera = space.camera = cam
    space.region_3d.view_camera_offset = (0, 0)
    space.region_3d.view_camera_zoom = 0
    space.region_3d.view_perspective = 'CAMERA'
    context.area.tag_redraw()


class DWHARM_OT_view(bpy.types.Operator):
    bl_idname = "dwharm.view"
    bl_label = "切换双臂机位"
    bl_description = "使用指定相机取景和渲染，再次点当前机位可退出取景"
    bl_options = {'UNDO'}

    camera: StringProperty()

    @classmethod
    def poll(cls, context):
        return context.area is not None and context.area.type == 'VIEW_3D'

    def execute(self, context):
        cam = context.scene.objects.get(self.camera)
        if cam is None or cam not in _views(context.scene):
            return {'CANCELLED'}
        space = context.space_data
        rv = space.region_3d
        if space.camera == cam and rv.view_perspective == 'CAMERA':
            rv.view_perspective = 'PERSP'
            context.area.tag_redraw()
        else:
            _show_camera(context, cam)
        return {'FINISHED'}


def _first_person_camera(scene):
    return next((c for c in scene.objects
                 if c.type == 'CAMERA' and c.get('dwh_arm_fps')), None)


def _shoulder_poses(rig):
    """Check every target before changing a single channel."""
    if not rig or not rig.get("dwh_shoulder_poses"):
        return {}
    try:
        poses = json.loads(rig["dwh_shoulder_poses"])
        result = {}
        for key in _SHOULDERS:
            pose = poses[key]
            if not isinstance(pose, dict) or not pose:
                return {}
            # An incomplete preset could hide a hand-edited rotation.
            if pose.keys() != poses["REST"].keys():
                return {}
            result[key] = {}
            for name, q in pose.items():
                if (name not in rig.pose.bones or not isinstance(q, list) or len(q) != 4
                        or not all(map(math.isfinite, q)) or abs(math.hypot(*q) - 1) > .001):
                    return {}
                result[key][name] = Quaternion(q).normalized()
        return result
    except (TypeError, ValueError, OverflowError, KeyError):
        return {}


def _matches_pose(rig, pose):
    for name, target in pose.items():
        bone = rig.pose.bones[name]
        if bone.rotation_mode == 'QUATERNION':
            local = bone.rotation_quaternion.normalized()
        elif bone.rotation_mode == 'AXIS_ANGLE':
            angle, *axis = bone.rotation_axis_angle
            local = Quaternion(axis, angle)
        else:
            local = bone.rotation_euler.to_quaternion()
        # q and -q represent the same rotation.
        if min((local - target).magnitude, (local + target).magnitude) > .00001:
            return False
    return True


def _pose_locked(context, rig):
    anim = rig.animation_data
    return (not rig.is_editable or rig.data.pose_position == 'REST'
            or context.screen.is_animation_playing
            or (anim and (anim.action or anim.nla_tracks or anim.drivers)))


class DWHARM_OT_shoulders(bpy.types.Operator):
    bl_idname = "dwharm.shoulders"
    bl_label = "预览双肩姿势"
    bl_description = "切换骨骼姿势和取景，保留手型、材质及 A/B 记录"
    bl_options = {'UNDO'}

    preset: EnumProperty(items=[(key, label, "") for key, (label, _) in _SHOULDERS.items()])
    first_person: BoolProperty(default=False, options={'HIDDEN', 'SKIP_SAVE'})
    confirmed: BoolProperty(default=False, options={'HIDDEN', 'SKIP_SAVE'})

    @classmethod
    def poll(cls, context):
        obj = _model(context)
        rig = obj.find_armature() if obj else None
        return bool(context.area and context.area.type == 'VIEW_3D'
                    and context.mode == 'OBJECT' and rig and rig.get("dwh_shoulder_poses"))

    def invoke(self, context, event):
        self.confirmed = False
        rig = _model(context).find_armature()
        poses = _shoulder_poses(rig)
        if poses and not _pose_locked(context, rig) and not any(
                _matches_pose(rig, p) for p in poses.values()):
            self.confirmed = True
            return context.window_manager.invoke_confirm(
                self, event, title="替换手动调整的姿势？",
                message="这会覆盖预览所用骨骼当前的旋转。", confirm_text="切换姿势")
        return self.execute(context)

    def execute(self, context):
        rig = _model(context).find_armature()
        poses = _shoulder_poses(rig)
        if not poses:
            self.report({'WARNING'}, "姿势数据无效或缺少骨骼")
            return {'CANCELLED'}
        if _pose_locked(context, rig):
            self.report({'WARNING'}, "请暂停播放，使用无动画的本地骨架并启用姿态位置")
            return {'CANCELLED'}
        if not self.confirmed and not any(_matches_pose(rig, p) for p in poses.values()):
            self.report({'WARNING'}, "请在双臂面板中确认是否替换手调姿势")
            return {'CANCELLED'}
        for name, q in poses[self.preset].items():
            bone = rig.pose.bones[name]
            bone.rotation_mode = 'QUATERNION'
            bone.rotation_quaternion = q
        number = _SHOULDERS[self.preset][1]
        cam = next((c for c in _views(context.scene) if c["dwh_view"] == number), None)
        if self.first_person and self.preset == 'REACH':
            cam = _first_person_camera(context.scene) or cam
        if cam:
            _show_camera(context, cam)
        return {'FINISHED'}


# NodeSocketFloat has a +/-10000 UI range. Show a bounded slider here, keeping
# the native socket as the only source of truth even after unloading the add-on.
def _bounds(node):
    return node.get("dwh_min", 0.0), node.get("dwh_max", 1.0)


def _get_factor(node):
    lo, hi = _bounds(node)
    return (node.outputs[0].default_value - lo) / (hi - lo) if hi > lo else 0.0


def _set_factor(node, value):
    if node.label.startswith(_PREFIX) and "dwh_default" in node:
        lo, hi = _bounds(node)
        node.outputs[0].default_value = lo + (hi - lo) * min(1.0, max(0.0, value))


class DWHARM_PT_studio(bpy.types.Panel):
    bl_idname = "DWHARM_PT_studio"
    bl_label = "双臂调整"
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = "双臂"

    @classmethod
    def poll(cls, context):
        return any(o.type == 'MESH' and o.get("dwh_arm_studio") == 1
                   for o in context.scene.objects)

    def draw(self, context):
        layout = self.layout
        obj = _model(context)
        if not obj:
            layout.label(text="请先选中要调整的双臂")
            return
        space = context.space_data
        row = layout.row(align=True)
        row.label(text="预览")
        row.prop(space.shading, "type", expand=True, icon_only=True)
        views = _views(context.scene)
        if views:
            grid = layout.grid_flow(columns=min(2, len(views)), even_columns=True, align=True)
            for cam in views:
                chosen = space.camera == cam and space.region_3d.view_perspective == 'CAMERA'
                grid.operator("dwharm.view", text=cam.name, depress=chosen).camera = cam.name
        if not obj.is_editable or context.mode != 'OBJECT':
            layout.label(text="请使用本地模型并切到物体模式")
            return
        rig = obj.find_armature()
        poses = _shoulder_poses(rig)
        if poses:
            row = layout.row(align=True)
            row.operator_context = 'INVOKE_DEFAULT'
            fps = _first_person_camera(context.scene)
            in_fps = bool(fps and space.camera == fps and
                          space.region_3d.view_perspective == 'CAMERA')
            for key, (label, _) in _SHOULDERS.items():
                row.operator("dwharm.shoulders", text=label,
                             depress=_matches_pose(rig, poses[key]) and not in_fps).preset = key
            if fps:
                button = row.operator("dwharm.shoulders", text="第一人称", depress=in_fps)
                button.preset = 'REACH'
                button.first_person = True
        subdiv = next((m for m in obj.modifiers if m.type == 'SUBSURF'), None)
        if subdiv:
            row = layout.row(align=True)
            row.prop(subdiv, "show_viewport", text="预览细分", toggle=True)
            levels = row.row(align=True)
            levels.enabled = subdiv.show_viewport
            levels.prop(subdiv, "levels", text="级别")

        controls = list(_controls(obj))
        current = _values(controls)
        box = layout.box()
        for slot in ('A', 'B'):
            saved = obj.get(_SLOT + slot)
            row = box.row(align=True)
            store = row.operator("dwharm.settings", text="记录 " + slot)
            store.action, store.slot = 'STORE', slot
            read = row.row(align=True)
            read.enabled = bool(saved)
            load = read.operator("dwharm.settings", text="应用 " + slot, depress=saved == current)
            load.action, load.slot = 'LOAD', slot
        box.operator("dwharm.settings", text="恢复全部初值", icon='LOOP_BACK').action = 'RESET'

        groups = {section: [] for section in _GROUPS}
        for section, _, label, owner, prop, default in controls:
            groups.setdefault(section, []).append((label, owner, prop, default))
        for idx, (section, entries) in enumerate(groups.items()):
            if not entries:
                continue
            header, body = layout.panel(f"dwh_arm_group_{idx}", default_closed=False)
            header.label(text=section)
            if body is None:
                continue
            column = body.column(align=True)
            for label, owner, prop, default in entries:
                if prop == "value":
                    column.prop(owner, prop, text=label, slider=True)
                elif isinstance(default, list):
                    row = column.row(align=True)
                    row.label(text=label)
                    row.prop(owner, prop, text="")
                else:
                    column.prop(owner.node, "dwh_arm_factor", text=label, slider=True)
            reset = body.operator("dwharm.settings", text="恢复本组", icon='LOOP_BACK')
            reset.action, reset.section = 'RESET', section


_CLASSES = (DWHARM_OT_settings, DWHARM_OT_view, DWHARM_OT_shoulders, DWHARM_PT_studio)


def register():
    # Re-running a packed Text block should also work if installed from disk.
    installed = getattr(bpy.types, DWHARM_PT_studio.__name__, None)
    if installed and installed.__module__ != "__main__" and __name__ == "__main__":
        return
    for cls in reversed(_CLASSES):
        old = getattr(bpy.types, cls.__name__, None)
        if old:
            bpy.utils.unregister_class(old)
    bpy.types.ShaderNodeValue.dwh_arm_factor = FloatProperty(
        name="材质强度", description="在材质设定范围内调节数值",
        min=0, max=1, get=_get_factor, set=_set_factor, options=set())
    for cls in _CLASSES:
        bpy.utils.register_class(cls)


def unregister():
    for cls in reversed(_CLASSES):
        if getattr(bpy.types, cls.__name__, None) is cls:
            bpy.utils.unregister_class(cls)
    if not hasattr(bpy.types, DWHARM_PT_studio.__name__) and hasattr(bpy.types.ShaderNodeValue, "dwh_arm_factor"):
        del bpy.types.ShaderNodeValue.dwh_arm_factor


def _show_studio():
    # The sidebar has to be drawn once before Blender can select its tab.
    context = bpy.context
    if not context.window or not _model(context):
        return None
    for area in context.window.screen.areas:
        if area.type != 'VIEW_3D':
            continue
        area.spaces.active.show_region_ui = True
        ui = next((r for r in area.regions if r.type == 'UI'), None)
        if ui and hasattr(ui, "active_panel_category"):
            try:
                ui.active_panel_category = "双臂"
            except (AttributeError, RuntimeError, TypeError, ValueError):
                # On older versions the user can click the tab manually.
                pass
        area.tag_redraw()
    return None


if __name__ == "__main__":
    register()
    if not bpy.app.background:
        bpy.app.timers.register(_show_studio, first_interval=.65)
