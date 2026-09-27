"""
Renders the animated backdrop themes and the cloud set, packs one atlas per theme and writes
them (with .meta files and custom sprite pivots) to Assets/Resources/Backdrops.

    python build_backdrops.py [out_dir] [--only farm,beach,...] [--no-export]

Also writes a portrait preview of every theme laid out like the game (preview_<theme>.png) so the
composition can be judged with the board in place.
"""
import json
import math
import os
import sys
import time
from multiprocessing import Pool

import numpy as np
from PIL import Image

import backdrop_parts as B
import export_unity as X
from rcanvas import RC, hexc, mix

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
OUT_DIR = os.path.join(PROJECT, 'Assets', 'Resources', 'Backdrops')
PPU = 96
# Sunset Bay's lantern string (ground layer px); FruitBackdrop hangs the lanterns on the same curve
ROPE_Y, ROPE_SAG = 330, 50

P = B.P
GRASS = [P('#2E7A26', '#4DA83A', '#8FD65C'), P('#3A8A2E', '#5CB844', '#A6E070'), P('#276E22', '#3F9A34', '#7CC84E')]
DUNE = [P('#7A8A3A', '#A8B45A', '#D6DC8A'), P('#8A7A3A', '#BCA85E', '#E6D48E')]
DUSK = [P('#1E1030', '#3A2048', '#8A4A6A'), P('#24123A', '#44264E', '#A0566E')]
APPLE = P('#8E1010', '#E0302A', '#FF8A6E', deep='#560808', rim='#FFB09A')
ORANGE = P('#C2560A', '#FF9A1E', '#FFD27A', deep='#8A3200', rim='#FFE0A0')
PEAR = P('#7A8A1A', '#C8D83A', '#F2FF9A', deep='#4A5A08')
PALM = P('#1E6A2A', '#3E9E3A', '#8ED46A', deep='#0E4418', rim='#C6F29A')
PALM_TRUNK = P('#6A4424', '#A87A4A', '#D8B080', deep='#442810', rim='#F0D0A0')
DUSK_PALM = P('#241236', '#44285A', '#9A5A7E', deep='#140A20', rim='#FFB07A')
DUSK_TRUNK = P('#1E1028', '#34203E', '#6A4058', deep='#10081A', rim='#FF9A6A')


def ridge_at(xs, ys, x):
    return float(np.interp(x, xs, ys))


# ───────────────────────────────────────────────────────────── shared sets

def paint_clouds():
    out = {}
    for k in range(4):
        cv = RC(768, 400, ss=2)
        B.cloud(cv, 384, 40, 700 - k * 40, 330 - k * 22, seed=10 + k)
        out[f'cloud_{k}'] = (cv, (0.5, 0.1))
    return out


def paint_common():
    out = {}
    for up in (True, False):
        cv = RC(96, 56, ss=3)
        B.bird(cv, 48, 28, 86, up)
        out['bird_up' if up else 'bird_down'] = (cv, (0.5, 0.5))
    for open_ in (True, False):
        cv = RC(64, 64, ss=3)
        B.butterfly(cv, 32, 32, 58, open_)
        out['butterfly_a' if open_ else 'butterfly_b'] = (cv, (0.5, 0.5))
    cv = RC(40, 40, ss=3); B.petal(cv, 20, 20, 34, '#FFFFFF'); out['petal'] = (cv, (0.5, 0.5))
    cv = RC(52, 40, ss=3); B.leaf(cv, 6, 20, 42, 20, 0.0, B.LEAFG); out['leaf'] = (cv, (0.5, 0.5))
    cv = RC(64, 64, ss=3); B.sparkle(cv, 32, 32, 30); out['sparkle'] = (cv, (0.5, 0.5))
    cv = RC(48, 48, ss=3); B.glow_dot(cv, 24, 24, 23); out['glow'] = (cv, (0.5, 0.5))
    cv = RC(336, 336, ss=2); B.sun(cv, 168, 168, 70); out['sun'] = (cv, (0.5, 0.5))
    cv = RC(600, 600, ss=2); B.rays(cv, 300, 300, 80, 298, 12); out['rays'] = (cv, (0.5, 0.5))
    return out


# ───────────────────────────────────────────────────────────── farm

def farm():
    out = {}
    cv = RC(1536, 420, ss=2)
    xs, ys = B.hills(cv, 330, [(16, 700), (9, 260), (4, 120)], 1, '#C4E8B2', '#AEDC9C', tex=0.05)
    rng = np.random.default_rng(1)
    for x in rng.uniform(30, 1500, 14):
        B.round_tree(cv, x, ridge_at(xs, ys, x) - 10, rng.uniform(16, 24), P('#6E9E62', '#8CBB7C', '#B6DCA4'), seed=int(x))
    B.barn(cv, 1120, ridge_at(xs, ys, 1120) - 26, 64)
    xs2, ys2 = B.hills(cv, 250, [(22, 520), (12, 230)], 2, '#94D276', '#77C15C', tex=0.06)
    for k in range(9):
        x0 = 60 + k * 170
        y0 = ridge_at(xs2, ys2, x0 + 80) - 30
        R = cv.region(x0, 0, x0 + 150, y0)
        if R is not None:
            band = (np.floor((R.Y + (R.X - x0) * 0.15) / 12) % 2) * (R.Y < y0 - 4)
            R.over(hexc('#B5E08A' if k % 2 else '#7FC062'), band * 0.35 * (R.alpha() > 0.5))
    for x in rng.uniform(20, 1520, 10):
        B.round_tree(cv, x, ridge_at(xs2, ys2, x) - 8, rng.uniform(26, 36), P('#3F8A36', '#5EAE48', '#9ED872'), seed=int(x) + 3)
    xs3, ys3 = B.hills(cv, 150, [(16, 400), (8, 160)], 3, '#72C058', '#5AAA46', tex=0.07)
    for x in list(rng.uniform(20, 380, 3)) + list(rng.uniform(1150, 1520, 3)):
        B.round_tree(cv, x, ridge_at(xs3, ys3, x) - 6, rng.uniform(44, 58), P('#2F7A2A', '#4E9E3C', '#8ED064'), seed=int(x) + 9,
                     fruit=B.P('#8E1010', '#E0302A', '#FF8A6E') if rng.random() < 0.5 else None)
    out['far'] = (cv, (0.5, 0.0))

    cv = RC(1536, 560, ss=2)
    B.hills(cv, 522, [(10, 800), (6, 300)], 11, '#8DD36A', '#4E9E3C', tex=0.08)
    R = cv.full()
    path = []
    for i in range(41):
        t = i / 40
        y = t * 520
        cx = 800 - 60 * math.sin(t * 2.2) - t * 40
        half = 150 * (1 - t) ** 1.2 + 14
        path.append((cx, y, half))
    left = [(cx - hw, y) for cx, y, hw in path]
    right = [(cx + hw, y) for cx, y, hw in path][::-1]
    from rcanvas import poly_cov, mask_sdf, vgrad, blob as _blob
    cov = poly_cov(R, left + right)
    col = vgrad(R, 0, 520, hexc('#D9B27A'), hexc('#F2D8A8'))
    R.over(col, cov)
    edge = mask_sdf(R, cov)
    R.over(hexc('#B98A52'), R.cov(np.abs(edge) - 2.2) * 0.5)
    for _ in range(90):
        t = rng.random() ** 0.7
        i = int(t * 40)
        cx, y, hw = path[i]
        px = cx + rng.uniform(-hw, hw) * 0.85
        Rp = cv.region(px - 8, y - 8, px + 8, y + 8)
        if Rp is not None:
            B.blob(Rp, B.sd_circle(Rp, px, y, rng.uniform(2, 5) * (1 - t * 0.7)), P('#9A7A56', '#C8A880', '#EEDCC0'), bevel=3, spec=0.1)
    gap_x = path[int(300 / 520 * 40)][0]
    B.fence(cv, 0, 1536, 300, 72, 104, B.WOOD, gap=(gap_x - 70, gap_x + 70))
    B.hay_bale(cv, 250, 240, 96)
    B.hay_bale(cv, 372, 228, 74)
    B.pumpkin(cv, 1190, 170, 62)
    B.pumpkin(cv, 1262, 150, 46)
    B.pumpkin(cv, 1118, 150, 40)
    for i in range(70):
        x = rng.uniform(20, 1516)
        y = rng.uniform(20, 230)
        cx, _, hw = path[min(40, int(y / 520 * 40))]
        if abs(x - cx) < hw + 20 or (1080 < x < 1320 and y > 120) or (180 < x < 440 and y > 190):
            continue
        B.flower(cv, x, y, rng.uniform(8, 15), ['#FFFFFF', '#FFE45A', '#FF8AB8', '#B48CFF', '#FF6A5A'][i % 5], seed=i)
    B.bush(cv, 70, 0, 170, B.LEAFG, 3, flowers=['#FF7AA8', '#FFFFFF', '#FFE45A'])
    B.bush(cv, 1470, 0, 180, B.LEAFG, 4, flowers=['#FFFFFF', '#FF7AA8'])
    out['ground'] = (cv, (0.5, 0.0))

    cv = RC(1536, 150, ss=2)
    B.grass_blades(cv, 0, 1536, 0, 120, 900, GRASS, 21)
    for i in range(22):
        B.flower(cv, rng.uniform(20, 1516), rng.uniform(55, 110), rng.uniform(7, 11), ['#FFFFFF', '#FFE45A', '#FF8AB8'][i % 3], seed=i + 50)
    out['grass'] = (cv, (0.5, 0.0))

    cv = RC(640, 520, ss=2)
    B.apple_branch(cv, APPLE, None, 3)
    out['canopy'] = (cv, (0.0, 1.0))
    cv = RC(260, 470, ss=2); B.windmill_body(cv, 130, 8, 380); out['windmill'] = (cv, (0.5, 0.0))
    cv = RC(400, 400, ss=2); B.windmill_blades(cv, 200, 200, 196); out['blades'] = (cv, (0.5, 0.5))
    cv = RC(200, 300, ss=2); B.balloon(cv, 100, 185, 190); out['balloon'] = (cv, (0.5, 0.5))
    cv = RC(150, 340, ss=2); B.sunflower(cv, 75, 4, 300); out['sunflower'] = (cv, (0.5, 0.0))
    return out


# ───────────────────────────────────────────────────────────── beach

def beach():
    out = {}
    rng = np.random.default_rng(7)
    cv = RC(1536, 420, ss=2)
    B.sea_band(cv, 0, 330, '#2B7FC8', '#48BFE2', 3, lines=180, glints=8)
    R = cv.region(0, 300, 1536, 334)
    R.over(hexc('#DFF6FF'), np.clip(1 - np.abs(R.Y - 329) / 7, 0, 1) * 0.6)
    land = P('#B5A060', '#E6CF8E', '#FFF0C0', deep='#8A7440')
    B.island(cv, 210, 322, 120, land, PALM)
    B.island(cv, 1310, 324, 170, P('#3E8A3A', '#5EB050', '#9EDA7A'), PALM)
    B.sailboat(cv, 600, 326, 46)
    out['far'] = (cv, (0.5, 0.0))

    cv = RC(1536, 560, ss=2)
    B.sea_band(cv, 380, 560, '#2FAED6', '#72E0DC', 5, lines=90, glints=16)
    from rcanvas import poly_cov, vgrad
    R = cv.region(0, 0, 1536, 410)
    xs = np.linspace(-10, 1546, 120)
    ys = 392 + 10 * np.sin(xs / 140) + 5 * np.sin(xs / 51 + 1.3)
    cov = poly_cov(R, [(-10, -10)] + list(zip(xs, ys)) + [(1546, -10)])
    R.over(vgrad(R, 300, 410, hexc('#E8C890'), hexc('#D8B47A')), cov)
    xs2, ys2 = B.hills(cv, 322, [(9, 520), (5, 190)], 12, '#F6DEAA', '#EBCB8E', tex=0.12)
    R = cv.region(0, 0, 1536, 330)
    for k in range(12):
        y = 40 + k * 24
        wav = y + 5 * np.sin(R.X / 60 + k)
        R.over(hexc('#D6B47A'), np.clip(1 - np.abs(R.Y - wav) / 2.2, 0, 1) * 0.35 * (R.alpha() > 0.5))
    B.sandcastle(cv, 1170, 110, 170)
    B.beach_ball(cv, 290, 120, 50)
    B.starfish(cv, 560, 70, 36)
    B.starfish(cv, 1420, 210, 26, '#FF6A5A')
    for i in range(10):
        B.shell(cv, rng.uniform(40, 1500), rng.uniform(30, 280), rng.uniform(12, 20), ['#FFC2C8', '#FFFFFF', '#FFD8A8'][i % 3], rng.uniform(-0.5, 0.5))
    B.grass_blades(cv, 0, 170, 0, 110, 160, DUNE, 31)
    B.grass_blades(cv, 1370, 1536, 0, 120, 160, DUNE, 32)
    out['ground'] = (cv, (0.5, 0.0))

    cv = RC(1536, 80, ss=2)
    R = cv.full()
    xs = np.linspace(-10, 1546, 200)
    top = 50 + 8 * np.sin(xs / 70) + 5 * np.sin(xs / 23 + 2)
    from rcanvas import poly_cov
    cov = poly_cov(R, [(-10, 18)] + list(zip(xs, top)) + [(1546, 18)])
    R.over(hexc('#FFFFFF'), cov * (0.35 + 0.65 * np.clip((R.Y - 18) / 30, 0, 1)))
    for _ in range(220):
        bx, by = rng.uniform(0, 1536), rng.uniform(14, 44)
        R.over(hexc('#FFFFFF'), R.cov(np.abs(B.sd_circle(R, bx, by, rng.uniform(2, 5))) - 0.8) * 0.8)
    out['foam'] = (cv, (0.5, 0.5))

    cv = RC(1536, 150, ss=2)
    B.grass_blades(cv, 0, 240, 0, 130, 240, DUNE, 41)
    B.grass_blades(cv, 1300, 1536, 0, 140, 240, DUNE, 42)
    out['grass'] = (cv, (0.5, 0.0))

    cv = RC(720, 620, ss=2); B.palm_fronds(cv, PALM, PALM_TRUNK, True, 5); out['canopy'] = (cv, (0.0, 1.0))
    cv = RC(360, 440, ss=2); B.umbrella(cv, 172, 6, 300); out['umbrella'] = (cv, (0.5, 0.0))
    cv = RC(230, 210, ss=2); B.sailboat(cv, 115, 36, 190); out['boat'] = (cv, (0.5, 0.15))
    return out


# ───────────────────────────────────────────────────────────── orchard

def orchard():
    out = {}
    rng = np.random.default_rng(11)
    cv = RC(1536, 420, ss=2)
    xs, ys = B.hills(cv, 330, [(14, 640), (8, 240)], 21, '#D6EBB0', '#C4E09A', tex=0.05)
    for row in range(3):
        y_off = 18 + row * 18
        for x in np.arange(20 + row * 17, 1536, 40):
            y = ridge_at(xs, ys, x) - y_off
            B.round_tree(cv, x, y, 14 + row * 2, P('#7AA85A', '#94C272', '#BCDD9A'), seed=int(x) + row,
                         fruit=P('#C86A18', '#F2A23A', '#FFD68A') if row > 0 else None)
    B.house(cv, 1160, ridge_at(xs, ys, 1160) - 70, 86)
    xs2, ys2 = B.hills(cv, 230, [(20, 520), (10, 200)], 22, '#A8D478', '#8CC45E', tex=0.06)
    for row in range(2):
        for x in np.arange(10 + row * 26, 1536, 52):
            y = ridge_at(xs2, ys2, x) - 14 - row * 26
            B.round_tree(cv, x, y, 22 + row * 4, P('#3F8A36', '#5EAE48', '#9ED872'), seed=int(x) + 40 + row, fruit=ORANGE)
    xs3, ys3 = B.hills(cv, 140, [(14, 420), (6, 150)], 23, '#86C45C', '#6CB24A', tex=0.07)
    for x in (80, 260, 1300, 1460):
        B.round_tree(cv, x, ridge_at(xs3, ys3, x) - 6, rng.uniform(52, 64), P('#2F7A2A', '#4E9E3C', '#8ED064'), seed=int(x) + 90, fruit=ORANGE)
    out['far'] = (cv, (0.5, 0.0))

    cv = RC(1536, 560, ss=2)
    B.hills(cv, 520, [(8, 700), (5, 260)], 31, '#9AD46E', '#5DA744', tex=0.08)
    B.picket_fence(cv, 0, 1536, 318, 84, 42, P('#B8BCC8', '#F4F4F6', '#FFFFFF', deep='#9398A8'))
    B.crate(cv, 300, 150, 130, [APPLE, ORANGE])
    B.crate(cv, 440, 120, 110, [ORANGE, PEAR])
    B.basket(cv, 1180, 110, 118, [APPLE, PEAR, ORANGE])
    for i in range(55):
        x, y = rng.uniform(20, 1516), rng.uniform(20, 250)
        if (200 < x < 540 and y > 90) or (1070 < x < 1300 and y > 80):
            continue
        B.flower(cv, x, y, rng.uniform(8, 14), ['#FFFFFF', '#FF5A4A', '#FFE45A', '#FFFFFF'][i % 4], seed=i + 7)
    for i in range(6):
        x = rng.uniform(560, 1000)
        Rf = cv.region(x - 20, 20, x + 20, 70)
        B.blob(Rf, B.sd_circle(Rf, x, 40, 14), APPLE if i % 2 else ORANGE, bevel=12, spec=0.5, rim=0.35)
    B.bush(cv, 60, 0, 160, B.LEAFG, 13, flowers=['#FFFFFF', '#FF8AB8'])
    B.bush(cv, 1480, 0, 170, B.LEAFG, 14, flowers=['#FFE45A', '#FFFFFF'])
    out['ground'] = (cv, (0.5, 0.0))

    cv = RC(1536, 150, ss=2)
    B.grass_blades(cv, 0, 1536, 0, 115, 850, GRASS, 51)
    for i in range(26):
        B.flower(cv, rng.uniform(20, 1516), rng.uniform(55, 105), rng.uniform(7, 10), ['#FFFFFF', '#FF5A4A'][i % 2], seed=i + 90)
    out['grass'] = (cv, (0.5, 0.0))
    cv = RC(640, 520, ss=2); B.apple_branch(cv, ORANGE, '#FFFFFF', 8); out['canopy'] = (cv, (0.0, 1.0))
    return out


# ───────────────────────────────────────────────────────────── sunset bay

def sunset():
    out = {}
    rng = np.random.default_rng(17)
    cv = RC(1536, 420, ss=2)
    B.sea_band(cv, 0, 322, '#8A4A8E', '#4A2C74', 9, lines=160, line_col='#FFB08A', line_alpha=0.45)
    R = cv.region(560, 0, 976, 420)
    sun_d = np.hypot(R.X - 768, R.Y - 322)
    R.over(hexc('#FFB45A'), np.clip(1 - sun_d / 330, 0, 1) ** 2 * 0.55 * (R.Y > 322))
    R.over(hexc('#FFC870'), R.cov(np.maximum(sun_d - 108, 322 - R.Y)))
    R.over(hexc('#FFE8A8'), R.cov(np.maximum(sun_d - 70, 322 - R.Y)) * 0.6)
    for _ in range(70):
        y = rng.uniform(10, 316)
        t = 1 - y / 322
        x = 768 + rng.normal(0, 30 + 90 * t)
        ln = rng.uniform(8, 30) * (0.4 + t)
        R2 = cv.region(x - ln, y - 3, x + ln, y + 3)
        if R2 is not None:
            R2.over(hexc('#FFD08A'), R2.cov(B.sd_segment(R2, x - ln, y, x + ln, y, 1.2 + 1.5 * t)) * 0.8)
    dark = P('#1E0E2E', '#2E1A42', '#5A3060', deep='#12081E', rim='#FF9A6A')
    B.island(cv, 190, 318, 150, dark, DUSK_PALM)
    B.island(cv, 1360, 320, 120, dark, DUSK_PALM)
    out['far'] = (cv, (0.5, 0.0))

    cv = RC(1536, 560, ss=2)
    B.sea_band(cv, 380, 560, '#7A3E86', '#E27A7E', 13, lines=120, line_col='#FFD6A8', line_alpha=0.55, glints=12)
    from rcanvas import poly_cov, vgrad
    R = cv.region(0, 0, 1536, 410)
    xs = np.linspace(-10, 1546, 120)
    ys = 390 + 9 * np.sin(xs / 150) + 5 * np.sin(xs / 47)
    cov = poly_cov(R, [(-10, -10)] + list(zip(xs, ys)) + [(1546, -10)])
    R.over(vgrad(R, 0, 410, hexc('#5A3050'), hexc('#C8687A')), cov)
    R.over(hexc('#FFB080'), np.clip(1 - np.abs(R.Y - np.interp(R.X, xs, ys)) / 4, 0, 1) * cov * 0.5)
    xs2, ys2 = B.hills(cv, 300, [(8, 560), (4, 180)], 33, '#E0947C', '#6A3458', tex=0.1, rim='#FFD0A0')
    rockp = P('#1E1028', '#34203E', '#6A4058', deep='#10081A', rim='#FF9A6A')
    B.rock(cv, 120, 0, 180, rockp, 1)
    B.rock(cv, 300, 0, 90, rockp, 2)
    B.rock(cv, 1420, 0, 160, rockp, 3)
    R = cv.region(1040, 0, 1536, 470)
    for px in (1080, 1200, 1320, 1440):
        post = B.sd_box(R, px, 230, 12, 220, 3)
        B.blob(R, post, rockp, bevel=6, spec=0.1, rim=0.6)
    deck = B.sd_box(R, 1300, 420, 260, 14, 3)
    B.blob(R, deck, P('#2A1830', '#4A2A40', '#8A5058', deep='#140A18', rim='#FFB488'), bevel=5, spec=0.2, rim=0.6)
    rope = [(x, ROPE_Y - ROPE_SAG * math.sin(math.pi * x / 1536)) for x in np.linspace(0, 1536, 60)]
    R = cv.full()
    R.over(hexc('#2A1428'), R.cov(B.sd_polyline(R, rope, 2.6)))
    for x in (0, 1536):
        B.blob(R, B.sd_box(R, x, ROPE_Y * 0.5, 10, ROPE_Y * 0.5 + 6, 3), rockp, bevel=5, spec=0.1, rim=0.6)
    out['ground'] = (cv, (0.5, 0.0))

    cv = RC(1536, 150, ss=2)
    B.grass_blades(cv, 0, 260, 0, 125, 220, DUSK, 61)
    B.grass_blades(cv, 1280, 1536, 0, 135, 220, DUSK, 62)
    out['grass'] = (cv, (0.5, 0.0))
    cv = RC(720, 620, ss=2); B.palm_fronds(cv, DUSK_PALM, DUSK_TRUNK, True, 9); out['canopy'] = (cv, (0.0, 1.0))
    cv = RC(160, 420, ss=2); B.lighthouse(cv, 80, 6, 165); out['lighthouse'] = (cv, (0.5, 0.0))
    cv = RC(720, 180, ss=2); B.beam(cv); out['beam'] = (cv, (0.0, 0.5))
    cv = RC(72, 88, ss=3); B.lantern(cv, 36, 46, 34, '#FFB347'); out['lantern'] = (cv, (0.5, 0.85))
    cv = RC(220, 220, ss=2); B.moon(cv, 110, 110, 46); out['moon'] = (cv, (0.5, 0.5))
    return out


THEMES = {'farm': farm, 'beach': beach, 'orchard': orchard, 'sunset': sunset}
SETS = {'clouds': paint_clouds, 'common': paint_common, **THEMES}


# ───────────────────────────────────────────────────────────── export

def pack(images, width=2048, pad=6):
    """Shelf-packs {name: rgba array}; returns (atlas, {name: (x, y_top, w, h)})."""
    items = sorted(images.items(), key=lambda kv: -kv[1].shape[0])
    rows, rects = [], {}
    for name, img in items:
        h, w = img.shape[:2]
        placed = False
        for row in rows:
            if row['x'] + w + pad <= width and h <= row['h']:
                rects[name] = (row['x'], row['y'], w, h)
                row['x'] += w + pad
                placed = True
                break
        if not placed:
            y = sum(r['h'] + pad for r in rows)
            rows.append({'y': y, 'h': h, 'x': w + pad})
            rects[name] = (0, y, w, h)
    total_h = sum(r['h'] + pad for r in rows)
    total_h = (total_h + 3) // 4 * 4
    used_w = max(x + w for x, _, w, _ in rects.values())
    used_w = (used_w + 3) // 4 * 4
    atlas = np.zeros((total_h, used_w, 4), np.uint8)
    for name, (x, y, w, h) in rects.items():
        atlas[y:y + h, x:x + w] = images[name]
    return atlas, rects


def pivot_meta(guid, sprites, ppu, max_size):
    """texture_meta with per-sprite custom pivots (sprites: name, x, y, w, h, pivot)."""
    text = X.texture_meta(guid, [s[:5] for s in sprites], ppu, mipmaps=False, filter_mode=1, mip_bias=0,
                          mesh_type=1, max_size=max_size)
    for name, x, y, w, h, (px, py) in sprites:
        old = (f'      name: {name}\n      rect:\n        serializedVersion: 2\n        x: {x}\n        y: {y}\n'
               f'        width: {w}\n        height: {h}\n      alignment: 0\n      pivot: {{x: 0.5, y: 0.5}}')
        new = old.replace('alignment: 0\n      pivot: {x: 0.5, y: 0.5}', f'alignment: 9\n      pivot: {{x: {px}, y: {py}}}')
        assert old in text, name
        text = text.replace(old, new)
    return text


def export(set_name, render_dir):
    os.makedirs(OUT_DIR, exist_ok=True)
    X.folder_meta(OUT_DIR)
    lay = json.load(open(os.path.join(render_dir, set_name, 'pivots.json')))
    images = {n: np.array(Image.open(os.path.join(render_dir, set_name, n + '.png')).convert('RGBA')) for n in lay}
    atlas, rects = pack(images)
    atlas = X.dilate(atlas)
    H = atlas.shape[0]
    sprites = [(n, x, H - y - h, w, h, tuple(lay[n])) for n, (x, y, w, h) in sorted(rects.items())]
    name = set_name.capitalize()
    png = os.path.join(OUT_DIR, name + '.png')
    guid = X.existing_guid(png + '.meta') or X.stable_guid('Backdrops/' + name + '.png')
    X.write_texture(png, atlas, pivot_meta(guid, sprites, PPU, 2048))
    print(f'{name:8s} {atlas.shape[1]}x{atlas.shape[0]} {len(sprites)} sprites')


def render_set(args):
    set_name, render_dir = args
    t = time.time()
    parts = SETS[set_name]()
    d = os.path.join(render_dir, set_name)
    os.makedirs(d, exist_ok=True)
    pivots = {}
    for n, (cv, pv) in parts.items():
        Image.fromarray(cv.to_rgba8(), 'RGBA').save(os.path.join(d, n + '.png'))
        pivots[n] = pv
    json.dump(pivots, open(os.path.join(d, 'pivots.json'), 'w'))
    return set_name, time.time() - t


# ───────────────────────────────────────────────────────────── preview (mirrors FruitBackdrop's layout)

SKIES = {
    'farm': ['#4FAEF0', '#8ED2FB', '#D8F3FF'],
    'beach': ['#1FA8EE', '#6ED3FB', '#D2F6FF'],
    'orchard': ['#6DB9EC', '#B4DDF3', '#FFE6B8'],
    'sunset': ['#1E1446', '#6A2C7A', '#E8607A', '#FFB46A'],
}


def preview(theme, render_dir, out_path, w=1080, h=1920):
    ppu = h / 20.0
    img = Image.new('RGBA', (w, h))
    stops = [hexc(c) for c in SKIES[theme]]
    ys = np.linspace(1, 0, h)[:, None]
    pos = np.linspace(1, 0.35, len(stops))
    sky = np.zeros((h, 1, 3), np.float32)
    for c in range(3):
        sky[:, 0, c] = np.interp(ys[:, 0], pos[::-1], [s[c] for s in stops][::-1])
    img.paste(Image.fromarray((np.repeat(sky, w, 1) * 255).astype(np.uint8)).convert('RGBA'))

    def sprite(set_name, name):
        return Image.open(os.path.join(render_dir, set_name, name + '.png')).convert('RGBA')

    def put(im, x_units, y_units, pivot, scale=1.0, flip=False, alpha=1.0):
        if flip:
            im = im.transpose(Image.FLIP_LEFT_RIGHT)
            pivot = (1 - pivot[0], pivot[1])
        s = scale * ppu / PPU
        im = im.resize((max(1, int(im.width * s)), max(1, int(im.height * s))), Image.LANCZOS)
        if alpha < 1:
            a = np.array(im)
            a[..., 3] = (a[..., 3] * alpha).astype(np.uint8)
            im = Image.fromarray(a)
        px = w / 2 + x_units * ppu - pivot[0] * im.width
        py = h - y_units * ppu - (1 - pivot[1]) * im.height
        img.alpha_composite(im, (int(px), int(py)))

    W = w / ppu
    put(sprite('common', 'rays'), -W * 0.28, 17.2, (0.5, 0.5), 0.9, alpha=0.6 if theme != 'sunset' else 0.0)
    if theme == 'sunset':
        put(sprite('sunset', 'moon'), -W * 0.3, 17.6, (0.5, 0.5), 0.9)
        rng = np.random.default_rng(3)
        for _ in range(26):
            put(sprite('common', 'sparkle'), rng.uniform(-W / 2, W / 2), rng.uniform(14, 20), (0.5, 0.5), rng.uniform(0.2, 0.45))
    else:
        put(sprite('common', 'sun'), -W * 0.28, 17.2, (0.5, 0.5), 0.9)
    for k, (cx, cy, sc) in enumerate(((0.2, 18.4, 0.55), (-0.05, 16.4, 0.4), (0.38, 15.6, 0.35))):
        put(sprite('clouds', f'cloud_{k}'), cx * W, cy, (0.5, 0.1), sc)
    put(sprite(theme, 'far'), 0, 5.2, (0.5, 0.0), 1.0)
    put(sprite(theme, 'ground'), 0, 0, (0.5, 0.0), 1.0)
    if theme == 'farm':
        put(sprite('farm', 'windmill'), -W * 0.36, 1.3, (0.5, 0.0), 0.62)
        put(sprite('farm', 'blades'), -W * 0.36, 1.3 + 0.62 * 400 / PPU * 0.86, (0.5, 0.5), 0.62)
        put(sprite('farm', 'sunflower'), W * 0.4, 0.2, (0.5, 0.0), 0.8)
        put(sprite('farm', 'balloon'), W * 0.3, 17.4, (0.5, 0.5), 0.7)
    if theme == 'beach':
        put(sprite('beach', 'foam'), 0, 4.05, (0.5, 0.5), 1.0)
        put(sprite('beach', 'umbrella'), -W * 0.3, 0.5, (0.5, 0.0), 0.75)
        put(sprite('beach', 'boat'), W * 0.25, 4.6, (0.5, 0.15), 0.5)
    if theme == 'sunset':
        put(sprite('sunset', 'lighthouse'), -W * 0.38, 0.8, (0.5, 0.0), 0.8)
        for k in range(7):
            x = (k - 3) / 7 * W * 1.3
            xpx = x * PPU + 768
            put(sprite('sunset', 'lantern'), x, (ROPE_Y - ROPE_SAG * math.sin(math.pi * xpx / 1536)) / PPU, (0.5, 0.85), 0.7)
    put(sprite(theme, 'grass'), 0, 0, (0.5, 0.0), 1.0)
    put(sprite(theme, 'canopy'), -W / 2, 20, (0.0, 1.0), 0.62)
    put(sprite(theme, 'canopy'), W / 2, 20, (0.0, 1.0), 0.56, flip=True)
    # board placeholder (where the 9x9 board sits)
    a = np.array(img)
    y0, y1 = int(h * 0.2), int(h * 0.78)
    x0, x1 = int(w * 0.07), int(w * 0.93)
    a[y0:y1, x0:x1, :3] = (a[y0:y1, x0:x1, :3] * 0.25 + np.array([40, 60, 170]) * 0.75).astype(np.uint8)
    Image.fromarray(a).save(out_path)


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith('--') else os.path.join(HERE, 'out')
    only = None
    for a in sys.argv:
        if a.startswith('--only='):
            only = a.split('=', 1)[1].split(',')
    sets = [s for s in SETS if only is None or s in only]
    rdir = os.path.join(out, 'backdrops')
    os.makedirs(rdir, exist_ok=True)
    t0 = time.time()
    with Pool(min(len(sets), os.cpu_count() or 4)) as pool:
        for name, dt in pool.imap_unordered(render_set, [(s, rdir) for s in sets]):
            print(f'{name:8s} {dt:6.1f}s', flush=True)
    ready = all(os.path.exists(os.path.join(rdir, s, 'pivots.json')) for s in SETS)
    if ready:
        for t in THEMES:
            preview(t, rdir, os.path.join(out, f'preview_{t}.png'))
        if '--no-export' not in sys.argv:
            for s in SETS:
                export(s, rdir)
    print('total', round(time.time() - t0, 1), 's')
