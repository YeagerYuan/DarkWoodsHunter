"""Transfer MPFB Default in the common pre-sculpt surface space; refine for four-weight LBS."""
from collections import Counter
import bpy
import numpy as np
from mathutils.kdtree import KDTree

from joint_support import elbow_mix, redirect_shape_keys, wrist_mix
from proportions import field, smooth
from skeleton import activate, FINGERS


def mesh_obj(name, vertices, faces):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices.tolist(), [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def add_groups(obj, groups):
    for name, values in groups.items():
        g = obj.vertex_groups.new(name=name)
        for i in np.flatnonzero(values > 1.e-7):
            g.add([int(i)], float(values[i]), 'REPLACE')


def read_weights(obj):
    groups = list(obj.vertex_groups.keys())
    result = np.zeros((len(groups), len(obj.data.vertices)))
    for v in obj.data.vertices:
        for g in v.groups:
            result[g.group, v.index] = g.weight
    return dict(zip(groups, result))


def transfer(path, rest):
    with np.load(path) as source:
        names = source["names"].tolist()
        faces = np.split(source["loops"], np.cumsum(source["sizes"])[:-1])
        donor = mesh_obj("Default", source["vertices"], [x.tolist() for x in faces])
        add_groups(donor, dict(zip(names, source['donor'].T)))
    # Work on an unmodified copy with no armature, modifiers or live shape keys.
    target = mesh_obj("Rest", rest, [])
    for name in names:
        target.vertex_groups.new(name=name)
    activate(target)
    mod = target.modifiers.new('MPFB Default', 'DATA_TRANSFER')
    mod.object = donor
    mod.use_object_transform = False
    mod.use_vert_data = True
    mod.data_types_verts = {'VGROUP_WEIGHTS'}
    mod.vert_mapping = 'POLYINTERP_NEAREST'
    mod.layers_vgroup_select_src = 'ALL'
    mod.layers_vgroup_select_dst = 'NAME'
    bpy.ops.object.modifier_apply(modifier=mod.name)
    groups = read_weights(target)
    for obj in (donor, target):
        mesh = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.meshes.remove(mesh)
    assert min(max(x) for x in groups.values()) > .1
    return groups


def reflected(points):
    left = np.flatnonzero(points[:, 0] < 0)
    index = KDTree(len(left))
    for i in np.flatnonzero(points[:, 0] > 0):
        index.insert(points[i], int(i))
    index.balance()
    match = [index.find(p) for p in points[left] * [-1, 1, 1]]
    right = np.array([i for _, i, _ in match])
    assert len(np.unique(right)) == len(left)
    assert max(d for _, _, d in match) < 1.e-6
    return left, right


def refine(x, base, default, game):
    def bone(key):
        return game.data.bones[key + '_l']

    def axis(key, i=1):
        return np.array(bone(key).matrix_local.to_3x3().col[i])

    def root(key):
        return np.array(bone(key).head_local)

    def span(key):
        return bone(key).length

    def ratio(a, b):
        return default[a] / np.maximum(default[a] + default[b], 1e-6)

    upper = axis('upperarm')
    fore = axis('lowerarm')
    hinge = axis('lowerarm', 2)
    tangent = upper + fore
    tangent /= np.linalg.norm(tangent)
    inside = np.cross(hinge, tangent)
    local = x - root('lowerarm')
    t, radius = local @ tangent, local @ inside
    u = (x - root('upperarm')) @ upper / span('upperarm')
    f = local @ fore / span('lowerarm')
    palm = (x - root('hand')) @ axis('hand')
    w = base.copy()
    # The narrow upper-arm join and the proximal clavicle influence come from 04.
    arm = w['upperarm'] + w['lowerarm'] + w['hand']
    proximal, support, distal = wrist_mix(palm, (x - root('hand')) @ axis('hand', 2))
    hand = arm * distal
    shaft = arm * proximal
    w['wrist_helper'] = arm * support
    toward_shoulder, center, toward_wrist = elbow_mix(t, radius)
    w['elbow_helper'] = shaft * center
    prox = shaft * toward_shoulder
    dist = shaft * toward_wrist
    # The upper-arm helper counters part of the shoulder's axial rotation.
    split = ratio('upperarm01', 'upperarm02')
    twist = (.72 * (1 - smooth(u, .2, .81)) + .28 * split) * smooth(u, .025, .24)
    w['upperarm_twist_01'] = prox * twist
    w['upperarm'] = prox * (1 - twist)
    # Split the MPFB distal region into midshaft and near-wrist rings.
    q = ratio("lowerarm02", "lowerarm01")
    mid = smooth(f, .19, .61)
    end = .8 * smooth(f, .48, .98) + .2 * q * smooth(f, .43, .80)
    w['lowerarm'] = dist * (1 - mid)
    w['lowerarm_twist_01'] = dist * mid * (1 - end)
    w['lowerarm_twist_02'] = dist * mid * end
    mc = np.array([default[f'metacarpal{i}'] for i in range(1, 5)])
    total = mc.sum(0)
    area = total / np.maximum(total + default["wrist"], 1e-7)
    # The thumb and knuckles already have phalanx groups. Split only residual hand weight.
    amount = hand * smooth(palm, .011, .060) * (.6 + .4 * area)
    amount *= smooth(total, .002, .13)
    for i, digit in enumerate(FINGERS):
        w[digit + '_metacarpal'] = amount * mc[i] / np.maximum(total, 1e-7)
    w['hand'] = hand - amount
    from digits import paint
    paint(x, w, {n: np.array(bone(n).matrix_local) for n in w})
    return w


def soften_webs(vertices, left, obj, values, labels):
    # Short irregular edges between digits amplify small gradients. Approximate
    # a surface-only diffusion, with more smoothing near the interdigital folds.
    side = np.full(len(vertices), -1, dtype=int)
    side[left] = np.arange(len(left))
    edges = side[np.array([e.vertices[:] for e in obj.data.edges])]
    edges = edges[edges[:, 0] >= 0]
    others = ["thumb"] + list(FINGERS)
    relevance = values[:, [i for i, name in enumerate(labels)
                           if name.split("_")[0] in others]].sum(axis=1)
    i, j = np.concatenate((edges, edges[:, ::-1]), axis=0).T
    use = relevance[i] > .03
    i, j = i[use], j[use]
    length = np.linalg.norm(vertices[left][i] - vertices[left][j], axis=1)
    a = 1. / np.maximum(length, .0007) ** 1.5
    a = a / np.bincount(i, weights=a)[i]
    region = np.stack([sum(values[:, k] for k, name in enumerate(labels)
                           if name.startswith(f + '_')) for f in others], axis=1)
    overlap = region.sum(axis=1) - region.max(axis=1)
    factor = .64 * smooth(overlap, .006, .18)
    for _ in range(5):
        delta = np.zeros_like(values)
        np.add.at(delta, i, a[:, None] * (values[j] - values[i]))
        values += factor[:, None] * delta
    return values


def skin(obj, game, path):
    redirect_shape_keys(obj, game)
    pts = field(obj.data.vertices)
    left, right = reflected(pts)
    base = {k[:-2]: v[left] for k, v in read_weights(obj).items() if k.endswith(".L")}
    default = transfer(path, field(obj.data.attributes["Rest"].data, "vector")[left])
    w = refine(pts[left], base, default, game)
    labels = list(w)
    values = np.array(list(w.values())).T
    assert np.allclose(values.sum(1), 1, atol=1e-4), (min(values.sum(1)), max(values.sum(1)))
    values = soften_webs(pts, left, obj, values, labels)
    # Drop tiny tails before limiting. Stable order also resolves ties identically.
    # Unity 6000.3.21f1 removed all 90 weights below .001 from our initial
    # exported file, even with importer.minBoneWeight set to zero. Prune in
    # the authoring source so both renderers receive the same normalized field.
    values[values < .001] = 0
    discard = np.argsort(-values, axis=1, kind='stable')[:, 4:]
    np.put_along_axis(values, discard, 0, axis=1)
    values /= values.sum(axis=1, keepdims=True)
    print('Per vertex influences, left', Counter(np.count_nonzero(values, axis=1)))
    obj.vertex_groups.clear()
    for suffix, ix in (('_l', left), ('_r', right)):
        groups = {}
        for k, vector in zip(labels, values.T):
            name = k + suffix
            assert name in game.data.bones and max(vector) > .03, (name, max(vector))
            groups[name] = np.zeros(len(pts))
            groups[name][ix] = vector
        add_groups(obj, groups)
    activate(obj)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
