"""Крупное превью одной машины с трёх сторон (Eevee, блестящая краска).
blender -b --factory-startup -P preview_car.py -- <имя> <out.png>"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402
import nr_common  # noqa: E402
import nr_cars  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
name, out = argv[0], argv[1]

COL = {"Paint": ((0.75, 0.03, 0.03), 0.25, 0.3), "Glass": ((0.02, 0.025, 0.03), 0.05, 0.0),
       "Plastic": ((0.02, 0.02, 0.02), 0.5, 0.0), "Chrome": ((0.9, 0.9, 0.9), 0.1, 1.0),
       "Tyre": ((0.015, 0.015, 0.015), 0.8, 0.0), "Rim": ((0.6, 0.6, 0.62), 0.25, 1.0),
       "HeadLight": ((1, 1, 0.95), 0.1, 0.0), "TailLight": ((0.9, 0.02, 0.02), 0.1, 0.0),
       "IndicatorOff": ((0.8, 0.4, 0.0), 0.2, 0.0), "Grille": ((0.01, 0.01, 0.01), 0.6, 0.0),
       "Plate": ((0.9, 0.9, 0.9), 0.4, 0.0), "Caliper": ((0.9, 0.75, 0.05), 0.3, 0.0),
       "TaxiSign": ((1, 0.8, 0.1), 0.3, 0.0), "Trailer": ((0.8, 0.8, 0.8), 0.4, 0.0),
       "Steel": ((0.4, 0.4, 0.42), 0.4, 1.0), "NeonOrange": ((1, 0.5, 0.1), 0.3, 0.0)}

nr_common.clear_scene()
fn = dict(nr_cars.all_cars())[name]
root = fn()
for nm, (c, r, m) in COL.items():
    mat = nr_common.material(nm)
    mat.use_nodes = True
    b = mat.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (c[0], c[1], c[2], 1)
    b.inputs["Roughness"].default_value = r
    b.inputs["Metallic"].default_value = m
    if nm in ("HeadLight", "TailLight"):
        b.inputs["Emission Color"].default_value = (c[0], c[1], c[2], 1)
        b.inputs["Emission Strength"].default_value = 2.0

sc = bpy.context.scene
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
sc.render.resolution_x, sc.render.resolution_y = 900, 560
w = bpy.data.worlds.new("w")
sc.world = w
w.use_nodes = True
bg = w.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.32, 0.33, 0.36, 1)
bg.inputs[1].default_value = 1.0
# пол
bpy.ops.mesh.primitive_plane_add(size=60)
fl = bpy.context.object
fm = bpy.data.materials.new("floor")
fm.use_nodes = True
fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.25, 0.25, 0.27, 1)
fl.data.materials.append(fm)
# свет
for loc, e in (((4, -6, 8), 600), ((-6, 3, 5), 300), ((0, 8, 3), 200)):
    ld = bpy.data.lights.new("l", 'AREA')
    ld.energy = e
    ld.size = 5
    lo = bpy.data.objects.new("l", ld)
    lo.location = loc
    lo.rotation_euler = (Vector((0, 0, 0.6)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    sc.collection.objects.link(lo)

L = max(o.dimensions.y for o in sc.objects if o.type == 'MESH')
cd = bpy.data.cameras.new("c")
cd.lens = 50
cam = bpy.data.objects.new("c", cd)
sc.collection.objects.link(cam)
sc.camera = cam
views = [(Vector((0.9, -1.15, 0.45)), "a"), (Vector((1.0, 0.0, 0.18)), "b"), (Vector((-0.8, 1.1, 0.5)), "c"),
         (Vector((0.0, -1.0, 0.25)), "d")]
center = Vector((0, 0, 0.6 if L < 7 else 1.5))
paths = []
for d, tag in views:
    cam.location = center + d.normalized() * L * 1.45
    cam.rotation_euler = (center - cam.location).to_track_quat('-Z', 'Y').to_euler()
    p = out.replace(".png", "_%s.png" % tag)
    sc.render.filepath = p
    bpy.ops.render.render(write_still=True)
    paths.append(p)
print("NR_PREV", ";".join(paths))
