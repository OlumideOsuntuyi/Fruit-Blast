"""
Fruit Blast art generator - board tiles.

  blockers  (take a fruit's place)   honey_1..3, crate_1..3, stone_1..3, jam_1
  overlays  (drawn over a fruit)     ice_1..3, chain_1..2
  floor     (drawn under a fruit)    stain_1..2
  markers                            arrow, stream_arrow, spawner
  HUD objective icons                icon_ice, icon_chain, icon_stain, icon_blocker
  stream water                       water() - a seamless tile, exported as its own texture

Every canvas function returns a Canvas where [-1, 1] spans exactly one board cell. The number
suffix is the hit points the sprite shows (honey_3 = untouched, honey_1 = one hit left).
"""
import math
import numpy as np
from fxcore import *  # noqa
from fruits import WHITE
import specials as S

# ------------------------------------------------------------------ palettes

HONEY = Pal('#9A4800', '#EC9612', '#FFD866', deep='#5A2400', rim='#FFE6A0', outline='#452000')
HONEY_GLOSS = Pal('#A85200', '#F6A81E', '#FFE98E', deep='#6A2C00', rim='#FFF2BC')
WAX = Pal('#B57612', '#EDBE4A', '#FFEFB0', deep='#774404', rim='#FFF6D2', outline='#452000')
WAX_CAP = Pal('#D9A43A', '#F7DA8A', '#FFF8DC', deep='#A8741C', rim='#FFFBEA')
WOOD = Pal('#7A3C10', '#C27634', '#F2C687', deep='#431E08', rim='#FFDDAE', outline='#2E1204')
WOOD_PANEL = Pal('#6A3210', '#A8622A', '#DDA86C', deep='#3A1A06', rim='#F0C898')
WOOD_BACK = Pal('#2E1404', '#4A240C', '#6C3A18', deep='#170801')
IRON = Pal('#353944', '#8A92A6', '#F0F4FF', deep='#1B1D24', rim='#D6DEF0', outline='#121419')
STONE = Pal('#454A5C', '#8B90A5', '#D9DDEA', deep='#22242E', rim='#E6EAF8', outline='#181922')
MOSS = Pal('#2A6519', '#5AA62E', '#B4E468', deep='#143A0B', rim='#D5F894')
JAM = Pal('#520726', '#B0124A', '#FF6594', deep='#2A0312', rim='#FF9EC2', outline='#260210')
BERRY = Pal('#5C0418', '#C8123A', '#FF7C92', deep='#30020C', rim='#FFB0C0')
ICE = S.ICE
SNOW = Pal('#9CC7E6', '#E4F4FF', '#FFFFFF', deep='#6E9CC2', rim='#FFFFFF')
STEEL = Pal('#343947', '#8A93A9', '#F4F7FF', deep='#191C24', rim='#DCE4F8', outline='#101218')
STAIN = Pal('#94103A', '#E23C6B', '#FF9DB9', deep='#560420', rim='#FFC2D4', outline='#4E041C')
STAIN_LIGHT = Pal('#B8325C', '#F06A92', '#FFC4D6', deep='#7A1838', rim='#FFD8E4', outline='#4E041C')
GOLD = S.GOLD
MARK = Pal('#B9C6E6', '#EEF3FF', '#FFFFFF', deep='#8C9AC0', rim='#FFFFFF')
AQUA = Pal('#3A8FD0', '#9FE0FF', '#FFFFFF', deep='#1C5C9A', rim='#E8FBFF')
VINE = Pal('#1C6A21', '#3DAE3A', '#A2EA6E', deep='#0B3D10', rim='#C2FF8E', outline='#0B3510')
OUTLINE = hexc('#2A0C34')


# ------------------------------------------------------------------ helpers

def hash2(x, y, seed=0):
    v = np.sin(np.asarray(x, np.float64) * 127.1 + np.asarray(y, np.float64) * 311.7 + seed * 74.7) * 43758.5453
    return (v - np.floor(v)).astype(F32)


def jagged_line(nx, ny, c, seed, amp=0.035, knots=16):
    """Signed distance to a broken edge: the line n.p = c roughened into a zig-zag.
    Positive on the side n points to, so max(shape, jagged_line(...)) keeps the other side."""
    ln = math.hypot(nx, ny)
    nx, ny = nx / ln, ny / ln
    along = -G.X * ny + G.Y * nx
    rng = np.random.default_rng(seed)
    ks = rng.uniform(-1.0, 1.0, knots)
    xs = np.linspace(-1.6, 1.6, knots)
    return (G.X * nx + G.Y * ny - c + np.interp(along, xs, ks).astype(F32) * amp).astype(F32)


def crack_paths(seed, count, x_range, y_range, steps=5, step=0.1, turn=0.8, branch=0.35):
    rng = np.random.default_rng(seed)
    paths = []
    for _ in range(count):
        x = rng.uniform(*x_range)
        y = rng.uniform(*y_range)
        a = rng.uniform(0, 2 * math.pi)
        pts = [(x, y)]
        for k in range(steps):
            a += rng.uniform(-turn, turn)
            x += math.cos(a) * step
            y += math.sin(a) * step
            pts.append((x, y))
            if k > 0 and rng.random() < branch:
                b = a + rng.choice([-1.0, 1.0]) * rng.uniform(0.6, 1.2)
                bx, by = x + math.cos(b) * step * 0.9, y + math.sin(b) * step * 0.9
                paths.append([(x, y), (bx, by),
                              (bx + math.cos(b + 0.3) * step * 0.6, by + math.sin(b + 0.3) * step * 0.6)])
        paths.append(pts)
    return paths


def carve_cracks(c, paths, mask, width=0.014, dark=None, light=None, alpha=0.85, lip=0.45):
    """Chiselled cracks: a dark groove with a lit lower lip."""
    dark = hexc('#1a1020') if dark is None else dark
    light = WHITE if light is None else light
    for pts in paths:
        if lip > 0:
            ld = sd_polyline([(x + 0.008, y - 0.011) for x, y in pts], width * 0.9, width * 0.3)
            c.over(light, cov(ld) * mask * alpha * lip)
        d = sd_polyline(pts, width, width * 0.3)
        c.over(dark, cov(d) * mask * alpha)


def outlined(canvas, col, w=0.026, shadow=0.35):
    return with_outline_and_shadow(canvas, col, outline_w=w, shadow=shadow)


def rounded_square_pts(half, power, wobble, seed, count=120, sy=1.0, cy=0.0):
    rng = np.random.default_rng(seed)
    ph = rng.uniform(0, 2 * math.pi, 3)
    pts = []
    for i in range(count):
        a = i / count * 2 * math.pi
        cs, sn = math.cos(a), math.sin(a)
        r = half / (abs(cs) ** power + abs(sn) ** power) ** (1.0 / power)
        r *= 1.0 + wobble * (math.sin(4 * a + ph[0]) + 0.7 * math.sin(7 * a + ph[1]) + 0.45 * math.sin(13 * a + ph[2]))
        pts.append((r * cs, r * sn * sy + cy))
    return pts


def sparkle(c, cx, cy, r, alpha=1.0, ang=0.0):
    S.sparkle(c, cx, cy, r, alpha, ang)


# ------------------------------------------------------------------ honey (3 hp)

def honeycomb(s, ox=0.0, oy=0.0):
    """Pointy-top hex tiling, hexes s wide. Returns (distance to the wall, cell centre x, cell centre y)."""
    h3 = math.sqrt(3.0)
    px = (G.X - ox) / s
    py = (G.Y - oy) / s
    ax = np.mod(px, 1.0) - 0.5
    ay = np.mod(py, h3) - h3 * 0.5
    bx = np.mod(px - 0.5, 1.0) - 0.5
    by = np.mod(py - h3 * 0.5, h3) - h3 * 0.5
    use_a = ax * ax + ay * ay < bx * bx + by * by
    gx = np.where(use_a, ax, bx)
    gy = np.where(use_a, ay, by)
    k = np.maximum(np.abs(gx), np.abs(gx) * 0.5 + np.abs(gy) * (h3 * 0.5))
    return (((0.5 - k) * s).astype(F32), ((px - gx) * s + ox).astype(F32), ((py - gy) * s + oy).astype(F32))


def honey_pour(block, top, drips, seed):
    """Runny honey over the top of a block: a slab following the top edge plus drips."""
    wave = 0.035 * np.sin(G.X * 7.0 + seed) + 0.02 * np.sin(G.X * 13.0 + seed * 2.0)
    d = np.maximum(block - 0.035, (top + wave) - G.Y)
    for x, y_end, w in drips:
        d = smin(d, sd_segment(x, top + 0.05, x, y_end, w), 0.1)
        d = smin(d, sd_circle(x, y_end - w * 0.25, w * 1.3), 0.05)
    return d


def honey(hp):
    c = Canvas()
    block = sd_box(0.0, -0.04, 0.86, 0.82, 0.24)
    if hp == 2:
        block = np.maximum(block, jagged_line(0.75, 1.0, 0.8, 21, 0.06))
    elif hp == 1:
        block = np.maximum(block, jagged_line(0.2, 1.0, 0.1, 23, 0.08))
        block = np.maximum(block, jagged_line(-1.0, 0.35, 0.7, 24, 0.06))
    a = cov(block)
    edge, hx, hy = honeycomb(0.3, 0.03, 0.06)
    rnd = hash2(np.round(hx * 40.0), np.round(hy * 40.0), 3)
    n = dome_normals(block, 0.22, 1.0)
    cup = smoothstep(0.0, 0.045, edge)                    # 0 on the wax wall, 1 inside a cell
    n = perturb(n, -cup * 0.022 + fbm(24, 4, 2) * 0.002, 1.0)
    wall = shade(n, WAX, wrap=0.5, spec=0.35, spec_pow=24, rim=0.35)
    cell = shade(n, HONEY, wrap=0.55, spec=1.2, spec_pow=70, rim=0.5)
    # honey glows from inside: brighter toward the middle of each cell
    cell = mix(cell, HONEY.light[None, None, :], (smoothstep(0.03, 0.12, edge) * 0.3)[..., None])
    cap = shade(perturb(n, fbm(30, 6, 2) * 0.003, 1.0), WAX_CAP, wrap=0.6, spec=0.2, spec_pow=12, rim=0.25)
    cell = mix(cell, cap, (rnd < 0.2).astype(F32)[..., None])
    if hp < 3:
        empty = ((rnd > 0.8) & (rnd < 0.8 + 0.1 * (3 - hp))).astype(F32)
        cell = mix(cell, (HONEY.deep * 0.7)[None, None, :], (empty * 0.85)[..., None])
    col = mix(wall, cell, cup[..., None])
    col = col * (1.0 - 0.28 * smoothstep(-0.09, 0.0, block))[..., None]
    c.over(col, a)
    if hp == 2:
        carve_cracks(c, crack_paths(31, 2, (-0.3, 0.3), (-0.5, 0.1)), smoothstep(0.0, -0.04, block),
                     width=0.013, dark=hexc('#3a1800'), light=hexc('#ffe7a0'))
    elif hp == 1:
        carve_cracks(c, crack_paths(33, 3, (-0.5, 0.4), (-0.6, -0.1)), smoothstep(0.0, -0.04, block),
                     width=0.014, dark=hexc('#3a1800'), light=hexc('#ffe7a0'))
    # honey poured over the top
    tops = {3: 0.44, 2: 0.3, 1: -0.14}
    drips = {3: [(-0.52, -0.04, 0.075), (-0.1, 0.2, 0.06), (0.36, -0.2, 0.08), (0.68, 0.16, 0.055)],
             2: [(-0.48, 0.0, 0.07), (0.16, -0.16, 0.07)],
             1: [(-0.34, -0.5, 0.06)]}
    pour = honey_pour(block, tops[hp], drips[hp], hp)
    pa = cov(pour)
    pn = dome_normals(pour, 0.1, 1.0)
    pcol = shade(pn, HONEY_GLOSS, wrap=0.6, spec=1.3, spec_pow=80, rim=0.7)
    thick = smoothstep(0.0, -0.1, pour)
    pcol = mix(pcol, hexc('#FFC53A')[None, None, :], (thick * 0.25)[..., None])
    c.cast_shadow(pa, 0.0, -0.03, 0.02, 0.35)
    c.over(pcol, pa * 0.97)
    inside = smoothstep(-0.01, -0.04, pour)
    c.over(WHITE, smoothstep(0.02, -0.02, sd_box(-0.3, tops[hp] + 0.2, 0.3, 0.018, 0.018, math.radians(3))) * inside * 0.75)
    for bx, by, br in ((0.3, tops[hp] + 0.18, 0.03), (0.52, tops[hp] + 0.26, 0.018), (-0.62, tops[hp] + 0.12, 0.022)):
        ring = np.abs(sd_circle(bx, by, br)) - 0.006
        c.over(hexc('#FFF4C8'), cov(ring) * inside * 0.7)
    for x, y_end, w in drips[hp]:
        c.over(WHITE, gloss_spot(x - w * 0.35, y_end, w * 0.35, w * 0.55, 0.0, pour, 0.01, strength=0.75))
    c.over(WHITE, gloss_spot(-0.56, 0.62 if hp == 3 else tops[hp] + 0.25, 0.1, 0.045, math.radians(30), block, 0.03, strength=0.6))
    return c


# ------------------------------------------------------------------ crate (3 hp)

def board(c, sdf, ang, seed, pal=WOOD, bevel=0.045, shadow=0.35):
    """A wooden board: bevelled edges and wavy grain running along `ang`."""
    a = cov(sdf)
    if shadow:
        c.cast_shadow(a, 0.012, -0.024, 0.016, shadow)
    ux, uy = math.cos(ang), math.sin(ang)
    along = G.X * ux + G.Y * uy
    across = -G.X * uy + G.Y * ux
    warp = fbm(4, seed, 3)
    lines = 0.5 + 0.5 * np.sin(across * 64.0 + warp * 10.0 + np.sin(along * 2.3 + seed) * 2.0)
    fine = fbm(40, seed + 3, 2)
    n = dome_normals(sdf, bevel, 0.9)
    n = perturb(n, lines * 0.0018 + fine * 0.0012, 1.0)
    col = shade(n, pal, wrap=0.5, spec=0.22, spec_pow=16, rim=0.3)
    col = col * (0.84 + 0.16 * lines + (fine - 0.5) * 0.14)[..., None]
    c.over(col, a)
    return a


def broken(sdf, nx, ny, cut, seed, keep_below=True, amp=0.06):
    """Snap a board along a jagged line; keeps the side opposite n (or the n side when keep_below=False)."""
    j = jagged_line(nx, ny, cut, seed, amp)
    return np.maximum(sdf, j if keep_below else -j)


def nail(c, x, y, r=0.034):
    d = sd_circle(x, y, r)
    c.cast_shadow(cov(d), 0.006, -0.01, 0.006, 0.5)
    c.over(shade(dome_normals(d, r, 1.0), IRON, spec=1.0, spec_pow=40), cov(d))


def crate(hp):
    c = Canvas()
    R = 0.85
    back = sd_box(0.0, 0.0, R - 0.03, R - 0.03, 0.08)
    shade_back = mix(WOOD_BACK.dark[None, None, :], WOOD_BACK.deep[None, None, :], smoothstep(0.6, -0.2, G.Y)[..., None])
    c.over(shade_back, cov(back))
    # panel: vertical planks behind the frame
    for i, x in enumerate((-0.495, -0.165, 0.165, 0.495)):
        p = sd_box(x, 0.0, 0.152, 0.72, 0.02)
        if hp == 2 and i == 2:
            p = np.maximum(p, -(sd_circle(0.15, 0.1, 0.16) + (fbm(14, 40, 2) - 0.5) * 0.08))
        if hp == 1 and i in (1, 3):
            p = broken(p, 0.2, 1.0, -0.12 if i == 1 else 0.22, 30 + i, amp=0.09)
        if hp == 1 and i == 0:
            p = broken(p, -0.1, -1.0, 0.25, 36, amp=0.08)
        board(c, p, math.pi / 2, 10 + i, pal=WOOD_PANEL, bevel=0.035, shadow=0.0)
    inner = sd_box(0.0, 0.0, 0.58, 0.58, 0.0)
    c.darken(blur(1.0 - cov(inner + 0.04), 0.05) * cov(back) * 0.45)       # frame shadow on the panel
    # diagonal brace
    if hp >= 2:
        brace = np.maximum(sd_box(0.0, 0.0, 0.95, 0.12, 0.04, math.radians(45)), sd_box(0.0, 0.0, 0.62, 0.62, 0.0))
        if hp == 2:
            k = math.sqrt(0.5)
            brace = np.minimum(broken(brace, k, k, -0.1, 41, True, 0.08), broken(brace, k, k, 0.08, 42, False, 0.08))
        board(c, brace, math.radians(45), 20)
    else:
        stub = np.maximum(sd_box(0.0, 0.0, 0.95, 0.12, 0.04, math.radians(45)), sd_box(0.0, 0.0, 0.62, 0.62, 0.0))
        k = math.sqrt(0.5)
        board(c, broken(stub, k, k, -0.38, 43, True, 0.08), math.radians(45), 20)
    # frame
    top = sd_box(0.0, 0.7, R, 0.15, 0.05)
    bottom = sd_box(0.0, -0.7, R, 0.15, 0.05)
    left = sd_box(-0.7, 0.0, 0.15, R, 0.05)
    right = sd_box(0.7, 0.0, 0.15, R, 0.05)
    if hp == 1:
        right = broken(right, 0.3, 1.0, -0.05, 44, True, 0.1)
    if hp >= 2:
        board(c, top, 0.0, 1)
    else:
        board(c, np.maximum(top, -sd_box(0.12, 0.7, 0.5, 0.3, 0.0) + (fbm(10, 45, 2) - 0.5) * 0.12), 0.0, 1)
    board(c, bottom, 0.0, 2)
    board(c, left, math.pi / 2, 3)
    board(c, right, math.pi / 2, 4)
    frame = np.minimum(np.minimum(top, bottom), np.minimum(left, right))
    if hp <= 2:
        carve_cracks(c, crack_paths(50 + hp, 1, (-0.4, 0.2), (-0.72, -0.68), steps=4, step=0.1, turn=0.35),
                     smoothstep(0.0, -0.03, bottom), width=0.011, dark=hexc('#2a1004'), light=hexc('#f7d09a'), lip=0.35)
    # nails
    nails = [(-0.7, 0.7), (0.7, 0.7), (-0.7, -0.7), (0.7, -0.7), (-0.36, 0.7), (0.36, 0.7), (-0.36, -0.7), (0.36, -0.7)]
    for i, (x, y) in enumerate(nails):
        if hp == 2 and i in (5, 6):
            continue
        if hp == 1 and (i in (1, 4, 5, 7) or (i == 3)):
            continue
        nail(c, x, y)
    # outer rim darkening so neighbouring crates read as separate blocks
    c.darken(smoothstep(-0.06, 0.0, frame) * cov(frame) * 0.25)
    return c


# ------------------------------------------------------------------ stone (3 hp, specials only)

def boulder(seed, sx=0.86, sy=0.8, cx=0.0, cy=-0.02, flat=-0.82):
    rng = np.random.default_rng(seed)
    ph = rng.uniform(0, 2 * math.pi, 3)
    pts = []
    for i in range(96):
        a = i / 96 * 2 * math.pi
        r = 1.0 + 0.05 * math.sin(3 * a + ph[0]) + 0.035 * math.sin(5 * a + ph[1]) + 0.02 * math.sin(9 * a + ph[2])
        pts.append((cx + math.cos(a) * sx * r, max(cy + math.sin(a) * sy * r, flat)))
    return sd_polygon(pts)


def facets(count, seed):
    """Voronoi facets: per-pixel normal tilt plus the distance to the facet border."""
    rng = np.random.default_rng(seed)
    px = rng.uniform(-0.95, 0.95, count)
    py = rng.uniform(-0.95, 0.95, count)
    d1 = np.full(G.X.shape, 9.0, F32)
    d2 = d1.copy()
    idx = np.zeros(G.X.shape, np.int32)
    for i in range(count):
        d = np.hypot(G.X - px[i], G.Y - py[i])
        closer = d < d1
        d2 = np.where(closer, d1, np.minimum(d2, d))
        idx = np.where(closer, i, idx)
        d1 = np.where(closer, d, d1)
    tilt = rng.normal(0.0, 0.22, (count, 2)).astype(F32)
    return tilt[idx, 0], tilt[idx, 1], (d2 - d1).astype(F32)


def stone(hp):
    c = Canvas()
    if hp == 1:
        d = boulder(71, 0.8, 0.74, 0.0, -0.08, -0.84)
        gap = np.abs(jagged_line(1.0, 0.22, 0.03, 77, 0.07)) - 0.04
        d = np.maximum(d, -gap)
        d = np.maximum(d, jagged_line(0.9, 1.0, 0.72, 78, 0.06))
    else:
        d = boulder(71)
        if hp == 2:
            d = np.maximum(d, jagged_line(1.0, 1.1, 0.86, 72, 0.06))
    a = cov(d)
    nx, ny, nz = dome_normals(d, 0.4, 1.0)
    tx, ty, fe = facets(15, 5)
    nx, ny = nx + tx * 0.55, ny + ty * 0.55
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = perturb((nx / ln, ny / ln, nz / ln), fbm(12, 8, 4) * 0.012, 1.0)
    col = shade(n, STONE, wrap=0.45, spec=0.2, spec_pow=14, rim=0.45)
    inside = smoothstep(0.0, -0.06, d)
    col = col * (1.0 - 0.2 * smoothstep(0.03, 0.0, fe) * inside)[..., None]
    specks = hash2(np.floor(G.X * 90.0), np.floor(G.Y * 90.0), 9)
    col = mix(col, col * 0.7, ((specks > 0.93) * inside * 0.6).astype(F32)[..., None])
    col = mix(col, col * 1.2 + 0.05, ((specks < 0.03) * inside * 0.6).astype(F32)[..., None])
    c.over(col, a)
    # moss cap
    moss_line = 0.26 + 0.28 * (fbm(5, 9, 3) - 0.5) + 0.05 * np.sin(G.X * 6.0)
    if hp == 1:
        moss_line = moss_line + 0.12
    mm = smoothstep(-0.02, 0.03, G.Y - moss_line) * smoothstep(0.0, -0.035, d)
    for x, y, r in ((-0.42, 0.2, 0.07), (0.1, 0.12, 0.06), (0.5, 0.2, 0.05)):
        if hp == 1 and x > 0:
            continue
        mm = np.maximum(mm, cov(sd_ellipse(x, y, r * 0.8, r * 1.5)) * smoothstep(0.0, -0.035, d))
    mn = perturb(n, fbm(48, 13, 2) * 0.012, 1.0)
    mcol = shade(mn, MOSS, wrap=0.55, spec=0.12, spec_pow=10, rim=0.4)
    c.cast_shadow(mm, 0.0, -0.025, 0.014, 0.4)
    c.over(mcol, mm)
    if hp <= 2:
        paths = crack_paths(60 + hp, 2 if hp == 2 else 3, (-0.45, 0.45), (-0.5, 0.2), steps=6, step=0.11)
        carve_cracks(c, paths, smoothstep(0.0, -0.05, d), width=0.016, dark=hexc('#14121c'), light=hexc('#e8ecf8'))
    c.over(WHITE, gloss_spot(-0.46, 0.46 if hp > 1 else 0.36, 0.12, 0.05, math.radians(35), d, 0.05, strength=0.35))
    return c


# ------------------------------------------------------------------ jam (spreads)

def berry_chunk(c, x, y, s, mask):
    """A little raspberry piece: a cluster of glossy drupelets."""
    rng = np.random.default_rng(int(abs(x) * 1000 + abs(y) * 100))
    for k in range(7):
        a = k / 7 * 2 * math.pi + rng.uniform(-0.2, 0.2)
        r = 0.0 if k == 0 else s * 0.55
        bx, by = x + math.cos(a) * r, y + math.sin(a) * r
        d = sd_circle(bx, by, s * 0.42)
        n = sphere_normals(bx, by, s * 0.44)
        c.over(shade(n, BERRY, wrap=0.5, spec=0.9, spec_pow=50, rim=0.4), cov(d) * mask)


def jam():
    c = Canvas()
    d = sd_polygon(rounded_square_pts(0.82, 3.2, 0.012, 3, 120, 0.94, 0.03))
    for x, y_end, w in ((-0.46, -0.95, 0.07), (0.34, -0.9, 0.06), (0.02, -0.86, 0.045)):
        d = smin(d, sd_segment(x, -0.62, x, y_end, w), 0.09)
        d = smin(d, sd_circle(x, y_end, w * 1.25), 0.04)
    a = cov(d)
    n = dome_normals(d, 0.3, 1.0)
    n = perturb(n, fbm(6, 31, 3) * 0.012, 1.0)
    col = shade(n, JAM, wrap=0.6, spec=1.2, spec_pow=70, rim=0.8)
    thru = smoothstep(0.0, -0.3, d) * sat(-(G.X * LIGHT[0] + G.Y * LIGHT[1]) * 0.9 + 0.35)
    col = mix(col, hexc('#FF3F7C')[None, None, :], (thru * 0.45)[..., None])
    c.over(col, a)
    inside = smoothstep(-0.03, -0.12, d)
    berry_chunk(c, 0.32, 0.18, 0.14, inside * 0.8)
    berry_chunk(c, -0.34, -0.3, 0.11, inside * 0.7)
    rng = np.random.default_rng(8)
    for _ in range(24):
        x, y = rng.uniform(-0.66, 0.66, 2)
        sd_ = sd_ellipse(x, y, 0.026, 0.017, rng.uniform(0, math.pi))
        c.over(hexc('#F2C04A'), cov(sd_) * inside * 0.7)
    # a film of jelly over the bits
    c.over(col, a * inside * 0.28)
    for bx, by, br in ((0.1, -0.4, 0.05), (-0.52, 0.12, 0.035), (0.55, -0.2, 0.03), (-0.1, 0.46, 0.028)):
        ring = np.abs(sd_circle(bx, by, br)) - 0.008
        c.over(hexc('#FFC4D8'), cov(ring) * inside * 0.75)
        c.over(WHITE, cov(sd_circle(bx - br * 0.35, by + br * 0.35, br * 0.28)) * inside * 0.9)
    c.over(WHITE, gloss_spot(-0.38, 0.42, 0.26, 0.09, math.radians(35), d, 0.05, strength=0.8))
    c.over(WHITE, gloss_spot(-0.62, 0.02, 0.05, 0.11, math.radians(-10), d, 0.03, strength=0.6))
    c.over(WHITE, gloss_spot(0.5, 0.52, 0.06, 0.03, math.radians(35), d, 0.03, strength=0.7))
    return c


# ------------------------------------------------------------------ ice overlay (3 hp)

def snowflake(c, cx, cy, r, col, alpha=1.0):
    d = None
    for k in range(6):
        a = k * math.pi / 3 + math.pi / 2
        ex, ey = cx + math.cos(a) * r, cy + math.sin(a) * r
        arm = sd_segment(cx, cy, ex, ey, r * 0.075)
        for t, l in ((0.55, 0.32), (0.8, 0.22)):
            px, py = cx + math.cos(a) * r * t, cy + math.sin(a) * r * t
            for s in (-1, 1):
                b = a + s * math.radians(50)
                arm = np.minimum(arm, sd_segment(px, py, px + math.cos(b) * r * l, py + math.sin(b) * r * l, r * 0.06))
        d = arm if d is None else np.minimum(d, arm)
    c.over(ICE.outline, cov(d - r * 0.05) * alpha * 0.8)
    c.over(col, cov(d) * alpha)


def ice(hp, solid=False):
    c = Canvas()
    cube = sd_box(0.0, 0.0, 0.9, 0.9, 0.22)
    if hp == 1:
        cube = np.maximum(cube, jagged_line(1.0, 1.0, 1.0, 51, 0.06))
        cube = np.maximum(cube, jagged_line(-1.0, -0.7, 0.98, 52, 0.06))
    body = cov(cube)
    inner = smoothstep(-0.02, -0.2, cube)
    n = dome_normals(cube, 0.2, 1.0)
    frost = fbm(8, 55, 4)
    n = perturb(n, frost * 0.006, 1.0)
    col = shade(n, ICE, wrap=0.5, spec=1.0, spec_pow=30, rim=0.6)
    thick = {3: 1.0, 2: 0.8, 1: 0.62}[hp]
    alpha = body * (0.16 + 0.12 * thick + (0.42 + 0.22 * thick) * (1.0 - inner) + 0.12 * frost)
    if solid:
        alpha = body * (0.82 + 0.18 * (1.0 - inner))
    corner = smoothstep(0.45, 0.95, np.maximum(np.abs(G.X), np.abs(G.Y))) * fbm(18, 57, 3)
    c.over(ICE.outline, cov(cube - 0.024) * (1.0 - body) * 0.9)
    c.over(col, alpha)
    c.over(WHITE, sat(corner * 1.6 - 0.3) * inner * 0.55 * thick)
    if hp <= 2:
        paths = crack_paths(80 + hp, 3 if hp == 2 else 6, (-0.55, 0.55), (-0.55, 0.55), steps=5, step=0.12)
        for pts in paths:
            cr = sd_polyline(pts, 0.009, 0.003)
            c.over(WHITE, cov(cr) * body * 0.85)
            c.over(ICE.deep, cov(sd_polyline([(x + 0.01, y - 0.012) for x, y in pts], 0.006, 0.002)) * body * 0.35)
    s1 = sd_box(-0.3, 0.3, 0.07, 0.62, 0.06, math.radians(-40))
    s2 = sd_box(0.02, 0.3, 0.025, 0.6, 0.02, math.radians(-40))
    c.over(WHITE, smoothstep(0.03, -0.03, s1) * inner * 0.32)
    c.over(WHITE, smoothstep(0.02, -0.01, s2) * inner * 0.28)
    c.over(WHITE, gloss_spot(-0.56, 0.58, 0.14, 0.05, math.radians(40), cube, 0.04, strength=0.9))
    if hp >= 2:
        low = 0.6 if hp == 3 else 0.72
        line = low + 0.05 * np.sin(G.X * 8.0 + 1.0) + 0.06 * (fbm(6, 58, 2) - 0.5)
        snow = np.maximum(cube + 0.012, line - G.Y)
        sn = dome_normals(snow, 0.08, 1.0)
        sn = perturb(sn, fbm(30, 59, 2) * 0.004, 1.0)
        c.cast_shadow(cov(snow), 0.0, -0.02, 0.012, 0.25)
        c.over(shade(sn, SNOW, wrap=0.6, spec=0.3, spec_pow=20, rim=0.3), cov(snow))
        sparkle(c, 0.5, 0.78 if hp == 3 else 0.84, 0.07, 0.9)
    if hp == 3:
        sparkle(c, 0.66, -0.62, 0.09, 0.8, math.radians(10))
    return c


# ------------------------------------------------------------------ chains overlay (2 hp)

def chain(c, p0, p1, phase=0):
    """A steel chain from p0 to p1: face-on rings alternating with edge-on links."""
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    L = math.hypot(dx, dy)
    ux, uy = dx / L, dy / L
    ang = math.atan2(dy, dx)
    step = 0.23
    count = int(L / step)
    off = (L - (count - 1) * step) * 0.5
    edge = Canvas()
    face = Canvas()
    for i in range(count):
        t = off + i * step
        cx, cy = p0[0] + ux * t, p0[1] + uy * t
        if (i + phase) % 2 == 0:
            outer = sd_box(cx, cy, 0.165, 0.1, 0.095, ang)
            ring = np.abs(outer + 0.034) - 0.034
            n = dome_normals(ring, 0.034, 1.0)
            face.cast_shadow(cov(ring), 0.006, -0.012, 0.01, 0.5)
            face.over(shade(n, STEEL, wrap=0.35, spec=1.3, spec_pow=46, rim=0.6), cov(ring))
        else:
            bar = sd_segment(cx - ux * 0.16, cy - uy * 0.16, cx + ux * 0.16, cy + uy * 0.16, 0.04)
            n = dome_normals(bar, 0.04, 1.0)
            edge.over(shade(n, STEEL, wrap=0.35, spec=1.1, spec_pow=40, rim=0.5), cov(bar))
    face.under(edge)
    face.under(c)
    return face


def padlock(c, cx, cy, s=1.0):
    outer = sd_box(cx, cy + 0.14 * s, 0.17 * s, 0.22 * s, 0.17 * s)
    shackle = np.maximum(np.abs(outer + 0.045 * s) - 0.045 * s, (cy - 0.02 * s) - G.Y)
    c.over(shade(dome_normals(shackle, 0.045 * s, 1.0), STEEL, spec=1.2, spec_pow=46, rim=0.5), cov(shackle))
    body = sd_box(cx, cy - 0.12 * s, 0.26 * s, 0.21 * s, 0.07 * s)
    c.cast_shadow(cov(body), 0.0, -0.025 * s, 0.015 * s, 0.4)
    c.over(OUTLINE, cov(body - 0.02 * s) * 0.9)
    c.over(shade(dome_normals(body, 0.08 * s, 1.0), GOLD, wrap=0.45, spec=1.0, spec_pow=44, rim=0.5), cov(body))
    kh = smin(sd_circle(cx, cy - 0.08 * s, 0.05 * s), sd_box(cx, cy - 0.17 * s, 0.022 * s, 0.07 * s, 0.01 * s), 0.01 * s)
    c.over(hexc('#3A1C00'), cov(kh))
    c.over(WHITE, gloss_spot(cx - 0.13 * s, cy - 0.03 * s, 0.07 * s, 0.03 * s, math.radians(30), body, 0.02, strength=0.8))


def chains(hp):
    c = Canvas()
    c = chain(c, (-0.92, 0.92), (0.92, -0.92), 0)
    if hp >= 2:
        c = chain(c, (-0.92, -0.92), (0.92, 0.92), 1)
        padlock(c, 0.0, -0.02, 0.95)
    return outlined(c, STEEL.outline, 0.018, 0.45)


# ------------------------------------------------------------------ juice stain floor (2 hp)

def stain(hp, solid=False):
    """A juice splash on the floor. Lobes reach into the corners so it shows around a round fruit."""
    c = Canvas()
    rng = np.random.default_rng(90 + hp)
    base = 0.8 if hp == 2 else 0.74
    d = sd_polygon(rounded_square_pts(base, 3.0, 0.03, 91 + hp))
    for k in range(4):
        a = math.radians(45 + 90 * k) + rng.uniform(-0.25, 0.25)
        r = rng.uniform(0.66, 0.74) if hp == 2 else rng.uniform(0.6, 0.68)
        d = smin(d, sd_circle(r * math.cos(a), r * math.sin(a), rng.uniform(0.15, 0.2)), 0.12)
    for _ in range(7 if hp == 2 else 4):
        a = rng.uniform(0, 2 * math.pi)
        cs, sn = math.cos(a), math.sin(a)
        rr = rng.uniform(0.82, 0.9) / max(abs(cs), abs(sn)) ** 0.35
        x, y = np.clip(rr * cs, -0.86, 0.86), np.clip(rr * sn, -0.86, 0.86)
        drop = sd_circle(x, y, rng.uniform(0.03, 0.055))
        d = smin(d, drop, 0.05) if rng.random() < 0.5 else np.minimum(d, drop)
    d = np.maximum(d, sd_box(0.0, 0.0, 0.93, 0.93, 0.12))
    pal = STAIN if hp == 2 else STAIN_LIGHT
    n = dome_normals(d, 0.07, 0.8)
    col = shade(n, pal, wrap=0.6, spec=1.0, spec_pow=60, rim=0.35)
    rim = smoothstep(-0.09, 0.0, d)
    col = mix(col, pal.dark[None, None, :], (rim * 0.4)[..., None])
    # lighter, thinner juice toward the middle, with a darker puddle ring when it is thick
    mid = smoothstep(-0.12, -0.5, d)
    col = mix(col, mix(pal.mid, pal.light, 0.35)[None, None, :], (mid * 0.35)[..., None])
    if hp == 2:
        ring = np.abs(d + 0.2) - 0.03
        col = mix(col, pal.dark[None, None, :], (cov(ring, 6.0) * 0.18)[..., None])
    level = 0.86 if hp == 2 else 0.62
    alpha = cov(d) * (1.0 if solid else (level + (1.0 - level) * rim - 0.12 * mid))
    c.over(col, alpha)
    inside = smoothstep(-0.02, -0.06, d)
    # pulp flecks
    for _ in range(14 if hp == 2 else 8):
        x, y = rng.uniform(-0.75, 0.75, 2)
        fl = sd_ellipse(x, y, rng.uniform(0.02, 0.04), rng.uniform(0.008, 0.014), rng.uniform(0, math.pi))
        c.over(pal.light, cov(fl) * inside * 0.55)
    for x, y, rx, ry, ang in ((-0.6, 0.6, 0.14, 0.035, 45), (0.64, -0.58, 0.08, 0.022, 45),
                              (-0.74, -0.1, 0.028, 0.1, -4), (0.2, 0.74, 0.08, 0.02, 0)):
        c.over(WHITE, gloss_spot(x, y, rx, ry, math.radians(ang), d, 0.02, strength=0.6))
    return c


# ------------------------------------------------------------------ markers

def chevron_sdf(cx, cy, w, h, t):
    tip = (cx + w * 0.5, cy)
    return np.minimum(sd_segment(cx - w * 0.5, cy + h * 0.5, tip[0], tip[1], t),
                      sd_segment(cx - w * 0.5, cy - h * 0.5, tip[0], tip[1], t))


def marker(d, pal, halo=0.6, halo_w=0.08):
    c = Canvas()
    c.over(OUTLINE, blur(cov(d - halo_w), 0.02) * halo)
    c.over(shade(dome_normals(d, 0.1, 1.0), pal, wrap=0.6, spec=0.6, spec_pow=30, rim=0.3), cov(d))
    return c


def arrow():
    """Gravity direction: one bold chevron pointing +x (the view rotates it)."""
    return marker(chevron_sdf(-0.08, 0.0, 0.84, 1.36, 0.16), MARK, 0.55)


def stream_arrow():
    """Stream direction: a double chevron pointing +x."""
    d = np.minimum(chevron_sdf(-0.3, 0.0, 0.62, 1.2, 0.12), chevron_sdf(0.3, 0.0, 0.62, 1.2, 0.12))
    return marker(d, AQUA, 0.6)


def spawner():
    """Where new fruit enter: a leafy bar with a chevron, falling toward +x."""
    c = Canvas()
    bar = sd_box(-0.52, 0.0, 0.13, 0.8, 0.12)
    c.over(OUTLINE, blur(cov(bar - 0.07), 0.02) * 0.55)
    c.over(shade(dome_normals(bar, 0.12, 1.0), VINE, wrap=0.5, spec=0.6, spec_pow=30, rim=0.4), cov(bar))
    c.over(WHITE, gloss_spot(-0.56, 0.4, 0.035, 0.22, 0.0, bar, 0.02, strength=0.6))
    ch = marker(chevron_sdf(0.22, 0.0, 0.62, 1.0, 0.13), MARK, 0.55)
    ch.under(c)
    return ch


# ------------------------------------------------------------------ HUD icons

def icon_ice():
    c = ice(3, solid=True)
    snowflake(c, 0.0, -0.06, 0.5, WHITE)
    return outlined(c, ICE.outline, 0.02, 0.3)


def icon_chain():
    c = Canvas()
    c = chain(c, (-0.95, -0.55), (0.95, 0.55), 0)
    padlock(c, 0.0, -0.05, 1.9)
    return outlined(c, STEEL.outline, 0.026, 0.35)


def icon_stain():
    c = stain(2, solid=True)
    d = sd_circle(0.5, 0.55, 0.12)
    d = smin(d, sd_segment(0.5, 0.55, 0.62, 0.86, 0.02), 0.08)
    c.over(shade(dome_normals(d, 0.1, 1.0), STAIN, spec=1.0, spec_pow=50), cov(d))
    c.over(WHITE, gloss_spot(0.46, 0.58, 0.035, 0.05, 0.0, d, 0.01, strength=0.8))
    return outlined(c, STAIN.outline, 0.026, 0.3)


def icon_blocker():
    return outlined(crate(3), WOOD.outline, 0.026, 0.3)


# ------------------------------------------------------------------ catalogue

BLOCKERS = [('honey', 3), ('crate', 3), ('stone', 3), ('jam', 1)]


def catalogue():
    """[(sprite name, factory, outline colour or None)] in atlas order."""
    items = []
    for hp in (1, 2, 3):
        items.append((f'honey_{hp}', (lambda h=hp: honey(h)), HONEY.outline))
    for hp in (1, 2, 3):
        items.append((f'crate_{hp}', (lambda h=hp: crate(h)), WOOD.outline))
    for hp in (1, 2, 3):
        items.append((f'stone_{hp}', (lambda h=hp: stone(h)), STONE.outline))
    items.append(('jam_1', jam, JAM.outline))
    for hp in (1, 2, 3):
        items.append((f'ice_{hp}', (lambda h=hp: ice(h)), None))
    for hp in (1, 2):
        items.append((f'chain_{hp}', (lambda h=hp: chains(h)), None))
    for hp in (1, 2):
        items.append((f'stain_{hp}', (lambda h=hp: stain(h)), None))
    items += [('arrow', arrow, None), ('stream_arrow', stream_arrow, None), ('spawner', spawner, None),
              ('icon_ice', icon_ice, None), ('icon_chain', icon_chain, None),
              ('icon_stain', icon_stain, None), ('icon_blocker', icon_blocker, None)]
    return items


# ------------------------------------------------------------------ stream water (seamless)

def _waves(seed, terms, n):
    """A periodic field: a sum of cosines with integer frequencies, so it tiles on [0,1)^2."""
    rng = np.random.default_rng(seed)
    comps = []
    for kxm, kym, amp, cnt in terms:
        for _ in range(cnt):
            kx = int(rng.integers(0, kxm + 1))
            ky = int(rng.integers(-kym, kym + 1))
            if kx == 0 and ky == 0:
                continue
            comps.append((kx, ky, amp, rng.uniform(0, 2 * math.pi)))

    def field(u, v):
        acc = np.zeros_like(u)
        for kx, ky, amp, ph in comps:
            acc += amp * np.cos(2 * math.pi * (kx * u + ky * v) + ph)
        return acc
    u = (np.arange(n) + 0.5) / n
    U, V = np.meshgrid(u, u)
    s = field(U, V).std() + 1e-6
    return lambda uu, vv: field(uu, vv) / s


def water(n=256, seed=5):
    """RGBA uint8 tile: flowing water whose streaks run along x. Tiles seamlessly in x and y."""
    u = (np.arange(n) + 0.5) / n
    U, V = np.meshgrid(u, u)
    warp_u = _waves(seed + 1, [(1, 2, 1.0, 6), (2, 3, 0.5, 8)], n)
    warp_v = _waves(seed + 2, [(1, 2, 1.0, 6), (2, 3, 0.5, 8)], n)
    wu, wv = warp_u(U, V) * 0.05, warp_v(U, V) * 0.05
    f1 = _waves(seed + 3, [(1, 3, 1.0, 8), (2, 5, 0.6, 10)], n)
    f2 = _waves(seed + 4, [(2, 4, 1.0, 8), (3, 7, 0.5, 10)], n)
    depth = _waves(seed + 5, [(1, 2, 1.0, 5)], n)(U, V)
    specks = _waves(seed + 6, [(6, 10, 1.0, 30)], n)(U, V)
    l1 = np.exp(-(f1(U + wu, V + wv) / 0.16) ** 2)
    l2 = np.exp(-(f2(U - wv, V + wu) / 0.12) ** 2)
    lines = np.clip(l1 * 0.75 + l2 * 0.5, 0.0, 1.0)
    deep, mid, light = hexc('#1C6CB4'), hexc('#34A4DE'), hexc('#CFF6FF')
    t = np.clip(0.5 + 0.28 * depth, 0.0, 1.0)[..., None]
    col = deep * (1 - t) + mid * t
    col = col + (light - col) * (lines * 0.7)[..., None]
    foam = np.clip((specks - 2.2) * 2.0, 0.0, 1.0)
    col = col + (1.0 - col) * (foam * 0.7)[..., None]
    alpha = np.clip(0.8 + 0.14 * lines + 0.1 * foam, 0.0, 1.0)
    out = np.dstack([np.clip(col, 0.0, 1.0), alpha])
    return (out * 255.0 + 0.5).astype(np.uint8)
