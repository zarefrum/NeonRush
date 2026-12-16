"""Приборы и материалы салона: python make_cockpit_art.py <папка вывода>
Циферблаты, цифры гоночного экрана, стекло, кожа, карбон. Всё рисуется кодом, чужих картинок нет."""
import sys, os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

out = sys.argv[1]; os.makedirs(out, exist_ok=True)
FONT = "C:/Windows/Fonts/bahnschrift.ttf"
K = 2  # рисуем вдвое крупнее и уменьшаем — края гладкие

def font(size, style="Bold"):
    f = ImageFont.truetype(FONT, int(size)); f.set_variation_by_name(style); return f
def save(im, n): im.save(os.path.join(out, n + ".png")); print(n, im.size)
def text(im, xy, s, f, fill, slant=0.0):
    """Текст с центром в точке xy, slant — наклон вправо."""
    b = f.getbbox(s); w, h = b[2] - b[0], b[3] - b[1]; pad = int(h * .6) + 4
    t = Image.new("L", (w + pad * 2, h + pad * 2), 0); ImageDraw.Draw(t).text((pad - b[0], pad - b[1]), s, font=f, fill=255)
    if slant: t = t.transform(t.size, Image.AFFINE, (1, slant, -slant * t.size[1] / 2, 0, 1, 0), Image.BICUBIC)
    im.paste(Image.new("RGBA", t.size, fill), (int(xy[0] - t.size[0] / 2), int(xy[1] - t.size[1] / 2)), t)

START, SWEEP = 225.0, 270.0
def pol(c, r, deg): a = math.radians(deg); return c + math.cos(a) * r, c - math.sin(a) * r

def dial(name, vmax, major, minor, label_every, div, unit, red=None, sub=None, hud=False):
    S = 1024 * K; c = S / 2
    yy, xx = np.mgrid[0:S, 0:S]; r = np.hypot(xx - c, yy - c) / c
    base = np.zeros((S, S, 4), np.float32)
    v = np.clip(26 - 16 * r, 8, 30)                                   # дно чуть светлее к центру
    v = v + np.where((r * 90 % 1) < .5, 1.2, 0)                       # тонкая «пластинка»
    step = np.clip((.60 - r) / .01, 0, 1); v = v * (1 - step * .35)     # утопленная середина
    edge = np.exp(-((r - .605) / .008) ** 2) * 34; v = v + edge
    base[..., 0] = v * .95; base[..., 1] = v * .97; base[..., 2] = v * 1.12; base[..., 3] = 255
    if hud: base[..., 3] = np.clip((.985 - r) * c, 0, 1) * np.clip(205 + 40 * r, 0, 245)
    im = Image.fromarray(np.clip(base, 0, 255).astype("uint8"), "RGBA"); d = ImageDraw.Draw(im)
    ang = lambda x: START - SWEEP * x / vmax
    if red is not None:
        bb = [c - c * .93, c - c * .93, c + c * .93, c + c * .93]
        d.arc(bb, -ang(red), -ang(vmax), fill=(228, 32, 36, 255), width=int(c * .055))
    n = int(round(vmax / minor))
    for i in range(n + 1):
        x = i * minor; big = abs(x / major - round(x / major)) < 1e-6
        half = not big and abs(x / (major / 2) - round(x / (major / 2))) < 1e-6
        L, W = (.15, .017) if big else (.10, .010) if half else (.065, .0065)
        col = (255, 70, 66, 255) if red is not None and x >= red - 1e-6 else (244, 246, 250, 255)
        d.line([pol(c, c * .915, ang(x)), pol(c, c * (.915 - L), ang(x))], fill=col, width=int(c * W))
    f = font(c * (.165 if vmax < 20 else .135), "Bold")
    for i in range(int(vmax / label_every) + 1):
        x = i * label_every
        col = (255, 84, 78, 255) if red is not None and x >= red else (250, 251, 255, 255)
        text(im, pol(c, c * (.655 if vmax < 20 else .64), ang(x)), str(int(x / div)), f, col)
    if not hud: text(im, (c, c * 1.40), unit, font(c * .085, "SemiBold"), (205, 210, 222, 255))
    if sub: text(im, (c, c * (.70 if not hud else .55)), sub, font(c * .058, "SemiBold"), (165, 170, 184, 255))
    save(im.resize((1024, 1024), Image.LANCZOS), name)

dial("dial_tach", 9, 1, .25, 1, 1, "об/мин ×1000", red=7.5)
dial("dial_speed", 400, 50, 10, 50, 1, "км/ч")
dial("hud_face", 9, 1, .25, 1, 1, "", red=7.5, sub="×1000 об/мин", hud=True)

# металлическое кольцо для углового прибора
S = 1024; c = S / 2; yy, xx = np.mgrid[0:S, 0:S] + .5; r = np.hypot(xx - c, yy - c) / c; a = np.arctan2(yy - c, xx - c)
ring = np.clip((r - .945) * c, 0, 1) * np.clip((.995 - r) * c, 0, 1)
prof = np.sin(np.clip((r - .945) / .05, 0, 1) * math.pi)
lum = 70 + 95 * prof * (.55 + .45 * np.cos(2 * (a + 2.2))) + 70 * np.clip(np.cos(a + 2.2), 0, 1) ** 6 * prof
save(Image.fromarray(np.dstack([lum * .98, lum, lum * 1.06, ring * 255]).clip(0, 255).astype("uint8"), "RGBA"), "hud_ring")

# стекло: мягкий блик полумесяцем сверху слева и тонкая кромка
d2 = np.hypot(xx - c * .86, yy - c * .78) / c
g = np.clip((.93 - r) / .02, 0, 1) * np.clip((d2 - .72) / .28, 0, 1) * np.clip(-(yy - c) / c * .7 - (xx - c) / c * .45 + .1, 0, 1)
g = g * .42 + np.exp(-((r - .93) / .012) ** 2) * .16 * np.clip(-(yy - c) / c + .25, 0, 1)
save(Image.fromarray(np.dstack([np.full((S, S), 255), np.full((S, S), 255), np.full((S, S), 255), g * 255]).clip(0, 255).astype("uint8"), "RGBA").resize((512, 512), Image.LANCZOS), "glass")
q = np.zeros((256, 512)); Y, X = np.mgrid[0:256, 0:512]
q = np.clip(1 - np.abs(X - 120 - Y * .55) / 70, 0, 1) ** 1.5 * .10 + np.clip(1 - Y / 60, 0, 1) * .07
save(Image.fromarray(np.dstack([np.full(q.shape, 255)] * 3 + [q * 255]).astype("uint8"), "RGBA"), "glass_screen")

# тень стрелки
t = Image.new("L", (64, 512), 0); ImageDraw.Draw(t).polygon([(20, 500), (44, 500), (35, 20), (29, 20)], fill=170)
t = t.filter(ImageFilter.GaussianBlur(6)); z = Image.new("RGBA", t.size, (0, 0, 0, 0)); z.putalpha(t); save(z, "needle_shadow")

# гоночный экран: подложка с рамками и подписями
W, H = 1024 * K, 512 * K; im = Image.new("RGBA", (W, H), (6, 8, 13, 255)); d = ImageDraw.Draw(im); u = K
for y in range(0, H, 6 * u): d.line([(0, y), (W, y)], fill=(9, 12, 18, 255), width=u)
def panel(x0, y0, x1, y1, col): d.rounded_rectangle([x0 * u, y0 * u, x1 * u, y1 * u], 18 * u, outline=col, width=3 * u, fill=(10, 14, 22, 255))
panel(362, 96, 662, 496, (70, 92, 120, 255)); panel(24, 96, 344, 290, (42, 56, 76, 255)); panel(680, 96, 1000, 290, (42, 56, 76, 255))
panel(24, 306, 344, 496, (42, 56, 76, 255)); panel(680, 306, 1000, 496, (42, 56, 76, 255))
lab = font(34 * u, "SemiBold"); cy = (96, 190, 225, 255)
for s, x, y in (("ПЕРЕДАЧА", 512, 124), ("КМ/Ч", 184, 122), ("ОБ/МИН", 840, 122), ("НИТРО", 184, 332), ("МНОЖИТЕЛЬ", 840, 332)): text(im, (x * u, y * u), s, font(26 * u, "SemiBold"), cy)
d.rounded_rectangle([24 * u, 18 * u, 1000 * u, 78 * u], 10 * u, outline=(60, 76, 98, 255), width=3 * u)
save(im.resize((1024, 512), Image.LANCZOS), "race_screen")

# цифры: сетка 4×4
A = Image.new("RGBA", (1024 * K, 1280 * K), (255, 255, 255, 0)); cw, ch = 256 * K, 320 * K; f = font(300 * K, "Bold")
asc = f.getbbox("0"); mid = (asc[1] + asc[3]) / 2
L = Image.new("L", A.size, 0); dl = ImageDraw.Draw(L)
for i, s in enumerate("0123456789.×-NR:"):
    b = f.getbbox(s); x = (i % 4) * cw + cw / 2 - (b[0] + b[2]) / 2; y = (i // 4) * ch + ch / 2 - mid; dl.text((x, y), s, font=f, fill=255)
A.putalpha(L); save(A.resize((1024, 1280), Image.LANCZOS), "digits")

# лампочки: нитро, удар, бомба, круг
I = Image.new("L", (1024, 1024), 0); d = ImageDraw.Draw(I)
d.rounded_rectangle([176, 150, 336, 430], 70, fill=255); d.rectangle([226, 96, 286, 160], fill=255); d.rectangle([196, 70, 316, 100], fill=255)
t2 = Image.new("RGBA", (512, 512)); text(t2, (256, 296), "N", font(150), (255, 255, 255, 255)); I.paste(0, (0, 0), t2.split()[3])
d.polygon([(768, 70), (968, 430), (568, 430)], fill=255); d.polygon([(768, 130), (916, 398), (620, 398)], fill=0); d.rounded_rectangle([752, 210, 784, 320], 12, fill=255); d.ellipse([750, 340, 786, 376], fill=255)
d.ellipse([130, 680, 390, 940], fill=255); d.line([(330, 712), (380, 640), (430, 620)], fill=255, width=26); d.ellipse([415, 590, 465, 640], fill=255)
d.ellipse([608, 608, 928, 928], fill=255)
z = Image.new("RGBA", (1024, 1024), (255, 255, 255, 0)); z.putalpha(I); save(z.resize((512, 512), Image.LANCZOS), "icons")

# кожа: «зерно» клетками Вороного, сшитое по краям, + карта нормалей
def normal(h, s):
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * s; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * s
    n = np.dstack([-gx, gy, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(((n * .5 + .5) * 255).astype("uint8"), "RGB")
N = 512; rg = np.random.default_rng(3); g = 46; cell = N / g
pts = np.array([((i + .5 + rg.uniform(-.42, .42)) * cell, (j + .5 + rg.uniform(-.42, .42)) * cell) for j in range(g) for i in range(g)]).reshape(g, g, 2)
Y, X = np.mgrid[0:N, 0:N] + .5; ci, cj = (X / cell).astype(int), (Y / cell).astype(int); D = []
for dj in (-1, 0, 1):
    for di in (-1, 0, 1):
        p = pts[(cj + dj) % g, (ci + di) % g]; dx = np.abs(X - p[..., 0]); dy = np.abs(Y - p[..., 1]); D.append(np.hypot(np.minimum(dx, N - dx), np.minimum(dy, N - dy)))
D = np.sort(np.array(D), 0); h = np.clip((D[1] - D[0]) / 4.5, 0, 1) ** .6
save(Image.fromarray((205 + 50 * h).astype("uint8")).convert("RGB"), "leather"); save(normal(h, 1.1), "leather_n")
# замша: мелкий ворс
w = rg.normal(size=(N, N)); F = np.fft.fft2(w); q = np.fft.fftfreq(N); k = np.hypot(q[:, None], q[None]); w = np.real(np.fft.ifft2(F * np.exp(-(k / .16) ** 2))); w = w / w.std()
save(Image.fromarray(np.clip(215 + 16 * w, 0, 255).astype("uint8")).convert("RGB"), "suede")
# карбон: саржа 2×2
n = 256; s = 32; Y, X = np.mgrid[0:n, 0:n]; i, j = X // s, Y // s; warp = ((i + j) % 4) < 2
u1 = np.where(warp, (X % s) / s, (Y % s) / s); sh = 1 - np.abs(u1 - .5) * 1.3; fib = .9 + .1 * np.sin(np.where(warp, X, Y) * 1.6)
save(Image.fromarray(((np.where(warp, 96, 58) * sh * fib) + 22).clip(0, 255).astype("uint8")).convert("RGB"), "carbon")
# строчка: нитки вдоль шва
st = Image.new("RGB", (128, 32), (64, 64, 64)); ImageDraw.Draw(st).rounded_rectangle([14, 4, 112, 28], 12, fill=(255, 255, 255)); save(st, "stitch")
