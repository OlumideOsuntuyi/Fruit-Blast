"""Tileable 256 px material textures for the farm UI (paper, kraft, felt).

They are multiplied over flat SDF fills (SDFFillSettings.textureTile), so each one is mostly
light grey-white with the grain as darker detail; the colour comes from the fill.

    python ui_textures.py   ->  Assets/Resources/FarmUI/Textures/*.png
"""
import os

import numpy as np
from PIL import Image

SIZE = 256
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Resources', 'FarmUI', 'Textures')
rng = np.random.default_rng(20260930)


def tile_noise(scale, octaves=4, persistence=0.55):
    """Periodic value noise: random lattice with wrap-around, bicubic-ish smoothing via FFT blur."""
    out = np.zeros((SIZE, SIZE))
    amp, total = 1.0, 0.0
    for o in range(octaves):
        cells = max(2, int(scale * (2 ** o)))
        lattice = rng.random((cells, cells))
        # upsample with wrap using cosine interpolation
        ys = np.linspace(0, cells, SIZE, endpoint=False)
        y0 = np.floor(ys).astype(int)
        fy = ys - y0
        fy = (1 - np.cos(fy * np.pi)) * 0.5
        y1 = (y0 + 1) % cells
        rows = lattice[y0] * (1 - fy)[:, None] + lattice[y1] * fy[:, None]
        cols = rows[:, y0] * (1 - fy)[None, :] + rows[:, y1] * fy[None, :]
        out += cols * amp
        total += amp
        amp *= persistence
    return out / total


def fibres(count, length, width, strength):
    """Short curly fibres wrapped around the tile edges."""
    img = np.zeros((SIZE, SIZE))
    for _ in range(count):
        x, y = rng.random() * SIZE, rng.random() * SIZE
        a = rng.random() * np.pi * 2
        curl = (rng.random() - 0.5) * 0.06
        n = int(length * (0.5 + rng.random()))
        for _ in range(n):
            xi, yi = int(x) % SIZE, int(y) % SIZE
            for dx in range(-width, width + 1):
                img[yi, (xi + dx) % SIZE] += strength
            x += np.cos(a)
            y += np.sin(a)
            a += curl
    return np.clip(img, 0, 1)


def save(name, arr):
    os.makedirs(OUT, exist_ok=True)
    a = np.clip(arr, 0, 1)
    rgb = (np.stack([a, a, a], axis=-1) * 255).astype(np.uint8)
    Image.fromarray(rgb, 'RGB').save(os.path.join(OUT, name + '.png'))
    print('wrote', name)


def paper():
    base = 0.93 + (tile_noise(3, 5) - 0.5) * 0.10
    grain = (tile_noise(40, 2) - 0.5) * 0.08
    fib = fibres(70, 14, 0, 0.035)
    return base + grain - fib


def kraft():
    base = 0.90 + (tile_noise(4, 5) - 0.5) * 0.14
    grain = (tile_noise(55, 2) - 0.5) * 0.10
    fib = fibres(160, 12, 0, 0.045)
    speck = (rng.random((SIZE, SIZE)) > 0.996) * 0.25
    return base + grain - fib - speck


def felt():
    base = 0.88 + (tile_noise(6, 5) - 0.5) * 0.16
    fuzz = (tile_noise(70, 3) - 0.5) * 0.22
    fib = fibres(700, 10, 0, 0.06)
    return base + fuzz - fib


if __name__ == '__main__':
    save('paper', paper())
    save('kraft', kraft())
    save('felt', felt())
