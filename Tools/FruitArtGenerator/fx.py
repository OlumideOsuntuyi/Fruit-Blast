"""
Fruit Blast art generator - VFX / UI effect sprites.

White sprites are meant to be tinted at runtime through vertex colour. The fruit
debris bits and the leaf are pre-coloured (draw them with a white vertex colour).
Every sprite is designed for the premultiplied "additive-in-alpha" particle shader:
the same texture can be drawn alpha-blended or additive with no material switch.
"""
import math
import numpy as np
from fxcore import *  # noqa
import fxcore as C
import fruits as F
from fruits import WHITE

SS = 4


def _sq(size):
    use_grid(size * SS)
    return Canvas()


def _out(canvas):
    return downsample(canvas, SS)


def radial():
    return np.hypot(G.X, G.Y)


# ------------------------------------------------------------------ glows

def glow():
    c = _sq(128)
    r = radial()
    a = np.exp(-(r / 0.5) ** 2 * 2.2) * smoothstep(1.0, 0.8, r)
    c.over(WHITE, a)
    return _out(c)


def glow_core():
    c = _sq(128)
    r = radial()
    a = np.maximum(np.exp(-(r / 0.14) ** 2), np.exp(-(r / 0.55) ** 2 * 2.0) * 0.55) * smoothstep(1.0, 0.8, r)
    c.over(WHITE, a)
    return _out(c)


def circle():
    c = _sq(64)
    c.over(WHITE, cov(sd_circle(0, 0, 0.82), soft=2.5))
    return _out(c)


def dot():
    c = _sq(32)
    r = radial()
    c.over(WHITE, smoothstep(0.9, 0.2, r))
    return _out(c)


# ------------------------------------------------------------------ sparkles / stars

def spark():
    c = _sq(128)
    x, y = np.abs(G.X), np.abs(G.Y)
    ray_h = np.exp(-(y / (0.035 + 0.03 * (1 - x))) ** 2) * sat(1 - x) ** 1.5
    ray_v = np.exp(-(x / (0.035 + 0.03 * (1 - y))) ** 2) * sat(1 - y) ** 1.5
    dx, dy = rot(G.X, G.Y, math.pi / 4)
    dx, dy = np.abs(dx), np.abs(dy)
    diag = (np.exp(-(dy / 0.03) ** 2) * sat(1 - dx / 0.55) ** 2 + np.exp(-(dx / 0.03) ** 2) * sat(1 - dy / 0.55) ** 2) * 0.55
    core = np.exp(-(radial() / 0.16) ** 2)
    halo = np.exp(-(radial() / 0.4) ** 2) * 0.35
    c.over(WHITE, sat(ray_h + ray_v + diag + core + halo))
    return _out(c)


def twinkle():
    c = _sq(64)
    x, y = np.abs(G.X), np.abs(G.Y)
    star = sat(1.0 - (np.sqrt(x) + np.sqrt(y)) * 1.05)
    core = np.exp(-(radial() / 0.22) ** 2)
    c.over(WHITE, sat(star * 3.0 + core * 0.8))
    return _out(c)


def star5():
    c = _sq(128)
    d = sd_star(0, -0.02, 0.8, 0.36, 5, math.pi / 2, round_k=0.06)
    # soft outer glow, faded out before the tile edge
    c.over(WHITE, np.exp(-sat(d / 0.2) ** 2 * 3.0) * 0.35 * (d > 0) * smoothstep(1.0, 0.88, radial()))
    n = dome_normals(d, 0.35, 1.0)
    pal = Pal('#B8B8B8', '#E6E6E6', '#FFFFFF', deep='#9A9A9A', rim='#FFFFFF')
    c.over(shade(n, pal, wrap=0.6, spec=0.5, spec_pow=20, rim=0.2), cov(d))
    return _out(c)


def heart():
    c = _sq(64)
    pts = []
    for t in np.linspace(0, 2 * math.pi, 160, endpoint=False):
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((x / 19.0, y / 19.0 + 0.08))
    d = sd_polygon(pts)
    n = dome_normals(d, 0.35, 1.0)
    pal = Pal('#BDBDBD', '#E8E8E8', '#FFFFFF', deep='#A0A0A0')
    c.over(shade(n, pal, wrap=0.6, spec=0.6, spec_pow=24), cov(d))
    return _out(c)


# ------------------------------------------------------------------ rings / shockwaves

def ring():
    c = _sq(128)
    r = radial()
    a = np.exp(-((r - 0.78) / 0.045) ** 2) + np.exp(-((r - 0.78) / 0.12) ** 2) * 0.35
    # the glow must reach zero inside the tile, or big additive rings show a square edge
    c.over(WHITE, sat(a) * smoothstep(1.0, 0.9, r))
    return _out(c)


def ring_soft():
    c = _sq(128)
    r = radial()
    a = np.exp(-((r - 0.72) / 0.16) ** 2) * smoothstep(1.0, 0.86, r)
    a = a + smoothstep(0.75, 0.0, r) * 0.12
    c.over(WHITE, sat(a))
    return _out(c)


# ------------------------------------------------------------------ juice

def droplet():
    """Teardrop pointing along +x (the direction of travel), tail toward -x."""
    c = _sq(64)
    head = sd_circle(0.28, 0.0, 0.46)
    tail = sd_polygon([(0.3, 0.44), (-0.86, 0.0), (0.3, -0.44)])
    d = smin(head, tail, 0.18)
    n = dome_normals(d, 0.3, 1.0)
    pal = Pal('#9E9E9E', '#D9D9D9', '#FFFFFF', deep='#7A7A7A', rim='#FFFFFF')
    c.over(shade(n, pal, wrap=0.5, spec=0.0, rim=0.25), cov(d))
    c.over(WHITE, gloss_spot(0.36, 0.18, 0.14, 0.07, 0.4, d, 0.03, strength=0.9))
    return _out(c)


def splash():
    c = _sq(128)
    rng = np.random.default_rng(4)
    d = sd_circle(0, 0, 0.4)
    for i in range(7):
        a = i / 7 * 2 * math.pi + rng.uniform(-0.35, 0.35)
        ln = rng.uniform(0.42, 0.7)
        w = rng.uniform(0.1, 0.18)
        d = smin(d, sd_segment(0, 0, math.cos(a) * ln, math.sin(a) * ln, w * 0.5), 0.16)
        d = smin(d, sd_circle(math.cos(a) * (ln + 0.04), math.sin(a) * (ln + 0.04), w * 0.62), 0.06)
    for i in range(6):
        a = rng.uniform(0, 2 * math.pi)
        rr = rng.uniform(0.74, 0.88)
        d = np.minimum(d, sd_circle(math.cos(a) * rr, math.sin(a) * rr, rng.uniform(0.035, 0.07)))
    wob = fbm(6, 8, 3)
    d = d + (wob - 0.5) * 0.08
    n = dome_normals(d, 0.12, 1.0)
    pal = Pal('#A6A6A6', '#DCDCDC', '#FFFFFF', deep='#888888', rim='#FFFFFF')
    col = shade(n, pal, wrap=0.6, spec=0.0, rim=0.2)
    c.over(col, cov(d) * 0.95)
    c.over(WHITE, gloss_spot(-0.12, 0.14, 0.14, 0.06, 0.6, d, 0.04, strength=0.6))
    return _out(c)


def bubble():
    c = _sq(64)
    r = radial()
    a = smoothstep(0.62, 0.86, r) * smoothstep(0.92, 0.86, r) * 0.9 + smoothstep(0.86, 0.2, r) * 0.12
    c.over(WHITE, a)
    c.over(WHITE, gloss_spot(-0.34, 0.36, 0.2, 0.1, 0.75, sd_circle(0, 0, 0.9), 0.02, strength=0.95))
    c.over(WHITE, cov(sd_circle(0.38, -0.36, 0.07)) * 0.7)
    return _out(c)


# ------------------------------------------------------------------ smoke / flash / rays / burst

def smoke():
    c = _sq(128)
    rng = np.random.default_rng(9)
    d = sd_circle(0, 0, 0.4)
    for i in range(8):
        a = i / 8 * 2 * math.pi + rng.uniform(-0.3, 0.3)
        rr = rng.uniform(0.32, 0.42)
        d = smin(d, sd_circle(math.cos(a) * 0.38, math.sin(a) * 0.38, rr), 0.15)
    n = dome_normals(d, 0.5, 1.0)
    pal = Pal('#8C8C8C', '#CFCFCF', '#FFFFFF', deep='#6E6E6E', rim='#FFFFFF')
    col = shade(n, pal, wrap=0.8, spec=0.0, rim=0.1)
    noise = fbm(5, 14, 4)
    a = smoothstep(0.08, -0.25, d) * (0.65 + 0.35 * noise)
    c.over(col, a)
    return _out(c)


def flash():
    c = _sq(256)
    r = radial()
    th = np.arctan2(G.Y, G.X)
    rng = np.random.default_rng(21)
    rays = G.zeros()
    for i in range(28):
        a = rng.uniform(0, 2 * math.pi)
        ln = rng.uniform(0.45, 0.98)
        w = rng.uniform(0.01, 0.035)
        dth = np.abs(np.arctan2(np.sin(th - a), np.cos(th - a)))
        rays = np.maximum(rays, np.exp(-(dth * r / w) ** 2) * sat(1 - r / ln))
    core = np.exp(-(r / 0.18) ** 2)
    halo = np.exp(-(r / 0.5) ** 2) * 0.45
    c.over(WHITE, sat(rays * 0.9 + core + halo) * smoothstep(1.0, 0.9, r))
    return _out(c)


def rays():
    c = _sq(256)
    r = radial()
    th = np.arctan2(G.Y, G.X)
    k = 12
    wedge = (0.5 + 0.5 * np.cos(th * k)) ** 2.2
    a = wedge * smoothstep(1.0, 0.25, r) * smoothstep(0.0, 0.12, r)
    a = a + smoothstep(0.35, 0.0, r) * 0.45
    c.over(WHITE, sat(a))
    return _out(c)


def burst():
    """Comic-style spiky burst used behind combo words."""
    c = _sq(256)
    rng = np.random.default_rng(6)
    pts = []
    n = 16
    for i in range(n * 2):
        a = i / (n * 2) * 2 * math.pi
        rr = (0.92 if i % 2 == 0 else 0.62) * rng.uniform(0.9, 1.04)
        pts.append((math.cos(a) * rr, math.sin(a) * rr * 0.8))
    d = sd_polygon(pts) + 0.02
    n_ = dome_normals(d, 0.2, 1.0)
    pal = Pal('#BFBFBF', '#EBEBEB', '#FFFFFF', deep='#A5A5A5', rim='#FFFFFF')
    c.over(shade(n_, pal, wrap=0.7, spec=0.35, spec_pow=18), cov(d))
    return _out(c)


def swirl():
    c = _sq(128)
    r = radial()
    th = np.arctan2(G.Y, G.X)
    arms = 0.5 + 0.5 * np.cos(3 * th + r * 9.0)
    a = arms ** 2 * smoothstep(1.0, 0.3, r) * smoothstep(0.0, 0.15, r)
    c.over(WHITE, sat(a))
    return _out(c)


def shine():
    """Diagonal soft band for UI shine sweeps."""
    c = _sq(128)
    x, y = rot(G.X, G.Y, math.radians(-25))
    a = np.exp(-(x / 0.22) ** 2) * 0.9 + np.exp(-((x + 0.36) / 0.06) ** 2) * 0.55
    c.over(WHITE, sat(a))
    return _out(c)


def confetti():
    c = _sq(32)
    d = sd_box(0, 0, 0.8, 0.46, 0.12)
    c.over(WHITE, cov(d))
    return _out(c)


# ------------------------------------------------------------------ beams (non-square)

def _strip(w, h, fn):
    ws, hs = w * SS, h * SS
    xs = ((np.arange(ws, dtype=F32) + 0.5) / ws) * 2 - 1
    ys = ((np.arange(hs, dtype=F32) + 0.5) / hs) * 2 - 1
    X, Y = np.meshgrid(xs, -ys)
    a = fn(X, Y).astype(F32)
    prgb = np.dstack([a, a, a]).reshape(h, SS, w, SS, 3).mean(axis=(1, 3))
    aa = a.reshape(h, SS, w, SS).mean(axis=(1, 3))
    return prgb, aa


def beam():
    """Horizontal energy beam, stretched between two points at runtime."""
    def f(X, Y):
        core = np.exp(-(Y / 0.1) ** 2)
        glow = np.exp(-(Y / 0.42) ** 2) * 0.55
        ends = smoothstep(1.0, 0.8, np.abs(X))
        return sat(core + glow) * ends
    return _strip(256, 64, f)


def bolt():
    """Jagged electric line, tileable along x."""
    rng = np.random.default_rng(31)
    pts = np.cumsum(rng.normal(0, 0.28, 17))
    pts -= np.linspace(pts[0], pts[-1], 17)
    pts = pts / max(1e-3, np.abs(pts).max()) * 0.5

    def f(X, Y):
        t = (X + 1) * 0.5 * 16
        i = np.clip(np.floor(t).astype(int), 0, 15)
        fr = t - i
        yline = pts[i] * (1 - fr) + pts[i + 1] * fr
        d = np.abs(Y - yline)
        core = np.exp(-(d / 0.07) ** 2)
        glow = np.exp(-(d / 0.35) ** 2) * 0.5
        return sat(core + glow) * smoothstep(1.0, 0.8, np.abs(Y))
    return _strip(256, 64, f)


def beam_head():
    """Comet head moving along +x with a tail toward -x."""
    c = _sq(128)
    x, y = G.X, G.Y
    head = np.exp(-(np.hypot((x - 0.45) / 0.3, y / 0.3)) ** 2 * 2.0)
    tail = np.exp(-(y / (0.05 + 0.2 * sat((x + 1) / 1.45))) ** 2) * sat((x + 1.0) / 1.45) ** 1.6 * (x < 0.5)
    core = np.exp(-(np.hypot((x - 0.45) / 0.12, y / 0.12)) ** 2)
    c.over(WHITE, sat(head * 0.8 + tail * 0.7 + core))
    return _out(c)


# ------------------------------------------------------------------ fruit bits (pre-coloured)

def _finish_bit(c, outline):
    c = with_outline_and_shadow(c, outline, outline_w=0.05, shadow=0.0)
    return _out(c)


def bit_apple():
    c = _sq(64)
    # wedge: red skin arc on the outside, cream flesh, two seeds
    d = sd_polygon([(-0.7, -0.4)] + [(math.cos(a) * 0.8, math.sin(a) * 0.8 - 0.3)
                                     for a in np.linspace(math.radians(20), math.radians(160), 20)] + [(0.7, -0.4)])
    d = np.maximum(d, -(G.Y + 0.45))
    skin = np.hypot(G.X, G.Y + 0.3) > 0.66
    n = dome_normals(d, 0.2, 1.0)
    flesh = shade(n, Pal('#E8D39A', '#FFF3CF', '#FFFFFF', deep='#C9B070'), wrap=0.6, spec=0.3)
    red = shade(n, F.RED, wrap=0.5, spec=0.6)
    col = np.where(skin[..., None], red, flesh)
    c.over(col, cov(d))
    for sx in (-0.14, 0.14):
        sd = sd_ellipse(sx, -0.02, 0.07, 0.13, sx * 2)
        c.over(hexc('#4A2610'), cov(sd))
    return _finish_bit(c, F.RED.outline)


def bit_orange():
    c = _sq(64)
    d = sd_polygon([(0.0, -0.75)] + [(math.cos(a) * 0.78, math.sin(a) * 0.78 - 0.1)
                                     for a in np.linspace(math.radians(30), math.radians(150), 24)])
    n = dome_normals(d - 0.03, 0.3, 1.0)
    ves = fbm(10, 3, 2)
    n = perturb(n, ves * 0.02, 1.0)
    col = shade(n, F.ORANGE_FLESH, wrap=0.5, spec=0.6, spec_pow=40)
    c.over(col, cov(d))
    return _finish_bit(c, F.ORANGE_RIND.outline)


def bit_blueberry():
    c = _sq(64)
    d = sd_circle(0, 0, 0.72)
    c.over(shade(sphere_normals(0, 0, 0.74), F.BLUE, spec=0.8, spec_pow=40), cov(d))
    star = sd_star(0.0, 0.22, 0.26, 0.12, 5, math.pi / 2)
    c.over(F.CALYX.dark, cov(star))
    return _finish_bit(c, F.BLUE.outline)


def bit_grape():
    c = _sq(64)
    d = sd_ellipse(0, 0, 0.66, 0.74)
    c.over(shade(sphere_normals(0, 0, 0.68, 0.76), F.PURPLE, spec=0.9, spec_pow=50), cov(d))
    c.over(WHITE, gloss_spot(-0.24, 0.3, 0.16, 0.08, 0.8, d, 0.05, strength=0.9))
    return _finish_bit(c, F.PURPLE.outline)


def bit_pineapple():
    c = _sq(64)
    d = sd_box(0, 0, 0.62, 0.55, 0.14, math.radians(12))
    n = dome_normals(d, 0.3, 1.0)
    col = shade(n, Pal('#E0A020', '#FFD85A', '#FFF6C0', deep='#B07000'), wrap=0.5, spec=0.6)
    fib = fbm(3, 5, 3, aspect=6)
    col = col * (0.9 + 0.15 * fib[..., None])
    c.over(col, cov(d))
    return _finish_bit(c, F.YELLOW.outline)


def bit_cucumber():
    c = _sq(64)
    d = sd_ellipse(0, 0, 0.78, 0.66)
    c.over(shade(dome_normals(d, 0.3, 1.0), F.GREEN, spec=0.5), cov(d))
    inner = sd_ellipse(0, 0, 0.6, 0.5)
    c.over(shade(dome_normals(inner, 0.25, 1.0), Pal('#B8E07A', '#E8FFC0', '#FFFFFF', deep='#8CB858'), spec=0.4), cov(inner))
    for i in range(6):
        a = i / 6 * 2 * math.pi
        sd = sd_ellipse(math.cos(a) * 0.26, math.sin(a) * 0.2, 0.06, 0.1, a)
        c.over(hexc('#F6FFE0'), cov(sd) * 0.9)
    return _finish_bit(c, F.GREEN.outline)


def leaf():
    c = _sq(64)
    F.leaf_layer(c, -0.72, -0.1, 1.44, 0.72, math.radians(12), bend=0.1, shadow=False)
    return _finish_bit(c, F.LEAF.outline)


def chunk():
    """Generic tintable debris chunk."""
    c = _sq(64)
    d = sd_polygon([(-0.7, -0.3), (-0.3, 0.62), (0.5, 0.58), (0.74, -0.1), (0.2, -0.66), (-0.4, -0.6)]) - 0.08
    n = dome_normals(d, 0.3, 1.0)
    pal = Pal('#9E9E9E', '#D6D6D6', '#FFFFFF', deep='#777777')
    c.over(shade(n, pal, wrap=0.5, spec=0.5, spec_pow=24), cov(d))
    return _out(c)


def seed():
    c = _sq(32)
    d = sd_ellipse(0, 0, 0.42, 0.7, 0.3)
    c.over(shade(dome_normals(d, 0.25, 1.0), Pal('#2A1406', '#5A3216', '#9A6A3A'), spec=0.7), cov(d))
    return _out(c)


REGISTRY = [
    ('flash', flash), ('rays', rays), ('burst', burst),
    ('beam', beam), ('bolt', bolt),
    ('beam_head', beam_head), ('swirl', swirl), ('glow', glow), ('glow_core', glow_core),
    ('spark', spark), ('star', star5), ('ring', ring), ('ring_soft', ring_soft),
    ('smoke', smoke), ('splash', splash), ('shine', shine),
    ('droplet', droplet), ('bubble', bubble), ('circle', circle), ('twinkle', twinkle),
    ('heart', heart), ('chunk', chunk), ('leaf', leaf),
    ('bit_blueberry', bit_blueberry), ('bit_cucumber', bit_cucumber), ('bit_orange', bit_orange),
    ('bit_grape', bit_grape), ('bit_apple', bit_apple), ('bit_pineapple', bit_pineapple),
    ('confetti', confetti), ('dot', dot), ('seed', seed),
]
