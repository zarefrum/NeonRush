"""Подробный список объектов GLB: имя, родитель, материалы, центр/размер, поворот.
blender -b --factory-startup -P dump_glb.py -- <file.glb> <out.txt> [maxobjs]"""
import sys
import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
path, out = argv[0], argv[1]
maxn = int(argv[2]) if len(argv) > 2 else 400
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=path)
lines = []
objs = sorted(bpy.context.scene.objects, key=lambda o: o.name)
for o in objs[:maxn]:
    rot = o.matrix_world.to_euler()
    s = "%-40s %-6s par=%-28s rot=(%.0f,%.0f,%.0f)" % (o.name[:40], o.type, (o.parent.name if o.parent else "-")[:28],
                                                          rot.x * 57.3, rot.y * 57.3, rot.z * 57.3)
    if o.type == 'MESH':
        pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
        mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        c, d = (mn + mx) / 2, mx - mn
        mats = [m.name for m in o.data.materials if m]
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        s += " ctr=(%.2f,%.2f,%.2f) size=(%.2f,%.2f,%.2f) tris=%d mats=%s" % (c.x, c.y, c.z, d.x, d.y, d.z, tris, ",".join(mats)[:120])
    lines.append(s)
lines.append("--- materials")
for m in bpy.data.materials:
    info = []
    if m.use_nodes:
        bsdf = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            bc = bsdf.inputs['Base Color']
            info.append("base=(%.2f,%.2f,%.2f,%.2f)" % tuple(bc.default_value))
            if bc.is_linked:
                info.append("tex")
            info.append("met=%.2f rough=%.2f" % (bsdf.inputs['Metallic'].default_value, bsdf.inputs['Roughness'].default_value))
            em = bsdf.inputs.get('Emission Color')
            if em and (em.is_linked or max(em.default_value[:3]) > 0.01):
                info.append("EMIS" + ("tex" if em.is_linked else "(%.2f,%.2f,%.2f)" % tuple(em.default_value[:3])))
            if bsdf.inputs['Alpha'].is_linked or bsdf.inputs['Alpha'].default_value < 0.99:
                info.append("ALPHA=%.2f" % bsdf.inputs['Alpha'].default_value)
    lines.append("  %-50s %s" % (m.name[:50], " ".join(info)))
with open(out, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
