"""Рисует текстуры неоновых вывесок для Neon Rush (вертикальные «лезвия» и вывески магазинов).
Запуск: python make_signs.py <папка_вывода>"""
import sys, os, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

out = sys.argv[1]
os.makedirs(out, exist_ok=True)
FONT = "C:/Windows/Fonts/bahnschrift.ttf"
COLS = {
    "pink": (255, 60, 170), "cyan": (60, 220, 255), "red": (255, 50, 50), "yellow": (255, 210, 70),
    "white": (235, 240, 255), "orange": (255, 140, 40), "green": (80, 255, 140), "violet": (180, 110, 255),
}
VERT = [("HOTEL", "pink"), ("OCEAN", "cyan"), ("ZUM", "red"), ("MOTEL", "yellow"), ("CLUB", "violet"),
        ("SUSHI", "white"), ("BAR", "orange"), ("NEON", "pink"), ("CAFE", "cyan"), ("PALACE", "white")]
HORZ = [("PHARMACY", "green"), ("DINER", "red"), ("OPEN 24/7", "cyan"), ("PIZZA", "orange"), ("LIQUOR", "pink"),
        ("CINEMA", "yellow"), ("BOUTIQUE", "white"), ("RAMEN", "red"), ("ARCADE", "violet"), ("COFFEE", "white")]


def tube(img_size, draw_fn, col):
    """Слой с яркими буквами + мягкое свечение вокруг на тёмной подложке."""
    w, h = img_size
    glow = Image.new("RGB", (w, h), (0, 0, 0))
    draw_fn(ImageDraw.Draw(glow), col)
    blur = glow.filter(ImageFilter.GaussianBlur(w // 40 + 3))
    core = Image.new("RGB", (w, h), (0, 0, 0))
    draw_fn(ImageDraw.Draw(core), tuple(min(255, int(c * 0.35 + 255 * 0.65)) for c in col))  # белая середина трубки
    base = Image.new("RGB", (w, h), (14, 12, 18))
    from PIL import ImageChops
    img = ImageChops.add(base, blur)
    img = ImageChops.add(img, ImageChops.multiply(glow, Image.new("RGB", (w, h), (150, 150, 150))))
    img = ImageChops.lighter(img, core)
    return img


for i, (word, cname) in enumerate(VERT):
    col = COLS[cname]
    W, H = 128, 512
    n = len(word)
    fs = min(86, int((H - 40) / n * 0.95))
    font = ImageFont.truetype(FONT, fs)

    def draw(d, c, word=word, font=font, fs=fs, n=n):
        d.rectangle([6, 6, W - 7, H - 7], outline=c, width=5)
        step = (H - 40) / n
        for k, ch in enumerate(word):
            y = 20 + step * k + step / 2
            d.text((W / 2, y), ch, font=font, fill=c, anchor="mm")
    tube((W, H), draw, col).save(os.path.join(out, f"signV_{i:02d}.png"))

for i, (word, cname) in enumerate(HORZ):
    col = COLS[cname]
    W, H = 512, 128
    fs = 70 if len(word) <= 6 else int(70 * 6.5 / len(word))
    font = ImageFont.truetype(FONT, fs)

    def draw(d, c, word=word, font=font):
        d.rounded_rectangle([6, 6, W - 7, H - 7], radius=18, outline=c, width=5)
        d.text((W / 2, H / 2), word, font=font, fill=c, anchor="mm")
    tube((W, H), draw, col).save(os.path.join(out, f"signH_{i:02d}.png"))
print("signs done")
