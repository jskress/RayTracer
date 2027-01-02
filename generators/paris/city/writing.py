"""How things are written: outlines in decimeters as SVG paths, and lists of numbers."""

import zlib

import numpy as np

WIDTH = 115


def chance(thing, purpose=0):
    """A number from nought to one of a thing's own, the same every time."""
    return (zlib.crc32(b'%d/%d' % (thing, purpose)) & 0xFFFFFFFF) / 2**32


def num(v, places=1):
    s = f'{v:.{places}f}'
    return (s.rstrip('0').rstrip('.') if '.' in s else s) if float(s) else '0'


def svg(rings):
    s = ''
    for ring in rings:
        whole = np.rint(np.asarray(ring) * 10).astype(int)
        corners = [tuple(whole[0])]
        for p in whole[1:]:
            if tuple(p) != corners[-1]:
                corners.append(tuple(p))
        s += 'M%d%s%d' % (corners[0][0], '' if corners[0][1] < 0 else ' ', corners[0][1])
        last = ''
        for a, b in zip(corners, corners[1:]):
            x, y = b[0] - a[0], b[1] - a[1]
            s += ('l' if last != 'l' else ('' if x < 0 else ' ')) + '%d%s%d' % (x, '' if y < 0 else ' ', y)
            last = 'l'
        s += 'z'
    return s


def wrapped(text, indent=''):
    """A line cut to the width, after a comma, or inside a string and joined with a plus."""
    out = []
    line = indent + text
    while len(line) > WIDTH:
        end = WIDTH
        while True:
            comma = line.rfind(', ', len(indent) + 8, end)
            if comma < 0 or line[:comma].count("'") % 2 == 0:
                break
            end = comma
        start = line.find("'")
        if comma > 60 or (comma > 0 and start < 0):
            out.append(line[: comma + 1])
            line = indent + '    ' + line[comma + 2 :]
            continue
        end = WIDTH - 3
        while line[end - 1] in '-.':
            end -= 1
        out.append(line[:end] + "' +")
        line = indent + "    '" + line[end:]
    return '\n'.join(out + [line])


def numbers(values, places=0):
    return ', '.join(num(v, places) for v in values)
