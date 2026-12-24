"""Generate the 05 master from the untouched standalone 04, in a background process."""
import json
import os
from pathlib import Path
import sys

import addon_utils
import bpy
import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from skeleton import GAME, META, SKIN, layout, armature, follow
from controls import generate
from stage import reattach, ready
from proportions import reshape


def main():
    scene = bpy.context.scene
    src = Path(bpy.data.filepath)
    studio = src.parent
    assert bpy.app.background and src.name == "双臂_女性_04.blend"
    dst = Path(os.environ.get('OUT05', studio / '双臂_女性_05.blend')).resolve()
    assert dst != src.resolve() and dst.suffix == '.blend' and not dst.exists(), dst
    panel = Path(os.environ['PANEL05']).resolve() if 'PANEL05' in os.environ else None
    if panel:
        assert panel.suffix == '.py' and not panel.exists(), panel
        panel.parent.mkdir(parents=True, exist_ok=True)
    dst.parent.mkdir(parents=True, exist_ok=True)
    assert addon_utils.enable('rigify', default_set=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.preferences.filepaths.file_preview_type = 'NONE'
    obj = next(o for o in scene.objects if o.get('dwh_arm_studio'))
    old = obj.find_armature()
    assert len(old.data.bones) == 39 and len(obj.data.vertices) == 17758
    eye = next(c for c in scene.objects if c.get('dwh_arm_fps')).location.copy()
    wrist_help = True
    spec = layout(old, eye, wrist_help)
    assert len(spec) == 58
    reshape(obj, spec, os.getenv("SIZE05", "balanced"))
    collection = obj.users_collection[0]
    collection.name = '01   /   05 · 游戏骨架与双臂'
    rig_collection = bpy.data.collections.new('02   /   05 · 动画控制')
    scene.collection.children.link(rig_collection)
    scene.name = 'Arms 05   /   双臂工作室 · 腕肘修订'
    for text in list(bpy.data.texts):
        bpy.data.texts.remove(text)
    obj.name, obj.data.name = SKIN, SKIN
    for key in list(obj.keys()):
        if key not in {'来源', 'upperarm_mm', 'lowerarm_mm'}:
            del obj[key]
    obj['dwh_arms05'] = 1
    # Only surface details. No rest-length, palm-span or pose sliders.
    allowed = ('上臂围度', '前臂围度', '腕部围度', '肌肉线条', '掌心厚度',
               '腕骨轮廓', '掌背肌腱', '手指粗细', '指节轮廓', '指甲长度', '肩头饱满度')
    keys = obj.data.shape_keys
    for k in reversed(list(keys.key_blocks)[1:]):
        assert abs(k.value) < 1e-6
        if not k.name.endswith(allowed):
            obj.shape_key_remove(k)
    # Limit the positive end of the cosmetic changes to the working envelope of
    # the frozen contact poses. Keep the original bases and negative ranges.
    limits = {'上臂围度': .30, '前臂围度': .32, '肌肉线条': .36, '掌心厚度': .75,
              '手指粗细': .26, '指甲长度': .30}
    for k in list(keys.key_blocks)[1:]:
        k.slider_max = limits.get(k.name.split(' · ')[-1], k.slider_max)
    obj.active_shape_key_index = 0
    game = armature(GAME, collection, spec)
    game["修订"] = "05 · 腕肘修订，烘焙时保留两侧 wrist_helper 的位置、旋转和缩放"
    meta = armature(META, rig_collection, spec, meta=True)
    ctrl = generate(meta)
    follow(game, ctrl, spec)
    game["ControlMap"] = json.dumps({j.name: j.source for j in spec if j.source})
    print("REST errors", max(np.abs(np.array(p.matrix) - np.array(p.bone.matrix_local)).max()
                              for p in game.pose.bones))
    from weights import skin
    skin(obj, game, Path(os.getenv('WEIGHTS05', studio / "制作" / "05" / "default.npz")))
    main_camera = reattach(scene, old, game)
    old_data = old.data
    bpy.data.objects.remove(old, do_unlink=True)
    bpy.data.armatures.remove(old_data)
    for mod in list(obj.modifiers):
        if mod.type == 'ARMATURE':
            mod.name = "Arms05 · 线性蒙皮"
            mod.object = game
            mod.use_deform_preserve_volume = False
        elif mod.type == 'CORRECTIVE_SMOOTH':
            obj.modifiers.remove(mod)
        elif mod.type == "SUBSURF":
            mod.show_viewport = False
            mod.show_render = True
    ready(scene, ctrl, meta, game, main_camera)
    assert bpy.ops.wm.save_as_mainfile(filepath=str(dst), compress=True) == {'FINISHED'}
    if panel:
        with panel.open('x', encoding='utf-8') as f:
            f.write(bpy.data.texts['05 · 双臂面板.py'].as_string())


if __name__ == "__main__":
    main()
