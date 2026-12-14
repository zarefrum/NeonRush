"""
Переводит скачанные со Sketchfab GLB в FBX для Unity + текстуры + manifest.json.

  blender -b --factory-startup -P convert_sketchfab.py -- <папка_загрузок> <папка_выхода> [<папка_превью>|-] [фильтр]

Что делает с каждой моделью:
  * запекает все повороты/масштабы в сетку, ставит модель носом в -Y (в Unity это +Z), низ на z=0, центр в 0;
  * подгоняет длину машины под реальную (если задана);
  * колёса собирает в 4 объекта Wheel_FL/FR/RL/RR с центром в оси (чтобы крутить в игре);
  * всё остальное сливает в один объект Body (меньше объектов — быстрее игра);
  * материалы фар/стоп-сигналов/стёкол/краски переименовывает в NR_HeadLight / NR_TailLight / NR_Glass / NR_Paint —
    в Unity им дадутся «ночные» материалы игры (фары светятся);
  * текстуры уменьшает и сохраняет в общую папку Textures (одинаковые — один раз).
Выход: <out>/<job>/<item>.fbx (или один fbx на набор зданий) + <out>/<job>/manifest.json + <out>/Textures/*.png
"""
import hashlib
import json
import math
import os
import re
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

# ---------------------------------------------------------------------------
# Что и как переводить
# ---------------------------------------------------------------------------
ZH = "Daniel Zhabotinsky"
CAR_RULES = dict(
    obj_head=r"headlight", obj_tail=r"brakelight|taillight|tail_?light",
    mat_head=r"head_?light", mat_tail=r"tail_?light|detail_glass_red",
    glass=r"glass|window|transperent|transparent",
)


def zh(job, name, title, kind, uid):
    return dict(id=job, cat="traffic", tex=1024, author=ZH, title=title, uid=uid,
                paint=r"_Bodymat$", items=[dict(name=name, kind=kind, front="+X")])


JOBS = [
    dict(id="P1_HSV010GT", cat="player", tex=2048, author="VuckyZ", title="Honda HSV-010 GT",
         uid="1c978e693a504ad089d57e040f47ed03", split_lights=r"^LIGHTS_(GLASS|POD)$",
         items=[dict(name="HSV010GT", kind="Sport", front="+X", length=4.67, display="HSV-010 GT")]),
    dict(id="P3_SkylineGT500", cat="player", tex=2048, author="vecarz", title="Nissan Skyline GT500",
         uid="0e24a69df7384890b59132005ec6c331",
         items=[dict(name="SkylineGT500", kind="Sport", front="-Y", length=4.67, display="SKYLINE GT500")]),
    zh("T06_Fairheaven", "Fairheaven", "Fairheaven LT '80 - Low Poly Model", "Sedan", "e2678da920cc4be68dbc193727919ffb"),
    zh("T07_Negotiator", "Negotiator", "Negotiator '80 - Low Poly Model", "Sedan", "892b2684fb37442299bfad9222cf331c"),
    zh("T08_Kiri86", "Kiri86", "Kiri '86 - Low Poly Model", "Sedan", "5c17c582ef9549798f694b660feea42a"),
    zh("T09_Riverside", "Riverside", "Riverside '88 - Low Poly Model", "Sedan", "8509a7f82665442592627940b7a1cfab"),
    zh("T10_Illinois", "Illinois", "Illinois '90 - Low Poly Model", "Sedan", "d604871eee5b4181bb298163b0b675b7"),
    zh("T11_Kiri10", "Kiri10", "Kiri '10 - Low Poly Model", "Sedan", "7fd6e15785fa4aa9bfd6e31eb7c97ba6"),
    zh("T12_CanyonTaxi", "CanyonTaxi", "Canyon '75 Taxi - Low Poly Model", "SUV", "9e8f92a215784f3d8aaaaeab1bef54c4"),
    zh("T13_ConquerPickup", "ConquerPickup", "Conquer Pickup '89 - Low Poly Model", "SUV", "6c48c94be8974dc7a5932f697c0ba68f"),
    zh("T14_Shvan", "Shvan", "Shvan '92 - Low Poly Model", "Van", "09d718c9cf72401b8534d265a06a803f"),
    zh("T15_LCT3000", "LCT3000", "LCT 3000 '07 - Low Poly Model", "Truck", "3be03b6a43aa41898c9ca806b8787052"),
    dict(id="T16_GenericPack", cat="traffic", tex=1024, author="Comrade1280", title="Generic passenger car pack",
         uid="20f9af9b8a404d5cb022ac6fe87f21f5", group="prefix", split_lights=r"optics",
         drop=r"^Cylinder001",
         items=[dict(name=n.replace(" ", ""), prefix=n, kind=k, front="+X" if n == "Coupe Body" else "-Y") for n, k in [
             ("Compact Body", "Sedan"), ("Coupe Body", "Sedan"), ("Hatchback Body", "Sedan"),
             ("minivan body", "Van"), ("Offroad Body", "SUV"), ("Pickup Body", "SUV"), ("Sedan Body", "Sedan"),
             ("Sport body", "Sedan"), ("SUV Body", "SUV"), ("Wagon Body", "Sedan")]]),
    dict(id="T18_CivilPack", cat="traffic", tex=1024, author="Comrade1280", title="Generic civil service vehicles pack",
         uid="8ff2a13f30914932a70c7950cfa58465", group="top", split_lights=r"optics",
         items=[dict(name=n, top=n, kind=k, front="-Y") for n, k in [
             ("citybus", "Truck"), ("school_bus", "Truck"), ("taxi", "Sedan"), ("police_sedan", "Sedan"),
             ("postvan", "Van"), ("ambulance", "Van")]]),
    # --- здания и улица ---
    dict(id="B21_Downtown", cat="building", tex=1024, author=ZH, title="Downtown Buildings Set - Low Poly Model",
         uid="7378e7fb9c914c39880d9913a6f4e1d6", group="top", items="ALL"),
    dict(id="B23_Brownstone", cat="building", tex=1024, author=ZH, title="Brownstone Building Set - Low Poly Model",
         uid="b15e6344acd844eabc823e1cc8332574", group="top", items="ALL"),
    dict(id="B25_NightSkyline", cat="skyline", tex=1024, author="99.Miles", title="Low Poly Night City Building Skyline",
         uid="b0035b8713b048bb8ddf311ee67c28c8", group="top", items="ALL"),
    dict(id="B26_AsianNight", cat="skyline", tex=1024, author="99.Miles", title="Asian Themed Low Poly Night City Buildings",
         uid="9f0343aff4814b758dc6e905aba5b5e0", group="top", items="ALL"),
    dict(id="B30_StreetLights", cat="streetlight", tex=512, author="KMB3D", title="Various Low-Poly Street Lights",
         uid="1173b0c4d9b0400bbeaafbee0e94ca59", group="top", items="ALL"),
    dict(id="B32_ConcreteBarrier", cat="barrier", tex=512, author="YadroGames", title="Concrete Barrier",
         uid="afaab6285c484c36aab250e06727d471", group="top", items="ALL"),
]

WHEEL_RE = re.compile(r"wheel|wheek|tire|tyre|(?<![a-z])rim|disc|hubcap", re.I)
NOT_WHEEL_RE = re.compile(r"steer", re.I)
DROP_RE = re.compile(r"blur", re.I)

# ---------------------------------------------------------------------------
argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[0], argv[1]
PREV = argv[2] if len(argv) > 2 and argv[2] != "-" else None
FILTER = argv[3].split(",") if len(argv) > 3 else None
TEXDIR = os.path.join(OUT, "Textures")
os.makedirs(TEXDIR, exist_ok=True)
if PREV:
    os.makedirs(PREV, exist_ok=True)

_saved_tex = {}  # image name -> relative path (в пределах одного запуска)


def log(*a):
    print("NR:", *a, flush=True)


def deselect():
    for o in bpy.context.scene.objects:
        if o is not None:
            o.select_set(False)


def nr_mat(name, color):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.diffuse_color = color
    return m


def path_of(o):
    names = []
    p = o
    while p is not None:
        names.append(p.name)
        p = p.parent
    return "/".join(reversed(names))


def world_bbox(objs):
    pts = []
    for o in objs:
        mw = o.matrix_world
        pts += [mw @ Vector(c) for c in o.bound_box]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def apply_matrix(objs, M):
    """Применяет матрицу к объектам и запекает её в сетку (нормали поворачиваются корректно)."""
    if not objs:
        return
    for o in objs:
        o.matrix_world = M @ o.matrix_world
    deselect()
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def yaw_of(o):
    m = o.matrix_world.to_3x3()
    best = None
    for i in range(3):
        v = Vector((m[0][i], m[1][i], m[2][i]))
        if v.length < 1e-6:
            continue
        v.normalize()
        if best is None or abs(v.z) < best[0] - 1e-3:
            best = (abs(v.z), v)
    v = best[1]
    return math.atan2(v.y, v.x)


FRONT_ANGLE = {"+X": -math.pi / 2, "-X": math.pi / 2, "+Y": math.pi, "-Y": 0.0}

# ---------------------------------------------------------------------------
# Текстуры и материалы
# ---------------------------------------------------------------------------


def linked_image(socket, depth=0):
    if socket is None or not socket.is_linked or depth > 4:
        return None
    node = socket.links[0].from_node
    if node.type == 'TEX_IMAGE':
        return node.image
    for inp in node.inputs:
        if inp.type in ('RGBA', 'VECTOR', 'VALUE') and inp.is_linked:
            img = linked_image(inp, depth + 1)
            if img is not None:
                return img
    return None


def save_image(img, max_size):
    if img is None:
        return ""
    key = (img.name, max_size)
    if key in _saved_tex:
        return _saved_tex[key]
    try:
        w, h = img.size
        if w == 0 or h == 0:
            return ""
        s = min(1.0, max_size / max(w, h))
        tw, th = max(4, int(w * s)), max(4, int(h * s))
        if (tw, th) != (w, h):
            img.scale(tw, th)
        arr = np.empty(tw * th * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        digest = hashlib.md5((arr * 255).astype(np.uint8).tobytes()).hexdigest()[:12]
        rel = "Textures/%s.png" % digest
        full = os.path.join(OUT, rel)
        if not os.path.exists(full):
            new = bpy.data.images.new("nr_tmp", tw, th, alpha=True)
            new.pixels.foreach_set(arr)
            new.filepath_raw = full
            new.file_format = 'PNG'
            new.save()
            bpy.data.images.remove(new)
        _saved_tex[key] = rel
        return rel
    except Exception as e:  # битая текстура — без неё
        log("texture fail", img.name, e)
        return ""


def material_info(m, max_tex):
    info = dict(name=m.name, baseColor=[0.8, 0.8, 0.8, 1.0], baseMap="", normalMap="", emissionMap="",
                emission=[0.0, 0.0, 0.0], metallic=0.0, smoothness=0.4, alpha="opaque")
    if not m.use_nodes:
        info["baseColor"] = list(m.diffuse_color)
        return info
    bsdf = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if bsdf is None:
        return info
    bc = bsdf.inputs['Base Color']
    info["baseColor"] = [float(x) for x in bc.default_value]
    img = linked_image(bc)
    if img is not None:
        info["baseColor"] = [1.0, 1.0, 1.0, 1.0]
        info["baseMap"] = save_image(img, max_tex)
    met, rough = bsdf.inputs['Metallic'], bsdf.inputs['Roughness']
    info["metallic"] = 0.0 if met.is_linked else float(met.default_value)
    info["smoothness"] = 0.45 if rough.is_linked else float(1.0 - rough.default_value)
    nrm = bsdf.inputs.get('Normal')
    nimg = linked_image(nrm) if nrm is not None else None
    if nimg is not None:
        info["normalMap"] = save_image(nimg, max_tex)
    em = bsdf.inputs.get('Emission Color')
    strength = bsdf.inputs.get('Emission Strength')
    st = float(strength.default_value) if strength is not None else 1.0
    if em is not None and st > 0.0:
        eimg = linked_image(em)
        if eimg is not None:
            info["emissionMap"] = save_image(eimg, max_tex)
            info["emission"] = [st, st, st]
        elif max(em.default_value[:3]) > 0.01:
            info["emission"] = [float(em.default_value[i]) * st for i in range(3)]
    al = bsdf.inputs['Alpha']
    if al.is_linked or al.default_value < 0.99:
        info["alpha"] = "clip"
    return info


# ---------------------------------------------------------------------------
# Машины
# ---------------------------------------------------------------------------


def classify_materials(job, objs):
    """Переименование материалов машин в NR_* по правилам."""
    head = nr_mat("NR_HeadLight", (1, 1, 0.9, 1))
    tail = nr_mat("NR_TailLight", (1, 0, 0, 1))
    glass = nr_mat("NR_Glass", (0.05, 0.05, 0.08, 1))
    paint = nr_mat("NR_Paint", (0.6, 0.6, 0.6, 1))
    split_re = re.compile(job["split_lights"], re.I) if job.get("split_lights") else None
    paint_re = re.compile(job["paint"], re.I) if job.get("paint") else None
    R = {k: re.compile(v, re.I) for k, v in CAR_RULES.items()}
    for o in objs:
        me = o.data
        path = o.get("nr_path", o.name)
        # 1) общие фары-«оптика»: передняя половина — белые фары, задняя — красные
        if split_re is not None:
            idx = [i for i, m in enumerate(me.materials) if m is not None and split_re.search(m.name)]
            if idx:
                me.materials.append(head)
                hi = len(me.materials) - 1
                me.materials.append(tail)
                ti = len(me.materials) - 1
                for p in me.polygons:
                    if p.material_index in idx:
                        p.material_index = hi if p.center.y < 0 else ti
        # 2) по имени объекта
        if R["obj_head"].search(path):
            for i in range(len(me.materials)):
                me.materials[i] = head
            continue
        if R["obj_tail"].search(path):
            for i in range(len(me.materials)):
                me.materials[i] = tail
            continue
        # 3) по имени материала
        for i, m in enumerate(me.materials):
            if m is None or m.name.startswith("NR_"):
                continue
            n = m.name
            if R["mat_head"].search(n):
                me.materials[i] = head
            elif R["mat_tail"].search(n):
                me.materials[i] = tail
            elif paint_re is not None and paint_re.search(n):
                me.materials[i] = paint
            elif R["glass"].search(n):
                me.materials[i] = glass


def split_by_quadrant(o):
    """Объект, в котором сразу несколько колёс, режем на четверти. Возвращает список (квадрант, объект)."""
    def quad_of(x, y):
        return ("F" if y < 0 else "R") + ("L" if x > 0 else "R")

    mn, mx = world_bbox([o])
    q0, q1 = quad_of(mn.x, mn.y), quad_of(mx.x, mx.y)
    if q0 == q1:
        return [(q0, o)]
    result = []
    quads = ["FL", "FR", "RL", "RR"]
    remaining = o
    for q in quads:
        me = remaining.data
        sel = [quad_of(p.center.x, p.center.y) == q for p in me.polygons]
        if not any(sel):
            continue
        if all(sel):
            result.append((q, remaining))
            remaining = None
            break
        deselect()
        remaining.select_set(True)
        bpy.context.view_layer.objects.active = remaining
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_mode(type='FACE')
        bpy.ops.mesh.select_all(action='DESELECT')
        bm = bmesh.from_edit_mesh(remaining.data)
        for f in bm.faces:
            c = f.calc_center_median()
            f.select_set(quad_of(c.x, c.y) == q)
        bm.select_flush_mode()
        bmesh.update_edit_mesh(remaining.data)
        bpy.ops.mesh.separate(type='SELECTED')
        bpy.ops.object.mode_set(mode='OBJECT')
        new = [x for x in bpy.context.selected_objects if x != remaining][0]
        result.append((q, new))
    return result


def join(objs, name):
    deselect()
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name
    o.data.name = name
    return o


def build_car(job, item, objs, yaw):
    # ставим машину носом в -Y, центр в 0
    mn, mx = world_bbox(objs)
    c = (mn + mx) / 2
    M = Matrix.Rotation(FRONT_ANGLE[item["front"]], 4, 'Z') @ Matrix.Rotation(-yaw, 4, 'Z') @ Matrix.Translation(-c)
    apply_matrix(objs, M)
    mn, mx = world_bbox(objs)
    size = mx - mn
    if size.x > size.y * 1.05:
        log("WARNING: машина длиннее по X, проверь front:", item["name"], tuple(size))
    if item.get("length"):
        s = item["length"] / size.y
        apply_matrix(objs, Matrix.Scale(s, 4))
    mn, mx = world_bbox(objs)
    apply_matrix(objs, Matrix.Translation(Vector((-(mn.x + mx.x) / 2, -(mn.y + mx.y) / 2, -mn.z))))

    classify_materials(job, objs)

    wheels_src = [o for o in objs if WHEEL_RE.search(o.get("nr_path", o.name) + "|" +
                                                     ",".join(m.name for m in o.data.materials if m))
                  and not NOT_WHEEL_RE.search(o.get("nr_path", o.name))]
    body_src = [o for o in objs if o not in wheels_src]
    quads = {}
    for o in wheels_src:
        for q, part in split_by_quadrant(o):
            quads.setdefault(q, []).append(part)
    wheels = []
    radius = 0.0
    for q in ["FL", "FR", "RL", "RR"]:
        if q not in quads:
            continue
        w = join(quads[q], "Wheel_" + q)
        deselect()
        w.select_set(True)
        bpy.context.view_layer.objects.active = w
        bpy.ops.object.origin_set(type='ORIGIN_GEOMETRY', center='BOUNDS')
        wmn, wmx = world_bbox([w])
        radius = max(radius, (wmx.z - wmn.z) / 2)
        wheels.append(w)
    if len(wheels) not in (0, 4):
        log("WARNING: колёс", len(wheels), item["name"])
    body = join(body_src, "Body")
    root = bpy.data.objects.new("NR_" + item["name"], None)
    bpy.context.scene.collection.objects.link(root)
    for o in [body] + wheels:
        o.parent = root
    mn, mx = world_bbox([body] + wheels)
    size = mx - mn
    tris = sum(len(p.vertices) - 2 for o in [body] + wheels for p in o.data.polygons)
    meta = dict(name=item["name"], display=item.get("display", item["name"]), kind=item["kind"],
                fbx=item["name"] + ".fbx", child="",
                length=round(size.y, 3), width=round(size.x, 3), height=round(size.z, 3),
                wheelRadius=round(radius, 3), wheels=[w.name for w in wheels], tris=tris)
    log("car", item["name"], "L=%.2f W=%.2f H=%.2f r=%.2f wheels=%d tris=%d" %
        (size.y, size.x, size.z, radius, len(wheels), tris))
    return root, meta


def build_static(job, item_name, objs, yaw=0.0):
    """Здание/фонарь/отбойник: центр по x/y в 0, низ на z=0, всё в одну сетку."""
    mn, mx = world_bbox(objs)
    c = (mn + mx) / 2
    apply_matrix(objs, Matrix.Rotation(-yaw, 4, 'Z') @ Matrix.Translation(Vector((-c.x, -c.y, -mn.z))))
    o = join(objs, item_name)
    mn, mx = world_bbox([o])
    size = mx - mn
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    meta = dict(name=item_name, display=item_name, kind="", fbx=job["id"] + ".fbx", child=item_name,
                length=round(size.y, 3), width=round(size.x, 3), height=round(size.z, 3),
                wheelRadius=0.0, wheels=[], tris=tris)
    return o, meta


# ---------------------------------------------------------------------------
# Превью и экспорт
# ---------------------------------------------------------------------------


def preview(objs, path, car):
    if not PREV:
        return
    keep = set()
    for o in objs:
        keep.add(o)
        keep.update(o.children_recursive)
    for o in bpy.context.scene.objects:
        o.hide_render = o not in keep
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x, sc.render.resolution_y = 480, 300
    sc.render.film_transparent = False
    if sc.world is None:
        sc.world = bpy.data.worlds.new("w")
    sc.world.color = (0.12, 0.12, 0.14)
    meshes = [o for o in keep if o.type == 'MESH']
    mn, mx = world_bbox(meshes)
    c = (mn + mx) / 2
    r = max((mx - mn).length, 1.0)
    cam_data = bpy.data.cameras.new("c")
    cam_data.lens = 50
    cam = bpy.data.objects.new("c", cam_data)
    sc.collection.objects.link(cam)
    # машина: камера спереди-справа-сверху (нос в -Y — значит должны быть видны ФАРЫ)
    d = Vector((0.75, -1.0, 0.45)) if car else Vector((0.9, -1.0, 0.35))
    cam.location = c + d.normalized() * r * 1.35
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)
    for o in bpy.context.scene.objects:
        o.hide_render = False


def export_fbx(root, path):
    deselect()
    for o in [root] + list(root.children_recursive):
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
        axis_forward='-Z', axis_up='Y', mesh_smooth_type='OFF', add_leaf_bones=False,
        bake_anim=False, use_custom_props=False, use_mesh_modifiers=True, path_mode='STRIP')


# ---------------------------------------------------------------------------


def tops_of(scene_objs):
    roots = [o for o in scene_objs if o.parent is None]
    tops = roots
    while len(tops) == 1 and tops[0].children:
        tops = list(tops[0].children)
    return tops


def run_job(job):
    src = os.path.join(SRC, job["id"], job["id"] + ".glb")
    if not os.path.exists(src):
        log("нет файла", src)
        return
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _saved_tex.clear()  # имена картинок (Image_0…) в разных файлах совпадают — кэш только внутри одного файла
    bpy.ops.import_scene.gltf(filepath=src)
    scene_objs = list(bpy.context.scene.objects)
    for o in scene_objs:
        o["nr_path"] = path_of(o)

    # --- группы: какой объект к какой модели ---
    meshes = [o for o in scene_objs if o.type == 'MESH']
    drop_re = re.compile(job["drop"], re.I) if job.get("drop") else None
    meshes_ok = []
    for o in meshes:
        if DROP_RE.search(o["nr_path"]) or (drop_re is not None and drop_re.search(o.name)):
            continue
        meshes_ok.append(o)
    meshes = meshes_ok

    groups = []  # (item, [objs], yaw)
    group = job.get("group")
    if group is None:
        groups.append((job["items"][0], meshes, 0.0))
    elif group == "top":
        tops = tops_of(scene_objs)
        wanted = None if job["items"] == "ALL" else {it["top"]: it for it in job["items"]}
        for t in tops:
            if wanted is not None and t.name not in wanted:
                continue
            desc = set(t.children_recursive) | {t}
            objs = [o for o in meshes if o in desc]
            if not objs:
                continue
            item = wanted[t.name] if wanted is not None else dict(name=re.sub(r"[^A-Za-z0-9_]+", "_", t.name).strip("_"))
            main = max(objs, key=lambda o: len(o.data.polygons))
            groups.append((item, objs, yaw_of(main) if job["cat"] == "traffic" else 0.0))
    elif group == "prefix":
        bodies = []
        for it in job["items"]:
            objs = [o for o in meshes if o.name.startswith(it["prefix"] + "_")]
            main = max(objs, key=lambda o: len(o.data.polygons))
            bodies.append((it, objs, main))
        taken = set(o for _, objs, _ in bodies for o in objs)
        for o in meshes:
            if o in taken:
                continue
            wc = sum((o.matrix_world @ Vector(c) for c in o.bound_box), Vector()) / 8
            for it, objs, main in bodies:
                local = main.matrix_world.inverted() @ wc
                bb = main.bound_box
                lo = Vector((min(v[0] for v in bb), min(v[1] for v in bb), min(v[2] for v in bb)))
                hi = Vector((max(v[0] for v in bb), max(v[1] for v in bb), max(v[2] for v in bb)))
                pad = 0.4
                if all(lo[i] - pad <= local[i] <= hi[i] + pad for i in range(3)):
                    objs.append(o)
                    break
        for it, objs, main in bodies:
            groups.append((it, objs, yaw_of(main)))

    # --- запекаем трансформы всех нужных сеток ---
    keep = set(o for _, objs, _ in groups for o in objs)
    deselect()
    for o in keep:
        o.select_set(True)
    bpy.context.view_layer.objects.active = next(iter(keep))
    bpy.ops.object.make_single_user(object=True, obdata=True)
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in list(bpy.context.scene.objects):
        if o not in keep:
            bpy.data.objects.remove(o, do_unlink=True)

    # материалы: уникальные имена в пределах игры
    for m in bpy.data.materials:
        if not m.name.startswith("NR_") and not m.name.startswith(job["id"] + "__"):
            m.name = (job["id"] + "__" + m.name)[:63]

    outdir = os.path.join(OUT, job["id"])
    os.makedirs(outdir, exist_ok=True)
    items_meta = []
    cat = job["cat"]
    if cat in ("player", "traffic"):
        for item, objs, yaw in groups:
            root, meta = build_car(job, item, objs, yaw)
            preview([root], os.path.join(PREV, "%s__%s.png" % (job["id"], item["name"])) if PREV else "", True)
            export_fbx(root, os.path.join(outdir, meta["fbx"]))
            items_meta.append(meta)
            # убираем готовую машину, чтобы не мешала следующей
            for o in [root] + list(root.children_recursive):
                bpy.data.objects.remove(o, do_unlink=True)
    else:
        root = bpy.data.objects.new("NR_" + job["id"], None)
        bpy.context.scene.collection.objects.link(root)
        used = set()
        for item, objs, yaw in groups:
            name = item["name"]
            while name in used:
                name += "_b"
            used.add(name)
            o, meta = build_static(job, name, objs, yaw)
            o.parent = root
            items_meta.append(meta)
            if PREV:
                preview([o], os.path.join(PREV, "%s__%s.png" % (job["id"], name)), False)
        export_fbx(root, os.path.join(outdir, job["id"] + ".fbx"))
        log("set", job["id"], "items=%d" % len(items_meta))

    # материалы, которые реально остались
    used_mats = set()
    for o in bpy.context.scene.objects:
        if o.type == 'MESH':
            used_mats.update(m.name for m in o.data.materials if m)
    if cat in ("player", "traffic"):
        used_mats = None  # машины уже удалены — берём все материалы файла
    mats = []
    for m in bpy.data.materials:
        if m.name.startswith("NR_") or m.users == 0:
            continue
        if used_mats is not None and m.name not in used_mats:
            continue
        mats.append(material_info(m, job.get("tex", 1024)))
    manifest = dict(id=job["id"], category=cat, author=job["author"], title=job["title"],
                    url="https://sketchfab.com/3d-models/" + job["uid"], license="CC BY 4.0",
                    items=items_meta, materials=mats)
    with open(os.path.join(outdir, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    log("done", job["id"], "items=%d mats=%d" % (len(items_meta), len(mats)))


for job in JOBS:
    if FILTER and not any(job["id"].startswith(f) for f in FILTER):
        continue
    try:
        run_job(job)
    except Exception as e:
        import traceback
        traceback.print_exc()
        log("FAIL", job["id"], e)
print("NR_CONVERT_DONE")
