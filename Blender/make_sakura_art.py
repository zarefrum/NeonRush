"""Текстуры карты «Острова сакуры»: python make_sakura_art.py <папка вывода>"""
import sys, os, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
out = sys.argv[1]; os.makedirs(out, exist_ok=True)
rng = np.random.default_rng(7); random.seed(7)

def noise(n, beta=1.6, seed=0):
    r = np.random.default_rng(seed); f = np.fft.fftfreq(n)
    k = np.sqrt(f[:, None] ** 2 + f[None] ** 2); k[0, 0] = 1
    a = np.real(np.fft.ifft2(np.fft.fft2(r.normal(size=(n, n))) / k ** beta)); a -= a.mean()
    return np.clip(a / (a.std() * 2.5) * .5 + .5, 0, 1)
def save(a, n): Image.fromarray(np.clip(a, 0, 255).astype('uint8')).save(os.path.join(out, n + ".png"))
def mix(a, b, t): return np.array(a, float) * (1 - t[..., None]) + np.array(b, float) * t[..., None]

def flower(d, x, y, r, col, core):
    a0 = random.random() * 6.28
    for i in range(5):
        a = a0 + i * 2 * math.pi / 5; px, py = x + math.cos(a) * r * .55, y + math.sin(a) * r * .55
        c = tuple(int(min(255, v + random.randint(-8, 8))) for v in col)
        d.ellipse([px - r * .48, py - r * .48, px + r * .48, py + r * .48], fill=c + (255,))
    d.ellipse([x - r * .2, y - r * .2, x + r * .2, y + r * .2], fill=core + (255,))
def cluster(name, base, n, kind):
    S = 1024; im = Image.new("RGBA", (S, S), base[0] + (0,)); d = ImageDraw.Draw(im)
    if kind == "f":
        for _ in range(9):
            a = random.random() * 6.28; d.line([(S / 2, S / 2), (S / 2 + math.cos(a) * S * .4, S / 2 + math.sin(a) * S * .4)], fill=(92, 62, 58, 255), width=7)
    for i in range(n):
        a = random.random() * 6.28; q = random.random() ** .6 * S * .43 * (0.8 + .2 * math.sin(a * 3 + 1))
        x, y = S / 2 + math.cos(a) * q, S / 2 + math.sin(a) * q; t = i / n
        c = tuple(int(base[0][k] * (1 - t) + base[1][k] * t) for k in range(3))
        if kind == "f": flower(d, x, y, random.uniform(24, 42), c, (214, 84, 124))
        else:
            b = random.random() * 6.28; l = random.uniform(40, 70); w = l * .3
            p = [(x + math.cos(b) * l, y + math.sin(b) * l), (x - math.sin(b) * w, y + math.cos(b) * w), (x - math.cos(b) * l, y - math.sin(b) * l), (x + math.sin(b) * w, y - math.cos(b) * w)]
            d.polygon(p, fill=c + (255,))
    arr = np.array(im.resize((512, 512), Image.LANCZOS)); rgb = arr[..., :3].astype(float); al = arr[..., 3]
    rgb[al < 30] = base[1]; save(np.dstack([rgb, al]), name)
cluster("blossom", ((236, 150, 182), (255, 226, 236)), 230, "f")
cluster("leaves", ((46, 92, 34), (126, 176, 66)), 330, "l")

im = Image.new("RGBA", (128, 128), (255, 205, 222, 0)); d = ImageDraw.Draw(im)
d.ellipse([34, 12, 94, 112], fill=(255, 200, 220, 255)); d.polygon([(54, 8), (64, 30), (74, 8)], fill=(255, 205, 222, 0)); im.save(os.path.join(out, "petal.png"))
S = 1024; im = Image.new("RGBA", (S, S), (250, 190, 210, 0)); d = ImageDraw.Draw(im)
dens = noise(S, 1.5, 3)
for _ in range(5200):
    x, y = random.randrange(S), random.randrange(S)
    if dens[y, x] < random.uniform(.25, .75): continue
    r = random.uniform(5, 10); c = random.choice([(255, 206, 222), (248, 178, 202), (255, 226, 236)])
    for ox in (-S, 0, S):
        for oy in (-S, 0, S): 
            if -20 < x + ox < S + 20 and -20 < y + oy < S + 20: d.ellipse([x + ox - r, y + oy - r * .6, x + ox + r, y + oy + r * .6], fill=c + (255,))
im.save(os.path.join(out, "petals_ground.png"))

N = 512
g = mix((58, 104, 36), (128, 164, 62), noise(N, .9, 1)); g *= (.8 + .4 * noise(N, .25, 2))[..., None]; save(g, "grass")
s = mix((214, 186, 138), (244, 224, 184), noise(N, 1., 4)); s *= (.93 + .14 * noise(N, .1, 5))[..., None]; save(s, "sand")
# черепица: волны по X, ряды по Y
y, x = np.mgrid[0:N, 0:N]; u = (x % 32) / 32; v = (y % 64) / 64
sh = .45 + .55 * np.sin(u * math.pi) ** .7; sh *= np.where(v > .9, .45, .8 + .25 * v); n = noise(N, 1.2, 6)
save(mix((44, 62, 78), (78, 104, 122), n) * sh[..., None] * 1.25, "roof")
# фасад: штукатурка, деревянные балки, светлые окна сёдзи (тайл = 6x3 м этаж)
W, H = 1024, 512; im = Image.new("RGB", (W, H), (238, 230, 214)); d = ImageDraw.Draw(im); wood = (84, 50, 34)
d.rectangle([0, 400, W, H], fill=(112, 72, 48))
for k in range(0, W, 32): d.line([(k, 400), (k, H)], fill=(74, 45, 30), width=3)
for k in range(4):
    X = k * 256; d.rectangle([X + 44, 110, X + 212, 396], fill=(250, 240, 208))
    for a in range(5): d.rectangle([X + 44 + a * 42 - 3, 110, X + 44 + a * 42 + 3, 396], fill=wood)
    for a in range(5): d.rectangle([X + 44, 110 + a * 71 - 3, X + 212, 110 + a * 71 + 3], fill=wood)
    d.rectangle([X - 9, 0, X + 9, H], fill=wood)
d.rectangle([0, 0, W, 26], fill=wood); d.rectangle([0, 392, W, 406], fill=wood); d.rectangle([W - 9, 0, W, H], fill=wood)
a = np.array(im).astype(float) * (.9 + .2 * np.array(Image.fromarray((noise(512, 1.3, 8) * 255).astype('uint8')).resize((W, H))) / 255.)[..., None]; save(a, "house")
# плитка тротуара
n = noise(N, .6, 9); t = mix((168, 160, 150), (204, 196, 184), n); row = y // 64; xx = (x + (row % 2) * 64) % 128
t[(y % 64 < 4) | (xx < 4)] *= .62; save(t, "paving")
# скала: v=0 низ, v=1 верх; вертикальные потёки, трава сверху и пятнами
n1, n2 = noise(N, 1.5, 10), noise(N, .8, 11); st = np.array(Image.fromarray((noise(N, 1.2, 12) * 255).astype('uint8')).resize((N, 64)).resize((N, N))) / 255.
st = np.roll(st, 0); rock = mix((104, 100, 92), (184, 176, 160), np.clip(n1 * .5 + st.T[:N, :N].T * .5, 0, 1)) * (.78 + .4 * n2)[..., None]
gr = mix((46, 92, 40), (112, 152, 62), n2); hgt = 1 - y / N
m = np.clip((hgt + (n1 - .5) * 1.3 - .52) * 6, 0, 1); save(rock * (1 - m[..., None]) + gr * m[..., None], "karst")
# вода: цвет + карта нормалей
w = noise(N, 1.4, 13); save(mix((14, 118, 148), (40, 168, 186), w), "water")
h = np.zeros((N, N)); r = np.random.default_rng(3)
for _ in range(46):
    fx, fy = r.integers(-14, 15), r.integers(-14, 15)
    if fx == 0 and fy == 0: continue
    h += np.sin(2 * np.pi * (fx * x + fy * y) / N + r.random() * 6.28) / math.hypot(fx, fy) ** .9
gy, gx = np.roll(h, -1, 0) - np.roll(h, 1, 0), np.roll(h, -1, 1) - np.roll(h, 1, 1)
nx, ny, nz = -gx * 3, gy * 3, np.ones_like(h); l = np.sqrt(nx ** 2 + ny ** 2 + nz ** 2)
save(np.dstack([nx / l * 127 + 128, ny / l * 127 + 128, nz / l * 127 + 128]), "water_normal")
names = ["blossom", "leaves", "petals_ground", "grass", "sand", "roof", "house", "paving", "karst", "water", "water_normal"]
sheet = Image.new("RGB", (256 * 6, 512), (90, 130, 170))
for i, nme in enumerate(names):
    q = Image.open(os.path.join(out, nme + ".png")).convert("RGBA").resize((252, 252)); sheet.paste(q, ((i % 6) * 256, i // 6 * 256), q)
sheet.save(sys.argv[2])
