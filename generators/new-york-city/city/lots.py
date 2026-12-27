"""
Every building as a lot: {bin, year, name, turn, g (its ground), top, foot (its area), mid, pieces, slopes}.  A piece
is (top, rings), along the building's own walls; a slope is a sloping bit of roof, corners [x, y, z].  The records
give the outline and the 2014 model the setbacks, where it has the building as the records do.
"""

import collections

import numpy as np

from .frame import FOOT, SIDEWALK, from_state_plane, keep, kept
from .outlines import area, holds, plainer, plainer_or_box, turn_of

# How far the model's places lie from the records', measured over the buildings both have.
OFF = np.array([0.552, -0.743])

# Landmarks the records date by a later alteration: the Public Library, the National Biscuit Company's bakery,
# Bellevue's tower; and others by name.
YEARS = {1034194: 1911, 1012541: 1913, 1085588: 1973}
YEARS_BY_NAME = {
    'Waldorf Astoria': 1931,
    'New York Stock Exchange': 1922,
    'Hudson Theatre': 1903,
    'Castle Clinton': 1811,
}
WALDORF = 1084771

# The same uptown, with later buildings the records date by an older one on their lot.
YEARS_UPTOWN = {
    1083846: 1899, 1087284: 1931, 1087609: 1904, 1084789: 1986, 1088031: 1990, 1089936: 2016, 1088197: 1990,
    1089910: 1961, 1084477: 1927, 1043903: 1965, 1048523: 1965, 1084089: 1954, 1084090: 1954, 1042771: 1985,
    1083664: 1957, 1081314: 1970, 1081792: 1930, 1028714: 1930, 1058657: 2022,
}  # fmt: skip


def is_old(lot):
    """Whether it stood in 1931: by its year, or for want of one by its height."""
    return 0 < lot['year'] <= 1931 or (lot['year'] == 0 and lot['top'] - lot['g'] < 60)


def by_building(records):
    out = collections.defaultdict(list)
    for r in records:
        out[int(r[3] or 0)].append(r)
    return out


def in_the_model(roofs, records, top, height):
    """A building's roofs in the frame, (ring, heights, holes) each, unless the model has something else there."""
    p = np.vstack([r[5] for r in records])
    mid = (p.min(0) + p.max(0)) / 2
    out = [
        (
            from_state_plane(*np.array(outer)[:, :2].T) - OFF,
            np.array(outer)[:, 2] * FOOT - SIDEWALK,
            [from_state_plane(*np.array(h)[:, :2].T) - OFF for h in holes],
        )
        for outer, holes in roofs
        if len(outer) > 2
    ]
    model_top = max(z.max() for _, z, _ in out)
    c = np.vstack([p for p, _, _ in out])
    if abs(model_top - top) > max(14, 0.25 * height) and model_top < top:
        return None, 0
    if np.hypot(*((c.min(0) + c.max(0)) / 2 - mid)) > 12:
        return None, 0
    return out, model_top


def facts(records):
    p = np.vstack([r[5] for r in records])
    return dict(
        g=min(r[2] for r in records),
        top=max(r[0] + r[2] for r in records),
        name=next((r[4] for r in records if r[4]), None),
        foot=sum(abs(area(r[5])) - sum(abs(area(h)) for h in r[6]) for r in records),
        mid=(p.min(0) + p.max(0)) / 2,
        turn=turn_of(p),
    )


def along_its_walls(turn):
    c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
    return np.array([[c, s], [-s, c]])


def shaped(records, model):
    """Lower Manhattan's lots."""
    lots = []
    for number, records_here in records.items():
        year = max(r[1] for r in records_here)
        f = facts(records_here)
        ground, top = f['g'], f['top']
        far = np.hypot(*f['mid'])
        pieces, slopes, roofs = [], [], None
        if number % 1000000 and year <= 2014 and model.get(number):
            roofs, model_top = in_the_model(model[number], records_here, top, top - ground)
        if roofs:
            big = [q for q in roofs if abs(area(q[0])) > (8 if model_top - ground < 100 else 3)]
            if top - ground < 32 and far > 1500:
                # Far and low: its outline, at the height most of its roof has.
                heights = sorted((z.max(), abs(area(p))) for p, z, _ in big)
                half, so_far = 0.5 * sum(a for _, a in heights), 0
                for h, a in heights:
                    so_far += a
                    if so_far >= half:
                        break
                pieces = [(h, [r[5]] + r[6]) for r in records_here]
            else:
                pieces = level_roofs(big, roofs)
                slopes = [np.column_stack([p[:, 0], z, p[:, 1]]) for p, z, _ in big if z.max() - z.min() > 1.5]
        else:
            pieces = [(r[0] + r[2], [r[5]] + r[6]) for r in records_here]
        if not pieces and not slopes:
            continue
        walls = along_its_walls(f['turn'])
        off = 0.35 if far < 1500 else 0.6
        out = []
        for h, rings in pieces:
            if h - ground < 2.4:
                continue
            rings = [plainer_or_box(q @ walls.T, off) for q in rings]
            out.append((round(h, 1), [q for i, q in enumerate(rings) if i == 0 or abs(area(q)) > 15]))
        sloped = []
        for q in slopes:
            xz = q[:, [0, 2]] @ walls.T
            corners = plainer(xz, 0.3) if len(xz) > 12 else xz
            at = [int(np.argmin(((xz - v) ** 2).sum(1))) for v in corners]
            sloped.append(np.column_stack([xz[at][:, 0], q[at, 1], xz[at][:, 1]]))
        f['top'] = max([h for h, _ in out] + [q[:, 1].max() for q in sloped] + [ground])
        lots.append(dict(bin=number, year=year, pieces=out, slopes=sloped, **f))
    return lots


def level_roofs(big, roofs):
    """The level roofs, each with the holes no higher roof stands in, but for those hidden inside another."""
    pieces = []
    for p, z, holes in big:
        if z.max() - z.min() > 1.5:
            continue
        h, rings = float(z.mean()), [p]
        for q in holes:
            if abs(area(q)) < 15:
                continue
            if not any(
                z2.max() > h + 0.5 and holds(q, p2.mean(0)) and abs(area(p2)) > 0.5 * abs(area(q))
                for p2, z2, _ in roofs
            ):
                rings.append(q)
        pieces.append((h, rings))
    out = []
    for i, (h, rings) in enumerate(pieces):
        a, middle = abs(area(rings[0])), rings[0].mean(0)
        hidden = any(
            j != i
            and h2 >= h - 0.05
            and abs(area(other[0])) > a * 1.02
            and len(other) == 1
            and all(holds(other[0], q) for q in 0.98 * rings[0] + 0.02 * middle)
            for j, (h2, other) in enumerate(pieces)
        )
        if not hidden:
            out.append((h, rings))
    return out


def dated(records, year):
    return [r[:1] + (year,) + r[2:] for r in records]


def make_lower():
    records, model = by_building(kept('lower-records.pkl')), kept('model-12.pkl')
    lots = shaped(records, model)
    at = {l['bin']: i for i, l in enumerate(lots)}

    # The Waldorf-Astoria's own roofs, which the rule about the model's year passes over: its record is dated 2016.
    lots[at[WALDORF]] = shaped({WALDORF: dated(records[WALDORF], 1931)}, model)[0]

    # Lots whose record is dated after the model's year, but which the model has in detail, at the record's height.
    late = {
        b: dated(records[b], 2014)
        for b in at
        if b % 1000000
        and len(model.get(b, [])) >= 4
        and max(r[1] for r in records[b]) > 2014
        and len(lots[at[b]]['pieces']) == 1
    }
    for l in shaped(late, model):
        was = lots[at[l['bin']]]
        if len(l['pieces']) < 2 or abs(l['top'] - was['top']) > max(6, 0.12 * (was['top'] - was['g'])):
            continue
        l['year'] = was['year']
        lots[at[l['bin']]] = l

    for l in lots:
        l['year'] = YEARS.get(l['bin']) or YEARS_BY_NAME.get(str(l['name']).strip()) or l['year']
    keep(lots, 'lower-lots.pkl')
    pieces, slopes = (sum(len(l[k]) for l in lots) for k in ('pieces', 'slopes'))
    return f'{len(lots)} lots, {pieces} pieces, {slopes} slopes'


def make_upper():
    """Upper Manhattan's: shaped by the model only where they stand over 27 meters, and plainer."""
    model = collections.defaultdict(list)
    for d in ('model-12.pkl', 'model-13.pkl'):
        for number, roofs in kept(d).items():
            model[number] += roofs
    done = {l['bin'] for l in kept('lower-lots.pkl')}
    lots = []
    for number, records in by_building(kept('upper-records.pkl')).items():
        f = facts(records)
        ground, top, mid = f['g'], f['top'], f['mid']
        if (number in done and number % 1000000) or mid[
            1
        ] < -3000:  # the last, Governors Island: in the other library
            continue
        year = YEARS_UPTOWN.get(number, max(r[1] for r in records))
        pieces, roofs = [], None
        if number % 1000000 and year <= 2014 and top - ground > 27 and model.get(number):
            roofs, _ = in_the_model(model[number], records, top, top - ground)
        if roofs:
            least = 8 if mid[1] < 6500 else 25
            level = [(p, float(z.mean()), h) for p, z, h in roofs if abs(area(p)) > least and z.mean() - ground > 2.4]
            for p, h, holes in level:
                middle, a = p.mean(0), abs(area(p))
                if any(
                    h2 >= h - 0.05
                    and abs(area(r2)) > a * 1.02
                    and all(holds(r2, v) for v in 0.98 * p + 0.02 * middle)
                    for r2, h2, _ in level
                    if r2 is not p
                ):
                    continue
                rings = [p]
                for w in holes:
                    if abs(area(w)) >= 40 and not any(h2 > h + 0.5 and holds(w, r2.mean(0)) for r2, h2, _ in level):
                        rings.append(w)
                pieces.append((h, rings))
        if not pieces:
            pieces = [(r[0] + r[2], [r[5]] + r[6]) for r in records]
        walls, off, out = along_its_walls(f['turn']), 0.6 if mid[1] < 4500 else 0.9, []
        for h, rings in pieces:
            if h - ground < 2.4:
                continue
            q = [plainer_or_box(p @ walls.T, off) for p in rings]
            q = [p for i, p in enumerate(q) if i == 0 or abs(area(p)) > 40]
            lo, hi = q[0].min(0), q[0].max(0)
            if len(q) == 1 and abs(area(q[0])) > 0.90 * np.prod(hi - lo) and h - ground < 27:
                q = [np.array([lo, [hi[0], lo[1]], hi, [lo[0], hi[1]]])]
            out.append((round(h, 1), q))
        if out:
            f['top'] = max(h for h, _ in out)
            lots.append(dict(bin=number, year=year, pieces=out, slopes=[], **f))
    keep(lots, 'upper-lots.pkl')
    return f'{len(lots)} lots, {sum(len(l["pieces"]) for l in lots)} pieces'
