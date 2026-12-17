using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>Общие цвета, анимации и заготовки интерфейса гонки на кольце («неон × сакура»).</summary>
    public static class UiKit
    {
        public static readonly Color Glass = Hex(0x0B0818, 0.94f);
        public static readonly Color GlassDeep = Hex(0x07050F, 0.97f);
        public static readonly Color Frame = new Color(1f, 1f, 1f, 0.16f);
        public static readonly Color Main = Color.white;
        public static readonly Color Dim = new Color(1f, 1f, 1f, 0.62f);
        public static readonly Color Cyan = Hex(0x4DF2FF);
        public static readonly Color Pink = Hex(0xFF4DB8);
        public static readonly Color Purple = Hex(0x9E52FF);
        public static readonly Color Gold = Hex(0xFFD152);
        public static readonly Color Sakura = Hex(0xFFB7D5);
        public static readonly Color Torii = Hex(0xE8322E);
        public static readonly Color Better = Hex(0x5CFF8F);
        public static readonly Color Worse = Hex(0xFF5A4D);
        public static readonly Color Record = Hex(0xB36BFF);
        public static readonly Color Silver = Hex(0xD9E2F0);
        public static readonly Color Bronze = Hex(0xE0955C);

        /// <summary>Цвета игроков (до 6): один и тот же цвет на карте, над машиной, в таблице и в комнате.</summary>
        public static readonly Color[] Players =
        {
            Hex(0xFF4DB8), Hex(0x4DF2FF), Hex(0xFFD152), Hex(0x5CFF8F), Hex(0x9E52FF), Hex(0xFF8A3D),
        };

        public static Color Player(int i) => Players[((i % Players.Length) + Players.Length) % Players.Length];

        public static Color Hex(int rgb, float a = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        public static string Html(Color c) => ColorUtility.ToHtmlStringRGBA(c);

        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static float OutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float s = 1.70158f;
            t -= 1f;
            return t * t * ((s + 1f) * t + s) + 1f;
        }

        public static float OutCubic(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        public static RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static UiShape Shape(Transform parent, UiShape.Kind kind, float x, float y, float w, float h, Color c, float radius = 0f)
        {
            var s = Node(parent, kind.ToString(), x, y, w, h).gameObject.AddComponent<UiShape>();
            s.kind = kind;
            s.radius = radius;
            s.color = c;
            s.raycastTarget = false;
            return s;
        }

        /// <summary>Стекло со скруглёнными углами и тонкой светлой рамкой.</summary>
        public static UiShape Panel(Transform parent, float x, float y, float w, float h, float radius = 14f, Color? fill = null)
        {
            var p = Shape(parent, UiShape.Kind.RoundRect, x, y, w, h, fill ?? Glass, radius);
            var f = Shape(p.transform, UiShape.Kind.RoundFrame, 0, 0, w, h, Frame, radius);
            f.thickness = 1.5f;
            return p;
        }

        /// <summary>Надпись. x — левый край для MiddleLeft, правый край для MiddleRight, середина для остальных.</summary>
        public static Text Label(Transform parent, string s, float x, float y, float w, float h, int size, Color c, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
        {
            float shift = a == TextAnchor.MiddleLeft || a == TextAnchor.UpperLeft || a == TextAnchor.LowerLeft ? w / 2f
                : a == TextAnchor.MiddleRight || a == TextAnchor.UpperRight || a == TextAnchor.LowerRight ? -w / 2f : 0f;
            var rt = Node(parent, "Text", x + shift, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UiFont.Get;
            t.fontSize = size;
            t.alignment = a;
            t.color = c;
            t.text = s;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (bold) t.fontStyle = UiFont.Strong;
            return t;
        }

        public static void AddShadow(Graphic g, float d = 2f, float a = 0.6f)
        {
            var sh = g.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, a);
            sh.effectDistance = new Vector2(d, -d);
        }

        /// <summary>Время «0:31.42»: каждая цифра в своей ячейке одной ширины — не прыгает.</summary>
        public static string Clock(float t, bool hundredths = true)
        {
            if (t < 0f) return "-:--.--";
            int m = (int)(t / 60f);
            float s = t - m * 60f;
            return hundredths ? $"{m}:{s:00.00}" : $"{m}:{s:00}";
        }
    }

    /// <summary>Простые фигуры для интерфейса со сглаженными краями: круг, кольцо, скруглённый прямоугольник и рамка, треугольник, скошенная плашка, многоугольник.</summary>
    public class UiShape : MaskableGraphic
    {
        public enum Kind { Circle, Ring, RoundRect, RoundFrame, Triangle, Slant, Polygon, Chevron }

        public Kind kind;
        public float radius;          // скругление углов
        public float thickness = 2f;  // для кольца и рамки
        public float feather = 1.2f;  // сглаживание края
        public float slant = 18f;     // скос плашки
        public float fill = 1f;       // для кольца: доля (0..1) — «пирог» для таймера
        public List<Vector2> points;  // для многоугольника (выпуклого), в долях размера (-0.5..0.5)

        public void Set(Kind k) { kind = k; SetVerticesDirty(); }

        public void SetFill(float f)
        {
            if (Mathf.Approximately(f, fill)) return;
            fill = f;
            SetVerticesDirty();
        }

        readonly List<Vector2> _outline = new List<Vector2>();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            float w = r.width, h = r.height;
            Vector2 c = r.center;
            _outline.Clear();
            switch (kind)
            {
                case Kind.Circle:
                    Ellipse(c, w / 2f, h / 2f);
                    Fan(vh, c);
                    break;
                case Kind.Ring:
                    RingMesh(vh, c, Mathf.Min(w, h) / 2f);
                    break;
                case Kind.RoundRect:
                    Rounded(c, w, h, Mathf.Min(radius, Mathf.Min(w, h) / 2f));
                    Fan(vh, c);
                    break;
                case Kind.RoundFrame:
                    Rounded(c, w, h, Mathf.Min(radius, Mathf.Min(w, h) / 2f));
                    Outline(vh);
                    break;
                case Kind.Triangle: // острием вверх
                    _outline.Add(c + new Vector2(0f, h / 2f));
                    _outline.Add(c + new Vector2(w / 2f, -h / 2f));
                    _outline.Add(c + new Vector2(0f, -h * 0.22f));
                    _outline.Add(c + new Vector2(-w / 2f, -h / 2f));
                    FanConcaveArrow(vh, c);
                    break;
                case Kind.Slant:
                {
                    float s = Mathf.Min(slant, w / 3f);
                    _outline.Add(c + new Vector2(-w / 2f + s, h / 2f));
                    _outline.Add(c + new Vector2(w / 2f, h / 2f));
                    _outline.Add(c + new Vector2(w / 2f - s, -h / 2f));
                    _outline.Add(c + new Vector2(-w / 2f, -h / 2f));
                    Fan(vh, c);
                    break;
                }
                case Kind.Chevron: // «›» вправо
                {
                    float t = Mathf.Min(w, h) * 0.32f;
                    _outline.Add(c + new Vector2(-w / 2f, h / 2f));
                    _outline.Add(c + new Vector2(-w / 2f + t, h / 2f));
                    _outline.Add(c + new Vector2(w / 2f, 0f));
                    _outline.Add(c + new Vector2(-w / 2f + t, -h / 2f));
                    _outline.Add(c + new Vector2(-w / 2f, -h / 2f));
                    _outline.Add(c + new Vector2(w / 2f - t, 0f));
                    FanConcaveChevron(vh);
                    break;
                }
                case Kind.Polygon:
                    if (points == null || points.Count < 3) return;
                    foreach (var p in points) _outline.Add(c + new Vector2(p.x * w, p.y * h));
                    Vector2 m = Vector2.zero;
                    foreach (var p in _outline) m += p;
                    Fan(vh, m / _outline.Count);
                    break;
            }
        }

        void Ellipse(Vector2 c, float rx, float ry)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(rx, ry) * 1.2f), 16, 72);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                _outline.Add(c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
            }
        }

        void Rounded(Vector2 c, float w, float h, float rad)
        {
            if (rad <= 0.5f)
            {
                _outline.Add(c + new Vector2(-w / 2f, -h / 2f));
                _outline.Add(c + new Vector2(-w / 2f, h / 2f));
                _outline.Add(c + new Vector2(w / 2f, h / 2f));
                _outline.Add(c + new Vector2(w / 2f, -h / 2f));
                return;
            }
            int seg = Mathf.Clamp(Mathf.RoundToInt(rad / 2f), 3, 10);
            Vector2[] corners = { new Vector2(w / 2f - rad, h / 2f - rad), new Vector2(-w / 2f + rad, h / 2f - rad), new Vector2(-w / 2f + rad, -h / 2f + rad), new Vector2(w / 2f - rad, -h / 2f + rad) };
            for (int k = 0; k < 4; k++)
                for (int i = 0; i <= seg; i++)
                {
                    float a = (k * 90f + i * 90f / seg) * Mathf.Deg2Rad;
                    _outline.Add(c + corners[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
                }
        }

        Vector2 Normal(int i)
        {
            int n = _outline.Count;
            Vector2 p = _outline[(i - 1 + n) % n], q = _outline[i], s = _outline[(i + 1) % n];
            Vector2 d0 = (q - p).normalized, d1 = (s - q).normalized;
            Vector2 n0 = new Vector2(d0.y, -d0.x), n1 = new Vector2(d1.y, -d1.x);
            Vector2 m = (n0 + n1).normalized;
            float k = Vector2.Dot(m, n1);
            return m / Mathf.Max(0.5f, k);
        }

        // заливка выпуклой фигуры + сглаженный край
        void Fan(VertexHelper vh, Vector2 center)
        {
            int n = _outline.Count;
            var col = (Color32)color;
            var clear = new Color32(col.r, col.g, col.b, 0);
            float sign = Winding() > 0f ? -1f : 1f;
            int s = vh.currentVertCount;
            vh.AddVert(center, col, Vector4.zero);
            for (int i = 0; i < n; i++)
            {
                Vector2 o = Normal(i) * sign;
                vh.AddVert(_outline[i] - o * feather * 0.5f, col, Vector4.zero);
                vh.AddVert(_outline[i] + o * feather * 0.5f, clear, Vector4.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int a = s + 1 + i * 2, b = s + 1 + ((i + 1) % n) * 2;
                vh.AddTriangle(s, a, b);
                vh.AddTriangle(a, a + 1, b + 1);
                vh.AddTriangle(a, b + 1, b);
            }
        }

        // стрелка (вогнутая с одной стороны): веер из точки внутри
        void FanConcaveArrow(VertexHelper vh, Vector2 c) => Fan(vh, c + new Vector2(0f, rectTransform.rect.height * 0.05f));

        void FanConcaveChevron(VertexHelper vh)
        {
            // два выпуклых четырёхугольника: верхняя и нижняя половинки шеврона
            var all = new List<Vector2>(_outline);
            _outline.Clear();
            _outline.Add(all[0]); _outline.Add(all[1]); _outline.Add(all[2]); _outline.Add(all[5]);
            Fan(vh, (all[0] + all[1] + all[2] + all[5]) / 4f);
            _outline.Clear();
            _outline.Add(all[5]); _outline.Add(all[2]); _outline.Add(all[3]); _outline.Add(all[4]);
            Fan(vh, (all[5] + all[2] + all[3] + all[4]) / 4f);
        }

        float Winding()
        {
            float a = 0f;
            int n = _outline.Count;
            for (int i = 0; i < n; i++)
            {
                var p = _outline[i];
                var q = _outline[(i + 1) % n];
                a += p.x * q.y - q.x * p.y;
            }
            return a;
        }

        void Outline(VertexHelper vh)
        {
            int n = _outline.Count;
            var col = (Color32)color;
            var clear = new Color32(col.r, col.g, col.b, 0);
            float sign = Winding() > 0f ? -1f : 1f;
            int s = vh.currentVertCount;
            float t = thickness * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vector2 o = Normal(i) * sign;
                Vector2 q = _outline[i] - o * t; // рамка внутри границ
                vh.AddVert(q - o * (t + feather), clear, Vector4.zero);
                vh.AddVert(q - o * t, col, Vector4.zero);
                vh.AddVert(q + o * t, col, Vector4.zero);
                vh.AddVert(q + o * (t + feather), clear, Vector4.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int a = s + i * 4, b = s + ((i + 1) % n) * 4;
                for (int k = 0; k < 3; k++)
                {
                    vh.AddTriangle(a + k, b + k, b + k + 1);
                    vh.AddTriangle(a + k, b + k + 1, a + k + 1);
                }
            }
        }

        void RingMesh(VertexHelper vh, Vector2 c, float rad)
        {
            var col = (Color32)color;
            var clear = new Color32(col.r, col.g, col.b, 0);
            float f = Mathf.Clamp01(fill);
            if (f <= 0f) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(rad * 1.2f), 24, 96);
            int steps = Mathf.Max(2, Mathf.CeilToInt(n * f));
            float r0 = rad - thickness, r1 = rad;
            int s = vh.currentVertCount;
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.PI / 2f - f * Mathf.PI * 2f * i / steps; // от верха по часовой
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(c + d * (r0 - feather), clear, Vector4.zero);
                vh.AddVert(c + d * r0, col, Vector4.zero);
                vh.AddVert(c + d * r1, col, Vector4.zero);
                vh.AddVert(c + d * (r1 + feather), clear, Vector4.zero);
            }
            for (int i = 0; i < steps; i++)
            {
                int a = s + i * 4, b = s + (i + 1) * 4;
                for (int k = 0; k < 3; k++)
                {
                    vh.AddTriangle(a + k, b + k, b + k + 1);
                    vh.AddTriangle(a + k, b + k + 1, a + k + 1);
                }
            }
        }
    }
}
