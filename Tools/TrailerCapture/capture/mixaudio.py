"""Rebuild a captured clip's game audio from its voice log, frame-exact in game time.

usage: python mixaudio.py <capture_dir> <sandbox_project_dir> <out_dir> [clip ...]
Writes <out>/<clip>/<clip>.mp4 (video + mixed game audio), stems/<clip>_music.wav,
stems/<clip>_sfx.wav and <clip>_mix.wav (48 kHz, 24-bit).
"""
import json, os, subprocess, sys, glob
import numpy as np

SR = 48000
FF = os.environ.get('FFMPEG', 'ffmpeg')
_cache = {}


def decode(path):
    if path not in _cache:
        raw = subprocess.run([FF, '-v', 'error', '-i', path, '-f', 'f32le', '-ac', '2', '-ar', str(SR), '-'],
                             capture_output=True, check=True).stdout
        _cache[path] = np.frombuffer(raw, dtype=np.float32).reshape(-1, 2).copy()
    return _cache[path]


def render_voice(v, src, n_out, fps):
    spf = SR / fps
    env = np.array(v['env'], dtype=np.float64) if v['env'] else np.array([[v['start'], 0.0, 1.0]])
    pitch = float(np.median(np.abs(env[:, 2]))) or 1.0
    start = v['start'] * spf
    offset = v['offset'] * SR
    L = len(src)
    if v['end'] is not None:
        end = v['end'] * spf
    elif v['loop']:
        end = n_out
    else:
        end = start + (L - offset) / pitch
    a = int(max(0, np.floor(start)))
    b = int(min(n_out, np.ceil(end)))
    if b <= a or L == 0:
        return None, a
    t = np.arange(a, b, dtype=np.float64)
    pos = offset + (t - start) * pitch
    if v['loop']:
        pos = np.mod(pos, L)
    valid = (pos >= 0) & (pos < L - 1)
    if abs(pitch - 1.0) < 1e-4 and float(offset).is_integer():
        idx = np.clip(np.round(pos).astype(np.int64), 0, L - 1)
        out = src[idx].astype(np.float64)
    else:
        i0 = np.clip(np.floor(pos).astype(np.int64), 0, L - 1)
        i1 = np.clip(i0 + 1, 0, L - 1)
        fr = (pos - np.floor(pos))[:, None]
        out = src[i0] * (1 - fr) + src[i1] * fr
    out[~valid] = 0
    # per-frame volume envelope, sampled at frame starts
    vol = np.interp(t, env[:, 0] * spf, env[:, 1], left=env[0, 1], right=env[-1, 1])
    out *= vol[:, None]
    # 4 ms de-click fades where a voice is cut or starts mid-file
    f = int(0.004 * SR)
    if v['end'] is not None and len(out) > f and b == int(np.ceil(end)):
        out[-f:] *= np.linspace(1, 0, f)[:, None]
    if a > start + 1 and len(out) > f:  # started before the clip: no fade needed, it is continuous
        pass
    return out, a


def limiter(x, ceiling=0.93, release=0.08):
    peak = np.max(np.abs(x), axis=1)
    blk = int(0.002 * SR)
    n = len(peak) // blk + 1
    pk = np.zeros(n)
    for i in range(n):
        seg = peak[i * blk:(i + 1) * blk]
        pk[i] = seg.max() if len(seg) else 0
    # look ahead one block and smooth the release
    pk = np.maximum(pk, np.concatenate([pk[1:], [0]]))
    g = np.minimum(1.0, ceiling / np.maximum(pk, 1e-9))
    r = np.exp(-blk / (release * SR))
    for i in range(1, n):
        g[i] = min(g[i], g[i - 1] * r + (1 - r) * 1.0) if g[i] >= g[i - 1] else g[i]
    gs = np.repeat(g, blk)[:len(x)]
    return x * gs[:, None], float(g.min())


def write_wav(path, x):
    pcm = np.clip(x, -1, 1)
    subprocess.run([FF, '-y', '-v', 'error', '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', '-',
                    '-c:a', 'pcm_s24le', path], input=pcm.astype(np.float32).tobytes(), check=True)


def process(cap, sandbox, out, name):
    meta = json.load(open(os.path.join(cap, name + '.audio.json'), encoding='utf-8'))
    fps = meta['fps']
    n_out = int(round(meta['frames'] * SR / fps))
    music = np.zeros((n_out, 2))
    sfx = np.zeros((n_out, 2))
    missing = set()
    for v in meta['voices']:
        p = v['path']
        if not p:
            missing.add(v['clipName']); continue
        full = os.path.join(sandbox, p)
        if not os.path.exists(full):
            missing.add(p); continue
        seg, a = render_voice(v, decode(full), n_out, fps)
        if seg is None:
            continue
        is_music = v['loop'] or '/Music/' in p or p.lower().startswith('assets/content/audio/pixabay/music')
        (music if is_music else sfx)[a:a + len(seg)] += seg
    mix, gmin = limiter(music + sfx)
    d = os.path.join(out, name)
    os.makedirs(os.path.join(d, 'stems'), exist_ok=True)
    write_wav(os.path.join(d, 'stems', name + '_music.wav'), music)
    write_wav(os.path.join(d, 'stems', name + '_sfx.wav'), sfx)
    write_wav(os.path.join(d, 'stems', name + '_mix.wav'), mix)
    vid = os.path.join(cap, name + '.video.mp4')
    subprocess.run([FF, '-y', '-v', 'error', '-i', vid, '-i', os.path.join(d, 'stems', name + '_mix.wav'),
                    '-map', '0:v', '-map', '1:a', '-c:v', 'copy', '-c:a', 'aac', '-b:a', '320k',
                    '-shortest', '-movflags', '+faststart', os.path.join(d, name + '.mp4')], check=True)
    peak = float(np.max(np.abs(music + sfx))) if n_out else 0
    print(f'{name}: {meta["frames"]} frames, {len(meta["voices"])} voices, peak {peak:.2f}, limiter min gain {gmin:.2f}'
          + (f', missing {sorted(missing)}' if missing else ''))


if __name__ == '__main__':
    cap, sandbox, out = sys.argv[1:4]
    names = sys.argv[4:] or [os.path.basename(f)[:-len('.audio.json')] for f in sorted(glob.glob(os.path.join(cap, '*.audio.json')))]
    for n in names:
        process(cap, sandbox, out, n)
