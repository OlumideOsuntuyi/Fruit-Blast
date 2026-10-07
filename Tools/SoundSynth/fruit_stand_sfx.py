"""
Synthesizes the Fruit Stand interface and farm-special sounds (no samples, no licences):
paper slaps, ink stamps, tags on twine, pegs, stickers, jars, rosettes, juice pours and
sloshes, the stitched fruit's zip, the jam jar's cork pop, the bee and the harvest basket.

    python fruit_stand_sfx.py   ->  Assets/Content/Audio/FruitStand/<cue_id>.wav

File names follow the sound bank's convention (cue id, dots as underscores; extra takes and
steps as _2, _3), so Tools > Fruit Blast > Audio > Auto-assign Clips picks them up.
Needs numpy and scipy.
"""
import os
import wave

import numpy as np
from scipy.signal import butter, lfilter

SR = 44100
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Content', 'Audio', 'FruitStand')
rng = np.random.default_rng(20260930)


def t(sec):
    return np.arange(int(SR * sec)) / SR


def env(n, attack, decay, sustain=0.0):
    a = max(1, int(attack * SR))
    e = np.ones(n)
    e[:a] = np.linspace(0, 1, a)
    k = np.arange(n - a) / SR
    e[a:] = sustain + (1 - sustain) * np.exp(-k / max(decay, 1e-4))
    return e


def band(x, lo, hi, order=2):
    b, a = butter(order, [lo / (SR / 2), min(hi / (SR / 2), 0.99)], btype='band')
    return lfilter(b, a, x)


def lowpass(x, hi, order=2):
    b, a = butter(order, hi / (SR / 2), btype='low')
    return lfilter(b, a, x)


def highpass(x, lo, order=2):
    b, a = butter(order, lo / (SR / 2), btype='high')
    return lfilter(b, a, x)


def noise(sec):
    return rng.standard_normal(int(SR * sec))


def sweep(f0, f1, sec, shape=1.0):
    tt = t(sec)
    f = f0 + (f1 - f0) * (tt / sec) ** shape
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


def place(x, at, total):
    out = np.zeros(int(total * SR))
    i = int(at * SR)
    j = min(len(out), i + len(x))
    out[i:j] += x[:j - i]
    return out


def bubble(freq, sec=0.08, rise=1.6):
    """A single bubble: a sine whose pitch rises as it closes, with a quick decay."""
    return sweep(freq, freq * rise, sec, 0.7) * env(int(SR * sec), 0.002, sec * 0.35)


def save(name, x, gain=0.8):
    os.makedirs(OUT, exist_ok=True)
    x = np.asarray(x, dtype=np.float64)
    fade = min(len(x), int(0.006 * SR))
    x[-fade:] *= np.linspace(1, 0, fade)
    peak = np.max(np.abs(x)) or 1.0
    y = (x / peak * gain * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(y.tobytes())
    print('wrote', name, f'{len(x) / SR:.2f}s')


# ── interface ────────────────────────────────────────────────────────────────

def paper_in(v=0):
    n = noise(0.16)
    slap = band(n, 700 + v * 90, 4200) * env(len(n), 0.002, 0.03)
    body = band(noise(0.16), 180, 900) * env(len(n), 0.003, 0.05) * 0.6
    thump = np.sin(2 * np.pi * (85 + v * 6) * t(0.12)) * env(int(0.12 * SR), 0.002, 0.03) * 0.8
    return mix(slap, body, thump)


def paper_out():
    n = noise(0.3)
    x = np.zeros(len(n))
    # a swish whose band rises
    for i, (lo, hi) in enumerate(((500, 2000), (900, 3500), (1500, 6000))):
        seg = band(n, lo, hi) * np.hanning(len(n)) * (0.5 + 0.25 * i)
        x += seg
    return x * np.linspace(1, 0.4, len(n))


def stamp(v=0):
    thunk = sweep(95 - v * 5, 48, 0.2, 0.5) * env(int(0.2 * SR), 0.001, 0.07)
    click = highpass(noise(0.02), 2500) * env(int(0.02 * SR), 0.0005, 0.004) * 0.6
    ink = band(noise(0.08), 300, 1400) * env(int(0.08 * SR), 0.001, 0.02) * 0.5
    return mix(thunk, click, ink)


def tag_swing():
    tt = t(0.24)
    creak = sweep(420, 260, 0.24, 1.2) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 38 * tt)))
    creak = band(creak, 200, 2000) * env(len(tt), 0.02, 0.09)
    rustle = band(noise(0.24), 1500, 6000) * env(len(tt), 0.01, 0.06) * 0.25
    return mix(creak * 0.5, rustle)


def peg():
    a = band(noise(0.012), 1200, 4200) * env(int(0.012 * SR), 0.0003, 0.003)
    return mix(place(a, 0.0, 0.08), place(a * 0.7, 0.035, 0.08))


def sticker_peel():
    n = noise(0.34)
    tt = t(0.34)
    crackle = (rng.random(len(n)) > 0.985) * rng.standard_normal(len(n)) * 3.0
    x = band(n, 1800, 7000) * (tt / 0.34) ** 0.6 * 0.4 + band(crackle, 1000, 8000)
    return x * env(len(n), 0.08, 0.2, 0.2)


def jar_fill():
    total = 0.55
    x = np.zeros(int(total * SR))
    for i, f in enumerate((320, 380, 450, 540, 620)):
        x += place(bubble(f, 0.09, 1.8), 0.02 + i * 0.09, total) * (0.7 + 0.08 * i)
    x += band(noise(total), 400, 1800) * np.hanning(int(total * SR)) * 0.08
    return x


def rosette(step):
    base = 1046.5 * (2 ** ((step - 1) * 4 / 12))           # C6, E6, G#6: rising with the prize
    tt = t(0.6)
    chime = (np.sin(2 * np.pi * base * tt) + 0.4 * np.sin(2 * np.pi * base * 2.01 * tt) + 0.2 * np.sin(2 * np.pi * base * 3.02 * tt))
    chime *= env(len(tt), 0.003, 0.18)
    pin = highpass(noise(0.015), 3000) * env(int(0.015 * SR), 0.0003, 0.004)
    return mix(pin * 0.6, chime * 0.5)


# ── liquid ───────────────────────────────────────────────────────────────────

def pour():
    total = 0.9
    n = noise(total)
    stream = band(n, 300, 2400) * (0.5 + 0.5 * np.sin(np.linspace(0, np.pi, len(n))))
    x = stream * 0.35
    for _ in range(26):
        x += place(bubble(rng.uniform(300, 900), rng.uniform(0.04, 0.08), rng.uniform(1.3, 2.0)), rng.uniform(0.05, total - 0.1), total) * rng.uniform(0.3, 0.7)
    return x * env(len(x), 0.06, 0.5, 0.3)


def slosh():
    total = 0.4
    n = noise(total)
    x = lowpass(band(n, 120, 900), 700) * np.hanning(len(n)) * 1.2
    for _ in range(5):
        x += place(bubble(rng.uniform(250, 500), 0.07, 1.5), rng.uniform(0.05, 0.3), total) * 0.4
    return x


# ── farm specials ────────────────────────────────────────────────────────────

def seam_unzip():
    total = 0.42
    x = np.zeros(int(total * SR))
    clicks = 26
    for i in range(clicks):
        at = 0.01 + (i / clicks) ** 0.8 * 0.36          # speeds up like a zip
        c = band(noise(0.006), 1800 + i * 40, 7000) * env(int(0.006 * SR), 0.0002, 0.0015)
        x += place(c, at, total) * (0.6 + 0.4 * rng.random())
    x += band(noise(total), 2500, 8000) * env(int(total * SR), 0.02, 0.2) * 0.12
    return x


def jar_pop():
    pop = sweep(700, 180, 0.07, 0.6) * env(int(0.07 * SR), 0.0005, 0.02)
    burst = band(noise(0.04), 600, 5000) * env(int(0.04 * SR), 0.0003, 0.008) * 0.9
    splash = band(noise(0.45), 300, 3000) * env(int(0.45 * SR), 0.01, 0.12) * 0.45
    total = 0.5
    x = place(burst, 0.0, total) + place(pop, 0.0, total) + place(splash, 0.03, total)
    for _ in range(6):
        x += place(bubble(rng.uniform(350, 800), 0.06, 1.6), rng.uniform(0.08, 0.35), total) * 0.3
    return x


def bee():
    total = 0.6
    tt = t(total)
    f = 210 + 18 * np.sin(2 * np.pi * 7 * tt) + 40 * tt / total
    phase = 2 * np.pi * np.cumsum(f) / SR
    saw = 2 * ((phase / (2 * np.pi)) % 1.0) - 1
    buzz = band(saw, 150, 3200) * (0.8 + 0.2 * np.sin(2 * np.pi * 31 * tt))
    return buzz * env(len(tt), 0.04, 0.3, 0.4)


def basket():
    total = 0.7
    whoosh = band(noise(total), 300, 2000) * np.hanning(int(total * SR)) * 0.35
    x = whoosh
    for i in range(6):
        thud = sweep(160 + i * 12, 90, 0.08, 0.5) * env(int(0.08 * SR), 0.001, 0.02)
        rustle = band(noise(0.05), 1200, 5000) * env(int(0.05 * SR), 0.001, 0.012) * 0.3
        x += place(mix(thud, rustle), 0.12 + i * 0.075, total) * 0.8
    return x


if __name__ == '__main__':
    save('ui_paper_in', paper_in(0))
    save('ui_paper_in_2', paper_in(1))
    save('ui_paper_in_3', paper_in(2))
    save('ui_paper_out', paper_out(), 0.6)
    save('ui_stamp', stamp(0))
    save('ui_stamp_2', stamp(1))
    save('ui_tag_swing', tag_swing(), 0.45)
    save('ui_peg', peg(), 0.6)
    save('ui_sticker_peel', sticker_peel(), 0.55)
    save('ui_jar_fill', jar_fill(), 0.6)
    save('ui_rosette', rosette(1), 0.7)
    save('ui_rosette_2', rosette(2), 0.7)
    save('ui_rosette_3', rosette(3), 0.75)
    save('fx_pour', pour(), 0.65)
    save('fx_slosh', slosh(), 0.55)
    save('board_seam_unzip', seam_unzip(), 0.7)
    save('board_jar_pop', jar_pop(), 0.8)
    save('board_bee', bee(), 0.5)
    save('board_basket', basket(), 0.75)
