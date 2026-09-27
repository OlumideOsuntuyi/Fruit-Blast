"""
Fruit Blast art generator - special pieces.

  striped (h / v)  stripe_mod() painted over the fruit flesh, wrapping with the surface
  wrapped (bomb)   the fruit inside a glossy candy wrapper with twisted ends
  fish (search)    a jelly fish made from the fruit
  target           the fruit on a golden medallion
  locked           the fruit frozen in an ice cube
  colorbomb        dark berry-chocolate ball covered in rainbow sprinkles
"""
import math
import numpy as np
from fxcore import *  # noqa
import fruits as F
from fruits import WHITE, Pal, stripe_pal


# ------------------------------------------------------------------ striped

def stripe_mod(direction, pal, count=3, width=0.15, spacing=0.34, curve=0.16):
    spal = stripe_pal(pal)
    edge_col = mix(pal.dark, pal.deep, 0.5)

    def mod(col, n, d):
        if direction == 'h':
            v = G.Y - curve * G.X * G.X
        else:
            yy = np.clip(G.Y / 0.95, -0.97, 0.97)
            v = G.X / np.sqrt(1.0 - yy * yy * 0.55)
        f = v / spacing
        k = np.round(f)
        dist = np.abs(f - k) * spacing
        within = (np.abs(k) <= (count - 1) / 2).astype(F32)
        band = sat((width * 0.5 - dist) / G.px + 0.5) * within
        edge = sat((width * 0.5 + 0.018 - dist) / G.px + 0.5) * within - band
        scol = shade(n, spal, wrap=0.55, spec=0.7, spec_pow=46, rim=0.3)
        out = mix(col, col * 0.55 + edge_col * 0.45, (edge * 0.85)[..., None])
        return mix(out, scol, (band * 0.94)[..., None])
    return mod


# ------------------------------------------------------------------ wrapped (bomb)

def _fan_poly(side, neck_x=0.44, neck_h=0.12, out_x=0.92, out_h=0.46, teeth=5, tilt=0.0):
    pts = [(side * neck_x, neck_h)]
    # upper edge sweeping out
    for i in range(1, 9):
        t = i / 8
        x = side * mix(neck_x, out_x - 0.04, t)
        y = mix(neck_h, out_h, t ** 0.8)
        pts.append((x, y))
    # ruffled outer edge
    m = teeth * 8
    for i in range(m + 1):
        t = i / m
        y = mix(out_h, -out_h, t)
        ruff = 0.05 * (0.5 + 0.5 * math.cos(t * teeth * 2 * math.pi))
        pts.append((side * (out_x - ruff), y))
    for i in range(8, 0, -1):
        t = i / 8
        x = side * mix(neck_x, out_x - 0.04, t)
        y = -mix(neck_h, out_h, t ** 0.8)
        pts.append((x, y))
    pts.append((side * neck_x, -neck_h))
    if tilt:
        pts = [rot(x, y, tilt * side) for x, y in pts]
    return pts


def wrapped(fruit_fn, pal):
    c = Canvas()
    wpal = Pal(mix(pal.dark, pal.mid, 0.35), mix(pal.mid, pal.light, 0.35), mix(pal.light, WHITE, 0.45),
               deep=pal.dark, rim=mix(pal.light, WHITE, 0.5))
    # twisted ends
    for side in (-1, 1):
        fd = sd_polygon(_fan_poly(side, tilt=math.radians(8)))
        n = dome_normals(fd, 0.1, 0.8)
        # pleats radiating from the neck
        ang = np.arctan2(G.Y, (G.X - side * 0.42) * side)
        pleat = np.sin(ang * 13.0)
        n = perturb(n, pleat * 0.004 * cov(fd), 1.0)
        col = shade(n, wpal, wrap=0.5, spec=0.8, spec_pow=40, rim=0.35)
        col = col * (0.9 + 0.12 * pleat[..., None])
        c.over(col, cov(fd))
    # knots
    for side in (-1, 1):
        kd = sd_ellipse(side * 0.45, 0.0, 0.07, 0.15)
        c.over(shade(dome_normals(kd, 0.06, 1.0), wpal, spec=0.6), cov(kd))
    # body pillow: the package interior, lighter in the middle where the wrap is clear
    body = sd_box(0.0, 0.0, 0.5, 0.48, 0.24)
    tmp = Canvas()
    bn = dome_normals(body, 0.3, 1.0)
    bcol = shade(bn, wpal, wrap=0.45, spec=0.5, spec_pow=30, rim=0.45)
    clear = smoothstep(-0.02, -0.22, body)
    bcol = mix(bcol, mix(wpal.light, WHITE, 0.7)[None, None, :] * 0.97, (clear * 0.8)[..., None])
    tmp.over(bcol, cov(body))
    # the fruit, clearly visible through the wrap
    fruit = with_outline_and_shadow(fruit_fn(), pal.outline, outline_w=0.03, shadow=0.35)
    fruit = fruit.transformed(0.6, 0.0, -0.01)
    fruit.clip(smoothstep(0.0, -0.04, body))
    fruit.under(tmp)
    tmp = fruit
    # cellophane film on top: faint tint, crinkles, streaks, bright edges
    crink = fbm(9, 77, 3)
    tint = mix(pal.light, WHITE, 0.35)
    tmp.over(tint, cov(body) * (0.08 + 0.08 * crink))
    s1 = sd_box(-0.2, 0.2, 0.055, 0.55, 0.05, math.radians(-38))
    s2 = sd_box(0.06, 0.18, 0.02, 0.55, 0.02, math.radians(-38))
    inside = smoothstep(-0.02, -0.07, body)
    tmp.over(WHITE, smoothstep(0.02, -0.03, s1) * inside * 0.42)
    tmp.over(WHITE, smoothstep(0.01, -0.01, s2) * inside * 0.4)
    tmp.over(WHITE, gloss_spot(-0.3, 0.3, 0.12, 0.05, math.radians(35), body, 0.05, strength=0.9))
    # coloured, darker rim so the package reads as a volume
    rim = smoothstep(-0.13, 0.0, body) * cov(body)
    tmp.over(shade(bn, wpal, wrap=0.45, spec=0.6, spec_pow=30, rim=0.45), rim * 0.85)
    tmp.darken(smoothstep(-0.05, 0.0, body) * cov(body) * 0.2)
    c.cast_shadow(tmp.a, 0.0, -0.03, 0.03, 0.35)
    tmp.under(c)
    return tmp


# ------------------------------------------------------------------ fish (search)

def _fish_shapes():
    body = sd_ellipse(0.08, -0.02, 0.56, 0.42)
    body = smin(body, sd_ellipse(0.3, 0.0, 0.34, 0.36), 0.1)
    # caudal fin: two swept lobes with a soft notch
    tail_pts = (bezier((-0.4, 0.1), (-0.62, 0.16), (-0.86, 0.42), 12)
                + bezier((-0.86, 0.42), (-0.78, 0.12), (-0.7, 0.0), 8)[1:]
                + bezier((-0.7, 0.0), (-0.78, -0.12), (-0.86, -0.42), 8)[1:]
                + bezier((-0.86, -0.42), (-0.62, -0.16), (-0.4, -0.1), 12)[1:])
    tail = sd_polygon(tail_pts) - 0.02
    # dorsal fin swept back
    dorsal_pts = (bezier((0.26, 0.3), (0.12, 0.6), (-0.24, 0.64), 14)
                  + bezier((-0.24, 0.64), (-0.16, 0.46), (-0.36, 0.24), 12)[1:])
    dorsal = sd_polygon(dorsal_pts) - 0.02
    ventral_pts = (bezier((0.06, -0.36), (-0.04, -0.56), (-0.28, -0.6), 12)
                   + bezier((-0.28, -0.6), (-0.2, -0.46), (-0.26, -0.3), 10)[1:])
    ventral = sd_polygon(ventral_pts) - 0.018
    return body, tail, dorsal, ventral


def fish(kind):
    pal = F.BODY_PAL[kind]
    fin_pal = Pal(mix(pal.dark, pal.deep, 0.3), mix(pal.mid, pal.dark, 0.25), pal.mid, deep=pal.deep, rim=pal.light)
    if kind == 'pineapple':
        fin_pal = F.LEAF
    if kind == 'cucumber':
        fin_pal = Pal('#2F8F33', '#6CCB4F', '#C7F59A', deep='#145A1F')
    c = Canvas()
    body, tail, dorsal, ventral = _fish_shapes()
    for fd in (tail, dorsal, ventral):
        n = dome_normals(fd, 0.08, 0.8)
        ang = np.arctan2(G.Y, G.X + 0.2)
        ribs = np.sin(ang * 26.0)
        n = perturb(n, ribs * 0.002, 1.0)
        col = shade(n, fin_pal, wrap=0.5, spec=0.55, spec_pow=30, rim=0.35)
        col = col * (0.92 + 0.1 * ribs[..., None])
        c.over(col, cov(fd) * 0.97)
    # body
    tmp = Canvas()
    n = dome_normals(body, 0.34, 1.0)
    bump = G.zeros()
    if kind == 'pineapple':
        s = 0.19
        p = (G.X + G.Y) * 0.7071 / s
        q = (G.X - G.Y) * 0.7071 / s
        fp = p - np.floor(p) - 0.5
        fq = q - np.floor(q) - 0.5
        bump = smoothstep(0.5, 0.2, np.maximum(np.abs(fp), np.abs(fq)))
    elif kind == 'cucumber':
        u = G.X / 0.12
        v = G.Y / 0.1
        ju = u - np.floor(u) - 0.5
        jv = v - np.floor(v) - 0.5
        bump = smoothstep(0.3, 0.05, np.hypot(ju, jv)) * 0.6
    elif kind == 'grapes':
        u = G.X / 0.2
        v = G.Y / 0.18
        odd = (np.floor(v) % 2) * 0.5
        ju = (u + odd) - np.floor(u + odd) - 0.5
        jv = v - np.floor(v) - 0.5
        bump = sat(1.0 - np.hypot(ju, jv) * 2.0) ** 0.5
    elif kind == 'orange':
        bump = fbm(48, 9, 2) * 0.5
    n = perturb(n, bump * 0.012, 1.0)
    col = shade(n, pal if kind != 'orange' else F.ORANGE_RIND, wrap=0.5, spec=0.85, spec_pow=52, rim=0.55)
    # jelly: lighter translucent core
    core = smoothstep(0.0, -0.3, body)
    col = mix(col, mix(col, pal.light[None, None, :], 0.5), (core * 0.35)[..., None])
    if kind == 'pineapple':
        col = mix(col, hexc('#A34D00')[None, None, :], (smoothstep(0.3, 0.5, 1 - bump) * 0.35)[..., None])
    if kind == 'cucumber':
        col = mix(col, hexc('#E9FFD0')[None, None, :], (smoothstep(0.5, 0.58, bump) * 0.5)[..., None])
    tmp.over(col, cov(body))
    # belly highlight band
    belly = sd_ellipse(0.12, -0.22, 0.38, 0.12)
    tmp.over(mix(pal.light, WHITE, 0.5), smoothstep(0.03, -0.05, belly) * cov(body) * 0.35)
    # gill arc
    gill = np.abs(np.hypot((G.X - 0.02) / 0.9, G.Y) - 0.3)
    gill_mask = smoothstep(0.018, 0.004, gill) * (G.X > 0.1) * smoothstep(0.25, 0.1, np.abs(G.Y))
    tmp.darken(gill_mask * cov(body) * 0.35)
    # pectoral fin
    pf = sd_ellipse(0.0, -0.12, 0.14, 0.07, math.radians(-25))
    pcol = shade(dome_normals(pf, 0.05, 1.0), fin_pal, spec=0.5, spec_pow=26)
    tmp.over(pcol, cov(pf) * 0.95)
    # accents
    if kind == 'blueberry':
        star = sd_star(-0.14, 0.14, 0.12, 0.062, 5, math.radians(94), round_k=0.01)
        tmp.over(shade(dome_normals(star, 0.04, -0.8), F.CALYX, spec=0.2), cov(star))
    if kind == 'orange':
        # slice pattern on the flank
        u = (G.X + 0.18) / 0.2
        v = (G.Y - 0.05) / 0.2
        rr = np.hypot(u, v)
        th = np.arctan2(v, u)
        seg = (np.abs(((th + math.pi) % (2 * math.pi / 7)) - math.pi / 7) * rr) < 0.06
        disc = cov((rr - 1.0) * 0.2)
        tmp.over(F.PITH.mid, disc * 0.95)
        flesh = cov((rr - 0.84) * 0.2) * (~seg)
        tmp.over(F.ORANGE_FLESH.mid * 1.05, flesh)
    # eye
    ex, ey = 0.36, 0.1
    tmp.over(hexc('#FFFFFF'), cov(sd_circle(ex, ey, 0.125)))
    tmp.darken(smoothstep(0.1, 0.125, np.hypot(G.X - ex, G.Y - ey)) * cov(sd_circle(ex, ey, 0.125)) * 0.3)
    tmp.over(hexc('#1B0E24'), cov(sd_circle(ex + 0.03, ey - 0.005, 0.078)))
    tmp.over(WHITE, cov(sd_circle(ex + 0.005, ey + 0.035, 0.03)))
    tmp.over(WHITE, cov(sd_circle(ex + 0.06, ey - 0.035, 0.013)))
    # mouth
    mouth = np.abs(np.hypot(G.X - 0.5, G.Y + 0.02) - 0.1)
    mm = smoothstep(0.016, 0.006, mouth) * (G.Y < -0.05) * (G.X > 0.44)
    tmp.over(hexc('#3A0E1E'), mm * cov(body))
    # blush
    tmp.over(hexc('#FF7AA8'), smoothstep(0.08, 0.0, np.hypot(G.X - 0.3, G.Y + 0.14) - 0.02) * 0.4 * cov(body))
    # gloss
    tmp.over(WHITE, gloss_spot(0.02, 0.24, 0.2, 0.06, math.radians(8), body, 0.05, strength=0.85))
    tmp.over(WHITE, gloss_spot(0.44, 0.3, 0.05, 0.025, math.radians(-30), body, 0.04, strength=0.7))
    c.cast_shadow(tmp.a, 0.02, -0.03, 0.025, 0.35)
    tmp.under(c)
    c = tmp
    # decorations on top
    if kind == 'apple':
        F.stem_layer(c, bezier((0.22, 0.34), (0.24, 0.46), (0.3, 0.56), 10), 0.034, 0.026)
        F.leaf_layer(c, 0.28, 0.5, 0.3, 0.16, math.radians(20), bend=0.08)
    if kind == 'pineapple':
        for a_, l_ in ((100, 0.3), (70, 0.26), (130, 0.24)):
            F.leaf_layer(c, 0.2, 0.34, l_, 0.1, math.radians(a_), bend=0.03, pal=F.LEAF)
    if kind == 'grapes':
        F.stem_layer(c, bezier((0.22, 0.36), (0.24, 0.48), (0.18, 0.56), 10), 0.03, 0.022)
    if kind == 'blueberry':
        F.leaf_layer(c, 0.24, 0.36, 0.26, 0.13, math.radians(60), bend=0.06)
    return c


# ------------------------------------------------------------------ target

GOLD = Pal('#9A5A06', '#F2B51E', '#FFF1A6', deep='#5E3200', rim='#FFF6C8', outline='#4A2800')


def sparkle(c, cx, cy, r, alpha=1.0, ang=0.0):
    x, y = rot(G.X - cx, G.Y - cy, -ang)
    ax, ay = np.abs(x) / r, np.abs(y) / r
    star = sat(1.0 - (np.sqrt(ax) + np.sqrt(ay)))
    glow = np.exp(-(np.hypot(x, y) / (r * 0.35)) ** 2)
    c.over(WHITE, sat(star * 3.0 + glow * 0.6) * alpha)


def target(fruit_fn, pal):
    c = Canvas()
    # soft golden glow
    r = np.hypot(G.X, G.Y)
    c.over(hexc('#FFD54A'), smoothstep(0.92, 0.2, r) * 0.55)
    c.over(hexc('#FFF4C2'), smoothstep(0.6, 0.0, r) * 0.35)
    # rays
    th = np.arctan2(G.Y, G.X)
    rays = (0.5 + 0.5 * np.cos(th * 12)) ** 3 * smoothstep(0.95, 0.35, r) * smoothstep(0.1, 0.4, r)
    c.over(hexc('#FFFFFF'), rays * 0.22)
    # gold ring
    ring = np.abs(r - 0.84) - 0.06
    rn = dome_normals(ring, 0.05, 1.0)
    rcol = shade(rn, GOLD, wrap=0.4, spec=1.0, spec_pow=40, rim=0.4)
    c.over(rcol, cov(ring))
    # fruit
    fruit = F_with_outline(fruit_fn(), pal).transformed(0.8, 0.0, 0.0)
    fruit.under(c)
    c = fruit
    sparkle(c, 0.62, 0.62, 0.16, 0.95, math.radians(10))
    sparkle(c, -0.66, -0.54, 0.1, 0.8, math.radians(-8))
    return c


def F_with_outline(canvas, pal):
    return with_outline_and_shadow(canvas, pal.outline, outline_w=0.024, shadow=0.3)


# ------------------------------------------------------------------ locked (ice)

ICE = Pal('#5FA8D8', '#A8DDF7', '#FFFFFF', deep='#2F6FA0', rim='#E8FBFF', outline='#1E4E78')


def locked(fruit_fn, pal):
    c = F_with_outline(fruit_fn(), pal).transformed(0.76, 0.0, -0.02)
    cube = sd_box(0.0, 0.0, 0.82, 0.82, 0.2)
    n = dome_normals(cube, 0.16, 1.0)
    frost = fbm(8, 55, 4)
    n = perturb(n, frost * 0.006, 1.0)
    col = shade(n, ICE, wrap=0.5, spec=1.0, spec_pow=30, rim=0.6)
    body_a = cov(cube)
    inner = smoothstep(-0.02, -0.18, cube)
    # translucent centre, frosty rim
    alpha = body_a * (0.22 + 0.5 * (1 - inner) + 0.12 * frost)
    ice = Canvas()
    ice.over(col, alpha)
    # cracks
    rng = np.random.default_rng(3)
    for _ in range(3):
        x0, y0 = rng.uniform(-0.5, 0.5, 2)
        pts = [(x0, y0)]
        a = rng.uniform(0, 2 * math.pi)
        for k in range(5):
            a += rng.uniform(-0.8, 0.8)
            x0 += math.cos(a) * 0.1
            y0 += math.sin(a) * 0.1
            pts.append((x0, y0))
        cr = sd_polyline(pts, 0.006, 0.002)
        ice.over(WHITE, cov(cr) * inner * 0.7)
    # glossy streaks
    s1 = sd_box(-0.3, 0.3, 0.07, 0.6, 0.06, math.radians(-40))
    ice.over(WHITE, smoothstep(0.03, -0.03, s1) * inner * 0.35)
    ice.over(WHITE, gloss_spot(-0.52, 0.55, 0.14, 0.05, math.radians(40), cube, 0.04, strength=0.9))
    ice.under(c)
    return ice


# ------------------------------------------------------------------ colour bomb

BOMB = Pal('#22102C', '#4A1D5E', '#9A5AB8', deep='#0C0512', rim='#D79CFF', outline='#12061A')
SPRINKLE_COLS = ['#FF3B4A', '#FF9A1A', '#FFE03A', '#4CD94C', '#3F7BFF', '#B54CFF', '#FF6FC8', '#FFFFFF']


def colorbomb():
    c = Canvas()
    R = 0.76
    d = sd_circle(0.0, 0.0, R)
    n = sphere_normals(0.0, 0.0, R * 1.01)
    col = shade(n, BOMB, wrap=0.35, spec=0.9, spec_pow=60, rim=0.9)
    # rainbow rim
    th = np.arctan2(G.Y, G.X)
    hue = (th / (2 * math.pi) + 0.5)
    rainbow = np.stack([sat(np.abs(hue * 6 - 3) - 1), sat(2 - np.abs(hue * 6 - 2)), sat(2 - np.abs(hue * 6 - 4))], -1)
    fres = (1 - sat(n[2])) ** 3
    col = col + rainbow * (fres * 0.55)[..., None]
    c.over(col, cov(d))
    # sprinkles distributed on the visible hemisphere
    rng = np.random.default_rng(12)
    placed = []
    tries = 0
    while len(placed) < 44 and tries < 4000:
        tries += 1
        v = rng.normal(size=3)
        v /= np.linalg.norm(v)
        if v[2] < 0.2:
            continue
        p = v[:2] * R * 0.97
        if any((p[0] - q[0]) ** 2 + (p[1] - q[1]) ** 2 < 0.026 for q in placed):
            continue
        placed.append(p)
        # random tangent direction, foreshortened by the surface normal
        t = rng.normal(size=3)
        t -= v * np.dot(t, v)
        t /= np.linalg.norm(t)
        half = 0.066
        a0 = p - t[:2] * half
        a1 = p + t[:2] * half
        sd = sd_segment(a0[0], a0[1], a1[0], a1[1], 0.031 * (0.55 + 0.45 * v[2]))
        sn = dome_normals(sd, 0.024, 1.0)
        pal = Pal(hexc(SPRINKLE_COLS[len(placed) % len(SPRINKLE_COLS)]) * 0.62,
                  hexc(SPRINKLE_COLS[len(placed) % len(SPRINKLE_COLS)]),
                  mix(hexc(SPRINKLE_COLS[len(placed) % len(SPRINKLE_COLS)]), WHITE, 0.55))
        scol = shade(sn, pal, wrap=0.4, spec=0.9, spec_pow=40, rim=0.2)
        # darker toward the limb
        scol = scol * (0.55 + 0.45 * v[2])
        c.cast_shadow(cov(sd), 0.008, -0.012, 0.008, 0.45)
        c.over(scol, cov(sd))
    c.over(WHITE, gloss_spot(-0.32, 0.38, 0.26, 0.12, math.radians(40), d, 0.06, strength=0.55))
    c.over(WHITE, gloss_spot(-0.4, 0.46, 0.09, 0.04, math.radians(40), d, 0.05, strength=0.9))
    sparkle(c, 0.5, 0.52, 0.2, 1.0, math.radians(12))
    sparkle(c, -0.5, -0.48, 0.11, 0.8)
    return c
