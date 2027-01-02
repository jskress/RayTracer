"""Everything joined into one file."""

import collections
import re
from pathlib import Path

import numpy as np

from . import frame
from .outlines import turned
from .river import LAND
from .walls import BLIND, STYLES
from .writing import WIDTH, chance, num, numbers, svg, wrapped

PARTS = Path(__file__).resolve().parent.parent / 'parts'
NEAR = 620

ROOFS = ('PaZincSheet', 'PaSlateLaid', 'PaTileLaid', 'PaGravel')


def slope(y0, lower, y1, upper):
    """One ring's slopes as a call on `PaR`."""
    a, b = np.rint(lower * 10).astype(int), np.rint(upper * 10).astype(int)
    out = []
    for p, q in zip(a - a[0], b - a):
        out += [*p, *q]
    return wrapped(f"object PaR({a[0][0]}, {a[0][1]}, {num(y0)}, {num(y1)}, list({numbers(out)}))")


def tile(buildings):
    """A tile's buildings: what wears the same is in one group."""
    walls, roofs = collections.defaultdict(list), collections.defaultdict(list)
    for b in buildings:
        rings = [turned(r, -b['turn']) for r in b['rings']]
        foot = min(b['ground'] - 1.5, -1)
        wall = f"object PaW('{svg(rings)}', {num(b['eaves'])}, {num(foot)}, {num(b['turn'])})"
        walls[b['style']].append(wrapped(wall))
        cover = roofs[b['cover']]
        for y0, lower, y1, upper in b['stages']:
            cover += [slope(y0, p, y1, q) for p, q in zip(lower, upper)]
        if b['cap']:
            high, rings = b['cap']
            cover.append(wrapped(f"object PaT('{svg(rings)}', {num(high)})"))
        else:
            cover.append(wrapped(f"object PaT('{svg(b['rings'])}', {num(b['eaves'] + 0.25)})"))
    out = []
    for k in sorted(walls):
        if k == BLIND:
            wears = 'PaBlind(11, lit)'
        else:
            shade, *rest = STYLES[k]
            wears = f"PaStyle({shade}, {', '.join(num(v, 2) for v in rest)}, lit)"
        out += ['group {', *walls[k], f'material {wears} }}']
    for k in sorted(roofs):
        out += ['group {', *roofs[k], f'material PaLaid({ROOFS[k]}) }}']
    return out


def tiled(name, things, size, args='(lit)'):
    """A primitive for each tile, and one for them all."""
    tiles = collections.defaultdict(list)
    for b in things:
        tiles[tuple(np.floor(b['rings'][0].mean(0) / size).astype(int))].append(b)
    out = []
    for n, key in enumerate(sorted(tiles)):
        out += [f'primitive {name}{n}{args} -> group {{ return group {{', *tile(tiles[key]), '} }']
    out += [f'primitive {name}{args} -> group {{', '    return group {']
    out += ['        ' + f'object {name}{n}{args}' for n in range(len(tiles))]
    return out + ['    }', '}']


def in_lists(name, maker, things, each, places, size=240, more=''):
    """Things set out from lists, a list to a tile."""
    tiles = collections.defaultdict(list)
    for t in things:
        tiles[(int(t[0] // size), int(t[2] // size))].append(t)
    out = [f'primitive {name}({more}) -> group {{', '    return group {']
    for key in sorted(tiles):
        row = []
        for t in tiles[key]:
            row += [num(v, p) for v, p in zip(each(t), places)]
        out.append(wrapped(f"object {maker}(list({', '.join(row)}){', ' + more if more else ''})", '        '))
    return out + ['    }', '}']


def land(river):
    x0, x1, z0, z1 = LAND
    whole = np.array([[x0 - 30, z0 - 30], [x1 + 30, z0 - 30], [x1 + 30, z1 + 30], [x0 - 30, z1 + 30]])
    out = ['primitive PaLand() -> extrusion {', '    return extrusion {']
    out += [wrapped(f"path {{ svg '{svg([whole, *river['hollow']])}' }}", '        ')]
    out += ['        min Y -11  max Y -0.55  scale [0.1, 1, 0.1]', '    }', '}']
    out += ['primitive PaQuays() -> group {', '    return group {']
    for high, rings in river['quays']:
        out += ['        extrusion {', wrapped(f"path {{ svg '{svg(rings)}' }}", '            ')]
        out += [f'            min Y -11  max Y {num(high)}  scale [0.1, 1, 0.1] }}']
    out += ['        material blend facing { toward [0, 1, 0] [0.7, PaQuayWall, 0.8, PaPavingStone] }', '    }', '}']
    # The parapets: a wall along every edge of the hollow near by.
    out += ['primitive PaParapets() -> group {', '    return group {']
    for ring in river['hollow']:
        lengths = [n for n in mitered(ring) if np.hypot(n[0], n[1]) < 750]
        row = []
        for x, z, half, turn, along in lengths:
            if not blocked(np.array([x, z]), river['bridges']):
                row += [num(x, 2), num(z, 2), num(half, 2), num(turn, 2), num(along, 2)]
        for k in range(0, len(row), 400):
            out.append(wrapped(f"object PaParapet(list({', '.join(row[k : k + 400])}))", '        '))
        # And the stones of the wall itself, the nearest of them.
        row = []
        for x, z, half, turn, along in lengths:
            if np.hypot(x, z) < 450:
                row += [num(x, 2), num(z, 2), num(half, 2), num(turn, 2), num(along, 2)]
        for k in range(0, len(row), 400):
            out.append(wrapped(f"object PaQuayFace(list({', '.join(row[k : k + 400])}))", '        '))
    return out + ['    }', '}']


def mitered(ring):
    """
    A wall's lengths along a ring's edges: the middle, half the length and the turn of each, and how far along the ring
    its middle is, so that the stones can run on from one to the next.  Each end runs on past its corner by what the
    corner's angle asks of a wall 0.24 thick, so that two neither leave a wedge open between them nor stand out past
    each other.
    """
    edges = np.roll(ring, -1, 0) - ring
    long = np.hypot(edges[:, 0], edges[:, 1])
    ring, edges, long = ring[long > 0.01], edges[long > 0.01], long[long > 0.01]
    way = np.arctan2(edges[:, 1], edges[:, 0])
    bend = np.abs((way - np.roll(way, 1) + np.pi) % (2 * np.pi) - np.pi)
    past = 0.12 * np.tan(np.minimum(bend, 2) / 2)
    after = np.roll(past, -1)
    to = (long + after - past) / 2
    middle = ring + edges * (to / long)[:, None]
    along = np.cumsum(long) - long + to
    return [(x, z, h, np.degrees(-w), s) for (x, z), h, w, s in zip(middle, (long + past + after) / 2, way, along)]


def blocked(p, bridges):
    """Whether a place is under a bridge's roadway, where no parapet stands."""
    for _, x, z, turn, long, wide, *_ in bridges:
        c, s = np.cos(np.radians(-turn)), np.sin(np.radians(-turn))
        d = p - [x, z]
        if abs(d @ [c, s]) < long / 2 + 6 and abs(d @ [-s, c]) < wide / 2 + 0.5:
            return True
    return False


PARAPET = """
// A course of a wall from `a` to `b` along X, drawn that far along so that a pattern on it runs on into the next.
primitive PaCourseOf(a, b, y0, y1, half) -> extrusion {
    return extrusion {
        path { move to a, -half  line to b, -half  line to b, half  line to a, half  close }
        min Y y0  max Y y1
    }
}
// The stones of a quay's wall, a length at a time, as the parapets are given.
primitive PaQuayFace(c) -> group {
    return group {
        for i in [0, count(c) / 5) {
            a = item(c, 5 * i + 2)
            s = item(c, 5 * i + 4)
            group {
                object PaCourseOf(s - a, s + a, -10, -0.6, 0.12)
                object PaCourseOf(s - a, s + a, -0.82, -0.50, 0.22)
                translate X -s  rotate Y item(c, 5 * i + 3)
                translate [item(c, 5 * i), 0, item(c, 5 * i + 1)]
            }
        }
        material PaQuayStones
    }
}
// The quays' parapets, a length of wall at a time: its middle, half its length, its turn, and how far along it is.
primitive PaParapet(c) -> group {
    return group {
        for i in [0, count(c) / 5) {
            a = item(c, 5 * i + 2)
            s = item(c, 5 * i + 4)
            group {
                object PaCourseOf(s - a - 0.01, s + a + 0.01, -0.56, 0.40, 0.20)
                object PaCourseOf(s - a - 0.02, s + a + 0.02, 0.37, 0.53, 0.27)
                translate X -s  rotate Y item(c, 5 * i + 3)
                translate [item(c, 5 * i), 0, item(c, 5 * i + 1)]
            }
        }
        material PaParapetStone
    }
}
"""


def bridges(river):
    out = ['primitive PaBridges() -> group {', '    return group {']
    for name, x, z, turn, long, wide, deck, arches, kind in river['bridges']:
        out.append(f'        // {name}')
        out.append(
            f'        object PaBridge({num(long)}, {num(wide)}, {num(deck)}, {arches}, {kind}) '
            f'{{ rotate Y {num(turn)}  translate [{num(x)}, 0, {num(z)}] }}'
        )
    return out + ['    }', '}']


def farthest():
    """What no record here holds: patches of roofs out to seven kilometers, and the landmarks over them."""
    out = ['primitive PaFarthest(lit) -> group {', '    return group {']
    for i in range(-8, 9):
        for j in range(-8, 9):
            r = np.hypot(i, j)
            if r > 8 or (abs(i + 0.35) < 2.6 and abs(j) < 2.4):
                continue
            k = int(6 * chance((i + 20) * 50 + j, 1))
            out.append(f'        object PaFarPatch({k}, lit) {{ rotate Y {90 * ((i + j) % 4)}  translate [{i * 1015}, 0, {j * 1015}] }}')
    def at(latitude, longitude):
        return frame.from_degrees(latitude, longitude)
    x, z = at(48.85826, 2.29450)
    out.append(f'        object PaEiffel(lit) {{ rotate Y 18  translate [{num(x)}, -2, {num(z)}] }}')
    x, z = at(48.88671, 2.34310)
    out.append(f'        object PaMontmartre(lit) {{ rotate Y -26.4  translate [{num(x)}, 0, {num(z)}] }}')
    x, z = at(48.85500, 2.31255)
    out.append(f'        object PaDome(13.5, 42, 65, PaDomeGilt) {{ translate [{num(x)}, 0, {num(z)}] }}')
    return out + ['    }', '}']


def make():
    buildings, stacks, dormers = frame.kept('roofs')
    jacques = next(b for b in buildings if b['kind'] == 'Tour, donjon' and -330 < b['rings'][0][0][0] < -280)
    buildings = [b for b in buildings if b is not jacques]
    jacques = jacques['rings'][0].mean(0)
    river = frame.kept('river')
    near_trees, far_trees = frame.kept('trees')
    near = [b for b in buildings if b['far'] < NEAR]
    far = [b for b in buildings if b['far'] >= NEAR]
    middling = [t for t in far_trees if np.hypot(t[0], t[2]) < 1000]
    farther = [t for t in far_trees if np.hypot(t[0], t[2]) >= 1000]
    # The Sainte-Chapelle, by where it stands: its records give its roof, and not the spire over it.
    at = frame.from_degrees(48.8554, 2.3450)
    chapel = min((b for b in buildings if b['kind'] == 'Chapelle'),
                 key=lambda b: np.hypot(*(b['rings'][0].mean(0) - at)))  # fmt: skip
    place = chapel['rings'][0].mean(0)
    lines = [(PARTS / 'head.igl').read_text()]
    lines += [(PARTS / f'{n}.igl').read_text() for n in ('styles', 'bridges', 'landmarks')]
    lines += [PARAPET, f'PaChapelPlace = [{num(place[0])}, 0, {num(place[1])}]',
              f'PaJacquesPlace = [{num(jacques[0])}, -0.5, {num(jacques[1])}]']
    lines += land(river) + bridges(river)
    lines += tiled('PaNearBlocks', near, 120)
    lines += in_lists('PaNearDormers', 'PaDormers', dormers, lambda t: t, (1, 1, 1, 0, 0), 120, 'lit')
    close = [s for s in stacks if np.hypot(s[0], s[2]) < NEAR]
    lines += in_lists('PaNearStacks', 'PaStacks', close, lambda t: t, (1, 1, 1, 0, 0), 120)
    lines += ['primitive PaNear(lit) -> group {', '    return group { object PaNearBlocks(lit)  object PaNearDormers(lit)'
              '  object PaNearStacks() }', '}']  # fmt: skip
    lines += tiled('PaFarBlocks', far, 300)
    beyond = [s for s in stacks if np.hypot(s[0], s[2]) >= NEAR]
    lines += in_lists('PaFarStacks', 'PaStacks', beyond, lambda t: t, (1, 1, 1, 0, 0), 300)
    lines += ['primitive PaFar(lit) -> group {', '    return group { object PaFarBlocks(lit)  object PaFarStacks() }', '}']
    lines += in_lists('PaTreesNear', 'PaNearTrees', near_trees, lambda t: (t[0], t[2], t[3], t[4], t[5]), (1, 1, 1, 0, 0), 160, 'season')
    for name, some in (('PaTreesMiddling', middling), ('PaTreesFar', farther)):
        lines += in_lists(name, 'PaFarTrees', some, lambda t: (t[0], t[2], t[3], -0.5), (1, 1, 0, 1), 300)
    lines += farthest()
    lines.append((PARTS / 'tail.igl').read_text())
    text = re.sub(r'\n{3,}', '\n\n', '\n'.join(lines)).rstrip('\n') + '\n'
    long = [i + 1 for i, line in enumerate(text.split('\n')) if len(line) > WIDTH]
    names = re.findall(r'^(?:primitive|function) (\w+)|^(\w+) = ', text, re.M)
    twice = [n for n, k in collections.Counter(a or b for a, b in names).items() if k > 1]
    path = frame.ROOT / 'libraries' / 'central-paris.igl'
    path.parent.mkdir(exist_ok=True)
    path.write_text(text)
    return f'{path.stat().st_size:,} bytes; written twice: {twice}; too long, lines {long[:12]} ({len(long)})'
