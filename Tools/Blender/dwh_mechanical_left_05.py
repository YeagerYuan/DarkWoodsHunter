"""Mechanical Left 05. Local, opt-in Blender 5.3 viewport tools for the paired master files."""
import math

import bpy
from bpy.props import EnumProperty, FloatProperty, IntProperty, PointerProperty, StringProperty
from mathutils import Euler

CTRL = "Arms05_CTRL"
RIG = "Arms05"
ACTION = "L05 · 左手联动检查"
STORED = "_L05_linked_animation"
SAVED_FRAME = "_L05_scene_frame"
SAVED_KEY = "_L05_auto_key"
VISIBILITY = "_L05_previous_visibility"
POSES = (("放松", 1), ("展指", 22), ("收掌", 46), ("捏合", 81), ("握拳", 126),
         ("屈腕", 167), ("伸腕", 201), ("桡偏", 226), ("尺偏", 248), ("旋前", 282),
         ("旋后", 321), ("屈肘", 360))
GROUPS = (("ALL", "完整左臂", ""), ("SHELL", "前臂外壳", ""), ("DRIVE", "前臂传动", ""),
          ("ELBOW", "肘部总成", ""), ("RAIL", "滑座与导轨", ""), ("WRIST", "腕轴与销", ""),
          ("HAND", "手掌和五指", ""), ("ARCH", "掌弓传动", ""), ("PINCH", "拇指与食指", ""),
          ("INDEX", "食指铰链", ""))


def asset(scene):
    return (scene.get("闭合分件数") == 175 and scene.objects.get(CTRL) is not None
            and scene.objects.get(RIG) is not None and len(scene.objects[RIG].data.bones) == 58)


def pieces(scene):
    return {ob["L05"]: ob for ob in scene.objects if ob.type == 'MESH' and "L05" in ob}


def section(key, obj):
    i = obj["L05"]
    return {"ALL": True, "SHELL": i <= 23, "DRIVE": 24 <= i <= 49 or 67 <= i <= 71 or 166 <= i <= 171,
            "ELBOW": 50 <= i <= 66 or 162 <= i <= 165, "RAIL": i in (57, 58, 59, 61),
            "WRIST": 67 <= i <= 71 or 166 <= i <= 171, "HAND": 67 <= i <= 161 or i >= 166,
            "ARCH": 119 <= i <= 140 or 148 <= i <= 153 or i in (158,159) or i >= 172,
            "PINCH": "食指" in obj.name or "拇指" in obj.name, "INDEX": "食指" in obj.name}[key]


def rest_angle(rig):
    bones = rig.data.bones
    return math.degrees(bones["upperarm_l"].matrix_local.to_3x3().col[1].angle(bones["lowerarm_l"].matrix_local.to_3x3().col[1]))


def show_objects(ctx, ids=None):
    """Only temporary visibility. No change to render flags or collection membership."""
    s = ctx.scene
    items = pieces(s)
    if ids is None:
        if VISIBILITY in s:
            hidden = set(s[VISIBILITY].split(","))
            for i, obj in items.items():
                obj.hide_set(str(i) in hidden)
            del s[VISIBILITY]
        return
    if VISIBILITY not in s:
        s[VISIBILITY] = ",".join(str(i) for i, ob in items.items() if ob.hide_get())
    for i, ob in items.items():
        ob.hide_set(i not in ids)


def update_pose(p, ctx):
    """Read the authored closing sequence, with no edits to any F-curve."""
    s = p.id_data
    ctrl = s.objects.get(CTRL)
    if not ctrl or not ctrl.get(STORED) or ctrl.animation_data.action:
        return
    src = ctrl[STORED]
    bag = src.layers[0].strips[0].channelbag(src.slots[0])
    # The stops include the delayed final flexion of the distal phalanges.
    start, end = {"FIST": (97, 126), "PINCH": (59, 81), "CUP": (59, 46), "OPEN": (5, 22), "FLAT": (1, 1)}[p.grip]
    t = start + (end - start) * p.closure * .01
    for f in bag.fcurves:
        name = f.data_path.split('"')[1]
        if not name.startswith(("palm", "f_", "thumb")):
            continue
        rot = getattr(ctrl.pose.bones[name], f.data_path.rsplit(".", 1)[1])
        rot[f.array_index] = f.evaluate(t)
    if p.grip == 'FLAT':
        # Straighten each hinge separately to retain clearance between the fork housings.
        hinges = ((1,0,-7), (0,0,-11), (0,0,-4), (-12,0,-9), (1,0,-9), (0,0,-3),
                  (-14,0,-8), (-6,0,-10), (-2,0,-3), (-19,0,-8), (-6,0,-8), (-4,0,-3),
                  (1,0,-7), (0,0,10), (0,0,7), (0,0,0))
        keys = [finger + '.%02d.L' % joint
                for finger in ('f_index','f_middle','f_ring','f_pinky','thumb')
                for joint in (1,2,3)] + ['palm.L']
        for key, angles in zip(keys, hinges):
            bone = ctrl.pose.bones[key]
            target = Euler(tuple(map(math.radians, angles)), 'XYZ').to_quaternion()
            q = bone.matrix_basis.to_quaternion().slerp(target, p.closure * .01)
            bone.matrix_basis = q.to_matrix().to_4x4()
    wrist = Euler(tuple(map(math.radians, (p.deviation, p.roll, p.flexion))), "XYZ")
    ctrl.pose.bones["hand_fk.L"].rotation_quaternion = wrist.to_quaternion()
    elbow = ctrl.pose.bones["forearm_fk.L"]
    elbow.rotation_euler = (0., 0., math.radians(p.bend - rest_angle(s.objects[RIG])))
    ctrl.update_tag()


def begin_preview(ctx):
    sc = ctx.scene
    ctrl = sc.objects[CTRL]
    src = ctrl.animation_data.action
    if not src or not src.name.startswith(ACTION) or ctrl.get(STORED):
        raise ValueError("请先切回原始「左手联动检查」动作。")
    if ctx.screen and ctx.screen.is_animation_playing:
        bpy.ops.screen.animation_cancel(restore_frame=False)
    sc[SAVED_FRAME] = float(sc.frame_current) + sc.frame_subframe
    sc[SAVED_KEY] = int(sc.tool_settings.use_keyframe_insert_auto)
    sc.tool_settings.use_keyframe_insert_auto = False
    ctrl[STORED] = src
    ctrl.animation_data.action = None
    update_pose(sc.l05_controls, ctx)


def end_preview(ctx):
    sc = ctx.scene
    ctrl = sc.objects[CTRL]
    if not ctrl.get(STORED):
        return
    if ctrl.animation_data.action:
        raise ValueError("试姿期间已指定新动作。请先保存并取消关联新动作，再恢复原动画。")
    src = ctrl[STORED]
    ctrl.animation_data.action = src
    ctrl.animation_data.action_slot = src.slots[0]
    old = sc.get(SAVED_FRAME, 1.)
    sc.tool_settings.use_keyframe_insert_auto = bool(sc.get(SAVED_KEY, 0))
    del ctrl[STORED]
    for field in (SAVED_FRAME, SAVED_KEY):
        if field in sc:
            del sc[field]
    sc.frame_set(math.floor(old), subframe=old - math.floor(old))


class L05_Controls(bpy.types.PropertyGroup):
    part: IntProperty(name="零件号", default=117, min=1, max=175)
    region: EnumProperty(name="组件", items=GROUPS, default='DRIVE')
    grip: EnumProperty(name="手指", items=(("FIST","抓握","从预握到握拳"), ("PINCH","捏合","拇指、食指对指"),
                       ("CUP","收掌","弯曲掌弓"), ("OPEN","展指","张开五指"),
                       ("FLAT","并指","四指逐节收拢，对照正投影视图")), update=update_pose)
    closure: FloatProperty(name="幅度 %", default=60, min=0, max=100, precision=1, update=update_pose)
    bend: FloatProperty(name="屈肘 °", default=12.5, min=7, max=150, precision=1, update=update_pose)
    flexion: FloatProperty(name="腕屈伸 °", min=-47, max=52, precision=1, update=update_pose)
    deviation: FloatProperty(name="腕侧偏 °", min=-17, max=23, precision=1, update=update_pose)
    roll: FloatProperty(name="前臂旋转 °", min=-75, max=75, precision=1, update=update_pose)


def fit_selection(ctx):
    if not ctx.area or ctx.area.type != 'VIEW_3D':
        return
    window = next((r for r in ctx.area.regions if r.type=='WINDOW'), None)
    if window:
        with ctx.temp_override(region=window):
            bpy.ops.view3d.view_selected(use_all_regions=False)


def select_objects(ctx, ids, isolate):
    if ctx.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    if isolate:
        show_objects(ctx, ids)
    else:
        show_objects(ctx)
    bpy.ops.object.select_all(action='DESELECT')
    items = pieces(ctx.scene)
    for i in ids:
        items[i].hide_set(False)
        items[i].select_set(True)
    ctx.view_layer.objects.active = items[min(ids)]
    if ctx.space_data and ctx.area and ctx.area.type == 'VIEW_3D':
        ctx.space_data.overlay.show_overlays = True
        ctx.space_data.overlay.show_floor = False
        ctx.space_data.overlay.show_axis_x = False
        ctx.space_data.overlay.show_axis_y = False
        ctx.space_data.overlay.show_cursor = False
        ctx.space_data.overlay.show_relationship_lines = False
    ctx.view_layer.update()
    fit_selection(ctx)


def pose_rig(ctx, kind):
    if ctx.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    sc = ctx.scene
    for key in (RIG, CTRL):
        sc.objects[key].hide_set(key != kind)
    if ctx.area and ctx.area.type=='VIEW_3D':
        ctx.space_data.overlay.show_overlays = bool(kind)
        ctx.space_data.show_gizmo = bool(kind)
    if not kind:
        return
    ob = sc.objects[kind]
    ob.select_set(True)
    ctx.view_layer.objects.active = ob
    ctx.view_layer.update()
    if kind == CTRL:
        bpy.ops.object.mode_set(mode='POSE')
        bpy.ops.pose.select_all(action='DESELECT')
        key = ob.data.bones["hand_fk.L"]
        ob.pose.bones[key.name].select = True
        ob.data.bones.active = key


class L05_OT_inspect(bpy.types.Operator):
    bl_idname = "l05.inspect"
    bl_label = "机械左手 · 观察与试姿"
    bl_options = {'UNDO'}
    op: StringProperty()
    number: IntProperty()

    @classmethod
    def poll(cls, ctx):
        return ctx.scene and asset(ctx.scene) and ctx.mode in {'POSE','OBJECT'}

    def execute(self, ctx):
        s, task = ctx.scene, self.op
        q = s.l05_controls
        try:
            if task == 'FRAME':
                end_preview(ctx)
                s.frame_set(self.number)
            elif task == 'PLAY':
                end_preview(ctx)
                bpy.ops.screen.animation_play()
            elif task == 'START':
                begin_preview(ctx)
            elif task == 'RESTORE':
                end_preview(ctx)
            elif task == 'REFERENCE':
                if not s.objects[CTRL].get(STORED):
                    begin_preview(ctx)
                q.grip = 'FLAT'
                q.closure = 100
                q.bend = rest_angle(s.objects[RIG])
                q.deviation = q.roll = 0
                q.flexion = -8.7
            elif task == 'ZERO':
                q.bend = rest_angle(s.objects[RIG])
                q.flexion = q.deviation = q.roll = 0
            elif task in ('RIG','CTRL','MODEL'):
                pose_rig(ctx, dict(RIG=RIG, CTRL=CTRL, MODEL="")[task])
            elif task in ('SELECT','SOLO','ZONE','LINK'):
                items = pieces(s)
                if task == 'ZONE':
                    ids = {i for i, ob in items.items() if section(q.region, ob)}
                elif task == 'LINK':
                    k = ctx.active_object.get('两端联动')
                    ids = {i for i, ob in items.items() if ob.get('两端联动') == k and k}
                else:
                    ids = {q.part}
                if ids:
                    select_objects(ctx, ids, task != 'SELECT')
            elif task == 'FROM':
                q.part = ctx.active_object["L05"]
            elif task == 'SHOW':
                show_objects(ctx)
                pose_rig(ctx, "")
            elif task == 'CAM':
                camera = next(o for o in s.objects if o.type == 'CAMERA' and o.name.startswith(f'P{self.number:02d} '))
                s.camera = camera
                if ctx.area and ctx.area.type == 'VIEW_3D':
                    ctx.space_data.camera = camera
                    ctx.space_data.region_3d.view_perspective = 'CAMERA'
                    ctx.space_data.region_3d.view_camera_zoom = 0
                    ctx.space_data.region_3d.view_camera_offset = (0,0)
        except (RuntimeError, ValueError, KeyError, StopIteration) as exc:
            self.report({'ERROR'}, str(exc) or "此工程中没有对应的检视机位。")
            return {'CANCELLED'}
        return {'FINISHED'}


def button(row, text, task, n=0, active=False):
    x = row.operator("l05.inspect", text=text, depress=active)
    x.op = task
    x.number = n


class L05_PT_main(bpy.types.Panel):
    bl_label = "机械左手  /  05"
    bl_idname = "L05_PT_main"
    bl_category = "机械左手"
    bl_space_type, bl_region_type = 'VIEW_3D', 'UI'

    @classmethod
    def poll(cls, ctx):
        return asset(ctx.scene)

    def draw(self, ctx):
        u, s = self.layout, ctx.scene
        ctrl, rig = s.objects[CTRL], s.objects[RIG]
        manual = bool(ctrl.get(STORED))
        label = "烘焙低模" if "目标" in s["用途"] else "硬表面高模"
        u.label(text=f'{label}   ·   175 件   ·   {s["三角形数"]:,} 三角面')
        row = u.row(align=True)
        for name, task in (("纯模型","MODEL"),("控制器","CTRL"),("游戏骨","RIG")):
            button(row, name, task)
        grid = u.grid_flow(columns=3, even_columns=True, align=True)
        for name, at in POSES:
            button(grid, name, 'FRAME', at, not manual and s.frame_current==at)
        row = u.row(align=True)
        button(row, "播放 / 暂停", 'PLAY')
        button(row, "恢复动画" if manual else "手动试姿", 'RESTORE' if manual else 'START', active=manual)
        button(u, "并指 · 对照三视图", 'REFERENCE')
        if manual:
            box = u.box()
            p = s.l05_controls
            box.prop(p,'grip')
            for name in ("closure","bend","flexion","deviation","roll"):
                box.prop(p,name,slider=True)
            button(box,"腕肘复位","ZERO")
            box.label(text="临时试姿，可自行检查极限干涉。")
            box.label(text="编辑动作前请先恢复动画。")
        a = math.degrees(rig.pose.bones["upperarm_l"].vector.angle(rig.pose.bones["lowerarm_l"].vector))
        slide = 47.5 * min(max((a-101)/49, 0), 1)**2
        u.label(text=f"屈肘 {a:.1f}°     滑座退让 {slide:.1f} mm")


class L05_PT_piece(bpy.types.Panel):
    bl_label = "分件检查"
    bl_idname = "L05_PT_piece"
    bl_category = "机械左手"
    bl_space_type, bl_region_type = 'VIEW_3D', 'UI'

    @classmethod
    def poll(cls, ctx):
        return asset(ctx.scene)

    def draw(self, ctx):
        u, s = self.layout, ctx.scene
        q = s.l05_controls
        row = u.row(align=True)
        row.prop(q,"region",text="")
        button(row,"单看组件","ZONE")
        u.prop(q,"part")
        row = u.row(align=True)
        button(row,"选中","SELECT")
        button(row,"单看此件","SOLO")
        button(row,"退出隔离","SHOW")
        o = ctx.active_object
        if VISIBILITY in s:
            u.label(text="仅隔离视口，F12 渲染保持完整。")
        if o and "L05" in o:
            box = u.box()
            button(box,f"{o['L05']:03}    {o.name.split('_')[2]}", 'FROM')
            box.label(text="源岛 "+o["Tripo"]+"   ·   "+o["驱动"])
            if '毛坯厚度_mm' in o:
                box.label(text=f"毛坯 {o['毛坯厚度_mm']:.2f} mm")
            box.label(text=f"{len(o.data.polygons):,} 面")
            if '两端联动' in o:
                target = o.parent.constraints[0].target
                length = (o.parent.matrix_world.translation - target.matrix_world.translation).length * 1000
                button(box, f"单看缸杆   ·   轴距 {length:.2f} mm", 'LINK')
        grid = u.grid_flow(columns=3, even_columns=True, align=True)
        for name,n in (("全臂",0),("掌背",3),("掌心",4),("前臂",8),("肘轴",9),("指节",10)):
            button(grid,name,'CAM',n)


CLASSES = (L05_Controls, L05_OT_inspect, L05_PT_main, L05_PT_piece)


def register():
    if hasattr(bpy.types.Scene, 'l05_controls'):
        del bpy.types.Scene.l05_controls
    for c in reversed(CLASSES):
        prev = getattr(bpy.types, c.__name__, None)
        if prev:
            bpy.utils.unregister_class(prev)
    for c in CLASSES:
        bpy.utils.register_class(c)
    bpy.types.Scene.l05_controls = PointerProperty(type=L05_Controls)
    if not bpy.app.background:
        for area in bpy.context.screen.areas:
            if area.type == 'VIEW_3D':
                area.spaces.active.show_region_ui = True


if __name__ == "__main__":
    register()
