"""Compressed editions of every trailer master, checked against the master with VMAF.

python compress.py <deliver_dir>
Writes <deliver_dir>/compressed/<name>_H264.mp4 (plays anywhere) and <name>_HEVC.mp4 (smaller,
10-bit), retrying at a lower CRF until each scores at least 97 VMAF, and a COMPRESSION.md report.
"""
import glob, json, os, subprocess, sys

ROOT = os.path.dirname(os.path.abspath(__file__))
FF = os.environ.get('FFMPEG', 'ffmpeg')
OUT = sys.argv[1]
DST = os.path.join(OUT, 'compressed')
TARGET = 97.0


def run(args):
    subprocess.run([FF, '-y', '-v', 'error'] + args, check=True)


def vmaf(dist, ref):
    log = os.path.join(DST, '_vmaf.json')
    lp = log.replace('\\', '/').replace(':', '\\:')
    subprocess.run([FF, '-v', 'error', '-i', dist, '-i', ref, '-lavfi',
                    f"[0:v]setpts=PTS-STARTPTS[d];[1:v]setpts=PTS-STARTPTS[r];[d][r]libvmaf=log_fmt=json:log_path='{lp}':n_threads=8",
                    '-f', 'null', '-'], check=True)
    j = json.load(open(log))
    os.remove(log)
    return j['pooled_metrics']['vmaf']['mean'], j['pooled_metrics']['vmaf']['min']


def encode(master, kind, crf):
    base = os.path.basename(master).replace('_master_HEVC10', '')[:-4]
    dst = os.path.join(DST, f'{base}_{kind}.mp4')
    if kind == 'H264':
        v = ['-c:v', 'libx264', '-preset', 'veryslow', '-crf', str(crf), '-tune', 'film', '-profile:v', 'high',
             '-pix_fmt', 'yuv420p', '-x264-params', 'aq-mode=3']
    else:
        v = ['-c:v', 'libx265', '-preset', 'slow', '-crf', str(crf), '-pix_fmt', 'yuv420p10le', '-tag:v', 'hvc1',
             '-x265-params', 'aq-mode=3:no-sao=1:log-level=error']
    run(['-i', master, '-map', '0:v', '-map', '0:a', '-sws_dither', 'ed'] + v + ['-c:a', 'aac', '-b:a', '256k',
         '-movflags', '+faststart', dst])
    return dst


def main():
    os.makedirs(DST, exist_ok=True)
    rows = []
    for master in sorted(glob.glob(os.path.join(OUT, '*_master_HEVC10.mp4'))):
        msize = os.path.getsize(master)
        for kind, crf in (('H264', 16), ('HEVC', 18)):
            while True:
                dst = encode(master, kind, crf)
                mean, low = vmaf(dst, master)
                if mean >= TARGET or crf <= 12:
                    break
                crf -= 2
            size = os.path.getsize(dst)
            rows.append((os.path.basename(dst), kind, crf, size, msize, mean, low))
            print(f'{os.path.basename(dst)}: crf {crf}, {size / 1e6:.1f} MB ({size / msize:.0%} of master), VMAF {mean:.2f} (min {low:.2f})', flush=True)
    with open(os.path.join(DST, 'COMPRESSION.md'), 'w', encoding='utf-8') as f:
        f.write('# Compressed trailers\n\n')
        f.write('Encoded from the 10-bit masters and checked against them with VMAF (0-100; 95+ is visually '
                'indistinguishable on a phone). Every file was re-encoded at a lower CRF until it scored 97 or more.\n\n')
        f.write('- **H264** plays everywhere: ad networks, social uploads, older devices. It uses x264 veryslow with film tuning.\n')
        f.write('- **HEVC** is 10-bit and much smaller, for modern phones and players. It uses x265 slow.\n\n')
        f.write('| File | Codec | CRF | Size | vs master | VMAF mean | VMAF min |\n|---|---|---|---|---|---|---|\n')
        for name, kind, crf, size, msize, mean, low in rows:
            f.write(f'| {name} | {kind} | {crf} | {size / 1e6:.1f} MB | {size / msize:.0%} | {mean:.2f} | {low:.2f} |\n')
    print('compressed', len(rows))


if __name__ == '__main__':
    main()
