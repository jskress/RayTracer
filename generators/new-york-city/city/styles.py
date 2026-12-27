"""What each building wears, by its year, its height and chance: the painted walls of `NyStyle` (parts/styles)."""

from .writing import chance

# wall color, bay, story, a window's share of the bay and of the story, lit windows' share, rows lit whole, shine
STYLES = {
    'T0': ([0.34, 0.20, 0.15], 2.79, 3.50, 0.42, 0.55, .13, .0, .045),      # tenements and row houses
    'T1': ([0.42, 0.30, 0.23], 2.91, 3.60, 0.38, 0.53, .13, .0, .045),
    'T2': ([0.50, 0.44, 0.36], 3.14, 3.65, 0.45, 0.52, .13, .0, .045),
    'T3': ([0.28, 0.15, 0.11], 2.62, 3.37, 0.42, 0.54, .13, .0, .045),
    'T4': ([0.55, 0.50, 0.43], 2.41, 3.45, 0.42, 0.57, .13, .0, .045),
    'T5': ([0.38, 0.33, 0.29], 2.94, 3.41, 0.45, 0.52, .13, .0, .045),
    'T6': ([0.45, 0.25, 0.18], 2.78, 3.39, 0.38, 0.57, .13, .0, .045),
    'T7': ([0.62, 0.58, 0.52], 2.63, 3.45, 0.45, 0.57, .13, .0, .045),
    'P0': ([0.56, 0.50, 0.41], 2.46, 3.68, 0.50, 0.57, .20, .2, .045),      # prewar lofts, offices and hotels
    'P1': ([0.50, 0.42, 0.33], 2.38, 3.68, 0.52, 0.58, .20, .2, .045),
    'P2': ([0.64, 0.60, 0.52], 2.90, 3.60, 0.48, 0.54, .20, .2, .045),
    'P3': ([0.42, 0.33, 0.27], 2.43, 3.55, 0.48, 0.56, .20, .2, .045),
    'P4': ([0.60, 0.57, 0.52], 2.30, 3.67, 0.50, 0.55, .20, .2, .045),
    'P5': ([0.48, 0.44, 0.40], 2.84, 3.65, 0.48, 0.56, .20, .2, .045),
    'P6': ([0.40, 0.24, 0.18], 2.60, 3.60, 0.46, 0.55, .20, .2, .045),
    'P7': ([0.70, 0.67, 0.61], 2.55, 3.62, 0.46, 0.56, .20, .2, .045),
    'M0': ([0.66, 0.64, 0.60], 3.40, 2.90, 0.62, 0.52, .24, .0, .05),       # postwar apartments
    'M1': ([0.36, 0.21, 0.16], 3.10, 2.80, 0.50, 0.48, .24, .0, .05),
    'M2': ([0.52, 0.44, 0.35], 3.30, 2.85, 0.58, 0.50, .24, .0, .05),
    'M3': ([0.44, 0.42, 0.40], 3.20, 2.90, 0.60, 0.52, .24, .0, .05),
    'S0': ([0.09, 0.10, 0.11], 1.55, 3.80, 0.86, 0.64, .30, .6, .08),       # steel and stone slabs
    'S1': ([0.16, 0.17, 0.18], 1.62, 3.90, 0.80, 0.68, .30, .6, .08),
    'S2': ([0.34, 0.33, 0.32], 3.05, 3.80, 0.94, 0.50, .30, .6, .07),
    'S3': ([0.56, 0.54, 0.51], 1.77, 3.85, 0.60, 0.70, .30, .6, .07),
    'S4': ([0.12, 0.09, 0.06], 1.49, 3.80, 0.84, 0.66, .30, .6, .08),
    'S5': ([0.60, 0.58, 0.55], 3.00, 3.80, 0.95, 0.46, .30, .6, .07),
    'S6': ([0.24, 0.22, 0.21], 2.90, 3.80, 0.92, 0.52, .30, .6, .07),
    'G0': ([0.13, 0.18, 0.21], 1.52, 3.90, 0.93, 0.86, .28, .45, .16),      # glass
    'G1': ([0.24, 0.29, 0.31], 1.60, 3.90, 0.92, 0.84, .28, .45, .16),
    'G2': ([0.36, 0.40, 0.42], 1.75, 3.95, 0.90, 0.80, .28, .45, .14),
    'Chr': ([0.74, 0.73, 0.70], 2.75, 3.60, 0.46, 0.58, .32, .2, .05),      # the Chrysler Building
    'Woo': ([0.72, 0.68, 0.58], 2.55, 3.95, 0.52, 0.60, .30, .2, .045),     # the Woolworth Building
    'Rca': ([0.60, 0.56, 0.49], 2.75, 3.60, 0.45, 0.62, .40, .3, .045),     # Rockefeller Center
    'Bk': ([0.055, 0.052, 0.05], 2.6, 3.6, 0.5, 0.6, .30, .2, .05),         # the American Radiator Building
    'St': ([0.62, 0.60, 0.56], 3.6, 5.0, 0.35, 0.5, .12, .0, .03),          # monuments in stone
    'Br': ([0.30, 0.17, 0.12], 2.9, 4.0, 0.3, 0.45, .10, .0, .03),          # and in brownstone and brick
}  # fmt: skip

KNOWN = {
    1036156: 'Chr', 1001394: 'Woo', 1087167: 'Woo', 1088469: 'G1', 1015181: 'Bk', 1081150: 'St', 1034194: 'St',
    1035381: 'St', 1079147: 'St', 1001028: 'Br', 1000042: 'St', 1084820: 'St', 1087268: 'G2',
}  # fmt: skip
KNOWN_UPTOWN = {1028836: 'M1'}


def style(lot, known):
    b, year, height = lot['bin'], lot['year'], lot['top'] - lot['g']
    u = chance(b, 1)
    if b in known:
        return known[b]
    if year == 0:
        year = 1925 if height < 60 else 1990
    if year <= 1945:
        return ('T%d' if height < 30 else 'P%d') % int(u * 8)
    if year <= 1954:
        return 'M%d' % int(u * 4) if height < 95 else 'S3'
    if year <= 1990:
        if height > 95 or lot['foot'] > 1700 and height > 55:
            return 'S%d' % int(u * 7)
        return 'M%d' % int(u * 4) if height > 16 else 'T%d' % int(u * 8)
    if height > 110:
        return 'G%d' % int(u * 3) if chance(b, 2) < 0.75 else 'S%d' % int(u * 7)
    if height > 28:
        return 'G%d' % int(u * 3) if chance(b, 2) < 0.4 else 'M%d' % int(u * 4)
    return 'T%d' % int(u * 8)


def make():
    from .frame import made

    with open(made('ny-kinds.igl'), 'w') as f:
        for k, (name, (wall, bay, story, wide, tall, lit, rows, shine)) in enumerate(STYLES.items()):
            wall = ', '.join(map(str, wall))
            f.write(
                f"primitive NyS{name}(lit) -> material {{ return material NyStyle({k + 1}, [{wall}], {bay}, {story}, "
                f"{wide}, {tall}, {lit} * lit, {rows}, {shine}) }}\n"
                f"primitive NyW{name}() -> material {{ return material {{ pigment [{wall}]  specular 0 }} }}\n"
            )
    return f'{len(STYLES)} styles'
