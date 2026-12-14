"""
Neon Rush — генератор 3D-моделей.
Запуск:
  blender -b --factory-startup -P make_assets.py -- <папка_FBX> [<папка_превью>] [фильтр]
Создаёт FBX для Unity (машины, дома, фонари, пальмы, указатели, щиты) и, если указана папка превью,
картинку каждой модели.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import nr_common  # noqa: E402
import nr_cars  # noqa: E402
import nr_city  # noqa: E402

# цвета только для превью (в Unity материалы подменяются на игровые)
PREVIEW = {
    "Paint": (0.7, 0.05, 0.05), "Glass": (0.05, 0.07, 0.1), "Plastic": (0.03, 0.03, 0.03),
    "Chrome": (0.8, 0.8, 0.85), "Tyre": (0.02, 0.02, 0.02), "Rim": (0.6, 0.6, 0.65),
    "HeadLight": (1, 1, 0.9), "TailLight": (1, 0.05, 0.05), "IndicatorOff": (0.6, 0.3, 0.0),
    "Grille": (0.02, 0.02, 0.02), "Plate": (0.9, 0.9, 0.9), "Caliper": (0.9, 0.8, 0.1),
    "TaxiSign": (1, 0.85, 0.1), "Trailer": (0.85, 0.85, 0.85),
    "Facade0": (0.95, 0.6, 0.7), "Facade1": (0.92, 0.82, 0.66), "Facade2": (0.92, 0.92, 0.9),
    "Facade3": (0.55, 0.85, 0.82), "Facade4": (0.75, 0.68, 0.9), "Facade5": (0.98, 0.7, 0.55),
    "GlassFacade": (0.15, 0.25, 0.4), "GlassFacade2": (0.1, 0.3, 0.35), "GlassCyl": (0.15, 0.22, 0.4),
    "ShopGlass": (1, 0.8, 0.5), "Trim": (0.95, 0.95, 0.95), "RoofDark": (0.1, 0.1, 0.12),
    "Steel": (0.4, 0.42, 0.45), "Concrete": (0.5, 0.5, 0.5), "Awning0": (0.9, 0.2, 0.3),
    "Awning1": (0.2, 0.6, 0.6), "Awning2": (0.95, 0.95, 0.9),
    "NeonPink": (1, 0.2, 0.7), "NeonCyan": (0.2, 0.9, 1), "NeonPurple": (0.6, 0.3, 1),
    "NeonYellow": (1, 0.85, 0.2), "NeonRed": (1, 0.15, 0.15), "NeonOrange": (1, 0.5, 0.1),
    "LampWhite": (1, 1, 1), "LampWarm": (1, 0.8, 0.5), "RedLight": (1, 0, 0),
    "PalmTrunk": (0.35, 0.25, 0.15), "PalmLeaf": (0.1, 0.45, 0.2),
    "SignGreen": (0.0, 0.4, 0.2), "SignWhite": (1, 1, 1), "SignBlue": (0.1, 0.3, 0.8),
    "BillboardA": (0.8, 0.1, 0.2), "BillboardB": (0.2, 0.1, 0.5), "BillboardC": (0.05, 0.05, 0.1),
}


def setup_preview_scene():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'MATERIAL'
    sc.display.shading.show_cavity = True
    sc.render.resolution_x = 640
    sc.render.resolution_y = 480
    sc.render.film_transparent = False
    for name, col in PREVIEW.items():
        m = nr_common.material(name)
        m.diffuse_color = (col[0], col[1], col[2], 1.0)


def render_preview(root, path):
    sc = bpy.context.scene
    objs = [o for o in sc.objects if o.type == 'MESH']
    pts = []
    for o in objs:
        for c in o.bound_box:
            pts.append(o.matrix_world @ Vector(c))
    if not pts:
        return
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (mn + mx) / 2
    size = (mx - mn).length
    cam_data = bpy.data.cameras.new("cam")
    cam_data.lens = 40
    cam = bpy.data.objects.new("cam", cam_data)
    sc.collection.objects.link(cam)
    # вид спереди-сбоку (перед модели в -Y)
    direction = Vector((0.85, -1.0, 0.55)).normalized()
    cam.location = center + direction * size * 1.25
    cam.rotation_euler = (center - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
    prev = argv[1] if len(argv) > 1 and argv[1] != "-" else None
    flt = argv[2] if len(argv) > 2 else None
    os.makedirs(out, exist_ok=True)
    if prev:
        os.makedirs(prev, exist_ok=True)
        setup_preview_scene()

    jobs = nr_cars.all_cars() + nr_city.all_city()
    done = 0
    for name, fn in jobs:
        if flt and not any(f == name or (f.endswith("*") and name.startswith(f[:-1])) for f in flt.split(",")):
            continue
        nr_common.clear_scene()
        root = fn()
        nr_common.export(root, os.path.join(out, name + ".fbx"))
        if prev:
            render_preview(root, os.path.join(prev, name + ".png"))
        tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.context.scene.objects if o.type == 'MESH')
        print("NR_ASSET %s tris=%d" % (name, tris))
        done += 1
    print("NR_DONE %d" % done)


main()
