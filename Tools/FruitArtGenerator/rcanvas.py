"""
Rectangular canvas for the backdrop art (the fruit/tile canvases in fxcore are square).

Units are OUTPUT pixels with the origin at the bottom-left, y up. Drawing happens at `ss`x
supersampling and only inside each primitive's bounding box, so big 1536 px layers with
hundreds of shapes stay fast. Colours are composited premultiplied.
"""
import math

import cv2
import numpy as np
from scipy import ndimage

from fxcore import Pal, hexc, mix, sat, smoothstep, shade  # noqa: F401

F32 = np.float32


class Region:
    """A bounding-box window into a canvas, with coordinate grids in output pixels."""

    def __init__(self, cv, rs, cs, X, Y):
        self.cv, self.rs, self.cs, self.X, self.Y = cv, rs, cs, X, Y

    @property
    def shape(self):
        return self.X.shape

    def cov(self, sdf, soft=1.0):
        """Anti-aliased coverage of sdf < 0 (sdf in output pixels)."""
        return sat(0.5 - sdf * self.cv.ss / soft)

    def over(self, col, alpha):
        a = sat(alpha).astype(F32)
        col = np.asarray(col, F32)
        if col.ndim == 1:
            col = col[None, None, :]
        rgb = self.cv.rgb[self.rs, self.cs]
        self.cv.rgb[self.rs, self.cs] = col * a[..., None] + rgb * (1.0 - a[..., None])
        self.cv.a[self.rs, self.cs] = a + self.cv.a[self.rs, self.cs] * (1.0 - a)

    def darken(self, amount, color=None):
        amount = sat(amount)
        rgb = self.cv.rgb[self.rs, self.cs]
        if color is None:
            self.cv.rgb[self.rs, self.cs] = rgb * (1.0 - amount)[..., None]
        else:
            tgt = np.asarray(color, F32)[None, None, :] * self.cv.a[self.rs, self.cs][..., None]
            self.cv.rgb[self.rs, self.cs] = mix(rgb, tgt, amount[..., None])

    def add(self, col, amount):
        """Additive light, limited to what's already painted."""
        col = np.asarray(col, F32)
        self.cv.rgb[self.rs, self.cs] += col[None, None, :] * (amount * self.cv.a[self.rs, self.cs])[..., None]

    def alpha(self):
        return self.cv.a[self.rs, self.cs]


class RC:
    def __init__(self, w, h, ss=3):
        self.w, self.h, self.ss = int(w), int(h), ss
        self.W, self.H = self.w * ss, self.h * ss
        self.rgb = np.zeros((self.H, self.W, 3), F32)
        self.a = np.zeros((self.H, self.W), F32)

    def region(self, x0, y0, x1, y1, pad=3):
        ss = self.ss
        c0 = max(0, int(math.floor((x0 - pad) * ss)))
        c1 = min(self.W, int(math.ceil((x1 + pad) * ss)))
        r0 = max(0, int(math.floor(self.H - (y1 + pad) * ss)))
        r1 = min(self.H, int(math.ceil(self.H - (y0 - pad) * ss)))
        if c0 >= c1 or r0 >= r1:
            return None
        xs = (np.arange(c0, c1, dtype=F32) + 0.5) / ss
        ys = (self.H - (np.arange(r0, r1, dtype=F32) + 0.5)) / ss
        X, Y = np.meshgrid(xs, ys)
        return Region(self, slice(r0, r1), slice(c0, c1), X, Y)

    def full(self):
        return self.region(0, 0, self.w, self.h, pad=0)

    def to_rgba8(self):
        """Box-downsample, un-premultiply and colour-dilate into straight-alpha RGBA8."""
        ss = self.ss
        prgb = self.rgb.reshape(self.h, ss, self.w, ss, 3).mean(axis=(1, 3))
        a = sat(self.a.reshape(self.h, ss, self.w, ss).mean(axis=(1, 3)))
        rgb = np.where(a[..., None] > 1e-4, prgb / np.maximum(a[..., None], 1e-4), 0.0)
        rgb = sat(rgb)
        empty = a < (1.0 / 255.0)
        if empty.any() and (~empty).any():
            _, (iy, ix) = ndimage.distance_transform_edt(empty, return_indices=True)
            rgb = rgb[iy, ix]
        return (np.dstack([rgb, a]) * 255.0 + 0.5).astype(np.uint8)


# ───────────────────────────────────────────────────────────── primitives (sdf in output px)

def sd_circle(R, cx, cy, r):
    return np.hypot(R.X - cx, R.Y - cy) - r


def sd_ellipse(R, cx, cy, rx, ry, ang=0.0):
    x, y = R.X - cx, R.Y - cy
    if ang:
        c, s = math.cos(-ang), math.sin(-ang)
        x, y = x * c - y * s, x * s + y * c
    k0 = np.hypot(x / rx, y / ry)
    k1 = np.hypot(x / (rx * rx), y / (ry * ry))
    return k0 * (k0 - 1.0) / np.maximum(k1, 1e-6)


def sd_box(R, cx, cy, hx, hy, r=0.0, ang=0.0):
    x, y = R.X - cx, R.Y - cy
    if ang:
        c, s = math.cos(-ang), math.sin(-ang)
        x, y = x * c - y * s, x * s + y * c
    qx = np.abs(x) - hx + r
    qy = np.abs(y) - hy + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def sd_segment(R, ax, ay, bx, by, r):
    px, py = R.X - ax, R.Y - ay
    bax, bay = bx - ax, by - ay
    h = sat((px * bax + py * bay) / max(bax * bax + bay * bay, 1e-6))
    return np.hypot(px - bax * h, py - bay * h) - r


def sd_polyline(R, pts, r0, r1=None):
    r1 = r0 if r1 is None else r1
    d = None
    n = len(pts) - 1
    for i in range(n):
        ra = r0 + (r1 - r0) * i / n
        rb = r0 + (r1 - r0) * (i + 1) / n
        s = sd_segment(R, pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], (ra + rb) * 0.5)
        d = s if d is None else np.minimum(d, s)
    return d


def smin(a, b, k):
    h = sat(0.5 + 0.5 * (b - a) / k)
    return b * (1 - h) + a * h - k * h * (1 - h)


def poly_cov(R, pts):
    """Anti-aliased coverage of a polygon (points in output px) inside a region."""
    cv = R.cv
    ss = cv.ss
    r0, c0 = R.rs.start, R.cs.start
    h, w = R.shape
    arr = np.array([((x * ss - c0), (cv.H - y * ss - r0)) for x, y in pts], np.float64)
    mask = np.zeros((h, w), np.uint8)
    cv2.fillPoly(mask, [np.round(arr * 16).astype(np.int32)], 255, lineType=cv2.LINE_AA, shift=4)
    return mask.astype(F32) / 255.0


def mask_sdf(R, cover):
    """Signed distance (output px) from a coverage mask."""
    m = cover > 0.5
    ss = R.cv.ss
    inside = ndimage.distance_transform_edt(m)
    outside = ndimage.distance_transform_edt(~m)
    return ((outside - inside) / ss).astype(F32)


def bezier(p0, p1, p2, steps=24):
    out = []
    for i in range(steps + 1):
        t = i / steps
        a, b, c = (1 - t) ** 2, 2 * (1 - t) * t, t * t
        out.append((a * p0[0] + b * p1[0] + c * p2[0], a * p0[1] + b * p1[1] + c * p2[1]))
    return out


def cubic(p0, p1, p2, p3, steps=32):
    out = []
    for i in range(steps + 1):
        t = i / steps
        a, b, c, d = (1 - t) ** 3, 3 * (1 - t) ** 2 * t, 3 * (1 - t) * t * t, t ** 3
        out.append((a * p0[0] + b * p1[0] + c * p2[0] + d * p3[0], a * p0[1] + b * p1[1] + c * p2[1] + d * p3[1]))
    return out


# ───────────────────────────────────────────────────────────── noise

_noise = {}


def noise(shape, cells_x, cells_y, seed):
    """Smooth value noise over a region-shaped array, roughly cells_x x cells_y lattice cells."""
    h, w = shape
    key = (h, w, cells_x, cells_y, seed)
    if key in _noise:
        return _noise[key]
    rng = np.random.default_rng(seed)
    g = rng.random((max(2, cells_y) + 3, max(2, cells_x) + 3)).astype(F32)
    big = cv2.resize(g, (int(w * (cells_x + 3) / max(1, cells_x)), int(h * (cells_y + 3) / max(1, cells_y))),
                     interpolation=cv2.INTER_CUBIC)
    oy, ox = int(h / max(1, cells_y)), int(w / max(1, cells_x))
    out = np.ascontiguousarray(big[oy:oy + h, ox:ox + w])
    if out.shape != (h, w):
        out = cv2.resize(out, (w, h))
    _noise[key] = out
    return out


def fbm(shape, cells, seed, octaves=4, aspect=1.0):
    total = np.zeros(shape, F32)
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        cx = max(1, int(cells * 2 ** o))
        cy = max(1, int(cells * 2 ** o * aspect))
        total += noise(shape, cx, cy, seed + o * 31) * amp
        norm += amp
        amp *= 0.5
    return total / norm


# ───────────────────────────────────────────────────────────── shading

def normals_from_height(R, hgt):
    ss = R.cv.ss
    gy, gx = np.gradient(hgt)
    nx = -gx * ss
    ny = gy * ss
    nz = np.ones_like(hgt)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    return nx / ln, ny / ln, nz / ln


def dome(R, sdf, bevel, strength=1.0):
    """Normals of a rounded bevel of width `bevel` output px inside the shape."""
    d = sat(-sdf / bevel)
    hgt = np.sqrt(np.maximum(1.0 - (1.0 - d) ** 2, 0.0)) * bevel * strength
    return normals_from_height(R, hgt)


def blob(R, sdf, pal, bevel, spec=0.25, spec_pow=24, rim=0.35, wrap=0.5, alpha=1.0, bump=None, bump_amt=0.0):
    """Paints a soft 3D cartoon volume for an sdf shape."""
    n = dome(R, sdf, bevel)
    if bump is not None and bump_amt:
        bx, by, bz = n
        gy, gx = np.gradient(bump)
        ss = R.cv.ss
        bx = bx - gx * ss * bump_amt
        by = by + gy * ss * bump_amt
        ln = np.sqrt(bx * bx + by * by + bz * bz)
        n = (bx / ln, by / ln, bz / ln)
    col = shade(n, pal, wrap=wrap, spec=spec, spec_pow=spec_pow, rim=rim)
    R.over(col, R.cov(sdf) * alpha)
    return col


def vgrad(R, y0, y1, c0, c1):
    """Vertical gradient colour array from c0 at y0 to c1 at y1."""
    t = sat((R.Y - y0) / max(1e-6, (y1 - y0)))[..., None]
    return np.asarray(c0, F32)[None, None, :] * (1 - t) + np.asarray(c1, F32)[None, None, :] * t


def drop_shadow(R, cover, dx, dy, blur_px, strength, color=None):
    ss = R.cv.ss
    m = cover
    M = np.float32([[1, 0, dx * ss], [0, 1, -dy * ss]])
    sh = cv2.warpAffine(m, M, (m.shape[1], m.shape[0]), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
    k = max(1, int(blur_px * ss * 3) | 1)
    sh = cv2.GaussianBlur(sh, (k, k), blur_px * ss)
    if color is None:
        R.darken(sh * strength)
    else:
        R.over(np.asarray(color, F32), sh * strength)
