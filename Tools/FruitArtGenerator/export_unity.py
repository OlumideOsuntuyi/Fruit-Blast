"""
Assembles the rendered sprites into Unity-ready atlases and writes their .meta files.

    python export_unity.py <render_out_dir> <unity_art_dir>

GUIDs are kept if a .meta already exists, otherwise derived from the asset name, so
re-running this never breaks references. Sprite internal IDs are derived from the
sprite names, so MatchItem references survive a regeneration too.
"""
import hashlib
import json
import os
import re
import struct
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

import fruits as F

CELL = 256
PIECES_SIZE = 2048
PIECES_PPU = 46.08          # 256 px == one board cell (item root 0.3 x icon 0.6 => 0.18 scale)
VARIANTS = ['normal', 'stripeH', 'stripeV', 'bomb', 'fish', 'target', 'locked']


# ------------------------------------------------------------------ ids

def stable_guid(key):
    return hashlib.md5(('FruitBlast/' + key).encode()).hexdigest()


def existing_guid(meta_path):
    if os.path.exists(meta_path):
        m = re.search(r'^guid: ([0-9a-f]{32})', open(meta_path, encoding='utf-8').read(), re.M)
        if m:
            return m.group(1)
    return None


def internal_id(name):
    v = struct.unpack('<q', hashlib.md5(('sprite:' + name).encode()).digest()[:8])[0]
    return v if v != 0 else 1


def sprite_id(iid):
    b = struct.pack('<q', iid) + bytes([0x80, 0, 0, 0, 0, 0, 0, 0])
    return ''.join(f'{x & 0xF:x}{x >> 4:x}' for x in b)


# ------------------------------------------------------------------ meta writer

def texture_meta(guid, sprites, ppu, mipmaps, filter_mode, mip_bias, mesh_type, max_size):
    """sprites: list of (name, x, y, w, h) with Unity (bottom-left) rects."""
    L = []
    w = L.append
    w('fileFormatVersion: 2')
    w(f'guid: {guid}')
    w('TextureImporter:')
    w('  internalIDToNameTable:')
    for name, *_ in sprites:
        w('  - first:')
        w(f'      213: {internal_id(name)}')
        w(f'    second: {name}')
    w('  externalObjects: {}')
    w('  serializedVersion: 13')
    w('  mipmaps:')
    w('    mipMapMode: 0')
    w(f'    enableMipMap: {1 if mipmaps else 0}')
    w('    sRGBTexture: 1')
    w('    linearTexture: 0')
    w('    fadeOut: 0')
    w('    borderMipMap: 0')
    w('    mipMapsPreserveCoverage: 0')
    w('    alphaTestReferenceValue: 0.5')
    w('    mipMapFadeDistanceStart: 1')
    w('    mipMapFadeDistanceEnd: 3')
    w('  bumpmap:')
    w('    convertToNormalMap: 0')
    w('    externalNormalMap: 0')
    w('    heightScale: 0.25')
    w('    normalMapFilter: 0')
    w('    flipGreenChannel: 0')
    w('  isReadable: 0')
    w('  streamingMipmaps: 0')
    w('  streamingMipmapsPriority: 0')
    w('  vTOnly: 0')
    w('  ignoreMipmapLimit: 0')
    w('  grayScaleToAlpha: 0')
    w('  generateCubemap: 6')
    w('  cubemapConvolution: 0')
    w('  seamlessCubemap: 0')
    w('  textureFormat: 1')
    w(f'  maxTextureSize: {max_size}')
    w('  textureSettings:')
    w('    serializedVersion: 2')
    w(f'    filterMode: {filter_mode}')
    w('    aniso: 1')
    w(f'    mipBias: {mip_bias}')
    w('    wrapU: 1')
    w('    wrapV: 1')
    w('    wrapW: 1')
    w('  nPOTScale: 0')
    w('  lightmap: 0')
    w('  compressionQuality: 50')
    w('  spriteMode: 2')
    w('  spriteExtrude: 1')
    w(f'  spriteMeshType: {mesh_type}')
    w('  alignment: 0')
    w('  spritePivot: {x: 0.5, y: 0.5}')
    w(f'  spritePixelsToUnits: {ppu}')
    w('  spriteBorder: {x: 0, y: 0, z: 0, w: 0}')
    w('  spriteGenerateFallbackPhysicsShape: 0')
    w('  alphaUsage: 1')
    w('  alphaIsTransparency: 1')
    w('  spriteTessellationDetail: -1')
    w('  textureType: 8')
    w('  textureShape: 1')
    w('  singleChannelComponent: 0')
    w('  flipbookRows: 1')
    w('  flipbookColumns: 1')
    w('  maxTextureSizeSet: 0')
    w('  compressionQualitySet: 0')
    w('  textureFormatSet: 0')
    w('  ignorePngGamma: 0')
    w('  applyGammaDecoding: 0')
    w('  swizzle: 50462976')
    w('  cookieLightType: 0')
    w('  platformSettings:')
    for target in ('DefaultTexturePlatform', 'Standalone', 'Android', 'iPhone', 'WebGL'):
        w('  - serializedVersion: 4')
        w(f'    buildTarget: {target}')
        w(f'    maxTextureSize: {max_size}')
        w('    resizeAlgorithm: 0')
        w('    textureFormat: -1')
        w('    textureCompression: 1')
        w('    compressionQuality: 50')
        w('    crunchedCompression: 0')
        w('    allowsAlphaSplitting: 0')
        w('    overridden: 0')
        w('    ignorePlatformSupport: 0')
        w('    androidETC2FallbackOverride: 0')
        w('    forceMaximumCompressionQuality_BC6H_BC7: 0')
    w('  spriteSheet:')
    w('    serializedVersion: 2')
    w('    sprites:')
    for name, x, y, sw, sh in sprites:
        iid = internal_id(name)
        w('    - serializedVersion: 2')
        w(f'      name: {name}')
        w('      rect:')
        w('        serializedVersion: 2')
        w(f'        x: {x}')
        w(f'        y: {y}')
        w(f'        width: {sw}')
        w(f'        height: {sh}')
        w('      alignment: 0')
        w('      pivot: {x: 0.5, y: 0.5}')
        w('      border: {x: 0, y: 0, z: 0, w: 0}')
        w('      customData: ')
        w('      outline: []')
        w('      physicsShape: []')
        w('      tessellationDetail: -1')
        w('      bones: []')
        w(f'      spriteID: {sprite_id(iid)}')
        w(f'      internalID: {iid}')
        w('      vertices: []')
        w('      indices: ')
        w('      edges: []')
        w('      weights: []')
    w('    outline: []')
    w('    customData: ')
    w('    physicsShape: []')
    w('    bones: []')
    w(f'    spriteID: {stable_guid("sheet:" + guid)}')
    w('    internalID: 0')
    w('    vertices: []')
    w('    indices: ')
    w('    edges: []')
    w('    weights: []')
    w('    secondaryTextures: []')
    w('    spriteCustomMetadata:')
    w('      entries: []')
    w('    nameFileIdTable:')
    for name in sorted(n for n, *_ in sprites):
        w(f'      {name}: {internal_id(name)}')
    w('  mipmapLimitGroupName: ')
    w('  pSDRemoveMatte: 0')
    w('  userData: ')
    w('  assetBundleName: ')
    w('  assetBundleVariant: ')
    return '\n'.join(L) + '\n'


def dilate(atlas):
    a = atlas[..., 3].astype(np.float32) / 255.0
    empty = a < (1.0 / 255.0)
    if empty.any() and (~empty).any():
        _, (iy, ix) = ndimage.distance_transform_edt(empty, return_indices=True)
        atlas[..., :3] = atlas[iy, ix, :3]
    return atlas


def write_texture(png_path, img, meta_text):
    Image.fromarray(img, 'RGBA').save(png_path, optimize=True)
    with open(png_path + '.meta', 'w', encoding='utf-8', newline='\n') as f:
        f.write(meta_text)


# ------------------------------------------------------------------ pieces

def pieces_layout():
    """[(name, col, row)] with row 0 at the TOP of the image."""
    out = []
    for r, fruit in enumerate(F.FRUIT_ORDER):
        for c, v in enumerate(VARIANTS):
            out.append((f'{fruit}_{v}', c, r))
    out.append(('colorbomb', 7, 0))
    return out


def export_pieces(render_dir, art_dir):
    atlas = np.zeros((PIECES_SIZE, PIECES_SIZE, 4), np.uint8)
    sprites = []
    for name, c, r in pieces_layout():
        img = np.array(Image.open(os.path.join(render_dir, 'pieces', name + '.png')).convert('RGBA'))
        x, y = c * CELL, r * CELL
        atlas[y:y + CELL, x:x + CELL] = img
        sprites.append((name, x, PIECES_SIZE - y - CELL, CELL, CELL))
    atlas = dilate(atlas)
    png = os.path.join(art_dir, 'FruitPieces.png')
    guid = existing_guid(png + '.meta') or stable_guid('FruitPieces.png')
    meta = texture_meta(guid, sprites, PIECES_PPU, mipmaps=True, filter_mode=2, mip_bias=-0.5,
                        mesh_type=1, max_size=2048)
    write_texture(png, atlas, meta)
    return guid, sprites


def export_fx(render_dir, art_dir):
    lay = json.load(open(os.path.join(render_dir, 'fx_layout.json')))
    size = lay['size']
    img = np.array(Image.open(os.path.join(render_dir, 'FruitFX.png')).convert('RGBA'))
    sprites = []
    for name, (x, y, w, h) in sorted(lay['rects'].items()):
        sprites.append((name, x, size - y - h, w, h))
    png = os.path.join(art_dir, 'FruitFX.png')
    guid = existing_guid(png + '.meta') or stable_guid('FruitFX.png')
    meta = texture_meta(guid, sprites, 100, mipmaps=False, filter_mode=1, mip_bias=0,
                        mesh_type=0, max_size=1024)
    write_texture(png, img, meta)
    return guid, sprites


def folder_meta(path):
    meta = path + '.meta'
    if os.path.exists(meta):
        return
    rel = os.path.basename(path)
    with open(meta, 'w', encoding='utf-8', newline='\n') as f:
        f.write('fileFormatVersion: 2\n'
                f'guid: {stable_guid("folder:" + rel)}\n'
                'folderAsset: yes\n'
                'DefaultImporter:\n'
                '  externalObjects: {}\n'
                '  userData: \n'
                '  assetBundleName: \n'
                '  assetBundleVariant: \n')


if __name__ == '__main__':
    render_dir, art_dir = sys.argv[1], sys.argv[2]
    os.makedirs(art_dir, exist_ok=True)
    folder_meta(art_dir)
    pg, ps = export_pieces(render_dir, art_dir)
    fg, fs = export_fx(render_dir, art_dir)
    manifest = {
        'pieces': {'guid': pg, 'sprites': {n: internal_id(n) for n, *_ in ps}},
        'fx': {'guid': fg, 'sprites': {n: internal_id(n) for n, *_ in fs}},
    }
    with open(os.path.join(render_dir, 'unity_manifest.json'), 'w') as f:
        json.dump(manifest, f, indent=1)
    print('pieces', pg, len(ps), 'sprites')
    print('fx    ', fg, len(fs), 'sprites')
