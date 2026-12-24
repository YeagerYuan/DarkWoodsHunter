"""Render inspection plates from actual evaluated meshes in a clean Blender scene."""
import os
from pathlib import Path
import numpy as np
import bmesh
import bpy
from mathutils import Vector

FONT = Path(__file__).resolve().parents[3] / 'Assets/DarkWoods/Game/Resources/DarkWoodsUI/NotoSansCJKsc-Regular.otf'
WHITE = (0.88, .935, 1.)
MUTED = (.38, .50, .58)
ACCENT = (.29, .86, .75)
DARK = (.009, .016, .025)
PANEL = (.022, .033, .049)
SKIN = (.82, .6, .48)


def clean(width, height, factor=1):
    global scene, font, scale
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    font = bpy.data.fonts.load(str(Path(os.environ.get('FONT05', FONT))))
    scale = .001
    cam = bpy.data.cameras.new('Inspection')
    scene.camera = link(cam)
    cam.type = 'ORTHO'
    cam.ortho_scale = width * scale
    scene.camera.location = (width * scale * .5, height * scale * .5, 4)
    scene.render.engine = 'CYCLES'
    scene.render.resolution_x = int(width * factor)
    scene.render.resolution_y = int(height * factor)
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    scene.view_settings.view_transform = 'Standard'
    scene.cycles.samples = int(os.getenv('SPP', '12'))
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 2
    scene.world = bpy.data.worlds.new('Studio')
    scene.world.use_nodes = True
    node = scene.world.node_tree.nodes['Background']
    node.inputs[0].default_value = (.67, .76, 1, 1)
    node.inputs[1].default_value = .33
    rect(-10, -10, width + 20, height + 20, DARK, -.55)
    for direction, energy, color in [
        ((-.42, .73, .75), 2.35, (1, .92, .83)),
        ((.80, .14, .33), .82, (.75, .84, 1)),
        ((.14, -.67, -.54), 1.6, (.55, .84, 1)),
    ]:
        light = bpy.data.lights.new('Softbox', 'SUN')
        light.angle = .52
        light.energy, light.color = energy, color
        lamp = link(light)
        lamp.rotation_euler = (-Vector(direction)).to_track_quat('-Z', 'Y').to_euler()


def link(data):
    ob = bpy.data.objects.new(data.name, data)
    scene.collection.objects.link(ob)
    return ob


def material(color, flat):
    name = ('Ink' if flat else 'Clay') + str(color)
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    graph = mat.node_tree
    if flat:
        node = graph.nodes.new('ShaderNodeEmission')
        node.inputs[0].default_value = (*color, 1)
        graph.links.new(node.outputs[0], graph.nodes.get('Material Output').inputs[0])
        mat.cycles.emission_sampling = 'NONE'
    else:
        bsdf = graph.nodes.get('Principled BSDF')
        bsdf.inputs['Base Color'].default_value = (*color, 1)
        bsdf.inputs['Roughness'].default_value = .68
    return mat


def flat(obj, color):
    obj.data.materials.append(material(color, True))
    obj.visible_shadow = obj.visible_diffuse = obj.visible_glossy = False
    return obj


def rect(x, y, w, h, color, z=.38):
    data = bpy.data.meshes.new("Panel")
    data.from_pydata([(i * scale, j * scale, z) for i, j in [(x, y), (x+w, y), (x+w, y+h), (x, y+h)]],
                     [], [(0, 1, 2, 3)])
    return flat(link(data), color)


def label(x, y, text, size, color=WHITE, align='LEFT'):
    data = bpy.data.curves.new('Label', 'FONT')
    data.font = font
    data.align_x = align
    data.align_y = 'CENTER'
    data.size = size * scale * 2.36
    data.body = text
    data.resolution_u = 8
    obj = flat(link(data), color)
    obj.location = (x * scale, y * scale, .42)
    return obj


def surface(x, y, mag, points, polys, color=SKIN, crop=None, smooth=True):
    data = bpy.data.meshes.new('Surface')
    coords = (points * mag + np.array([x, y, 0])) * scale
    data.from_pydata(coords.tolist(), [], polys.tolist())
    data.validate()
    data.update()
    if crop:
        bm = bmesh.new()
        bm.from_mesh(data)
        for dim, v, sign in [(0, crop[0], 1), (1, crop[1], 1), (0, crop[2], -1), (1, crop[3], -1)]:
            axis = Vector((0, 0, 0))
            axis[dim] = sign
            bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces),
                                   plane_co=axis * v * scale * sign, plane_no=axis,
                                   clear_inner=True, dist=1e-7)
        bm.to_mesh(data)
        bm.free()
    for poly in data.polygons:
        poly.use_smooth = smooth
    obj = link(data)
    data.materials.append(material(color, False))
    return obj


def save(path):
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def elbow_plate(out, src):
    clean(1840, 1090)
    label(52, 1012, '屈肘时，肘窝的皮肤如何变形', 53)
    label(1788, 1010, '双臂工作室     /     05      ·      肘关节', 25, ACCENT, 'RIGHT')
    rect(52, 949, 1736, 2, (.09, .14, .2))
    tags = [('MPFB', 'MPFB 原配', 'Game Engine'), ('04', '04 母版', '保体积与平滑'),
            ('Early', '05 第一版', '初始辅助骨权重'), ('Final', '05 修订版', '重分配肘窝权重')]
    for col, (key, title, subtitle) in enumerate(tags):
        x = 168 + col * 410
        color = ACCENT if key == 'Final' else WHITE
        label(x, 893, title, 36, color)
        label(x, 847, subtitle, 24, MUTED)
        for angle, y in [(90, 474), (145, 116)]:
            if not col:
                label(52, y + 166, f'{angle}°', 36)
            rect(x, y, 390, 334, PANEL if key != 'Final' else (.016, .047, .056), -.29)
            with np.load(src / f"{key}_{angle}.npz") as d:
                surface(x + 279, y + 115, 452, d['verts'], d['faces'],
                        crop=(x, y, x + 390, y + 334))
            if key == 'Final':
                rect(x, y+331, 390, 3, color)
    label(52, 56, '按上臂长度统一显示比例，沿屈肘轴正交观察。角度从完全伸直算起。仅显示基础网格，未加细分。', 24, MUTED)
    label(1788, 56, '01     /     03', 23, ACCENT, 'RIGHT')
    save(out)


def segment(start, end, width, color, z=.31):
    a, b = np.array(start[:2]), np.array(end[:2])
    axis = (b - a) / np.linalg.norm(b - a)
    cross = np.array([-axis[1], axis[0]]) * width * .5
    coords = [(*list(v * scale), z) for v in (a+cross, a-cross, b-cross, b+cross)]
    mesh = bpy.data.meshes.new("Segment")
    mesh.from_pydata(coords, [], [(0, 1, 2, 3)])
    return flat(link(mesh), color)


def dot(center, radius, color, z=.32):
    a = np.linspace(0, 2*np.pi, 40, endpoint=False)
    pts = [(scale * (center[0] + radius * np.cos(t)), scale * (center[1] + radius * np.sin(t)), z) for t in a]
    mesh = bpy.data.meshes.new("Joint")
    mesh.from_pydata(pts, [], [tuple(range(len(pts)))])
    return flat(link(mesh), color)


def lengths_plate(out, src):
    clean(1840, 1150)
    label(52, 1070, '上臂与前臂的三组比例', 53)
    label(1788, 1070, '双臂工作室     /     05      ·      关节位置', 25, ACCENT, 'RIGHT')
    rect(52, 1015, 1736, 2, (.09, .14, .2))
    mag = 1.62
    center = 612
    for row, (mode, title) in enumerate([('source', '04 原始比例'), ('balanced', '05 选用比例'), ('median', '参考中位数')]):
        with np.load(src / (mode + '_size.npz')) as data:
            p, faces, joints = [data[n] for n in ('v', 'f', 'joints')]
        upper, fore = np.linalg.norm(np.diff(joints, axis=0), axis=1)
        y = 884 - row * 292
        selected = mode == 'balanced'
        ink = ACCENT if selected else WHITE
        rect(52, y - 165, 1736, 270, (.016, .047, .056) if selected else PANEL, -.29)
        if selected:
            rect(52, y-165, 4, 270, ACCENT)
        label(96, y+34, title, 36, ink)
        label(96, y-28, f'上臂 {upper/10:.2f} cm    前臂 {fore/10:.2f} cm', 24)
        label(96, y-84, f'前臂 / 上臂   {fore/upper:.3f}     两段合计  {(upper+fore)/10:.2f} cm', 21, MUTED)
        surface(center, y, mag, p, faces)
        projected = joints[:, :2] * mag + [center, y]
        line = (.012, .075, .084) if selected else (.041, .087, .135)
        for a, b in zip(projected, projected[1:]):
            segment(a, b, 4.5, line)
        for i, pt in enumerate(projected):
            dot(pt, 10.5, line)
            dot(pt, 5.4, ink, .33)
    label(52, 65, '同一肩位、同一姿势、同一正交机位。三点依次为肩、肘与腕，长度按关节中心计算。', 24, MUTED)
    label(1788, 65, '02     /     03', 23, ACCENT, 'RIGHT')
    save(out)


def angle_series(folder, src):
    folder.mkdir(parents=True, exist_ok=True)
    for angle in (60, 90, 110, 120, 130, 140, 145):
        clean(2110, 550)
        items = [('MPFB', 'MPFB 原配', 'Game Engine'), ('04', '04 母版', '保体积与平滑'),
                 ('04Linear', '04 线性蒙皮', '关掉保体积与平滑'),
                 ('Early', '05 第一版', '初始辅助骨权重'), ('Final', '05 修订版', '重分配肘窝权重')]
        for col, (key, title, subtitle) in enumerate(items):
            x = 15 + col * 420
            label(x+20, 498, title, 35, ACCENT if col == 4 else WHITE)
            label(x+20, 453, subtitle, 25, MUTED)
            rect(x, 15, 400, 395, PANEL if col != 4 else (.016, .047, .056), -.3)
            # Keep the elbow at the same centre at every angle.
            with np.load(src / f"{key}_{angle}.npz") as d:
                surface(x+254, 130, 454, d['verts'], d['faces'], crop=(x, 15, x+400, 410))
            if col == 4:
                rect(x, 407, 400, 3, ACCENT)
            label(x+21, 375, str(angle) + '°', 27, MUTED)
        save(folder / f'{angle}.png')


def wrist_plate(out, src):
    """Both rows are evaluated base-mesh coordinates in the same local camera frames."""
    clean(1992, 1102)
    scene.camera.location.z = 5
    scene.world.node_tree.nodes['Background'].inputs[1].default_value = .25
    scene.cycles.max_bounces = 3
    label(44, 1042, '手腕与肘窝', 46)
    label(1946, 1042, '双臂工作室     /     05      ·      腕肘修订', 26, ACCENT, 'RIGHT')
    rect(44, 991, 1904, 2, (.08, .13, .18))
    color = (.62, .39, .309)
    bsdf = material(color, False).node_tree.nodes['Principled BSDF']
    bsdf.inputs['Roughness'].default_value = .46
    bsdf.inputs['Specular IOR Level'].default_value = .32
    for row, (field, version) in enumerate([('before', '修订前'), ('current', '修订后')]):
        y = 85 + 420 * (1 - row)
        ink = ACCENT if row else MUTED
        rect(44, y, 7, 403, ink if row else (.16, .22, .26))
        label(114, y + 202, version, 29, ink, 'CENTER')
        for k, (mode, name, angle) in enumerate([('FLEX', '屈腕', '75°'), ('EXTEND', '伸腕', '70°'),
                                                 ('ELBOW', '深屈肘', '144.5°')]):
            x = 186 + 593 * k
            if row == 0:
                label(x + 289, 950, name + '    ' + angle, 32, WHITE, 'CENTER')
            elbow = mode == 'ELBOW'
            center_x = x + (409 if elbow else 311)
            center_y = y + (139 if elbow else 189 if mode == 'EXTEND' else 241)
            rect(x, y, 576, 403, (.044, .055, .068), -.405)
            with np.load(src / (mode + '.npz')) as data:
                surface(center_x, center_y, 2.30 if elbow else 2.81, data[field], data['faces'],
                        color, crop=(x, y, x + 576, y + 403))
    label(45, 42, '同一姿势、机位与光照，显示未细分的游戏网格。屈肘角度从手臂伸直算起。', 24, MUTED)
    save(out)


if __name__ == '__main__':
    assert bpy.app.background
    mode = os.getenv('PLATE_TYPE05', 'elbow')
    render = {'wrist': wrist_plate, 'elbow': elbow_plate, 'lengths': lengths_plate, 'series': angle_series}[mode]
    render(Path(os.environ['PLATE05']), Path(os.environ['STUDY05']))
