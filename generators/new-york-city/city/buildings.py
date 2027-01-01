"""The lots written out: those that stood in 1931 and those since, by neighborhood and then by what they wear."""

import collections

import numpy as np

from .frame import kept, made
from .lots import is_old
from .outlines import plainer
from .styles import KNOWN, KNOWN_UPTOWN, style
from .writing import chance, lot, num, quote, sloping, svg, triangle

NEIGHBORHOOD = 400.0  # meters across

# Lots whose recorded year is an older building's, with a modern tower standing on it or in its place: the older one's
# height.  It stands in both times, and the rest only today.
BASES = {
    1023728: 66, 1090495: 18, 1035346: 73, 1035406: 40, 1085493: 45, 1023449: 62, 1025451: 22, 1014982: 27,
    1016046: 52, 1043853: 20, 1080865: 40, 1014411: 20, 1085588: 20, 1082746: 66, 1024817: 34, 1039972: 30,
    1022581: 69, 1001389: 22, 1087939: 20,
}  # fmt: skip
OVER_A_BASE = {1001389: 'S3'}  # 375 Pearl Street, the telephone company's of the 1970s, on a lot dated 1912
REALLY_1900 = (1016227, 1082273)  # tall, and as old as the records say

# Crowns drawn by hand (parts/crowns): nothing of the model's from this height up.
CROWNED = {1016741: 147, 1016880: 153, 1084936: 124, 1088469: -99}
CROWN_MATERIAL = {1036156: 'NySteelCrown', 1087167: 'NyCopper', 1001018: 'NyCopper'}

# Towers newer than the model, known only by their lots' outlines: a podium, and a tower as slender as such towers are,
# or as wide as it is where that is known.  The one on the list of the short is a sliver of its lot.
WIDE = {1088817: (28.5, 28.5), 1090180: (30, 45), 1023728: (18, 24)}
SHORT = {1035787: 14}
ONE_VANDERBILT = 1090825
CHRYSLER = 1036156
FORT_WOOD, TUNNEL_VENTILATOR = 1000002, 1089249


def about(ring, along, across):
    ring = np.asarray(ring, float)
    middle = (ring.max(0) + ring.min(0)) / 2
    return middle + (ring - middle) * [along, across]


def put_right(lots, bases):
    """What the records and the model leave wrong for a picture."""
    for l in lots:
        if l['bin'] == FORT_WOOD:  # recorded as a block as tall as Liberty's pedestal: drawn by hand
            l['pieces'], l['slopes'] = [], []
        if l['bin'] == TUNNEL_VENTILATOR:
            l['year'] = 1950
        # Dated 1900 for want of knowing, and far too tall for it.
        if l['year'] == 1900 and l['top'] - l['g'] > 62 and l['mid'][1] > -3500 and l['bin'] not in REALLY_1900:
            bases.setdefault(l['bin'], 20)
    for l in lots:
        b, ground, height = l['bin'], l['g'], l['top'] - l['g']
        if b in SHORT:
            l['pieces'] = [(min(h, ground + SHORT[b]), rings) for h, rings in l['pieces']]
            continue
        if len(l['pieces']) != 1 or not (b in WIDE or b == ONE_VANDERBILT or (l['year'] >= 2013 and height > 180)):
            continue
        h, rings = l['pieces'][0]
        ring = np.asarray(rings[0], float)
        if b == ONE_VANDERBILT:
            l['pieces'] = [
                (ground + up, [about(ring, share, share)])
                for up, share in ((95, 1), (230, 0.8), (340, 0.62), (397, 0.42))
            ]
            continue
        size = ring.max(0) - ring.min(0)
        shares = np.array(WIDE[b]) / size if b in WIDE else np.full(2, height / 7 / size.min())
        shares = np.minimum(1, shares)
        if shares.min() < 0.97:
            podium = ground + (bases[b] if b in bases else min(38, height * 0.14))
            l['pieces'] = [(podium, [ring]), (h, [about(ring, *shares)])]
    for l in lots:
        if l['bin'] == CHRYSLER:  # its shaft, up to its crown, which is drawn by hand
            l['slopes'] = []
            l['pieces'].append((222.9, [np.array([[579.8, 718.6], [604.3, 718.6], [604.3, 746.1], [579.8, 746.1]])]))
        if l['bin'] in CROWNED:
            l['pieces'] = [p for p in l['pieces'] if p[0] < CROWNED[l['bin']]]


def neighborhood(place, across=NEIGHBORHOOD):
    return int(place[0] // across), int(place[1] // across)


def write(name, primitive, places):
    """Neighborhoods, each a group of groups that wear one material."""
    with open(made(name), 'w') as f:
        for i, at in enumerate(sorted(places)):
            f.write(f"primitive {primitive}{i}(lit) -> group {{\nreturn group {{\n")
            for material, calls in sorted(places[at].items()):
                f.write("group {\n" + '\n'.join(calls) + f"\nmaterial {material}\n}}\n")
            f.write("}\n}\n")
        f.write(f"primitive {primitive}(lit = 0) -> group {{\n    return group {{\n")
        f.write(''.join(f"        object {primitive}{i}(lit)\n" for i in range(len(places))) + "    }\n}\n")


def make_chrysler(l):
    """The Chrysler Building by itself, so that a scene may leave it out and stand the detailed one in its place."""
    calls = ''.join('        ' + lot(svg(rings), h, l['g'], l['turn']) + '\n' for h, rings in l['pieces'])
    with open(made('ny-chrysler.igl'), 'w') as f:
        f.write(f"primitive NyChryslerWalls(lit = 0) -> group {{\n    return group {{\n{calls}")
        f.write(f"        material NyS{style(l, KNOWN)}(lit)\n    }}\n}}\n")


def make_lower():
    lots, bases = kept('lower-lots.pkl'), dict(BASES)
    put_right(lots, bases)
    make_chrysler(next(l for l in lots if l['bin'] == CHRYSLER))
    lots = [l for l in lots if l['bin'] != CHRYSLER]
    walls = collections.defaultdict(list)  # (Old or New, material): [(where, call)]
    roofs = collections.defaultdict(list)
    for l in lots:
        if not l['pieces'] and not l['slopes']:
            continue
        b, ground, turn = l['bin'], l['g'], l['turn']
        era, wears = 'Old' if is_old(l) else 'New', style(l, KNOWN)
        base = ground + bases.get(b, 9999)
        for h, rings in l['pieces']:
            walls[era, wears].append((l['mid'], lot(svg(rings), min(h, base), ground, turn)))
            if h > base + 1:
                since = OVER_A_BASE.get(b, 'G%d' % int(chance(b, 3) * 3))
                walls['New', since].append((l['mid'], lot(svg(rings), h, base, turn)))
        if b in bases:
            era = 'New'
        for q in l['slopes']:
            low = q[:, 1].min()
            if low - ground > 2.4:
                walls[era, wears].append((l['mid'], lot(svg([q[:, [0, 2]]]), low, ground, turn)))
            material = CROWN_MATERIAL.get(b, f'NyW{wears}()')
            roofs[era, material] += [(l['mid'], triangle(t, turn)) for t in sloping(q)]
    for (era, wears), calls in kept('over-the-river.pkl').items():
        walls[era, wears] += calls
    count = {}
    for era in ('Old', 'New'):
        places = collections.defaultdict(lambda: collections.defaultdict(list))
        for (when, wears), calls in walls.items():
            if when == era:
                for at, call in calls:
                    places[neighborhood(at)][f'NyS{wears}(lit)'].append(call)
        for (when, material), calls in roofs.items():
            if when == era:
                for at, call in calls:
                    places[neighborhood(at)][material].append(call)
        write(f'ny-{era.lower()}.igl', f'Ny{era}', places)
        count[era] = sum(len(c) for p in places.values() for c in p.values())
    return f'{count["Old"]} pieces that stood in 1931, {count["New"]} since'


def make_upper():
    places = {era: collections.defaultdict(lambda: collections.defaultdict(list)) for era in ('Old', 'New')}
    for l in kept('upper-lots.pkl'):
        x, z = l['mid']
        height = l['top'] - l['g']
        era = 'Old' if is_old(l) else 'New'
        if era == 'Old' and x < -1800 and 8300 < z < 9300:  # what stands on the water works in the Hudson
            era = 'New'
        wears = style(l, KNOWN_UPTOWN)
        if era == 'New' and len(l['pieces']) == 1 and l['year'] >= 2010 and height > 90:
            # Newer than the model, known by its lot alone: a podium and a slender tower.
            h, rings = l['pieces'][0]
            ring = np.asarray(rings[0], float)
            narrow = (ring.max(0) - ring.min(0)).min()
            share = max(min(1, height / 6 / narrow), 22 / narrow) if narrow > 22 else 1
            if share < 0.97:
                l['pieces'] = [(l['g'] + min(30, height * 0.16), [ring]), (h, [about(ring, share, share)])]
        for h, rings in l['pieces']:
            places[era][neighborhood(l['mid'])][f'NyS{wears}(lit)'].append(lot(svg(rings), h, l['g'], l['turn']))
    # The Bronx's taller ones, in neighborhoods of their own, listed after the island's.
    for height, year, ground, number, _, ring, _ in kept('bronx-records.pkl'):
        if height < 24:
            continue
        number = int(number or 0)
        wears = 'P%d' % int(chance(number) * 8) if year < 1946 else 'M%d' % int(chance(number) * 4)
        i, j = neighborhood(ring.mean(0), 1600.0)
        top = height - 10 + max(0, ground) * 0.5
        call = "object NyA(%s, %s, -20)" % (quote(svg([plainer(ring, 2.0)])), num(top))
        places['Old' if 0 <= year <= 1931 else 'New'][100 + i, 100 + j][f'NyS{wears}(lit)'].append(call)
    for era in places:
        write(f'up-{era.lower()}.igl', f'NyUp{era}', places[era])
    return ', '.join(
        f'{sum(len(c) for p in v.values() for c in p.values())} {era.lower()}' for era, v in places.items()
    )
