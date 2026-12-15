"""Два своих трека для папки Music: python make_music.py <папка> <ffmpeg>"""
import sys, os, subprocess, wave
import numpy as np
out, ff = sys.argv[1], sys.argv[2]
SR = 44100
rng = np.random.default_rng(4)
hz = lambda m: 440 * 2 ** ((m - 69) / 12)

def env(n, a, d, s=0., r=.01):
    t = np.arange(n) / SR
    e = np.minimum(1, t / a) * (s + (1 - s) * np.exp(-t / d))
    k = min(n, int(r * SR)); e[-k:] *= np.linspace(1, 0, k)
    return e
def lp(x, fc):  # фильтр через FFT
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) / np.sqrt(1 + (f / fc) ** 6), len(x))
def saw(f, n, det=0., ph=0.):
    t = np.arange(n) / SR; p = (f * 2 ** (det / 1200) * t + ph) % 1
    return 2 * p - 1
def pluck(f, n):
    t = np.arange(n) / SR
    return sum(np.sin(2 * np.pi * f * h * t) * np.exp(-t * (3 + 2.2 * h)) / h for h in range(1, 7))
def echo(x, d, fb, n=5):
    y = x.copy(); k = int(d * SR)
    for i in range(1, n): y[k * i:] += x[:-k * i] * fb ** i
    return y
def track(name, bpm, chords, bars, lead, style):
    beat = 60 / bpm; step = beat / 4; N = int((bars * 4 * beat + 3) * SR)
    L = {k: np.zeros(N) for k in ('kick', 'sn', 'hat', 'bass', 'pad', 'arp', 'lead')}
    def put(b, t, x, g=1.):
        i = int(t * SR); e = min(N, i + len(x)); L[b][i:e] += x[:e - i] * g
    n = int(.32 * SR); t = np.arange(n) / SR
    kick = np.sin(2 * np.pi * (48 * t + 9 * (1 - np.exp(-t * 32)))) * np.exp(-t * 9)
    n = int(.24 * SR); t = np.arange(n) / SR; nz = rng.normal(size=n)
    sn = (nz - lp(nz, 900)) * np.exp(-t * 16) * .5 + np.sin(2 * np.pi * 190 * t) * np.exp(-t * 24) * .6
    n = int(.06 * SR); nz = rng.normal(size=n); hat = (nz - lp(nz, 6500)) * np.exp(-np.arange(n) / SR * 70) * .5
    for b in range(bars):
        T = b * 4 * beat; ch = chords[b % len(chords)]
        intro, brk = b < 8, bars // 2 <= b < bars // 2 + 8; end = b >= bars - 4
        drums = not intro and not brk and not end
        for q in range(4):
            if drums or (intro and b >= 4): put('kick', T + q * beat, kick)
            if drums and q % 2: put('sn', T + q * beat, sn, .8)
        for s in range(16):
            if drums and s % 2 == 0: put('hat', T + s * step, hat, .9 if s % 4 == 2 else .45)
            if not end and not (intro and b < 2):
                r = ch[0] - 24
                if style == 'drive': x = lp(saw(hz(r + (12 if s % 4 == 3 else 0)), int(step * SR * .9)), 520); put('bass', T + s * step, x * env(len(x), .004, .12, .35), .9)
                elif s in (0, 3, 6, 10, 12): x = lp(saw(hz(r), int(step * SR * 2.2)), 340); put('bass', T + s * step, x * env(len(x), .006, .3, .4), 1.)
            m = ch[[0, 2, 1, 2, 3, 2, 1, 2][s % 8] % len(ch)] + (12 if s % 8 == 4 else 0)
            if b >= 4 and (style == 'drive' or s % 2 == 0): put('arp', T + s * step, pluck(hz(m + 12), int(.5 * SR)), .22)
        n = int(4 * beat * SR); p = sum(saw(hz(m), n, d, rng.random()) for m in ch for d in (-9, 0, 8)) / len(ch) / 3
        put('pad', T, lp(p, 900 if intro or brk else 1500) * env(n, .25, 9, .7, .25), .6)
        if b >= 16 and not brk and not end or brk:
            for (st, ln, m) in lead[b % len(lead)]:
                n = int(ln * step * SR); tt = np.arange(n) / SR; vib = .004 * np.sin(2 * np.pi * 5.2 * tt)
                if style == 'drive': x = lp(np.sign(np.sin(2 * np.pi * np.cumsum(hz(m) * (1 + vib)) / SR)) * .5 + saw(hz(m), n, 7) * .5, 2600) * env(n, .01, .9, .5, .04)
                else: x = pluck(hz(m), n) * env(n, .003, 2, .6, .05) * 1.3
                put('lead', T + st * step, x, .34)
    duck = np.ones(N)                       # «дыхание» под бочку
    k = int(beat * SR); cur = 1 - .55 * np.exp(-np.arange(k) / SR * 9)
    for i in range(0, N - k, k): duck[i:i + k] = cur
    le, ar = echo(L['lead'], beat * .75, .38), echo(L['arp'], beat * .75, .42)
    l = L['kick'] * .95 + L['sn'] * .6 + L['hat'] * .28 + (L['bass'] * .55 + L['pad'] * .5) * duck + ar * .55 * duck + le * .8
    d = int(.011 * SR); r = L['kick'] * .95 + L['sn'] * .6 + L['hat'] * .24 + (L['bass'] * .55 + np.roll(L['pad'], d) * .5) * duck + np.roll(ar, d) * .6 * duck + np.roll(le, d // 2) * .75
    x = np.tanh(np.stack([l, r], 1) * 1.05); x *= .89 / np.abs(x).max(); x[-SR * 2:] *= np.linspace(1, 0, SR * 2)[:, None]
    tmp = os.path.join(out, "tmp.wav"); w = wave.open(tmp, "wb"); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((x * 32767).astype('<i2').tobytes()); w.close()
    subprocess.run([ff, "-y", "-loglevel", "error", "-i", tmp, "-b:a", "192k", os.path.join(out, name + ".mp3")], check=True)
    os.remove(tmp); print(name, round(N / SR), "c")
# Ночной синтвейв, ля минор
track("Neon Rush - Midnight Drive", 112, [(57, 60, 64, 69), (53, 57, 60, 65), (48, 55, 60, 64), (55, 59, 62, 67)], 64,
      [[(0, 6, 76), (6, 2, 74), (8, 8, 72)], [(0, 4, 69), (4, 4, 72), (8, 8, 77)], [(0, 6, 76), (6, 6, 79), (12, 4, 76)], [(0, 8, 74), (8, 4, 71), (12, 4, 74)]], 'drive')
# Японский лад «ин» с щипковым голосом
track("Neon Rush - Sakura Wind", 96, [(57, 60, 64, 69), (53, 57, 60, 64), (50, 53, 57, 62), (52, 57, 59, 64)], 52,
      [[(0, 4, 76), (4, 2, 77), (6, 2, 76), (8, 8, 72)], [(0, 4, 71), (4, 4, 72), (8, 8, 69)], [(0, 3, 69), (3, 3, 71), (6, 2, 72), (8, 4, 76), (12, 4, 77)], [(0, 6, 76), (6, 2, 72), (8, 8, 71)]], 'soft')
