"""Review all twelve temporary studio poses in a fresh Blender background session."""
import os
from pathlib import Path

import bpy

assert bpy.app.background
ns = {'__name__': '__main__'}
exec(compile(bpy.data.texts['05 · 双臂面板.py'].as_string(), 'studio05.py', 'exec'), ns)
scene = bpy.context.scene
folder = Path(os.getenv('RENDER05', Path(bpy.data.filepath).parent / '预览/05/姿势'))
folder.mkdir(parents=True, exist_ok=True)
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGB'
scene.cycles.samples = int(os.environ.get('SPP', 24))
scene.cycles.use_denoising = True
for key in os.environ.get('SHOTS05', ' '.join(ns['POSES'])).split():
    assert key in ns['POSES']
    assert bpy.ops.arms05.display(task='POSE', value=key) == {'FINISHED'}
    width, height = (1600, 900) if key in {'REACH', 'CHECK'} else (1440, 960)
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.filepath = str(folder / (key + '.png'))
    print('Rendering', key, scene.camera.name, flush=True)
    assert bpy.ops.render.render(write_still=True) == {'FINISHED'}
assert not bpy.data.actions
