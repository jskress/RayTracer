"""
Central Park: its ground, a few smooth hills fitted to the heights the records give round its walls and in it and
leveled round each lake; its lakes and meadows, read by eye off a map; and its trees.
"""

import math

import numpy as np

from .frame import kept, local, made
from .outlines import area
from .writing import quote, svg

X0, X1, Z0, Z1 = -766.0, 67.0, 2091.0, 6171.0  # inside its walls: Eighth to Fifth Avenue, 59th to 110th

# -- What was read off the map, 1195 by 969 pixels with its middle at a known place, two views of it -----------------


def on_the_map(places, latitude, longitude):
    per_pixel = 4.6686e-5
    down = per_pixel * math.cos(math.radians(latitude))
    return np.array([local(longitude + (x - 597.5) * per_pixel, latitude - (y - 484.5) * down) for x, y in places])


def south(places):  # read off the middle of its view, 380 and 280 in from its corner
    return on_the_map([(x + 380, y + 280) for x, y in places], 40.7735, -73.9710)


def north(places):
    return on_the_map(places, 40.7915, -73.9600)


def oval(middle, long, short, turn=0, corners=14):
    c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
    return [
        (
            middle[0] + long * np.cos(v) * c - short * np.sin(v) * s,
            middle[1] + long * np.cos(v) * s + short * np.sin(v) * c,
        )
        for v in np.arange(corners) * 2 * np.pi / corners
    ]


# Each lake's outline, and its level over the sidewalk at 34th Street.
WATER = {
    'Lake': (south([
        (185, 62), (207, 70), (210, 95), (196, 110), (200, 134), (222, 147), (250, 150), (276, 144), (286, 150),
        (280, 162), (256, 167), (236, 172), (212, 175), (190, 165), (166, 172), (158, 160), (163, 130), (160, 112),
        (166, 85), (177, 70),
    ]), 1.0),
    'ModelBoats': (south(oval((302, 183), 9, 15, 20, 10)), 0.2),
    'Pond': (south([
        (118, 410), (133, 404), (147, 396), (152, 382), (160, 388), (161, 412), (157, 433), (142, 432), (126, 424),
    ]), -5.6),
    'Reservoir': (north([
        (460, 602), (480, 581), (520, 572), (565, 562), (600, 556), (634, 560), (646, 575), (650, 610), (641, 650),
        (621, 690), (601, 724), (580, 744), (560, 750), (544, 742), (531, 706), (505, 686), (471, 680), (456, 650),
        (455, 620),
    ]), 20.6),
    'Meer': (north([
        (745, 341), (770, 332), (799, 330), (811, 344), (809, 365), (797, 386), (781, 381), (766, 361), (751, 353),
    ]), -10.0),
    'Pool': (north([(562, 398), (575, 391), (598, 390), (612, 395), (604, 403), (583, 405), (567, 404)]), 3.0),
}  # fmt: skip
WATER['Meer'][0][:, 0] = np.minimum(WATER['Meer'][0][:, 0], 50)  # kept off Fifth Avenue
TURTLE_POND = (south(oval((283, 33), 18, 9, 15, 10)), 17.6)
MEADOWS = [
    south([(95, 212), (140, 205), (181, 214), (176, 250), (165, 290), (110, 280), (72, 262)]),
    south(oval((90, 304), 27, 23, 0, 12)),
    north([
        (566, 440), (600, 426), (650, 433), (694, 430), (691, 460), (669, 490), (640, 512), (616, 480), (577, 490),
    ]),
    north(oval((691, 520), 23, 25)),
    north(oval((620, 340), 16, 12)),
    north(oval((553, 527), 24, 13, -10, 8)),
    south([(196, 186), (204, 186), (204, 262), (180, 316), (174, 314), (192, 260)]),
    south([(250, 205), (278, 190), (268, 238), (246, 270), (232, 268)]),
    south(oval((120, 198), 16, 10, 0, 8)),
]  # fmt: skip
GREAT_LAWN = north(oval((456, 772), 31, 39))
OLD_RESERVOIR = np.array([[-487, 3672], [-243, 3672], [-243, 4186], [-487, 4186]], float)
LAWN_LEVEL = 17.6

# Heights known besides: Summit Rock, the Great Hill, Umpire Rock, Belvedere Castle's rock.
KNOWN_TOPS = np.array([
    [*local(-73.9701, 40.7833), 27.5], [*local(-73.9585, 40.7968), 25.5], [*local(-73.9753, 40.7716), 8.5],
    [-365, 3930, 15.8],
])  # fmt: skip

# -- Its ground ----------------------------------------------------------------------------------------------------

HILL = 300.0  # how far a hill reaches
HILLS = np.column_stack([a.ravel() for a in np.meshgrid(np.linspace(-640, -60, 3), np.linspace(2350, 5900, 8))])


def hills_at(places):
    away = ((places[:, None] - HILLS[None]) ** 2).sum(2)
    return np.column_stack([np.exp(-away / HILL**2), np.ones(len(places)), places[:, 1] / 1000])


def fitted_hills(lots):
    """How high each hill is, and the slope they stand on."""
    at, ground = np.array([l['mid'] for l in lots]), np.array([l['g'] for l in lots])
    x, z = at.T
    by_the_wall = np.maximum(np.maximum(X0 - x, x - X1), np.maximum(Z0 - z, z - Z1)) < 75
    places = np.vstack([at[by_the_wall]] + [KNOWN_TOPS[:, :2]] * 25)
    heights = np.concatenate([ground[by_the_wall] + 0.4] + [KNOWN_TOPS[:, 2]] * 25)
    for ring, level in WATER.values():
        places = np.vstack([places] + [ring] * 6 + [ring.mean(0)[None]] * 20)
        heights = np.concatenate([heights, np.full(len(ring) * 6 + 20, level - 0.8)])
    a = hills_at(places)
    return np.linalg.solve(a.T @ a + 0.02 * np.eye(a.shape[1]), a.T @ heights)


def ellipse_round(ring, room=6):
    """An ellipse round a shape: its middle, its long way and its two reaches."""
    middle = (ring.min(0) + ring.max(0)) / 2
    way = np.linalg.eigh(np.cov((ring - ring.mean(0)).T))[1][:, 1]
    best = None
    for _ in range(60):
        q = (ring - middle) @ np.array([[way[0], -way[1]], [way[1], way[0]]])
        a, b = np.abs(q).max(0)
        out = ((q / [a, b]) ** 2).sum(1)
        f = np.sqrt(out).max()
        if best is None or a * b * f * f < best[0]:
            best = (a * b * f * f, middle.copy(), a * f + room, b * f + room)
        middle = middle + (ring[np.argmax(out)] - middle) * 0.02
    return best[1], way, best[2], best[3]


def two_places(v):
    return ('%.2f' % v).rstrip('0').rstrip('.')


def write_ground(f, heights):
    """The hills as a function, and one more round each lake that levels what the last gave."""
    terms = [f"{two_places(heights[-2])} + {two_places(heights[-1])} * z / 1000"] + [
        f"{two_places(h)} * exp(-(({two_places(-c[0])} + x)² + (z - {two_places(c[1])})²) / {int(HILL * HILL)})"
        for h, c in zip(heights, HILLS)
    ]
    text, line = '', '    return '
    for i, term in enumerate(terms):
        term += ' +' if i < len(terms) - 1 else ''
        if len(line) + len(term) > 112:
            text += line.rstrip() + '\n'
            line = '        '
        line += term + ' '
    f.write("function NyParkHills(x, z) -> number {\n" + (text + line.rstrip()).replace('+ -', '- ') + "\n}\n")
    f.write(
        "// How far a place is inside the level ground round a lake: one within, none forty-five meters past it.\n"
        "function NyShelf(x, z, cx, cz, ax, az, long, short) -> number {\n"
        "    return smoothstep(1 + 45 / short, 1, sqrt((((x - cx) * ax + (z - cz) * az) / long)² + "
        "(((z - cz) * ax - (x - cx) * az) / short)²))\n}\n"
    )
    before = 'NyParkHills'
    for name, (ring, level) in {**WATER, 'Turtle': TURTLE_POND, 'Lawn': (OLD_RESERVOIR, LAWN_LEVEL)}.items():
        middle, way, long, short = ellipse_round(np.asarray(ring))
        shelf = (
            f"NyShelf(x, z, {two_places(middle[0])}, {two_places(middle[1])}, {way[0]:.3f}, {way[1]:.3f}, "
            f"{two_places(long)}, {two_places(short)})"
        )
        f.write(
            f"function NyParkBy{name}(x, z) -> number {{\n    return {before}(x, z) * (1 - {shelf}) +\n"
            f"        {two_places(level - 0.12)} * {shelf}\n}}\n"
        )
        before = f'NyParkBy{name}'
    f.write(f"function NyParkGround(x, z) -> number {{ return {before}(x, z) }}\n")


# -- What stands on it ---------------------------------------------------------------------------------------------


def grounds_of(lots):
    """A box eight meters out round each building in the park, which the trees keep off."""
    out = []
    for l in lots:
        if not (X0 < l['mid'][0] < X1 and Z0 < l['mid'][1] < Z1 and l['foot'] > 250):
            continue
        p = np.vstack([r[0] for _, r in l['pieces']])
        lo, hi = p.min(0) - 8, p.max(0) + 8
        c, s = np.cos(np.radians(l['turn'])), np.sin(np.radians(l['turn']))
        out.append(np.array([lo, [hi[0], lo[1]], hi, [lo[0], hi[1]]]) @ np.array([[c, s], [-s, c]]))
    return out


def level(ring, top, material):
    path = quote(svg([ring]).strip())
    return f"            object NyA({path}, {two_places(top)}, {two_places(top - 14)}) {{ material {material} }}\n"


def make():
    lower, upper = kept('lower-lots.pkl'), kept('upper-lots.pkl')
    heights = fitted_hills(lower + upper)
    keep_off = [ring for ring, _ in WATER.values()] + MEADOWS + grounds_of(upper)
    walls = np.array([[X0 + 4, Z0 + 4], [X1 - 4, Z0 + 4], [X1 - 4, Z1 - 4], [X0 + 4, Z1 - 4]])
    wide, long = X1 - X0, Z1 - Z0
    to_x = f"{two_places(wide)} * (x - 0.5) + {two_places((X0 + X1) / 2)}"
    to_z = f"{two_places(long)} * (z - 0.5) + {two_places((Z0 + Z1) / 2)}"
    wear = '0, grass * 0.8, 0.55, grass * 1.15, 0.72, [0.20, 0.19, 0.12], 1, [0.27, 0.25, 0.19]'
    move = f'[{two_places((X0 + X1) / 2)}, -40, {two_places((Z0 + Z1) / 2)}]'
    grain = f"[{two_places(26 / wide)}, 26, {two_places(26 / long)}]"
    with open(made('up-park.igl'), 'w') as f:
        f.write(
            "// -- Central Park " + "-" * 98 + "\n"
            "//\n// Its ground is a few smooth hills fitted to the heights the records give round its walls and in it; "
            "its lakes and\n"
            "// meadows were drawn by hand beside a map.\n"
        )
        write_ground(f, heights)
        for name, besides in (('NyWoodsNow', [TURTLE_POND[0], GREAT_LAWN]), ('NyWoodsThen', [OLD_RESERVOIR])):
            f.write(f"{name}Outline = path {{ svg {quote(svg([p / 10 for p in [walls] + keep_off + besides]))} }}\n")
        f.write(
            f"""primitive CentralPark(today = 1, leaf = 1) -> group {{
    grass = leaf > 0 ? color [0.115, 0.155, 0.05] : color [0.15, 0.14, 0.085]
    return group {{
        heightfield {{
            function {{ NyParkGround({to_x}, {to_z}) + 40 }}
            samples 420  smooth
            material {{ pigment bozo {{ [{wear}]
                scale {grain} }}  specular 0 }}
            named 'park ground'
            translate [-0.5, 0, -0.5]  scale [{two_places(wide)}, 1, {two_places(long)}]  translate {move}
        }}
        group {{
"""
        )
        f.write(''.join(level(ring, top, 'NyLakeWater') for ring, top in WATER.values()))
        f.write("        }\n        if (today > 0.5) {\n            group {\n")
        f.write(level(*TURTLE_POND, 'NyLakeWater'))
        f.write(level(GREAT_LAWN, LAWN_LEVEL, '{ pigment grass * 1.25  specular 0 }'))
        f.write(
            "            }\n        } else {\n            // The old reservoir, drained in 1930 and not yet filled.\n"
            "            group {\n"
        )
        f.write(level(OLD_RESERVOIR, LAWN_LEVEL, 'NyBasinEarth') + "            }\n        }\n")
        trees = ', '.join(f'NyWoodTree({k}, leaf)' for k in range(1, 6))
        for when, name in (('today > 0.5', 'NyWoodsNow'), ('today <= 0.5', 'NyWoodsThen')):
            f.write(
                f"        if ({when}) {{\n            field {{\n                of {trees}\n"
                f"                within {name}Outline\n                spacing 11.8  jitter 0.8  turned 360  "
                "sized 0.7 to 1.25  over 'park ground'\n            }\n        }\n"
            )
        f.write("    }\n}\n")
    acres = sum(abs(area(p)) for p, _ in WATER.values()) / 4047
    return f'{len(HILLS)} hills, {len(WATER)} lakes, {round(acres)} acres of them'
