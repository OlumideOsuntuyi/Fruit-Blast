"""Packages the trailer deliverables (everything except the masters, which assemble.py writes).

python deliver.py <deliver_dir>
"""
import csv, json, os, shutil, sys
from PIL import Image, ImageDraw

ROOT = os.path.join(os.environ['WORK'], 'mg')   # outputs live in the work folder, not the repo
TR = os.path.join(os.environ['WORK'], 'capture')
OUT = sys.argv[1]
EDL = json.load(open(os.path.join(ROOT, 'edl.json')))
ORDER = ('full', 'fix1', 'fix2', 'fix3', 'full2', 'full3', 'full4', 'full5')

# Which take of each clip is final (the mixed/ folder holds exactly those, with game audio)
DESC = {
    'S01_map_to_level': 'Map with progress, tap a level node, level-start card, tap Play, juice-pour transition, board drops in',
    'S02_first_matches': 'First swipes on a blob board with a river: cascades and combo words',
    'S03_stitched': 'Four in a row makes a stitched fruit, then it unzips a whole line (donut board)',
    'S04_jam_jar': 'An L shape makes a jam jar, then it pops its lid (diamond board)',
    'S05_bee': 'A 2x2 square makes a bee, which flies to the frozen goals (donut, ice)',
    'S06_basket': 'Five in a row makes a harvest basket, swapped to clear a whole colour (donut, juice stains)',
    'S07_combo_line_jar': 'Special combo: stitched fruit + jam jar (plus-shaped board)',
    'S08_combo_line_line': 'Special combo: two stitched fruit, a cross blast (donut)',
    'S09_basket_basket': 'Two harvest baskets swapped: the whole board pops (slits board, stains)',
    'S10_cascades': 'Long cascade chains with combo words; ends on the Out of Moves card',
    'S11_liquid': 'Liquid mode: juice flows into cleared cells (donut)',
    'S12_obstacles': 'Demolish: jam, crates and twine ties breaking (zigzag board)',
    'S13_ice': 'Thaw: frosted fruit and honey (heart board)',
    'S14_conveyor': 'Conveyor stream carrying fruit around a donut',
    'S15_river': 'River streams washing fruit off the board (islands)',
    'S16_gravity': 'Rising gravity: fruit fall upwards (islands)',
    'S17_freedom': 'Freedom mode: release the locked fruit (slits board)',
    'S18_world_meadow': 'World: Clover Meadow (diamond board)',
    'S18_world_beach': 'World: beach area (heart board, fountain gravity)',
    'S18_world_orchard': 'World: orchard area (steps board)',
    'S18_world_pier': 'World: Lantern Pier sunset (heart board)',
    'S19_no_moves': 'No moves left: the fruit are tossed like a basket and reshuffled',
    'S20_win_frenzy_results': 'A win: Fruit Frenzy bonus round, then the results (Blue Ribbon, rosettes, FANCY)',
    'S21_friends': 'Farm Friends album: the cel-shaded friends, tapping one',
    'S22_shop': 'The Farm Stand shop (extra life)',
    'S23_area_complete': 'Area complete: the label flips to the next area',
}


def take_dir(clip):
    d = None
    for o in ORDER:
        if os.path.exists(os.path.join(TR, o, clip + '.audio.json')):
            d = o
    return d


def main():
    g = os.path.join(OUT, '01_gameplay')
    st = os.path.join(OUT, '02_stills')
    fr = os.path.join(OUT, '05_device_frame')
    au = os.path.join(OUT, '04_audio')
    for d in (g, os.path.join(g, 'stems'), st, os.path.join(st, 'framed'), fr, os.path.join(au, 'music'), os.path.join(au, 'sfx')):
        os.makedirs(d, exist_ok=True)
    rows = []
    for clip in sorted(DESC):
        mixed = os.path.join(TR, 'mixed', clip)
        shutil.copy2(os.path.join(mixed, clip + '.mp4'), os.path.join(g, clip + '.mp4'))
        for s in ('music', 'sfx'):
            shutil.copy2(os.path.join(mixed, 'stems', f'{clip}_{s}.wav'), os.path.join(g, 'stems', f'{clip}_{s}.wav'))
        m = json.load(open(os.path.join(TR, take_dir(clip), clip + '.audio.json')))
        rows.append((clip + '.mp4', f"{m['frames'] / 60:.2f}", DESC[clip]))
    with open(os.path.join(g, 'clips.csv'), 'w', newline='', encoding='utf-8') as f:
        w = csv.writer(f)
        w.writerow(['file', 'seconds', 'what it shows'])
        w.writerows(rows)
    # stills: the latest clean still of each name
    stills = {}
    for o in ORDER:
        p = os.path.join(TR, o, 'stills')
        if os.path.isdir(p):
            for f in os.listdir(p):
                if f.endswith('.png'):
                    stills[f] = os.path.join(p, f)
    # a still must come from the same take as its clip (a discarded take's stills are discarded too)
    for f in list(stills):
        clip = next((c for c in DESC if f.startswith(c)), None)
        if clip is None and f.startswith('S19'):
            clip = 'S19_no_moves'
        if clip is not None:
            own = os.path.join(TR, take_dir(clip), 'stills', f)
            if os.path.exists(own):
                stills[f] = own
            elif take_dir(clip) not in stills[f]:
                del stills[f]
    for bad in ('S12_obstacles_b.png',):
        stills.pop(bad, None)
    frame = Image.open(os.path.join(ROOT, 'phone_frame_1290x2796.png')).convert('RGBA')
    RW, RH = frame.size
    x0, y0 = (RW - 1290) // 2, (RH - 2796) // 2
    S = 4
    mask = Image.new('L', (RW * S, RH * S), 0)
    ImageDraw.Draw(mask).rounded_rectangle([x0 * S, y0 * S, (x0 + 1290) * S - 1, (y0 + 2796) * S - 1], radius=int(0.95 * 1290 / 7.12 * S), fill=255)
    mask = mask.resize((RW, RH), Image.LANCZOS)
    mask.save(os.path.join(fr, 'screen_mask_1500x2990.png'))
    shutil.copy2(os.path.join(ROOT, 'phone_frame_1290x2796.png'), os.path.join(fr, 'phone_frame_1500x2990.png'))
    for name, path in sorted(stills.items()):
        shutil.copy2(path, os.path.join(st, name))
        shot = Image.open(path).convert('RGBA')
        canvas = Image.new('RGBA', (RW, RH), (0, 0, 0, 0))
        canvas.paste(shot, (x0, y0))
        canvas.putalpha(Image.composite(canvas.split()[3], Image.new('L', (RW, RH), 0), mask))
        canvas.alpha_composite(frame)
        canvas.save(os.path.join(st, 'framed', name))
    # music and sfx with their sources
    for line in open(os.path.join(TR, 'pixabay', 'list.txt'), encoding='utf-8'):
        kind, name, *_ = line.strip().split('|')
        shutil.copy2(os.path.join(TR, 'pixabay', kind, name + '.mp3'), os.path.join(au, 'music' if kind == 'music' else 'sfx', name + '.mp3'))
    # the edit, as a table an editor can rebuild
    with open(os.path.join(OUT, 'edit_list.csv'), 'w', newline='', encoding='utf-8') as f:
        w = csv.writer(f)
        w.writerow(['segment', 'motion graphics clip', 'timeline in (s)', 'timeline out (s)', 'gameplay source', 'source in (s)', 'source out (s)', 'shown as'])
        for i, sg in enumerate(EDL):
            mgc = f"MG{i + 1:02d}_{sg['name']}.mp4"
            if not sg['uses']:
                w.writerow([sg['name'], mgc, f"{sg['start']:.3f}", f"{sg['end']:.3f}", '(graphics only)', '', '', ''])
            for u in sg['uses']:
                w.writerow([sg['name'], mgc, f"{sg['start'] + u['at']:.3f}", f"{sg['start'] + u['at'] + u['dur']:.3f}",
                            u['clip'] + '.mp4', f"{u['in']:.3f}", f"{u['in'] + u['dur']:.3f}", u['slot']])
    print('packaged', len(rows), 'clips,', len(stills), 'stills')


if __name__ == '__main__':
    main()
