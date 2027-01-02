"""The city's trees, each where its records say, as tall as the lidar finds it."""

import csv

import numpy as np

from . import frame
from .writing import chance

NEAR = 330
TALL = ('Platane', 'Peuplier', 'Marronnier', 'Orme', 'Erable', 'Tilleul', 'Frêne', 'Chêne', 'Micocoulier')


def make():
    surface = frame.surface()
    near, far, taken = [], [], set()
    with open(frame.record('trees.csv'), encoding='utf-8-sig') as f:
        rows = list(csv.DictReader(f, delimiter=';'))
    for row in sorted(rows, key=lambda r: int(r['idbase'])):
        at = row['geo_point_2d'].split(',')
        if len(at) < 2:
            continue
        x, z = frame.from_degrees(float(at[0]), float(at[1]))
        cell = (int(x // 2.5), int(z // 2.5))
        if cell in taken or -72 < x < 68 and -27 < z < 27:
            continue
        taken.add(cell)
        c, r = np.rint(frame.cells(np.array([x, z]))).astype(int)
        if not (6 < c < surface.shape[1] - 7 and 6 < r < surface.shape[0] - 7):
            continue
        high = float(np.nanpercentile(surface[r - 5 : r + 6, c - 5 : c + 6], 88))
        foot = -0.2 if high > 1 else -5.0
        tall = float(np.clip(high - foot, 4, 26))
        species = row['libellefrancais']
        kind = 1 if species in ('Peuplier',) else 2 if species not in TALL else 0
        thing = (x, foot, z, tall, kind, 360 * chance(int(row['idbase']), 1))
        (near if np.hypot(x, z) < NEAR else far).append(thing)
    frame.keep((near, far), 'trees')
    return f'{len(near)} trees near, {len(far)} far'
