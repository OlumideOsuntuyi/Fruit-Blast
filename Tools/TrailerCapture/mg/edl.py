"""The trailer edit: segments on the music's bar grid, with gameplay sources and in-points.

python edl.py  -> writes edl.json and prepares clips/ (Blender textures + SFX stems per use)
"""
import json, os, subprocess, sys

ROOT = os.path.join(os.environ['WORK'], 'mg')   # outputs live in the work folder, not the repo
TR = os.path.join(os.environ['WORK'], 'capture')
FF = os.environ.get('FFMPEG', 'ffmpeg')
FPS = 60
BAR = 60 / 122.70 * 4          # 1.956 s
T0 = 0.122                     # first beat

# where the best take of each clip lives
SRC = {}
for d in ('full', 'fix1', 'fix2', 'fix3', 'full2', 'full3', 'full4', 'full5'):
    p = os.path.join(TR, d)
    if os.path.isdir(p):
        for f in os.listdir(p):
            if f.endswith('.audio.json'):
                SRC[f[:-11]] = d


def bars(n):
    return n * BAR


# segment boundaries in seconds (bar starts from the analysis: 5.99 7.95 ... 51.0)
def at(bar_index):
    return round(T0 + bar_index * BAR, 3)


SEGS = [
    # name, start, end, uses: [(clip, in_seconds, duration_seconds, slot)]
    ('open', 0.0, at(4), []),
    ('swipe', at(4), at(7), [('S02_first_matches', 0.75, at(7) - at(4), 'phone')]),
    ('specials', at(7), at(11), [
        ('S03_stitched', 2.20, BAR, 'full'),
        ('S04_jam_jar', 3.30, BAR, 'full'),
        ('S05_bee', 2.25, BAR, 'full'),
        ('S06_basket', 2.30, BAR, 'full')]),
    ('combos', at(11), at(13), [
        ('S07_combo_line_jar', 0.90, BAR, 'phone'),
        ('S08_combo_line_line', 1.05, BAR, 'phone')]),
    ('levels', at(13), at(16), [
        ('S18_world_meadow', 0.80, BAR / 2, 'phone'),
        ('S18_world_beach', 0.80, BAR / 2, 'phone'),
        ('S18_world_orchard', 0.90, BAR / 2, 'phone'),
        ('S18_world_pier', 0.90, BAR / 2, 'phone'),
        ('S14_conveyor', 4.35, BAR / 2, 'phone'),
        ('S15_river', 0.60, BAR / 2, 'phone')]),
    ('climax', at(16), at(18), [('S09_basket_basket', 0.95, 2 * BAR, 'full')]),
    ('modes', at(18), at(20), [
        ('S11_liquid', 1.00, 2 * BAR, 'phoneL'),
        ('S16_gravity', 0.90, 2 * BAR, 'phoneC'),
        ('S17_freedom', 0.60, 2 * BAR, 'phoneR')]),
    ('obstacles', at(20), at(22), [
        ('S12_obstacles', 0.55, BAR, 'full'),
        ('S13_ice', 1.00, BAR, 'full')]),
    ('friends', at(22), at(24), [('S21_friends', 0.55, 2 * BAR, 'phone')]),
    ('win', at(24), at(26), []),          # filled from the S20 marks below
    ('end', at(26), 60.0, [('S18_world_meadow', 0.0, 60.0 - at(26), 'phone')]),
]


def marks(clip):
    m = json.load(open(os.path.join(TR, SRC[clip], clip + '.audio.json')))
    out = []
    for s in m['marks']:
        f, t, what = s.split(' | ')
        out.append((float(t), what))
    return out, m['frames'] / FPS


RULES = {
    'S02_first_matches': ('swap', 1, -0.45),
    'S03_stitched': ('swap', 2, -0.55), 'S04_jam_jar': ('swap', 2, -0.55),
    'S05_bee': ('swap', 2, -0.50), 'S06_basket': ('swap', 2, -0.50),
    'S07_combo_line_jar': ('combined', 1, -0.45), 'S08_combo_line_line': ('combined', 1, -0.45),
    'S09_basket_basket': ('combined', 1, -0.45),
    'S14_conveyor': ('combined', 1, -0.40),
    'S18_world_meadow': ('swap', 1, -0.30), 'S18_world_beach': ('swap', 1, -0.30),
    'S18_world_orchard': ('swap', 1, -0.30), 'S18_world_pier': ('swap', 1, -0.30), 'S15_river': ('swap', 1, -0.30),
    'S11_liquid': ('swap', 1, -0.30), 'S16_gravity': ('swap', 1, -0.30), 'S17_freedom': ('swap', 1, -0.30),
    'S12_obstacles': ('swap', 1, -0.30), 'S13_ice': ('swap', 1, -0.30),
}


def rule_in(clip, fallback):
    if clip not in RULES:
        return fallback, None
    kind, nth, off = RULES[clip]
    mk, dur = marks(clip)
    ts = [t for t, w in mk if w.startswith(kind)]
    if len(ts) < nth and kind == 'combined':
        ts = [t for t, w in mk if w.startswith('swap')]
    if len(ts) < nth:
        return fallback, None
    t = ts[nth - 1]
    return max(0.0, t + off), t


def plan():
    # win: the last of the Fruit Frenzy, then the results card
    mk, dur = marks('S20_win_frenzy_results')
    res = next(t for t, w in mk if w.startswith('results open'))
    bonus = next((t for t, w in mk if w.startswith('bonus round')), res - 4.0)
    a = 1.55
    frenzy_in = max(bonus + 0.4, res - 3.2)
    win = [('S20_win_frenzy_results', frenzy_in, a, 'full'),
           ('S20_win_frenzy_results', res + 0.35, (at(26) - at(24)) - a, 'full')]
    segs = []
    for name, s, e, uses in SEGS:
        if name == 'win':
            uses = win
        t = 0.0
        items = []
        for clip, cin, d, slot in uses:
            event = None
            if name not in ('win', 'end'):
                cin, event = rule_in(clip, cin)
            items.append({'clip': clip, 'src': SRC[clip], 'in': round(cin, 3), 'dur': round(d, 3),
                          'event': None if event is None else round(event - cin, 3),
                          'at': round(t, 3), 'slot': slot,
                          'file': f'{name}_{len(items):02d}_{clip}.mp4'})
            if slot not in ('phoneL', 'phoneC', 'phoneR'):
                t += d
        segs.append({'name': name, 'start': s, 'end': e, 'frames': int(round(e * FPS)) - int(round(s * FPS)), 'f0': int(round(s * FPS)), 'uses': items})
    return segs


def prep(segs):
    os.makedirs(os.path.join(ROOT, 'clips'), exist_ok=True)
    for sg in segs:
        for u in sg['uses']:
            src = os.path.join(TR, 'mixed', u['clip'], u['clip'] + '.mp4')
            out = os.path.join(ROOT, 'clips', u['file'])
            n = int(round(u['dur'] * FPS)) + 2
            # Blender texture: H.264 8-bit (dithered by the capture), 860 x 1864
            subprocess.run([FF, '-y', '-v', 'error', '-ss', f"{u['in']:.4f}", '-i', src, '-frames:v', str(n),
                            '-vf', 'scale=860:1864:flags=lanczos', '-c:v', 'libx264', '-preset', 'slow', '-crf', '12',
                            '-pix_fmt', 'yuv420p', '-an', out], check=True)
            # the game's SFX stem for the same span (the music stem stays out: the trailer has its own)
            stem = os.path.join(TR, 'mixed', u['clip'], 'stems', u['clip'] + '_sfx.wav')
            if os.path.exists(stem):
                subprocess.run([FF, '-y', '-v', 'error', '-ss', f"{u['in']:.4f}", '-t', f"{u['dur']:.4f}", '-i', stem,
                                '-c:a', 'pcm_s24le', out[:-4] + '_sfx.wav'], check=True)
            print('prepared', u['file'])


if __name__ == '__main__':
    segs = plan()
    json.dump(segs, open(os.path.join(ROOT, 'edl.json'), 'w'), indent=1)
    total = sum(s['frames'] for s in segs)
    print('segments', len(segs), 'frames', total, '=', total / FPS, 's')
    for s in segs:
        print(f"  {s['name']:10s} {s['start']:6.2f}-{s['end']:6.2f} ({s['frames']} f) " + ', '.join(f"{u['clip']}@{u['in']}" for u in s['uses']))
    if '--prep' in sys.argv:
        prep(segs)
