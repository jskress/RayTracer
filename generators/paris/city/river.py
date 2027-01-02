"""The Seine, its islands, the quays down by the water, and the bridges."""

import numpy as np
from PIL import Image, ImageDraw
from skimage import measure, morphology

from . import frame
from .outlines import area, plainer

# The land drawn: [x0, x1, z0, z1]; a place to the meter.
LAND = (-4700, 1900, -2600, 2400)
WATER = -7.9  # the Seine's level at the Île de la Cité, 26.9 m over the sea

# The bridges, by their names in OpenStreetMap: how many arches, and whether of stone (0) or of iron (1).
BRIDGES = {
    'Pont Saint-Michel': (3, 0), 'Petit-Pont - Cardinal Lustiger': (1, 0), 'Pont au Double': (1, 1),
    "Pont de l'Archevêché": (3, 0), 'Pont Saint-Louis': (1, 2), 'Pont Louis-Philippe': (3, 0), 'Pont Marie': (5, 0),
    'Pont de Sully': (3, 1), 'Pont de la Tournelle': (3, 0), 'Pont des Arts': (7, 1), 'Pont Neuf': (6, 0),
    'Pont au Change': (3, 0), 'Pont Notre-Dame': (3, 1), "Pont d'Arcole": (1, 1),
}  # fmt: skip


def outlines_of(mask, off, least):
    """The outlines of what is marked on a picture of `LAND`, outer and inner alike, each [x, z]."""
    out = []
    for ring in measure.find_contours(np.pad(mask, 1).astype(np.float32), 0.5):
        p = np.stack([ring[:, 1] - 1 + LAND[0], LAND[3] - (ring[:, 0] - 1)], 1)[:-1]
        if len(p) > 8 and abs(area(p)) >= least:
            near = np.hypot(*p.T).min() < 700
            out.append(plainer(p, off if near else 2.5 * off))
    return out


def ground():
    """The bare earth's height over the floor on `LAND`'s places, where the lidar has it."""
    wide, tall = LAND[1] - LAND[0], LAND[3] - LAND[2]
    x, z = np.meshgrid(np.arange(wide) + LAND[0] + 0.5, LAND[3] - np.arange(tall) - 0.5)
    place = frame.lambert(np.stack([x, z], -1))
    out = np.full((tall, wide), np.nan, np.float32)
    for i in range(frame.TILES):
        tile = np.fromfile(frame.record(f'lidar/MNT_{frame.WEST + 1000 * i}_6861000.bil'), '<f4').reshape(2000, 2000)
        col = ((place[..., 0] - frame.WEST - 1000 * i) * 2).astype(int)
        row = ((6862000 - place[..., 1]) * 2).astype(int)
        here = (col >= 0) & (col < 2000) & (row >= 0) & (row < 2000)
        out[here] = tile[row[here], col[here]]
    out[out < -100] = np.nan
    return out - frame.FLOOR


def make():
    wide, tall = LAND[1] - LAND[0], LAND[3] - LAND[2]
    picture = Image.new('L', (wide, tall), 0)
    draw = ImageDraw.Draw(picture)
    for feature in frame.features('surface_hydrographique.json'):
        if feature['properties']['nature'] not in ('Ecoulement naturel', 'Canal'):
            continue
        for shape in feature['geometry']['coordinates']:
            for k, ring in enumerate(shape):
                p = frame.local(np.array(ring)[:, :2])
                draw.polygon([(a - LAND[0], LAND[3] - b) for a, b in p], fill=0 if k else 1)
    water = np.array(picture) > 0
    bare = ground()
    low = np.nan_to_num(bare, nan=9) < -2.6
    near_water = morphology.isotropic_dilation(water, 45)
    low = morphology.remove_small_objects(morphology.opening(low & near_water, morphology.disk(1)), 250)
    quays = morphology.remove_small_objects(morphology.opening(low & ~water, morphology.disk(1)), 250)
    levels = []
    marked = measure.label(quays)
    for region in measure.regionprops(marked):
        part = marked == region.label
        # A quay that climbs is cut into what lies under 5 m below the floor, and what lies over it.
        levels.append((float(np.nanmedian(bare[part])), outlines_of(part, 0.8, 60)))
    gone = water | quays
    frame.keep({'hollow': outlines_of(gone, 0.9, 400), 'quays': levels, 'bridges': bridges(bare)}, 'river')
    return f'{len(levels)} quays, {int(water.sum() / 1e4)} ha of water'


def bridges(bare):
    surface = frame.surface()
    out = []
    for way in frame.features('osm.json'):
        name = way.get('tags', {}).get('name')
        if way.get('tags', {}).get('man_made') != 'bridge' or name not in BRIDGES:
            continue
        p = np.array([frame.from_degrees(q['lat'], q['lon']) for q in way['geometry']])
        best = None
        for turn in np.arange(0, 180, 0.5):
            c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
            a, b = p @ [c, s], p @ [-s, c]
            size = (np.ptp(a) * np.ptp(b), turn, a.min(), a.max(), b.min(), b.max())
            best = size if best is None or size < best else best
        _, turn, a0, a1, b0, b1 = best
        if a1 - a0 < b1 - b0:
            turn, a0, a1, b0, b1 = turn + 90, b0, b1, -a1, -a0
        c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
        middle = np.array([c, s]) * (a0 + a1) / 2 + np.array([-s, c]) * (b0 + b1) / 2
        across = [middle + np.array([c, s]) * t for t in np.linspace(-6, 6, 13)]
        cell = np.rint(frame.cells(np.array(across))).astype(int)
        deck = float(np.nanmedian(surface[cell[:, 1], cell[:, 0]]))
        arches, kind = BRIDGES[name]
        if name == 'Pont Neuf' and a1 - a0 > 110:
            arches = 7
        out.append((name, *middle, -turn, a1 - a0, b1 - b0, min(deck, 3.5), arches, kind))
    return out
