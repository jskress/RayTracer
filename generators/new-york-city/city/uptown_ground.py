"""
The island's ground uptown: the tiles the other library left low for want of a lot near, cut small and at the heights
of what stands round them; and which of it is park.  A park is open ground well away from anything that stands or
stood there.
"""

import matplotlib
import numpy as np
from scipy.ndimage import distance_transform_edt, label
from scipy.spatial import cKDTree

from .central_park import X0, X1, Z0, Z1
from .frame import boroughs, kept, made
from .ground import FAR_FROM_ANYTHING, is_a_river_island, write_tiles
from .infill import CELL
from .outlines import area, box, plainer, plainer_uncrossed, split, tiles
from .writing import quote, svg

matplotlib.use('Agg')
from matplotlib import pyplot  # noqa: E402


def parks():
    """The parks as a picture, the places of its cells, and as outlines."""
    p = kept('upper-picture.pkl')
    full, land = p['built'], p['land']
    for x, z in p['places']:
        i, j = int((z - p['z0']) / CELL), int((x - p['x0']) / CELL)
        full[max(i - 3, 0) : i + 4, max(j - 2, 0) : j + 3] = True
    deep, wide = full.shape
    x, z = p['x0'] + CELL * (np.arange(wide) + 0.5), p['z0'] + CELL * (np.arange(deep) + 0.5)
    xx, zz = np.meshgrid(x, z)
    away = distance_transform_edt(~full) * CELL
    open_ground = (away > 42) & land
    park = (distance_transform_edt(~open_ground) * CELL < 26) & land & (away > 9)
    park &= ~((xx > X0 - 25) & (xx < X1 + 25) & (zz > Z0 - 25) & (zz < Z1 + 25))  # Central Park, made by hand
    park &= ~((xx < -1560) & (zz < 3150))  # the rail yards
    park &= zz > 2200
    park &= ~((xx > 1300) & (zz < 5200) & (xx > 1700))  # Welfare Island
    numbered, count = label(park)
    size = np.bincount(numbered.ravel()) * CELL * CELL
    park = np.isin(numbered, [i for i in range(1, count + 1) if size[i] > 16000])
    rings = pyplot.contour(x, z, park.astype(float), [0.5]).allsegs[0]
    rings = [plainer(r[:-1], 7.0) for r in rings if len(r) > 8 and abs(area(r)) > 6000]
    return park, x, z, rings


def make():
    lower, upper = kept('lower-lots.pkl'), kept('upper-lots.pkl')
    park, x, z, rings = parks()
    with open(made('up-greens.igl'), 'w') as f:
        f.write("NyUptownGreens = path { svg " + quote(svg([r / 10 for r in rings])) + " }\n")

    near_lower, lower_grounds = cKDTree(np.array([l['mid'] for l in lower])), np.array([l['g'] for l in lower])
    near, grounds = cKDTree(np.array([l['mid'] for l in lower + upper])), np.array([l['g'] for l in lower + upper])

    def height_there(place):  # in the other library, as ground.py has it
        d, i = near_lower.query(place, k=8)
        return np.median(lower_grounds[i]) if d[0] < 250 else FAR_FROM_ANYTHING

    def height(place):
        d, i = near.query(place, k=10)
        weight = 1 / (d + 25) ** 2
        return max(-10.6, float((weight * grounds[i]).sum() / weight.sum()))

    def is_park(place):
        j, i = int((place[0] - x[0] + CELL / 2) / CELL), int((place[1] - z[0] + CELL / 2) / CELL)
        round_it = park[max(i - 3, 0) : i + 4, max(j - 3, 0) : j + 4]
        return round_it.size and round_it.mean() > 0.5

    paved, green, islands = [], [], []
    for name, outlines in boroughs():
        if name != 'Manhattan':
            continue
        for p in outlines:
            if abs(area(p)) < 4000:
                continue
            streets = islands if is_a_river_island(p) else paved
            for whole in tiles(plainer_uncrossed(p, 3.0), *box(p), 12, 150):
                middle = np.mean(whole, 0)
                if height_there(middle) != FAR_FROM_ANYTHING or middle[1] < 1500:
                    continue
                whole = np.asarray(whole)
                lo, hi = whole.min(0), whole.max(0)
                at_central_park = (lo < [X1 + 2, Z1 + 2]).all() and (hi > [X0 - 2, Z0 - 2]).all()
                pieces = [whole]
                if (
                    park[(z > lo[1] - 8) & (z < hi[1] + 8)][:, (x > lo[0] - 8) & (x < hi[0] + 8)].any()
                    or at_central_park
                ):
                    for axis, at in ((0, X0), (0, X1), (1, Z0), (1, Z1)):
                        pieces = [
                            q for r in pieces for s in (1, -1) for q in split(r, axis, at, s) if abs(area(q)) > 1
                        ]
                    pieces = [t for r in pieces for t in tiles(r, *box(r), 12, 76, 40)]
                for t in pieces:
                    t = np.asarray(t)
                    place = t.mean(0)
                    if not (X0 < place[0] < X1 and Z0 < place[1] < Z1):
                        (green if is_park(place) else streets).append((t, height(place)))
    with open(made('up-land.igl'), 'w') as f:
        write_tiles(f, 'NyUptownStreets', paved, -20, '')
        write_tiles(f, 'NyUptownGreen', green, -20, '')
        write_tiles(f, 'NyUptownIslands', islands, -20, '')
    return f'{len(paved)} tiles paved, {len(green)} green, {len(islands)} on the islands, {len(rings)} parks'
