"""What stands on the roofs near the aerial views' cameras, and the piers of 1931."""

import numpy as np
from scipy.spatial import cKDTree

from .buildings import BASES, CHRYSLER
from .frame import kept, made
from .infill import LOWER, WEST_STREET, Picture
from .lots import is_old
from .outlines import area, drawn_in
from .writing import chance, lot, num, svg

CAMERA = np.array([-95, 1190])  # of the two aerial views, over Rockefeller Center and looking down the avenues

# The squares, whose trees stand on ground at the height of the lots round them (parts/squares).
SQUARES = [
    (-212, -52, 535, 668), (96, 226, -815, -600), (300, 415, -1520, -1315), (850, 1000, -1450, -1320),
    (-75, 235, -2270, -2120), (1330, 1640, -2080, -1870),
]  # fmt: skip


def make_piers_and_tanks():
    """The piers along both shores, and water tanks on the roofs of what stood in 1931."""
    picture = Picture(LOWER, kept('lower-lots.pkl'))
    west, east = picture.shores()
    rng = np.random.default_rng(31)
    piers = []

    def pier(shore, z, away, long, wide):
        a, b = np.array([shore(z - 90), z - 90]), np.array([shore(z + 90), z + 90])
        d = (b - a) / np.hypot(*(b - a))
        piers.append((np.array([shore(z), z]), np.array([-away * d[1], away * d[0]]), long, wide, rng.random()))

    z = WEST_STREET[0, 1] + 60
    while z < 1500:
        long = rng.uniform(190, 265) if z > -3600 else rng.uniform(150, 215)
        wide = rng.choice([22, 27, 33])
        pier(west, z, 1, long, wide)
        z += wide + rng.uniform(48, 75)
    z = -5650
    while z < -3300:
        long = rng.uniform(110, 160)
        wide = rng.choice([18, 24])
        pier(east, z, -1, long, wide)
        z += wide + rng.uniform(45, 70)

    tanks = 0
    with open(made('ny-then.igl'), 'w') as f:
        f.write("primitive NyPiers() -> group {\n    return group {\n")
        for k, (place, out, long, wide, draw) in enumerate(piers):
            turn = np.degrees(np.arctan2(out[1], out[0]))
            f.write(
                f"        object NyPier({k}, {num(long)}, {wide}, {1 if draw < 0.22 and long > 185 else 0}) {{ "
                f"rotate Y {num(-turn)}  translate [{num(place[0])}, 0, {num(place[1])}] }}\n"
            )
        f.write("    }\n}\n")
        f.write("primitive NyRoofs() -> group {\n    return group {\n")
        for l in picture.old:
            x, z = l['mid']
            if z > 1100 or np.hypot(x, z) > 2600 or l['foot'] < 170 or l['bin'] == CHRYSLER:
                continue
            u = chance(l['bin'], 9)
            if u > (0.75 if l['top'] - l['g'] > 24 else 0.33):
                continue
            # On the widest of its roofs near its top, somewhere about the middle.
            h, rings = max(
                l['pieces'], key=lambda p: (p[0] > l['top'] - 9) * abs(np.ptp(p[1][0][:, 0]) * np.ptp(p[1][0][:, 1]))
            )
            ring = np.asarray(rings[0])
            size = ring.max(0) - ring.min(0)
            if min(size) < 8 or any(h2 > h + 2 for h2, _ in l['pieces']) and u < 0.2:
                continue
            m = (ring.min(0) + ring.max(0)) / 2
            m = m + size * np.array([chance(l['bin'], 10) - 0.5, chance(l['bin'], 11) - 0.5]) * 0.45
            c, s = np.cos(np.radians(l['turn'])), np.sin(np.radians(l['turn']))
            f.write(
                f"        object NyTank{int(u * 997) % 4}() {{ rotate Y {num(-l['turn'])}  "
                f"translate [{num(c * m[0] - s * m[1])}, {num(h)}, {num(s * m[0] + c * m[1])}] }}\n"
            )
            tanks += 1
        f.write("    }\n}\n")
    return f'{len(piers)} piers, {tanks} tanks'


def make_rims_and_units():
    """Parapets and machinery on the roofs the aerial views look down on; and the squares."""
    lots = kept('lower-lots.pkl')
    rims, units = {'Old': [], 'New': []}, {'Old': [], 'New': []}
    for l in lots:
        d, b, turn = l['mid'] - CAMERA, l['bin'], l['turn']
        if b == CHRYSLER or np.hypot(*d) > 1300 or abs(d[0]) > -d[1] * 0.47 + 70 or l['mid'][1] > 1130:
            continue
        era = 'Old' if is_old(l) and b not in BASES else 'New'
        c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        for i, (h, rings) in enumerate(sorted(l['pieces'], key=lambda p: -p[0])[:6]):
            size = abs(area(rings[0]))
            inner = drawn_in(rings[0], 0.45) if size >= 60 else None
            if inner is None:
                continue
            rims[era].append(
                lot(svg([rings[0], inner]), h + 1.1, h + 5.7, turn).replace(num(h + 5.7 - 6), num(h - 0.3))
            )
            if size <= 260:
                continue
            lo, hi = rings[0].min(0), rings[0].max(0)
            for k in range(min(7, int(size / 220) + 1)):
                p = lo + (hi - lo) * (0.16 + 0.68 * np.array([chance(b + i, 20 + k), chance(b + i, 40 + k)]))
                if any(
                    h2 > h + 1 and (r2[0].min(0) < p + 3).all() and (r2[0].max(0) > p - 3).all()
                    for h2, r2 in l['pieces']
                ):
                    continue
                wide, deep = 2 + 4 * chance(b, 60 + k), 1.5 + 3 * chance(b, 80 + k)
                high = 1.4 + 2.4 * chance(b, 100 + k)
                units[era].append(
                    f"object NyUnit{k % 3}() {{ scale [{num(wide)}, {num(high)}, {num(deep)}]  rotate Y {num(-turn)}  "
                    f"translate [{num(c * p[0] - s * p[1])}, {num(h)}, {num(s * p[0] + c * p[1])}] }}"
                )
    near, grounds = cKDTree(np.array([l['mid'] for l in lots])), np.array([l['g'] for l in lots])
    with open(made('ny-tops.igl'), 'w') as f:
        f.write(
            '''// The rims and machinery of the roofs nearest the two aerial views.
NyRim = material { pigment [0.30, 0.28, 0.26]  specular 0 }
primitive NyUnit0() -> cube { return cube { scale 0.5  translate Y 0.5 } }
primitive NyUnit1() -> cube { return cube { scale 0.5  translate Y 0.5 } }
primitive NyUnit2() -> cylinder { return cylinder { min Y 0  max Y 1  scale [0.5, 1, 0.5] } }
'''
        )
        for era in ('Old', 'New'):
            for name, calls, material in (
                ('Rims', rims[era], 'NyRim'),
                ('Units', units[era], '{ pigment [0.40, 0.40, 0.40]  specular 0 }'),
            ):
                f.write(f"primitive Ny{era}{name}() -> group {{\n    return group {{\n")
                f.write(''.join('        ' + c + '\n' for c in calls) + f"        material {material}\n    }}\n}}\n")
        f.write("primitive NyParks(leaf, lit = 0) -> group {\n    return group {\n")
        for k, (x0, x1, z0, z1) in enumerate(SQUARES):
            ground = np.median(grounds[near.query(((x0 + x1) / 2, (z0 + z1) / 2), k=14)[1]])
            f.write(f"        object NyPark({k + 1}, {x0}, {x1}, {z0}, {z1}, {num(ground + 0.8)}, leaf, lit)\n")
        f.write("    }\n}\n")
    return f'{sum(map(len, rims.values()))} rims, {sum(map(len, units.values()))} units'
