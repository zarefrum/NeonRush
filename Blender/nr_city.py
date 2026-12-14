"""Neon Rush — дома и объекты вдоль дороги. Фасад к дороге — сторона -Y (пустышка "Front")."""
import math
import random
from mathutils import Matrix, Vector
from nr_common import MB, empty

BAY, FLOOR = 3.2, 3.4  # ширина окна-пролёта и высота этажа (совпадает с текстурой фасада)
NEONS = ["NeonPink", "NeonCyan", "NeonPurple", "NeonYellow", "NeonRed"]


def face_matrix(pos, right, up):
    """Матрица для текста: буквы читаются вдоль right, верх — up, лицо — right×up."""
    r, u = Vector(right), Vector(up)
    n = r.cross(u)
    m = Matrix((r, u, n)).transposed().to_4x4()
    m.translation = Vector(pos)
    return m


FRONT = ((1, 0, 0), (0, 0, 1))      # лицо к -Y
SIDE_POS = ((0, 1, 0), (0, 0, 1))   # лицо к +X
SIDE_NEG = ((0, -1, 0), (0, 0, 1))  # лицо к -X


def roof_props(mb, rnd, w, d, z):
    mb.box((0, 0, z + 0.05), (w - 0.4, d - 0.4, 0.1), "RoofDark")
    for _ in range(rnd.randint(2, 4)):
        mb.box((rnd.uniform(-w / 3, w / 3), rnd.uniform(-d / 3, d / 3), z + 0.7),
               (rnd.uniform(1.2, 2.5), rnd.uniform(1.0, 2.0), 1.2), "Steel", bevel=0.05)
    if rnd.random() < 0.6:
        x, y = rnd.uniform(-w / 3, w / 3), rnd.uniform(-d / 3, d / 3)
        mb.cyl((x, y, z + 2.6), 1.3, 2.2, "RoofDark", segs=14)
        for sx in (-1, 1):
            for sy in (-1, 1):
                mb.box((x + sx * 0.9, y + sy * 0.9, z + 0.75), (0.15, 0.15, 1.5), "Steel")


def build_street(name, seed):
    """Дом у дороги в стиле Майами: витрины, козырёк, вывеска, карнизы, балконы."""
    rnd = random.Random(seed)
    root = empty(name, (0, 0, 0))
    nb = rnd.choice([4, 6, 6, 8])
    W = nb * BAY
    D = rnd.choice([4, 4, 6]) * BAY
    F = rnd.randint(2, 5)
    sh = FLOOR
    top = sh + F * FLOOR
    fac = "Facade%d" % rnd.randint(0, 5)
    trim = "Trim"
    neon = rnd.choice(NEONS)
    word = rnd.choice(["HOTEL", "MOTEL", "PACIFIC", "NEON", "BAR", "OCEAN", "CAFE", "CLUB", "SUSHI", "PIZZA"])
    mb = MB()

    mb.box((0, 0, sh + F * FLOOR / 2), (W, D, F * FLOOR), fac)
    # первый этаж: витрины в глубине и колонны
    mb.box((0, 0.6, sh / 2), (W - 0.6, D - 1.2, sh), "ShopGlass")
    for k in range(1, nb):
        mb.box((-W / 2 + k * BAY, -D / 2 + 0.3, sh / 2), (0.5, 0.6, sh), fac)
    for sx in (-1, 1):
        mb.box((sx * (W / 2 - 0.3), 0, sh / 2), (0.6, D, sh), fac)
    # пояс над витринами + вывеска магазина
    mb.box((0, 0, sh + 0.25), (W + 0.4, D + 0.4, 0.5), trim)
    awn = "Awning%d" % rnd.randint(0, 2)
    mb.box((0, -D / 2 - 0.75, sh - 0.45), (W * 0.92, 1.6, 0.1), awn,
           rot=Matrix.Rotation(math.radians(-14), 4, 'X'))
    sign_len = min(W * 0.7, len(word) * 0.75)
    mb.text(word, neon, size=0.55, matrix=face_matrix((0, -D / 2 - 0.23, sh + 0.25), *FRONT), extrude=0.03)
    # карнизы между этажами
    for f in range(1, F + 1):
        z = sh + f * FLOOR - 0.1
        mb.box((0, 0, z), (W + 0.25, D + 0.25, 0.2 if f < F else 0.45), trim)
    # балконы
    if rnd.random() < 0.6:
        for f in range(1, F):
            for k in range(nb):
                if rnd.random() < 0.55:
                    x = -W / 2 + BAY / 2 + k * BAY
                    z = sh + f * FLOOR
                    mb.box((x, -D / 2 - 0.55, z + 0.06), (2.6, 1.1, 0.14), trim)
                    mb.box((x, -D / 2 - 1.08, z + 0.6), (2.6, 0.04, 0.95), "Glass")
    # парапет и крыша
    for sy in (-1, 1):
        mb.box((0, sy * (D / 2 - 0.15), top + 0.5), (W, 0.3, 1.0), fac)
    for sx in (-1, 1):
        mb.box((sx * (W / 2 - 0.15), 0, top + 0.5), (0.3, D, 1.0), fac)
    roof_props(mb, rnd, W, D, top)
    # неоновый контур крыши
    if rnd.random() < 0.45:
        n2 = rnd.choice(NEONS)
        mb.box((0, -D / 2 - 0.05, top + 1.02), (W, 0.12, 0.12), n2)
        for sx in (-1, 1):
            mb.box((sx * W / 2, -D / 2 - 0.05, top / 2 + 0.5), (0.12, 0.12, top + 1.0), n2)
    # вертикальная вывеска с буквами
    if rnd.random() < 0.6 and F >= 3:
        vword = rnd.choice(["HOTEL", "MOTEL", "NEON", "BAR", "DRIVE"])
        sx = rnd.choice([-1, 1])
        x = sx * (W / 2 - 1.0)
        h = len(vword) * 1.1 + 0.8
        zc = sh + 1.2 + h / 2
        y = -D / 2 - 0.9
        mb.box((x, y, zc), (0.35, 1.5, h), "RoofDark")
        vn = rnd.choice(NEONS)
        for side, fm in ((1, SIDE_POS), (-1, SIDE_NEG)):
            mb.text(vword, vn, size=0.85, matrix=face_matrix((x + side * 0.2, y, zc), *fm), extrude=0.03, vertical=True)
        for dz in (-h / 2, h / 2):
            mb.box((x, y, zc + dz), (0.4, 1.55, 0.08), vn)
        for dy in (-0.75, 0.75):
            mb.box((x, y + dy, zc), (0.4, 0.08, h), vn)
        mb.box((x, -D / 2 - 0.3, zc), (0.2, 0.6, 0.2), "Steel")

    mb.build(name + "_Mesh", parent=root)
    empty("Front", (0, -D / 2, 0), root)
    return root


def build_apartment(name, seed):
    rnd = random.Random(seed)
    root = empty(name, (0, 0, 0))
    nb = rnd.choice([6, 8])
    W, D = nb * BAY, rnd.choice([4, 6]) * BAY
    F = rnd.randint(7, 13)
    top = F * FLOOR
    fac = "Facade%d" % rnd.randint(0, 5)
    mb = MB()
    mb.box((0, 0, top / 2), (W, D, top), fac)
    mb.box((0, 0, FLOOR / 2), (W + 0.1, D + 0.1, FLOOR), "ShopGlass")
    for f in range(1, F):
        z = f * FLOOR
        mb.box((0, 0, z - 0.08), (W + 0.2, D + 0.2, 0.16), "Trim")
        for k in range(nb):
            if (k + f) % 2 == 0 or rnd.random() < 0.3:
                x = -W / 2 + BAY / 2 + k * BAY
                mb.box((x, -D / 2 - 0.6, z + 0.07), (2.8, 1.2, 0.14), "Trim")
                mb.box((x, -D / 2 - 1.18, z + 0.55), (2.8, 0.05, 0.9), "Glass")
    # лестничная башня
    sx = rnd.choice([-1, 1])
    mb.box((sx * (W / 2 + 1.6), 0, (top + 2) / 2), (3.2, 4.4, top + 2), "Trim")
    mb.box((sx * (W / 2 + 1.6), -2.25, top / 2), (0.6, 0.05, top - 4), "LampWarm")
    roof_props(mb, rnd, W, D, top)
    mb.build(name + "_Mesh", parent=root)
    empty("Front", (0, -D / 2, 0), root)
    return root


def build_tower(name, seed):
    """Стеклянный небоскрёб с ярусами, рёбрами, светящейся короной и антенной."""
    rnd = random.Random(seed)
    root = empty(name, (0, 0, 0))
    glass = rnd.choice(["GlassFacade", "GlassFacade2"])
    w = rnd.choice([8, 10, 12]) * 3.0
    d = rnd.choice([8, 10]) * 3.0
    mb = MB()
    # подиум
    mb.box((0, 0, 3.6), (w + 6, d + 6, 7.2), "ShopGlass")
    mb.box((0, 0, 7.45), (w + 6.6, d + 6.6, 0.5), "Trim")
    z = 7.2
    tiers = rnd.randint(2, 4)
    fin = rnd.choice(["Trim", "Steel"])
    accent = rnd.choice(NEONS + ["LampWhite", "LampWhite"])
    for t in range(tiers):
        h = rnd.choice([10, 12, 14, 16]) * 3.6 * (1.0 if t == 0 else 0.6)
        mb.box((0, 0, z + h / 2), (w, d, h), glass)
        for sx in (-1, 1):
            for sy in (-1, 1):
                mb.box((sx * w / 2, sy * d / 2, z + h / 2), (0.7, 0.7, h), fin)
        mb.box((0, 0, z + h + 0.3), (w + 0.6, d + 0.6, 0.6), fin)
        mb.box((0, -d / 2 - 0.32, z + h + 0.3), (w + 0.6, 0.06, 0.18), accent)
        z += h + 0.6
        w, d = max(9.0, round(w * 0.78 / 3.0) * 3.0), max(9.0, round(d * 0.78 / 3.0) * 3.0)
    # корона
    ch = rnd.uniform(6, 12)
    mb.box((0, 0, z + ch / 2), (w * 0.8, d * 0.8, ch), "RoofDark")
    for k in range(3):
        mb.box((0, 0, z + 1.5 + k * ch / 3.5), (w * 0.8 + 0.1, d * 0.8 + 0.1, 0.25), accent)
    z += ch
    ah = rnd.uniform(10, 25)
    mb.cyl((0, 0, z + ah / 2), 0.35, ah, "Steel", r2=0.12, segs=8)
    mb.sphere((0, 0, z + ah + 0.3), 0.5, "RedLight")
    mb.build(name + "_Mesh", parent=root)
    empty("Front", (0, -10, 0), root)
    return root


def build_round(name, seed):
    rnd = random.Random(seed)
    root = empty(name, (0, 0, 0))
    r = rnd.uniform(9, 12)
    h = rnd.uniform(90, 140)
    mb = MB()
    mb.cyl((0, 0, h / 2), r, h, "GlassCyl", segs=36)
    accent = rnd.choice(["LampWhite", "NeonCyan", "NeonPurple"])
    for z in range(12, int(h), 18):
        mb.cyl((0, 0, z), r + 0.25, 0.35, accent, segs=36)
    mb.cyl((0, 0, h + 3), r * 0.85, 6, "RoofDark", r2=r * 0.5, segs=36)
    mb.cyl((0, 0, h + 6.2), r * 0.52, 0.3, accent, segs=36)
    mb.cyl((0, 0, h + 14), 0.3, 16, "Steel", r2=0.1, segs=8)
    mb.sphere((0, 0, h + 22.3), 0.5, "RedLight")
    mb.box((0, 0, 4), (2 * r + 8, 2 * r + 8, 8), "ShopGlass")
    mb.build(name + "_Mesh", parent=root)
    empty("Front", (0, -r, 0), root)
    return root


def build_parking(name, seed):
    rnd = random.Random(seed)
    root = empty(name, (0, 0, 0))
    W, D, levels, lh = 9 * BAY, 6 * BAY, rnd.randint(4, 6), 3.1
    mb = MB()
    for l in range(levels + 1):
        z = l * lh
        mb.box((0, 0, z + 0.2), (W, D, 0.4), "Concrete")
        if l > 0:
            for sy in (-1, 1):
                mb.box((0, sy * (D / 2 - 0.15), z + 0.9), (W, 0.3, 1.0), "Concrete")
                mb.box((0, sy * (D / 2 + 0.01), z + 0.9), (W, 0.02, 0.12), "Trim")
            for sx in (-1, 1):
                mb.box((sx * (W / 2 - 0.15), 0, z + 0.9), (0.3, D, 1.0), "Concrete")
        if l < levels:
            for k in range(4):
                mb.box((-W / 2 + W * (k + 0.5) / 4, 0, z + lh - 0.02), (0.3, D - 2, 0.06), "LampWhite")
    for kx in range(5):
        for ky in range(3):
            x = -W / 2 + 0.5 + kx * (W - 1) / 4
            y = -D / 2 + 0.5 + ky * (D - 1) / 2
            mb.box((x, y, levels * lh / 2), (0.6, 0.6, levels * lh), "Concrete")
    # вывеска P
    mb.box((W / 2 - 2, -D / 2 - 0.3, levels * lh - 1.5), (2.4, 0.3, 2.4), "SignBlue")
    mb.text("P", "SignWhite", size=1.8, matrix=face_matrix((W / 2 - 2, -D / 2 - 0.47, levels * lh - 1.5), *FRONT))
    mb.build(name + "_Mesh", parent=root)
    empty("Front", (0, -D / 2, 0), root)
    return root


# --------------------------------------------------------------------------
# Объекты дороги
# --------------------------------------------------------------------------
def build_streetlight(name):
    """Фонарь: стойка у края дороги, стрела к дороге (в -Y), плафон. Пустышка Lamp — где включать свет."""
    root = empty(name, (0, 0, 0))
    mb = MB()
    mb.box((0, 0, 0.3), (0.6, 0.6, 0.6), "Concrete")
    mb.cyl((0, 0, 5.2), 0.16, 9.6, "Steel", r2=0.1, segs=10)
    pts = [(0, 0, 9.8), (0, -0.8, 10.3), (0, -1.8, 10.5), (0, -3.0, 10.45)]
    for a, b in zip(pts, pts[1:]):
        mb.beam(a, b, 0.12, "Steel")
    mb.box((0, -3.4, 10.35), (0.5, 1.1, 0.22), "Steel", bevel=0.06)
    mb.box((0, -3.4, 10.22), (0.4, 0.9, 0.04), "LampWarm")
    mb.build(name + "_Mesh", parent=root)
    empty("Lamp", (0, -3.4, 10.0), root)
    empty("Front", (0, -1, 0), root)
    return root


def build_palm(name, seed):
    rnd = random.Random(seed)
    root = empty(name, (0, 0, 0))
    mb = MB()
    h = rnd.uniform(8, 12)
    bend = rnd.uniform(0.8, 2.2)
    dirx, diry = math.cos(rnd.uniform(0, 6.28)), math.sin(rnd.uniform(0, 6.28))
    segs = 10
    pts = []
    for k in range(segs + 1):
        t = k / segs
        off = bend * t * t
        pts.append(Vector((dirx * off, diry * off, h * t)))
    for k in range(segs):
        r = 0.26 - 0.1 * k / segs
        a, b = pts[k], pts[k + 1]
        mb.beam(a[:], b[:], r * 2, "PalmTrunk")
        mb.cyl(a[:], r * 1.12, 0.12, "PalmTrunk", segs=10)
    top = pts[-1]
    mb.sphere(top[:], 0.45, "PalmTrunk", scale=(1, 1, 0.8), segs=10)
    fronds = rnd.randint(9, 13)
    for f in range(fronds):
        yaw = 2 * math.pi * f / fronds + rnd.uniform(-0.2, 0.2)
        L = rnd.uniform(3.2, 4.6)
        lift = rnd.uniform(0.2, 0.9)
        prev = top.copy()
        for s in range(1, 8):
            t = s / 7
            p = top + Vector((math.cos(yaw) * L * t, math.sin(yaw) * L * t, lift * L * t - 2.2 * L * t * t * 0.45))
            w = 0.75 * math.sin(math.pi * min(0.98, t + 0.15))
            seg = p - prev
            # плоская «лента» листа
            mb.box(((prev + p) / 2)[:], (w, 0.04, seg.length + 0.05), "PalmLeaf",
                   rot=_align(seg, Vector((-math.sin(yaw), math.cos(yaw), 0))))
            prev = p
    mb.build(name + "_Mesh", parent=root)
    return root


def _align(dirv, side):
    """Поворот: локальная Z — вдоль dirv, локальная X — вдоль side (лист плоский)."""
    z = dirv.normalized()
    x = (side - z * side.dot(z)).normalized()
    y = z.cross(x)
    return Matrix((x, y, z)).transposed().to_4x4()


def build_gantry(name, lines):
    """Ферма над дорогой с зелёным указателем. Ширина 17 м (одна сторона дороги), центр в 0."""
    root = empty(name, (0, 0, 0))
    span = 17.0
    H = 7.2
    mb = MB()
    for sx in (-1, 1):
        mb.box((sx * span / 2, 0, H / 2 + 0.5), (0.5, 0.5, H + 1), "Steel")
        mb.box((sx * span / 2, 0, 0.3), (1.0, 1.0, 0.6), "Concrete")
    for z in (H, H + 1.2):
        mb.box((0, 0, z), (span, 0.2, 0.2), "Steel")
    n = 10
    for k in range(n):
        x0 = -span / 2 + k * span / n
        x1 = x0 + span / n
        mb.beam((x0, 0, H), (x1, 0, H + 1.2) if k % 2 == 0 else (x1, 0, H), 0.08, "Steel")
        mb.beam((x1, 0, H), (x1, 0, H + 1.2), 0.08, "Steel")
    # таблички
    panels = len(lines)
    pw = 6.0
    for i, (big, small) in enumerate(lines):
        cx = (i - (panels - 1) / 2) * (pw + 0.8)
        cz = H - 1.0
        mb.box((cx, -0.25, cz), (pw, 0.12, 2.6), "SignGreen", bevel=0.08)
        mb.box((cx, -0.32, cz), (pw - 0.25, 0.02, 2.35), "SignWhite")
        mb.box((cx, -0.335, cz), (pw - 0.4, 0.02, 2.2), "SignGreen")
        mb.text(big, "SignWhite", size=0.75, matrix=face_matrix((cx, -0.36, cz + 0.4), *FRONT), extrude=0.01)
        mb.text(small, "SignWhite", size=0.55, matrix=face_matrix((cx, -0.36, cz - 0.55), *FRONT), extrude=0.01)
        for lx in (-pw / 3, pw / 3):
            mb.box((cx + lx, -0.6, cz + 1.45), (0.4, 0.5, 0.1), "Steel")
    mb.build(name + "_Mesh", parent=root)
    empty("Front", (0, -1, 0), root)
    return root


def build_billboard(name, words, panel, text_mat):
    root = empty(name, (0, 0, 0))
    mb = MB()
    W, H, z0 = 12.0, 5.0, 9.0
    for sx in (-1, 1):
        mb.box((sx * 3.5, 0.4, z0 / 2), (0.5, 0.5, z0), "Steel")
    mb.box((0, 0.3, z0 + H / 2), (W + 0.6, 0.5, H + 0.6), "RoofDark")
    mb.box((0, 0, z0 + H / 2), (W, 0.1, H), panel)
    mb.box((0, -0.2, z0 - 0.15), (W, 0.8, 0.12), "Steel")
    for k in range(4):
        mb.box((-W / 2 + W * (k + 0.5) / 4, -0.55, z0 - 0.05), (0.3, 0.3, 0.15), "LampWhite")
    lines = words.split("|")
    for i, ln in enumerate(lines):
        zz = z0 + H / 2 + (len(lines) - 1) * 0.8 - i * 1.6
        mb.text(ln, text_mat, size=1.3 if i == 0 else 0.9, matrix=face_matrix((0, -0.08, zz), *FRONT), extrude=0.05)
    mb.build(name + "_Mesh", parent=root)
    empty("Front", (0, -1, 0), root)
    return root


def all_city():
    out = []
    for i in range(8):
        out.append(("Street%d" % i, lambda i=i: build_street("Street%d" % i, 100 + i * 17)))
    for i in range(3):
        out.append(("Apartment%d" % i, lambda i=i: build_apartment("Apartment%d" % i, 300 + i * 31)))
    for i in range(5):
        out.append(("Tower%d" % i, lambda i=i: build_tower("Tower%d" % i, 500 + i * 13)))
    for i in range(2):
        out.append(("Round%d" % i, lambda i=i: build_round("Round%d" % i, 700 + i * 7)))
    out.append(("Parking0", lambda: build_parking("Parking0", 900)))
    out.append(("StreetLight", lambda: build_streetlight("StreetLight")))
    for i in range(3):
        out.append(("Palm%d" % i, lambda i=i: build_palm("Palm%d" % i, 1100 + i)))
    gantries = [
        [("PORT NEON", "2 km"), ("DOWNTOWN", "EXIT 4")],
        [("UNDERPASS 7", "1 km")],
        [("SKYWAY", "EXIT 9"), ("AIRPORT", "12 km")],
    ]
    for i, g in enumerate(gantries):
        out.append(("Gantry%d" % i, lambda i=i, g=g: build_gantry("Gantry%d" % i, g)))
    bills = [("NEON COLA|ICE COLD", "BillboardA", "SignWhite"),
             ("SYNTH FM|101.5", "BillboardB", "NeonYellow"),
             ("DRIVE FAST|LIVE NEON", "BillboardC", "NeonCyan")]
    for i, (w, p, t) in enumerate(bills):
        out.append(("Billboard%d" % i, lambda i=i, w=w, p=p, t=t: build_billboard("Billboard%d" % i, w, p, t)))
    return out
