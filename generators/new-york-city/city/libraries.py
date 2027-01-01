"""
The libraries themselves: what the other steps wrote and what was written by hand (parts/), one after another, with no
line longer than the other libraries' are.
"""

import collections
import re

from .frame import PARTS, finished, made

WIDTH = 115
SHARED = ('styles.igl', '+ny-kinds.igl')

# In order; those with a plus are the other steps'.
MANHATTAN = (
    'manhattan-head.igl', *SHARED, '+ny-old.igl', '+ny-new.igl', '+ny-land.igl', 'suspension-bridge.igl', 'harbor.igl',
    'far-blocks.igl', '+ny-far.igl', 'streets.igl', 'lost.igl', 'crowns.igl', '+ny-chrysler.igl',
    '+ny-then.igl', 'squares.igl', '+ny-tops.igl', '+ny-infill.igl', 'ground-materials.igl', 'manhattan-tail.igl',
)  # fmt: skip
UPPER_MANHATTAN = (
    'upper-manhattan-head.igl', *SHARED, 'ground-materials.igl', 'far-blocks.igl', 'suspension-bridge.igl',
    'uptown.igl', '+up-old.igl', '+up-new.igl', '+up-infill.igl', '+up-land.igl', '+up-park.igl', '+up-greens.igl',
    '+up-far.igl', 'upper-manhattan-tail.igl',
)  # fmt: skip


def cut_string(line):
    """A long outline: its string broken into several, never between a minus or a point and its digits."""
    indent, out = re.match(r' *', line).group(0) + '    ', []
    while len(line) > WIDTH:
        quotes = [m.start() for m in re.finditer("'", line)]
        end = min(WIDTH - 3, quotes[-1] - 1) if len(quotes) > 1 else 0
        if len(quotes) < 2 or quotes[0] > WIDTH - 20 or end <= quotes[0] + 1 or line[:end].count("'") % 2 == 0:
            comma = line[:WIDTH].rfind(', ')  # no string to cut, or it fits: break after a comma
            if comma < 0:
                break
            out.append(line[: comma + 1])
            line = indent + line[comma + 2 :]
            continue
        while line[end - 1] in '-.':
            end -= 1
        out.append(line[:end] + "' +")
        line = indent + "'" + line[end:]
    return out + [line]


def cut_code(line):
    """Any other long line, broken between things."""
    m = re.match(r"primitive (\w+\(.*?\)) -> material \{ return material (Ny\w+\(.*\)|\{ .* \}) \}$", line)
    if m:
        return [f"primitive {m[1]} -> material {{"] + cut_code(f"    return material {m[2]}") + ["}"]
    out = []
    while len(line) > WIDTH:
        indent = len(line) - len(line.lstrip())
        if line.lstrip().startswith('//'):
            cut = line[:WIDTH].rfind(' ') + 1
            out.append(line[:cut].rstrip())
            line = ' ' * indent + '// ' + line[cut:]
            continue
        cuts = [
            m.end()
            for m in re.finditer(r'(, |  |\) \{ |\{ (?=for|object|if)| \+ |: (?=\w))', line[: WIDTH - 1])
            if m.start() > indent + 8 and line[: m.end()].count("'") % 2 == 0
        ]
        if not cuts:
            raise ValueError(f'no place to break: {line[:100]}')
        out.append(line[: cuts[-1]].rstrip())
        line = ' ' * (indent + 4) + line[cuts[-1] :].lstrip()
    return out + [line]


def joined(parts):
    text = ''
    for part in parts:
        path = made(part[1:]) if part[0] == '+' else PARTS / part
        text += path.read_text().rstrip('\n') + '\n\n'
    text = re.sub(r'^ +(?=object Ny[AT]\()', '', text, flags=re.M)
    # A named outline's string is joined up first, to be cut again at this width.
    text = re.sub(r"Outline = path \{ svg '[^}]*\}", lambda m: re.sub(r"' \+\s*\n\s*'", '', m[0]), text)
    lines = []
    for line in text.rstrip('\n').split('\n'):
        line = line.rstrip()
        if len(line) <= WIDTH:
            lines.append(line)
        elif re.match(r' *object Ny[AT]\(|\w+ = path \{ svg ', line):
            lines += cut_string(line)
        else:
            lines += cut_code(line)
    return re.sub(r'\n{3,}', '\n\n', '\n'.join(lines)) + '\n'


def write(name, parts):
    text = joined(parts)
    names = re.findall(r'^(?:primitive|function) (\w+)|^(\w+) = ', text, re.M)
    twice = [n for n, k in collections.Counter(a or b for a, b in names).items() if k > 1]
    long = [i + 1 for i, line in enumerate(text.split('\n')) if len(line) > WIDTH]
    if twice or long:
        raise ValueError(f'{name}: written twice, {twice}; too long, lines {long[:8]}')
    path = finished(f'{name}.igl')
    path.parent.mkdir(exist_ok=True)
    path.write_text(text)
    return f'{path}: {path.stat().st_size:,} bytes'


def make_lower():
    return write('manhattan', MANHATTAN)


def make_upper():
    return write('upper-manhattan', UPPER_MANHATTAN)
