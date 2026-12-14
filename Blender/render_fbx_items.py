"""Рендер каждого ребёнка FBX-набора сбоку (орто): вид спереди (-Y) и справа (+X).
blender -b --factory-startup -P render_fbx_items.py -- <file.fbx> <outdir>"""
import os
import sys
import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
path, out = argv[0], argv[1]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'FLAT'
sc.display.shading.color_type = 'MATERIAL'
sc.render.resolution_x, sc.render.resolution_y = 400, 400
sc.world = bpy.data.worlds.new("w")
sc.world.color = (0.8, 0.8, 0.85)
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
cam.data.type = 'ORTHO'
sc.collection.objects.link(cam)
sc.camera = cam
meshes = [o for o in sc.objects if o.type == 'MESH']
for o in meshes:
    for x in meshes:
        x.hide_render = x is not o
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    c = (mn + mx) / 2
    cam.data.ortho_scale = max((mx - mn).x, (mx - mn).y, (mx - mn).z) * 1.15
    for tag, d in (("front", Vector((0, -1, 0))), ("side", Vector((1, 0, 0)))):
        cam.location = c + d * 50
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(out, "%s__%s.png" % (o.name, tag))
        bpy.ops.render.render(write_still=True)
