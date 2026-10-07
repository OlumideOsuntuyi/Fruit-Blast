"""Assembles the trailer: per-segment motion-graphics clips, the full audio mix and the masters.

python assemble.py <deliver_dir>
"""
import json, os, subprocess, sys
import numpy as np

ROOT = os.path.join(os.environ['WORK'], 'mg')   # outputs live in the work folder, not the repo
TR = os.path.join(os.environ['WORK'], 'capture')
PX = os.path.join(TR, 'pixabay')
FF = os.environ.get('FFMPEG', 'ffmpeg')
OUT = sys.argv[1]
WIDE = '--wide' in sys.argv
RENDER = os.path.join(ROOT, 'render_wide' if WIDE else 'render')
TAG = '16x9_1920x1080' if WIDE else '1080x1920'
SR = 48000
FPS = 60
EDL = json.load(open(os.path.join(ROOT, 'edl.json')))
TOTAL = sum(s['frames'] for s in EDL)
DUR = TOTAL / FPS


def run(args):
    subprocess.run([FF, '-y', '-v', 'error'] + args, check=True)


def load(path):
    raw = subprocess.run([FF, '-v', 'error', '-i', path, '-f', 'f32le', '-ac', '2', '-ar', str(SR), '-'],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, 2).astype(np.float64)


def db(x):
    return 10 ** (x / 20)


def place(bus, clip, t, gain_db=0.0, fade_in=0.0, fade_out=0.02):
    a = int(round(t * SR))
    if a >= len(bus):
        return
    c = clip * db(gain_db)
    if fade_in > 0:
        n = min(len(c), int(fade_in * SR))
        c[:n] *= np.linspace(0, 1, n)[:, None]
    if fade_out > 0:
        n = min(len(c), int(fade_out * SR))
        c[-n:] *= np.linspace(1, 0, n)[:, None]
    if a < 0:
        c = c[-a:]
        a = 0
    b = min(len(bus), a + len(c))
    bus[a:b] += c[:b - a]


def write(path, x, codec='pcm_s24le'):
    run(['-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', '-', '-c:a', codec, path]) if False else None
    subprocess.run([FF, '-y', '-v', 'error', '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', '-', '-c:a', codec, path],
                   input=np.clip(x, -1, 1).astype(np.float32).tobytes(), check=True)


def limiter(x, ceiling=db(-1.0), release=0.12):
    blk = int(0.002 * SR)
    n = len(x) // blk + 1
    peak = np.abs(x).max(axis=1)
    pk = np.array([peak[i * blk:(i + 1) * blk].max() if len(peak[i * blk:(i + 1) * blk]) else 0 for i in range(n)])
    pk = np.maximum(pk, np.concatenate([pk[1:], [0]]))
    target = np.minimum(1.0, ceiling / np.maximum(pk, 1e-9))
    g = np.empty(n)
    cur = 1.0
    r = np.exp(-blk / (release * SR))
    for i in range(n):
        cur = target[i] if target[i] < cur else cur * r + (1 - r) * target[i]
        g[i] = cur
    return x * np.repeat(g, blk)[:len(x)][:, None]


def audio():
    n = int(round(DUR * SR))
    music = np.zeros((n, 2)); game = np.zeros((n, 2)); fx = np.zeros((n, 2))
    m = load(os.path.join(PX, 'music', 'music_time_flies_60s.mp3'))
    place(music, m[:n], 0.0, -1.0, fade_out=0.35)
    # the game's own sound effects from every shot, where its footage is on screen
    for sg in EDL:
        t0 = sg['f0'] / FPS
        for u in sg['uses']:
            stem = os.path.join(ROOT, 'clips', u['file'][:-4] + '_sfx.wav')
            if os.path.exists(stem):
                g = -7.0 if u['slot'] in ('full', 'phone') else -11.0
                if sg['name'] == 'end':
                    g = -16.0
                place(game, load(stem), t0 + u['at'], g, fade_in=0.01, fade_out=0.06)
    sfx = lambda name: load(os.path.join(PX, 'sfx', name + '.mp3'))
    seg = {s['name']: s for s in EDL}
    # cold open: fruit whooshing past, the riser, the slam
    for t in (1.30, 2.40, 3.30, 4.00):
        place(fx, sfx('swipe_whoosh'), t, -10)
    place(fx, sfx('riser_cinematic'), 5.99 - 4.0, -9, fade_in=0.4)
    place(fx, sfx('impact_boom'), 5.99, -4)
    place(fx, sfx('magic_sparkle')[:int(2.2 * SR)], 6.45, -14, fade_out=0.6)
    # word slams and segment transitions
    sw = seg['swipe']['f0'] / FPS
    for k in range(3):
        place(fx, sfx('whoosh_pop')[:int(0.9 * SR)], sw + k * 1.956 - 0.05, -13, fade_out=0.2)
    for name in ('specials', 'combos', 'levels', 'climax', 'modes', 'obstacles', 'friends', 'win', 'end'):
        place(fx, sfx('whoosh_cinematic_b'), seg[name]['f0'] / FPS - 0.35, -12)
    hit = seg['climax']['f0'] / FPS + (seg['climax']['uses'][0].get('event') or 0.45)
    place(fx, sfx('boom_cinematic'), hit, -5)
    place(fx, sfx('sub_drop')[:int(3.0 * SR)], hit, -9, fade_out=0.8)
    place(fx, sfx('magic_sparkle')[:int(2.5 * SR)], seg['friends']['f0'] / FPS + 0.1, -13, fade_out=0.6)
    place(fx, sfx('logo_reveal'), seg['end']['f0'] / FPS + 0.08, -6)
    place(fx, sfx('impact_boom'), 58.49, -10)
    mix = limiter(music + game + fx)
    # loudness: -14 LUFS integrated (what mobile platforms and YouTube normalise to), -1 dB peak
    tmp = os.path.join(RENDER, '_loud.wav')
    os.makedirs(os.path.dirname(tmp), exist_ok=True)
    write(tmp, mix)
    rep = subprocess.run([FF, '-hide_banner', '-i', tmp, '-af', 'ebur128', '-f', 'null', '-'], capture_output=True, text=True).stderr
    lufs = float(rep.split('Summary:')[1].split('I:')[1].split('LUFS')[0])
    gain = db(-14.0 - lufs)
    music, game, fx = music * gain, game * gain, fx * gain
    mix = limiter(music + game + fx)
    print(f'loudness {lufs:.1f} LUFS -> -14 (gain {20 * np.log10(gain):+.1f} dB)')
    return music, game, fx, mix


def main():
    os.makedirs(OUT, exist_ok=True)
    mg_dir = os.path.join(OUT, '03_motion_graphics_16x9' if WIDE else '03_motion_graphics')
    au_dir = os.path.join(OUT, '04_audio')
    os.makedirs(mg_dir, exist_ok=True)
    os.makedirs(au_dir, exist_ok=True)
    # 1. each segment: finished picture, 10-bit HEVC, plus the segment's slice of the mix
    music, game, fx, mix = audio()
    write(os.path.join(au_dir, 'trailer_mix.wav'), mix)
    write(os.path.join(au_dir, 'stem_music.wav'), music)
    write(os.path.join(au_dir, 'stem_game_sfx.wav'), game)
    write(os.path.join(au_dir, 'stem_trailer_sfx.wav'), fx)
    finish = ("split=2[a][b];[b]curves=all='0/0 0.62/0 1/1',gblur=sigma=26[g];[a][g]blend=all_mode=screen:all_opacity=0.32,"
              "noise=alls=3:allf=t,format=yuv420p10le")
    seg_files = []
    for i, sg in enumerate(EDL):
        src = os.path.join(RENDER, sg['name'], 'f%04d.png')
        dst = os.path.join(mg_dir, f"MG{i + 1:02d}_{sg['name']}.mp4")
        a = sg['f0'] / FPS
        seg_wav = os.path.join(RENDER, sg['name'] + '.wav')
        write(seg_wav, mix[int(round(a * SR)):int(round((a + sg['frames'] / FPS) * SR))])
        run(['-framerate', str(FPS), '-start_number', '0', '-i', src, '-i', seg_wav, '-frames:v', str(sg['frames']),
             '-vf', finish, '-c:v', 'hevc_nvenc', '-profile:v', 'main10', '-preset', 'p7', '-tune', 'hq', '-rc', 'vbr',
             '-cq', '14', '-b:v', '40M', '-maxrate', '80M', '-tag:v', 'hvc1', '-c:a', 'aac', '-b:a', '320k',
             '-shortest', '-movflags', '+faststart', dst])
        seg_files.append(dst)
        print('segment', dst)
    # 2. masters: one continuous encode from the frames (no generation loss at the joins)
    lst = os.path.join(RENDER, 'frames.txt')
    with open(lst, 'w') as f:
        for sg in EDL:
            for k in range(sg['frames']):
                f.write(f"file '{os.path.join(RENDER, sg['name'], f'f{k:04d}.png')}'\nduration {1 / FPS:.6f}\n")
    mixwav = os.path.join(au_dir, 'trailer_mix.wav')
    master10 = os.path.join(OUT, f'FruitBlast_Trailer_60s_{TAG}_master_HEVC10.mp4')
    run(['-f', 'concat', '-safe', '0', '-i', lst, '-i', mixwav, '-r', str(FPS), '-vf', finish,
         '-c:v', 'hevc_nvenc', '-profile:v', 'main10', '-preset', 'p7', '-tune', 'hq', '-rc', 'vbr', '-cq', '13',
         '-b:v', '45M', '-maxrate', '90M', '-tag:v', 'hvc1', '-c:a', 'aac', '-b:a', '320k', '-shortest',
         '-movflags', '+faststart', master10])
    h264 = os.path.join(OUT, f'FruitBlast_Trailer_60s_{TAG}.mp4')
    run(['-i', master10, '-vf', 'format=yuv420p', '-sws_dither', 'ed', '-c:v', 'libx264', '-preset', 'slow',
         '-crf', '14', '-tune', 'film', '-profile:v', 'high', '-level', '4.2', '-c:a', 'copy',
         '-movflags', '+faststart', h264])
    print('masters', master10, h264)


if __name__ == '__main__':
    main()
