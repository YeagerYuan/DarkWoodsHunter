"""Render the base mesh in Workbench using the studio's wrist and elbow cameras."""
from pathlib import Path
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from studio05 import set_pose

assert bpy.app.background
folder = Path(os.environ['JOINT_VIEWS05'])
folder.mkdir(exist_ok=True, parents=True)
tag = os.environ.get('VIEW_TAG05', 'current')
scene = bpy.context.scene
obj, game = [scene.objects[n] for n in ('Arms05_Mesh', 'Arms05')]
assert not any(m.show_viewport for m in obj.modifiers if m.type == 'SUBSURF')
for mod in obj.modifiers:
    if mod.type == 'SUBSURF':
        mod.show_render = False
for ob in scene.objects:
    if ob != obj:
        ob.hide_render = True
src = next(a for a in bpy.context.screen.areas if a.type == 'VIEW_3D').spaces.active.shading
scene.render.engine = 'BLENDER_WORKBENCH'
scene.render.resolution_x, scene.render.resolution_y = 1680, 1050
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGB'
shading = scene.display.shading
for prop in ('light', 'studio_light', 'color_type', 'show_cavity', 'cavity_type', 'curvature_ridge_factor',
             'curvature_valley_factor', 'cavity_ridge_factor', 'cavity_valley_factor', 'show_specular_highlight'):
    setattr(shading, prop, getattr(src, prop))
shading.background_type = 'WORLD'
scene.world.color = (.054, .054, .054)
scene.view_settings.exposure = .5
scene.render.film_transparent = False


def shoot(mode, idx, name, dx, dy, span):
    set_pose(mode)
    camera = next(o for o in scene.objects if o.get('dwh_view') == idx)
    scene.camera = camera
    camera.data.ortho_scale = span
    camera.data.shift_x = camera.data.shift_y = 0.
    camera.location = (game.data.bones[name].head_local +
                       camera.matrix_world.to_3x3() @ Vector((dx, dy, 1.0)))
    bpy.context.view_layer.update()
    scene.render.filepath = str(folder / f'{tag}-{mode}.png')
    assert bpy.ops.render.render(write_still=True) == {'FINISHED'}


shoot('FLEX', 18, 'hand_l', -.009, -.046, .319)
shoot('EXTEND', 18, 'hand_l', -.001, .036, .314)
shoot('ELBOW', 16, 'lowerarm_l', -.051, .026, .237)
