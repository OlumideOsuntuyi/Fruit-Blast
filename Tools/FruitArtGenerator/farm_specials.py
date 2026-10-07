"""
Fruit Blast art generator - the farm specials (Fruit Stand look).

They replace the candy-shop specials with things from a fruit farm, keeping the same sprite
names and atlas cells so no game code changes:

  stripeH / stripeV  stitched fruit: a seam sewn across the fruit (it unzips the row / column)
  bomb               jam jar: the fruit sealed in a jar of its own jam under a gingham lid
  fish               bee: a bee striped in the fruit's colours (flies to the goal)
  colorbomb          harvest basket: a woven basket heaped with every fruit

Specials stay glossy - they are sugary and wet - while the rest of the interface is printed.
"""
import math

import numpy as np

from fxcore import *  # noqa
import fruits as F
from fruits import WHITE, Pal

INK = hexc('#2B1D12')
THREAD = hexc('#FFF8EC')
TWINE = Pal('#6E5030', '#A9824A', '#D9B886', deep='#4A3218', rim='#EAD3A8', outline='#3A2612')
GLASS = Pal('#9CC9D8', '#D8F0F6', '#FFFFFF', deep='#5E93A8', rim='#FFFFFF', outline='#2E5566')
WICKER = Pal('#7A4A1E', '#B8793A', '#E8B870', deep='#4A2A10', rim='#F4D39A', outline='#3A200C')


# ------------------------------------------------------------------ stitched fruit (line)

def seam_mod(direction, pal, stitches=7, groove=0.045, span=0.78):
    """A seam sewn across the fruit: a pressed groove with white running stitches over it."""
    groove_col = mix(pal.dark, pal.deep, 0.6)

    def mod(col, n, d):
        if direction == 'h':
            v = G.Y - 0.12 * G.X * G.X          # follows the curve of the surface
            u = G.X
        else:
            yy = np.clip(G.Y / 0.95, -0.97, 0.97)
            v = G.X / np.sqrt(1.0 - yy * yy * 0.55)
            u = G.Y
        inside_span = sat((span - np.abs(u)) / G.px + 0.5)
        # the pressed groove, darker with a light lip on one side
        g = sat((groove - np.abs(v)) / G.px + 0.5) * inside_span
        lip = sat((groove + 0.02 - np.abs(v - 0.02)) / G.px + 0.5) * inside_span - g
        out = mix(col, col * 0.5 + groove_col * 0.5, (g * 0.9)[..., None])
        out = mix(out, mix(out, pal.light[None, None, :], 0.5), (sat(lip) * 0.5)[..., None])
        # stitches: short thread bars across the groove, slightly slanted
        spacing = (2 * span) / stitches
        k = np.round(u / spacing - 0.5) + 0.5
        du = u - k * spacing
        slant = du + v * 0.35
        bar = sat((0.022 - np.abs(slant)) / G.px + 0.5) * sat((0.085 - np.abs(v)) / G.px + 0.5) * inside_span
        thread = shade(n, Pal(hexc('#D8CBB4'), THREAD, WHITE), wrap=0.6, spec=0.5, spec_pow=30, rim=0.2)
        out = mix(out, out * 0.55, (sat((0.03 - np.abs(slant - 0.012)) / G.px + 0.5) * sat((0.09 - np.abs(v + 0.012)) / G.px + 0.5) * inside_span * 0.5)[..., None])
        return mix(out, thread, bar[..., None])
    return mod


def stitched(fruit_fn, pal, direction):
    c = fruit_fn(seam_mod(direction, pal))
    # thread tails at both ends of the seam
    for side in (-1, 1):
        if direction == 'h':
            a = (side * 0.78, 0.12 * 0.78 * 0.78 * 0 + 0.0)
            pts = bezier(a, (side * 0.92, -0.08), (side * 0.86, -0.22), 10)
        else:
            a = (0.0, side * 0.78)
            pts = bezier(a, (0.14, side * 0.9), (0.26, side * 0.84), 10)
        tail = sd_polyline(pts, 0.016, 0.01)
        c.over(shade(dome_normals(tail, 0.01, 1.0), Pal(hexc('#CFC2AA'), THREAD, WHITE), spec=0.4), cov(tail))
    return c


# ------------------------------------------------------------------ jam jar (bomb)

def jam_jar(fruit_fn, pal):
    c = Canvas()
    body = sd_box(0.0, -0.1, 0.56, 0.62, 0.2)
    shoulder = sd_box(0.0, 0.46, 0.44, 0.1, 0.06)
    jar = smin(body, shoulder, 0.08)
    inner = jar + 0.05
    # jam: fills the lower two thirds, a glossy wavy surface
    level = 0.12 + 0.03 * np.sin(G.X * 7.0)
    jam_cov = cov(inner) * sat((level - G.Y) / G.px + 0.5)
    jpal = Pal(mix(pal.dark, pal.deep, 0.4), pal.mid, mix(pal.light, WHITE, 0.2), deep=pal.deep, rim=pal.light)
    jn = dome_normals(inner, 0.25, 0.8)
    jcol = shade(jn, jpal, wrap=0.5, spec=0.9, spec_pow=50, rim=0.4)
    seeds = fbm(40, 91, 2)
    jcol = mix(jcol, jpal.deep[None, None, :], (smoothstep(0.62, 0.7, seeds) * 0.5)[..., None])
    c.over(jcol, jam_cov)
    # the fruit, suspended in the jam and seen through the glass
    fruit = with_outline_and_shadow(fruit_fn(), pal.outline, outline_w=0.03, shadow=0.3).transformed(0.5, 0.0, -0.14)
    fruit.clip(cov(inner))
    fruit.under(c)
    c = fruit
    # glass: faint tint, thick rim, streaks
    gn = dome_normals(jar, 0.12, 1.0)
    gcol = shade(gn, GLASS, wrap=0.5, spec=1.0, spec_pow=40, rim=0.7)
    rim = smoothstep(-0.09, 0.0, jar) * cov(jar)
    c.over(gcol, cov(jar) * 0.16 + rim * 0.55)
    c.over(WHITE, smoothstep(0.03, -0.03, sd_box(-0.38, 0.0, 0.035, 0.36, 0.03, math.radians(-4))) * cov(inner) * 0.32)
    c.over(WHITE, gloss_spot(0.34, 0.26, 0.03, 0.09, math.radians(-6), jar, 0.04, strength=0.45))
    # gingham lid cloth tied with twine
    lid = sd_box(0.0, 0.58, 0.58, 0.14, 0.08)
    frill = lid - 0.03 * (0.5 + 0.5 * np.cos(G.X * 40.0)) * sat((0.5 - G.Y) * 10.0)
    ln = dome_normals(frill, 0.08, 1.0)
    cloth = Pal(mix(pal.dark, pal.mid, 0.5), pal.mid, mix(pal.mid, WHITE, 0.4))
    white = Pal(hexc('#D9D2C6'), hexc('#FBF6EE'), WHITE)
    lcol_w = shade(ln, white, wrap=0.55, spec=0.2, spec_pow=12)
    lcol_c = shade(ln, cloth, wrap=0.55, spec=0.2, spec_pow=12)
    bx = (np.floor(G.X / 0.09) % 2).astype(F32)
    by = (np.floor(G.Y / 0.09) % 2).astype(F32)
    tone = (bx + by) * 0.5
    lcol = mix(lcol_w, lcol_c, (tone * 0.95)[..., None])
    c.cast_shadow(cov(frill), 0.0, -0.03, 0.03, 0.4)
    c.over(lcol, cov(frill))
    band = sd_box(0.0, 0.47, 0.5, 0.03, 0.02)
    c.over(shade(dome_normals(band, 0.02, 1.0), TWINE, spec=0.3), cov(band))
    bow = smin(sd_ellipse(-0.09, 0.47, 0.08, 0.05, math.radians(20)), sd_ellipse(0.09, 0.47, 0.08, 0.05, math.radians(-20)), 0.02)
    c.over(shade(dome_normals(bow, 0.03, 1.0), TWINE, spec=0.3), cov(bow))
    return c


# ------------------------------------------------------------------ bee (search)

def bee(kind):
    pal = F.BODY_PAL[kind]
    c = Canvas()
    body = sd_ellipse(0.02, -0.06, 0.5, 0.4)
    head = sd_circle(0.46, 0.04, 0.24)
    stinger = sd_polygon([(-0.44, 0.04), (-0.66, -0.06), (-0.44, -0.14)]) - 0.01
    # wings behind
    for dx, ang, s in ((-0.08, 40, 1.0), (0.14, 60, 0.85)):
        w = sd_ellipse(dx, 0.4, 0.2 * s, 0.32 * s, math.radians(ang - 90))
        c.over(hexc('#EAF6FF'), cov(w) * 0.75)
        c.over(hexc('#9CC0D8'), smoothstep(0.012, 0.0, np.abs(w)) * 0.9)
        c.over(WHITE, gloss_spot(dx - 0.03, 0.46, 0.05, 0.12, math.radians(ang - 90), w, 0.02, strength=0.5))
    tmp = Canvas()
    n = dome_normals(body, 0.34, 1.0)
    col = shade(n, pal, wrap=0.5, spec=0.85, spec_pow=50, rim=0.5)
    # ink stripes wrapping the body
    v = G.X + 0.08 * G.Y * G.Y
    stripes = (np.abs(((v + 1.0) / 0.22) % 2.0 - 1.0) > 0.55).astype(F32) * (G.X < 0.3)
    stripe_col = shade(n, Pal(hexc('#120A06'), hexc('#3A2A20'), hexc('#6A5A50')), wrap=0.5, spec=0.8, spec_pow=50, rim=0.4)
    col = mix(col, stripe_col, (smoothstep(0.3, 0.7, stripes) * 0.95)[..., None])
    tmp.over(col, cov(body))
    tmp.over(shade(dome_normals(stinger, 0.04, 1.0), Pal(hexc('#120A06'), hexc('#3A2A20'), hexc('#6A5A50')), spec=0.5), cov(stinger))
    hn = dome_normals(head, 0.2, 1.0)
    hcol = shade(hn, Pal(mix(pal.dark, pal.deep, 0.5), pal.dark, pal.mid), wrap=0.5, spec=0.8, spec_pow=50, rim=0.4)
    tmp.over(hcol, cov(head))
    # face
    ex, ey = 0.54, 0.1
    tmp.over(WHITE, cov(sd_circle(ex, ey, 0.085)))
    tmp.over(hexc('#1B0E24'), cov(sd_circle(ex + 0.02, ey - 0.005, 0.055)))
    tmp.over(WHITE, cov(sd_circle(ex + 0.005, ey + 0.025, 0.02)))
    mouth = np.abs(np.hypot(G.X - 0.55, G.Y + 0.02) - 0.07)
    tmp.over(hexc('#3A0E1E'), smoothstep(0.012, 0.004, mouth) * (G.Y < -0.04) * cov(head))
    tmp.over(hexc('#FF7AA8'), smoothstep(0.06, 0.0, np.hypot(G.X - 0.44, G.Y + 0.06) - 0.02) * 0.45 * cov(head))
    # antennae
    for dx in (0.0, 0.1):
        ant = sd_polyline(bezier((0.44 + dx, 0.24), (0.5 + dx, 0.42), (0.62 + dx, 0.5), 10), 0.014, 0.012)
        tmp.over(INK, cov(ant))
        tmp.over(INK, cov(sd_circle(0.62 + dx, 0.5, 0.035)))
    tmp.over(WHITE, gloss_spot(-0.06, 0.16, 0.18, 0.06, math.radians(6), body, 0.05, strength=0.75))
    c.cast_shadow(tmp.a, 0.02, -0.03, 0.025, 0.35)
    tmp.under(c)
    c = tmp
    # a tiny fruit emblem on the back so the colour reads at a glance
    if kind in ('apple', 'grapes', 'blueberry', 'orange', 'pineapple', 'cucumber'):
        badge = sd_circle(-0.08, -0.3, 0.11)
        c.over(shade(dome_normals(badge, 0.06, 1.0), pal, spec=0.8, spec_pow=40, rim=0.4), cov(badge))
        c.over(WHITE, gloss_spot(-0.11, -0.26, 0.04, 0.02, 0.4, badge, 0.02, strength=0.8))
    return c


# ------------------------------------------------------------------ harvest basket (colour special)

def basket():
    c = Canvas()
    # handle arc behind
    handle = np.abs(np.hypot(G.X / 0.72, (G.Y - 0.05) / 0.86) - 1.0) * 0.72 - 0.05
    handle = np.maximum(handle, -(G.Y - 0.1))
    hn = dome_normals(handle, 0.04, 1.0)
    c.over(shade(hn, WICKER, wrap=0.5, spec=0.5, spec_pow=30), cov(handle))
    # heaped fruit, one of each colour
    heap = [('apple', -0.36, 0.2, 0.2), ('orange', 0.34, 0.22, 0.2), ('grapes', 0.02, 0.36, 0.19),
            ('blueberry', -0.12, 0.12, 0.17), ('pineapple', 0.2, 0.08, 0.17), ('cucumber', -0.46, 0.02, 0.15)]
    for kind, x, y, r in heap:
        pal = F.BODY_PAL[kind]
        d = sd_circle(x, y, r)
        n = sphere_normals(x, y, r * 1.02)
        col = shade(n, pal if kind != 'orange' else F.ORANGE_RIND, wrap=0.5, spec=0.9, spec_pow=50, rim=0.5)
        c.cast_shadow(cov(d), 0.01, -0.02, 0.02, 0.35)
        c.over(col, cov(d))
        c.over(WHITE, gloss_spot(x - r * 0.35, y + r * 0.35, r * 0.25, r * 0.12, 0.6, d, 0.02, strength=0.8))
    for x, y, a in ((-0.3, 0.38, 30), (0.4, 0.4, -20)):
        F.leaf_layer(c, x, y, 0.2, 0.1, math.radians(90 + a), bend=0.05)
    # the basket: woven body
    body_pts = [(-0.74, 0.04), (0.74, 0.04), (0.58, -0.66), (-0.58, -0.66)]
    body = sd_polygon(body_pts) - 0.05
    bn = dome_normals(body, 0.2, 0.9)
    u = G.X / 0.13
    v = (G.Y + 0.66) / 0.11
    row = np.floor(v)
    weave = np.sin((u + (row % 2) * 0.5) * math.pi) * 0.5 + 0.5
    bn = perturb(bn, weave * 0.01, 1.0)
    bcol = shade(bn, WICKER, wrap=0.5, spec=0.5, spec_pow=26, rim=0.3)
    bcol = bcol * (0.8 + 0.3 * weave[..., None])
    gap = smoothstep(0.08, 0.0, np.abs(v - np.round(v)))
    bcol = mix(bcol, WICKER.deep[None, None, :], (gap * 0.6)[..., None])
    c.cast_shadow(cov(body), 0.0, -0.04, 0.04, 0.45)
    c.over(bcol, cov(body))
    # rim
    rim = sd_box(0.0, 0.04, 0.78, 0.07, 0.07)
    c.over(shade(dome_normals(rim, 0.06, 1.0), WICKER, spec=0.6, spec_pow=30, rim=0.4), cov(rim))
    # a gingham cloth tucked over the rim
    cloth = sd_polygon([(-0.8, 0.1), (-0.3, 0.12), (-0.5, -0.3), (-0.72, -0.24)]) - 0.02
    cn = dome_normals(cloth, 0.05, 1.0)
    bx = (np.floor(G.X / 0.07) % 2).astype(F32)
    by = (np.floor(G.Y / 0.07) % 2).astype(F32)
    cc = mix(shade(cn, Pal(hexc('#D9D2C6'), hexc('#FBF6EE'), WHITE), spec=0.2), shade(cn, Pal(hexc('#8E1F14'), hexc('#D8412C'), hexc('#F08A7A')), spec=0.2), (((bx + by) * 0.5) * 0.9)[..., None])
    c.over(cc, cov(cloth))
    # a rainbow ribbon so it still reads as "any colour"
    th = np.arctan2(G.Y + 0.3, G.X)
    hue = (G.X * 0.5 + 0.5)
    rainbow = np.stack([sat(np.abs(hue * 6 - 3) - 1), sat(2 - np.abs(hue * 6 - 2)), sat(2 - np.abs(hue * 6 - 4))], -1)
    # woven through the wicker, following the belly of the basket
    ribbon = np.abs(G.Y + 0.3 + 0.12 * G.X * G.X) - 0.032
    weave_mask = (np.sin((G.X / 0.13) * math.pi) > -0.2).astype(F32)
    c.over(rainbow * 0.85 + 0.12, cov(ribbon) * cov(body) * weave_mask * 0.9)
    c.over(WHITE, gloss_spot(-0.3, -0.12, 0.2, 0.05, 0.0, body, 0.04, strength=0.4))
    return c
