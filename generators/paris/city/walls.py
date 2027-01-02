"""What a building's walls wear, and where they may stop."""

from .writing import chance

# The walls: [shade, bay, story, how much of each a window takes], most of them Haussmann's.
STYLES = (
    (0, 2.5, 3.15, 0.44, 0.68), (1, 2.3, 3.05, 0.46, 0.68), (2, 2.7, 3.2, 0.42, 0.66), (3, 2.4, 2.9, 0.42, 0.62),
    (4, 2.6, 3.1, 0.44, 0.68), (5, 2.2, 2.8, 0.42, 0.60), (6, 2.5, 2.9, 0.40, 0.60), (7, 2.9, 3.3, 0.42, 0.68),
    (8, 2.3, 3.0, 0.45, 0.66), (9, 2.7, 3.0, 0.45, 0.60), (10, 1.9, 3.1, 0.78, 0.58),
)  # fmt: skip
BLIND = 11
LINTEL = 0.25  # the least of a wall over the heads of its top windows
APRON = 0.20  # and what it stops short of the sills of the row above, or a line of slivers shows under the eaves


def style_of(b, eaves, cover):
    """Its walls: 11 for those without rows of windows, churches and sheds."""
    if b['kind'] != 'Indifférenciée' or b['use'] in ('Religieux', 'Annexe') or eaves - b['ground'] < 5:
        return BLIND
    if cover == 3:
        return (10, 10, 9, 8, 6)[int(5 * chance(b['id'], 7))]
    return int(9 * chance(b['id'], 7)) if chance(b['id'], 8) > 0.05 else 9


def clear_of_windows(eaves, style):
    """
    A wall's height, moved as little as will have no row of windows cut through at its top: every row stands at the
    middle of its story, and the stories are counted from the floor of the cathedral.
    """
    if style == BLIND:
        return eaves
    _, _, story, _, tall = STYLES[style]
    at = eaves % story
    sill, head = (0.5 - tall / 2) * story - APRON, (0.5 + tall / 2) * story + LINTEL
    if not sill < at < head:
        return eaves
    return eaves + (head - at if head - at < at - sill else sill - at)
