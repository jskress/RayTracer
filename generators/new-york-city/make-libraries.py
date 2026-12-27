#!/usr/bin/env python3
"""
Make the `manhattan` and `upper-manhattan` libraries from the city's records.

    python3 make-libraries.py DATA [STEP ...]

DATA is a folder with the records in `records/`, laid out as README.md says.  What each step works out goes to
`DATA/made/`, and the finished libraries to `DATA/libraries/`, to be looked over and copied to `Libraries/`.  With no
step named every one is run, in order; naming some runs those alone, over what the others left.  The same records give
the same files every time.
"""

import argparse
import time
from pathlib import Path

from city import (
    buildings, central_park, frame, ground, infill, libraries, lots, model, records, roofs, shores, styles,
    uptown_ground,
)  # fmt: skip

# In the order they must run: each reads what those before it kept.
STEPS = {
    'records': records.make,
    'model': model.make,
    'lots': lots.make_lower,
    'uptown-lots': lots.make_upper,
    'styles': styles.make,
    'ground': ground.make,
    'over-the-river': ground.make_over_the_river,
    'buildings': buildings.make_lower,
    'infill': infill.make_lower,
    'piers-and-tanks': roofs.make_piers_and_tanks,
    'rims-and-units': roofs.make_rims_and_units,
    'shores': shores.make_lower,
    'manhattan': libraries.make_lower,
    'uptown-buildings': buildings.make_upper,
    'uptown-infill': infill.make_upper,
    'central-park': central_park.make,
    'uptown-ground': uptown_ground.make,
    'uptown-shores': shores.make_upper,
    'upper-manhattan': libraries.make_upper,
}

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('data', type=Path, help='the folder holding records/')
    parser.add_argument('steps', nargs='*', metavar='step', help='one of: ' + ', '.join(STEPS))
    options = parser.parse_args()
    unknown = [s for s in options.steps if s not in STEPS]
    if unknown:
        parser.error(f'no such step: {", ".join(unknown)}; there are {", ".join(STEPS)}')
    if not (options.data / 'records').is_dir():
        parser.error(f'{options.data} has no records/ in it; README.md says what goes there')
    frame.ROOT = options.data
    (options.data / 'made').mkdir(exist_ok=True)
    for name, make in STEPS.items():
        if options.steps and name not in options.steps:
            continue
        start = time.time()
        print(f'{name}: {make()} ({time.time() - start:.1f} s)', flush=True)
