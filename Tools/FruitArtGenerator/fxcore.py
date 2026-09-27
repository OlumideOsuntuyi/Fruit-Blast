"""
Fruit Blast art generator - rendering core.

Everything is drawn with signed distance fields on a supersampled grid, shaded with
fake-3D normals (derived from a dome height profile or an analytic sphere), and
composited in premultiplied alpha. The result is downsampled with a box filter for
clean anti-aliasing.

Coordinates: x, y in [-1, 1] across the canvas, y points UP.
"""
import math
import numpy as np
import cv2
from scipy import ndimage

F32 = np.float32


# --------------------------------------------------------------------------- grid

class Grid:
    """A square sampling grid. `n` working pixels, normalized coords [-1, 1]."""

    def __init__(self, n):
        self.n = n
        xs = ((np.arange(n, dtype=F32) + 0.5) / n) * 2.0 - 1.0
        self.X, self.Y = np.meshgrid(xs, -xs)
        self.px = 2.0 / n

    def zeros(self, c=None):
        return np.zeros((self.n, self.n) if c is None else (self.n, self.n, c), F32)


G = Grid(4)  # active grid; use_grid() re-initialises this same object so every module sees it


def use_grid(n):
    if G.n != n:
        G.__init__(n)
    return G


# --------------------------------------------------------------------------- math helpers

def hexc(h):
    h = h.lstrip('#')
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], F32)


def mix(a, b, t):
    return a + (b - a) * t


def sat(x):
    return np.clip(x, 0.0, 1.0)


def smoothstep(e0, e1, x):
    t = sat((x - e0) / (e1 - e0))
    return t * t * (3.0 - 2.0 * t)


def rot(x, y, ang):
    c, s = math.cos(ang), math.sin(ang)
    return x * c - y * s, x * s + y * c


def norm3(v):
    v = np.asarray(v, F32)
    return v / np.linalg.norm(v)


# --------------------------------------------------------------------------- SDF primitives

def sd_circle(cx, cy, r):
    return np.hypot(G.X - cx, G.Y - cy) - r


def sd_ellipse(cx, cy, rx, ry, ang=0.0):
    x, y = rot(G.X - cx, G.Y - cy, -ang)
    k0 = np.hypot(x / rx, y / ry)
    k1 = np.hypot(x / (rx * rx), y / (ry * ry))
    return k0 * (k0 - 1.0) / np.maximum(k1, 1e-6)


def sd_box(cx, cy, hx, hy, r=0.0, ang=0.0):
    x, y = rot(G.X - cx, G.Y - cy, -ang)
    qx = np.abs(x) - hx + r
    qy = np.abs(y) - hy + r
    return (np.hypot(np.maximum(qx, 0), np.maximum(qy, 0))
            + np.minimum(np.maximum(qx, qy), 0) - r)


def sd_segment(ax, ay, bx, by, r):
    px, py = G.X - ax, G.Y - ay
    bax, bay = bx - ax, by - ay
    h = sat((px * bax + py * bay) / (bax * bax + bay * bay))
    return np.hypot(px - bax * h, py - bay * h) - r


def sd_polyline(pts, r0, r1=None):
    """Capsule chain along points, radius tapering r0 -> r1."""
    if r1 is None:
        r1 = r0
    d = None
    n = len(pts) - 1
    for i in range(n):
        ra = mix(r0, r1, i / n)
        rb = mix(r0, r1, (i + 1) / n)
        seg = sd_segment(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], (ra + rb) * 0.5)
        d = seg if d is None else np.minimum(d, seg)
    return d


def bezier(p0, p1, p2, steps=24):
    out = []
    for i in range(steps + 1):
        t = i / steps
        a = (1 - t) * (1 - t)
        b = 2 * (1 - t) * t
        c = t * t
        out.append((a * p0[0] + b * p1[0] + c * p2[0], a * p0[1] + b * p1[1] + c * p2[1]))
    return out


def smin(a, b, k):
    h = sat(0.5 + 0.5 * (b - a) / k)
    return b * (1 - h) + a * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def ssub(a, b, k):
    return smax(a, -b, k)


def to_px(x, y):
    """normalized -> working pixel coords (col, row)"""
    n = G.n
    return ((x + 1.0) * 0.5 * n, (1.0 - (y + 1.0) * 0.5) * n)


def sd_polygon(pts):
    """Signed distance of an arbitrary polygon via a rasterized mask + EDT."""
    mask = np.zeros((G.n, G.n), np.uint8)
    arr = np.array([to_px(x, y) for x, y in pts], np.float64)
    cv2.fillPoly(mask, [np.round(arr * 16).astype(np.int32)], 1, lineType=cv2.LINE_8, shift=4)
    return sd_from_mask(mask.astype(bool))


def sd_from_mask(mask):
    inside = ndimage.distance_transform_edt(mask)
    outside = ndimage.distance_transform_edt(~mask)
    return ((outside - inside) * G.px).astype(F32)


def sd_leaf(cx, cy, length, width, ang, bend=0.0, tip=0.0):
    """Pointed leaf (vesica-like), base at (cx,cy), pointing along ang."""
    pts = []
    steps = 40
    for side in (1, -1):
        rng = range(steps + 1) if side == 1 else range(steps, -1, -1)
        for i in rng:
            t = i / steps
            w = width * math.sin(math.pi * t) ** 0.85 * (1 - tip * t) * side
            x = t * length
            y = w * 0.5 + bend * (t * t) * length
            px, py = rot(x, y, ang)
            pts.append((cx + px, cy + py))
    return sd_polygon(pts)


def sd_star(cx, cy, r_out, r_in, points, ang=math.pi / 2, round_k=0.0):
    pts = []
    for i in range(points * 2):
        r = r_out if i % 2 == 0 else r_in
        a = ang + i * math.pi / points
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    d = sd_polygon(pts)
    return d - round_k if round_k else d


# --------------------------------------------------------------------------- coverage / masks

def cov(sdf, soft=1.0):
    """Anti-aliased coverage of the inside (sdf<0), ~1 working pixel wide edge."""
    return sat(0.5 - sdf / (G.px * soft))


def blur(img, sigma_norm):
    s = sigma_norm / G.px
    if s < 0.3:
        return img
    k = int(s * 3) * 2 + 1
    return cv2.GaussianBlur(img, (k, k), s, borderType=cv2.BORDER_CONSTANT)


def shift(img, dx, dy):
    """shift by normalized units (dx right, dy up)."""
    M = np.float32([[1, 0, dx / G.px], [0, 1, -dy / G.px]])
    return cv2.warpAffine(img, M, (G.n, G.n), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)


# --------------------------------------------------------------------------- noise

_noise_cache = {}


def vnoise(fx, fy, seed, n=None):
    """Smooth value noise, fx x fy lattice cells over the canvas, range [0,1]."""
    n = n or G.n
    key = (fx, fy, seed, n)
    if key in _noise_cache:
        return _noise_cache[key]
    rng = np.random.default_rng(seed)
    g = rng.random((fy + 3, fx + 3)).astype(F32)
    big = cv2.resize(g, (int(n * (fx + 3) / fx), int(n * (fy + 3) / fy)), interpolation=cv2.INTER_CUBIC)
    ox = int(n * 1.0 / fx)
    oy = int(n * 1.0 / fy)
    out = np.ascontiguousarray(big[oy:oy + n, ox:ox + n])
    _noise_cache[key] = out
    return out


def fbm(f, seed, octaves=4, aspect=1.0):
    total = G.zeros()
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        fx = max(1, int(f * (2 ** o)))
        fy = max(1, int(f * (2 ** o) * aspect))
        total += vnoise(fx, fy, seed + o * 17) * amp
        norm += amp
        amp *= 0.5
    return total / norm


# --------------------------------------------------------------------------- normals

def dome_normals(sdf, width, strength=1.0):
    """Normals from a rounded-bevel height profile of an SDF shape."""
    d = sat(-sdf / width)
    h = np.sqrt(np.maximum(1.0 - (1.0 - d) ** 2, 0.0)) * width * strength
    return height_normals(h)


def height_normals(h):
    gy, gx = np.gradient(h)
    nx = -gx / G.px
    ny = gy / G.px
    nz = np.ones_like(h)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    return nx / ln, ny / ln, nz / ln


def sphere_normals(cx, cy, rx, ry=None, ang=0.0):
    ry = ry or rx
    x, y = rot(G.X - cx, G.Y - cy, -ang)
    nx = x / rx
    ny = y / ry
    r2 = nx * nx + ny * ny
    nz = np.sqrt(np.clip(1.0 - r2, 0.0, 1.0))
    # keep a little tilt beyond the rim so AA edges stay sensible
    nx, ny = rot(nx, ny, ang)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    return nx / ln, ny / ln, nz / ln


def perturb(n, bump_h, amount):
    """Add a bump height map on top of existing normals."""
    nx, ny, nz = n
    gy, gx = np.gradient(bump_h)
    nx = nx - gx / G.px * amount
    ny = ny + gy / G.px * amount
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    return nx / ln, ny / ln, nz / ln


# --------------------------------------------------------------------------- lighting

LIGHT = norm3([-0.52, 0.62, 0.59])
VIEW = np.array([0, 0, 1], F32)
HALF = norm3(LIGHT + VIEW)


class Pal:
    """A 3-tone material palette (dark / mid / light) plus deep shadow and rim colour."""

    def __init__(self, dark, mid, light, deep=None, rim=None, outline=None):
        self.dark = hexc(dark) if isinstance(dark, str) else dark
        self.mid = hexc(mid) if isinstance(mid, str) else mid
        self.light = hexc(light) if isinstance(light, str) else light
        self.deep = (hexc(deep) if isinstance(deep, str) else deep) if deep is not None else self.dark * 0.62
        self.rim = (hexc(rim) if isinstance(rim, str) else rim) if rim is not None else self.light
        self.outline = (hexc(outline) if isinstance(outline, str) else outline) if outline is not None else self.dark * 0.45

    def toward(self, other, t):
        return Pal(mix(self.dark, other.dark, t), mix(self.mid, other.mid, t),
                   mix(self.light, other.light, t), mix(self.deep, other.deep, t),
                   mix(self.rim, other.rim, t), mix(self.outline, other.outline, t))

    def tinted(self, rgb, t):
        rgb = np.asarray(rgb, F32)
        return Pal(mix(self.dark, rgb, t), mix(self.mid, rgb, t), mix(self.light, rgb, t),
                   mix(self.deep, rgb, t), mix(self.rim, rgb, t), self.outline)


def ramp(t, stops):
    """t: HxW, stops: [(pos, rgb)] -> HxWx3"""
    out = np.empty(t.shape + (3,), F32)
    pos = [s[0] for s in stops]
    for c in range(3):
        out[..., c] = np.interp(t, pos, [s[1][c] for s in stops])
    return out


def shade(n, pal, wrap=0.4, spec=0.55, spec_pow=38.0, rim=0.35, occl=None, spec_mask=None,
          sheen=0.0):
    nx, ny, nz = n
    ndl = nx * LIGHT[0] + ny * LIGHT[1] + nz * LIGHT[2]
    diff = sat((ndl + wrap) / (1.0 + wrap))
    if occl is not None:
        diff = diff * (1.0 - occl)
    col = ramp(diff, [(0.0, pal.deep), (0.38, pal.dark), (0.72, pal.mid), (1.0, pal.light)])
    # bounce / rim light on the side facing away from the key light
    fres = (1.0 - sat(nz)) ** 2.2
    away = sat(-(nx * LIGHT[0] + ny * LIGHT[1]) * 1.3)
    col += (pal.rim[None, None, :] * (fres * away * rim)[..., None])
    # broad sheen
    if sheen:
        col += (sat(ndl) ** 6 * sheen)[..., None]
    # specular
    ndh = sat(nx * HALF[0] + ny * HALF[1] + nz * HALF[2])
    s = ndh ** spec_pow * spec
    if spec_mask is not None:
        s = s * spec_mask
    col += s[..., None]
    return col


def gloss_spot(cx, cy, rx, ry, ang, inside_sdf, margin=0.03, soft=0.35, strength=0.85):
    """Painted glossy highlight, clipped inside a shape."""
    d = sd_ellipse(cx, cy, rx, ry, ang)
    a = smoothstep(0.0, -min(rx, ry) * soft * 2.0, d)
    inner = smoothstep(-margin * 0.3, -margin, inside_sdf)
    return a * inner * strength


# --------------------------------------------------------------------------- canvas

class Canvas:
    """Premultiplied RGBA float canvas at working resolution."""

    def __init__(self):
        self.rgb = G.zeros(3)
        self.a = G.zeros()

    def over(self, col, alpha):
        alpha = sat(alpha)
        if col.ndim == 1:
            col = np.broadcast_to(col, self.rgb.shape)
        self.rgb = col * alpha[..., None] + self.rgb * (1.0 - alpha[..., None])
        self.a = alpha + self.a * (1.0 - alpha)

    def add(self, col, amount):
        """additive light, clipped to existing alpha"""
        if col.ndim == 1:
            col = col[None, None, :]
        self.rgb = self.rgb + col * (amount * self.a)[..., None]

    def darken(self, amount, color=None):
        amount = sat(amount)
        if color is None:
            self.rgb = self.rgb * (1.0 - amount)[..., None]
        else:
            tgt = color[None, None, :] * self.a[..., None]
            self.rgb = mix(self.rgb, tgt, amount[..., None])

    def cast_shadow(self, alpha_src, dx=0.025, dy=-0.035, sigma=0.022, strength=0.4):
        s = blur(shift(alpha_src, dx, dy), sigma)
        self.darken(s * strength)

    def under(self, other):
        """put `other` canvas beneath this one"""
        self.rgb = self.rgb + other.rgb * (1.0 - self.a[..., None])
        self.a = self.a + other.a * (1.0 - self.a)

    def copy(self):
        c = Canvas.__new__(Canvas)
        c.rgb = self.rgb.copy()
        c.a = self.a.copy()
        return c

    def transformed(self, scale=1.0, dx=0.0, dy=0.0, ang=0.0):
        n = G.n
        cx = n * 0.5
        M = cv2.getRotationMatrix2D((cx, cx), math.degrees(ang), scale)
        M[0, 2] += dx / G.px
        M[1, 2] += -dy / G.px
        interp = cv2.INTER_AREA if scale < 1 else cv2.INTER_LINEAR
        c = Canvas.__new__(Canvas)
        c.rgb = cv2.warpAffine(self.rgb, M, (n, n), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
        c.a = cv2.warpAffine(self.a, M, (n, n), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
        if scale < 0.8:
            # pre-filter to avoid aliasing on strong downscale
            pass
        return c

    def clip(self, mask):
        self.rgb = self.rgb * mask[..., None]
        self.a = self.a * mask

    def silhouette_sdf(self, thr=0.5):
        return sd_from_mask(self.a > thr)


def with_outline_and_shadow(obj, outline_col, outline_w=0.022, shadow=0.35,
                            shadow_dx=0.0, shadow_dy=-0.045, shadow_sigma=0.03,
                            outline_alpha=0.9):
    """Wrap an object canvas with a darker outline and a soft drop shadow."""
    base = Canvas()
    sil = obj.silhouette_sdf(0.5)
    if shadow > 0:
        sh = blur(shift(cov(sil - outline_w * 0.6), shadow_dx, shadow_dy), shadow_sigma)
        base.over(hexc('#240a2e'), sh * shadow)
    if outline_w > 0:
        base.over(outline_col, cov(sil - outline_w) * outline_alpha)
    obj2 = obj.copy()
    obj2.under(base)
    return obj2


# --------------------------------------------------------------------------- output

def downsample(canvas, ss):
    n = G.n
    o = n // ss
    prgb = canvas.rgb.reshape(o, ss, o, ss, 3).mean(axis=(1, 3))
    a = canvas.a.reshape(o, ss, o, ss).mean(axis=(1, 3))
    return prgb, a


def to_rgba8(prgb, a, dilate=True):
    a = sat(a)
    rgb = np.where(a[..., None] > 1e-4, prgb / np.maximum(a[..., None], 1e-4), 0.0)
    rgb = sat(rgb)
    if dilate:
        empty = a < (1.0 / 255.0)
        if empty.any() and (~empty).any():
            _, (iy, ix) = ndimage.distance_transform_edt(empty, return_indices=True)
            rgb = rgb[iy, ix]
    out = np.dstack([rgb, a])
    return (out * 255.0 + 0.5).astype(np.uint8)
