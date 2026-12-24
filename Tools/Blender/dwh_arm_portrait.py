# SPDX-License-Identifier: GPL-3.0-or-later
"""Blender add-on, also runnable from the Text Editor in the arm study."""

bl_info = {
    "name": "Dark Woods Hunter · 双臂精修",
    "author": "Dark Woods Hunter",
    "version": (2, 0, 0),
    "blender": (4, 2, 0),
    "location": "3D 视图 > N > 写实双臂",
    "description": "调整双臂比例、手指、姿势及材质，对比两套参数、导入导出造型",
    "category": "3D View",
}

import json
import math
import os
from pathlib import Path
import tempfile

import bpy
from bpy.props import BoolProperty, EnumProperty, FloatProperty, StringProperty
from mathutils import Quaternion
from bpy_extras.io_utils import ExportHelper, ImportHelper


_GROUPS = ("臂部", "手部", "手指", "姿势")
_PREFIX = "调节 · "
_SLOT = "_dwh_arm_snapshot_"
_SHOULDERS = {"REST": ("自然", 3), "REACH": ("前伸", 11), "RAISE": ("抬臂", 12)}
_VIEW_POSE = {number: key for key, (_, number) in _SHOULDERS.items()}
_VIEW_POSE[14] = 'REACH'
_BODY = (
    "臂部 · 肩头饱满度", "臂部 · 上臂围度", "臂部 · 前臂围度", "臂部 · 腕部围度",
    "臂部 · 肌肉线条", "手部 · 手掌宽度", "手部 · 掌心厚度", "手部 · 腕骨轮廓",
    "手部 · 掌背肌腱", "手指 · 整体修长", "手指 · 手指粗细", "手指 · 指节轮廓",
)
_GESTURE = tuple("姿势 · " + label for label in
                 ("张开手指", "左手微屈", "右手微屈", "左手放松", "右手放松"))
_SHAPES = {
    "BASE": ("原型", ()),
    "SLIM": ("纤细", (-.15, -.32, -.28, -.22, -.13, -.24, -.12, .14, .08, .21, -.22, -.05)),
    "SPORT": ("运动", (.23, .24, .18, .12, .40, .13, .14, .14, .23, -.04, .10, .17)),
}
_GESTURES = {
    "FLAT": ("平展", (0, 0, 0, 0, 0)),
    "OPEN": ("舒展", (.52, 0, 0, 0, 0)),
    "RELAX": ("放松", (0, 0, 0, 1, .63)),
    "CURL": ("微屈", (0, .64, .68, 0, 0)),
}


def _preset_values(style, controls):
    if style in _GESTURES:
        return dict(zip(_GESTURE, _GESTURES[style][1]))
    defaults = {uid: default for _, uid, _, _, _, default in controls}
    values = {uid: defaults[uid] for uid in _BODY if uid in defaults}
    values.update(zip(_BODY, _SHAPES[style][1]))
    for uid in ("臂部 · 上臂肌形", "臂部 · 前臂肌形"):
        if uid in defaults:
            values[uid] = .40 if style == 'SPORT' else defaults[uid]
    return values


def _model(context):
    """Don't silently pick a different model when several studies are open."""
    active = context.active_object
    candidates = [o for o in context.scene.objects
                  if o.type == 'MESH' and o.get("dwh_arm_studio") == 1]
    if active in candidates:
        return active
    return candidates[0] if len(candidates) == 1 else None


def _views(scene):
    return sorted((o for o in scene.objects if o.type == 'CAMERA' and not o.get("dwh_arm_fps") and
                   isinstance(o.get("dwh_view"), (int, float))),
                  key=lambda o: (o["dwh_view"], o.name))


def _controls(obj):
    """Yield group, stable ID, display name, RNA owner, property, default."""
    keys = obj.data.shape_keys
    allowed = obj.get("dwh_arm_keys")
    try:
        defaults = json.loads(obj.get("dwh_arm_defaults", "{}"))
        if not isinstance(defaults, dict):
            defaults = {}
    except (TypeError, ValueError, RecursionError):
        defaults = {}
    if keys and keys.use_relative and keys.is_editable:
        for key in keys.key_blocks:
            if key == keys.reference_key or (allowed is not None and key.name not in allowed):
                continue
            section, _, name = key.name.partition(" · ")
            if section in _GROUPS and name:
                yield section, key.name, name, key, "value", defaults.get(key.name, 0.0)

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


def _read(controls):
    values = {}
    for _, uid, _, owner, prop, default in controls:
        value = getattr(owner, prop)
        values[uid] = list(value) if isinstance(default, list) else value
    return values


def _values(controls):
    return json.dumps(_read(controls), sort_keys=True, ensure_ascii=False)


def _number(value, low, high):
    # Allow single-precision round-off at slider endpoints, never booleans.
    if (type(value) not in (int, float) or not math.isfinite(value)
            or not low - 1e-6 <= value <= high + 1e-6):
        raise ValueError("数值无效或超出范围")
    return min(high, max(low, value))


def _validated(controls, saved):
    # Snapshots live on the mesh object. Only write values to known controls,
    # even when the file contains old or manually edited snapshot data.
    updates = []
    for _, uid, _, owner, prop, default in controls:
        if saved is not None and uid not in saved:
            continue
        value = default if saved is None else saved[uid]
        if isinstance(default, list):
            if not isinstance(value, list) or len(value) != 4:
                raise ValueError("颜色必须含四个分量")
            value = [_number(x, 0, 16 if i < 3 else 1) for i, x in enumerate(value)]
        elif prop == "value":
            value = _number(value, owner.slider_min, owner.slider_max)
        else:
            value = _number(value, *_bounds(owner.node))
        updates.append((owner, prop, value))
    if not updates:
        raise ValueError("没有匹配参数")
    return updates


def _apply(controls, saved=None):
    updates = _validated(controls, saved)
    for owner, prop, value in updates:
        setattr(owner, prop, value)


def _editable(context):
    obj = _model(context)
    return obj is not None and obj.is_editable and context.mode == 'OBJECT'


class DWHPORTRAIT_OT_preset(bpy.types.Operator):
    bl_idname = "dwhportrait.preset"
    bl_label = "试用造型"
    bl_options = {'UNDO'}

    style: EnumProperty(items=[
        (key, name, "") for key, (name, _) in {**_SHAPES, **_GESTURES}.items()])

    @classmethod
    def poll(cls, context):
        return _editable(context)

    @classmethod
    def description(cls, context, properties):
        if properties.style in _GESTURES:
            return "仅切换手势，不改变比例、骨骼或材质"
        return "只切换体型，保留单指长度、指甲、手势和材质"

    def execute(self, context):
        controls = list(_controls(_model(context)))
        try:
            _apply(controls, _preset_values(self.style, controls))
        except (ValueError, OverflowError, TypeError):
            self.report({'WARNING'}, "模型参数与造型不匹配")
            return {'CANCELLED'}
        return {'FINISHED'}


_FORMAT = "DWH.Arms.Portrait/1"
_LIMIT = 65536


def _unique(items):
    result = dict(items)
    if len(items) != len(result):
        raise ValueError("文件含重复参数")
    return result


def _preset_path(path):
    dest = Path(bpy.path.abspath(path))
    if dest.suffix.lower() != ".json":
        raise ValueError("文件扩展名须为 .json")
    return dest


def _load_file(src, controls):
    if not src.is_file():
        raise ValueError("请选择造型文件")
    with src.open("rb") as stream:
        data = stream.read(_LIMIT + 1)
    if len(data) > _LIMIT:
        raise ValueError("造型文件超过 64 KB")
    doc = json.loads(data.decode("utf-8-sig"), object_pairs_hook=_unique)
    if not isinstance(doc, dict) or doc.get("format") != _FORMAT:
        raise ValueError("请选择写实双臂工具导出的造型")
    values = doc.get("values")
    # Older exports can omit controls added to a newer model.
    if not isinstance(values, dict) or not values or values.keys() - {c[1] for c in controls}:
        raise ValueError("文件与当前模型的参数不匹配")
    _apply(controls, values)
    return len(values)


def _save_file(dest, controls):
    values = _read(controls)
    _validated(controls, values)
    doc = json.dumps({"format": _FORMAT, "values": values}, indent=2,
                     ensure_ascii=False, allow_nan=False) + "\n"
    if len(doc.encode("utf-8")) > _LIMIT:
        raise ValueError("造型文件超过 64 KB")
    # Write beside the destination so a failed save preserves the old preset.
    tmp = tempfile.NamedTemporaryFile(dir=dest.parent, mode="w", encoding="utf-8",
                                      delete=False)
    try:
        with tmp:
            tmp.write(doc)
        os.replace(tmp.name, dest)
    finally:
        Path(tmp.name).unlink(missing_ok=True)


class DWHPORTRAIT_OT_save_json(bpy.types.Operator, ExportHelper):
    bl_idname = "dwhportrait.save_json"
    bl_label = "导出造型"
    bl_description = "将当前形体、手势和材质保存到 JSON。机位、骨骼与 A/B 记录留在工程内"
    filename_ext = ".json"
    filter_glob: StringProperty(default="*.json", options={'HIDDEN'})

    @classmethod
    def poll(cls, context):
        return _editable(context)

    def execute(self, context):
        if not _editable(context):
            return {'CANCELLED'}
        try:
            _save_file(_preset_path(self.filepath), list(_controls(_model(context))))
        except (ValueError, TypeError, OSError, OverflowError) as exc:
            self.report({'WARNING'}, f"导出失败，{exc}")
            return {'CANCELLED'}
        self.report({'INFO'}, "已导出当前造型")
        return {'FINISHED'}


class DWHPORTRAIT_OT_load_json(bpy.types.Operator, ImportHelper):
    bl_idname = "dwhportrait.load_json"
    bl_label = "导入造型"
    bl_description = "从 JSON 导入形体、手势和材质。保留当前机位、骨骼与 A/B 记录"
    bl_options = {'UNDO'}
    filename_ext = ".json"
    filter_glob: StringProperty(default="*.json", options={'HIDDEN'})

    @classmethod
    def poll(cls, context):
        return _editable(context)

    def execute(self, context):
        if not _editable(context):
            return {'CANCELLED'}
        try:
            n = _load_file(_preset_path(self.filepath), list(_controls(_model(context))))
        except (json.JSONDecodeError, UnicodeError, RecursionError, OverflowError, TypeError):
            self.report({'WARNING'}, "造型文件格式无效，请选择工具导出的 JSON 文件")
            return {'CANCELLED'}
        except (ValueError, OSError) as exc:
            self.report({'WARNING'}, f"导入失败，{exc}")
            return {'CANCELLED'}
        self.report({'INFO'}, f"已导入 {n} 项参数，A/B 记录保留")
        return {'FINISHED'}


class DWHPORTRAIT_OT_settings(bpy.types.Operator):
    bl_idname = "dwhportrait.settings"
    bl_label = "双臂参数"
    bl_options = {'UNDO'}

    action: EnumProperty(items=[
        ('STORE', "记录", "以当前参数覆盖此槽，保存工程时一并保存"),
        ('LOAD', "应用", "恢复记录的形态和材质参数"),
        ('RESET', "复原", "恢复模型初值，保留 A 和 B 两份记录"),
    ])
    slot: EnumProperty(items=[('A', "A", ""), ('B', "B", "")])
    section: StringProperty(options={'SKIP_SAVE'})
    control: StringProperty(options={'SKIP_SAVE'})

    @classmethod
    def description(cls, context, properties):
        if properties.action == 'RESET':
            if properties.control:
                return "仅恢复这一项的初值"
            return "恢复" + (properties.section or "全部形态和材质") + "的初值，保留 A、B 记录"
        if properties.action == 'LOAD':
            return "应用 " + properties.slot + " 中的形态和材质"
        return "将当前形态和材质存入 " + properties.slot + "，覆盖此槽的旧记录"

    @classmethod
    def poll(cls, context):
        return _editable(context)

    def execute(self, context):
        obj = _model(context)
        key = _SLOT + self.slot
        controls = list(_controls(obj))
        if self.action == 'STORE':
            try:
                _validated(controls, _read(controls))
            except (ValueError, TypeError, OverflowError):
                self.report({'WARNING'}, "当前参数超出可调范围，保留原记录")
                return {'CANCELLED'}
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
                    _apply(c for c in controls if (not self.section or c[0] == self.section)
                           and (not self.control or c[1] == self.control))
            except (ValueError, TypeError, OverflowError, RecursionError):
                self.report({'WARNING'}, "找不到匹配的参数或记录无效")
                return {'CANCELLED'}
        return {'FINISHED'}


def _show_camera(context, cam):
    space = context.space_data
    context.scene.camera = space.camera = cam
    # Match the master layout. Keep the right hand clear of the editing sidebar.
    space.region_3d.view_camera_offset = (.087 if space.show_region_ui else 0, 0)
    space.region_3d.view_camera_zoom = 3
    space.region_3d.view_perspective = 'CAMERA'
    context.area.tag_redraw()


class DWHPORTRAIT_OT_view(bpy.types.Operator):
    bl_idname = "dwhportrait.view"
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
        elif cam["dwh_view"] in _VIEW_POSE and bpy.ops.dwhportrait.shoulders.poll():
            # Direct Python calls follow the same guarded pose change as the UI.
            return bpy.ops.dwhportrait.shoulders(
                preset=_VIEW_POSE[cam["dwh_view"]], override_camera=cam.name)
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


class DWHPORTRAIT_OT_shoulders(bpy.types.Operator):
    bl_idname = "dwhportrait.shoulders"
    bl_label = "预览双肩姿势"
    bl_description = "切换骨骼姿势和取景，保留手型、材质及 A/B 记录"
    bl_options = {'UNDO'}

    preset: EnumProperty(items=[(key, label, "") for key, (label, _) in _SHOULDERS.items()])
    first_person: BoolProperty(default=False, options={'HIDDEN', 'SKIP_SAVE'})
    override_camera: StringProperty(options={'HIDDEN', 'SKIP_SAVE'})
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
            self.report({'WARNING'}, "请在写实双臂面板中确认是否替换手调姿势")
            return {'CANCELLED'}
        number = _SHOULDERS[self.preset][1]
        cam = next((c for c in _views(context.scene) if c["dwh_view"] == number), None)
        if self.override_camera:
            cam = context.scene.objects.get(self.override_camera)
            if cam not in _views(context.scene) or _VIEW_POSE.get(cam["dwh_view"]) != self.preset:
                return {'CANCELLED'}
        elif self.first_person and self.preset == 'REACH':
            cam = _first_person_camera(context.scene) or cam
        for name, q in poses[self.preset].items():
            bone = rig.pose.bones[name]
            bone.rotation_mode = 'QUATERNION'
            bone.rotation_quaternion = q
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


def _same(a, b):
    if isinstance(b, list):
        return all(abs(x - y) < 1e-6 for x, y in zip(a, b))
    return abs(a - b) < 1e-6


def _draw_styles(layout, controls, current, options):
    row = layout.row(align=True)
    for style, (label, _) in options.items():
        vals = _preset_values(style, controls)
        chosen = bool(vals) and all(key in current and _same(current[key], v)
                                    for key, v in vals.items())
        row.operator("dwhportrait.preset", text=label, depress=chosen).style = style


class DWHPORTRAIT_PT_studio(bpy.types.Panel):
    bl_idname = "DWHPORTRAIT_PT_studio"
    bl_label = "双臂精修"
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    bl_category = "写实双臂"

    @classmethod
    def poll(cls, context):
        return any(o.type == 'MESH' and o.get("dwh_arm_studio") == 1
                   for o in context.scene.objects)

    def draw(self, context):
        layout = self.layout
        obj = _model(context)
        if not obj:
            layout.label(text="请先选中要调整的写实双臂")
            return
        space = context.space_data
        row = layout.row(align=True)
        row.label(text="预览")
        row.prop(space.shading, "type", expand=True, icon_only=True)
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
                row.operator("dwhportrait.shoulders", text=label,
                             depress=_matches_pose(rig, poses[key]) and not in_fps).preset = key
            if fps:
                button = row.operator("dwhportrait.shoulders", text="第一人称", depress=in_fps)
                button.preset = 'REACH'
                button.first_person = True
        views = _views(context.scene)
        if views:
            grid = layout.grid_flow(columns=2, even_columns=True, align=True)
            grid.operator_context = 'INVOKE_DEFAULT'
            for cam in views:
                chosen = space.camera == cam and space.region_3d.view_perspective == 'CAMERA'
                pose = _VIEW_POSE.get(cam["dwh_view"])
                text = " ".join(cam.name.split()).replace(" · ", " ")
                if not chosen and pose in poses:
                    button = grid.operator("dwhportrait.shoulders", text=text)
                    button.preset, button.override_camera = pose, cam.name
                else:
                    grid.operator("dwhportrait.view", text=text, depress=chosen).camera = cam.name
        subdiv = next((m for m in obj.modifiers if m.type == 'SUBSURF'), None)
        if subdiv:
            row = layout.row(align=True)
            row.prop(subdiv, "show_viewport", text="预览细分", toggle=True)
            levels = row.row(align=True)
            levels.enabled = subdiv.show_viewport
            levels.prop(subdiv, "levels", text="级别")

        controls = list(_controls(obj))
        current = _read(controls)
        snapshot = _values(controls)
        layout.separator()
        _draw_styles(layout, controls, current, _SHAPES)
        _draw_styles(layout, controls, current, _GESTURES)
        box = layout.box()
        for slot in ('A', 'B'):
            saved = obj.get(_SLOT + slot)
            row = box.row(align=True)
            read = row.row(align=True)
            read.enabled = bool(saved)
            load = read.operator("dwhportrait.settings", text="应用 " + slot, depress=saved == snapshot)
            load.action, load.slot = 'LOAD', slot
            store = row.operator("dwhportrait.settings", text="记录 " + slot)
            store.action, store.slot = 'STORE', slot
        row = box.row(align=True)
        row.operator_context = 'INVOKE_DEFAULT'
        row.operator("dwhportrait.load_json", icon='IMPORT')
        row.operator("dwhportrait.save_json", icon='EXPORT')
        box.operator("dwhportrait.settings", text="恢复形态与材质", icon='LOOP_BACK').action = 'RESET'

        groups = {section: [] for section in _GROUPS}
        for section, uid, label, owner, prop, default in controls:
            groups.setdefault(section, []).append((uid, label, owner, prop, default))
        for idx, (section, entries) in enumerate(groups.items()):
            if not entries:
                continue
            header, body = layout.panel(f"dwh_portrait_group_{idx}", default_closed=idx > 0)
            header.label(text=section)
            if body is None:
                continue
            column = body.column(align=True)
            for uid, label, owner, prop, default in entries:
                row = column.row(align=True)
                if prop == "value":
                    row.prop(owner, prop, text=label, slider=True)
                elif isinstance(default, list):
                    row.label(text=label)
                    row.prop(owner, prop, text="")
                else:
                    row.prop(owner.node, "dwh_portrait_factor", text=label, slider=True)
                button = row.row(align=True)
                button.enabled = not _same(current[uid], default)
                reset = button.operator("dwhportrait.settings", text="", icon='LOOP_BACK')
                reset.action, reset.control = 'RESET', uid
            reset = body.operator("dwhportrait.settings", text="恢复本组", icon='LOOP_BACK')
            reset.action, reset.section = 'RESET', section


_CLASSES = (DWHPORTRAIT_OT_settings, DWHPORTRAIT_OT_view, DWHPORTRAIT_OT_shoulders,
            DWHPORTRAIT_OT_preset, DWHPORTRAIT_OT_load_json, DWHPORTRAIT_OT_save_json,
            DWHPORTRAIT_PT_studio)


def register():
    # Re-running a packed Text block should also work if installed from disk.
    installed = getattr(bpy.types, DWHPORTRAIT_PT_studio.__name__, None)
    if installed and installed.__module__ != "__main__" and __name__ == "__main__":
        return
    for cls in reversed(_CLASSES):
        old = getattr(bpy.types, cls.__name__, None)
        if old:
            bpy.utils.unregister_class(old)
    bpy.types.ShaderNodeValue.dwh_portrait_factor = FloatProperty(
        name="材质强度", description="在材质设定范围内调节数值",
        min=0, max=1, get=_get_factor, set=_set_factor, options=set())
    for cls in _CLASSES:
        bpy.utils.register_class(cls)


def unregister():
    for cls in reversed(_CLASSES):
        if getattr(bpy.types, cls.__name__, None) is cls:
            bpy.utils.unregister_class(cls)
    if not hasattr(bpy.types, DWHPORTRAIT_PT_studio.__name__) and hasattr(bpy.types.ShaderNodeValue, "dwh_portrait_factor"):
        del bpy.types.ShaderNodeValue.dwh_portrait_factor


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
                ui.active_panel_category = "写实双臂"
            except (AttributeError, RuntimeError, TypeError, ValueError):
                # On older versions the user can click the tab manually.
                pass
        area.tag_redraw()
    return None


if __name__ == "__main__":
    register()
    if not bpy.app.background:
        bpy.app.timers.register(_show_studio, first_interval=.65)
