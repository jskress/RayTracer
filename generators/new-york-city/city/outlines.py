"""Outlines: rings of corners, an N by 2 array each, and what is done to them."""

import numpy as np


def area(p):
    """Its area, signed by the way it goes round."""
    x, y = np.asarray(p).T
    return 0.5 * (np.dot(x, np.roll(y, -1)) - np.dot(y, np.roll(x, -1)))


def box(p):
    """The least and most of it along x, then along z."""
    return np.array([p.min(0), p.max(0)]).T.ravel()


def plainer(p, off):
    """A ring with the corners left out that lie within `off` of the line past them (Douglas and Peucker's)."""
    p = np.array(p)
    n = len(p)
    if n < 5:
        return p

    def between(a, b):
        if b <= a + 1:
            return []
        d = p[b % n] - p[a % n]
        length = np.hypot(*d)
        q = p[[k % n for k in range(a + 1, b)]] - p[a % n]
        e = np.abs(q[:, 0] * d[1] - q[:, 1] * d[0]) / length if length > 1e-9 else np.hypot(q[:, 0], q[:, 1])
        k = int(np.argmax(e))
        if e[k] <= off:
            return []
        k += a + 1
        return between(a, k) + [k] + between(k, b)

    far = int(np.argmax(((p - p[0]) ** 2).sum(1)))
    return p[[k % n for k in [0] + between(0, far) + [far] + between(far, n)]]


def plainer_or_box(p, off):
    """A ring made plainer, or its box if it all but fills that."""
    lo, hi = p.min(0), p.max(0)
    if abs(area(p)) > 0.965 * np.prod(hi - lo):
        return np.array([lo, [hi[0], lo[1]], hi, [lo[0], hi[1]]])
    q = plainer(p, off)
    return q if len(q) > 2 else p


def holds(ring, place):
    """Whether a place is inside a ring."""
    x, z = place
    inside, n = False, len(ring)
    for i in range(n):
        (a, b), (c, d) = ring[i], ring[(i + 1) % n]
        if (b > z) != (d > z) and x < (c - a) * (z - b) / (d - b) + a:
            inside = not inside
    return inside


def hull(p):
    p = sorted(map(tuple, p))

    def half(p):
        h = []
        for q in p:
            while (
                len(h) > 1
                and (h[-1][0] - h[-2][0]) * (q[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (q[0] - h[-2][0]) <= 0
            ):
                h.pop()
            h.append(q)
        return h

    return np.array(half(p)[:-1] + half(p[::-1])[:-1])


def turn_of(p):
    """The direction of a building's walls, in degrees from +X toward +Z: that of its tightest box."""
    h = hull(p)
    best = (1e18, 0)
    for i in range(len(h)):
        d = h[(i + 1) % len(h)] - h[i]
        if np.hypot(*d) < 2:
            continue
        t = np.degrees(np.arctan2(d[1], d[0])) % 90
        c, s = np.cos(np.radians(t)), np.sin(np.radians(t))
        q = np.stack([c * h[:, 0] + s * h[:, 1], -s * h[:, 0] + c * h[:, 1]], 1)
        a = np.prod(q.max(0) - q.min(0))
        if a < best[0] - 1e-6:
            best = (a, t)
    t = best[1] if best[1] <= 45 else best[1] - 90
    return 0.0 if abs(t) < 1.2 else round(t, 1)


def clip(p, axis, at, side):
    """The part of an outline on one side of a line, as one ring."""
    out, n = [], len(p)
    for i in range(n):
        a, b = p[i], p[(i + 1) % n]
        da, db = side * (a[axis] - at), side * (b[axis] - at)
        if da >= 0:
            out.append(a)
        if (da >= 0) != (db >= 0):
            out.append(a + (b - a) * da / (da - db))
    return out


def split(p, axis, at, side):
    """
    The parts of an outline on one side of a line, each an outline of its own.  Cut as one, they were left joined by
    edges running along the line, which stood as walls across the water between them.
    """
    p = np.asarray(p, float)
    n = len(p)
    d = side * (p[:, axis] - at)
    inside = d >= 0
    if inside.all():
        return [p]
    if not inside.any():
        return []
    crossings = []  # in order round it: where along the line, going in, its point, the edge's end
    for i in range(n):
        j = (i + 1) % n
        if inside[i] != inside[j]:
            q = p[i] + (p[j] - p[i]) * d[i] / (d[i] - d[j])
            q[axis] = at
            crossings.append((q[1 - axis], bool(inside[j]), q, j))
    m = len(crossings)
    order = sorted(range(m), key=lambda k: crossings[k][0])
    mate = {}
    for a, b in zip(order[::2], order[1::2]):
        mate[a] = b
        mate[b] = a
    if any(crossings[a][1] == crossings[b][1] for a, b in mate.items()):
        return [np.array(clip(list(p), axis, at, side))]
    out, left = [], {k for k in range(m) if crossings[k][1]}
    while left:
        first = k = min(left)
        ring = []
        while True:
            left.discard(k)
            ring.append(crossings[k][2])
            leaving = (k + 1) % m
            i = crossings[k][3]
            while i != crossings[leaving][3]:
                ring.append(p[i])
                i = (i + 1) % n
            ring.append(crossings[leaving][2])
            k = mate[leaving]
            if k == first:
                break
        out.append(np.array(ring))
    return out


def crosses_itself(p):
    """Whether any two of an outline's edges cross: each looked at beside those that begin before it ends."""
    p = np.asarray(p, float)
    n = len(p)
    a, b = p, np.roll(p, -1, 0)
    lo, hi = np.minimum(a, b), np.maximum(a, b)
    o = np.argsort(lo[:, 0])
    a, b, lo, hi = a[o], b[o], lo[o], hi[o]

    def side(o, u, v):
        return (u[..., 0] - o[..., 0]) * (v[..., 1] - o[..., 1]) - (u[..., 1] - o[..., 1]) * (v[..., 0] - o[..., 0])

    last = np.searchsorted(lo[:, 0], hi[:, 0], side='right')
    for i in range(n):
        k = np.arange(i + 1, last[i])
        k = k[(lo[k, 1] <= hi[i, 1]) & (hi[k, 1] >= lo[i, 1])]
        if len(k) == 0:
            continue
        apart = side(a[i], b[i], a[k]) * side(a[i], b[i], b[k]) < 0
        if (apart & (side(a[k], b[k], a[i][None]) * side(a[k], b[k], b[i][None]) < 0)).any():
            return True
    return False


def plainer_uncrossed(p, off):
    """A ring with fewer corners, but never so few that it crosses itself."""
    while off > 0.05:
        q = plainer(p, off)
        if not crosses_itself(q):
            return q
        off /= 2
    return p


def tiles(p, x0, x1, z0, z1, corners, most, least=60):
    """An outline cut in halves until each piece is no wider than `most` and has few corners, or is small enough."""
    pieces = [np.asarray(p, float)]
    for axis, at, side in ((0, x0, 1), (0, x1, -1), (1, z0, 1), (1, z1, -1)):
        pieces = [q for p in pieces for q in split(p, axis, at, side)]
    wide, out = max(x1 - x0, z1 - z0), []
    for p in pieces:
        if len(p) < 3 or abs(area(p)) < 30:
            continue
        if wide <= most and (len(p) <= corners or wide < least):
            out.append(p)
        elif x1 - x0 > z1 - z0:
            m = (x0 + x1) / 2
            out += tiles(p, x0, m, z0, z1, corners, most, least) + tiles(p, m, x1, z0, z1, corners, most, least)
        else:
            m = (z0 + z1) / 2
            out += tiles(p, x0, x1, z0, m, corners, most, least) + tiles(p, x0, x1, m, z1, corners, most, least)
    return out


def drawn_in(p, d):
    """An outline moved in by `d`, or none where that leaves too little of it."""
    p = np.asarray(p, float)
    if area(p) < 0:
        p = p[::-1]
    out = []
    for i in range(len(p)):
        a, b, c = p[i - 1], p[i], p[(i + 1) % len(p)]
        u = (b - a) / max(np.hypot(*(b - a)), 1e-9)
        v = (c - b) / max(np.hypot(*(c - b)), 1e-9)
        k = 1 + u @ v
        if k < 0.15:
            return None
        out.append(b + d * (np.array([-u[1], u[0]]) + np.array([-v[1], v[0]])) / k)
    q = np.array(out)
    return q if area(q) > 0.35 * area(p) and area(q) > 12 else None
