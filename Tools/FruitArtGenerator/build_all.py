"""
Regenerates the whole Fruit Blast art pack: board pieces, VFX sprites, atlases and
their .meta files (GUIDs and sprite IDs are stable, so existing references survive).

    python build_all.py            # everything
    python build_all.py --pieces   # only the board pieces
    python build_all.py --fx       # only the VFX atlas

Needs Python 3.9+ with numpy, scipy, opencv-python and pillow.
Renders land in ./out (git-ignored); the atlases are written to Assets/Content/FruitArt.
"""
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(os.path.dirname(HERE))          # <project>/Tools/FruitArtGenerator
ART_DIR = os.path.join(PROJECT, 'Assets', 'Content', 'FruitArt')
OUT = os.path.join(HERE, 'out')


def run(*args):
    print('>', ' '.join(args), flush=True)
    subprocess.check_call([sys.executable, *args], cwd=HERE)


if __name__ == '__main__':
    only_pieces = '--pieces' in sys.argv
    only_fx = '--fx' in sys.argv
    if not only_fx:
        run('build_pieces.py', OUT)
    if not only_pieces:
        run('build_fx.py', OUT)
    # export needs both render sets; reuse whatever is already in ./out
    if os.path.isdir(os.path.join(OUT, 'pieces')) and os.path.exists(os.path.join(OUT, 'fx_layout.json')):
        run('export_unity.py', OUT, ART_DIR)
    else:
        print('Render both sets once (python build_all.py) before exporting.')
