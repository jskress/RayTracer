"""The city's building records, as outlines in the frame: (height, year, ground, building number, name, ring, holes)."""

import json

import numpy as np

from .frame import EMPIRE_STATE, FOOT, keep, local, record
from .outlines import area, box, plainer

# The folders of the first download, in the order a building in two of them is taken from: across the river, Manhattan
# to 40.77 degrees north, Brooklyn's shore.
FIRST = ('east', 'lower', 'south')


def read(folders):
    out, seen = [], set()
    for name in folders:
        for path in sorted(record(name).glob('*.json')):
            with open(path) as f:
                for r in json.load(f):
                    key = (r.get('bin'), json.dumps(r['the_geom'])[:120])
                    if key not in seen:
                        seen.add(key)
                        out.append(r)
    return out


def buildings(rows, sidewalk, off, boxed):
    """The records of buildings three meters tall or more, less their smallest pieces and holes."""
    out = []
    for r in rows:
        height = float(r.get('height_roof') or 0) * FOOT
        ground = float(r.get('ground_elevation') or 0) * FOOT - sidewalk
        year = int(float(r.get('construction_year') or 0))
        if height < 3 or r.get('bin') == str(EMPIRE_STATE):
            continue
        for poly in r['the_geom']['coordinates']:
            p = np.array([local(*q) for q in poly[0][:-1]])
            if abs(area(p)) < 25:
                continue
            q = plainer(p, off)
            x0, x1, z0, z1 = box(p)
            if boxed and abs(area(p)) > 0.965 * ((x1 - x0) * (z1 - z0)):
                q = np.array([[x0, z0], [x1, z0], [x1, z1], [x0, z1]])
            holes = [plainer(np.array([local(*v) for v in h[:-1]]), off) for h in poly[1:]]
            holes = [h for h in holes if len(h) > 2 and abs(area(h)) > 40]
            out.append((height, year, ground, r.get('bin'), r.get('name'), q, holes))
    return out


def make():
    first = read(FIRST)
    sidewalk = next(float(r['ground_elevation'] or 0) for r in first if r.get('bin') == str(EMPIRE_STATE)) * FOOT
    lower = buildings([r for r in first if r['base_bbl'][0] == '1'], sidewalk, 0.6, True)
    keep(lower, 'lower-records.pkl')
    upper = buildings(read(('upper',)), sidewalk, 0.8, False)
    keep(upper, 'upper-records.pkl')
    bronx = buildings(read(('bronx',)), sidewalk, 0.8, False)
    keep(bronx, 'bronx-records.pkl')
    return f'{len(lower)} outlines in lower Manhattan, {len(upper)} in upper, {len(bronx)} in the Bronx'
