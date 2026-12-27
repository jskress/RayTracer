"""
Where things are: the folder the records are read from and the pieces written to, and the frame everything is put in --
meters about the middle of the Empire State Building's tower, x toward the East River, z uptown, heights over the
sidewalk of Fifth Avenue at 34th Street.
"""

import json
import math
import pickle
from pathlib import Path

import numpy as np

ROOT = Path('.')  # the data folder: make-libraries.py says which
PARTS = Path(__file__).parent.parent / 'parts'

EMPIRE_STATE = 1015862  # its building number: its lot is left empty
LATITUDE, LONGITUDE = 40.748441, -73.985664
UPTOWN = 29.0  # the bearing of the avenues
FOOT = 0.3048
SIDEWALK = 15.24  # Fifth Avenue's height over the model's datum, and so over the water


def record(name):
    return ROOT / 'records' / name


def made(name):
    return ROOT / 'made' / name


def finished(name):
    return ROOT / 'libraries' / name


def keep(thing, name):
    with open(made(name), 'wb') as f:
        pickle.dump(thing, f)


def kept(name):
    with open(made(name), 'rb') as f:
        return pickle.load(f)


def local(longitude, latitude):
    """A place on the map, in the frame."""
    east = (longitude - LONGITUDE) * 111319.49 * math.cos(math.radians(LATITUDE)) * 1.00336
    north = (latitude - LATITUDE) * 111049.0
    turn = math.radians(UPTOWN)
    return east * math.cos(turn) - north * math.sin(turn), east * math.sin(turn) + north * math.cos(turn)


# -- The state plane, which the 3-D model is drawn in: EPSG:2263, New York Long Island, in feet, a Lambert conic -------

_FOOT = 1200 / 3937
_A, _F = 6378137.0, 1 / 298.257222101
_E = np.sqrt(2 * _F - _F * _F)
_P1, _P2, _P0 = np.radians(40 + 40 / 60), np.radians(41 + 2 / 60), np.radians(40 + 10 / 60)
_L0 = np.radians(-74.0)


def _m(p):
    return np.cos(p) / np.sqrt(1 - (_E * np.sin(p)) ** 2)


def _t(p):
    return np.tan(np.pi / 4 - p / 2) / ((1 - _E * np.sin(p)) / (1 + _E * np.sin(p))) ** (_E / 2)


_N = np.log(_m(_P1) / _m(_P2)) / np.log(_t(_P1) / _t(_P2))
_G = _m(_P1) / (_N * _t(_P1) ** _N)
_R0 = _A * _G * _t(_P0) ** _N


def from_state_plane(x, y):
    """Places in the state plane, in feet, in the frame."""
    x = np.asarray(x) * _FOOT - 300000.0
    y = np.asarray(y) * _FOOT
    q = np.sign(_N) * np.hypot(x, _R0 - y)
    t = (q / (_A * _G)) ** (1 / _N)
    p = np.pi / 2 - 2 * np.arctan(t)
    for _ in range(6):
        p = np.pi / 2 - 2 * np.arctan(t * ((1 - _E * np.sin(p)) / (1 + _E * np.sin(p))) ** (_E / 2))
    longitude, latitude = np.degrees(np.arctan2(x, _R0 - y) / _N + _L0), np.degrees(p)
    east = (longitude - LONGITUDE) * 111319.49 * np.cos(np.radians(LATITUDE)) * 1.00336
    north = (latitude - LATITUDE) * 111049.0
    turn = np.radians(UPTOWN)
    return np.stack([east * np.cos(turn) - north * np.sin(turn), east * np.sin(turn) + north * np.cos(turn)], -1)


# -- The shores --------------------------------------------------------------------------------------------------------


def boroughs():
    """Each borough's name and the outer ring of each of its pieces."""
    with open(record('boroughs.json')) as f:
        for r in json.load(f):
            yield r['boroname'], [
                np.array([local(*p) for p in poly[0][:-1]]) for poly in r['the_geom']['coordinates']
            ]


def coasts():
    """OpenStreetMap's coastline round the harbor, its ways joined end to end."""
    with open(record('harbor.json')) as f:
        elements = json.load(f)['elements']
    ways = [
        [(p['lon'], p['lat']) for p in e['geometry']]
        for e in elements
        if e['type'] == 'way' and e.get('tags', {}).get('natural') == 'coastline'
    ]
    starts = {w[0]: i for i, w in enumerate(ways)}
    ends = set(w[-1] for w in ways)
    used, joined = set(), []
    for i in [i for i, w in enumerate(ways) if w[0] not in ends] + list(range(len(ways))):
        if i in used:
            continue
        c = list(ways[i])
        used.add(i)
        while c[-1] in starts and starts[c[-1]] not in used:
            j = starts[c[-1]]
            used.add(j)
            c += ways[j][1:]
        joined.append(np.array([local(*p) for p in c]))
    return joined


def jersey_shore(joined):
    """The longest of them on the Hudson's far side: New Jersey's."""
    return max((c for c in joined if c[:, 0].min() < -8000 and np.hypot(*(c[0] - c[-1])) > 1000), key=len)
