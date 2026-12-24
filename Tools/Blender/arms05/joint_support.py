"""Joint skinning for the two 05 arms. Only the wrist leaves add translation and scale."""
import numpy as np

from proportions import field, smooth


def soft_max(a, b, width):
    return np.maximum(a, b) + .25 * np.maximum(width - abs(a - b), 0)**2 / width


def soft_min(a, b, width):
    return -soft_max(-a, -b, width)


def elbow_mix(length, inside):
    """Blend upper arm, half-angle helper and forearm across the inner fold."""
    # t is distance along the bisector of the two shafts, radius is positive
    # towards the biceps. Measurements below are millimetres. A half swing of
    # 69 degrees covers 150 degrees of total flexion from the 12.52 degree bind.
    t, radius = abs(length) * 1000, inside * 1000
    h = np.deg2rad(69.)
    c, s = np.cos(h), np.sin(h)
    r = soft_max(radius, 21., 9.)
    clearance = .25 * np.tanh(t / 5.) + .0035 * t + .00053 * np.maximum(0., t - 25.)**2
    center = .255 + .05 * (np.minimum(t, 15) / 13)**2
    center = soft_min(center, .30, .05)

    # Under linear skinning the signed depth at this angle is
    # t*(1-total*(1-cos(h))) - delta*sin(h)*r. Solve for the difference
    # in shaft weights, maintaining a rounded transition through the crease.
    delta = (t - clearance) / (s * r + t * (1 - c))
    delta = soft_min(delta, (t * (1 - (1 - c) * center) - clearance) / (s * r), .046)
    total = soft_max(delta, center, .05)
    outside = soft_min(t / 52., 1., .61)
    inward = smooth(radius, -9., 30.)
    delta = outside + (delta - outside) * inward
    total = soft_min(outside + (total - outside) * inward, 1., .10)
    # Hand control back to the main bones before the shoulder and wrist zones.
    shaft = smooth(t, 124., 163.)
    total += (1 - total) * shaft
    delta = np.minimum(total, delta + (1 - delta) * shaft) * np.sign(length)
    return .5 * (total - delta), 1 - total, .5 * (total + delta)


def wrist_mix(length, lateral):
    """Hand-side distances are positive. Give the wider side walls a longer transition."""
    width = .021 + .010 * smooth(abs(lateral), .010, .024)
    delta = soft_min(abs(length) / width, 1., .68) * np.sign(length)
    total = soft_max(abs(delta), .320, .44)
    return .5 * (total - delta), 1 - total, .5 * (total + delta)


def support_wrist(game, side):
    """Derive wrist volume from the evaluated local quaternion after the ORG constraint."""
    p = game.pose.bones['wrist_helper' + side]
    assert not p.children

    def drive(prop, index, expression):
        drv = p.driver_add(prop, index).driver
        drv.type = 'SCRIPTED'
        for key in 'wxyz':
            var = drv.variables.new()
            var.name, var.type = key, 'TRANSFORMS'
            target = var.targets[0]
            target.id, target.bone_target = game, 'hand' + side
            target.transform_type = 'ROT_' + key.upper()
            target.transform_space = 'LOCAL_SPACE'
            target.rotation_mode = 'QUATERNION'
        drv.expression = expression
        assert drv.is_simple_expression, expression

    # (q Y q^-1 - Y)/2 points into the compression. Pure twist about
    # local Y makes it zero. X is dorsopalmar, Y stays at bind length.
    for i, direction in enumerate(('x*y-w*z', '-(x*x+z*z)', 'y*z+w*x')):
        drive('location', i, f'.0154*({direction})*sqrt(min(x*x+z*z,.44))')
    drive('scale', 0, '1+.875*min(.44, (w*z+x*y)*(w*z+x*y)/max(.01,w*w+y*y))')


def redirect_shape_keys(obj, game):
    """Direct changes of girth to either side of the fold. Keep the original slider limits."""
    pts = field(obj.data.vertices)
    limbs = []
    for side in ('_l', '_r'):
        u, f = [game.data.bones[n + side] for n in ('upperarm', 'lowerarm')]
        along = np.array((u.matrix_local.to_3x3().col[1] + f.matrix_local.to_3x3().col[1]).normalized())
        hinge = np.array(f.matrix_local.to_3x3().col[2])
        inward = np.cross(hinge, along)
        local = pts - np.array(f.head_local)
        mask = ((1 - smooth(abs(local @ along), .062, .127)) * smooth(local @ inward, .003, .020)
                * (1 - smooth(abs(local @ hinge), .041, .077)))
        limbs.append((mask, hinge))
    for key in list(obj.data.shape_keys.key_blocks)[1:]:
        if not key.name.endswith(('上臂围度', '前臂围度', '肌肉线条')):
            continue
        v = field(key.data) - pts
        for mask, hinge in limbs:
            across = (v @ hinge)[:, None] * hinge
            v += mask[:, None] * (.18 * across - .82 * (v - across))
        key.data.foreach_set('co', np.ascontiguousarray(pts + v, dtype='f').ravel())
    obj.data.update()
