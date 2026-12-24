"""Rest-length changes. Translate joint regions rigidly, distribute the change on shafts."""
import numpy as np
from mathutils import Vector


def field(items, key="co"):
    a = np.empty((len(items), 3), dtype="f")
    items.foreach_get(key, a.ravel())
    return a.astype(float)


def smooth(x, start, end):
    t = np.clip((x - start) / (end - start), 0, 1)
    return t * t * (3 - 2 * t)


def sizes(spec, mode):
    u, f = (next(j for j in spec if j.name == k) for k in ("upperarm_l", "lowerarm_l"))
    old = np.array([(j.tail - j.head).length for j in (u, f)])
    options = {
        "source": old,
        "balanced": old.sum() * np.array([278, 241]) / 519,
        "median": np.array([.278, .241]),
    }
    if mode in options:
        return options[mode]
    lengths = np.array([float(x) / 1000 for x in mode.split(",")])
    if lengths.shape != (2,) or not np.isfinite(lengths).all() or min(lengths) <= 0:
        raise ValueError("Use a preset or upper,lower lengths in mm")
    return lengths


def reshape(obj, spec, mode):
    targets = sizes(spec, mode)
    j = {b.name: b for b in spec}
    points = field(obj.data.vertices)
    change = np.zeros_like(points)
    for side in ("l", "r"):
        upper, fore = j["upperarm_" + side], j["lowerarm_" + side]
        shoulder, elbow = upper.head.copy(), fore.head.copy()
        u, f = upper.tail - shoulder, fore.tail - elbow
        du = u.normalized() * (targets[0] - u.length)
        df = f.normalized() * (targets[1] - f.length)

        def offset(v):
            x = ((v - np.array(shoulder)) @ np.array(u)) / u.length_squared
            y = ((v - np.array(elbow)) @ np.array(f)) / f.length_squared
            return (smooth(x, .16, .82)[..., None] * np.array(du) +
                    smooth(y, .14, .85)[..., None] * np.array(df))

        mask = points[:, 0] < 0 if side == 'l' else points[:, 0] > 0
        change[mask] = offset(points[mask])
        for b in spec:
            if not b.name.endswith("_" + side):
                continue
            if b.name.startswith('upperarm_twist'):
                for end in ('head', 'tail'):
                    v = getattr(b, end)
                    setattr(b, end, v + du * ((v - shoulder).dot(u) / u.length_squared))
            elif b.name.startswith('lowerarm_twist'):
                for end in ('head', 'tail'):
                    v = getattr(b, end)
                    setattr(b, end, v + du + df * ((v - elbow).dot(f) / f.length_squared))
            elif b.name.startswith("elbow_helper"):
                b.head, b.tail = b.head + du, b.tail + du
            else:
                b.head += Vector(offset(np.array(b.head)))
                b.tail += Vector(offset(np.array(b.tail)))
    for data in [obj.data.vertices] + [k.data for k in obj.data.shape_keys.key_blocks]:
        data.foreach_set("co", np.ascontiguousarray(field(data) + change, dtype="f").ravel())
    obj.data.update()
    obj["upperarm_mm"], obj["lowerarm_mm"] = map(float, targets * 1000)
    print('Lengths:', mode, np.round(targets * 1000, 3), 'mm')
