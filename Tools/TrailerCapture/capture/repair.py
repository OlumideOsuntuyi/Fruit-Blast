"""Replaces single-frame render glitches (full-screen flashes) with the previous clean frame.

python repair.py <in.mp4> <out.mp4>   -> prints the frames it held
The 10-bit stream is decoded and re-encoded losslessly enough (HEVC cq 10) to stay a master.
"""
import os, subprocess, sys, numpy as np


FF = os.environ.get('FFMPEG', 'ffmpeg')


def flashes(path):
    w, h = 43, 93
    raw = subprocess.run([FF, '-v', 'error', '-i', path, '-vf', f'scale={w}:{h}', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'],
                         capture_output=True).stdout
    f = np.frombuffer(raw, np.uint8).reshape(-1, h, w, 3).astype(np.float32)[:, 25:70]
    d = np.abs(f[1:] - f[:-1]).mean(axis=(1, 2, 3))
    bad = set()
    # a flash: a big jump in, then a big jump back out within 3 frames
    for i in range(len(d)):
        if d[i] > 40:
            for k in range(1, 4):
                if i + k < len(d) and d[i + k] > 40:
                    bad.update(range(i + 1, i + k + 1))
                    break
    return sorted(bad)


def repair(src, dst):
    bad = set(flashes(src))
    if not bad:
        return []
    W, H = 1290, 2796
    size = W * H * 3 // 2 * 2      # yuv420p10le
    dec = subprocess.Popen([FF, '-v', 'error', '-i', src, '-f', 'rawvideo', '-pix_fmt', 'yuv420p10le', '-'], stdout=subprocess.PIPE)
    enc = subprocess.Popen([FF, '-y', '-v', 'error', '-f', 'rawvideo', '-pix_fmt', 'yuv420p10le', '-s', f'{W}x{H}', '-r', '60', '-i', '-',
                            '-i', src, '-map', '0:v', '-map', '1:a?', '-c:a', 'copy',
                            '-c:v', 'hevc_nvenc', '-profile:v', 'main10', '-preset', 'p7', '-tune', 'hq', '-rc', 'vbr', '-cq', '11',
                            '-b:v', '90M', '-maxrate', '160M', '-tag:v', 'hvc1', '-movflags', '+faststart', dst], stdin=subprocess.PIPE)
    last = None
    i = 0
    while True:
        buf = dec.stdout.read(size)
        if len(buf) < size:
            break
        if i in bad and last is not None:
            enc.stdin.write(last)
        else:
            enc.stdin.write(buf)
            last = buf
        i += 1
    enc.stdin.close()
    enc.wait()
    dec.wait()
    return sorted(bad)


if __name__ == '__main__':
    print(repair(sys.argv[1], sys.argv[2]))
