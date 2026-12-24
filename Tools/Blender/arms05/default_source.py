"""Build a small MPFB Default weight donor. Run only in the original hm08 seed."""
import json
import os
from pathlib import Path

import bpy
import numpy as np
from mathutils.kdtree import KDTree


def unit(v):
    return v / np.linalg.norm(v)


def neutral(p, elbow, shoulder):
    # Match the neutral, pre-sculpt coordinates stored as Rest in the 04 mesh.
    axis = (unit(shoulder - elbow) - unit(-elbow)) * 0.5
    t = np.clip(((p - elbow) @ axis + 39) / 78, 0, 1)
    a = np.radians(-53) * t * t * (3 - 2 * t)
    x, y, z = (p - elbow).T
    q = np.stack([x * np.cos(a) - y * np.sin(a), x * np.sin(a) + y * np.cos(a), z], axis=1)
    return (q + elbow) * 0.001067 - [0.095, 0, 0]


def main():
    assert bpy.app.background
    work = Path(os.environ["A"]) / "制作"
    cage = json.loads((work / "left.json").read_text())
    directory = Path(os.environ["MP"]) / "data" / "rigs" / "standard"
    groups = json.loads((directory / "weights.default.json").read_text())
    assert groups["license"] == "CC0"
    bones = bpy.data.objects["Human.rig"].data.bones
    human = bpy.data.objects["Human"]
    assert "upperarm_l" in bones

    def joint(b):
        return np.array(bones[b + "_l"].head_local)

    origin = joint("hand")
    y = unit(joint("middle_01") - origin)
    z = unit(np.cross(joint("index_01") - joint("pinky_01"), y))
    frame = np.array([np.cross(y, z), y, z])
    points = np.array([v.co for v in human.shape_key_add(name="Mix", from_mix=True).data])
    source = (points - origin) @ frame.T * 1000
    tree = KDTree(len(points))
    for i, v in enumerate(source):
        tree.insert(v, i)
    tree.balance()
    names = ["upperarm01", "upperarm02", "lowerarm01", "lowerarm02", "wrist"]
    names += ["metacarpal" + str(i) for i in range(1, 5)]
    weights = np.zeros((len(points), len(names)))
    for j, name in enumerate(names):
        for i, w in groups["weights"][name + ".L"]:
            weights[i, j] = w

    # At the cut created by cage.py, interpolate only the bisected vertices.
    p = np.array(cage["P"])
    donor = np.zeros((len(p), len(names)))
    cut = 0
    for i, v in enumerate(p):
        near = tree.find_n(v, 4)
        if near[0][2] < 0.002:
            donor[i] = weights[near[0][1]]
        else:
            cut += 1
            donor[i] = np.average([weights[k] for _, k, _ in near], axis=0,
                                  weights=[1 / d ** 2 for _, _, d in near])
    assert cut <= 64
    b = cage["B"]
    verts = neutral(p, np.array(b["lowerarm"][0]), np.array(b["upperarm"][0]))
    faces = cage["F"]
    np.savez_compressed(work / "05" / "default.npz", names=names, donor=donor.astype("f"),
                        vertices=verts.astype("f"), loops=np.concatenate(faces).astype("i"),
                        sizes=np.array([len(f) for f in faces], dtype="i"))
    print("MPFB Default", len(verts), "surface vertices,", cut, "on cut ring.")
    for j, name in enumerate(names):
        print(name, sum(donor[:, j] > 0), np.round(np.average(p, axis=0, weights=donor[:, j]), 2))


if __name__ == "__main__":
    main()
