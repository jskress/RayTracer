"""
The buildings: each one's outline made plain, how high its walls and its roof go, and which of its walls it shares.

The records give walls' heads; the ridges are read off the lidar.
"""

import numpy as np
from PIL import Image, ImageDraw

from . import frame
from .outlines import area, plainer, straightened

# Left out, being drawn by hand: [x0, x1, z0, z1] with the whole of the building inside.
BY_HAND = (
    (-75, 70, -28, 28),  # Notre-Dame
    (11, 46, -53, -21),  # its sacristy
    (-6, 22, -73, -53),  # the works' huts
)


def rings(feature):
    for shape in feature['geometry']['coordinates']:
        yield [np.array(ring)[:-1] for ring in shape]


def make():
    found = []
    for feature in frame.features('batiment.json'):
        facts = feature['properties']
        if facts.get('etat_de_l_objet') != 'En service':
            continue
        for shape in rings(feature):
            outer = frame.local(shape[0])
            lo, hi = outer.min(0), outer.max(0)
            if any(lo[0] > a and hi[0] < b and lo[1] > c and hi[1] < d for a, b, c, d in BY_HAND):
                continue
            far = np.hypot(*(0.5 * (lo + hi)))
            if abs(area(outer)) < (12 if far < 500 else 25 if far < 900 else 45):
                continue
            off = 0.35 if far < 500 else 0.6 if far < 900 else 1.0
            plain = []
            for k, ring in enumerate([outer] + [frame.local(r) for r in shape[1:]]):
                if k and abs(area(ring)) < (10 if far < 500 else 25):
                    continue
                ring = straightened(plainer(ring, off))
                if len(ring) < 3:
                    continue
                if (area(ring) > 0) == (k > 0):  # the inside on the left of every wall
                    ring = ring[::-1]
                plain.append(ring)
            if not plain:
                continue
            z = shape[0][:, 2] if shape[0].shape[1] > 2 else np.array([np.nan])
            z = z[z > 1]
            ground = facts.get('altitude_minimale_sol')
            eaves = np.median(z) if len(z) else (ground or 35) + (facts.get('hauteur') or 6)
            found.append({
                'id': int(facts['cleabs'][-12:]) % 10**9,
                'rings': plain,
                'eaves': eaves - frame.FLOOR,
                'ground': (ground if ground else 35) - frame.FLOOR,
                'roof': facts.get('materiaux_de_la_toiture') or '',
                'kind': facts.get('nature'),
                'use': facts.get('usage_1'),
                'far': far,
            })  # fmt: skip
    found.sort(key=lambda b: (b['id'], b['far']))

    # Who stands where, and how high, on the lidar's own places.
    size = frame.TILES * frame.HALF
    picture = Image.new('I', (size, size), 0)
    draw = ImageDraw.Draw(picture)
    for k, b in enumerate(found):
        for j, ring in enumerate(b['rings']):
            draw.polygon([tuple(p) for p in frame.cells(ring)], fill=0 if j else k + 1)
    who = np.array(picture)
    high = frame.surface()
    inside = (who > 0) & np.isfinite(high)
    order = np.lexsort((high[inside], who[inside]))
    owner, height = who[inside][order], high[inside][order]
    first = np.searchsorted(owner, np.arange(1, len(found) + 2))
    for k, b in enumerate(found):
        mine = height[first[k] : first[k + 1]]
        b['ridge'] = float(mine[int(0.93 * len(mine))]) if len(mine) > 20 else b['eaves']
        b['middle'] = float(np.median(mine)) if len(mine) > 20 else b['eaves']

    eaves = np.array([-99] + [b['eaves'] for b in found])
    for k, b in enumerate(found):
        b['shared'] = []
        for ring in b['rings']:
            d = np.roll(ring, -1, 0) - ring
            long = np.hypot(d[:, 0], d[:, 1])[:, None]
            out = np.stack([d[:, 1], -d[:, 0]], 1) / long
            met = np.zeros(len(ring))
            for t in (0.2, 0.5, 0.8):
                at = np.clip(np.rint(frame.cells(ring + d * t + out * 1.0)).astype(int), 0, size - 1)
                there = who[at[:, 1], at[:, 0]]
                met += (there > 0) & (there != k + 1) & (eaves[there] > b['eaves'] - 4)
            b['shared'].append(met >= 2)
    frame.keep(found, 'buildings')
    rise = np.array([b['ridge'] - b['eaves'] for b in found])
    return f'{len(found)} buildings, roofs rising {np.percentile(rise, [10, 50, 90]).round(1)} m'
