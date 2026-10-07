"""
Renders every board piece to <out>/pieces/<name>.png (256 px, straight alpha, colour-dilated)
and a review contact sheet.

    python build_pieces.py [out_dir] [--only name1,name2]
"""
import os
import sys
import time
from multiprocessing import Pool

import numpy as np
from PIL import Image

import fxcore
fxcore.use_grid(1024)
import fruits as F  # noqa: E402
import specials as S  # noqa: E402
import farm_specials as FS  # noqa: E402

SS = 4
VARIANTS = ['normal', 'stripeH', 'stripeV', 'bomb', 'fish', 'target', 'locked']


def job_list():
    jobs = []
    for fruit in F.FRUIT_ORDER:
        for v in VARIANTS:
            jobs.append((fruit, v))
    jobs.append(('colorbomb', 'colorbomb'))
    return jobs


def render(fruit, variant):
    if fruit == 'colorbomb':
        cv = FS.basket()                          # harvest basket
        outline = FS.WICKER.outline
    else:
        fn = getattr(F, fruit)
        pal = F.BODY_PAL[fruit]
        outline = pal.outline
        if variant == 'normal':
            cv = fn()
        elif variant == 'stripeH':
            cv = FS.stitched(fn, pal, 'h')          # stitched fruit: the seam unzips the row
        elif variant == 'stripeV':
            cv = FS.stitched(fn, pal, 'v')
        elif variant == 'bomb':
            cv = FS.jam_jar(fn, pal)                # jam jar
        elif variant == 'fish':
            cv = FS.bee(fruit)                      # bee
        elif variant == 'target':
            return S.target(fn, pal), None          # already outlined inside
        elif variant == 'locked':
            cv = S.locked(fn, pal)
            outline = S.ICE.outline
        else:
            raise ValueError(variant)
    return cv, outline


def work(args):
    fruit, variant, out_dir = args
    t = time.time()
    cv, outline = render(fruit, variant)
    if outline is not None:
        cv = fxcore.with_outline_and_shadow(cv, outline, outline_w=0.024, shadow=0.35)
    prgb, a = fxcore.downsample(cv, SS)
    img = fxcore.to_rgba8(prgb, a)
    name = f'{fruit}_{variant}' if fruit != 'colorbomb' else 'colorbomb'
    Image.fromarray(img, 'RGBA').save(os.path.join(out_dir, name + '.png'))
    return name, time.time() - t


def contact_sheet(out_dir, sheet_path):
    names = [f'{f}_{v}' for f in F.FRUIT_ORDER for v in VARIANTS] + ['colorbomb']
    cols = len(VARIANTS)
    rows = len(F.FRUIT_ORDER) + 1
    cell = 256
    sheet = Image.new('RGBA', (cols * cell, rows * cell), (48, 28, 78, 255))
    # checker board like the game board
    for r in range(rows):
        for c in range(cols):
            shade = (62, 38, 98, 255) if (r + c) % 2 == 0 else (54, 32, 88, 255)
            sheet.paste(Image.new('RGBA', (cell, cell), shade), (c * cell, r * cell))
    for i, nm in enumerate(names):
        p = os.path.join(out_dir, nm + '.png')
        if not os.path.exists(p):
            continue
        im = Image.open(p)
        r, c = divmod(i, cols)
        sheet.alpha_composite(im, (c * cell, r * cell))
    sheet.save(sheet_path)
    sheet.resize((sheet.size[0] // 2, sheet.size[1] // 2), Image.LANCZOS).save(sheet_path.replace('.png', '_half.png'))


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith('--') else 'out'
    only = None
    for a in sys.argv:
        if a.startswith('--only='):
            only = set(a.split('=', 1)[1].split(','))
    pdir = os.path.join(out, 'pieces')
    os.makedirs(pdir, exist_ok=True)
    jobs = [(f, v, pdir) for f, v in job_list()
            if only is None or f in only or v in only or f'{f}_{v}' in only]
    t0 = time.time()
    workers = int(os.environ.get("FB_WORKERS", "6"))   # each worker holds ~1 GB of float canvases
    with Pool(min(len(jobs), workers, os.cpu_count() or 4)) as pool:
        for name, dt in pool.imap_unordered(work, jobs):
            print(f'{name:28s} {dt:5.1f}s', flush=True)
    contact_sheet(pdir, os.path.join(out, 'pieces_sheet.png'))
    print('total', round(time.time() - t0, 1), 's')
