"""
The ground: Manhattan in tiles that stand at the height the records give there, the other shores at one height each.
With it, the taller buildings across the East River.
"""

import collections

import numpy as np
from scipy.spatial import cKDTree

from .frame import FOOT, boroughs, coasts, jersey_shore, keep, kept, local, made
from .outlines import area, box, crosses_itself, plainer, plainer_uncrossed, split, tiles
from .records import FIRST, read
from .writing import chance, num, quote, svg

# Central Park, whose ground is the other library's: the tiles are cut at its walls, and lie lower within.
PARK = (-766.0, 67.0, 2091.0, 6171.0)
FAR_FROM_ANYTHING = -11.0  # the ground where no lot is near to say

# The Hudson's shore as West Street ran, before Battery Park City was made: at the Battery, Liberty Street and
# Chambers Street.
WEST_STREET = np.array([local(-74.0165, 40.7053), local(-74.0146, 40.7108), local(-74.0131, 40.7170)])


def cut_at_the_park(ring):
    ring = np.asarray(ring, float)
    x0, x1, z0, z1 = PARK
    lo, hi = ring.min(0), ring.max(0)
    if hi[0] <= x0 or lo[0] >= x1 or hi[1] <= z0 or lo[1] >= z1:
        return [ring]
    pieces = [ring]
    for axis, at in ((0, x0), (0, x1), (1, z0), (1, z1)):
        pieces = [q for p in pieces for side in (1, -1) for q in split(p, axis, at, side) if abs(area(q)) > 1]
    return pieces


def in_the_park(ring):
    x, z = np.mean(ring, 0)
    return PARK[0] < x < PARK[1] and PARK[2] < z < PARK[3]


def is_landfill(ring):
    x, z = np.mean(ring, 0)
    return -5480 < z < WEST_STREET[-1, 1] and x < np.interp(z, WEST_STREET[:, 1], WEST_STREET[:, 0]) - 35


def is_a_river_island(outline):
    """Roosevelt Island or Mill Rock: more grass than streets, so not lit as Manhattan's streets are."""
    x, z = np.mean(outline, 0)
    return x > 1650 and 1000 < z < 5300


def write_tiles(f, name, places, foot, indent='        '):
    f.write(f"primitive {name}() -> group {{\n    return group {{\n")
    for ring, top in places:
        f.write("%sobject NyA(%s, %s, %d)\n" % (indent, quote(svg([ring])), num(top), foot))
    f.write("    }\n}\n")


def make():
    lots = kept('lower-lots.pkl')
    near, grounds = cKDTree(np.array([l['mid'] for l in lots])), np.array([l['g'] for l in lots])

    def height(place):
        d, i = near.query(place, k=8)
        return np.median(grounds[i]) if d[0] < 250 else FAR_FROM_ANYTHING

    manhattan, islands, others = [], [], []
    for name, rings in boroughs():
        for p in rings:
            nearest = np.hypot(*p.T).min()
            if abs(area(p)) < 4000 or nearest > 24000:
                continue
            if name == 'Manhattan' and nearest < 6000:
                ground = islands if is_a_river_island(p) else manhattan
                for whole in tiles(plainer_uncrossed(p, 3.0), *box(p), 12, 150):
                    h = height(np.mean(whole, 0))
                    ground += [(t, -14.6 if in_the_park(t) else h) for t in cut_at_the_park(whole)]
            else:
                plain = plainer_uncrossed(p, 3.0 if nearest < 6000 else 12.0)
                others += [(t, -12.5) for t in tiles(plain, *box(p), 14, 5000)]

    joined = coasts()
    shore = jersey_shore(joined)
    inland = [[-26000, shore[-1][1]], [-26000, -22000], [shore[0][0], -22000]]
    off = 6.0
    while off > 0.05 and crosses_itself(np.vstack([plainer(shore, off), inland])):
        off /= 2
    jersey = np.vstack([plainer(shore, off), inland])
    jersey = [(t, -12.0) for t in tiles(jersey, *box(jersey), 14, 6000, 90)]
    for lo, hi in (
        ((-1700, -7450), (-1100, -6750)),
        ((-1550, -8300), (-1000, -7950)),
    ):  # Ellis Island, Liberty Island
        for c in joined:
            closed = np.hypot(*(c[0] - c[-1])) < 1
            if closed and (c.min(0) > lo).all() and (c.max(0) < hi).all() and abs(area(c)) > 3000:
                jersey.append((plainer(c, 2.0), -12.0))

    with open(made('ny-land.igl'), 'w') as f:
        write_tiles(f, 'NyLandfill', [m for m in manhattan if is_landfill(m[0])], -40)
        write_tiles(f, 'NyManhattanGround', [m for m in manhattan if not is_landfill(m[0])], -40)
        write_tiles(f, 'NyRiverIslands', islands, -40)
        write_tiles(f, 'NyOtherShores', others, -40)
        write_tiles(f, 'NyJerseyShore', jersey, -40)
    return (
        f'{len(manhattan)} tiles of Manhattan, {len(islands)} of the islands in the East River, '
        f'{len(others)} of the other boroughs, {len(jersey)} of New Jersey'
    )


def make_over_the_river():
    """Brooklyn's and Queens's taller buildings, as far as the first records go."""
    out, count = collections.defaultdict(list), 0
    for r in read(FIRST):
        if r['base_bbl'][0] == '1':
            continue
        height, number = float(r['height_roof'] or 0) * FOOT, int(r.get('bin') or 0)
        year = int(float(r.get('construction_year') or 0))
        if number == 4003487:
            year = 2000  # a tower of this century on a lot the records date 1929
        if year < 1946:
            wears = 'P%d' % int(chance(number) * 8)
        elif year < 1995 or height < 70:
            wears = 'M%d' % int(chance(number) * 4)
        else:
            wears = 'G%d' % int(chance(number) * 3)
        for poly in r['the_geom']['coordinates']:
            p = np.array([local(*q) for q in poly[0][:-1]])
            x, z = p.mean(0)
            if abs(area(p)) < 60 or x > 9000 or z < -13000:
                continue
            call = "object NyA(%s, %s, -20)" % (quote(svg([plainer(p, 1.0)])), num(height - 10))
            out['Old' if 0 < year <= 1931 else 'New', wears].append((p.mean(0), call))
            count += 1
    keep(dict(out), 'over-the-river.pkl')
    return f'{count} buildings across the river'
