"""
Renders the VFX sprites and packs them into one atlas.

    python build_fx.py [out_dir]

Writes <out>/FruitFX.png, <out>/fx_layout.json (image-space rects) and a preview.
"""
import json
import os
import sys
import time
from multiprocessing import Pool

import numpy as np
from PIL import Image, ImageDraw

import fxcore
import fx

ATLAS = 1024
PAD = 4


def work(item):
    name, fn = item
    t = time.time()
    prgb, a = fn()
    img = fxcore.to_rgba8(prgb, a)
    return name, img, time.time() - t


def pack(sprites):
    """Shelf packer: tallest first. Returns {name: (x, y, w, h)} in image space (y down)."""
    order = sorted(sprites.items(), key=lambda kv: (-kv[1].shape[0], -kv[1].shape[1]))
    rects = {}
    x = y = shelf_h = 0
    for name, img in order:
        h, w = img.shape[:2]
        if x + w > ATLAS:
            x = 0
            y += shelf_h + PAD
            shelf_h = 0
        if y + h > ATLAS:
            raise RuntimeError('atlas overflow at ' + name)
        rects[name] = (x, y, w, h)
        x += w + PAD
        shelf_h = max(shelf_h, h)
    return rects


def main(out):
    os.makedirs(out, exist_ok=True)
    t0 = time.time()
    with Pool(min(len(fx.REGISTRY), os.cpu_count() or 4)) as pool:
        results = pool.map(work, fx.REGISTRY)
    sprites = {}
    for name, img, dt in results:
        sprites[name] = img
        print(f'{name:16s} {img.shape[1]}x{img.shape[0]}  {dt:4.1f}s')
    rects = pack(sprites)
    atlas = np.zeros((ATLAS, ATLAS, 4), np.uint8)
    for name, (x, y, w, h) in rects.items():
        atlas[y:y + h, x:x + w] = sprites[name]
    # dilate colour into the transparent gutters so filtering never pulls in black
    a = atlas[..., 3].astype(np.float32) / 255.0
    rgb = atlas[..., :3].astype(np.float32) / 255.0
    from scipy import ndimage
    empty = a < (1.0 / 255.0)
    _, (iy, ix) = ndimage.distance_transform_edt(empty, return_indices=True)
    rgb = rgb[iy, ix]
    atlas[..., :3] = (rgb * 255 + 0.5).astype(np.uint8)
    Image.fromarray(atlas, 'RGBA').save(os.path.join(out, 'FruitFX.png'))
    with open(os.path.join(out, 'fx_layout.json'), 'w') as f:
        json.dump({'size': ATLAS, 'rects': rects}, f, indent=1)
    # preview on a dark board colour with labels
    prev = Image.new('RGBA', (ATLAS, ATLAS), (40, 22, 60, 255))
    prev.alpha_composite(Image.fromarray(atlas, 'RGBA'))
    dr = ImageDraw.Draw(prev)
    for name, (x, y, w, h) in rects.items():
        dr.rectangle([x, y, x + w - 1, y + h - 1], outline=(255, 255, 255, 40))
        dr.text((x + 2, y + 1), name, fill=(255, 220, 90, 255))
    prev.save(os.path.join(out, 'fx_preview.png'))
    print('packed', len(rects), 'sprites in', round(time.time() - t0, 1), 's')


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else 'out')
