"""
What stood in 1931 where something later stands now.  The records do not say, so it is made up by rule: lots as wide
as the city's were, on the ground of what is there now, as tall as those of their neighbors that did stand then.  The
draws are seeded, so it is the same every time.
"""

import collections
from types import SimpleNamespace

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt, uniform_filter
from scipy.spatial import cKDTree

from .frame import boroughs, keep, kept, local, made
from .lots import is_old
from .outlines import holds
from .writing import chance, lot, svg

CELL = 4.0  # meters a cell, of the pictures everything is looked up in

# Kept clear: the squares, the tower itself, Pennsylvania Station, and what else is put back by hand (parts/lost).
CLEAR = [
    (-212, -46, 535, 668), (96, 226, -815, -600), (300, 415, -1520, -1315), (850, 1000, -1450, -1320),
    (-75, 235, -2270, -2120), (1330, 1640, -2080, -1870), (-70, 68, -31, 31), (-766, -518, -188, -48),
    (248, 315, -4794, -4742), (156, 254, -4752, -4704), (517, 561, -4369, -4325),
]  # fmt: skip

LOWER = SimpleNamespace(
    seed=1931, x0=-2600, z0=-6600, wide=1500, deep=2100, clear=CLEAR, here=lambda z: z <= 1600,
    zones=[((-2000, 2400, -1690, 1500), 0.0), ((500, 2500, -5200, -1690), None), ((-2000, 500, -5200, -1690), None)],
    file='ny-infill.igl', neighborhood='NyFill', whole='NyInfill',
)  # fmt: skip
UPPER = SimpleNamespace(
    seed=19310, x0=-3200, z0=1000, wide=1600, deep=3720, clear=[(-775, 72, 2085, 6180)] + CLEAR,
    here=lambda z: z > 1600,
    zones=[((-2150, 2450, 1600, 9600), 0.0), ((-2700, -900, 9600, 14900), 0.0)],
    file='up-infill.igl', neighborhood='NyUpFill', whole='NyUpInfill',
)  # fmt: skip

WEST_STREET = np.array([
    local(-74.0165, 40.7053), local(-74.0146, 40.7108), local(-74.0131, 40.7170), local(-74.0113, 40.7258),
])  # fmt: skip


class Picture:
    """The ground as cells of a picture: what is land, what an old lot covers, what a later one does."""

    def __init__(self, area, lots):
        self.x0, self.z0, self.wide, self.deep = area.x0, area.z0, area.wide, area.deep
        self.old = [l for l in lots if is_old(l) and l['pieces']]
        self.new = [l for l in lots if not is_old(l) and l['pieces']]
        land = Image.new('1', (self.wide, self.deep))
        draw = ImageDraw.Draw(land)
        for name, rings in boroughs():
            if name == 'Manhattan':
                for ring in rings:
                    draw.polygon([self.cell(x, z) for x, z in np.vstack([ring, ring[:1]])], fill=1)
        self.land = np.array(land)

    def cell(self, x, z):
        return (x - self.x0) / CELL, (z - self.z0) / CELL

    def of(self, lots):
        im = Image.new('1', (self.wide, self.deep))
        draw = ImageDraw.Draw(im)
        for l in lots:
            c, s = np.cos(np.radians(l['turn'])), np.sin(np.radians(l['turn']))
            for _, rings in l['pieces']:
                ring = np.asarray(rings[0]) @ np.array([[c, s], [-s, c]])
                if len(ring) > 2:
                    draw.polygon([self.cell(x, z) for x, z in ring], fill=1)
        return np.array(im)

    def at(self, values, x, z):
        i, j = int((z - self.z0) / CELL), int((x - self.x0) / CELL)
        return values[min(max(i, 0), self.deep - 1), min(max(j, 0), self.wide - 1)]

    def shores(self):
        """The west and east shores, each as x at z, today's piers smoothed away."""
        z = self.z0 + CELL * np.arange(self.deep)
        west = [self.x0 + CELL * np.argmax(r) if r.any() else np.nan for r in self.land]
        east = [self.x0 + CELL * (self.wide - 1 - np.argmax(r[::-1])) if r.any() else np.nan for r in self.land]
        west, east = smoothed(np.array(west), 80), smoothed(np.array(east), 30)

        def west_of_1931(v):  # down to Canal Street, as West Street ran
            if v < WEST_STREET[-1, 1]:
                return float(np.interp(v, WEST_STREET[:, 1], WEST_STREET[:, 0] - 35))
            return float(np.interp(v, z, west))

        return west_of_1931, lambda v: float(np.interp(v, z, east))


def smoothed(shore, percentile):
    out = shore.copy()
    for i in range(len(shore)):
        v = shore[max(0, i - 70) : i + 70]
        v = v[~np.isnan(v)]
        out[i] = np.percentile(v, percentile) if len(v) else np.nan
    return np.convolve(np.pad(out, 20, 'edge'), np.ones(41) / 41, 'valid')


def lots_of_1931(area, picture):
    """(height, ground, turn, middle, [(height, ring)]) each."""
    rng = np.random.default_rng(area.seed)
    old = picture.old
    middles = np.array([l['mid'] for l in old])
    heights = np.array([l['top'] - l['g'] for l in old])
    feet = np.array([l['foot'] for l in old])
    grounds = np.array([l['g'] for l in old])
    turns = np.array([l['turn'] for l in old])
    near_old = cKDTree(middles)
    stood = picture.of(old)
    covered = uniform_filter((stood | picture.of(picture.new)).astype(float), 31)
    to_shore = distance_transform_edt(picture.land) * CELL
    to_old = distance_transform_edt(~stood) * CELL
    west, east = picture.shores()
    at, out = picture.at, []

    def height(x, z, size):
        """One of the heights round it, likelier that of a lot of its own size, varied a little."""
        _, i = near_old.query((x, z), k=24)
        weight = 1 / (1 + np.abs(np.log(np.maximum(feet[i], 30) / size)))
        h = rng.choice(heights[i], p=weight / weight.sum())
        if size < 350:
            h = min(h, 48)
        return max(8.0, min(h * rng.uniform(0.88, 1.1), 95)), float(np.median(grounds[i][:8]))

    def put(x, z, wide, deep, turn):
        if any(a < x < b and c < z < d for a, b, c, d in area.clear):
            return
        if x < west(z) - 20 or x > east(z) + 60:  # ground made since, and piers
            return
        h, ground = height(x, z, wide * deep)
        h = min(h, 3.3 * min(wide, deep))
        c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        u, v = c * x + s * z, -s * x + c * z

        def ring(share):
            a, b = share * wide / 2, share * deep / 2
            return np.array([[u - a, v - b], [u + a, v - b], [u + a, v + b], [u - a, v + b]])

        pieces = [(h * 0.62, ring(1)), (h, ring(0.72))] if h > 52 else [(h, ring(1))]
        out.append((h, ground, turn, (x, z), pieces))

    # In place of each later building: its ground in lots of 25 feet or some more, in rows as deep as such lots are.
    for l in picture.new:
        x, z = l['mid']
        if (-770 < x < -515 and -192 < z < -46) or not area.here(z) or l['foot'] < 40:  # the first, Penn Station
            continue
        if at(covered, x, z) < 0.38 and l['top'] - l['g'] > 16 and l['year'] > 1931:
            continue  # towers in a park of their own: the blocks they cleared are made below
        # The whole of its ground: a roof's outline covers only what stands at its own height, so the lot is all of
        # them together.
        rings = [[(a, b) for a, b in r[0]] for _, r in l['pieces'] if len(r[0]) > 2]
        corners = np.concatenate([np.array(r) for r in rings])
        lo, hi = corners.min(0), corners.max(0)
        wide, deep = hi - lo
        c, s = np.cos(np.radians(l['turn'])), np.sin(np.radians(l['turn']))
        rows = max(1, round(deep / 30)) if wide >= deep * 0.5 else max(1, round(deep / 15))
        row = deep / rows
        for j in range(rows):
            u, v = lo[0], lo[1] + (j + 0.5) * deep / rows
            while u < hi[0] - 3:
                w = 7.62 * rng.choice([1, 2, 3, 4], p=[0.25, 0.35, 0.25, 0.15])
                w = min(w, hi[0] - u)
                if hi[0] - u - w < 4:
                    w = hi[0] - u
                m = u + w / 2
                # At least four of nine looks at it find the lot, and at most four what did stand.
                looks = [(m + a * w / 3, v + b * row / 3) for a in (-1, 0, 1) for b in (-1, 0, 1)]
                if (
                    sum(any(holds(r, q) for r in rings) for q in looks) >= 4
                    and sum(bool(at(stood, c * a - s * b, s * a + c * b)) for a, b in looks) <= 4
                ):
                    put(c * m - s * v, s * m + c * v, w, row, l['turn'])
                u += w

    # The cleared blocks: rows of tenements on streets that ran on from their neighbors'.
    towers = [l for l in picture.new if at(covered, *l['mid']) < 0.38 and l['top'] - l['g'] > 16 and l['year'] > 1931]
    to_tower = distance_transform_edt(~picture.of(towers)) * CELL
    for (x0, x1, z0, z1), turn in area.zones:
        if turn is None:
            inside = (middles[:, 0] > x0) & (middles[:, 0] < x1) & (middles[:, 1] > z0) & (middles[:, 1] < z1)
            turn = float(np.median(turns[inside]))
        c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        for i in range(-400, 400):
            for j in range(-300, 300):
                u, v = i * 15.24 + 18.0 * (i // 13), j * 28.0 + 16.0 * (j // 2)
                x, z = c * u - s * v, s * u + c * v
                if not (x0 < x < x1 and z0 < z < z1):
                    continue
                if (
                    at(to_tower, x, z) < 42
                    and at(to_old, x, z) > 17
                    and at(to_shore, x, z) > 45
                    and at(covered, x, z) > 0.08
                ):
                    put(x, z, 15.0, 27.0, turn)
    return out


def write(area, lots):
    places = collections.defaultdict(lambda: collections.defaultdict(list))
    for n, (h, ground, turn, (x, z), pieces) in enumerate(lots):
        wears = ('T%d' if h < 30 else 'P%d') % int(chance(n, 5) * 8)
        for up, ring in pieces:
            places[int(x // 400), int(z // 400)][wears].append(lot(svg([ring]), ground + up, ground, turn))
    with open(made(area.file), 'w') as f:
        for i, at in enumerate(sorted(places)):
            f.write(f"primitive {area.neighborhood}{i}(lit) -> group {{\nreturn group {{\n")
            for wears, calls in sorted(places[at].items()):
                f.write("group {\n" + '\n'.join(calls) + f"\nmaterial NyS{wears}(lit)\n}}\n")
            f.write("}\n}\n")
        f.write(f"primitive {area.whole}(lit = 0) -> group {{\n    return group {{\n")
        f.write(''.join(f"        object {area.neighborhood}{i}(lit)\n" for i in range(len(places))) + "    }\n}\n")
    return f'{len(lots)} lots of 1931'


def make_lower():
    picture = Picture(LOWER, kept('lower-lots.pkl'))
    return write(LOWER, lots_of_1931(LOWER, picture))


def make_upper():
    picture = Picture(UPPER, kept('lower-lots.pkl') + kept('upper-lots.pkl'))
    lots = lots_of_1931(UPPER, picture)
    built = picture.of(picture.old) | picture.of(picture.new)
    keep(
        dict(built=built, land=picture.land, x0=UPPER.x0, z0=UPPER.z0, places=[l[3] for l in lots]),
        'upper-picture.pkl',
    )
    return write(UPPER, lots)
