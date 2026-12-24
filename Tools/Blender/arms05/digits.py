"""Rebalance the transferred finger zones over the calibrated joint centres."""
import numpy as np

from proportions import smooth


def paint(x, weights, matrices):
    fingers = ['index', 'middle', 'ring', 'pinky']
    names = {f: [f + '_01', f + '_02', f + '_03'] for f in fingers + ['thumb']}
    pools = [weights[f + '_metacarpal'] + sum(weights[n] for n in names[f]) for f in fingers]
    # The donor has an intentional wrist component. Transition from that base to
    # individual digit ownership before the web, leaving the thumb independent.
    total = sum(pools)
    moved = weights['hand'] * smooth(total, .46, .94)
    weights['hand'] -= moved
    pools = np.stack(pools, axis=0) * (1. + moved / np.maximum(total, 1.e-6))
    for f, region in zip(fingers + ['thumb'], list(pools) + [sum(weights[n] for n in names['thumb'])]):
        sections = names[f]
        parts = []
        scale = {"index": 1., "middle": 1., "ring": .94, "pinky": .83, "thumb": 1.08}[f]
        for j, name in enumerate(sections):
            m = matrices[name]
            direction = m[:3, 1]
            if j > 0:
                direction = direction + matrices[sections[j - 1]][:3, 1]
                direction = direction / np.linalg.norm(direction)
            p = (x - m[:3, 3]) * 1000
            u = p @ direction
            pad = smooth(-(p @ m[:3, 0]), -4, 6)
            width = ((20., 13., 10.)[j] + (10., 6., 5.)[j] * pad) * scale
            if f == 'thumb' and j == 1:
                width *= 1.35
            parts.append(smooth(u, -width, width))
        a, b, c = parts
        if f == 'thumb':
            a = np.ones_like(a)
        else:
            weights[f + '_metacarpal'] = region * (1 - a)
        weights[sections[0]] = region * a * (1 - b)
        weights[sections[1]] = region * a * b * (1 - c)
        weights[sections[2]] = region * a * b * c
