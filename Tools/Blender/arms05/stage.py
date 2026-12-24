"""Preserve the original look and reattach the hand close-ups to the new wrist bones."""
from pathlib import Path
import hashlib

import bpy
from mathutils import Matrix, Vector

from controls import text_block
from skeleton import activate
from studio05 import UI_HASH

HERE = Path(__file__).resolve().parent


def reattach(scene, old, game):
    children = [(o, o.matrix_world.copy(), o.parent_bone)
                for o in old.children if o.type == "CAMERA"]
    for camera, matrix, bone in children:
        target = "hand_" + bone[-1].lower()
        delta = game.data.bones[target].head_local - old.data.bones[bone].head_local
        camera.parent = game
        camera.parent_type = 'BONE'
        camera.parent_bone = target
        bpy.context.view_layer.update()
        camera.matrix_world = Matrix.Translation(delta) @ matrix
    bpy.context.view_layer.update()
    cams = {c.get("dwh_view"): c for c in scene.objects if c.get("dwh_view")}
    source = cams[3]
    collection = source.users_collection[0]

    def view(idx, label, target, normal, up, width, parent=None):
        data = source.data.copy()
        obj = bpy.data.objects.new(f"{idx}   {label}", data)
        collection.objects.link(obj)
        obj['dwh_view'] = idx
        obj.hide_set(True)
        data.name = obj.name
        data.type = 'ORTHO'
        data.ortho_scale = width
        normal = normal.normalized()
        right = up.cross(normal).normalized()
        up = normal.cross(right)
        if parent:
            obj.parent = game
            obj.parent_type = 'BONE'
            obj.parent_bone = parent
            bpy.context.view_layer.update()
        world = Matrix((right, up, normal)).transposed().to_4x4()
        world.translation = target + normal * 1.31
        obj.matrix_world = world
        bpy.context.view_layer.update()

    b = game.data.bones["hand_l"]
    h = b.head_local
    d, a, z = b.matrix_local.to_3x3().col
    r = -z
    elbow = game.data.bones['lowerarm_l']
    e = elbow.head_local
    f = elbow.matrix_local.to_3x3().col[1]
    hinge = elbow.matrix_local.to_3x3().col[2]
    inside = hinge.cross(f)
    view(14, "握拳 · 虎口", h+a*.052-d*.027, -d+a*.47+r*.34, a, .235, 'hand_l')
    view(15, "拇指 · 对掌", h+a*.076-d*.029, r-.49*d, a, .296, 'hand_l')
    view(16, "肘窝 · 轮廓", e-f*.039+inside*.048, hinge, f*.20+inside, .286)
    view(17, "前臂 · 翻腕", e+f*.198, d*.81+r*.57, f, .792)
    view(18, "手腕 · 侧视", h-f*.034-d*.004, r-.09*d, d, .674)
    view(19, "左手 · 掌心", h+a*.074, -d, a, .371, 'hand_l')
    return source


def ready(scene, ctrl, meta, game, main):
    activate(ctrl)
    meta.hide_set(True)
    game.hide_set(True)
    scene.camera = main
    scene.render.filepath = '//预览/05/自定义.png'
    scene.tool_settings.use_keyframe_insert_auto = False
    scene.transform_orientation_slots[0].type = 'LOCAL'
    scene.tool_settings.transform_pivot_point = 'INDIVIDUAL_ORIGINS'
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                sp = area.spaces.active
                sp.camera = main
                sp.clip_start = .001
                sp.region_3d.view_location = (0., .032, -.174)
                sp.region_3d.view_distance = 1.36
                sp.region_3d.view_rotation = main.rotation_euler.to_quaternion()
                if screen == bpy.context.screen:
                    sp.region_3d.view_perspective = 'CAMERA'
                    sp.region_3d.view_camera_zoom = 2
                    sp.region_3d.view_camera_offset = (.077, .023)
                    sp.show_region_ui = True
                    sp.shading.type = 'SOLID'
                    sp.shading.color_type = 'MATERIAL'
                    sp.shading.light = 'STUDIO'
                    sp.shading.show_cavity = True
                    sp.shading.cavity_type = 'BOTH'
                    sp.overlay.show_overlays = True
                    sp.overlay.show_bones = True
                    sp.overlay.show_floor = False
                    sp.overlay.show_axis_x = sp.overlay.show_axis_y = False
                    sp.overlay.show_cursor = False
                    sp.overlay.show_relationship_lines = False
    ui = meta.data.rigify_rig_ui
    ui.use_module = False
    digest = hashlib.sha256(ui.as_string().encode('utf-8')).hexdigest()
    panel = (HERE / "studio05.py").read_text().replace(UI_HASH, digest)
    text_block('05 · 双臂面板.py', panel)
    readme = text_block('00 · 05 使用说明', (HERE / "guide.txt").read_text())
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'TEXT_EDITOR':
                area.spaces.active.text = readme
    bpy.ops.object.mode_set(mode='POSE')
    for b in ctrl.pose.bones:
        b.select = False
    ctrl.data.bones.active = ctrl.data.bones["hand_fk.L"]
    ctrl.pose.bones[ctrl.data.bones.active.name].select = True
    bpy.context.view_layer.update()
