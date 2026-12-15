"""Билборды с лицами: python make_billboards.py <фото> <папка вывода>"""
import sys, os
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps, ImageEnhance
src, out = sys.argv[1], sys.argv[2]
im = ImageOps.exif_transpose(Image.open(src)).convert("RGB")
k = im.width / 1280
# экран с перепиской за спиной второго — размываем всё, кроме головы и плеч
mask = Image.new("L", im.size, 0); md0 = ImageDraw.Draw(mask)
md0.rectangle([60 * k, 250 * k, 620 * k, 470 * k], fill=255)
md0.ellipse([200 * k, 278 * k, 360 * k, 462 * k], fill=0)
md0.polygon([(x * k, y * k) for x, y in ((255, 400), (330, 395), (385, 430), (400, 475), (150, 475), (195, 435))], fill=0)
im.paste(im.filter(ImageFilter.GaussianBlur(14 * k)), (0, 0), mask.filter(ImageFilter.GaussianBlur(3 * k)))
F = r"C:\Windows\Fonts\bahnschrift.ttf"
W, H = 1024, 448
# лицо: центр x, центр y, высота кадра (в координатах 1280x960)
faces = [(97, 565, 250), (285, 388, 240), (850, 352, 240), (1133, 345, 240), (845, 735, 520)]
ads = [("КОРОЛЬ", "ТРАССЫ", (255, 60, 150), (60, 20, 120)), ("ОБГОНЯЕТ", "ДАЖЕ ВО СНЕ", (40, 200, 255), (20, 30, 110)),
       ("НИТРО", "НЕ КОНЧАЕТСЯ", (255, 150, 40), (130, 20, 60)), ("ГОРОД", "ЗНАЕТ ЕГО", (80, 235, 170), (15, 70, 100)),
       ("NEON RUSH", "ГЛАВНЫЙ ГОНЩИК", (255, 210, 60), (110, 20, 110))]
def crop(cx, cy, h, w_px, h_px):
    h2 = h * k; w2 = h2 * w_px / h_px
    x0 = cx * k - w2 / 2; y0 = cy * k - h2 / 2
    x0 = min(max(0, x0), im.width - w2); y0 = min(max(0, y0), im.height - h2)
    c = im.crop((int(x0), int(y0), int(x0 + w2), int(y0 + h2))).resize((w_px, h_px), Image.LANCZOS)
    return ImageEnhance.Contrast(ImageEnhance.Color(c).enhance(1.15)).enhance(1.08)
def grad(a, b):
    g = Image.new("RGB", (W, H)); d = ImageDraw.Draw(g)
    for x in range(W):
        t = x / W; d.line([(x, 0), (x, H)], fill=tuple(int(a[i] * (1 - t) * .75 + b[i] * t) for i in range(3)))
    return g
def fit(d, s, size, maxw):
    while ImageFont.truetype(F, size).getlength(s) > maxw: size -= 2
    return ImageFont.truetype(F, size)
for n, (f, (t1, t2, a, b)) in enumerate(zip(faces, ads)):
    c = grad(a, b); ph = crop(*f, 400, H)
    m = Image.new("L", (400, H), 255); md = ImageDraw.Draw(m)
    for x in range(90): md.line([(399 - x, 0), (399 - x, H)], fill=int(255 * x / 90))
    c.paste(ph, (0, 0), m); d = ImageDraw.Draw(c)
    f1 = fit(d, t1, 130, 570); f2 = fit(d, t2, 84, 570)
    d.text((420, 120), t1, font=f1, fill="white", anchor="lm", stroke_width=2, stroke_fill="white")
    d.text((422, 240), t2, font=f2, fill=a if sum(a) > 380 else "white", anchor="lm")
    d.text((422, 380), "NEON RUSH TEAM", font=ImageFont.truetype(F, 36), fill=(255, 255, 255), anchor="lm")
    d.rectangle([0, 0, W - 1, H - 1], outline="white", width=8); c.save(os.path.join(out, f"face_{n+1}.png"))
c = grad((255, 60, 150), (50, 30, 150))
for n, f in enumerate(faces): c.paste(crop(*f, 190, 290), (17 + n * 200, 20))
d = ImageDraw.Draw(c); d.text((W / 2, 378), "КОМАНДА NEON RUSH", font=fit(d, "КОМАНДА NEON RUSH", 90, 960), fill="white", anchor="mm", stroke_width=2, stroke_fill="white")
d.rectangle([0, 0, W - 1, H - 1], outline="white", width=8); c.save(os.path.join(out, "face_6.png"))
s = Image.new("RGB", (W * 2 // 2, H * 3 // 2))
for n in range(6): s.paste(Image.open(os.path.join(out, f"face_{n+1}.png")).resize((W // 2, H // 2)), ((n % 2) * W // 2, (n // 2) * H // 2))
s.save(os.path.join(os.path.dirname(src), "sheet.png"))
