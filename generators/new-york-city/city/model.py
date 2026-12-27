"""
The roofs of the city's 3-D model, district by district: {building number: [(outer ring, holes)]}, x, y and z in state
plane feet.  A district is some 600 MB of CityGML, so it is cut where buildings begin and read by eight processes.
"""

import mmap
import re
from multiprocessing import Pool

from .frame import keep, record

DISTRICTS = (12, 13)

_NUMBER = re.compile(rb'<gen:stringAttribute name="BIN">\s*<gen:value>(\d+)')
_ROOF = re.compile(rb'<bldg:RoofSurface.*?</bldg:RoofSurface>', re.S)
_POLYGON = re.compile(rb'<gml:Polygon>.*?</gml:Polygon>', re.S)
_RING = re.compile(rb'<gml:(exterior|interior)>.*?<gml:posList>([^<]*)', re.S)
_BUILDING = b'<bldg:Building '


def roofs_between(span):
    path, start, end = span
    with open(path, 'rb') as f:
        f.seek(start)
        text = f.read(end - start)
    out = []
    for building in text.split(_BUILDING)[1:]:
        number, roofs = _NUMBER.search(building), []
        for roof in _ROOF.findall(building):
            for polygon in _POLYGON.findall(roof):
                outer, holes = None, []
                for kind, places in _RING.findall(polygon):
                    v = list(map(float, places.split()))
                    ring = [tuple(v[i : i + 3]) for i in range(0, len(v), 3)][:-1]
                    if kind == b'exterior':
                        outer = ring
                    else:
                        holes.append(ring)
                roofs.append((outer, holes))
        out.append((int(number[1]) if number else 0, roofs))
    return out


def roofs_of(path):
    with open(path, 'rb') as f:
        m = mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ)
        cuts = [0]
        for k in range(1, 32):
            i = m.find(_BUILDING, max(cuts[-1] + 1, k * len(m) // 32))
            if i > 0:
                cuts.append(i)
        cuts.append(len(m))
    out = {}
    with Pool(8) as pool:
        for part in pool.map(roofs_between, [(path, a, b) for a, b in zip(cuts, cuts[1:])], 1):
            for number, roofs in part:
                out.setdefault(number, []).extend(roofs)
    return out


def make():
    said = []
    for d in DISTRICTS:
        roofs = roofs_of(record(f'model/DA{d}_3D_Buildings_Merged.gml'))
        keep(roofs, f'model-{d}.pkl')
        said.append(f'{len(roofs)} buildings in district {d}')
    return ', '.join(said)
