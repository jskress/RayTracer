"""
The roofs, as Paris builds them: from walls it shares a building has no slope, only from its street and its court, so
each roof runs on into its neighbor's and the chimneys stand along the walls between.
"""

import numpy as np

from . import frame
from .outlines import area, drawn_in, straightened, turn_of
from .walls import clear_of_windows, style_of
from .writing import chance

DEPTHS = (11, 9, 7.5, 6.2, 5.2, 4.4, 3.7, 3.1, 2.6, 2.1, 1.7, 1.3, 1.0, 0.7, 0.45)
NEAR, MIDDLING = 650, 1100  # dormers within the one, chimneys within the other


def covering(b):
    """What a roof is laid with: 0 zinc, 1 slate, 2 tile, 3 flat."""
    first = b['roof'][:1]
    if b['use'] == 'Industriel' or first in ('4', '9'):
        return 3
    if first == '2':
        return 1 if b['roof'] != '23' or chance(b['id'], 1) < 0.5 else 0
    if first == '1':
        return 2 if b['roof'] != '13' or chance(b['id'], 1) < 0.5 else 0
    if first == '' or b['roof'] == '00':
        return 0 if chance(b['id'], 1) < 0.72 else 1 if chance(b['id'], 1) < 0.84 else 2
    return 0


def sloped(rings, shared, most):
    """The rings drawn in as far as they can be, and how far that is."""
    for depth in DEPTHS:
        if depth > most:
            continue
        inner = []
        for ring, met in zip(rings, shared):
            out = drawn_in(ring, np.where(met, 0.0, depth)) if area(ring) > 0 else widened(ring, depth)
            if out is None:
                break
            inner.append(out)
        else:
            return inner, depth
    return None, 0


def widened(ring, depth):
    """A court's ring, which goes the other way round: drawn in, it grows."""
    n = len(ring)
    d = np.roll(ring, -1, 0) - ring
    u = d / np.hypot(d[:, 0], d[:, 1])[:, None]
    at = ring + np.stack([-u[:, 1], u[:, 0]], 1) * depth
    out = np.empty_like(ring)
    for i in range(n):
        j = i - 1
        cross = u[j, 0] * u[i, 1] - u[j, 1] * u[i, 0]
        if abs(cross) < 1e-3:
            return None
        w = at[i] - at[j]
        out[i] = at[j] + u[j] * (w[0] * u[i, 1] - w[1] * u[i, 0]) / cross
    e = np.roll(out, -1, 0) - out
    return out if ((e * u).sum(1) > 0.02).all() else None


def make():
    found = frame.kept('buildings')
    taken, stacks, dormers = set(), [], []
    for b in found:
        rings = b['rings']
        church = b['kind'] in ('Eglise', 'Chapelle', 'Monument')
        rise = float(np.clip(b['ridge'] - b['eaves'], 0, 20 if church else 9))
        cover = covering(b)
        eaves = b['eaves']
        tall = eaves - b['ground']
        # Most of the records' eaves are a mansard's upper edge: its steep lower slope is a story under them.
        if cover < 2 and rise < 3.2 and tall > 11 and not church and chance(b['id'], 2) < 0.8:
            eaves, rise = eaves - 2.7, rise + 2.7
        style = style_of(b, eaves, cover)
        ridge, eaves = eaves + rise, clear_of_windows(eaves, style)
        rise = max(ridge - eaves, 0.9) if rise >= 0.9 else rise
        b.update(cover=cover, turn=turn_of(rings[0]), stages=[], cap=None)
        flat = cover == 3 or rise < 0.9 or len(rings[0]) > 60
        if not flat:
            at, now, last = rings, eaves, None
            used = 0
            if cover < 2 and rise >= 2.8 and b['far'] < 1500 and not church:
                inner, depth = sloped(rings, b['shared'], 0.75)
                if inner:
                    up = min(3.0, 0.72 * rise)
                    b['stages'].append((now, at, now + up, inner))
                    at, now, used, last = inner, now + up, depth, inner
                    if b['far'] < NEAR:
                        dormers += windows_in(b, rings, eaves, up)
            most = 12 if len(rings) == 1 else 4.5
            inner, depth = sloped(at, b['shared'], most)
            if inner:
                b['stages'].append((now, at, eaves + rise, inner))
                last, now = inner, eaves + rise
            if last is None:
                flat = True
            else:
                b['cap'] = (now, last)
                if b['far'] < MIDDLING and not church:
                    stacks += chimneys(b, rings[0], b['shared'][0], eaves + rise, taken)
        b['eaves'] = eaves if not flat else max(eaves, min(b['middle'], eaves + 6))
        if flat:
            b['stages'], b['cap'], b['cover'] = [], None, 3
            style = style_of(b, b['eaves'], 3)
            b['eaves'] = clear_of_windows(b['eaves'], style)
        b['style'] = style
    frame.keep((found, stacks, dormers), 'roofs')
    return f'{sum(len(b["stages"]) > 0 for b in found)} roofs sloped, {len(stacks)} chimneys, {len(dormers)} dormers'


def windows_in(b, rings, eaves, up):
    out = []
    for ring, met in zip(rings, b['shared']):
        d = np.roll(ring, -1, 0) - ring
        for k in range(len(ring)):
            long = np.hypot(*d[k])
            if met[k] or long < 3:
                continue
            many = int((long - 0.8) / 2.7)
            u = d[k] / long
            way = np.degrees(np.arctan2(u[1], -u[0]))  # a dormer looks along +Z, out over the street
            for j in range(many):
                at = ring[k] + d[k] * (j + 0.5) / many
                lit = chance(b['id'] * 7 + k, 30 + j) < 0.35
                out.append((at[0], eaves, at[1], way, int(lit)))
    return out


def chimneys(b, ring, met, ridge, taken):
    out = []
    d = np.roll(ring, -1, 0) - ring
    for k in range(len(ring)):
        long = np.hypot(*d[k])
        if not met[k] or long < 4.5:
            continue
        for t in (0.5,) if long < 13 else (0.3, 0.7):
            at = ring[k] + d[k] * (t + 0.16 * (chance(b['id'] * 5 + k, 3) - 0.5))
            cell = tuple(np.floor(at / 2.4).astype(int))
            if any((cell[0] + i, cell[1] + j) in taken for i in (-1, 0, 1) for j in (-1, 0, 1)):
                continue
            taken.add(cell)
            way = np.degrees(np.arctan2(-d[k][1], d[k][0]))
            kind = int(3 * chance(b['id'] * 5 + k, 4))
            out.append((at[0], ridge + 0.9 + 0.9 * chance(b['id'] * 5 + k, 5), at[1], way, kind))
    return out
