using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeonRush
{
    /// <summary>Мягкие формы для салона: трубы, коробки со скруглёнными краями, тела вращения, изогнутые панели.</summary>
    public static class CockpitMesh
    {
        /// <summary>Собирает меш и сам разворачивает треугольники лицом туда, куда смотрят нормали.</summary>
        public static Mesh Make(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            for (int i = 0; i < t.Count; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2];
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a] + n[b] + n[c]) < 0f) { t[i + 1] = c; t[i + 2] = b; }
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        static void Grid(List<int> t, int start, int rows, int cols)
        {
            for (int i = 0; i < rows - 1; i++)
                for (int j = 0; j < cols - 1; j++)
                {
                    int k = start + i * cols + j;
                    t.Add(k); t.Add(k + 1); t.Add(k + cols);
                    t.Add(k + 1); t.Add(k + cols + 1); t.Add(k + cols);
                }
        }

        /// <summary>Сглаживает ломаную (Catmull-Rom) вместе с радиусами.</summary>
        public static void Smooth(ref List<Vector3> p, ref List<float> r, int per)
        {
            var op = new List<Vector3>();
            var or = new List<float>();
            for (int i = 0; i < p.Count - 1; i++)
            {
                Vector3 a = p[Mathf.Max(i - 1, 0)], b = p[i], c = p[i + 1], d = p[Mathf.Min(i + 2, p.Count - 1)];
                for (int k = 0; k < per; k++)
                {
                    float u = k / (float)per;
                    op.Add(0.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * (u * u) + (3f * b - a - 3f * c + d) * (u * u * u)));
                    or.Add(Mathf.Lerp(r[i], r[i + 1], Mathf.SmoothStep(0f, 1f, u)));
                }
            }
            op.Add(p[p.Count - 1]);
            or.Add(r[r.Count - 1]);
            p = op;
            r = or;
        }

        /// <summary>Труба одной толщины через точки; smooth — во сколько раз сгладить углы.</summary>
        public static Mesh Tube(float r, float uvPerMeter, int smooth, params Vector3[] pts)
        {
            var p = new List<Vector3>(pts);
            var rad = new List<float>();
            for (int i = 0; i < p.Count; i++) rad.Add(r);
            if (smooth > 1) Smooth(ref p, ref rad, smooth);
            return Tube(p, rad, uvPerMeter: uvPerMeter);
        }

        /// <summary>Труба вдоль пути с круглыми концами. flat — сплющивание вдоль flatAxis (спицы руля, ручки).</summary>
        public static Mesh Tube(List<Vector3> path, List<float> rad, float flat = 1f, Vector3? flatAxis = null,
            int sides = 14, float uvPerMeter = 22f, bool caps = true)
        {
            var p = new List<Vector3>(path);
            var r = new List<float>(rad);
            if (caps)
            {
                Vector3 d0 = (path[0] - path[1]).normalized, d1 = (path[path.Count - 1] - path[path.Count - 2]).normalized;
                float r0 = rad[0], r1 = rad[rad.Count - 1];
                foreach (float a in new[] { 30f, 60f, 89f })
                {
                    float s = Mathf.Sin(a * Mathf.Deg2Rad), c = Mathf.Cos(a * Mathf.Deg2Rad);
                    p.Insert(0, path[0] + d0 * (r0 * s)); r.Insert(0, r0 * c);
                    p.Add(path[path.Count - 1] + d1 * (r1 * s)); r.Add(r1 * c);
                }
            }
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float len = 0f;
            Vector3 side = Vector3.zero;
            for (int i = 0; i < p.Count; i++)
            {
                int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, p.Count - 1);
                var seg = p[i1] - p[i0];
                var dir = seg.normalized;
                if (flatAxis.HasValue) side = Vector3.Cross(flatAxis.Value, dir).normalized;
                else if (i == 0) side = Vector3.Cross(Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right, dir).normalized;
                else side = (side - dir * Vector3.Dot(side, dir)).normalized;
                var up = Vector3.Cross(dir, side);
                float slope = Mathf.Clamp((r[i1] - r[i0]) / Mathf.Max(seg.magnitude, 1e-5f), -6f, 6f);
                if (i > 0) len += (p[i] - p[i - 1]).magnitude;
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * 2f * Mathf.PI / sides;
                    v.Add(p[i] + (side * Mathf.Cos(a) + up * (Mathf.Sin(a) * flat)) * r[i]);
                    n.Add((side * (Mathf.Cos(a) * flat) + up * Mathf.Sin(a) - dir * (slope * flat)).normalized);
                    uv.Add(new Vector2(len * uvPerMeter, j * 2f / sides));
                }
            }
            Grid(t, 0, p.Count, sides + 1);
            return Make(v, n, uv, t);
        }

        /// <summary>Коробка со скруглёнными краями.</summary>
        public static Mesh RoundBox(Vector3 size, float r, float uvPerMeter = 6f, int seg = 4)
        {
            var h = size * 0.5f;
            r = Mathf.Min(r, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.999f);
            var inner = h - Vector3.one * r;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            int cols = seg * 2 + 2;
            float At(int i, float ha, float ia) => i <= seg ? -ha + (ha - ia) * i / seg : ia + (ha - ia) * (i - seg - 1) / seg;
            for (int ax = 0; ax < 3; ax++)
                for (int s = -1; s <= 1; s += 2)
                {
                    int u = (ax + 1) % 3, w = (ax + 2) % 3, start = v.Count;
                    for (int i = 0; i < cols; i++)
                        for (int j = 0; j < cols; j++)
                        {
                            var q = Vector3.zero;
                            q[ax] = s * h[ax];
                            q[u] = At(i, h[u], inner[u]);
                            q[w] = At(j, h[w], inner[w]);
                            var c = new Vector3(Mathf.Clamp(q.x, -inner.x, inner.x), Mathf.Clamp(q.y, -inner.y, inner.y), Mathf.Clamp(q.z, -inner.z, inner.z));
                            var nn = (q - c).normalized;
                            v.Add(c + nn * r);
                            n.Add(nn);
                            uv.Add(new Vector2(q[u], q[w]) * uvPerMeter);
                        }
                    Grid(t, start, cols, cols);
                }
            return Make(v, n, uv, t);
        }

        /// <summary>Тело вращения вокруг оси Z. Профиль (радиус, z) идёт изнутри наружу, лицо — к водителю (−Z).</summary>
        public static Mesh Lathe(int sides, params Vector2[] prof)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i < prof.Length; i++)
            {
                var d = (prof[Mathf.Min(i + 1, prof.Length - 1)] - prof[Mathf.Max(i - 1, 0)]).normalized;
                var nn = new Vector2(d.y, -d.x);
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * 2f * Mathf.PI / sides;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    v.Add(dir * prof[i].x + Vector3.forward * prof[i].y);
                    n.Add((dir * nn.x + Vector3.forward * nn.y).normalized);
                    uv.Add(new Vector2(a, i * 0.2f));
                }
            }
            Grid(t, 0, prof.Length, sides + 1);
            return Make(v, n, uv, t);
        }

        /// <summary>Круг лицом к водителю, картинка растянута целиком.</summary>
        public static Mesh Disc(float r, int sides = 64)
        {
            var v = new List<Vector3> { Vector3.zero };
            var n = new List<Vector3> { Vector3.back };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var t = new List<int>();
            for (int j = 0; j <= sides; j++)
            {
                float a = j * 2f * Mathf.PI / sides, c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * r, s * r, 0f));
                n.Add(Vector3.back);
                uv.Add(new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f));
                if (j > 0) t.AddRange(new[] { 0, j, j + 1 });
            }
            return Make(v, n, uv, t);
        }

        /// <summary>Прямоугольник лицом к водителю; uv — какой кусок картинки показать; dy — сдвиг вверх.</summary>
        public static Mesh Quad(float w, float h, Rect uv, float pivotX = 0.5f, float dy = 0f)
        {
            float x0 = -w * pivotX, x1 = x0 + w, y0 = dy - h * 0.5f, y1 = dy + h * 0.5f;
            return Make(
                new List<Vector3> { new Vector3(x0, y0, 0), new Vector3(x1, y0, 0), new Vector3(x1, y1, 0), new Vector3(x0, y1, 0) },
                new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                new List<Vector2> { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax) },
                new List<int> { 0, 1, 2, 0, 2, 3 });
        }

        /// <summary>
        /// Панель поперёк машины: профиль (z, y) тянется от x0 до x1 и изгибается функцией bend(x) → сдвиг (z, y).
        /// Профиль идёт от лобового стекла к водителю и вниз.
        /// </summary>
        public static Mesh Sweep(Vector2[] prof, float x0, float x1, int steps, Func<float, Vector2> bend, float uvPerMeter = 6f)
        {
            var p = new List<Vector3>();
            var dummy = new List<float>();
            foreach (var q in prof) { p.Add(new Vector3(0f, q.y, q.x)); dummy.Add(0f); }
            if (prof.Length > 2) Smooth(ref p, ref dummy, 5);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float len = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                if (i > 0) len += (p[i] - p[i - 1]).magnitude;
                var d = (p[Mathf.Min(i + 1, p.Count - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                var nn = new Vector3(0f, -d.z, d.y);
                for (int j = 0; j <= steps; j++)
                {
                    float x = Mathf.Lerp(x0, x1, j / (float)steps);
                    var b = bend(x);
                    var b2 = bend(x + 0.01f);
                    v.Add(new Vector3(x, p[i].y + b.y, p[i].z + b.x));
                    // наклон нормали из-за изгиба панели
                    var tx = new Vector3(0.01f, b2.y - b.y, b2.x - b.x).normalized;
                    n.Add((nn - tx * Vector3.Dot(nn, tx)).normalized);
                    uv.Add(new Vector2(x, len) * uvPerMeter);
                }
            }
            Grid(t, 0, p.Count, steps + 1);
            return Make(v, n, uv, t);
        }

        /// <summary>Поверхность между двумя линиями с одинаковым числом точек; inward — лицом к середине.</summary>
        public static Mesh Bridge(List<Vector3> a, List<Vector3> b, Vector3 center, bool inward, float uvPerMeter = 6f)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float len = 0f;
            for (int i = 0; i < a.Count; i++)
            {
                if (i > 0) len += (a[i] - a[i - 1]).magnitude;
                var along = a[Mathf.Min(i + 1, a.Count - 1)] - a[Mathf.Max(i - 1, 0)];
                var nn = Vector3.Cross(along, b[i] - a[i]).normalized;
                var away = a[i] - center;
                away.z = 0f;
                if (Vector3.Dot(nn, away) < 0f != inward) nn = -nn;
                v.Add(a[i]); v.Add(b[i]);
                n.Add(nn); n.Add(nn);
                uv.Add(new Vector2(0f, len) * uvPerMeter);
                uv.Add(new Vector2((b[i] - a[i]).magnitude, len) * uvPerMeter);
            }
            Grid(t, 0, a.Count, 2);
            return Make(v, n, uv, t);
        }
    }
}
