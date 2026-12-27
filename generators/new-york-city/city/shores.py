"""The far shores: outlines, coarse, for fields of low blocks, and the Palisades."""

import numpy as np

from .frame import boroughs, coasts, jersey_shore, local, made
from .outlines import area, clip, plainer
from .writing import num, quote, svg


def cut(p, x0, x1, z0, z1):
    for axis, at, side in ((0, x0, 1), (0, x1, -1), (1, z0, 1), (1, z1, -1)):
        p = clip([np.asarray(q) for q in p], axis, at, side)
    return np.array(p)


def largest(name):
    return max(dict(boroughs())[name], key=lambda p: abs(area(p)))


def write_blocks(f, name, ring):
    """A field of low blocks within an outline, whose places are ten meters a unit."""
    f.write(f"Ny{name}Outline = path {{ svg {quote(svg([ring / 10]))} }}\n")
    f.write(
        f"primitive Ny{name}Blocks(lit = 0) -> field {{\n    return field {{\n"
        "        of NyFarBlock(0, lit), NyFarBlock(1, lit), NyFarBlock(2, lit), NyFarBlock(3, lit)\n"
        f"        within Ny{name}Outline  spacing 95  jitter 0.35  turned 6\n        translate Y -12\n    }}\n}}\n"
    )


def make_lower():
    shore = jersey_shore(coasts())
    jersey = np.vstack([plainer(shore, 60.0), [[-26000, shore[-1][1]], [-26000, -22000], [shore[0][0], -22000]]])
    with open(made('ny-far.igl'), 'w') as f:
        write_blocks(f, 'Jersey', plainer(cut(jersey, -6500, 1000, -11000, 3500), 50))
        for name, _ in boroughs():
            if name in ('Brooklyn', 'Queens'):
                write_blocks(f, name, plainer(cut(plainer(largest(name), 50.0), 1000, 7500, -12500, 3500), 50))
    return 'New Jersey, Brooklyn and Queens'


# The country past the city's line, by the latitudes and longitudes of places everyone's map has.
WESTCHESTER = [
    (40.915, -73.911), (40.94, -73.905), (40.99, -73.887), (41.07, -73.872), (41.16, -73.87), (41.20, -73.92),
    (41.30, -73.95), (41.40, -73.50), (41.15, -73.20), (41.06, -73.40), (41.02, -73.60), (40.94, -73.72),
    (40.895, -73.78), (40.895, -73.84),
]  # fmt: skip
NASSAU = [
    (40.795, -73.755), (40.83, -73.75), (40.866, -73.72), (40.91, -73.60), (40.93, -73.50), (40.95, -73.20),
    (40.75, -73.20), (40.62, -73.40), (40.59, -73.72), (40.62, -73.74), (40.70, -73.726),
]  # fmt: skip
JERSEY_UP_THE_RIVER = [
    (40.86, -74.28), (40.88, -73.952), (40.93, -73.918), (40.998, -73.906), (41.08, -73.90), (41.16, -73.93),
    (41.25, -73.98), (41.30, -74.40), (41.0, -74.6),
]  # fmt: skip


def make_upper():
    shore = jersey_shore(coasts())
    z = shore[:, 1]
    along = [v for v in np.arange(1200, 14900, 420.0) if (np.abs(z - v) < 60).any()]
    edge = np.array([[float(shore[np.abs(z - v) < 60][:, 0].max()), v] for v in along])
    # The cliff: how far behind the shore it stands, and how high its top is over the river, in meters and by eye.
    back = np.interp(edge[:, 1], [1200, 4000, 8000, 11000, 15000], [260, 330, 420, 300, 170])
    top = np.interp(edge[:, 1], [1200, 3000, 6000, 9000, 11300, 15000], [42, 50, 62, 78, 92, 105])
    rng = np.random.default_rng(5)
    foot = np.column_stack([edge[:, 0] - back + rng.uniform(-25, 25, len(edge)), edge[:, 1]])
    stretches = range(len(foot) - 1)
    # The towns along its top, from Weehawken to Fort Lee; past them, woods.
    towns = [i for i in stretches if edge[i, 1] <= 11600]
    with open(made('up-far.igl'), 'w') as f:
        for i in towns:
            a, b = foot[i], foot[i + 1]
            ring = np.array([a + [-45, 0], b + [-45, 0], b + [-3600, 0], a + [-3600, 0]]) / 10
            f.write(f"NyPalisadeTown{i}Outline = path {{ svg {quote(svg([ring]))} }}\n")
        f.write(
            "// The Palisades, whose foot and height are by eye: a cliff of dark rock behind the Hudson's Jersey "
            "shore, wooded above.\nprimitive NyPalisades(leaf) -> group {\n    return group {\n        group {\n"
        )
        for i in stretches:
            a, b = foot[i], foot[i + 1]
            ring = np.array([a + [0, 0], b + [0, 30], b + [-5200, 30], a + [-5200, 0]])
            f.write(f"            object NyA({quote(svg([ring]))}, {num(top[i] - 15.24)}, -20)\n")
        f.write(
            "            material blend facing { toward [0, 1, 0]\n                [0.80, NyCliff, 0.90, material { "
            "pigment leaf > 0 ? [0.10, 0.12, 0.07] : [0.15, 0.13, 0.10]  specular 0 }] }\n        }\n"
        )
        for i in towns:
            f.write(
                "        field {\n"
                "            of NyFarBlock(0, 0), NyFarBlock(1, 0), NyFarBlock(2, 0), NyFarBlock(3, 0)\n"
                f"            within NyPalisadeTown{i}Outline\n            spacing 92  jitter 0.35  turned 6  "
                f"translate Y {num(top[i] - 15.24)}\n        }}\n"
            )
        f.write("    }\n}\n")
        write_blocks(f, 'Bronx', plainer(cut(plainer(largest('Bronx'), 50.0), -3600, 9000, 7600, 17500), 50))
        write_blocks(f, 'UpperQueens', plainer(cut(plainer(largest('Queens'), 50.0), 1000, 11500, 3500, 13500), 50))
        f.write("primitive NyCountryBeyond() -> group {\n    return group {\n")
        for places in (WESTCHESTER, NASSAU, JERSEY_UP_THE_RIVER):
            ring = np.array([local(longitude, latitude) for latitude, longitude in places])
            f.write(f"        object NyA({quote(svg([ring]))}, -12.4, -20)\n")
        f.write("    }\n}\n")
    return f'{len(stretches)} stretches of the Palisades'
