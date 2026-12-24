"""Render orthographic bone centres from the final unposed mesh, with a palm detail."""
import os
from pathlib import Path
import sys

import bpy
from mathutils import Matrix
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from plates import ACCENT, WHITE, DARK, MUTED, PANEL, clean, label, rect, dot, segment, surface, save
from studio05 import set_pose

GOLD = (1., .6, .235)
SKY = (.56, .75, 1.)
INK = (.01, .046, .074)


def read():
    set_pose('REST')
    s = bpy.context.scene
    mesh = s.objects['Arms05_Mesh'].evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    v = np.array([x.co for x in mesh.vertices])
    f = np.array([p.vertices[:] for p in mesh.polygons if v[p.vertices[0], 0] < 0])
    bones = s.objects['Arms05'].pose.bones
    u, fore, hand = (bones[key + '_l'] for key in ('upperarm', 'lowerarm', 'hand'))
    x = u.vector.normalized()
    z = -x.cross(fore.vector).normalized()
    y = z.cross(x)
    dorsal, along, across = hand.matrix.to_3x3().col

    def view(center, axes):
        def tr(points):
            return (np.array(points) - np.array(center)) @ np.array(axes).T * 1000

        joints = {b.name[:-2]: tr([b.head, b.tail]) for b in bones if b.name.endswith('_l')}
        return tr(v), f, joints

    return (view(u.head, Matrix.Rotation(.082, 3, 'Z') @ Matrix((x, y, z))),
            view(hand.head, Matrix((along, across, dorsal))))


def model(capture, x, y, mag, crop):
    pts, faces, joints = capture
    surface(x, y, mag, pts, faces, crop=crop)
    return {name: p[:, :2] * mag + [x, y] for name, p in joints.items()}


def line(p, color, width=4, z=.30):
    segment(*p, width + 4, INK, z)
    segment(*p, width, color, z + .002)


def joint(pt, color, radius=9):
    dot(pt, radius, INK, .327)
    dot(pt, radius - 4, color, .329)


def main(out):
    assert bpy.app.background
    arm, hand = read()
    clean(1840, 1250)
    label(52, 1174, '05 的关节位置与辅助骨', 53)
    label(1788, 1174, '双臂工作室     /     05      ·      游戏骨架', 25, ACCENT, 'RIGHT')
    rect(52, 1115, 1736, 2, (.09, .14, .2))
    rect(52, 704, 1736, 389, PANEL, -.36)
    coords = model(arm, 263, 880, 2.17, (52, 704, 1788, 1093))
    for name in ('upperarm', 'lowerarm', 'hand'):
        line(coords[name], ACCENT)
    for name, text, top in [('upperarm_twist_01', '上臂扭转', True),
                            ('elbow_helper', '肘部辅助', False),
                            ('lowerarm_twist_01', '前臂扭转  50%', True),
                            ('lowerarm_twist_02', '前臂扭转  90%', True),
                            ('wrist_helper', '腕部辅助', False)]:
        p = coords[name]
        center = np.mean(p, axis=0)
        y = 1055 if top else 747
        end = [center[0], y - 26 if top else y + 26]
        line([center, end], MUTED, 1.8, .285)
        line(p, GOLD, 7., .31)
        joint(center, GOLD, 8.)
        label(center[0], y, text, 27, GOLD, 'CENTER')
    for name in ('upperarm', 'lowerarm', 'hand'):
        joint(coords[name][0], ACCENT, 11)
    rect(52, 111, 1044, 570, PANEL, -.36)
    label(90, 632, '左手    /    手背', 30, WHITE)
    fingers = model(hand, 292, 370, 4.14, (52, 111, 1096, 681))
    for name, p in fingers.items():
        if name.split('_')[0] not in ('index', 'middle', 'ring', 'pinky', 'thumb', 'hand'):
            continue
        palm = 'metacarpal' in name or name == 'thumb_01'
        color = SKY if palm else ACCENT
        line(p, color, 5 if palm else 3.5)
        joint(p[0], color, 9.)
        if name.endswith('03'):
            joint(p[1], color, 7)
    rect(1118, 111, 670, 570, (.016, .039, .053), -.36)
    label(1160, 617, '58 根游戏骨    /    56 根参与蒙皮', 34)
    rect(1160, 565, 586, 1.5, (.09, .16, .20))
    for row, (color, title, subtitle) in enumerate([
        (ACCENT, '主链与指节', '手骨挂在前臂骨下，指节沿本地 Z 轴弯曲。'),
        (GOLD, '每侧 5 根辅助骨', '3 根分担旋转，另 2 根支撑肘部和腕部。'),
        (SKY, '每侧 5 根掌骨', '四指各有一根掌骨，拇指第一节就是掌骨。'),
    ]):
        y = 505 - row * 142
        dot((1175, y), 7, color)
        label(1204, y, title, 32, color)
        label(1204, y - 52, subtitle, 26, WHITE)
    label(52, 54, '按 05 母版的关节中心正交投影。左右镜像。图中省略眼位根骨、胸骨、锁骨与动画控制器。', 24, MUTED)
    label(1788, 54, '03     /     03', 23, ACCENT, 'RIGHT')
    save(out)


if __name__ == '__main__':
    main(Path(os.environ['PLATE05']))
