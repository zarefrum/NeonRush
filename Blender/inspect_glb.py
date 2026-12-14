"""Смотрит, что внутри скачанных GLB: объекты верхнего уровня, размеры, число треугольников, материалы.
blender -b --factory-startup -P inspect_glb.py -- <папка_загрузок> <out.txt>"""
import os
import sys
import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
root, out = argv[0], argv[1]
lines = []


def world_bbox(objs):
    pts = []
    for o in objs:
        if o.type == 'MESH':
            for c in o.bound_box:
                pts.append(o.matrix_world @ Vector(c))
    if not pts:
        return None
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def descendants(o):
    res = [o]
    for c in o.children:
        res += descendants(c)
    return res


for d in sorted(os.listdir(root)):
    path = os.path.join(root, d, d + ".glb")
    if not os.path.exists(path):
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    sc = bpy.context.scene
    meshes = [o for o in sc.objects if o.type == 'MESH']
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes)
    mats = sorted({m.name for o in meshes for m in o.data.materials if m})
    bb = world_bbox(meshes)
    lines.append("=== %s  meshes=%d tris=%d mats=%d" % (d, len(meshes), tris, len(mats)))
    if bb:
        size = bb[1] - bb[0]
        lines.append("  bbox size=(%.2f, %.2f, %.2f) min=(%.2f, %.2f, %.2f)" % (size.x, size.y, size.z, bb[0].x, bb[0].y, bb[0].z))
    lines.append("  mats: " + ", ".join(mats[:30]))
    # «группы»: дети корня, у которых есть меши (для наборов — отдельные машины/дома)
    roots = [o for o in sc.objects if o.parent is None]
    tops = roots
    while len(tops) == 1 and tops[0].children:
        tops = list(tops[0].children)
    for t in tops[:40]:
        objs = descendants(t)
        b = world_bbox(objs)
        if not b:
            continue
        s = b[1] - b[0]
        c = (b[0] + b[1]) / 2
        ms = [o for o in objs if o.type == 'MESH']
        tt = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in ms)
        names = ",".join(sorted({o.name for o in ms})[:6])
        lines.append("   - %-34s size=(%.2f,%.2f,%.2f) ctr=(%.1f,%.1f,%.1f) tris=%d  [%s]" % (t.name[:34], s.x, s.y, s.z, c.x, c.y, c.z, tt, names[:90]))
with open(out, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("NR_INSPECT_DONE")
