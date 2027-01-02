"""
Where things are: the folders, and the frame the library is drawn in.

Meters about the middle of Notre-Dame's crossing, +X east along its nave and +Z north of that, `y` nought its floor.
The records are in Lambert-93 (EPSG:2154) and meters over the sea; the trees and OpenStreetMap's are in degrees.
"""

import json
import pickle
from math import asin, atan, cos, exp, log, pi, radians, sin, sqrt, tan

import numpy as np

ROOT = None

MIDDLE = np.array([652300.06, 6861635.4])
FLOOR = 34.8
TURN = radians(26.4)  # the nave's axis runs to 116.4 degrees, so north is this far to the left of +Z


def record(name):
    return ROOT / 'records' / name


def made(name):
    return ROOT / 'made' / name


def keep(thing, name):
    with open(made(name), 'wb') as f:
        pickle.dump(thing, f)


def kept(name):
    with open(made(name), 'rb') as f:
        return pickle.load(f)


def features(name):
    with open(record(name)) as f:
        found = json.load(f)
    return found if isinstance(found, list) else found.get('features') or found.get('elements')


def local(p):
    """Places [east, north] in Lambert-93 as [x, z] here."""
    d = np.asarray(p, float)[..., :2] - MIDDLE
    return np.stack([d[..., 0] * cos(TURN) - d[..., 1] * sin(TURN), d[..., 0] * sin(TURN) + d[..., 1] * cos(TURN)], -1)


def lambert(p):
    """Places [x, z] here as [east, north] in Lambert-93."""
    p = np.asarray(p, float)
    return MIDDLE + np.stack(
        [p[..., 0] * cos(TURN) + p[..., 1] * sin(TURN), -p[..., 0] * sin(TURN) + p[..., 1] * cos(TURN)], -1
    )


def from_degrees(latitude, longitude):
    """Lambert-93 from degrees, by IGN's own formulas and figures."""
    e, n, c, xs, ys = 0.0818191910428158, 0.7256077650532670, 11754255.426096, 700000.0, 12655612.049876
    p = radians(latitude)
    up = log(tan(pi / 4 + p / 2) * ((1 - e * sin(p)) / (1 + e * sin(p))) ** (e / 2))
    r, g = c * exp(-n * up), n * (radians(longitude) - radians(3))
    return local([xs + r * sin(g), ys - r * cos(g)])


# The lidar's tiles are a kilometer square and half a meter to the place, named by their southwest corners.
WEST, SOUTH, TILES, HALF = 651000, 6860000, 3, 2000


def surface():
    """The heights of everything, roofs and trees and all, over the floor: [row from the north, column from the west]."""
    whole = np.full((TILES * HALF, TILES * HALF), np.nan, np.float32)
    for i in range(TILES):
        for j in range(TILES):
            path = record(f'lidar/MNS_{WEST + 1000 * i}_{SOUTH + 1000 * j}.bil')
            tile = np.fromfile(path, '<f4').reshape(HALF, HALF)
            row = (TILES - 1 - j) * HALF
            whole[row : row + HALF, i * HALF : (i + 1) * HALF] = tile
    whole[whole < -100] = np.nan
    return whole - FLOOR


def cells(p):
    """Where places [x, z] fall in `surface`, as [column, row], not rounded."""
    q = lambert(p)
    return np.stack([(q[..., 0] - WEST) * 2, (SOUTH + 1000 * TILES - q[..., 1]) * 2], -1)
