# SPDX-License-Identifier: GPL-3.0-or-later
"""Blender sidebar for the static Studio 00 viewmodel study."""
bl_info = {
    'name': 'Dark Woods Hunter · 零号摄影棚试镜',
    'author': 'Dark Woods Hunter',
    'version': (1, 0, 0),
    'blender': (5, 3, 0),
    'category': '3D View',
    'location': '3D 视图 > N > 试镜',
}
import math,hashlib,json
from mathutils import Matrix
import bpy
from bpy.props import FloatProperty, StringProperty

VIEWS = [('70','双臂展示'),('73','持枪近景'),('1','原始眼位'),('34','右袖检视'),
         ('75','握姿全貌'),('76','手背护片'),('77','托枪四指'),('67','左手拇指')]
def model(scene):
    if not scene or not scene.get('dwh_studio00') or not scene.camera:
        return None
    if 'dwh02_static' not in scene:return None
    return next((o for o in scene.objects if o.get('dwh_pose_table')), None)

def view(scene, key):
    pose = model(scene)
    if not pose or not pose.parent:
        raise ValueError('需要在零号摄影棚试镜文件中使用')
    p = pose['dwh_pose_table'][key]
    pose.location, pose.rotation_euler = p[:3], p[3:]
    pose.parent.location = scene.camera.location
    pose.parent.rotation_euler = (0, 0, 0)
    scene['dwh_shot'] = key

def camera_mode(context):
    if not context.screen:
        return
    for area in context.screen.areas:
        if area.type != 'VIEW_3D':
            continue
        sp = area.spaces.active
        sp.camera = context.scene.camera
        sp.region_3d.view_perspective = 'CAMERA'
        sp.region_3d.view_camera_offset = (0, 0)
        sp.region_3d.view_camera_zoom = 17
        sp.overlay.show_overlays = False
        sp.shading.type = 'MATERIAL'
        sp.shading.use_scene_lights = True
        sp.shading.use_scene_world = True
        area.tag_redraw()

def get_angle(data):
    return math.degrees(2 * math.atan(data.sensor_height / (2 * data.lens)))

def set_angle(data, value):
    data.lens = data.sensor_height / (2 * math.tan(math.radians(value) / 2))

def power(scene, name):
    return [o.data for o in scene.objects if o.type == 'LIGHT' and o.data.get('dwh_set') == name]

def intensity(name):
    def get(scene):
        ls = power(scene, name)
        return ls[0].energy / ls[0]['dwh_energy'] if ls else 1.
    def set_value(scene, amount):
        for lamp in power(scene, name):
            lamp.energy = lamp['dwh_energy'] * amount
    return FloatProperty(name=name, get=get, set=set_value, min=0., max=2.5, precision=2, options=set())

class DWH02_OT_still(bpy.types.Operator):
    bl_idname = 'dwh02.still'
    bl_label = '切换试镜'
    bl_description = '切换静态构图，握持关系保持不变'
    bl_options = {'REGISTER', 'UNDO'}
    slot: StringProperty()

    def execute(self, context):
        s = context.scene
        grip = model(s)
        if not grip:
            return {'CANCELLED'}
        anchor = grip.parent
        if self.slot == 'RESET':
            view(s, '70')
            s.dwh02_window = s.dwh02_fill = 1.
            s.view_settings.exposure = 0.
            set_angle(s.camera.data, 56.5)
        elif self.slot == 'WRITE':
            s['dwh_memory'] = [*grip.location, *grip.rotation_euler, *anchor.location,
                               *anchor.rotation_euler, s.camera.data.lens, s.dwh02_window,
                               s.dwh02_fill, s.view_settings.exposure]
            s['dwh_memory_shot'] = s.get('dwh_shot','70')
            self.report({'INFO'}, '取景已记录，保存工程后可跨次使用')
            return {'FINISHED'}
        elif self.slot == 'READ':
            p = s.get('dwh_memory')
            if not p or len(p) != 16:
                return {'CANCELLED'}
            grip.location, grip.rotation_euler = p[:3], p[3:6]
            anchor.location, anchor.rotation_euler = p[6:9], p[9:12]
            s.camera.data.lens, s.dwh02_window, s.dwh02_fill, s.view_settings.exposure = p[12:]
            s['dwh_shot'] = s.get('dwh_memory_shot','70')
        elif self.slot == 'CAMERA':
            pass
        elif self.slot in dict(VIEWS):
            view(s,self.slot)
            set_angle(s.camera.data,56.5)
        else:
            return {'CANCELLED'}
        camera_mode(context)
        return {'FINISHED'}

class DWH02_PT_review(bpy.types.Panel):
    bl_idname = 'DWH02_PT_review'
    bl_label = '02 示例步枪   /   零号摄影棚'
    bl_order = 1
    bl_category = '试镜'
    bl_space_type = 'VIEW_3D'
    bl_region_type = 'UI'
    @classmethod
    def poll(cls,context):
        return bool(model(context.scene))
    def draw(self, context):
        s = context.scene
        layout = self.layout
        layout.use_property_decorate = False
        pose = model(s)
        def button(row, label, slot):
            row.operator('dwh02.still', text=label, depress=s.get('dwh_shot')==slot).slot = slot
        layout.label(text='静态持枪',icon='CAMERA_DATA')
        grid = layout.grid_flow(columns=2,align=True,even_columns=True)
        grid.scale_y = 1.16
        for slot, title in VIEWS:
            button(grid,title,slot)
        button(layout,'回到相机','CAMERA')
        box=layout.box()
        box.label(text='镜头与前景')
        box.prop(s.camera.data,'dwh02_fov',text='垂直视角 °',slider=True)
        for i,name in enumerate(('左右','前后','上下')):
            box.prop(pose,'location',index=i,text=name)
        box=layout.box()
        box.label(text='照明')
        box.prop(s,'dwh02_window',text='左窗',slider=True)
        box.prop(s,'dwh02_fill',text='补光',slider=True)
        box.prop(s.view_settings,'exposure',text='全局曝光')
        row=layout.row(align=True)
        button(row,'记录当前','WRITE')
        part=row.row(align=True)
        part.enabled='dwh_memory' in s
        button(part,'恢复记录','READ')
        button(layout,'重置试镜','RESET')
        layout.separator()
        layout.label(text='视口用 Eevee，F12 用 Cycles')


UI_HASH = "dc75748e63c7b91c5d015605c8beda763409e5d5fcc4ecd230cab3b036559591"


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



CTRL='Arms05_CTRL'
GAME='Arms05'
SKIN='Arms05_Mesh'
META='Arms05_META'
RIFLE='Rifle02 · 持枪基准'

def grip_pose(scene):
    ctrl=scene.objects[CTRL]
    return json.dumps([capture(ctrl),[list(v) for v in scene.objects[RIFLE].matrix_basis]],ensure_ascii=False)

def apply_grip(scene,saved):
    pose,t=json.loads(saved)
    scene.objects[RIFLE].matrix_basis=Matrix(t)
    restore(scene.objects[CTRL],pose)
    bpy.context.view_layer.update()

class DWH02_OT_pose(bpy.types.Operator):
    bl_idname='dwh02.grip'
    bl_label='调整握姿'
    bl_options={'REGISTER','UNDO'}
    slot:StringProperty()
    def execute(self,context):
        s=context.scene; ctrl=s.objects[CTRL];action=self.slot
        if action=='RESET':
            apply_grip(s,s['dwh02_static'])
            show_rig(context,SKIN)
            camera_mode(context)
            return {'FINISHED'}
        if action=='SAVE':
            s['dwh02_alt']=grip_pose(s)
            self.report({'INFO'},'已记录握姿，保存工程后可跨次恢复')
            return {'FINISHED'}
        if action=='RECALL':
            apply_grip(s,s['dwh02_alt'])
            return {'FINISHED'}
        if action in {SKIN,GAME}:
            show_rig(context,action)
            return {'FINISHED'}
        show_rig(context,CTRL)
        for area in context.screen.areas:
            if area.type=='VIEW_3D':
                sp=area.spaces.active
                sp.overlay.show_overlays=True;sp.overlay.show_bones=True
                sp.overlay.show_extras=False;sp.overlay.show_relationship_lines=False
                sp.overlay.show_floor=False;sp.overlay.show_cursor=False
                sp.overlay.show_axis_x=False;sp.overlay.show_axis_y=False
        if action=='FINGERS':
            for side in 'LR':
                det=ctrl.data.collections['Details.'+side]
                det.is_visible=not det.is_visible
            return {'FINISHED'}
        side=action[0];ik=action[1:]!='FK'
        prop=ctrl.pose.bones['upper_arm_parent.'+side];prop['IK_Stretch']=0.
        snap(side,ik)
        name=('upper_arm_ik_target.' if action[1:]=='ELBOW' else 'hand_ik.' if ik else 'hand_fk.')+side
        bpy.ops.pose.select_all(action='DESELECT')
        ctrl.data.bones.active=ctrl.data.bones[name];ctrl.pose.bones[name].select=True
        return {'FINISHED'}

class DWH02_PT_hands(bpy.types.Panel):
    bl_idname='DWH02_PT_hands'
    bl_label='双臂 05   /   Rigify'
    bl_space_type='VIEW_3D'
    bl_region_type='UI'
    bl_category='试镜'
    bl_order=2
    @classmethod
    def poll(cls,context):
        return 'dwh02_static' in context.scene and CTRL in context.scene.objects
    def draw(self,context):
        s=context.scene; ctrl=s.objects[CTRL]
        ui=self.layout
        def btn(row,text,slot,on=False):
            row.operator('dwh02.grip',text=text,depress=on).slot=slot
        row=ui.row(align=True)
        btn(row,'纯模型',SKIN,context.object==s.objects[SKIN]);btn(row,'游戏骨',GAME,context.object==s.objects[GAME])
        for side,name in [('L','左'),('R','右')]:
            row=ui.row(align=True);prop=ctrl.pose.bones['upper_arm_parent.'+side]
            ik=prop['IK_FK']<.5
            btn(row,name+'腕 IK',side+'IK',ik)
            btn(row,name+'肘',side+'ELBOW')
            btn(row,name+'腕 FK',side+'FK',not ik)
        btn(ui,'逐节手指控制','FINGERS',ctrl.data.collections['Details.L'].is_visible)
        row=ui.row(align=True)
        btn(row,'记录握姿','SAVE')
        sub=row.row(align=True);sub.enabled='dwh02_alt' in s;btn(sub,'恢复记录','RECALL')
        btn(ui,'恢复初始握姿','RESET')
        ui.label(text='按 G 移动 IK，按 R 旋转指节')
        for side,name in [('l','左'),('r','右')]:
            upper,lower=[s.objects[GAME].pose.bones[k+'_'+side].vector.length*1000 for k in ['upperarm','lowerarm']]
            ui.label(text=f'{name}臂    {upper:.1f}  +  {lower:.1f} mm')

classes=(DWH02_OT_still,DWH02_PT_review,DWH02_OT_pose,DWH02_PT_hands)
def register():
    for cls in reversed(classes):
        previous=getattr(bpy.types,cls.__name__,None)
        if previous:bpy.utils.unregister_class(previous)
    bpy.types.Camera.dwh02_fov=FloatProperty(name='垂直视角',get=get_angle,set=set_angle,min=32,max=90,precision=1,options=set())
    bpy.types.Scene.dwh02_window=intensity('左窗')
    bpy.types.Scene.dwh02_fill=intensity('补光')
    for cls in classes:bpy.utils.register_class(cls)

def unregister():
    for cls in reversed(classes):bpy.utils.unregister_class(cls)
    del bpy.types.Camera.dwh02_fov, bpy.types.Scene.dwh02_window, bpy.types.Scene.dwh02_fill

def focus():
    ctx=bpy.context
    if not ctx.window or not model(ctx.scene):return
    for a in ctx.screen.areas:
        if a.type!='VIEW_3D':continue
        a.spaces.active.show_region_ui=True
        reg=next((r for r in a.regions if r.type=='UI'),None)
        if reg and hasattr(reg,'active_panel_category'):
            try:reg.active_panel_category='试镜'
            except (AttributeError,RuntimeError,TypeError,ValueError):pass
        a.tag_redraw()

if __name__=='__main__':
    register()
    if not bpy.app.background:
        bpy.app.timers.register(focus,first_interval=.85)
