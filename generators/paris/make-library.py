#!/usr/bin/env python3
"""
Make the `central-paris` library from the public records.

    python3 make-library.py DATA [STEP ...]

DATA is a folder with the records in `records/`, laid out as README.md says.  What each step works out goes to
`DATA/made/`, and the finished library to `DATA/libraries/`, to be looked over and copied to `Libraries/`.  With no step
named every one is run, in order; naming some runs those alone, over what the others left.  The same records give the
same file every time.
"""

import argparse
import time
from pathlib import Path

from city import buildings, frame, library, river, roofs, trees

STEPS = {
    'buildings': buildings.make,
    'roofs': roofs.make,
    'river': river.make,
    'trees': trees.make,
    'central-paris': library.make,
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
