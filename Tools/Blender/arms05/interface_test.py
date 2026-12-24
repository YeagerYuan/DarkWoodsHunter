"""Check the 05 sidebar in a fresh Blender process. Only for a throwaway test session."""
import bpy
import os
from pathlib import Path

dst = Path(os.environ['SCREEN05'])
assert not bpy.app.background and bpy.data.filepath == os.environ['TEST_SESSION05']
assert 'Arms05_Mesh' in bpy.context.scene.objects
assert bpy.context.preferences.use_preferences_save is not None
bpy.context.preferences.use_preferences_save = False
bpy.context.preferences.view.use_save_prompt = False


def inspect():
    try:
        area = next(a for a in bpy.context.window.screen.areas if a.type == 'VIEW_3D')
        ui = next(r for r in area.regions if r.type == 'UI')
        print('PANEL CHECK', ui.active_panel_category, ui.width, bpy.context.mode, flush=True)
        bpy.ops.screen.screenshot(filepath=str(dst / '05_控制器.png'))
        assert ui.active_panel_category == '双臂 05'
        assert bpy.ops.arms05.display(task='POSE', value='FIST') == {'FINISHED'}
        bpy.app.timers.register(preview, first_interval=1.1)
    except Exception:
        bpy.ops.wm.quit_blender()
        raise


def preview():
    try:
        bpy.ops.screen.screenshot(filepath=str(dst / '05_检查面板.png'))
        assert bpy.ops.arms05.display(task='POSE', value='RETURN') == {'FINISHED'}
        assert bpy.ops.arms05.display(task='SNAP', value='LIK') == {'FINISHED'}
        bpy.app.timers.register(finish, first_interval=1.)
    except Exception:
        bpy.ops.wm.quit_blender()
        raise


def finish():
    bpy.ops.screen.screenshot(filepath=str(dst / '05_左手IK.png'))
    print("PASS SESSION", flush=True)
    bpy.ops.wm.quit_blender()


bpy.app.timers.register(inspect, first_interval=3.1)
