using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeonRush
{
    /// <summary>
    /// Простая «лепка» из коробок и цилиндров. Пока нет 3D-моделей, весь мир собирается отсюда.
    /// MeshBatcher склеивает детали в один меш на материал — так игра работает быстрее.
    /// </summary>
    public static class Geo
    {
        static Mesh _cube, _cylinder, _sphere;

        public static Mesh Cube => _cube != null ? _cube : (_cube = BuiltIn(PrimitiveType.Cube));
        public static Mesh Cylinder => _cylinder != null ? _cylinder : (_cylinder = BuiltIn(PrimitiveType.Cylinder));
        public static Mesh Sphere => _sphere != null ? _sphere : (_sphere = BuiltIn(PrimitiveType.Sphere));

        static Mesh BuiltIn(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
            return mesh;
        }

        /// <summary>Коробка, у которой UV растянуты по реальному размеру (окна не «плывут»).</summary>
        public static Mesh TiledBox(Vector3 size, float tile)
        {
            var m = new Mesh { name = "TiledBox" };
            float hx = size.x * 0.5f, hy = size.y * 0.5f, hz = size.z * 0.5f;
            var v = new List<Vector3>(24);
            var n = new List<Vector3>(24);
            var uv = new List<Vector2>(24);
            var tri = new List<int>(36);

            void Face(Vector3 c, Vector3 right, Vector3 up, float w, float h, Vector3 normal)
            {
                int i = v.Count;
                v.Add(c - right * (w * 0.5f) - up * (h * 0.5f));
                v.Add(c + right * (w * 0.5f) - up * (h * 0.5f));
                v.Add(c + right * (w * 0.5f) + up * (h * 0.5f));
                v.Add(c - right * (w * 0.5f) + up * (h * 0.5f));
                for (int k = 0; k < 4; k++) n.Add(normal);
                float u = w / tile, vv = h / tile;
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(u, 0)); uv.Add(new Vector2(u, vv)); uv.Add(new Vector2(0, vv));
                tri.Add(i); tri.Add(i + 2); tri.Add(i + 1);
                tri.Add(i); tri.Add(i + 3); tri.Add(i + 2);
            }

            Face(new Vector3(0, 0, -hz), Vector3.right, Vector3.up, size.x, size.y, Vector3.back);
            Face(new Vector3(0, 0, hz), Vector3.left, Vector3.up, size.x, size.y, Vector3.forward);
            Face(new Vector3(-hx, 0, 0), Vector3.back, Vector3.up, size.z, size.y, Vector3.left);
            Face(new Vector3(hx, 0, 0), Vector3.forward, Vector3.up, size.z, size.y, Vector3.right);
            // крыша и низ — без окон: UV в одну точку тёмной части текстуры
            int top = v.Count;
            Face(new Vector3(0, hy, 0), Vector3.right, Vector3.forward, size.x, size.z, Vector3.up);
            Face(new Vector3(0, -hy, 0), Vector3.right, Vector3.back, size.x, size.z, Vector3.down);
            for (int k = top; k < uv.Count; k++) uv[k] = new Vector2(0.01f, 0.01f);

            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Плоская полоса (дорога, вода) с UV по метрам.</summary>
        public static Mesh Strip(float x0, float x1, float length, float uScale, float vTile, float y = 0f)
        {
            var m = new Mesh { name = "Strip" };
            m.vertices = new[]
            {
                new Vector3(x0, y, 0), new Vector3(x1, y, 0),
                new Vector3(x1, y, length), new Vector3(x0, y, length),
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            float v = length / vTile;
            m.uv = new[] { new Vector2(0, 0), new Vector2(uScale, 0), new Vector2(uScale, v), new Vector2(0, v) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        public static GameObject Part(Transform parent, string name, Mesh mesh, Material mat,
            Vector3 localPos, Quaternion localRot, Vector3 localScale, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = shadows;
            return go;
        }
    }

    /// <summary>Собирает много деталей и склеивает их: один объект на материал.</summary>
    public class MeshBatcher
    {
        readonly Dictionary<Material, List<CombineInstance>> _map = new Dictionary<Material, List<CombineInstance>>();
        readonly List<Mesh> _temp = new List<Mesh>();

        /// <summary>Если задано — деталь добавляется, только когда фильтр согласен (кольцевая трасса убирает лишнее).</summary>
        public static System.Func<Mesh, Matrix4x4, bool> Filter;

        public void Add(Mesh mesh, Matrix4x4 m, Material mat)
        {
            if (mat == null || mesh == null) return;
            if (Filter != null && !Filter(mesh, m)) return;
            if (!_map.TryGetValue(mat, out var list)) _map[mat] = list = new List<CombineInstance>();
            list.Add(new CombineInstance { mesh = mesh, transform = m });
        }

        public void Box(Vector3 center, Vector3 size, Material mat) =>
            Add(Geo.Cube, Matrix4x4.TRS(center, Quaternion.identity, size), mat);

        public void Box(Vector3 center, Vector3 size, Quaternion rot, Material mat) =>
            Add(Geo.Cube, Matrix4x4.TRS(center, rot, size), mat);

        public void TiledBox(Vector3 center, Vector3 size, float tile, Material mat)
        {
            var mesh = Geo.TiledBox(size, tile);
            _temp.Add(mesh);
            Add(mesh, Matrix4x4.Translate(center), mat);
        }

        public void Cylinder(Vector3 center, float radius, float height, Quaternion rot, Material mat) =>
            // встроенный цилиндр Unity высотой 2 и диаметром 1
            Add(Geo.Cylinder, Matrix4x4.TRS(center, rot, new Vector3(radius * 2f, height * 0.5f, radius * 2f)), mat);

        public void AddMesh(Mesh mesh, Vector3 pos, Material mat)
        {
            _temp.Add(mesh);
            Add(mesh, Matrix4x4.Translate(pos), mat);
        }

        /// <summary>Создаёт объекты-детали внутри parent. noShadowMats — материалы без теней (неон).</summary>
        public void Build(Transform parent, ICollection<Material> noShadowMats = null)
        {
            foreach (var kv in _map)
            {
                var combined = new Mesh { name = "Combined_" + kv.Key.name, indexFormat = IndexFormat.UInt32 };
                combined.CombineMeshes(kv.Value.ToArray(), true, true);
                combined.RecalculateBounds();
                bool shadows = noShadowMats == null || !noShadowMats.Contains(kv.Key);
                Geo.Part(parent, kv.Key.name, combined, kv.Key, Vector3.zero, Quaternion.identity, Vector3.one, shadows);
            }
            foreach (var t in _temp)
            {
                if (Application.isPlaying) Object.Destroy(t); else Object.DestroyImmediate(t);
            }
            _temp.Clear();
            _map.Clear();
        }
    }
}
