"""
Neon Rush — машины v2 (чёткие грани, а не «пластилин»).
Перед машины в -Y. Колёса — отдельные объекты Wheel_*, поворотники — Ind_*, пустышка Nose — перед.
Кузов = нижняя часть (сечения с линией плеч и острой подоконной гранью) + кабина (стойки, стёкла, крыша).
"""
import math
from mathutils import Matrix, Vector
from nr_common import MB, empty, lerp, smooth01

# L длина, W ширина, H крыша, clr просвет, wr радиус колеса, ax оси (доля длины от носа),
# hood высота носа, belt подоконная линия, trunk высота багажника/зада,
# ws0/ws1 низ/верх лобового, rf1 конец крыши, rw1 низ заднего стекла (доли длины),
# roofW ширина крыши (доля), tumble завал боковых стёкол, end скругление торцов в плане
CARS = {
    "VoltGT": dict(L=4.72, W=2.06, H=1.13, clr=0.07, wr=0.355, ax=(0.2, 0.8), hood=0.56, belt=0.84, trunk=0.9,
                   ws0=0.42, ws1=0.55, rf1=0.65, rw1=0.83, roofW=0.6, tumble=0.12, end=0.1, gt=True),
    "Coupe": dict(L=4.55, W=1.94, H=1.25, clr=0.12, wr=0.34, ax=(0.19, 0.8), hood=0.66, belt=0.9, trunk=0.95,
                  ws0=0.37, ws1=0.5, rf1=0.64, rw1=0.86, roofW=0.66, tumble=0.1, end=0.09, doors=2),
    "Sedan": dict(L=4.75, W=1.85, H=1.45, clr=0.15, wr=0.33, ax=(0.18, 0.79), hood=0.76, belt=0.98, trunk=1.0,
                  ws0=0.32, ws1=0.44, rf1=0.68, rw1=0.81, roofW=0.72, tumble=0.08, end=0.08, doors=4),
    "Taxi": dict(L=4.75, W=1.85, H=1.45, clr=0.15, wr=0.33, ax=(0.18, 0.79), hood=0.76, belt=0.98, trunk=1.0,
                 ws0=0.32, ws1=0.44, rf1=0.68, rw1=0.81, roofW=0.72, tumble=0.08, end=0.08, doors=4, taxi=True),
    "Hatch": dict(L=4.15, W=1.8, H=1.48, clr=0.15, wr=0.32, ax=(0.17, 0.83), hood=0.78, belt=1.0, trunk=1.04,
                  ws0=0.3, ws1=0.44, rf1=0.86, rw1=0.97, roofW=0.74, tumble=0.08, end=0.08, doors=4, rear_glass=True),
    "SUV": dict(L=4.85, W=1.98, H=1.78, clr=0.22, wr=0.4, ax=(0.18, 0.8), hood=1.0, belt=1.18, trunk=1.2,
                ws0=0.3, ws1=0.41, rf1=0.9, rw1=0.98, roofW=0.84, tumble=0.06, end=0.07, doors=4, rear_glass=True,
                rails=True, cladding=True),
    "Pickup": dict(L=5.4, W=2.02, H=1.88, clr=0.26, wr=0.42, ax=(0.17, 0.78), hood=1.1, belt=1.22, trunk=1.22,
                   ws0=0.28, ws1=0.37, rf1=0.55, rw1=0.59, roofW=0.84, tumble=0.05, end=0.06, doors=4, bed=True,
                   cladding=True),
    "Van": dict(L=5.3, W=2.0, H=2.32, clr=0.18, wr=0.36, ax=(0.16, 0.8), hood=1.0, belt=1.16, trunk=2.2,
                ws0=0.13, ws1=0.26, rf1=0.985, rw1=1.0, roofW=0.9, tumble=0.04, end=0.05, doors=2, van=True),
}

# --------------------------------------------------------------------------
# Сечения
# --------------------------------------------------------------------------
BODY_SEG = ["under", "rocker", "lowdoor", "door", "updoor", "shoulder", "crease", "deck"]
BODY_SEG = BODY_SEG + list(reversed(BODY_SEG))          # 16 сегментов (правая и левая сторона)
GLASS_SEG = ["bottom", "seal", "window", "edge", "roof", "roof"]
GLASS_SEG = GLASS_SEG + list(reversed(GLASS_SEG))       # 12 сегментов


def body_section(y, hw, zb, zt, crown):
    """Сечение нижней части кузова: порог, борт, линия плеч, острая кромка, крыша капота."""
    h = max(0.06, zt - zb)
    half = [(0.0, zb), (hw - 0.13, zb), (hw - 0.035, zb + min(0.06, h * 0.2)), (hw, zb + 0.33 * h),
            (hw - 0.008, zb + 0.66 * h), (hw - 0.03, zt - 0.05), (hw - 0.085, zt), (hw * 0.55, zt + crown * 0.8),
            (0.0, zt + crown)]
    return [(x, y, z) for x, z in half] + [(-x, y, z) for x, z in reversed(half[1:-1])]


def glass_section(y, hwb, hwt, zb, belt, zr):
    z3 = max(belt + 0.05, zr - 0.07)
    z4 = max(z3 + 0.01, zr)
    half = [(0.0, zb), (hwb, zb), (hwb, belt + 0.03), (hwt + 0.03, z3), (hwt - 0.05, z4),
            (hwt * 0.5, z4 + 0.02), (0.0, z4 + 0.025)]
    return [(x, y, z) for x, z in half] + [(-x, y, z) for x, z in reversed(half[1:-1])]


def rot(yaw=0.0, pitch=0.0, roll=0.0):
    return (Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(pitch), 4, 'X')
            @ Matrix.Rotation(math.radians(roll), 4, 'Y'))


def lamp(mb, c, s, mat, yaw=0.0, pitch=0.0, housing="Plastic"):
    """Фара/фонарь: тёмный корпус + светящееся стекло."""
    r = rot(yaw, pitch)
    if housing:
        mb.box(c, (s[0] + 0.04, s[1] + 0.02, s[2] + 0.04), housing, bevel=0.012, rot=r)
    off = r @ Vector((0, -0.012, 0, 0))
    mb.box((c[0] + off.x, c[1] + off.y, c[2] + off.z), s, mat, bevel=0.01, rot=r)


def ring_stations(n):
    return [0.5 - 0.5 * math.cos(math.pi * k / (n - 1)) for k in range(n)]


# --------------------------------------------------------------------------
# Легковые
# --------------------------------------------------------------------------
def build_car(name, s):
    root = empty(name, (0, 0, 0))
    L, W = s["L"], s["W"]
    gt = s.get("gt", False)
    y_of = lambda t: -L / 2 + t * L
    t_of = lambda y: (y + L / 2) / L
    axles = [y_of(a) for a in s["ax"]]
    wr = s["wr"]
    flare = 0.075 if gt else 0.025

    def endf(t):
        return smooth01(min(t, 1 - t) / s["end"])

    def half_w(t):
        return W / 2 * (0.86 + 0.14 * endf(t)) - flare

    def top_z(t):
        if t < s["ws0"]:
            k = smooth01(t / s["ws0"])
            z = lerp(s["hood"], s["belt"], k ** (0.55 if gt else 0.75))
        elif t > s["rw1"]:
            z = lerp(s["belt"], s["trunk"], smooth01((t - s["rw1"]) / max(1e-3, 1 - s["rw1"])))
        else:
            z = s["belt"]
        return z - (1 - endf(t)) * (0.12 if gt else 0.07)

    def bot_z(t):
        y = y_of(t)
        z = s["clr"] + (1 - endf(t)) * (0.05 if gt else 0.1)
        R = wr + 0.05
        for ay in axles:
            d = abs(y - ay)
            if d < R:
                z = max(z, wr + math.sqrt(R * R - d * d))
        return z

    mb = MB()

    # ---------- нижняя часть кузова ----------
    stations = ring_stations(60)
    rings = [body_section(y_of(t), half_w(t), bot_z(t), top_z(t), 0.03 if gt else 0.04) for t in stations]

    def body_mat(i, j, n):
        seg = BODY_SEG[j]
        if seg == "under":
            return "Plastic"
        if seg == "rocker" and (gt or s.get("cladding")):
            return "Plastic"
        return "Paint"

    mb.loft(rings, body_mat, cap_mat="Paint")

    # ---------- кабина ----------
    gst = [lerp(s["ws0"] - 0.012, s["rw1"] + 0.004, k / 27) for k in range(28)]
    tb = (s["ws1"] + s["rf1"]) / 2 if s.get("doors", 4) == 4 else -1

    def roof_z(t):
        if t < s["ws1"]:
            k = max(0.0, (t - s["ws0"]) / (s["ws1"] - s["ws0"]))
            return lerp(s["belt"], s["H"], k ** (0.8 if gt else 0.9))
        if t > s["rf1"]:
            k = min(1.0, (t - s["rf1"]) / max(1e-3, s["rw1"] - s["rf1"]))
            return lerp(s["H"], max(s["trunk"], s["belt"]), k ** (0.9 if gt else 1.15))
        mid = (s["ws1"] + s["rf1"]) / 2
        return s["H"] + 0.015 * (1 - abs(t - mid) / max(1e-3, (s["rf1"] - s["ws1"]) / 2))

    grings = []
    for t in gst:
        hw = half_w(t)
        hwb = hw - 0.09
        hwt = hw * s["roofW"] / (1 - s["tumble"]) * (1 - s["tumble"])
        grings.append(glass_section(y_of(t), hwb, min(hwt, hwb - 0.05), s["belt"] - 0.1, s["belt"], roof_z(t)))

    def glass_mat(i, j, n):
        t = gst[i]
        seg = GLASS_SEG[j]
        if seg == "bottom":
            return "Plastic"
        if seg == "seal":
            return "Plastic"
        front = t < s["ws1"]
        back = t > s["rf1"]
        if seg in ("roof", "edge"):
            if front or (back and not s.get("van")):
                return "Glass"
            if seg == "edge":
                return "Paint" if gt else "Plastic"
            return "Paint"
        # боковое окно
        if s.get("van") and t > 0.4:
            return "Paint"
        if front:
            return "Paint"           # передняя стойка
        if back:
            return "Glass" if (s.get("rear_glass") and t < s["rw1"] - 0.03) else "Paint"
        if tb > 0 and abs(t - tb) < 0.02:
            return "Plastic"         # средняя стойка
        if abs(t - s["ws1"]) < 0.012 or abs(t - s["rf1"]) < 0.012:
            return "Plastic"
        return "Glass"

    mb.loft(grings, glass_mat, cap_mat="Paint" if s.get("van") else "Glass")

    fy, ry = -L / 2, L / 2
    hz, tz = s["hood"], s["trunk"]
    hwn = half_w(0.04)

    # ---------- расширители арок ----------
    for ay in axles:
        for sx in (-1, 1):
            n = 14
            R = wr + 0.07
            for k in range(n):
                a0 = math.pi * k / n
                a1 = math.pi * (k + 1) / n
                p0 = Vector((0, ay + math.cos(a0) * R, wr + math.sin(a0) * R))
                p1 = Vector((0, ay + math.cos(a1) * R, wr + math.sin(a1) * R))
                mid = (p0 + p1) / 2
                hwm = half_w(t_of(mid.y))
                d = p1 - p0
                q = Vector((0, 1, 0)).rotation_difference(d.normalized()).to_matrix().to_4x4()
                mb.box((sx * (hwm + flare / 2 - 0.01), mid.y, mid.z), (flare + 0.04, d.length + 0.02, 0.07),
                       "Plastic" if s.get("cladding") else "Paint", rot=q)

    # ---------- перед ----------
    if gt:
        # тонкие фары, уходящие назад по крылу
        for sx in (-1, 1):
            lamp(mb, (sx * hwn * 0.66, fy + 0.3, hz + 0.02), (0.34, 0.2, 0.045), "HeadLight", yaw=sx * 18, pitch=-24)
        # три воздухозаборника с сеткой
        mb.box((0, fy + 0.05, s["clr"] + 0.2), (0.75, 0.12, 0.16), "Grille", bevel=0.03)
        for sx in (-1, 1):
            mb.box((sx * hwn * 0.62, fy + 0.08, s["clr"] + 0.18), (0.42, 0.14, 0.2), "Grille", bevel=0.03)
        # сплиттер и канарды
        mb.box((0, fy + 0.02, s["clr"] - 0.01), (W * 0.94, 0.42, 0.035), "Plastic")
        for sx in (-1, 1):
            for k, zz in enumerate((0.2, 0.32)):
                mb.box((sx * (W / 2 - 0.02), fy + 0.25 + k * 0.05, s["clr"] + zz), (0.05, 0.3, 0.02), "Plastic",
                       rot=rot(0, 0, sx * 12))
        # жабры на капоте
        for sx in (-1, 1):
            for k in range(6):
                yy = y_of(0.17) + k * 0.075
                mb.box((sx * 0.38, yy, top_z(t_of(yy)) + 0.035), (0.42, 0.028, 0.018), "Grille", rot=rot(0, -25))
        # жабры на крыльях за передним колесом
        for sx in (-1, 1):
            for k in range(5):
                yy = axles[0] + 0.15 + k * 0.07
                mb.box((sx * (half_w(t_of(yy)) - 0.18), yy, top_z(t_of(yy)) + 0.03), (0.26, 0.025, 0.016),
                       "Grille", rot=rot(0, -25))
            # боковой выход воздуха за аркой
            mb.box((sx * (half_w(t_of(axles[0] + 0.55)) + 0.005), axles[0] + 0.55, wr + 0.18),
                   (0.03, 0.28, 0.22), "Grille", bevel=0.01)
            # порог-юбка
            mb.box((sx * (half_w(0.5) + 0.01), (axles[0] + axles[1]) / 2, s["clr"] + 0.07),
                   (0.08, axles[1] - axles[0] - 2 * wr - 0.2, 0.1), "Plastic", bevel=0.02)
    else:
        for sx in (-1, 1):
            lamp(mb, (sx * hwn * 0.68, fy + 0.13, hz - 0.08), (0.36, 0.14, 0.11), "HeadLight", yaw=sx * 10, pitch=-15)
            # противотуманки
            mb.cyl((sx * hwn * 0.72, fy + 0.07, s["clr"] + 0.2), 0.045, 0.04, "HeadLight", axis='Y', segs=12)
        # решётка радиатора в хромовой рамке
        mb.box((0, fy + 0.06, hz - 0.13), (W * 0.36, 0.06, 0.17), "Chrome", bevel=0.03)
        mb.box((0, fy + 0.045, hz - 0.13), (W * 0.33, 0.06, 0.14), "Grille", bevel=0.02)
        # нижний воздухозаборник и номер
        mb.box((0, fy + 0.07, s["clr"] + 0.15), (W * 0.5, 0.06, 0.12), "Grille", bevel=0.02)
        mb.box((0, fy + 0.035, s["clr"] + 0.3), (0.52, 0.03, 0.12), "Plate")

    # ---------- зад ----------
    if gt:
        mb.box((0, ry - 0.04, tz - 0.06), (W * 0.82, 0.05, 0.045), "TailLight", bevel=0.01)
        for sx in (-1, 1):
            lamp(mb, (sx * W * 0.38, ry - 0.06, tz - 0.08), (0.28, 0.06, 0.08), "TailLight", yaw=-sx * 20)
        # диффузор с рёбрами
        mb.box((0, ry - 0.1, s["clr"] + 0.1), (W * 0.78, 0.3, 0.14), "Plastic")
        for k in range(5):
            mb.box((-0.5 + k * 0.25, ry - 0.05, s["clr"] + 0.1), (0.02, 0.34, 0.16), "Plastic")
        for sx in (-1, 1):
            mb.cyl((sx * 0.14, ry - 0.02, s["clr"] + 0.22), 0.055, 0.22, "Chrome", axis='Y', segs=14)
        # антикрыло на изогнутых стойках («лебединая шея»)
        wy, wz = ry - 0.2, tz + 0.42
        mb.box((0, wy, wz), (W * 0.95, 0.34, 0.035), "Plastic", bevel=0.012, rot=rot(0, 8))
        mb.box((0, wy + 0.14, wz + 0.05), (W * 0.95, 0.12, 0.025), "Plastic", rot=rot(0, 25))
        for sx in (-1, 1):
            mb.box((sx * W * 0.48, wy + 0.02, wz - 0.02), (0.02, 0.48, 0.22), "Plastic", bevel=0.01)
            pts = [(sx * 0.42, ry - 0.55, tz - 0.02), (sx * 0.42, ry - 0.45, tz + 0.25),
                   (sx * 0.42, ry - 0.3, tz + 0.45), (sx * 0.42, wy - 0.05, wz + 0.04)]
            for a, b in zip(pts, pts[1:]):
                mb.beam(a, b, 0.04, "Plastic")
        # зеркала на ножках
        my = y_of(s["ws0"] + 0.05)
        for sx in (-1, 1):
            bx = sx * (half_w(s["ws0"]) + 0.12)
            mb.beam((sx * (half_w(s["ws0"]) - 0.12), my, s["belt"] + 0.02), (bx, my - 0.03, s["belt"] + 0.12), 0.025,
                    "Plastic")
            mb.box((bx, my - 0.03, s["belt"] + 0.14), (0.17, 0.09, 0.09), "Paint", bevel=0.03)
    else:
        for sx in (-1, 1):
            # фонари заходят на бок
            lamp(mb, (sx * W * 0.36, ry - 0.06, tz - 0.12), (0.4, 0.07, 0.15), "TailLight")
            lamp(mb, (sx * (half_w(0.985) - 0.02), ry - 0.2, tz - 0.12), (0.06, 0.22, 0.13), "TailLight")
            mb.box((sx * W * 0.4, ry - 0.02, s["clr"] + 0.22), (0.12, 0.03, 0.05), "TailLight")  # катафот
        mb.box((0, ry + 0.005, s["clr"] + 0.34), (0.52, 0.03, 0.12), "Plate")
        mb.box((0, ry - 0.06, s["clr"] + 0.1), (W * 0.8, 0.14, 0.12), "Plastic")
        mb.cyl((0.5, ry - 0.03, s["clr"] + 0.08), 0.035, 0.18, "Chrome", axis='Y', segs=10)
        # зеркала
        my = y_of(s["ws0"] + 0.035)
        for sx in (-1, 1):
            mb.box((sx * (half_w(s["ws0"]) + 0.07), my, s["belt"] + 0.09), (0.16, 0.1, 0.12), "Paint", bevel=0.035)
            mb.box((sx * (half_w(s["ws0"]) + 0.0), my + 0.04, s["belt"] + 0.05), (0.06, 0.06, 0.05), "Plastic")

    # ---------- двери: щели и ручки ----------
    if not gt:
        doors = s.get("doors", 4)
        cuts = [s["ws0"] + 0.01, s["rf1"] - 0.01 if doors == 2 else tb, s["rf1"] - 0.01] if doors else []
        if s.get("van"):
            cuts = [s["ws0"] + 0.02, 0.4, 0.55]
        for ct in cuts:
            if ct <= 0:
                continue
            yy = y_of(ct)
            for sx in (-1, 1):
                z0, z1 = bot_z(ct) + 0.06, s["belt"] - 0.01
                mb.box((sx * (half_w(ct) - 0.002), yy, (z0 + z1) / 2), (0.012, 0.012, z1 - z0), "Plastic")
        handle_ts = [s["ws0"] + 0.1] + ([tb + 0.06] if doors == 4 and tb > 0 else [])
        for ht in handle_ts:
            for sx in (-1, 1):
                mb.box((sx * (half_w(ht) + 0.004), y_of(ht), s["belt"] - 0.12), (0.02, 0.14, 0.03), "Chrome",
                       bevel=0.008)

    # ---------- особенности ----------
    if s.get("rails"):
        for sx in (-1, 1):
            mb.box((sx * half_w(0.6) * s["roofW"] * 0.82, y_of((s["ws1"] + s["rf1"]) / 2), s["H"] + 0.06),
                   (0.045, L * (s["rf1"] - s["ws1"]) * 0.9, 0.04), "Chrome", bevel=0.01)
    if s.get("taxi"):
        mb.box((0, y_of(0.56), s["H"] + 0.1), (0.62, 0.26, 0.16), "TaxiSign", bevel=0.03)
        mb.box((0, y_of(0.56), s["H"] + 0.02), (0.7, 0.3, 0.04), "Plastic")
    if s.get("bed"):
        y0, y1 = y_of(s["rw1"] + 0.01), ry - 0.05
        for sx in (-1, 1):
            mb.box((sx * (W / 2 - 0.08), (y0 + y1) / 2, s["belt"] + 0.07), (0.08, y1 - y0, 0.14), "Paint")
            mb.box((sx * (W / 2 - 0.08), (y0 + y1) / 2, s["belt"] + 0.15), (0.1, y1 - y0, 0.02), "Plastic")
        mb.box((0, y1, s["belt"] + 0.07), (W - 0.12, 0.08, 0.14), "Paint")
        mb.box((0, (y0 + y1) / 2, s["belt"] + 0.005), (W - 0.24, y1 - y0 - 0.1, 0.02), "Plastic")
    if s.get("van"):
        mb.box((0, ry - 0.01, s["H"] * 0.55), (0.02, 0.02, s["H"] * 0.8), "Plastic")

    body = mb.build(name + "_Body", parent=root)
    body.name = "Body"

    # ---------- колёса ----------
    tw = 0.31 if gt else 0.23
    for ai, ay in enumerate(axles):
        for sx in (-1, 1):
            build_wheel("Wheel_%d%s" % (ai, "L" if sx > 0 else "R"),
                        (sx * (W / 2 - tw / 2 - (0.01 if gt else 0.06)), ay, wr), wr, tw, sx, root,
                        spokes=6 if gt else (5 if ai % 2 == 0 else 5), sport=gt)

    # ---------- поворотники ----------
    k = 0
    for sx in (-1, 1):
        for (yy, zz) in ((fy + 0.16, hz - 0.1), (ry - 0.08, tz - 0.2)):
            k += 1
            ib = MB()
            ib.box((0, 0, 0), (0.12, 0.07, 0.05), "IndicatorOff", bevel=0.01)
            ib.build("Ind_%d" % k, parent=root, location=(sx * (hwn * 0.88), yy, zz))
    empty("Nose", (0, fy, 0.5), root)
    return root


def build_wheel(name, pos, r, tw, side, parent, spokes=5, sport=False):
    """Колесо: профиль шины, диск со спицами, тормозной диск и суппорт. Ось — X."""
    mb = MB()
    # шина (тело вращения): профиль в координатах (x вдоль оси, радиус)
    prof = [(-tw / 2, r * 0.7), (-tw / 2, r * 0.9), (-tw / 2 + 0.03, r * 0.98), (-tw / 2 + 0.06, r),
            (tw / 2 - 0.06, r), (tw / 2 - 0.03, r * 0.98), (tw / 2, r * 0.9), (tw / 2, r * 0.7)]
    n = 24
    rings = []
    for x, rr in prof:
        rings.append([(x, rr * math.cos(2 * math.pi * k / n), rr * math.sin(2 * math.pi * k / n)) for k in range(n)])
    base = len(mb.verts)
    for rg in rings:
        mb.verts.extend(rg)
    for i in range(len(rings) - 1):
        for k in range(n):
            a = base + i * n + k
            b = base + i * n + (k + 1) % n
            c = base + (i + 1) * n + (k + 1) % n
            d = base + (i + 1) * n + k
            mb.faces.append([a, b, c, d])
            mb.fmat.append(mb.mat("Tyre"))
            mb.fsmooth.append(True)
    out = side * (tw / 2 - 0.035)
    # тормоз
    mb.cyl((side * -0.02, 0, 0), r * 0.62, 0.03, "Steel", axis='X', segs=20)
    mb.box((side * 0.0, -r * 0.42, r * 0.22), (0.07, 0.16, 0.2), "Caliper", bevel=0.02)
    # обод и спицы
    mb.cyl((side * (tw / 2 - 0.08), 0, 0), r * 0.7, 0.06, "Rim", axis='X', segs=24)
    for k in range(spokes):
        a = 2 * math.pi * k / spokes
        rm = Matrix.Rotation(a, 4, 'X')
        c = rm @ Vector((out, 0, r * 0.36))
        mb.box(c[:], (0.04, 0.085 if not sport else 0.07, r * 0.56), "Rim", rot=rm, bevel=0.01)
        if sport:  # двойные спицы
            rm2 = Matrix.Rotation(a + math.radians(8), 4, 'X')
            c2 = rm2 @ Vector((out - side * 0.01, 0, r * 0.38))
            mb.box(c2[:], (0.03, 0.04, r * 0.5), "Rim", rot=rm2)
    mb.cyl((out + side * 0.01, 0, 0), r * 0.15, 0.06, "Chrome" if not sport else "Caliper", axis='X', segs=12)
    # обод-закраина
    mb.cyl((out, 0, 0), r * 0.71, 0.02, "Chrome" if not sport else "Rim", axis='X', segs=24)
    return mb.build(name, parent=parent, location=pos)


# --------------------------------------------------------------------------
# Автобус и фура
# --------------------------------------------------------------------------
def build_bus(name):
    root = empty(name, (0, 0, 0))
    L, W, H = 11.5, 2.55, 3.15
    mb = MB()
    mb.box((0, 0, 0.45 + (H - 0.45) / 2), (W, L, H - 0.45), "Paint", bevel=0.14, segs=3)
    for sx in (-1, 1):
        mb.box((sx * (W / 2 + 0.006), 0.6, 2.0), (0.02, L - 2.6, 1.15), "Glass")
        for k in range(7):
            mb.box((sx * (W / 2 + 0.012), -L / 2 + 1.9 + k * (L - 2.6) / 6, 2.0), (0.02, 0.1, 1.15), "Plastic")
        mb.box((sx * (W / 2 + 0.01), 0.6, 1.33), (0.02, L - 2.6, 0.08), "Chrome")
        mb.box((sx * (W / 2 + 0.01), 0.6, 0.6), (0.03, L - 1.0, 0.18), "Plastic")
    mb.box((-W / 2 - 0.008, -L / 2 + 1.0, 1.6), (0.02, 1.1, 2.3), "Glass")       # передняя дверь
    mb.box((0, -L / 2 - 0.006, 1.95), (W - 0.2, 0.02, 1.7), "Glass")
    mb.box((0, -L / 2 - 0.012, 2.95), (W * 0.7, 0.02, 0.22), "NeonOrange")
    mb.box((0, L / 2 + 0.006, 2.3), (W - 0.4, 0.02, 0.9), "Glass")
    mb.box((0, 1.0, H + 0.15), (1.6, 2.6, 0.3), "Plastic", bevel=0.06)
    for sx in (-1, 1):
        lamp(mb, (sx * 0.9, -L / 2 - 0.01, 0.75), (0.42, 0.04, 0.16), "HeadLight")
        lamp(mb, (sx * 1.05, L / 2 + 0.01, 0.95), (0.22, 0.04, 0.45), "TailLight")
        mb.box((sx * (W / 2 + 0.02), -L / 2 + 0.3, 2.4), (0.15, 0.2, 0.35), "Plastic")
    mb.box((0, -L / 2 - 0.03, 0.45), (W, 0.12, 0.32), "Plastic")
    body = mb.build(name + "_Body", parent=root)
    body.name = "Body"
    for ai, ay in enumerate((-L / 2 + 2.4, L / 2 - 2.8)):
        for sx in (-1, 1):
            build_wheel("Wheel_%d%s" % (ai, "L" if sx > 0 else "R"), (sx * (W / 2 - 0.2), ay, 0.5), 0.5, 0.32, sx, root)
    _indicators(root, W, ((-L / 2 - 0.02, 1.0), (L / 2 + 0.02, 1.3)))
    empty("Nose", (0, -L / 2, 0.5), root)
    return root


def build_truck(name):
    root = empty(name, (0, 0, 0))
    L, W = 11.5, 2.5
    cabL = 2.3
    fy = -L / 2
    mb = MB()
    mb.box((0, fy + cabL / 2, 0.6 + 1.25), (W, cabL, 2.5), "Paint", bevel=0.14, segs=3)
    mb.box((0, fy - 0.006, 2.25), (W - 0.25, 0.02, 0.9), "Glass")
    for sx in (-1, 1):
        mb.box((sx * (W / 2 + 0.006), fy + 0.7, 2.25), (0.02, 0.9, 0.75), "Glass")
        mb.box((sx * (W / 2 + 0.18), fy + 0.25, 2.2), (0.06, 0.14, 0.5), "Plastic")
        mb.beam((sx * (W / 2), fy + 0.35, 2.5), (sx * (W / 2 + 0.18), fy + 0.25, 2.4), 0.03, "Chrome")
        mb.box((sx * (W / 2 + 0.01), fy + 1.3, 1.4), (0.03, 1.0, 0.05), "Chrome")
        mb.cyl((sx * 1.0, fy + cabL + 0.1, 3.3), 0.09, 1.6, "Chrome", segs=12)       # выхлопные трубы
    mb.box((0, fy - 0.012, 1.2), (1.5, 0.05, 0.8), "Chrome", bevel=0.03)
    mb.box((0, fy - 0.02, 1.2), (1.35, 0.05, 0.7), "Grille")
    mb.box((0, fy - 0.07, 0.55), (W, 0.16, 0.34), "Plastic", bevel=0.03)
    for sx in (-1, 1):
        lamp(mb, (sx * 0.95, fy - 0.08, 0.72), (0.34, 0.04, 0.14), "HeadLight")
        for k in range(3):
            mb.box((sx * 0.2 + k * 0.0 + sx * k * 0.25, fy + 0.3, 3.18), (0.14, 0.1, 0.07), "NeonOrange")
    mb.box((0, fy + cabL - 0.3, 3.3), (W - 0.2, 0.9, 0.5), "Paint", bevel=0.1)
    for sx in (-1, 1):
        mb.cyl((sx * 0.95, fy + cabL + 0.5, 0.75), 0.3, 1.2, "Chrome", axis='Y', segs=16)
    tL = L - cabL - 0.4
    ty = L / 2 - tL / 2
    mb.box((0, ty, 1.25 + 1.3), (W, tL, 2.6), "Trailer", bevel=0.04)
    for k in range(int(tL)):
        yy = ty - tL / 2 + 0.5 + k
        for sx in (-1, 1):
            mb.box((sx * (W / 2 + 0.012), yy, 2.55), (0.02, 0.05, 2.5), "Steel")
    for k in range(5):
        yy = ty - tL / 2 + 0.8 + k * (tL - 1.6) / 4
        for sx in (-1, 1):
            mb.box((sx * (W / 2 + 0.02), yy, 1.3), (0.02, 0.12, 0.06), "NeonOrange")
    mb.box((0, ty, 1.15), (W * 0.9, tL, 0.2), "Plastic")
    for sx in (-1, 1):
        mb.box((sx * (W / 2 - 0.05), ty + 1.0, 0.85), (0.05, tL * 0.45, 0.25), "Steel")      # боковая защита
        lamp(mb, (sx * 0.9, L / 2 + 0.012, 1.2), (0.32, 0.03, 0.18), "TailLight")
    mb.box((0, L / 2 + 0.02, 0.9), (W, 0.08, 0.12), "Steel")
    body = mb.build(name + "_Body", parent=root)
    body.name = "Body"
    for ai, ay in enumerate((fy + 1.2, fy + cabL + 1.6, fy + cabL + 2.9, L / 2 - 2.0, L / 2 - 0.9)):
        for sx in (-1, 1):
            build_wheel("Wheel_%d%s" % (ai, "L" if sx > 0 else "R"), (sx * (W / 2 - 0.22), ay, 0.52), 0.52, 0.34, sx, root)
    _indicators(root, W, ((fy - 0.04, 0.95), (L / 2 + 0.02, 1.45)))
    empty("Nose", (0, fy, 0.5), root)
    return root


def _indicators(root, W, spots):
    k = 0
    for sx in (-1, 1):
        for yy, zz in spots:
            k += 1
            ib = MB()
            ib.box((0, 0, 0), (0.16, 0.05, 0.1), "IndicatorOff")
            ib.build("Ind_%d" % k, parent=root, location=(sx * (W / 2 - 0.15), yy, zz))


def all_cars():
    out = []
    for n, s in CARS.items():
        out.append((n, lambda n=n, s=s: build_car(n, s)))
    out.append(("Bus", lambda: build_bus("Bus")))
    out.append(("Truck", lambda: build_truck("Truck")))
    return out
