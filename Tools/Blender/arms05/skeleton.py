"""05 joint layout in metres. Only the left side is authored."""
from dataclasses import dataclass
import math

import bpy
from mathutils import Vector

from joint_support import support_wrist

FINGERS = ("index", "middle", "ring", "pinky")
CTRL = "Arms05_CTRL"
META = "Arms05_META"
GAME = "Arms05"
SKIN = "Arms05_Mesh"


@dataclass
class Joint:
    name: str
    parent: str | None
    head: Vector
    tail: Vector
    z: Vector
    source: str | None
    group: str
    connected: bool = False


def activate(obj):
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    obj.hide_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def phalanx_centers(digit, ends, back, radial):
    # Calibration in mm from cross-sections of the sculpted 04 mesh. The
    # hm08 helper cubes lie much nearer the dorsal surface than the pad.
    # Each triple is flexion depth, longitudinal correction, and lateral offset.
    corrections = {
        "index":  [(7.1, -7, 1.8), (5.5, 0, .7), (5.0, 0, .2), (3.7, -3, .1)],
        "middle": [(8.3, -5, .2), (5.5, 0, -.6), (5.0, 0, -.3), (3.5, -3, -.2)],
        "ring":   [(8, -6, .6), (4.8, 0, -.3), (4.6, 0, .1), (3.5, -3, .2)],
        "pinky":  [(6.3, -6, -.5), (3.6, 0, -.2), (3.3, 0, 0), (2.5, -2, 0)],
        "thumb":  [(4, 0, 0), (4.7, 0, 0), (5.6, 0, -.7), (4, -3, -.1)],
    }
    seg = [ends(digit + '_0' + i) for i in '123']
    points = [h for h, _ in seg] + [seg[-1][-1]]
    target = -back if digit != "thumb" else -radial + .25 * back
    z = (points[-1] - points[0]).cross(target).normalized()
    out = []
    for i, (depth, length, across) in enumerate(corrections[digit]):
        y = (points[min(i+1, 3)] - points[max(i-1, 0)]).normalized()
        x = y.cross(z).normalized()
        offset = (-x * depth + y * length + z * across) * .001
        out.append(points[i] + offset)
    return out


def layout(original, eye, wrist_help):
    bones = original.data.bones
    core = bones['chest']
    result = [
        Joint("Root", None, eye, eye + Vector((0, .080, 0)), Vector((0, 0, 1)), "root", "Center"),
        Joint("spine_03", "Root", core.head_local.copy(), core.tail_local.copy(),
              core.z_axis.copy(), "spine_03", "Center")
    ]

    def ends(k):
        b = bones[k + '.L']
        return b.head_local.copy(), b.tail_local.copy()

    shoulder, elbow = ends("upperarm")
    _, wrist = ends("lowerarm")
    _, hand_end = ends("hand")
    u, f = elbow - shoulder, wrist - elbow
    hinge = u.cross(f).normalized()
    radial = ends('index_01')[0] - ends('pinky_01')[0]
    along = (ends('middle_01')[0] - wrist).normalized()
    back = radial.cross(along).normalized()
    radial = along.cross(back).normalized()
    flex = along.cross(-back).normalized()
    print('Basis radial, dorsal, flex', radial, back, flex)
    print('Arm lengths mm', round(u.length * 1000, 3), round(f.length * 1000, 3),
          'angle', round(math.degrees(u.angle(f)), 3))
    for side, sign in (('l', 1), ('r', -1)):
        def mirror(pt):
            return Vector((sign * pt.x, pt.y, pt.z))

        def add(name, parent, start, end, axis, source, layer, connected=False):
            p = parent if parent == 'spine_03' else parent + '_' + side
            src = source + '.' + side.upper() if source else None
            # Axial vectors change sign under a reflection. This keeps +Z flexion bilateral.
            result.append(Joint(name + '_' + side, p, mirror(start), mirror(end),
                                mirror(axis) * sign, src, layer + '.' + side.upper(), connected))

        add("clavicle", "spine_03", *ends('clavicle'), Vector((0, 0, 1)), "clavicle", "Shoulder")
        add("upperarm", "clavicle", shoulder, elbow, hinge, "upper_arm", "IK", True)
        add("upperarm_twist_01", "upperarm", shoulder + .33 * u, shoulder + .50 * u,
            hinge, None, "Support")
        add("elbow_helper", "upperarm", elbow, elbow + .14 * u, hinge, None, "Support")
        add("lowerarm", "upperarm", elbow, wrist, hinge, "forearm", "IK", True)
        for i, start in enumerate((.46, .83), 1):
            add(f"lowerarm_twist_0{i}", "lowerarm", elbow + start * f,
                elbow + (start + .13) * f, hinge, None, "Support")
        if wrist_help:
            add("wrist_helper", "lowerarm", wrist, wrist + .62 * (hand_end - wrist),
                flex, None, "Support")
        add("hand", "lowerarm", wrist, hand_end, flex, "hand", "IK", True)
        for k, digit in enumerate(("thumb",) + FINGERS):
            pts = phalanx_centers(digit, ends, back, radial)
            base, tip = pts[0], pts[-1]
            parent = "hand"
            if k:
                # CMC joints sit on a shallow transverse arch. Separate the four
                # origins so that super_palm sorts from radial to ulnar correctly.
                offset = (.0130, .0034, -.0060, -.0155)[k - 1]
                distance = (.029, .027, .025, .024)[k - 1]
                height = (-.002, 0, -.0005, -.0031)[k - 1]
                origin = wrist + radial * offset + along * distance + back * height
                parent = digit + "_metacarpal"
                add(parent, "hand", origin, base, flex, f"palm.0{k}", "Palm")
                # Curl on the tangent to the knuckle arch, away from the dorsal surface.
                axis = (tip - base).cross(-back).normalized()
            else:
                # The thumb has its own opposition plane and already includes MC1.
                axis = (tip - base).cross(-radial + .25 * back).normalized()
            for j in range(1, 4):
                joint = f"{digit}_0{j}"
                source = ("thumb" if k == 0 else "f_" + digit) + f".0{j}"
                add(joint, parent, pts[j-1], pts[j], axis, source, "Fingers", bool(k or j > 1))
                parent = joint
    return result


def armature(name, collection, spec, *, meta=False):
    data = bpy.data.armatures.new(name)
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    obj.show_in_front = True
    data.display_type = 'STICK' if meta else 'OCTAHEDRAL'
    groups = {}
    for s in spec:
        if meta and not s.source:
            continue
        if s.group not in groups:
            groups[s.group] = data.collections.new(s.group)
    activate(obj)
    bpy.ops.object.mode_set(mode='EDIT')
    made = {}
    for s in spec:
        if meta and not s.source:
            continue
        b = data.edit_bones.new(s.source if meta else s.name)
        made[s.name] = b
        b.head = s.head
        b.tail = s.tail
        b.align_roll(s.z)
        if s.parent:
            b.parent = made[s.parent]
            if s.connected:
                assert (b.head - b.parent.tail).length < 1e-6
                b.use_connect = True
        b.use_deform = s.name != 'Root'
        b.inherit_scale = 'NONE' if not meta else 'FULL'
        for c in list(b.collections):
            c.unassign(b)
        groups[s.group].assign(b)
    bpy.ops.object.mode_set(mode='OBJECT')
    for s in spec:
        if meta and not s.source:
            continue
        p = obj.pose.bones[s.source if meta else s.name]
        p.lock_scale = (True,) * 3
        p.lock_location = (s.name not in ("Root", "spine_03"),) * 3
        if not meta:
            p.lock_rotation = (True,) * 3
            p.bone.color.palette = ('THEME09' if not s.source else
                                    'THEME04' if s.name.endswith('_l') else
                                    'THEME03' if s.name.endswith('_r') else 'THEME06')
    return obj


def follow(game, ctrl, spec):
    for s in spec:
        p = game.pose.bones[s.name]
        if not s.source:
            continue
        target = 'root' if s.name == 'Root' else 'ORG-' + s.source
        assert target in ctrl.pose.bones, target
        for typ in (['COPY_LOCATION'] if s.name in {'Root', 'spine_03'} else []) + ['COPY_ROTATION']:
            c = p.constraints.new(typ)
            c.name = ("位移  /  " if typ == 'COPY_LOCATION' else "旋转  /  ") + target
            c.target, c.subtarget = ctrl, target
            c.owner_space = c.target_space = 'POSE'

    def channel(name, source, axis, gain):
        # Transform isolates the local joint twist. Other two output axes are zero.
        c = game.pose.bones[name].constraints.new('TRANSFORM')
        c.name = f"{axis.upper()}  ×  {gain:g}  /  {source}"
        c.target, c.subtarget = game, source
        c.owner_space = c.target_space = 'LOCAL'
        c.map_from = c.map_to = 'ROTATION'
        c.from_rotation_mode = 'SWING_TWIST_' + axis.upper()
        c.to_euler_order = 'XYZ'
        c.mix_mode_rot = 'REPLACE'
        for end, value in [('min', -math.pi), ('max', math.pi)]:
            setattr(c, f'from_{end}_{axis}_rot', value)
            setattr(c, f'to_{end}_{axis}_rot', gain * value)

    for suffix in ("_l", "_r"):
        channel("upperarm_twist_01" + suffix, "upperarm" + suffix, 'y', -.53)
        channel("elbow_helper" + suffix, "lowerarm" + suffix, 'z', .5)
        channel("lowerarm_twist_01" + suffix, "hand" + suffix, 'y', .5)
        channel("lowerarm_twist_02" + suffix, "hand" + suffix, 'y', .9)
        if "wrist_helper" + suffix in game.pose.bones:
            # Start with distal twist. Then interpolate to full wrist swing.
            channel("wrist_helper" + suffix, "hand" + suffix, 'y', .90)
            c = game.pose.bones["wrist_helper" + suffix].constraints.new('COPY_ROTATION')
            c.target, c.subtarget = game, "hand" + suffix
            c.owner_space = c.target_space = 'LOCAL'
            c.influence = .5
            support_wrist(game, suffix)
    bpy.context.view_layer.update()
