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
import math
import bpy
from bpy.props import FloatProperty, StringProperty

VIEWS = [('42', '双臂展示'), ('37', '抵肩近景'), ('1', '原项目取景'), ('43', '右袖检视'),
         ('47', '手背护片'), ('48', '握把内侧'), ('49', '左手托枪')]
def model(scene):
    if not scene or not scene.get('dwh_studio00') or not scene.camera:
        return None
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

class DWH00_OT_still(bpy.types.Operator):
    bl_idname = 'dwh00.still'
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
            view(s, '42')
            s.dwh00_window = s.dwh00_fill = 1.
            s.view_settings.exposure = 0.
            set_angle(s.camera.data, 56.5)
        elif self.slot == 'WRITE':
            s['dwh_memory'] = [*grip.location, *grip.rotation_euler, *anchor.location,
                               *anchor.rotation_euler, s.camera.data.lens, s.dwh00_window,
                               s.dwh00_fill, s.view_settings.exposure]
            s['dwh_memory_shot'] = s.get('dwh_shot','42')
            self.report({'INFO'}, '取景已记录，保存工程后可跨次使用')
            return {'FINISHED'}
        elif self.slot == 'READ':
            p = s.get('dwh_memory')
            if not p or len(p) != 16:
                return {'CANCELLED'}
            grip.location, grip.rotation_euler = p[:3], p[3:6]
            anchor.location, anchor.rotation_euler = p[6:9], p[9:12]
            s.camera.data.lens, s.dwh00_window, s.dwh00_fill, s.view_settings.exposure = p[12:]
            s['dwh_shot'] = s.get('dwh_memory_shot','42')
        elif self.slot == 'CAMERA':
            pass
        elif self.slot in dict(VIEWS):
            view(s,self.slot)
            set_angle(s.camera.data,56.5)
        else:
            return {'CANCELLED'}
        camera_mode(context)
        return {'FINISHED'}

class DWH00_PT_review(bpy.types.Panel):
    bl_idname = 'DWH00_PT_review'
    bl_label = '零号摄影棚'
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
            row.operator('dwh00.still', text=label, depress=s.get('dwh_shot')==slot).slot = slot
        layout.label(text='静态持枪',icon='CAMERA_DATA')
        grid = layout.grid_flow(columns=2,align=True,even_columns=True)
        grid.scale_y = 1.16
        for slot, title in VIEWS:
            button(grid,title,slot)
        button(grid,'回到相机','CAMERA')
        box=layout.box()
        box.label(text='镜头与前景')
        box.prop(s.camera.data,'dwh00_fov',text='垂直视角 °',slider=True)
        for i,name in enumerate(('左右','前后','上下')):
            box.prop(pose,'location',index=i,text=name)
        box=layout.box()
        box.label(text='照明')
        box.prop(s,'dwh00_window',text='左窗',slider=True)
        box.prop(s,'dwh00_fill',text='补光',slider=True)
        box.prop(s.view_settings,'exposure',text='全局曝光')
        row=layout.row(align=True)
        button(row,'记录当前','WRITE')
        part=row.row(align=True)
        part.enabled='dwh_memory' in s
        button(part,'恢复记录','READ')
        button(layout,'重置试镜','RESET')
        layout.separator()
        layout.label(text='视口用 Eevee，F12 用 Cycles')
        layout.label(text='记录随本工程保存')

classes=(DWH00_OT_still,DWH00_PT_review)
def register():
    for cls in reversed(classes):
        previous=getattr(bpy.types,cls.__name__,None)
        if previous:bpy.utils.unregister_class(previous)
    bpy.types.Camera.dwh00_fov=FloatProperty(name='垂直视角',get=get_angle,set=set_angle,min=32,max=90,precision=1,options=set())
    bpy.types.Scene.dwh00_window=intensity('左窗')
    bpy.types.Scene.dwh00_fill=intensity('补光')
    for cls in classes:bpy.utils.register_class(cls)

def unregister():
    for cls in reversed(classes):bpy.utils.unregister_class(cls)
    del bpy.types.Camera.dwh00_fov, bpy.types.Scene.dwh00_window, bpy.types.Scene.dwh00_fill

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
