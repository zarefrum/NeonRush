using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>
    /// Толстая чёткая линия из треугольников (для карты трассы): стыки по биссектрисе, края сглажены полоской в 1–2 px.
    /// Можно рисовать только кусок пути (From..To в метрах вдоль линии) и пунктиром.
    /// </summary>
    public class UIPolyline : MaskableGraphic
    {
        readonly List<Vector2> _pts = new List<Vector2>();
        readonly List<float> _cum = new List<float>();
        readonly List<Vector2> _tmp = new List<Vector2>();
        bool _closed;
        float _width = 4f, _feather = 1.2f;
        float _from, _to = -1f;
        float _dashOn, _dashOff;

        public float Length { get; private set; }

        public void SetPoints(List<Vector2> pts, bool closed)
        {
            _pts.Clear();
            _pts.AddRange(pts);
            _closed = closed;
            _cum.Clear();
            float acc = 0f;
            int n = _pts.Count;
            for (int i = 0; i < n; i++)
            {
                _cum.Add(acc);
                if (i + 1 < n) acc += Vector2.Distance(_pts[i], _pts[i + 1]);
            }
            if (closed && n > 1) acc += Vector2.Distance(_pts[n - 1], _pts[0]);
            Length = acc;
            SetVerticesDirty();
        }

        public void Style(float width, float feather = 1.2f)
        {
            _width = width;
            _feather = feather;
            SetVerticesDirty();
        }

        public void Dash(float on, float off)
        {
            _dashOn = on;
            _dashOff = off;
            SetVerticesDirty();
        }

        /// <summary>Рисовать только кусок от from до to (в долях всей длины, 0..1). to меньше 0 — всё.</summary>
        public void Range(float from, float to)
        {
            if (Mathf.Approximately(from, _from) && Mathf.Approximately(to, _to)) return;
            _from = from;
            _to = to;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_pts.Count < 2 || Length <= 0f) return;
            bool full = _to < 0f || _from <= 0f && _to >= 1f;
            if (full && _dashOn <= 0f && _closed)
            {
                Strip(vh, _pts, true);
                return;
            }
            float a = full ? 0f : Mathf.Clamp01(_from) * Length, b = full ? Length : Mathf.Clamp01(_to) * Length;
            if (b <= a) return;
            if (_dashOn <= 0f) { Piece(vh, a, b); return; }
            for (float s = a; s < b; s += _dashOn + _dashOff) Piece(vh, s, Mathf.Min(b, s + _dashOn));
        }

        void Piece(VertexHelper vh, float a, float b)
        {
            _tmp.Clear();
            _tmp.Add(At(a));
            int n = _pts.Count;
            int count = _closed ? n + 1 : n;
            for (int i = 0; i < count; i++)
            {
                float c = i < n ? _cum[i] : Length;
                if (c > a && c < b) _tmp.Add(_pts[i % n]);
            }
            _tmp.Add(At(b));
            if (_tmp.Count >= 2) Strip(vh, _tmp, false);
        }

        Vector2 At(float s)
        {
            int n = _pts.Count;
            int count = _closed ? n : n - 1;
            for (int i = 0; i < count; i++)
            {
                float c0 = _cum[i], c1 = i + 1 < n ? _cum[i + 1] : Length;
                if (s <= c1 || i == count - 1)
                {
                    float k = c1 > c0 ? Mathf.Clamp01((s - c0) / (c1 - c0)) : 0f;
                    return Vector2.Lerp(_pts[i], _pts[(i + 1) % n], k);
                }
            }
            return _pts[n - 1];
        }

        void Strip(VertexHelper vh, List<Vector2> p, bool loop)
        {
            int n = p.Count;
            float hw = _width * 0.5f, f = _feather;
            var c = (Color32)color;
            var clear = new Color32(c.r, c.g, c.b, 0);
            int start = vh.currentVertCount;
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = loop ? p[(i - 1 + n) % n] : p[Mathf.Max(0, i - 1)];
                Vector2 next = loop ? p[(i + 1) % n] : p[Mathf.Min(n - 1, i + 1)];
                Vector2 d0 = (p[i] - prev), d1 = (next - p[i]);
                if (d0.sqrMagnitude < 1e-6f) d0 = d1;
                if (d1.sqrMagnitude < 1e-6f) d1 = d0;
                d0.Normalize();
                d1.Normalize();
                Vector2 n0 = new Vector2(-d0.y, d0.x), n1 = new Vector2(-d1.y, d1.x);
                Vector2 m = (n0 + n1);
                if (m.sqrMagnitude < 1e-6f) m = n1;
                m.Normalize();
                float scale = 1f / Mathf.Max(0.5f, Vector2.Dot(m, n1)); // стык по биссектрисе, но не длиннее двойной ширины
                Vector2 o = m * scale;
                vh.AddVert(p[i] - o * (hw + f), clear, Vector4.zero);
                vh.AddVert(p[i] - o * hw, c, Vector4.zero);
                vh.AddVert(p[i] + o * hw, c, Vector4.zero);
                vh.AddVert(p[i] + o * (hw + f), clear, Vector4.zero);
            }
            int segs = loop ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int a = start + i * 4, b = start + ((i + 1) % n) * 4;
                for (int k = 0; k < 3; k++)
                {
                    vh.AddTriangle(a + k, b + k, b + k + 1);
                    vh.AddTriangle(a + k, b + k + 1, a + k + 1);
                }
            }
        }
    }
}
