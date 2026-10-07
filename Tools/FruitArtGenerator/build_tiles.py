"""
Renders the board-tile art (blockers, ice / chain overlays, juice stains, markers, HUD icons,
stream water) and exports it straight into Assets/Resources/TileArt, with .meta files.

    python build_tiles.py [out_dir] [--only name1,name2] [--no-export]

Sprites are 256 px per board cell (same scale as the fruit pieces). Renders land in
<out_dir>/tiles plus a review sheet <out_dir>/tiles_sheet.png.
"""
import os
import sys
import time
from multiprocessing import Pool

import numpy as np
from PIL import Image

import fxcore
fxcore.use_grid(1024)
import tiles as T  # noqa: E402
import export_unity as X  # noqa: E402

SS = 4
CELL = 256
COLS = 8
HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))
TILE_DIR = os.path.join(PROJECT, 'Assets', 'Resources', 'TileArt')
PIECES_PNG = os.path.join(PROJECT, 'Assets', 'Content', 'FruitArt', 'FruitPieces.png')


def work(args):
    name, out_dir = args
    t = time.time()
    factory, outline = next((f, o) for n, f, o in T.catalogue() if n == name)
    cv = factory()
    if outline is not None:
        cv = fxcore.with_outline_and_shadow(cv, outline, outline_w=0.024, shadow=0.35)
    prgb, a = fxcore.downsample(cv, SS)
    Image.fromarray(fxcore.to_rgba8(prgb, a), 'RGBA').save(os.path.join(out_dir, name + '.png'))
    return name, time.time() - t


def water_meta(guid, ppu=256):
    """Single sprite, full-rect mesh, repeat wrap: the stream shader scrolls its UVs."""
    text = X.texture_meta(guid, [], ppu, mipmaps=True, filter_mode=2, mip_bias=0, mesh_type=0, max_size=256)
    text = text.replace('  spriteMode: 2', '  spriteMode: 1')
    # a single sprite has no sheet entries: empty YAML collections must be written inline
    text = text.replace('  internalIDToNameTable:\n', '  internalIDToNameTable: []\n')
    text = text.replace('    sprites:\n    outline: []', '    sprites: []\n    outline: []')
    text = text.replace('    nameFileIdTable:\n', '    nameFileIdTable: {}\n')
    text = text.replace('    wrapU: 1\n    wrapV: 1\n    wrapW: 1', '    wrapU: 0\n    wrapV: 0\n    wrapW: 0')
    return text


def export(render_dir):
    os.makedirs(TILE_DIR, exist_ok=True)
    X.folder_meta(TILE_DIR)
    names = [n for n, _, _ in T.catalogue()]
    rows = (len(names) + COLS - 1) // COLS
    W, H = COLS * CELL, rows * CELL
    atlas = np.zeros((H, W, 4), np.uint8)
    sprites = []
    for i, name in enumerate(names):
        r, c = divmod(i, COLS)
        img = np.array(Image.open(os.path.join(render_dir, name + '.png')).convert('RGBA'))
        x, y = c * CELL, r * CELL
        atlas[y:y + CELL, x:x + CELL] = img
        sprites.append((name, x, H - y - CELL, CELL, CELL))
    atlas = X.dilate(atlas)
    png = os.path.join(TILE_DIR, 'FruitTiles.png')
    guid = X.existing_guid(png + '.meta') or X.stable_guid('TileArt/FruitTiles.png')
    meta = X.texture_meta(guid, sprites, X.PIECES_PPU, mipmaps=True, filter_mode=2, mip_bias=-0.5,
                          mesh_type=1, max_size=2048)
    X.write_texture(png, atlas, meta)

    wpng = os.path.join(TILE_DIR, 'StreamWater.png')
    wguid = X.existing_guid(wpng + '.meta') or X.stable_guid('TileArt/StreamWater.png')
    img = np.array(Image.open(os.path.join(render_dir, 'water.png')).convert('RGBA'))
    X.write_texture(wpng, img, water_meta(wguid))
    print('tiles', guid, len(sprites), 'sprites;', 'water', wguid)


def fruit(name):
    """Crop one fruit from the exported pieces atlas (for the review sheet)."""
    if not os.path.exists(PIECES_PNG):
        return None
    lay = {n: (c, r) for n, c, r in X.pieces_layout()}
    if name not in lay:
        return None
    c, r = lay[name]
    im = Image.open(PIECES_PNG).convert('RGBA')
    return im.crop((c * CELL, r * CELL, c * CELL + CELL, r * CELL + CELL))


def review_sheet(render_dir, path):
    names = [n for n, _, _ in T.catalogue()]
    tiles = {n: Image.open(os.path.join(render_dir, n + '.png')).convert('RGBA') for n in names}
    water = Image.open(os.path.join(render_dir, 'water.png')).convert('RGBA')
    combos = [
        ('apple_normal', None, 'ice_3'), ('grapes_normal', None, 'ice_2'), ('orange_normal', None, 'ice_1'),
        ('blueberry_normal', None, 'chain_2'), ('pineapple_normal', None, 'chain_1'),
        ('cucumber_normal', 'stain_2', None), ('apple_normal', 'stain_1', None), ('grapes_normal', 'water', 'arrow'),
    ]
    rows = (len(names) + COLS - 1) // COLS + 1 + 1
    sheet = Image.new('RGBA', (COLS * CELL, rows * CELL), (48, 28, 78, 255))
    for r in range(rows):
        for c in range(COLS):
            shade = (62, 38, 98, 255) if (r + c) % 2 == 0 else (54, 32, 88, 255)
            sheet.paste(Image.new('RGBA', (CELL, CELL), shade), (c * CELL, r * CELL))
    for i, n in enumerate(names):
        r, c = divmod(i, COLS)
        sheet.alpha_composite(tiles[n], (c * CELL, r * CELL))
    base = ((len(names) + COLS - 1) // COLS) * CELL
    for i, (f, under, over) in enumerate(combos):
        x = i * CELL
        if under == 'water':
            sheet.alpha_composite(water, (x, base))
        elif under:
            sheet.alpha_composite(tiles[under], (x, base))
        fr = fruit(f)
        if fr is not None:
            sheet.alpha_composite(fr, (x, base))
        if over == 'arrow':
            a = tiles['arrow'].resize((96, 96), Image.LANCZOS)
            a.putalpha(a.getchannel('A').point(lambda v: int(v * 0.5)))
            sheet.alpha_composite(a, (x + CELL - 104, base + 80))
        elif over:
            sheet.alpha_composite(tiles[over], (x, base))
    # a 3x2 channel of water to check the seams
    wrow = base + CELL
    for i in range(COLS):
        sheet.alpha_composite(water, (i * CELL, wrow))
    sheet.save(path)
    sheet.resize((sheet.size[0] // 2, sheet.size[1] // 2), Image.LANCZOS).save(path.replace('.png', '_half.png'))


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith('--') else os.path.join(HERE, 'out')
    only = None
    for a in sys.argv:
        if a.startswith('--only='):
            only = set(a.split('=', 1)[1].split(','))
    tdir = os.path.join(out, 'tiles')
    os.makedirs(tdir, exist_ok=True)
    names = [n for n, _, _ in T.catalogue() if only is None or n in only or n.split('_')[0] in only]
    t0 = time.time()
    if names:
        with Pool(min(len(names), int(os.environ.get('FB_WORKERS', '6')), os.cpu_count() or 4)) as pool:
            for name, dt in pool.imap_unordered(work, [(n, tdir) for n in names]):
                print(f'{name:16s} {dt:5.1f}s', flush=True)
    Image.fromarray(T.water(), 'RGBA').save(os.path.join(tdir, 'water.png'))
    if all(os.path.exists(os.path.join(tdir, n + '.png')) for n, _, _ in T.catalogue()):
        review_sheet(tdir, os.path.join(out, 'tiles_sheet.png'))
        if '--no-export' not in sys.argv:
            export(tdir)
    print('total', round(time.time() - t0, 1), 's')
