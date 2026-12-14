"""
Neon Rush — общие инструменты для генерации моделей в Blender.
Всё строится кодом: коробки со скруглёнными краями, «лофт» (кузов из сечений), текст-вывески.
Единицы — метры. Перед моделью — сторона -Y (там же пустышка "Nose"/"Front"), верх — +Z.
"""
import math
import bpy
import bmesh
from mathutils import Matrix, Vector

# Масштаб UV (метров на одну «плитку» текстуры) для материалов с картинкой
UV_SCALE = {
    "Facade0": (12.8, 13.6), "Facade1": (12.8, 13.6), "Facade2": (12.8, 13.6), "Facade3": (12.8, 13.6),
    "Facade4": (12.8, 13.6), "Facade5": (12.8, 13.6),
    "GlassFacade": (12.0, 14.4), "GlassFacade2": (12.0, 14.4), "GlassCyl": (12.0, 14.4),
    "ShopGlass": (8.0, 4.2),
    "Concrete": (4.0, 4.0), "RoofDark": (4.0, 4.0),
}
DEFAULT_UV = (2.0, 2.0)

_materials = {}


def material(name):
    """Материал по имени. В Unity такие же имена подменяются на игровые материалы."""
    if name not in _materials:
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        _materials[name] = m
    return _materials[name]


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for me in list(bpy.data.meshes):
        if me.users == 0:
            bpy.data.meshes.remove(me)
    for c in list(bpy.data.curves):
        if c.users == 0:
            bpy.data.curves.remove(c)


class MB:
    """Сборщик меша: копит вершины/грани/материалы/UV, потом делает один объект."""

    def __init__(self):
        self.verts = []
        self.faces = []
        self.fmat = []
        self.fsmooth = []
        self.matnames = []

    def mat(self, name):
        if name not in self.matnames:
            self.matnames.append(name)
        return self.matnames.index(name)

    def poly(self, pts, mat, smooth=False):
        base = len(self.verts)
        self.verts.extend([tuple(p) for p in pts])
        self.faces.append(list(range(base, base + len(pts))))
        self.fmat.append(self.mat(mat))
        self.fsmooth.append(smooth)

    def add_mesh_data(self, verts, faces, mat, matrix=None, smooth=False, mats=None):
        base = len(self.verts)
        for v in verts:
            p = Vector(v)
            if matrix is not None:
                p = matrix @ p
            self.verts.append((p.x, p.y, p.z))
        for i, f in enumerate(faces):
            self.faces.append([base + k for k in f])
            self.fmat.append(self.mat(mats[i] if mats else mat))
            self.fsmooth.append(smooth)

    # --- примитивы ---------------------------------------------------------
    def box(self, c, s, mat, bevel=0.0, segs=2, rot=None, mats=None):
        """Коробка с центром c и размерами s. bevel — скругление рёбер (м)."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(s) * 0.45), segments=segs,
                            profile=0.5, affect='EDGES')
        m = Matrix.Translation(Vector(c))
        if rot is not None:
            m = m @ rot
        self._from_bm(bm, mat, m, smooth=bevel > 0, mats=mats)
        bm.free()

    def cyl(self, c, r, h, mat, axis='Z', segs=16, r2=None, cap=True, rot_extra=None):
        """Цилиндр (или конус, если r2) вдоль оси axis, центр c."""
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs,
                              radius1=r, radius2=r if r2 is None else r2, depth=h)
        rot = Matrix.Identity(4)
        if axis == 'X':
            rot = Matrix.Rotation(math.radians(90), 4, 'Y')
        elif axis == 'Y':
            rot = Matrix.Rotation(math.radians(90), 4, 'X')
        if rot_extra is not None:
            rot = rot_extra @ rot
        self._from_bm(bm, mat, Matrix.Translation(Vector(c)) @ rot, smooth=True)
        bm.free()

    def sphere(self, c, r, mat, scale=(1, 1, 1), segs=12):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=max(6, segs // 2), radius=r)
        for v in bm.verts:
            v.co = Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2]))
        self._from_bm(bm, mat, Matrix.Translation(Vector(c)), smooth=True)
        bm.free()

    def beam(self, a, b, thick, mat):
        """Балка/трос от точки a до точки b."""
        a, b = Vector(a), Vector(b)
        d = b - a
        L = d.length
        if L < 1e-4:
            return
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        m = Matrix.Translation((a + b) / 2) @ q.to_matrix().to_4x4()
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co = Vector((v.co.x * thick, v.co.y * thick, v.co.z * L))
        self._from_bm(bm, mat, m)
        bm.free()

    def _from_bm(self, bm, mat, matrix, smooth=False, mats=None):
        base = len(self.verts)
        idx = {}
        for i, v in enumerate(bm.verts):
            p = matrix @ v.co
            self.verts.append((p.x, p.y, p.z))
            idx[v] = base + i
        for f in bm.faces:
            self.faces.append([idx[v] for v in f.verts])
            name = mat
            if mats is not None:
                # выбор материала по направлению грани: mats(normal) -> имя
                n = (matrix.to_3x3() @ f.normal).normalized()
                name = mats(n)
            self.fmat.append(self.mat(name))
            self.fsmooth.append(smooth)

    def loft(self, rings, mat_fn, smooth=True, cap_start=True, cap_end=True, cap_mat=None):
        """rings — список колец (одинаковое число точек). mat_fn(i_ring, j_point, normal) -> материал."""
        n = len(rings[0])
        base = len(self.verts)
        for r in rings:
            for p in r:
                self.verts.append(tuple(p))
        for i in range(len(rings) - 1):
            for j in range(n):
                a = base + i * n + j
                b = base + i * n + (j + 1) % n
                c = base + (i + 1) * n + (j + 1) % n
                d = base + (i + 1) * n + j
                # порядок a-d-c-b даёт нормаль наружу (кольца идут против часовой в плоскости XZ)
                pa, pc, pd = Vector(self.verts[a]), Vector(self.verts[c]), Vector(self.verts[d])
                nrm = (pd - pa).cross(pc - pa)
                nrm = nrm.normalized() if nrm.length > 1e-9 else Vector((0, 0, 1))
                self.faces.append([a, d, c, b])
                self.fmat.append(self.mat(mat_fn(i, j, nrm)))
                self.fsmooth.append(smooth)
        if cap_start:
            self.faces.append([base + j for j in range(n)])
            self.fmat.append(self.mat(cap_mat or mat_fn(0, 0, Vector((0, -1, 0)))))
            self.fsmooth.append(False)
        if cap_end:
            last = base + (len(rings) - 1) * n
            self.faces.append([last + j for j in reversed(range(n))])
            self.fmat.append(self.mat(cap_mat or mat_fn(len(rings) - 1, 0, Vector((0, 1, 0)))))
            self.fsmooth.append(False)

    def text(self, body, mat, size=1.0, matrix=None, extrude=0.04, vertical=False):
        """Объёмный текст (вывески). Лежит в плоскости XY лицом к +Z, центр в нуле."""
        letters = list(body) if vertical else [body]
        step = size * 1.05
        for k, part in enumerate(letters):
            if part == " ":
                continue
            cu = bpy.data.curves.new("txt", 'FONT')
            cu.body = part
            cu.size = size
            cu.extrude = extrude
            cu.align_x = 'CENTER'
            cu.align_y = 'CENTER'
            ob = bpy.data.objects.new("txt", cu)
            bpy.context.scene.collection.objects.link(ob)
            dg = bpy.context.evaluated_depsgraph_get()
            me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
            off = Matrix.Translation((0, -k * step + (len(letters) - 1) * step / 2, 0)) if vertical else Matrix.Identity(4)
            m = (matrix if matrix is not None else Matrix.Identity(4)) @ off
            self.add_mesh_data([v.co[:] for v in me.vertices], [list(p.vertices) for p in me.polygons], mat, m)
            bpy.data.objects.remove(ob, do_unlink=True)
            bpy.data.meshes.remove(me)

    # --- сборка ------------------------------------------------------------
    def build(self, name, parent=None, location=(0, 0, 0)):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.verts, [], self.faces)
        me.update()
        for nm in self.matnames:
            me.materials.append(material(nm))
        me.polygons.foreach_set("material_index", self.fmat)
        me.polygons.foreach_set("use_smooth", self.fsmooth)
        try:
            me.set_sharp_from_angle(angle=math.radians(35))
        except Exception:
            pass
        _box_uv(me, self.matnames)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = location
        if parent is not None:
            ob.parent = parent
        return ob


def _box_uv(me, matnames):
    """UV «коробкой» в метрах: на стенах u — вдоль стены, v — высота."""
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        name = matnames[poly.material_index]
        us, vs = UV_SCALE.get(name, DEFAULT_UV)
        n = poly.normal
        cyl = name == "GlassCyl"
        for li in poly.loop_indices:
            p = me.vertices[me.loops[li].vertex_index].co
            if cyl and abs(n.z) < 0.7:
                # круглая башня: u — по окружности (в метрах), v — высота
                r = math.hypot(p.x, p.y)
                a = math.atan2(p.y, p.x)
                ca = math.atan2(poly.center.y, poly.center.x)
                if a - ca > math.pi:
                    a -= 2 * math.pi
                elif ca - a > math.pi:
                    a += 2 * math.pi
                u, v = a * r / us, p.z / vs
            elif abs(n.z) > 0.7:
                u, v = p.x / us, p.y / us
            elif abs(n.x) > abs(n.y):
                u, v = (p.y if n.x > 0 else -p.y) / us, p.z / vs
            else:
                u, v = (-p.x if n.y > 0 else p.x) / us, p.z / vs
            uv.data[li].uv = (u, v)


def empty(name, loc, parent=None):
    e = bpy.data.objects.new(name, None)
    e.location = loc
    bpy.context.scene.collection.objects.link(e)
    if parent is not None:
        e.parent = parent
    return e


def export(root, path):
    """Сохраняет объект root со всеми детьми в FBX для Unity."""
    for o in bpy.context.scene.objects:
        o.select_set(False)

    def sel(o):
        o.select_set(True)
        for c in o.children:
            sel(c)

    sel(root)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
        axis_forward='-Z', axis_up='Y', mesh_smooth_type='FACE', add_leaf_bones=False,
        bake_anim=False, use_custom_props=False, use_mesh_modifiers=True)


def lerp(a, b, t):
    return a + (b - a) * t


def smooth01(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def superellipse_ring(cx, y, cz, half_w_bottom, half_w_top, z0, z1, n=24, p=5.0):
    """Скруглённое «трапецевидное» сечение кузова в плоскости XZ на позиции y."""
    pts = []
    for k in range(n):
        a = 2 * math.pi * k / n
        c, s = math.cos(a), math.sin(a)
        sx = math.copysign(abs(c) ** (2.0 / p), c)
        sz = math.copysign(abs(s) ** (2.0 / p), s)
        t = (sz + 1) / 2  # 0 низ, 1 верх
        hw = lerp(half_w_bottom, half_w_top, t)
        pts.append((cx + sx * hw, y, lerp(z0, z1, t)))
    return pts
