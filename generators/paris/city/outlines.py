"""Outlines: rings of corners, an N by 2 array each, and what is done to them."""

import numpy as np


def area(p):
    """Its area, signed by the way it goes round."""
    x, y = np.asarray(p).T
    return 0.5 * (np.dot(x, np.roll(y, -1)) - np.dot(y, np.roll(x, -1)))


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


def straightened(p, least=0.3):
    """A ring without corners that turn by next to nothing, or that stand on top of one another."""
    p = list(map(np.asarray, p))
    k = 0
    while k < len(p) and len(p) > 3:
        a, b, c = p[k - 1], p[k], p[(k + 1) % len(p)]
        u, v = b - a, c - b
        lu, lv = np.hypot(*u), np.hypot(*v)
        if lu < least or abs(u[0] * v[1] - u[1] * v[0]) < 0.06 * lu * lv:
            p.pop(k)
            k = max(k - 2, 0)
        else:
            k += 1
    return np.array(p)


def turn_of(p):
    """How far its longest wall is turned from the X axis, in degrees from -45 to 45."""
    d = np.roll(p, -1, 0) - p
    k = int(np.argmax((d**2).sum(1)))
    return (np.degrees(np.arctan2(d[k, 1], d[k, 0])) + 45) % 90 - 45


def turned(p, degrees):
    c, s = np.cos(np.radians(degrees)), np.sin(np.radians(degrees))
    return np.stack([c * p[:, 0] - s * p[:, 1], s * p[:, 0] + c * p[:, 1]], 1)


def drawn_in(p, depths):
    """
    A ring going round with its inside on the left, each side drawn in by a depth of its own; or None where that is
    more than it can be drawn in, a side turning about or vanishing or the ring crossing itself.
    """
    n = len(p)
    d = np.roll(p, -1, 0) - p
    u = d / np.hypot(d[:, 0], d[:, 1])[:, None]
    inward = np.stack([-u[:, 1], u[:, 0]], 1)
    at = p + inward * np.asarray(depths)[:, None]
    out = np.empty_like(p)
    for i in range(n):
        j = i - 1
        cross = u[j, 0] * u[i, 1] - u[j, 1] * u[i, 0]
        if abs(cross) < 1e-3:
            return None
        w = at[i] - at[j]
        out[i] = at[j] + u[j] * (w[0] * u[i, 1] - w[1] * u[i, 0]) / cross
    e = np.roll(out, -1, 0) - out
    if ((e * u).sum(1) < 0.02).any() or area(out) < 0.3 or crosses_itself(out):
        return None
    return out


def crosses_itself(p):
    q = np.roll(p, -1, 0)
    n = len(p)
    for i in range(n):
        for j in range(i + 2, n):
            if i == 0 and j == n - 1:
                continue
            a, b, c, d = p[i], q[i], p[j], q[j]

            def side(o, u, v):
                return (u[0] - o[0]) * (v[1] - o[1]) - (u[1] - o[1]) * (v[0] - o[0])

            if side(a, b, c) * side(a, b, d) < 0 and side(c, d, a) * side(c, d, b) < 0:
                return True
    return False
