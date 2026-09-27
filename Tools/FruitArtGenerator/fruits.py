"""
Fruit Blast art generator - the six fruits.

Every fruit function returns a Canvas holding the object only (no outline / shadow),
and accepts `mod`, an optional body-colour modifier used to paint stripes onto the
fruit flesh while leaving leaves and stems alone:

    mod(col, normals, sdf) -> col
"""
import math
import numpy as np
from fxcore import *  # noqa

WHITE = hexc('#ffffff')

# ------------------------------------------------------------------ palettes

RED = Pal('#A8121F', '#EA2A30', '#FF8663', deep='#5C0613', rim='#FF9C7C', outline='#4E0610')
ORANGE_RIND = Pal('#CF4A00', '#FF8A0A', '#FFC24F', deep='#8A2A00', rim='#FFD27A', outline='#5E2200')
ORANGE_FLESH = Pal('#EE6C00', '#FFA21C', '#FFD984', deep='#B84A00', rim='#FFE6A8')
PITH = Pal('#EACB98', '#FFF1D6', '#FFFFFF', deep='#D3A86A')
BLUE = Pal('#1B2B8F', '#3C5EE0', '#9DB4FF', deep='#0D1552', rim='#8FB0FF', outline='#0B1248')
PURPLE = Pal('#4E1379', '#9B33CB', '#E29AF5', deep='#2A0746', rim='#E7A6FF', outline='#26063E')
YELLOW = Pal('#D9780A', '#FFC31C', '#FFEE93', deep='#9A4A00', rim='#FFF3B0', outline='#5E3200')
GREEN = Pal('#1C6A21', '#3DAE3A', '#A2EA6E', deep='#0B3D10', rim='#C2FF8E', outline='#0B3510')
LEAF = Pal('#1E7A2A', '#45B63D', '#AEEE70', deep='#0E4718', rim='#CFFF93', outline='#0D3A12')
LEAF_DARK = Pal('#145A1F', '#2F8F33', '#7FCB57', deep='#083611', rim='#A5E27A')
STEM = Pal('#4A2610', '#7C4823', '#B98651', deep='#2A1406', outline='#2A1406')

FRUIT_ORDER = ['blueberry', 'cucumber', 'orange', 'grapes', 'apple', 'pineapple']
BODY_PAL = {'apple': RED, 'orange': ORANGE_RIND, 'blueberry': BLUE, 'grapes': PURPLE,
            'pineapple': YELLOW, 'cucumber': GREEN}


def stripe_pal(p):
    return Pal(mix(p.mid, WHITE, 0.55), mix(p.light, WHITE, 0.82), WHITE,
               deep=mix(p.dark, WHITE, 0.35), rim=WHITE)


# ------------------------------------------------------------------ helpers

def polar_noise(cx, cy, f_theta, f_r, seed, ry_scale=1.0):
    """Noise laid out in polar coordinates around (cx,cy): streaks radiating outward."""
    n = G.n
    base = vnoise(f_theta, f_r, seed, n=512)
    th = (np.arctan2((G.Y - cy) / ry_scale, G.X - cx) + math.pi) / (2 * math.pi)
    r = np.clip(np.hypot(G.X - cx, (G.Y - cy) / ry_scale) / 1.6, 0, 0.999)
    mx = (th * 511).astype(np.float32)
    my = (r * 511).astype(np.float32)
    return cv2.remap(base, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)


def leaf_layer(c, cx, cy, length, width, ang, bend=0.08, pal=LEAF, shadow=True, vein=True):
    d = sd_leaf(cx, cy, length, width, ang, bend)
    a = cov(d)
    if shadow:
        c.cast_shadow(a, 0.02, -0.03, 0.02, 0.35)
    n = dome_normals(d, width * 0.45, 0.9)
    # fold along the midrib: lower the height near the axis
    ux, uy = math.cos(ang), math.sin(ang)
    lx, ly = G.X - cx, G.Y - cy
    along = lx * ux + ly * uy
    t = np.clip(along / length, 0, 1)
    across = -lx * uy + ly * ux - bend * t * t * length * 0.5
    fold = np.exp(-(across / (width * 0.09)) ** 2) * (t > 0.02) * (t < 0.97)
    n = perturb(n, -fold * 0.012, 1.0)
    col = shade(n, pal, wrap=0.5, spec=0.45, spec_pow=26, rim=0.3)
    if vein:
        col = mix(col, pal.light[None, None, :] * 1.05, (fold * 0.55)[..., None])
    c.over(col, a)
    return d


def stem_layer(c, pts, r0, r1, pal=STEM):
    d = sd_polyline(pts, r0, r1)
    a = cov(d)
    c.cast_shadow(a, 0.018, -0.025, 0.015, 0.4)
    n = dome_normals(d, max(r0, r1), 1.0)
    col = shade(n, pal, wrap=0.35, spec=0.35, spec_pow=20, rim=0.2)
    c.over(col, a)
    return d


def sphere_body(c, cx, cy, rx, ry, pal, mod=None, spec=0.7, spec_pow=46, rim=0.4,
                gloss=True, gloss_strength=0.9, bloom=None, shadow_under=None, ang=0.0):
    d = sd_ellipse(cx, cy, rx, ry, ang)
    a = cov(d)
    n = sphere_normals(cx, cy, rx * 1.02, ry * 1.02, ang)
    col = shade(n, pal, wrap=0.42, spec=spec, spec_pow=spec_pow, rim=rim)
    if bloom is not None:
        col = mix(col, bloom[0][None, None, :], (bloom[1])[..., None] * a[..., None])
    if mod:
        col = mod(col, n, d)
    c.over(col, a)
    if gloss:
        r = min(rx, ry)
        c.over(WHITE, gloss_spot(cx - r * 0.42, cy + r * 0.44, r * 0.34, r * 0.18, 0.72, d,
                                 margin=r * 0.08, strength=gloss_strength))
        c.over(WHITE, gloss_spot(cx + r * 0.5, cy - r * 0.46, r * 0.1, r * 0.05, 0.9, d,
                                 margin=r * 0.05, strength=0.35))
    return d


# ------------------------------------------------------------------ apple

def apple(mod=None):
    c = Canvas()
    d = smin(sd_circle(-0.25, 0.04, 0.52), sd_circle(0.25, 0.04, 0.52), 0.24)
    d = smin(d, smin(sd_circle(-0.2, -0.3, 0.44), sd_circle(0.2, -0.3, 0.44), 0.2), 0.22)
    d = ssub(d, sd_circle(0.0, 0.68, 0.15), 0.15)
    n = dome_normals(d, 0.62, 1.0)
    # vertical striations radiating from the stem cavity
    streak = polar_noise(0.0, 0.55, 64, 3, 11)
    n = perturb(n, streak * 0.0022, 1.0)
    col = shade(n, RED, wrap=0.42, spec=0.75, spec_pow=50, rim=0.45)
    # warm blush toward the top-right, deep cavity around the stem
    warm = smoothstep(0.9, 0.0, np.hypot(G.X - 0.3, G.Y - 0.35)) * 0.28
    col = mix(col, hexc('#FF9A3C')[None, None, :] * col.mean(-1, keepdims=True) * 1.5,
              warm[..., None])
    col = mix(col, col * (0.82 + 0.36 * streak[..., None]), 0.3)
    cav = smoothstep(0.28, 0.0, np.hypot(G.X * 1.25, (G.Y - 0.52) * 1.6))
    col = col * (1.0 - cav[..., None] * 0.55)
    if mod:
        col = mod(col, n, d)
    c.over(col, cov(d))
    # stem + leaf
    stem_layer(c, bezier((0.0, 0.47), (0.02, 0.7), (0.1, 0.86), 16), 0.05, 0.038)
    leaf_layer(c, 0.07, 0.7, 0.5, 0.27, math.radians(18), bend=0.1)
    # gloss
    c.over(WHITE, gloss_spot(-0.4, 0.2, 0.2, 0.1, math.radians(55), d, 0.06, strength=0.85))
    c.over(WHITE, gloss_spot(-0.2, 0.44, 0.06, 0.035, math.radians(20), d, 0.05, strength=0.8))
    c.over(WHITE, gloss_spot(0.46, -0.36, 0.09, 0.04, math.radians(-50), d, 0.05, strength=0.3))
    return c


# ------------------------------------------------------------------ orange (thick slice)

def orange(mod=None):
    c = Canvas()
    rx, ry, cy = 0.8, 0.72, 0.06
    depth = 0.11
    face = sd_ellipse(0.0, cy, rx, ry)
    side = np.minimum(sd_ellipse(0.0, cy - depth, rx, ry), sd_box(0.0, cy - depth * 0.5, rx, depth * 0.5))
    side = smin(side, face, 0.01)
    # --- rind side band (cylindrical shading)
    sx = G.X / rx
    side_n = (np.clip(sx, -1, 1), np.full_like(sx, -0.35), np.sqrt(np.clip(1 - sx * sx, 0, 1)) + 0.2)
    ln = np.sqrt(side_n[0] ** 2 + side_n[1] ** 2 + side_n[2] ** 2)
    side_n = (side_n[0] / ln, side_n[1] / ln, side_n[2] / ln)
    pores = fbm(40, 5, 2)
    col = shade(side_n, ORANGE_RIND, wrap=0.5, spec=0.25, spec_pow=12, rim=0.2)
    col = col * (0.92 + 0.12 * pores[..., None])
    if mod:
        col = mod(col, side_n, side)
    c.over(col, cov(side))
    # --- face in unit-circle space
    u = G.X / rx
    v = (G.Y - cy) / ry
    rho = np.hypot(u, v)
    th = np.arctan2(v, u)
    scale = (rx + ry) * 0.5
    # rind ring on the face
    rind_d = (rho - 1.0) * scale
    rind_n = dome_normals(rind_d, 0.09, 1.0)
    rcol = shade(rind_n, ORANGE_RIND, wrap=0.45, spec=0.5, spec_pow=40, rim=0.3)
    rcol = rcol * (0.9 + 0.16 * pores[..., None])
    if mod:
        rcol = mod(rcol, rind_n, rind_d)
    c.over(rcol, cov(face))
    # pith
    pith_d = (rho - 0.87) * scale
    c.over(ramp(sat(0.5 + v * 0.5), [(0, PITH.dark), (0.5, PITH.mid), (1, PITH.light)]), cov(pith_d))
    # segments
    nseg = 9
    wedge = 2 * math.pi / nseg
    local = (th + math.pi + wedge * 0.5) % wedge - wedge * 0.5  # angle from wedge centre
    half_w = wedge * 0.5
    seg_d_ang = (np.abs(local) - half_w) * rho * scale + 0.018  # membrane half width
    seg_d_rad = (rho - 0.8) * scale
    seg_d_in = (0.13 - rho) * scale
    seg_d = np.maximum(np.maximum(seg_d_ang, seg_d_rad), seg_d_in)
    seg_d = seg_d - 0.012  # rounding
    seg_n = dome_normals(seg_d + 0.012, 0.075, 1.0)
    # juice vesicles: streaks along the radius
    ves = polar_noise(0.0, cy, 140, 10, 21, ry_scale=ry / rx)
    ves2 = polar_noise(0.0, cy, 70, 22, 23, ry_scale=ry / rx)
    seg_n = perturb(seg_n, (ves * 0.6 + ves2 * 0.4) * 0.0035, 1.0)
    fcol = shade(seg_n, ORANGE_FLESH, wrap=0.5, spec=0.55, spec_pow=48, rim=0.45)
    fcol = fcol * (0.9 + 0.2 * ves[..., None])
    # brighter translucent core toward the centre
    fcol = mix(fcol, ORANGE_FLESH.light[None, None, :], (smoothstep(0.75, 0.15, rho) * 0.25)[..., None])
    if mod:
        fcol = mod(fcol, seg_n, seg_d)
    c.over(fcol, cov(seg_d))
    # centre pith dot
    core = (rho - 0.1) * scale
    c.over(PITH.mid, cov(core) * 0.9)
    # glossy wet highlight arc on the face
    arc = np.abs(np.hypot(u + 0.05, v - 0.05) - 0.62) * scale
    arc_mask = smoothstep(0.05, 0.0, arc) * smoothstep(0.2, 0.9, -u * 0.7 + v * 0.7)
    c.over(WHITE, arc_mask * 0.55 * cov(face))
    c.over(WHITE, gloss_spot(-0.45, 0.46, 0.13, 0.05, math.radians(38), face, 0.02, strength=0.9))
    c.over(WHITE, gloss_spot(-0.62, 0.2, 0.05, 0.03, math.radians(70), face, 0.02, strength=0.7))
    return c


# ------------------------------------------------------------------ blueberry

BLUE_BACK = Pal('#15206E', '#2E48B8', '#7F98F0', deep='#0A1040', rim='#7FA0FF', outline='#0B1248')
CALYX = Pal('#1A2366', '#4A5DAE', '#9AA8E0', deep='#0B1040', rim='#A9B8F5')


def calyx(c, cx, cy, r, ang=math.pi / 2):
    star = sd_star(cx, cy, r, r * 0.52, 5, ang, round_k=r * 0.1)
    n = dome_normals(star, r * 0.35, 0.9)
    col = shade(n, CALYX, wrap=0.45, spec=0.35, spec_pow=24, rim=0.2)
    c.over(col, cov(star))
    hole = sd_circle(cx, cy, r * 0.36)
    hn = dome_normals(hole, r * 0.3, -1.0)          # concave
    hcol = shade(hn, Pal('#070B30', '#1B2466', '#3A4A9A', deep='#03051A'), wrap=0.3, spec=0.0)
    c.over(hcol, cov(hole))


def blueberry(mod=None):
    c = Canvas()
    bloom_n = fbm(10, 31, 3)
    # small berry behind, top-right
    sphere_body(c, 0.44, 0.42, 0.31, 0.29, BLUE_BACK, mod=mod, gloss_strength=0.55,
                bloom=(hexc('#B8C6FF'), 0.12 + 0.1 * bloom_n))
    calyx(c, 0.5, 0.56, 0.1, math.radians(100))
    # leaves
    leaf_layer(c, 0.02, 0.52, 0.46, 0.22, math.radians(148), bend=-0.12)
    leaf_layer(c, 0.06, 0.55, 0.34, 0.18, math.radians(112), bend=0.1, pal=LEAF_DARK)
    # main berry
    tmp = Canvas()
    sphere_body(tmp, -0.08, -0.1, 0.68, 0.64, BLUE, mod=mod, gloss_strength=0.9,
                bloom=(hexc('#C2CEFF'), 0.1 + 0.14 * bloom_n))
    c.cast_shadow(tmp.a, 0.03, -0.04, 0.03, 0.45)
    tmp.under(c)
    c = tmp
    calyx(c, -0.02, 0.3, 0.2, math.radians(94))
    return c


# ------------------------------------------------------------------ grapes

def _grape_leaf_pts(size, ang):
    """Five pointed lobes; the stem notch sits at the origin."""
    pts = []
    for i in range(240):
        t = i / 240 * 2 * math.pi
        # lobes point at 90 (tip), 90+-60 and 90+-125 degrees; notch at 270
        lobe = 0.0
        for c_ang, amp in ((90, 1.0), (30, 0.82), (150, 0.82), (-35, 0.55), (215, 0.55)):
            dth = math.atan2(math.sin(t - math.radians(c_ang)), math.cos(t - math.radians(c_ang)))
            lobe = max(lobe, amp * math.exp(-(dth / 0.42) ** 2))
        notch = math.exp(-(math.atan2(math.sin(t - math.radians(270)), math.cos(t - math.radians(270))) / 0.35) ** 2)
        rr = size * (0.42 + 0.58 * lobe - 0.3 * notch)
        x, y = rr * math.cos(t), rr * math.sin(t) + size * 0.3
        pts.append(rot(x, y, ang))
    return pts


def grapes(mod=None):
    c = Canvas()
    # stem, tendril and leaf first (behind the bunch)
    stem_layer(c, bezier((0.0, 0.44), (-0.02, 0.7), (-0.12, 0.88), 16), 0.048, 0.036)
    curl = [(0.02 + 0.09 * math.cos(t) * (1 - t / 9), 0.62 + 0.09 * math.sin(t) * (1 - t / 9) + t * 0.004)
            for t in np.linspace(0, 8, 40)]
    stem_layer(c, [(-0.02, 0.62)] + curl, 0.014, 0.008, pal=LEAF_DARK)
    lx, ly, la = 0.12, 0.6, math.radians(-38)
    leaf_d = sd_polygon([(lx + x, ly + y) for x, y in _grape_leaf_pts(0.34, la)])
    c.cast_shadow(cov(leaf_d), 0.02, -0.03, 0.02, 0.3)
    ln = dome_normals(leaf_d, 0.09, 0.8)
    # veins radiate from the stem notch
    vx, vy = G.X - lx, G.Y - ly
    vang = np.arctan2(vy, vx)
    veins = np.zeros_like(vx)
    for v_ang in (90, 30, 150, -35, 215):
        a = math.radians(v_ang) + la
        dist = np.abs(-vx * math.sin(a) + vy * math.cos(a))
        fwd = (vx * math.cos(a) + vy * math.sin(a)) > 0
        veins = np.maximum(veins, smoothstep(0.012, 0.0, dist) * fwd)
    ln = perturb(ln, -veins * 0.006, 1.0)
    lcol = shade(ln, LEAF, wrap=0.5, spec=0.4, spec_pow=24, rim=0.3)
    lcol = mix(lcol, LEAF.light[None, None, :], (veins * 0.6)[..., None])
    c.over(lcol, cov(leaf_d))
    r = 0.215
    rows = [((-0.41, 0.36), (0.0, 0.4), (0.41, 0.36)),
            ((-0.21, 0.0), (0.21, 0.0)),
            ((0.0, -0.36),)]
    for ri, row in enumerate(rows):
        for (x, y) in row:
            g = Canvas()
            shade_back = 0.0 if ri == 2 else (0.06 if ri == 1 else 0.12)
            pal = PURPLE.toward(Pal('#3B0C5E', '#7A24A6', '#C47EE0'), shade_back * 4)
            sphere_body(g, x, y, r, r * 1.06, pal, mod=mod, spec=0.9, spec_pow=60, rim=0.5,
                        gloss_strength=0.95,
                        bloom=(hexc('#E6B8FF'), 0.06 + 0.06 * fbm(12, 40 + ri, 2)))
            c.cast_shadow(g.a, 0.025, -0.035, 0.028, 0.5)
            g.under(c)
            c = g
    return c


# ------------------------------------------------------------------ pineapple

PINE_CELL = Pal('#C9650A', '#FFBE1E', '#FFF09A', deep='#8A3E00', rim='#FFF3B0', outline='#5E3200')


def pineapple(mod=None):
    c = Canvas()
    base = (0.0, 0.33)
    # crown: back row then front row
    back = [(90, 0.62), (62, 0.5), (118, 0.5), (38, 0.38), (142, 0.38)]
    front = [(76, 0.44), (104, 0.44), (90, 0.34)]
    for ang, ln_ in back:
        leaf_layer(c, base[0] + math.cos(math.radians(ang)) * 0.05, base[1], ln_ + 0.1, 0.16,
                   math.radians(ang), bend=0.06 if ang < 90 else -0.06, pal=LEAF_DARK, vein=False)
    for ang, ln_ in front:
        leaf_layer(c, base[0], base[1] - 0.02, ln_ + 0.08, 0.15, math.radians(ang),
                   bend=0.05 if ang < 90 else -0.05, pal=LEAF)
    # body
    cx, cy, rx, ry = 0.0, -0.22, 0.52, 0.62
    d = sd_ellipse(cx, cy, rx, ry)
    n = sphere_normals(cx, cy, rx * 1.03, ry * 1.03)
    s = 0.205
    p = (G.X + (G.Y - cy)) * 0.7071 / s
    q = (G.X - (G.Y - cy)) * 0.7071 / s
    fp = p - np.floor(p) - 0.5
    fq = q - np.floor(q) - 0.5
    m = np.maximum(np.abs(fp), np.abs(fq))
    bump = smoothstep(0.5, 0.18, m)
    groove = smoothstep(0.43, 0.5, m)
    n = perturb(n, bump * 0.02, 1.0)
    col = shade(n, PINE_CELL, wrap=0.4, spec=0.65, spec_pow=42, rim=0.4)
    col = mix(col, hexc('#A34D00')[None, None, :] * (0.6 + 0.4 * col), (groove * 0.8)[..., None])
    # eyes: small dark dot + light tick in each cell
    eye = np.hypot(fp + 0.08, fq - 0.08)
    col = mix(col, hexc('#7A3A00')[None, None, :], smoothstep(0.1, 0.05, eye)[..., None] * 0.85)
    col = mix(col, hexc('#FFE9A8')[None, None, :],
              smoothstep(0.05, 0.015, np.hypot(fp + 0.12, fq - 0.12))[..., None] * 0.8)
    # warmer at the bottom
    col = mix(col, col * hexc('#FF9A40') * 1.25, (smoothstep(-0.2, -0.85, G.Y) * 0.35)[..., None])
    if mod:
        col = mod(col, n, d)
    tmp = Canvas()
    tmp.over(col, cov(d))
    tmp.over(WHITE, gloss_spot(-0.24, 0.12, 0.12, 0.06, math.radians(60), d, 0.05, strength=0.8))
    tmp.over(WHITE, gloss_spot(-0.33, -0.1, 0.05, 0.03, math.radians(80), d, 0.05, strength=0.5))
    c.cast_shadow(tmp.a, 0.0, -0.05, 0.03, 0.45)
    tmp.under(c)
    c = tmp
    # a couple of front crown leaves overlapping the top of the body
    leaf_layer(c, -0.02, 0.28, 0.3, 0.13, math.radians(122), bend=-0.05, pal=LEAF)
    leaf_layer(c, 0.02, 0.28, 0.3, 0.13, math.radians(58), bend=0.05, pal=LEAF)
    return c


# ------------------------------------------------------------------ cucumber

def cucumber(mod=None):
    c = Canvas()
    a0 = (-0.56, -0.5)
    a1 = (0.56, 0.5)
    L = math.hypot(a1[0] - a0[0], a1[1] - a0[1])
    ax = ((a1[0] - a0[0]) / L, (a1[1] - a0[1]) / L)
    perp = (-ax[1], ax[0])
    bend = 0.13
    mid = (perp[0] * bend * 2, perp[1] * bend * 2)
    pts = bezier(a0, mid, a1, 28)
    # taper: thicker in the middle
    d = None
    for i in range(len(pts) - 1):
        t = (i + 0.5) / (len(pts) - 1)
        r = 0.23 + 0.06 * math.sin(math.pi * t)
        seg = sd_segment(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], r)
        d = seg if d is None else np.minimum(d, seg)
    n = dome_normals(d, 0.27, 1.0)
    # local coordinates along / across the (curved) body
    along = (G.X * ax[0] + G.Y * ax[1]) / (L * 0.5)            # -1..1
    across = G.X * perp[0] + G.Y * perp[1] - bend * (1 - along ** 2)
    bumps_u = along * 7.0
    bumps_v = across / 0.075
    jv = bumps_v - np.floor(bumps_v) - 0.5
    odd = (np.floor(bumps_v) % 2) * 0.5
    ju = (bumps_u + odd) - np.floor(bumps_u + odd) - 0.5
    bd = np.hypot(ju * 1.2, jv)
    bump = smoothstep(0.32, 0.05, bd) * cov(d + 0.04)
    n = perturb(n, bump * 0.006, 1.0)
    col = shade(n, GREEN, wrap=0.42, spec=0.6, spec_pow=44, rim=0.4)
    # pale lengthwise stripes
    stripes = smoothstep(0.35, 0.0, np.abs(np.sin(across / 0.085 * math.pi * 0.5)))
    col = mix(col, col * 1.28 + 0.03, (stripes * 0.35 * smoothstep(0.95, 0.6, np.abs(along)))[..., None])
    # bump highlights (prickles)
    col = mix(col, hexc('#E9FFD0')[None, None, :], (smoothstep(0.12, 0.02, bd) * 0.55 * cov(d + 0.05))[..., None])
    if mod:
        col = mod(col, n, d)
    c.over(col, cov(d))
    # blossom end (bottom-left) and stem (top-right)
    tip = (pts[0][0] - ax[0] * 0.2, pts[0][1] - ax[1] * 0.2)
    bl = sd_star(tip[0] + ax[0] * 0.02, tip[1] + ax[1] * 0.02, 0.07, 0.035, 5, 0.3, round_k=0.008)
    c.over(shade(dome_normals(bl, 0.03, 1.0), Pal('#B08A2A', '#E8C24A', '#FFF0A0'), spec=0.3), cov(bl))
    stem_layer(c, [(pts[-1][0] + ax[0] * 0.16, pts[-1][1] + ax[1] * 0.16),
                   (pts[-1][0] + ax[0] * 0.3 + perp[0] * 0.03, pts[-1][1] + ax[1] * 0.3 + perp[1] * 0.03)],
               0.045, 0.035, pal=Pal('#3E5A18', '#6A8A2A', '#A8C860', deep='#223008'))
    # gloss along the upper-left side
    g = sd_polyline([(pts[i][0] + perp[0] * 0.1, pts[i][1] + perp[1] * 0.1) for i in range(6, 20)], 0.028, 0.018)
    c.over(WHITE, smoothstep(0.02, -0.02, g) * smoothstep(-0.01, -0.06, d) * 0.7)
    c.over(WHITE, gloss_spot(pts[22][0] + perp[0] * 0.1, pts[22][1] + perp[1] * 0.1, 0.05, 0.025,
                             math.atan2(ax[1], ax[0]), d, 0.04, strength=0.8))
    return c
