"""How a building is written: outlines in decimeters as SVG paths, lots as calls on `NyA` and `NyT` (parts/styles)."""

import zlib

import numpy as np


def chance(building, purpose=0):
    """A number from nought to one of a building's own, the same every time."""
    return (zlib.crc32(b'%d/%d' % (building, purpose)) & 0xFFFFFFFF) / 2**32


def num(v):
    return ('%.1f' % v).rstrip('0').rstrip('.')


def svg(rings):
    s = ''
    for ring in rings:
        whole = np.rint(np.asarray(ring) * 10).astype(int)
        corners = [tuple(whole[0])]
        for p in whole[1:]:
            if tuple(p) != corners[-1]:
                corners.append(tuple(p))
        # Each ring starts from nought, not from the last one's start.
        s += 'M%d%s%d' % (corners[0][0], '' if corners[0][1] < 0 else ' ', corners[0][1])
        last = ''
        for a, b in zip(corners, corners[1:]):
            x, y = b[0] - a[0], b[1] - a[1]
            if y == 0:
                s += 'h%d' % x
                last = 'h'
            elif x == 0:
                s += 'v%d' % y
                last = 'v'
            else:
                s += ('l' if last != 'l' else ('' if x < 0 else ' ')) + '%d%s%d' % (x, '' if y < 0 else ' ', y)
                last = 'l'
        s += 'z'
    return s


def quote(s, width=88):
    return ' +\n'.join("'%s'" % s[i : i + width] for i in range(0, len(s), width))


def lot(path, top, ground, turn):
    """A building from six meters under the ground to its top, its outline along its own walls and so turned."""
    if turn:
        return f"object NyT({quote(path)}, {num(top)}, {num(ground - 6)}, {num(turn)})"
    return f"object NyA({quote(path)}, {num(top)}, {num(ground - 6)})"


def sloping(ring):
    """
    A sloping piece of roof, corners [x, y, z], as triangles: its face, cut by its ears, and the walls under its edges
    down to its lowest place.
    """
    p = ring[:, [0, 2]]
    n = len(ring)
    turned = 0.5 * sum(p[i, 0] * p[(i + 1) % n, 1] - p[(i + 1) % n, 0] * p[i, 1] for i in range(n))
    left = list(range(n)) if turned > 0 else list(range(n))[::-1]
    out = []

    def side(o, u, v):
        return (u[0] - o[0]) * (v[1] - o[1]) - (u[1] - o[1]) * (v[0] - o[0])

    tries = 0
    while len(left) > 3 and tries < 4000:
        tries += 1
        for k in range(len(left)):
            i, j, m = left[k - 1], left[k], left[(k + 1) % len(left)]
            if side(p[i], p[j], p[m]) <= 1e-9:
                continue
            if any(
                side(p[i], p[j], p[r]) >= 0 and side(p[j], p[m], p[r]) >= 0 and side(p[m], p[i], p[r]) >= 0
                for r in left
                if r not in (i, j, m)
            ):
                continue
            out.append((ring[i], ring[j], ring[m]))
            left.pop(k)
            break
        else:
            break
    if len(left) == 3:
        out.append(tuple(ring[i] for i in left))
    low = ring[:, 1].min()
    for i in range(n):
        u, v = ring[i], ring[(i + 1) % n]
        under_u, under_v = u.copy(), v.copy()
        under_u[1] = under_v[1] = low
        if u[1] - low > 0.3:
            out.append((u, under_u, v))
        if v[1] - low > 0.3:
            out.append((v, under_u, under_v))
    return out


def triangle(corners, turn):
    c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
    return 'triangle { points %s, %s, %s }' % tuple(
        '[%s, %s, %s]' % (num(c * v[0] - s * v[2]), num(v[1]), num(s * v[0] + c * v[2])) for v in corners
    )
