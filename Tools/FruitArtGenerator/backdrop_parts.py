"""
Fruit Blast art generator - backdrop elements.

Every painter draws into an RC canvas (rcanvas.py) in output pixels, y up. Palettes are passed
in, so the same trees, flowers, clouds and props dress all four themes.
"""
import math

import numpy as np

from rcanvas import (F32, Pal, bezier, blob, cubic, drop_shadow, fbm, hexc, mask_sdf, mix, noise, poly_cov,
                     sat, sd_box, sd_circle, sd_ellipse, sd_polyline, sd_segment, smin, smoothstep, vgrad)

WHITE = hexc('#ffffff')


def P(dark, mid, light, deep=None, rim=None):
    return Pal(dark, mid, light, deep=deep, rim=rim)


# ───────────────────────────────────────────────────────────── sky things

CLOUD = P('#B9C6EE', '#EEF3FF', '#FFFFFF', deep='#98A6DA', rim='#FFFFFF')


def cloud(cv, cx, base, width, height, seed, pal=CLOUD, flat=0.22):
    """
    A fluffy cartoon cloud. Each puff is a sphere cap; the caps are merged with a smooth max, so
    the shading has soft creases between puffs instead of seams. Flat base, lavender underside.
    """
    from rcanvas import normals_from_height
    from fxcore import shade
    rng = np.random.default_rng(seed)
    R = cv.region(cx - width * 0.55, base - height * 0.05, cx + width * 0.55, base + height * 1.05)
    puffs = []
    n = int(rng.integers(5, 8))
    xs = np.linspace(cx - width * 0.38, cx + width * 0.38, n)
    for i, x in enumerate(xs):
        t = 1 - abs(i - (n - 1) / 2) / ((n - 1) / 2 + 0.5)
        r = height * (0.2 + 0.24 * t) * rng.uniform(0.85, 1.15)
        puffs.append((x + rng.uniform(-0.02, 0.02) * width, base + r * rng.uniform(0.45, 0.7), r))
    for k in range(int(rng.integers(2, 4))):
        x = cx + rng.uniform(-0.22, 0.22) * width
        r = height * rng.uniform(0.28, 0.38)
        puffs.append((x, base + height * rng.uniform(0.3, 0.44), r))
    floor = base + height * 0.04
    union = None
    hgt = None
    kk = height * 0.08
    for x, y, r in puffs:
        c = np.maximum(sd_circle(R, x, y, r), floor - R.Y)
        union = c if union is None else np.minimum(union, c)
        cap = np.sqrt(np.maximum(r * r - (R.X - x) ** 2 - (R.Y - y) ** 2, 0.0)) + y * 0.35
        if hgt is None:
            hgt = cap
        else:
            m = np.maximum(hgt, cap)
            hgt = m + kk * np.log(np.exp((hgt - m) / kk) + np.exp((cap - m) / kk))
    hgt = hgt + fbm(R.shape, 6, seed + 3, 3) * height * 0.02
    drop_shadow(R, R.cov(union), 0, -height * 0.03, height * 0.05, 0.12, color=pal.deep)
    col = shade(normals_from_height(R, hgt * 0.8), pal, wrap=0.85, spec=0.03, spec_pow=8, rim=0.5)
    R.over(col, R.cov(union))
    under = sat((base + height * 0.3 - R.Y) / (height * 0.3))
    R.over(pal.dark, R.cov(union) * under * 0.25)
    top = sat((R.Y - (base + height * 0.45)) / (height * 0.5))
    R.over(WHITE, R.cov(union + height * 0.03) * top * 0.3)
    return union


def sun(cv, cx, cy, r, core=('#FFF6B8', '#FFD93B', '#FFB21C'), glow='#FFE58A'):
    R = cv.region(cx - r * 2.3, cy - r * 2.3, cx + r * 2.3, cy + r * 2.3)
    dist = np.hypot(R.X - cx, R.Y - cy)
    R.over(hexc(glow), sat(1 - dist / (r * 2.25)) ** 2.2 * 0.65)
    R.over(hexc(glow), sat(1 - dist / (r * 1.45)) ** 1.5 * 0.5)
    d = dist - r
    t = sat((R.Y - (cy - r)) / (2 * r))
    col = mix(hexc(core[2])[None, None, :], hexc(core[1])[None, None, :], t[..., None])
    col = mix(col, hexc(core[0])[None, None, :], (sat(1 - np.hypot(R.X - cx + r * 0.3, R.Y - cy - r * 0.3) / (r * 0.9)) ** 1.5)[..., None])
    R.over(col, R.cov(d))
    R.over(WHITE, R.cov(sd_ellipse(R, cx - r * 0.38, cy + r * 0.42, r * 0.28, r * 0.14, math.radians(35))) * 0.55)


def rays(cv, cx, cy, r_in, r_out, count=12, col='#FFF3B0', alpha=0.55):
    R = cv.region(cx - r_out, cy - r_out, cx + r_out, cy + r_out)
    ang = np.arctan2(R.Y - cy, R.X - cx)
    dist = np.hypot(R.X - cx, R.Y - cy)
    wedge = 0.5 + 0.5 * np.cos(ang * count)
    shape = smoothstep(0.55, 0.85, wedge) * smoothstep(r_in * 0.8, r_in * 1.3, dist) * sat(1 - (dist - r_in) / (r_out - r_in))
    R.over(hexc(col), shape * alpha)


def bird(cv, cx, cy, span, up=True, pal=P('#8C98B8', '#E8EDF7', '#FFFFFF', deep='#6A7596')):
    R = cv.region(cx - span * 0.6, cy - span * 0.45, cx + span * 0.6, cy + span * 0.45)
    lift = span * (0.28 if up else -0.12)
    left = bezier((cx, cy), (cx - span * 0.22, cy + lift + span * 0.12), (cx - span * 0.5, cy + lift * 0.9), 14)
    right = bezier((cx, cy), (cx + span * 0.22, cy + lift + span * 0.12), (cx + span * 0.5, cy + lift * 0.9), 14)
    d = np.minimum(sd_polyline(R, left, span * 0.07, span * 0.02), sd_polyline(R, right, span * 0.07, span * 0.02))
    d = smin(d, sd_ellipse(R, cx, cy - span * 0.02, span * 0.1, span * 0.07), span * 0.04)
    blob(R, d, pal, bevel=span * 0.05, spec=0.2, rim=0.2)


def butterfly(cv, cx, cy, s, open_=True):
    R = cv.region(cx - s * 0.6, cy - s * 0.6, cx + s * 0.6, cy + s * 0.6)
    k = 1.0 if open_ else 0.45
    wings = None
    for side in (-1, 1):
        up = sd_ellipse(R, cx + side * s * 0.24 * k, cy + s * 0.14, s * 0.26 * k, s * 0.2, side * math.radians(25))
        lo = sd_ellipse(R, cx + side * s * 0.17 * k, cy - s * 0.14, s * 0.17 * k, s * 0.14, -side * math.radians(20))
        w = np.minimum(up, lo)
        wings = w if wings is None else np.minimum(wings, w)
    pal = P('#C9CCD8', '#F4F6FB', '#FFFFFF', deep='#A7ABBB')
    blob(R, wings, pal, bevel=s * 0.08, spec=0.3, rim=0.3)
    edge = sat(1 - np.abs(wings + s * 0.03) / (s * 0.03))
    R.over(hexc('#6E7488'), edge * R.cov(wings) * 0.5)
    for side in (-1, 1):
        R.over(hexc('#9AA0B4'), R.cov(sd_circle(R, cx + side * s * 0.26 * k, cy + s * 0.16, s * 0.05)) * 0.8)
    body = sd_ellipse(R, cx, cy, s * 0.045, s * 0.24)
    R.over(hexc('#3A2E3A'), R.cov(body))
    for side in (-1, 1):
        R.over(hexc('#3A2E3A'), R.cov(sd_segment(R, cx, cy + s * 0.2, cx + side * s * 0.12, cy + s * 0.38, s * 0.012)))


def sparkle(cv, cx, cy, r, col='#FFFFFF', alpha=1.0):
    R = cv.region(cx - r, cy - r, cx + r, cy + r)
    x, y = np.abs(R.X - cx) / r, np.abs(R.Y - cy) / r
    star = sat(1 - (np.sqrt(x) + np.sqrt(y)) * 1.05)
    glow = np.exp(-((R.X - cx) ** 2 + (R.Y - cy) ** 2) / (2 * (r * 0.28) ** 2))
    R.over(hexc(col), sat(star * 3 + glow * 0.7) * alpha)


def glow_dot(cv, cx, cy, r, col='#FFFFFF'):
    R = cv.region(cx - r, cy - r, cx + r, cy + r)
    d = np.hypot(R.X - cx, R.Y - cy) / r
    R.over(hexc(col), sat(1 - d) ** 2.2)
    R.over(WHITE, sat(1 - d * 3.2) ** 1.5)


def petal(cv, cx, cy, s, col='#FFFFFF', ang=0.3):
    R = cv.region(cx - s, cy - s, cx + s, cy + s)
    d = sd_ellipse(R, cx, cy, s * 0.42, s * 0.26, ang)
    d = np.maximum(d, -sd_circle(R, cx + math.cos(ang) * s * 0.5, cy + math.sin(ang) * s * 0.5, s * 0.14))
    c = hexc(col)
    blob(R, d, P(c * 0.78, c, mix(c, WHITE, 0.6)), bevel=s * 0.2, spec=0.2, rim=0.2)


def leaf(cv, cx, cy, length, width, ang, pal):
    R = cv.region(cx - length * 1.1, cy - length * 1.1, cx + length * 1.1, cy + length * 1.1)
    pts = []
    for side in (1, -1):
        rng = range(0, 21) if side == 1 else range(20, -1, -1)
        for i in rng:
            t = i / 20
            w = width * math.sin(math.pi * t) ** 0.8 * side * 0.5
            x = t * length
            px, py = x * math.cos(ang) - w * math.sin(ang), x * math.sin(ang) + w * math.cos(ang)
            pts.append((cx + px, cy + py))
    cov = poly_cov(R, pts)
    d = mask_sdf(R, cov)
    blob(R, d, pal, bevel=width * 0.35, spec=0.2, rim=0.25)
    ex, ey = cx + math.cos(ang) * length * 0.9, cy + math.sin(ang) * length * 0.9
    R.over(pal.light, R.cov(sd_segment(R, cx, cy, ex, ey, max(0.6, width * 0.04))) * R.cov(d) * 0.45)
    return d


def twinkle_star(cv, cx, cy, r):
    sparkle(cv, cx, cy, r, '#FFFFFF', 1.0)


# ───────────────────────────────────────────────────────────── landscape

def ridge(xs, base, parts, seed):
    """Height profile: base + sum of sines (amplitude, wavelength) with seeded phases."""
    rng = np.random.default_rng(seed)
    y = np.full_like(xs, base, dtype=np.float64)
    for amp, wl in parts:
        ph = rng.uniform(0, 2 * math.pi)
        y += amp * np.sin(xs / wl * 2 * math.pi + ph)
    return y


def hills(cv, base, parts, seed, top_col, bottom_col, y_bottom=0, tex=0.06, haze=None, rim=None):
    """A filled hill band: silhouette from `ridge`, vertical gradient, soft texture, rim light."""
    xs = np.linspace(-4, cv.w + 4, 180)
    ys = ridge(xs, base, parts, seed)
    top = float(ys.max()) + 4
    R = cv.region(0, y_bottom, cv.w, top)
    pts = [(-8, y_bottom - 8)] + list(zip(xs, ys)) + [(cv.w + 8, y_bottom - 8)]
    cov = poly_cov(R, pts)
    col = vgrad(R, y_bottom, top, hexc(bottom_col), hexc(top_col))
    if tex:
        n = fbm(R.shape, 10, seed + 7, 4)
        col = col * (1 - tex + 2 * tex * n)[..., None]
    if haze is not None:
        col = mix(col, hexc(haze)[None, None, :], 0.0)
    R.over(col, cov)
    if rim is not None:
        yline = np.interp(R.X, xs, ys)
        band = sat(1 - (yline - R.Y) / 6.0) * (R.Y <= yline + 1)
        R.over(hexc(rim), band * cov * 0.45)
    return xs, ys


def round_tree(cv, x, y, s, pal, trunk=P('#5A3418', '#8A5A2E', '#B98556', deep='#3A2010'), seed=0, fruit=None):
    """A lollipop tree: short trunk, 3-5 puffs of canopy, optional fruit dots."""
    rng = np.random.default_rng(seed)
    R = cv.region(x - s * 0.8, y - s * 0.1, x + s * 0.8, y + s * 1.7)
    td = sd_box(R, x, y + s * 0.3, s * 0.08, s * 0.32, s * 0.05)
    blob(R, td, trunk, bevel=s * 0.06, spec=0.1)
    d = None
    for i in range(rng.integers(3, 6)):
        cx = x + rng.uniform(-0.3, 0.3) * s
        cy = y + s * (0.9 + rng.uniform(-0.12, 0.3))
        r = s * rng.uniform(0.32, 0.46)
        c = sd_circle(R, cx, cy, r)
        d = c if d is None else smin(d, c, s * 0.12)
    drop_shadow(R, R.cov(d), s * 0.03, -s * 0.05, s * 0.05, 0.25)
    bump = fbm(R.shape, 8, seed + 11, 3)
    blob(R, d, pal, bevel=s * 0.4, spec=0.08, rim=0.35, bump=bump, bump_amt=s * 0.02)
    if fruit is not None:
        for _ in range(int(s / 6) + 3):
            fx, fy = x + rng.uniform(-0.45, 0.45) * s, y + s * rng.uniform(0.7, 1.25)
            fd = sd_circle(R, fx, fy, s * 0.06)
            inside = R.cov(d + s * 0.05)
            blob(R, fd, fruit, bevel=s * 0.05, spec=0.5, alpha=inside)
    return d


def pine(cv, x, y, s, pal):
    R = cv.region(x - s * 0.5, y - s * 0.05, x + s * 0.5, y + s * 1.6)
    d = None
    for k in range(3):
        yy = y + s * (0.25 + k * 0.38)
        w = s * (0.42 - k * 0.1)
        tri = [(x - w, yy), (x + w, yy), (x, yy + s * 0.62)]
        c = mask_sdf(R, poly_cov(R, tri))
        d = c if d is None else np.minimum(d, c)
    blob(R, d, pal, bevel=s * 0.12, spec=0.05, rim=0.3)


def grass_blades(cv, x0, x1, y0, height, count, pals, seed, lean=0.25, width=(5, 11)):
    """A tuft strip: curved blades, drawn back to front."""
    rng = np.random.default_rng(seed)
    blades = []
    for _ in range(count):
        bx = rng.uniform(x0, x1)
        by = y0 + rng.uniform(-height * 0.1, height * 0.25)
        h = height * rng.uniform(0.45, 1.0)
        w = rng.uniform(*width)
        bend = rng.uniform(-lean, lean) * h
        blades.append((by, bx, h, w, bend, rng.integers(len(pals))))
    blades.sort(key=lambda b: -b[0])
    for by, bx, h, w, bend, pi in blades:
        pal = pals[pi]
        tip = (bx + bend, by + h)
        left = bezier((bx - w * 0.5, by), (bx - w * 0.3 + bend * 0.3, by + h * 0.55), tip, 10)
        right = bezier(tip, (bx + w * 0.3 + bend * 0.3, by + h * 0.55), (bx + w * 0.5, by), 10)
        R = cv.region(bx - w - abs(bend), by - 2, bx + w + abs(bend), by + h + 2)
        if R is None:
            continue
        cov = poly_cov(R, left + right[1:])
        t = sat((R.Y - by) / h)[..., None]
        col = pal.dark[None, None, :] * (1 - t) + pal.light[None, None, :] * t
        R.over(col, cov)


def flower(cv, x, y, s, petal_col, center='#FFC928', stem='#3F8F32', petals=6, seed=0):
    rng = np.random.default_rng(seed)
    R = cv.region(x - s, y - s * 2.2, x + s, y + s)
    R.over(hexc(stem), R.cov(sd_segment(R, x, y - s * 2.1, x + rng.uniform(-2, 2), y, max(1.2, s * 0.09))))
    c = hexc(petal_col)
    pal = P(c * 0.8, c, mix(c, WHITE, 0.55))
    d = None
    for k in range(petals):
        a = k / petals * 2 * math.pi + seed
        e = sd_ellipse(R, x + math.cos(a) * s * 0.48, y + math.sin(a) * s * 0.48, s * 0.42, s * 0.24, a)
        d = e if d is None else np.minimum(d, e)
    blob(R, d, pal, bevel=s * 0.2, spec=0.2, rim=0.2)
    cc = hexc(center)
    blob(R, sd_circle(R, x, y, s * 0.3), P(cc * 0.75, cc, mix(cc, WHITE, 0.5)), bevel=s * 0.2, spec=0.4)


def fence(cv, x0, x1, y, h, spacing, pal, gap=None):
    R = cv.region(x0, y - 4, x1, y + h + 8)
    rails = None
    for ry in (y + h * 0.35, y + h * 0.72):
        r = sd_box(R, (x0 + x1) / 2, ry, (x1 - x0) / 2, h * 0.07, h * 0.03)
        rails = r if rails is None else np.minimum(rails, r)
    if gap is not None:
        rails = np.maximum(rails, -sd_box(R, (gap[0] + gap[1]) / 2, y + h / 2, (gap[1] - gap[0]) / 2, h))
    drop_shadow(R, R.cov(rails), 3, -4, 3, 0.25)
    blob(R, rails, pal, bevel=h * 0.06, spec=0.15, rim=0.25)
    x = x0 + spacing * 0.5
    while x < x1:
        if gap is None or not (gap[0] - 8 < x < gap[1] + 8):
            post = sd_box(R, x, y + h * 0.5, h * 0.085, h * 0.5, h * 0.04)
            post = np.minimum(post, sd_circle(R, x, y + h, h * 0.085))
            drop_shadow(R, R.cov(post), 3, -4, 3, 0.25)
            blob(R, post, pal, bevel=h * 0.07, spec=0.15, rim=0.3)
        x += spacing


def picket_fence(cv, x0, x1, y, h, spacing, pal):
    R = cv.region(x0, y - 4, x1, y + h + 10)
    rail = np.minimum(sd_box(R, (x0 + x1) / 2, y + h * 0.3, (x1 - x0) / 2, h * 0.05, 2),
                      sd_box(R, (x0 + x1) / 2, y + h * 0.7, (x1 - x0) / 2, h * 0.05, 2))
    blob(R, rail, pal, bevel=h * 0.05, spec=0.1)
    x = x0 + spacing * 0.5
    while x < x1:
        w = spacing * 0.32
        pts = [(x - w, y), (x + w, y), (x + w, y + h * 0.82), (x, y + h), (x - w, y + h * 0.82)]
        d = mask_sdf(R, poly_cov(R, pts))
        drop_shadow(R, R.cov(d), 2, -3, 2, 0.2)
        blob(R, d, pal, bevel=w * 0.5, spec=0.15, rim=0.3)
        x += spacing


def bush(cv, x, y, s, pal, seed, flowers=None):
    rng = np.random.default_rng(seed)
    R = cv.region(x - s, y - s * 0.1, x + s, y + s * 1.1)
    d = None
    for i in range(6):
        cx = x + rng.uniform(-0.6, 0.6) * s
        cy = y + s * rng.uniform(0.25, 0.6)
        c = sd_circle(R, cx, cy, s * rng.uniform(0.3, 0.45))
        d = c if d is None else smin(d, c, s * 0.1)
    d = np.maximum(d, y - R.Y)
    bump = fbm(R.shape, 7, seed + 5, 3)
    blob(R, d, pal, bevel=s * 0.35, spec=0.06, rim=0.35, bump=bump, bump_amt=s * 0.02)
    if flowers:
        for k in range(8):
            fx, fy = x + rng.uniform(-0.6, 0.6) * s, y + s * rng.uniform(0.3, 0.85)
            col = hexc(flowers[k % len(flowers)])
            blob(R, sd_circle(R, fx, fy, s * 0.06), P(col * 0.8, col, mix(col, WHITE, 0.5)), bevel=s * 0.04,
                 spec=0.3, alpha=R.cov(d + s * 0.04))


# ───────────────────────────────────────────────────────────── farm props

WOOD = P('#6E3C18', '#B06E36', '#E2A866', deep='#40200A', rim='#FFD7A0')
RED_BARN = P('#8E1A1A', '#D23A2E', '#F2735E', deep='#5A0C0C', rim='#FF9C8A')
WHITE_TRIM = P('#BFC3CF', '#F4F4F6', '#FFFFFF', deep='#9398A8')
ROOF = P('#4A3A3A', '#7B6262', '#A88B8B', deep='#2E2222')
HAY = P('#B7851C', '#EBC35A', '#FFE9A0', deep='#7A5208', rim='#FFF2C4')
PUMPKIN = P('#B8480A', '#F2811E', '#FFC065', deep='#7A2A00', rim='#FFD08A')
LEAFG = P('#2D7A28', '#4EAE3A', '#9EE06A', deep='#17501A', rim='#C8FF96')


def barn(cv, x, y, s):
    R = cv.region(x - s * 0.9, y - 4, x + s * 1.3, y + s * 1.3)
    body = sd_box(R, x, y + s * 0.35, s * 0.5, s * 0.35, s * 0.02)
    roof = mask_sdf(R, poly_cov(R, [(x - s * 0.6, y + s * 0.66), (x, y + s * 1.08), (x + s * 0.6, y + s * 0.66)]))
    drop_shadow(R, R.cov(np.minimum(body, roof)), 4, -3, 4, 0.2)
    blob(R, body, RED_BARN, bevel=s * 0.05, spec=0.1, rim=0.2)
    blob(R, roof, ROOF, bevel=s * 0.05, spec=0.1, rim=0.2)
    door = sd_box(R, x, y + s * 0.2, s * 0.17, s * 0.2, 1)
    blob(R, door, P('#6E1010', '#A92222', '#D84A40'), bevel=s * 0.02)
    for sgn in (-1, 1):
        R.over(WHITE_TRIM.mid, R.cov(sd_segment(R, x - s * 0.17, y + s * (0.2 + 0.18 * sgn), x + s * 0.17, y + s * (0.2 - 0.18 * sgn), s * 0.018)))
    R.over(WHITE_TRIM.mid, R.cov(np.abs(sd_box(R, x, y + s * 0.2, s * 0.17, s * 0.2, 1)) - s * 0.018))
    win = sd_box(R, x, y + s * 0.8, s * 0.09, s * 0.07, 1)
    R.over(WHITE_TRIM.mid, R.cov(win - s * 0.02))
    R.over(hexc('#5A2A12'), R.cov(win))
    silo = sd_box(R, x + s * 0.72, y + s * 0.5, s * 0.16, s * 0.5, s * 0.02)
    dome_ = sd_circle(R, x + s * 0.72, y + s * 1.0, s * 0.16)
    blob(R, silo, P('#9AA3B4', '#D9DEE7', '#FFFFFF', deep='#77808F'), bevel=s * 0.12, spec=0.3)
    blob(R, dome_, P('#6A7282', '#AAB2C0', '#E8ECF2'), bevel=s * 0.1, spec=0.4)
    for k in range(5):
        R.over(hexc('#8C95A6'), R.cov(sd_box(R, x + s * 0.72, y + s * (0.12 + k * 0.18), s * 0.16, 0.6, 0)) * 0.6)


def windmill_body(cv, x, y, s):
    """Tower with a cap; the blades are a separate sprite that turns."""
    R = cv.region(x - s * 0.4, y - 4, x + s * 0.4, y + s * 1.25)
    tower = [(x - s * 0.28, y), (x + s * 0.28, y), (x + s * 0.16, y + s * 0.92), (x - s * 0.16, y + s * 0.92)]
    td = mask_sdf(R, poly_cov(R, tower))
    drop_shadow(R, R.cov(td), 5, -3, 5, 0.25)
    blob(R, td, P('#B9A58C', '#EFE3CF', '#FFFFFF', deep='#8E7B63', rim='#FFFFFF'), bevel=s * 0.1, spec=0.15, rim=0.3)
    for k in range(4):
        yy = y + s * (0.12 + k * 0.2)
        R.over(hexc('#CDB89C'), R.cov(sd_box(R, x, yy, s * 0.3, 0.8, 0)) * R.cov(td) * 0.7)
    door = sd_box(R, x, y + s * 0.1, s * 0.07, s * 0.1, s * 0.07)
    blob(R, door, WOOD, bevel=s * 0.03)
    win = sd_circle(R, x, y + s * 0.55, s * 0.05)
    R.over(hexc('#5E3A1E'), R.cov(win))
    cap = [(x - s * 0.22, y + s * 0.9), (x + s * 0.22, y + s * 0.9), (x, y + s * 1.18)]
    cd = mask_sdf(R, poly_cov(R, cap))
    blob(R, cd, RED_BARN, bevel=s * 0.05, spec=0.2, rim=0.3)


def windmill_blades(cv, cx, cy, r):
    R = cv.region(cx - r, cy - r, cx + r, cy + r)
    d = None
    for k in range(4):
        a = k * math.pi / 2 + math.radians(12)
        ca, sa = math.cos(a), math.sin(a)
        arm = sd_segment(R, cx, cy, cx + ca * r * 0.95, cy + sa * r * 0.95, r * 0.03)
        sail_c = (cx + ca * r * 0.58 - sa * r * 0.1, cy + sa * r * 0.58 + ca * r * 0.1)
        sail = sd_box(R, sail_c[0], sail_c[1], r * 0.36, r * 0.1, r * 0.02, a)
        d = np.minimum(arm, sail) if d is None else np.minimum(d, np.minimum(arm, sail))
    drop_shadow(R, R.cov(d), 3, -3, 3, 0.2)
    blob(R, d, P('#B2A08A', '#F2EBDD', '#FFFFFF', deep='#8C7A63'), bevel=r * 0.03, spec=0.2, rim=0.3)
    for k in range(4):
        a = k * math.pi / 2 + math.radians(12)
        ca, sa = math.cos(a), math.sin(a)
        for t in (0.35, 0.55, 0.75):
            p = (cx + ca * r * t - sa * r * 0.1, cy + sa * r * t + ca * r * 0.1)
            R.over(hexc('#C9B79E'), R.cov(sd_box(R, p[0], p[1], r * 0.012, r * 0.1, 0, a)) * 0.9)
    hub = sd_circle(R, cx, cy, r * 0.08)
    blob(R, hub, P('#5E3A1E', '#8A5A2E', '#C08A55'), bevel=r * 0.05, spec=0.4)


def balloon(cv, cx, cy, s):
    R = cv.region(cx - s * 0.55, cy - s * 0.95, cx + s * 0.55, cy + s * 0.6)
    env = sd_ellipse(R, cx, cy, s * 0.46, s * 0.52)
    env = smin(env, sd_ellipse(R, cx, cy - s * 0.35, s * 0.2, s * 0.25), s * 0.12)
    ang = np.arctan2(R.Y - cy, (R.X - cx) / 0.9)
    stripes = (np.floor((R.X - cx) / (s * 0.46) * 3.5 / np.maximum(0.3, np.sqrt(sat(1 - ((R.Y - cy) / (s * 0.6)) ** 2)))) % 2)
    red = hexc('#E8322E')
    yel = hexc('#FFD23A')
    base = np.where(stripes[..., None] > 0.5, red[None, None, :], yel[None, None, :])
    from rcanvas import dome
    from fxcore import shade
    n = dome(R, env, s * 0.4)
    lit = shade(n, P('#666666', '#BBBBBB', '#FFFFFF', deep='#444444'), wrap=0.5, spec=0.3, spec_pow=30, rim=0.3)
    col = base * lit * 1.05
    R.over(col, R.cov(env))
    R.over(WHITE, R.cov(sd_ellipse(R, cx - s * 0.2, cy + s * 0.22, s * 0.08, s * 0.16, math.radians(20))) * 0.5)
    for sx in (-1, 1):
        R.over(hexc('#6A4A2A'), R.cov(sd_segment(R, cx + sx * s * 0.14, cy - s * 0.52, cx + sx * s * 0.09, cy - s * 0.74, 1.2)))
    basket = sd_box(R, cx, cy - s * 0.8, s * 0.11, s * 0.08, s * 0.02)
    blob(R, basket, WOOD, bevel=s * 0.04, spec=0.1)


def sunflower(cv, x, y, h):
    R = cv.region(x - h * 0.3, y - 2, x + h * 0.3, y + h + h * 0.2)
    stem = [(x, y), (x + h * 0.03, y + h * 0.5), (x - h * 0.02, y + h * 0.85)]
    R.over(hexc('#3E8A2E'), R.cov(sd_polyline(R, stem, h * 0.025, h * 0.018)))
    for side, yy in ((-1, 0.4), (1, 0.6)):
        leaf(cv, x, y + h * yy, h * 0.2, h * 0.1, math.radians(90 + side * 60), LEAFG)
    cx, cy, r = x - h * 0.02, y + h * 0.88, h * 0.16
    d = None
    for k in range(14):
        a = k / 14 * 2 * math.pi
        e = sd_ellipse(R, cx + math.cos(a) * r * 0.95, cy + math.sin(a) * r * 0.95, r * 0.5, r * 0.18, a)
        d = e if d is None else np.minimum(d, e)
    blob(R, d, P('#D98A0A', '#FFC21E', '#FFEA7A'), bevel=r * 0.12, spec=0.2, rim=0.3)
    core = sd_circle(R, cx, cy, r * 0.6)
    bump = noise(R.shape, 30, 30, 7)
    blob(R, core, P('#3A200C', '#6E4018', '#A06A30'), bevel=r * 0.3, spec=0.1, bump=bump, bump_amt=r * 0.02)


def hay_bale(cv, x, y, s):
    R = cv.region(x - s * 0.7, y - 4, x + s * 0.7, y + s * 0.9)
    d = sd_box(R, x, y + s * 0.38, s * 0.6, s * 0.38, s * 0.2)
    drop_shadow(R, R.cov(d), 6, -4, 6, 0.3)
    straw = noise(R.shape, 40, 6, 3)
    blob(R, d, HAY, bevel=s * 0.2, spec=0.1, rim=0.3, bump=straw, bump_amt=s * 0.01)
    for k in (-0.3, 0.3):
        R.over(hexc('#9A6A20'), R.cov(sd_box(R, x + k * s, y + s * 0.38, s * 0.025, s * 0.38, 0)) * R.cov(d) * 0.8)


def pumpkin(cv, x, y, s):
    R = cv.region(x - s * 0.7, y - 4, x + s * 0.7, y + s * 1.1)
    d = None
    for k in (-1, 0, 1):
        e = sd_ellipse(R, x + k * s * 0.24, y + s * 0.38, s * 0.32, s * 0.37)
        d = e if d is None else smin(d, e, s * 0.05)
    drop_shadow(R, R.cov(d), 5, -4, 5, 0.3)
    blob(R, d, PUMPKIN, bevel=s * 0.3, spec=0.35, rim=0.35)
    for k in (-0.5, 0.5):
        R.over(PUMPKIN.dark, R.cov(np.abs(sd_ellipse(R, x + k * s * 0.24, y + s * 0.38, s * 0.1, s * 0.34)) - 1.2) * R.cov(d) * 0.35)
    R.over(hexc('#4E6A1A'), R.cov(sd_segment(R, x, y + s * 0.7, x + s * 0.06, y + s * 0.88, s * 0.05)))


def apple_branch(cv, fruit_pal, flower_col=None, seed=3):
    """Top-corner canopy: a branch reaching in from the top-left, heavy with leaf clumps and fruit."""
    w, h = cv.w, cv.h
    rng = np.random.default_rng(seed)
    R = cv.full()
    main = cubic((-30, h - 40), (w * 0.3, h - 20), (w * 0.55, h - 120), (w * 0.92, h - 150), 40)
    twig = cubic((w * 0.28, h - 40), (w * 0.36, h - 140), (w * 0.28, h - 230), (w * 0.16, h - 330), 30)
    twig2 = cubic((w * 0.6, h - 110), (w * 0.66, h - 190), (w * 0.62, h - 250), (w * 0.56, h - 300), 20)
    bark = P('#4A2A12', '#7A4A24', '#A8723E', deep='#2E1606', rim='#D8A070')
    d = np.minimum(np.minimum(sd_polyline(R, main, 28, 9), sd_polyline(R, twig, 13, 5)), sd_polyline(R, twig2, 10, 4))
    clumps = [main[6], main[16], main[26], main[36], twig[12], twig[24], twig2[14], (w * 0.05, h - 10), (w * 0.45, h - 30)]
    deep_green = P('#123E14', '#1E5A20', '#2E7A2C', deep='#0A280C')
    mass = None
    for (cx, cy) in clumps:
        r = rng.uniform(62, 88)
        for _ in range(4):
            c = sd_circle(R, cx + rng.uniform(-40, 40), cy + rng.uniform(-30, 25), r * rng.uniform(0.55, 0.8))
            mass = c if mass is None else smin(mass, c, 18)
    drop_shadow(R, R.cov(np.minimum(mass, d)), 10, -14, 14, 0.22)
    blob(R, mass, deep_green, bevel=40, spec=0.02, rim=0.2)
    blob(R, d, bark, bevel=10, spec=0.15, rim=0.3)
    leaves = []
    for (cx, cy) in clumps:
        for _ in range(16):
            a = rng.uniform(0, 2 * math.pi)
            rr = rng.uniform(0, 70)
            lx, ly = cx + math.cos(a) * rr, cy + math.sin(a) * rr * 0.8
            leaves.append((lx, ly, rng.uniform(40, 62), a + rng.uniform(-0.6, 0.6)))
    leaves.sort(key=lambda l: -l[1])
    greens = [LEAFG, P('#1F6A22', '#3C9A34', '#86D05A', deep='#0F4414', rim='#B8F08A'),
              P('#2A7E2A', '#55B848', '#A8E878', deep='#145018', rim='#D4FFA8')]
    for lx, ly, ll, la in leaves:
        leaf(cv, lx, ly, ll, ll * 0.5, la, greens[rng.integers(len(greens))])
    for k in range(9):
        cx, cy = clumps[rng.integers(len(clumps))]
        fx, fy = cx + rng.uniform(-50, 50), cy - rng.uniform(30, 75)
        fr = rng.uniform(21, 29)
        R.over(hexc('#4A2A12'), R.cov(sd_segment(R, fx, fy + fr * 0.8, fx + rng.uniform(-8, 8), fy + fr + 22, 2.2)))
        drop_shadow(R, R.cov(sd_circle(R, fx, fy, fr)), 3, -5, 5, 0.25)
        blob(R, sd_circle(R, fx, fy, fr), fruit_pal, bevel=fr * 0.9, spec=0.6, spec_pow=40, rim=0.4)
        R.over(WHITE, R.cov(sd_ellipse(R, fx - fr * 0.35, fy + fr * 0.35, fr * 0.22, fr * 0.12, math.radians(35))) * 0.7)
        leaf(cv, fx + 2, fy + fr + 16, 26, 13, math.radians(rng.uniform(20, 70)), LEAFG)
    if flower_col:
        for k in range(14):
            cx, cy = clumps[rng.integers(len(clumps))]
            flower(cv, cx + rng.uniform(-60, 60), cy + rng.uniform(-40, 40), rng.uniform(11, 16), flower_col, '#FFD84A', '#3F8F32', 5, k)


def frond(cv, spine, width, pal, seed):
    """One palm frond: a leaf that follows `spine`, its edges cut into swept-back leaflets."""
    xs = [q[0] for q in spine]
    ys = [q[1] for q in spine]
    R = cv.region(min(xs) - width * 1.4, min(ys) - width * 1.6, max(xs) + width * 1.4, max(ys) + width * 1.2)
    if R is None:
        return
    n = len(spine)
    left, right = [], []
    for i, (px, py) in enumerate(spine):
        qx, qy = spine[min(i + 1, n - 1)]
        ox, oy = spine[max(i - 1, 0)]
        tx, ty = qx - ox, qy - oy
        ln = math.hypot(tx, ty) or 1.0
        nx, ny = -ty / ln, tx / ln
        t = i / (n - 1)
        half = width * math.sin(math.pi * t) ** 0.6 * (1 - 0.25 * t)
        tooth = 0.55 + 0.45 * ((i % 3) / 2.0)
        off = half * tooth
        # leaflets hang down a little, more toward the tip; none where the leaf has no width
        droop = off * 0.4 * t
        left.append((px + nx * off, py + ny * off - droop))
        right.append((px - nx * off, py - ny * off - droop))
    cov = poly_cov(R, left + right[::-1])
    d = mask_sdf(R, cov)
    drop_shadow(R, cov, 6, -9, 9, 0.2)
    blob(R, d, pal, bevel=width * 0.35, spec=0.15, rim=0.45)
    R.over(pal.dark, R.cov(sd_polyline(R, spine, 3.2, 1.2)) * cov * 0.8)
    R.over(pal.light, R.cov(sd_polyline(R, [(x + 1.5, y + 2) for x, y in spine], 1.4, 0.6)) * cov * 0.5)
    for i in range(2, n - 2, 3):
        px, py = spine[i]
        for side in (left, right):
            ex, ey = side[i]
            R.over(pal.dark, R.cov(sd_segment(R, px, py, ex, ey, 1.1)) * cov * 0.45)


def palm_fronds(cv, pal, trunk_pal, coconut=True, seed=5):
    """Top-corner palm: fronds fanning from a crown near the top-left corner."""
    w, h = cv.w, cv.h
    rng = np.random.default_rng(seed)
    R = cv.full()
    cx, cy = w * 0.13, h - 70
    trunk = cubic((-40, h * 0.02), (w * 0.02, h * 0.42), (w * 0.06, h * 0.72), (cx, cy), 30)
    td = sd_polyline(R, trunk, 34, 22)
    drop_shadow(R, R.cov(td), 8, -8, 10, 0.25)
    blob(R, td, trunk_pal, bevel=18, spec=0.1, rim=0.45)
    for k in range(10):
        q = trunk[int(k / 10 * (len(trunk) - 1))]
        R.over(trunk_pal.dark, R.cov(sd_segment(R, q[0] - 30, q[1] - 5, q[0] + 30, q[1] + 7, 2.4)) * R.cov(td) * 0.7)
    angles = (-35, -12, 12, 34, 58, 84, 118, 152, 185)
    order = sorted(angles, key=lambda a: -abs(a - 60))
    for k, a_deg in enumerate(order):
        a = math.radians(a_deg + rng.uniform(-6, 6))
        length = rng.uniform(0.7, 0.98) * min(w * 0.95, h * 1.1)
        sag = rng.uniform(0.3, 0.5) * length
        ex = cx + math.cos(a) * length
        ey = cy + math.sin(a) * length * 0.55 - sag
        mid = (cx + math.cos(a) * length * 0.55, cy + math.sin(a) * length * 0.5 + length * 0.1)
        frond(cv, bezier((cx, cy), mid, (ex, ey), 40), rng.uniform(40, 52), pal, seed * 31 + k)
    if coconut:
        for k in range(3):
            blob(R, sd_circle(R, cx + (k - 1) * 24, cy - 22 - (k % 2) * 12, 21),
                 P('#3A2410', '#6E4620', '#A87A48', deep='#22140A', rim='#E0B070'), bevel=17, spec=0.35, rim=0.4)


def sea_band(cv, y0, y1, top_col, bottom_col, seed, lines=90, line_col='#FFFFFF', line_alpha=0.35, glints=0):
    R = cv.region(0, y0, cv.w, y1)
    col = vgrad(R, y0, y1, hexc(bottom_col), hexc(top_col))
    R.over(col, np.ones(R.shape, F32) * (R.Y <= y1) * (R.Y >= y0))
    rng = np.random.default_rng(seed)
    for _ in range(lines):
        t = rng.random() ** 1.6
        y = y1 - (y1 - y0) * t
        x = rng.uniform(0, cv.w)
        ln = rng.uniform(20, 80) * (0.3 + t)
        th = 0.8 + 1.8 * t
        R.over(hexc(line_col), R.cov(sd_segment(R, x - ln, y, x + ln, y, th)) * line_alpha * (0.4 + 0.6 * t))
    for _ in range(glints):
        sparkle(cv, rng.uniform(0, cv.w), rng.uniform(y0, y1), rng.uniform(6, 12), '#FFFFFF', 0.8)


def island(cv, x, y, s, land, palm_pal):
    R = cv.region(x - s, y - 4, x + s, y + s * 1.6)
    d = sd_ellipse(R, x, y, s * 0.9, s * 0.28)
    d = np.maximum(d, y - R.Y - 1)
    blob(R, d, land, bevel=s * 0.2, spec=0.05, rim=0.3)
    for k, (dx, hh, lean) in enumerate(((-0.25, 1.1, -0.2), (0.15, 1.3, 0.25))):
        bx = x + dx * s
        top = (bx + lean * s * 0.6, y + hh * s * 0.9)
        R.over(palm_pal.dark, R.cov(sd_polyline(R, bezier((bx, y + 2), (bx + lean * s * 0.2, y + hh * s * 0.5), top, 12), s * 0.035, s * 0.025)))
        for a in range(6):
            ang = math.radians(a * 60 + 10)
            ex, ey = top[0] + math.cos(ang) * s * 0.35, top[1] + math.sin(ang) * s * 0.18 - s * 0.08
            R.over(palm_pal.mid, R.cov(sd_polyline(R, bezier(top, ((top[0] + ex) / 2, top[1] + s * 0.08), (ex, ey), 8), s * 0.04, s * 0.01)))


def starfish(cv, x, y, s, col='#FF8A3D'):
    R = cv.region(x - s, y - s, x + s, y + s)
    pts = []
    for i in range(10):
        r = s * (0.95 if i % 2 == 0 else 0.42)
        a = math.pi / 2 + i * math.pi / 5 + 0.2
        pts.append((x + r * math.cos(a), y + r * math.sin(a)))
    d = mask_sdf(R, poly_cov(R, pts)) - s * 0.06
    c = hexc(col)
    drop_shadow(R, R.cov(d), 2, -3, 3, 0.25)
    blob(R, d, P(c * 0.7, c, mix(c, WHITE, 0.5)), bevel=s * 0.25, spec=0.3, rim=0.3)
    rng = np.random.default_rng(int(x))
    for _ in range(8):
        a = rng.uniform(0, 2 * math.pi)
        rr = rng.uniform(0.1, 0.6) * s
        R.over(mix(c, WHITE, 0.6), R.cov(sd_circle(R, x + math.cos(a) * rr, y + math.sin(a) * rr, s * 0.05)) * R.cov(d))


def shell(cv, x, y, s, col='#FFC2C8', ang=0.0):
    R = cv.region(x - s, y - s, x + s, y + s)
    d = sd_ellipse(R, x, y, s * 0.55, s * 0.45, ang)
    d = np.maximum(d, (y - s * 0.25) - R.Y)
    c = hexc(col)
    blob(R, d, P(c * 0.75, c, mix(c, WHITE, 0.6)), bevel=s * 0.3, spec=0.4, rim=0.3)
    th = np.arctan2(R.Y - (y - s * 0.25), R.X - x)
    ribs = (0.5 + 0.5 * np.cos(th * 14)) ** 4
    R.over(c * 0.7, ribs * R.cov(d + 2) * 0.4)


def beach_ball(cv, x, y, r):
    R = cv.region(x - r, y - r, x + r, y + r)
    d = sd_circle(R, x, y, r)
    drop_shadow(R, R.cov(d), 6, -6, 6, 0.3)
    ang = np.arctan2(R.Y - y, R.X - x)
    seg = np.floor((ang + math.pi) / (2 * math.pi) * 6) % 6
    cols = [hexc(c) for c in ('#FF4A3D', '#FFFFFF', '#2E8BFF', '#FFFFFF', '#FFD23A', '#FFFFFF')]
    base = np.zeros(R.shape + (3,), F32)
    for i, c in enumerate(cols):
        base[seg == i] = c
    from rcanvas import dome
    from fxcore import shade
    lit = shade(dome(R, d, r * 0.9), P('#777777', '#CCCCCC', '#FFFFFF', deep='#555555'), wrap=0.5, spec=0.5, spec_pow=40, rim=0.3)
    R.over(base * lit, R.cov(d))
    R.over(WHITE, R.cov(sd_circle(R, x, y, r * 0.16)))


def sandcastle(cv, x, y, s):
    R = cv.region(x - s, y - 4, x + s, y + s * 1.4)
    sand = P('#B98A48', '#E8C07E', '#FFE3B0', deep='#8E6630', rim='#FFF0D0')
    d = sd_box(R, x, y + s * 0.25, s * 0.62, s * 0.25, s * 0.05)
    for tx, th in ((-0.42, 0.75), (0.0, 1.0), (0.42, 0.75)):
        t = sd_box(R, x + tx * s, y + th * s * 0.5, s * 0.16, th * s * 0.5, s * 0.03)
        cap = mask_sdf(R, poly_cov(R, [(x + tx * s - s * 0.2, y + th * s), (x + tx * s + s * 0.2, y + th * s), (x + tx * s, y + th * s + s * 0.25)]))
        d = np.minimum(d, np.minimum(t, cap))
    drop_shadow(R, R.cov(d), 6, -4, 6, 0.3)
    bump = noise(R.shape, 40, 40, 9)
    blob(R, d, sand, bevel=s * 0.08, spec=0.1, rim=0.3, bump=bump, bump_amt=s * 0.006)
    R.over(hexc('#6E4A20'), R.cov(sd_box(R, x, y + s * 0.15, s * 0.08, s * 0.15, s * 0.08)))
    R.over(hexc('#FF4A5A'), R.cov(mask_sdf(R, poly_cov(R, [(x, y + s * 1.25), (x, y + s * 1.45), (x + s * 0.22, y + s * 1.35)]))))
    R.over(hexc('#6E4A20'), R.cov(sd_segment(R, x, y + s * 1.25, x, y + s * 1.45, 1.2)))


def umbrella(cv, cx, y, s):
    R = cv.region(cx - s * 0.75, y - 4, cx + s * 0.75, y + s * 1.25)
    R.over(hexc('#E8E3D8'), R.cov(sd_segment(R, cx, y, cx + s * 0.05, y + s * 0.95, s * 0.02)))
    cy = y + s * 0.95
    canopy = sd_ellipse(R, cx + s * 0.05, cy, s * 0.72, s * 0.34)
    # scalloped rim: the canopy dips between the ribs
    rim_y = cy - s * 0.05 + s * 0.05 * np.abs(np.sin((R.X - cx) / (s * 0.24) * math.pi))
    canopy = np.maximum(canopy, rim_y - R.Y)
    ang = np.arctan2(R.Y - (cy - s * 0.1), R.X - (cx + s * 0.05))
    seg = np.floor(ang / (math.pi / 6)) % 2
    red, wht = hexc('#F0433A'), hexc('#FFF7F0')
    base = np.where(seg[..., None] > 0.5, red[None, None, :], wht[None, None, :])
    from rcanvas import dome
    from fxcore import shade
    lit = shade(dome(R, canopy, s * 0.3), P('#8A8A8A', '#D4D4D4', '#FFFFFF', deep='#666666'), wrap=0.6, spec=0.25, rim=0.3)
    drop_shadow(R, R.cov(canopy), 10, -14, 12, 0.25)
    R.over(base * lit, R.cov(canopy))
    R.over(hexc('#E8E3D8'), R.cov(sd_circle(R, cx + s * 0.05, cy + s * 0.34, s * 0.03)))


def sailboat(cv, x, y, s):
    R = cv.region(x - s * 0.6, y - s * 0.25, x + s * 0.6, y + s * 1.05)
    hull = [(x - s * 0.5, y + s * 0.18), (x + s * 0.5, y + s * 0.18), (x + s * 0.34, y - s * 0.08), (x - s * 0.36, y - s * 0.08)]
    hd = mask_sdf(R, poly_cov(R, hull))
    blob(R, hd, P('#7A2A10', '#C8502A', '#F08A5A', deep='#4A1606'), bevel=s * 0.05, spec=0.2, rim=0.3)
    R.over(WHITE, R.cov(sd_box(R, x, y + s * 0.12, s * 0.46, s * 0.015, 0)) * R.cov(hd))
    R.over(hexc('#6E4A2A'), R.cov(sd_segment(R, x, y + s * 0.18, x, y + s * 0.98, s * 0.018)))
    sail = mask_sdf(R, poly_cov(R, [(x + s * 0.03, y + s * 0.95), (x + s * 0.03, y + s * 0.26), (x + s * 0.42, y + s * 0.26)]))
    blob(R, sail, P('#BFC6D6', '#F6F8FC', '#FFFFFF', deep='#9AA4BA'), bevel=s * 0.08, spec=0.2, rim=0.3)
    jib = mask_sdf(R, poly_cov(R, [(x - s * 0.03, y + s * 0.9), (x - s * 0.03, y + s * 0.3), (x - s * 0.34, y + s * 0.3)]))
    blob(R, jib, P('#C24A3A', '#F0685A', '#FF9A8A'), bevel=s * 0.06, spec=0.2, rim=0.3)


def crate(cv, x, y, s, fruit_pals):
    R = cv.region(x - s * 0.75, y - 4, x + s * 0.75, y + s * 1.05)
    rng = np.random.default_rng(int(x * 7 + y))
    for k in range(7):
        fx = x + (k - 3) * s * 0.18 + rng.uniform(-3, 3)
        fy = y + s * 0.62 + rng.uniform(-2, 8) + (k % 2) * s * 0.06
        fp = fruit_pals[k % len(fruit_pals)]
        blob(R, sd_circle(R, fx, fy, s * 0.14), fp, bevel=s * 0.12, spec=0.5, spec_pow=40, rim=0.35)
    box = sd_box(R, x, y + s * 0.3, s * 0.66, s * 0.3, s * 0.03)
    drop_shadow(R, R.cov(box), 6, -4, 6, 0.3)
    blob(R, box, WOOD, bevel=s * 0.04, spec=0.1, rim=0.25)
    for k in (0.12, 0.3, 0.48):
        R.over(WOOD.deep, R.cov(sd_box(R, x, y + k * s, s * 0.66, 0.9, 0)) * R.cov(box) * 0.6)
    R.over(hexc('#FFF1D8'), R.cov(sd_box(R, x, y + s * 0.3, s * 0.2, s * 0.08, 3)) * 0.9)


def basket(cv, x, y, s, fruit_pals):
    R = cv.region(x - s * 0.8, y - 4, x + s * 0.8, y + s * 1.2)
    rng = np.random.default_rng(int(x * 3 + y))
    for k in range(6):
        fx = x + (k - 2.5) * s * 0.2 + rng.uniform(-3, 3)
        fy = y + s * 0.62 + rng.uniform(-2, 10)
        blob(R, sd_circle(R, fx, fy, s * 0.15), fruit_pals[k % len(fruit_pals)], bevel=s * 0.13, spec=0.5, spec_pow=40, rim=0.35)
    body = [(x - s * 0.62, y + s * 0.62), (x + s * 0.62, y + s * 0.62), (x + s * 0.45, y), (x - s * 0.45, y)]
    bd = mask_sdf(R, poly_cov(R, body))
    drop_shadow(R, R.cov(bd), 6, -4, 6, 0.3)
    weave = (0.5 + 0.5 * np.sin(R.X * 0.5) * np.sin(R.Y * 0.5))
    blob(R, bd, P('#6E4418', '#B07A3A', '#E0B070', deep='#442808'), bevel=s * 0.08, spec=0.1, rim=0.3,
         bump=weave.astype(F32), bump_amt=s * 0.004)
    R.over(hexc('#8A5A28'), R.cov(np.abs(sd_ellipse(R, x, y + s * 0.62, s * 0.62, s * 0.08)) - 3))
    handle = np.abs(sd_ellipse(R, x, y + s * 0.62, s * 0.5, s * 0.52)) - 4
    handle = np.maximum(handle, (y + s * 0.62) - R.Y)
    blob(R, handle, P('#6E4418', '#B07A3A', '#E0B070'), bevel=3, spec=0.1)


def house(cv, x, y, s):
    R = cv.region(x - s * 0.8, y - 4, x + s * 0.8, y + s * 1.2)
    body = sd_box(R, x, y + s * 0.3, s * 0.5, s * 0.3, 1)
    roof = mask_sdf(R, poly_cov(R, [(x - s * 0.62, y + s * 0.58), (x, y + s * 1.0), (x + s * 0.62, y + s * 0.58)]))
    drop_shadow(R, R.cov(np.minimum(body, roof)), 4, -3, 4, 0.2)
    blob(R, body, P('#C8B08A', '#F6E8CC', '#FFFFFF', deep='#A08868'), bevel=s * 0.03, spec=0.1, rim=0.2)
    blob(R, roof, RED_BARN, bevel=s * 0.05, spec=0.2, rim=0.2)
    for wx in (-0.25, 0.25):
        R.over(hexc('#5A8ACB'), R.cov(sd_box(R, x + wx * s, y + s * 0.35, s * 0.09, s * 0.08, 1)))
    R.over(WOOD.mid, R.cov(sd_box(R, x, y + s * 0.14, s * 0.08, s * 0.14, 1)))
    R.over(hexc('#9A9A9A'), R.cov(sd_box(R, x + s * 0.3, y + s * 0.95, s * 0.05, s * 0.12, 0)))


def rock(cv, x, y, s, pal, seed):
    rng = np.random.default_rng(seed)
    R = cv.region(x - s, y - 4, x + s, y + s)
    pts = []
    for i in range(9):
        a = math.pi * i / 8
        r = s * rng.uniform(0.6, 0.95)
        pts.append((x + math.cos(a) * r, y + math.sin(a) * r * 0.8))
    d = mask_sdf(R, poly_cov(R, [(x - s * 0.95, y)] + pts[::-1] + [(x + s * 0.95, y)])) - 2
    d = smin(d, sd_ellipse(R, x, y + s * 0.1, s * 0.9, s * 0.3), s * 0.2)
    d = np.maximum(d, y - R.Y)
    blob(R, d, pal, bevel=s * 0.3, spec=0.1, rim=0.5)


def lantern(cv, x, y, s, col='#FFB347'):
    R = cv.region(x - s, y - s * 1.2, x + s, y + s)
    glow = np.hypot(R.X - x, R.Y - y) / (s * 0.95)
    R.over(hexc(col), sat(1 - glow) ** 2 * 0.6)
    body = sd_ellipse(R, x, y, s * 0.3, s * 0.38)
    c = hexc(col)
    blob(R, body, P(c * 0.7, c, mix(c, WHITE, 0.7)), bevel=s * 0.2, spec=0.4, rim=0.4)
    R.over(WHITE, sat(1 - np.hypot(R.X - x, R.Y - y) / (s * 0.22)) * 0.6)
    for yy in (y + s * 0.38, y - s * 0.38):
        R.over(hexc('#4A2A1A'), R.cov(sd_box(R, x, yy, s * 0.14, s * 0.04, 1)))


def moon(cv, x, y, r):
    R = cv.region(x - r * 2.2, y - r * 2.2, x + r * 2.2, y + r * 2.2)
    dist = np.hypot(R.X - x, R.Y - y)
    R.over(hexc('#FFF3C8'), sat(1 - dist / (r * 2.1)) ** 2.5 * 0.45)
    d = np.maximum(dist - r, -(np.hypot(R.X - x - r * 0.45, R.Y - y - r * 0.25) - r * 0.85))
    blob(R, d, P('#D8C07A', '#FFF0B8', '#FFFFFF'), bevel=r * 0.3, spec=0.1, rim=0.3)


def lighthouse(cv, x, y, s):
    R = cv.region(x - s * 0.5, y - 4, x + s * 0.5, y + s * 2.4)
    tower = [(x - s * 0.24, y), (x + s * 0.24, y), (x + s * 0.15, y + s * 1.8), (x - s * 0.15, y + s * 1.8)]
    td = mask_sdf(R, poly_cov(R, tower))
    stripes = (np.floor((R.Y - y) / (s * 0.36)) % 2)[..., None]
    from rcanvas import dome
    from fxcore import shade
    lit = shade(dome(R, td, s * 0.2), P('#6A5A7A', '#B8A8C8', '#FFF0E8', deep='#3A2A4A'), wrap=0.5, spec=0.2, rim=0.5)
    base = np.where(stripes > 0.5, hexc('#E8423A')[None, None, :], hexc('#FFF6F0')[None, None, :])
    R.over(base * lit, R.cov(td))
    room = sd_box(R, x, y + s * 1.95, s * 0.16, s * 0.16, 2)
    R.over(hexc('#FFE08A'), R.cov(room))
    R.over(hexc('#FFFFFF'), sat(1 - np.hypot(R.X - x, R.Y - y - s * 1.95) / (s * 0.5)) ** 2 * 0.6)
    roof = mask_sdf(R, poly_cov(R, [(x - s * 0.24, y + s * 2.1), (x + s * 0.24, y + s * 2.1), (x, y + s * 2.36)]))
    blob(R, roof, P('#3A1E3E', '#6A3A6E', '#9A6A9E'), bevel=s * 0.05, spec=0.2)


def beam(cv):
    """Soft cone of light, pointing +x from the left edge (rotated at runtime)."""
    R = cv.full()
    w, h = cv.w, cv.h
    t = sat(R.X / w)
    half = h * 0.08 + h * 0.42 * t
    across = np.abs(R.Y - h / 2) / np.maximum(half, 1)
    R.over(hexc('#FFF4C8'), sat(1 - across) ** 1.5 * (1 - t) ** 0.8 * 0.55)
