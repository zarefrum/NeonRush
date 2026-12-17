using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>
    /// Карта «Кольца сакуры»: векторная (чёткая на любом экране), с районами, стартом, направлением, значками.
    /// Одна и та же — маленькая в заезде и большая карточка в меню.
    /// </summary>
    public class MiniMap : MonoBehaviour
    {
        RectTransform _rt;
        float _size;
        Vector2 _center;
        float _scale, _cos = 1f, _sin;
        float _len;
        List<Vector2> _world;
        UIPolyline _done;
        RectTransform _me, _ping, _runner;
        UiShape _meShape, _pingShape;
        readonly List<Friend> _friends = new List<Friend>();
        readonly List<Vector2> _mapPts = new List<Vector2>();
        float _doneSet = -1f;

        class Friend
        {
            public RectTransform Rt;
            public UiShape Dot;
            public Text Num;
            public GameObject Crown;
            public int Place = -1;
        }

        public float Size => _size;
        /// <summary>Для меню: по трассе бежит светящаяся точка.</summary>
        public bool Running;

        void Update()
        {
            if (Running) Run();
        }

        /// <summary>Создать карту размером size×size (с отступом 8 % внутри).</summary>
        public static MiniMap Create(Transform parent, float x, float y, float size, bool labels)
        {
            var rt = UiKit.Node(parent, "MiniMap", x, y, size, size);
            var m = rt.gameObject.AddComponent<MiniMap>();
            m._rt = rt;
            m._size = size;
            m.Build(labels);
            return m;
        }

        void Build(bool labels)
        {
            _world = RingTrack.MapPoints(out _len);
            // повернуть один раз так, чтобы кольцо заняло рамку побольше (не больше ±30°, север почти вверху)
            float best = float.MaxValue, bestA = 0f;
            for (float a = -30f; a <= 30f; a += 3f)
            {
                float c = Mathf.Cos(a * Mathf.Deg2Rad), s = Mathf.Sin(a * Mathf.Deg2Rad);
                Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = -lo;
                foreach (var p in _world)
                {
                    var q = new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
                    lo = Vector2.Min(lo, q);
                    hi = Vector2.Max(hi, q);
                }
                float span = Mathf.Max(hi.x - lo.x, hi.y - lo.y);
                if (span < best - 0.5f) { best = span; bestA = a; }
            }
            _cos = Mathf.Cos(bestA * Mathf.Deg2Rad);
            _sin = Mathf.Sin(bestA * Mathf.Deg2Rad);
            Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = -mn;
            foreach (var p in _world)
            {
                var q = Rot(p);
                mn = Vector2.Min(mn, q);
                mx = Vector2.Max(mx, q);
            }
            _center = (mn + mx) * 0.5f;
            _scale = _size * 0.84f / Mathf.Max(mx.x - mn.x, mx.y - mn.y);
            foreach (var p in _world) _mapPts.Add(ToMapRaw(p));

            float k = _size / 300f; // толщины подобраны для карты 300 px
            Line(UiKit.A(UiKit.Pink, 0.22f), 26f * k, 6f * k);
            Line(UiKit.Hex(0x1A1530), 14f * k, 1.2f);
            Line(UiKit.Hex(0x3A3355), 9f * k, 1.2f);
            // районы — тонкая цветная полоса по середине дороги
            foreach (var z in RingTrack.Spans)
            {
                var l = Line(UiKit.A(RingTrack.ZoneColor(z.type), 0.9f), 3f * k, 1f);
                l.Range(z.start / _len, z.end / _len);
                if (z.type == ZoneType.Tunnel) l.Dash(6f * k, 5f * k);
            }
            _done = Line(UiKit.Cyan, 5f * k, 1.2f);
            _done.Range(0f, 0f);
            // направление: полупрозрачные шевроны
            for (int i = 0; i < 6; i++)
            {
                float s = _len * (i + 0.5f) / 6f;
                var ch = UiKit.Shape(_rt, UiShape.Kind.Chevron, 0, 0, 9f * k, 11f * k, new Color(1f, 1f, 1f, 0.5f));
                Place(ch.rectTransform, s, 0f);
            }
            Checker(k);
            Icons(k, labels);

            // друзья (создаются по требованию), бегущая точка для меню, своя стрелка с «пингом»
            _ping = UiKit.Shape(_rt, UiShape.Kind.Ring, 0, 0, 40f * k, 40f * k, UiKit.Pink).rectTransform;
            _pingShape = _ping.GetComponent<UiShape>();
            _pingShape.thickness = 2f;
            _ping.gameObject.SetActive(false);
            _meShape = UiKit.Shape(_rt, UiShape.Kind.Triangle, 0, 0, 22f * k, 26f * k, Color.white);
            _me = _meShape.rectTransform;
            var inner = UiKit.Shape(_me, UiShape.Kind.Triangle, 0, -0.5f * k, 15f * k, 18f * k, UiKit.Pink);
            inner.name = "Fill";
            _me.gameObject.SetActive(false);
        }

        UIPolyline Line(Color c, float width, float feather)
        {
            var rt = UiKit.Node(_rt, "Line", 0, 0, _size, _size);
            var l = rt.gameObject.AddComponent<UIPolyline>();
            l.raycastTarget = false;
            l.color = c;
            l.Style(width, feather);
            l.SetPoints(_mapPts, true);
            return l;
        }

        Vector2 Rot(Vector2 p) => new Vector2(p.x * _cos - p.y * _sin, p.x * _sin + p.y * _cos);

        Vector2 ToMapRaw(Vector2 world) => (Rot(world) - _center) * _scale;

        /// <summary>Мировая точка → точка на карте (в пикселях от центра карты).</summary>
        public Vector2 ToMap(Vector3 world) => ToMapRaw(new Vector2(world.x, world.z));

        /// <summary>Точка карты на расстоянии s от старта (и направление дороги там).</summary>
        Vector2 AtS(float s, out Vector2 dir)
        {
            int n = _mapPts.Count;
            float f = Mathf.Repeat(s, _len) / _len * n;
            int i = Mathf.FloorToInt(f) % n;
            var a = _mapPts[i];
            var b = _mapPts[(i + 1) % n];
            dir = (b - a).normalized;
            return Vector2.Lerp(a, b, f - Mathf.Floor(f));
        }

        void Place(RectTransform rt, float s, float side)
        {
            var p = AtS(s, out var d);
            var nrm = new Vector2(-d.y, d.x);
            rt.anchoredPosition = p + nrm * side;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        // шахматка старта поперёк дороги (2×6) и флажок
        void Checker(float k)
        {
            var root = UiKit.Node(_rt, "Start", 0, 0, 1, 1);
            Place(root, 0f, 0f);
            float c = 2.6f * k;
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 6; j++)
                {
                    var q = UiKit.Node(root, "Cell", (i - 0.5f) * c, (j - 2.5f) * c, c, c).gameObject.AddComponent<Image>();
                    q.color = (i + j) % 2 == 0 ? Color.white : new Color(0.05f, 0.05f, 0.08f, 1f);
                    q.raycastTarget = false;
                }
        }

        // значки: тории у старта, мост, тоннель; в меню — подписи районов
        void Icons(float k, bool labels)
        {
            Vector2 mid = Vector2.zero;
            foreach (var p in _mapPts) mid += p;
            mid /= _mapPts.Count;
            foreach (var z in RingTrack.Spans)
            {
                float s = (z.start + z.end) * 0.5f;
                var p = AtS(s, out var d);
                var nrm = new Vector2(-d.y, d.x);
                if (Vector2.Dot(nrm, p - mid) < 0f) nrm = -nrm; // наружу от середины кольца
                var at = p + nrm * 22f * k;
                if (z.type == ZoneType.Bridge) Bridge(at, k);
                else if (z.type == ZoneType.Tunnel) Tunnel(at, k);
                if (labels)
                {
                    var t = UiKit.Label(_rt, RingTrack.ZoneRu(z.type).ToUpperInvariant(), 0, 0, 220, 24, Mathf.RoundToInt(15f * k), UiKit.A(RingTrack.ZoneColor(z.type), 0.95f), TextAnchor.MiddleCenter, true);
                    var lp = p + nrm * 50f * k;
                    // подпись не вылезает за карту
                    float lim = _size / 2f - 60f;
                    t.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(lp.x, -lim, lim), Mathf.Clamp(lp.y, -_size / 2f + 14f, _size / 2f - 14f));
                    UiKit.AddShadow(t, 1.5f, 0.8f);
                }
            }
            // тории у старта
            {
                var p = AtS(0f, out var d);
                var nrm = new Vector2(-d.y, d.x);
                if (Vector2.Dot(nrm, p - mid) < 0f) nrm = -nrm;
                Torii(p + nrm * 20f * k, k);
            }
        }

        void Bar(Transform parent, float x, float y, float w, float h, Color c)
        {
            var i = UiKit.Node(parent, "Bar", x, y, w, h).gameObject.AddComponent<Image>();
            i.color = c;
            i.raycastTarget = false;
        }

        void Torii(Vector2 at, float k)
        {
            var r = UiKit.Node(_rt, "Torii", at.x, at.y, 1, 1);
            var red = UiKit.Torii;
            Bar(r, 0, 5f * k, 18f * k, 2.6f * k, red);
            Bar(r, 0, 1.5f * k, 14f * k, 1.6f * k, red);
            Bar(r, -4.5f * k, -2.5f * k, 2f * k, 11f * k, red);
            Bar(r, 4.5f * k, -2.5f * k, 2f * k, 11f * k, red);
        }

        void Bridge(Vector2 at, float k)
        {
            var r = UiKit.Node(_rt, "BridgeIcon", at.x, at.y, 30f * k, 16f * k);
            var arc = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.PI * i / 12f;
                arc.Add(new Vector2(-Mathf.Cos(a) * 12f * k, Mathf.Sin(a) * 8f * k - 4f * k));
            }
            var l = UiKit.Node(r, "Arc", 0, 0, 30f * k, 16f * k).gameObject.AddComponent<UIPolyline>();
            l.color = UiKit.Torii;
            l.raycastTarget = false;
            l.Style(2f * k, 1f);
            l.SetPoints(arc, false);
            Bar(r, 0, -4f * k, 28f * k, 1.6f * k, UiKit.Torii);
            for (int i = -2; i <= 2; i++) Bar(r, i * 4.5f * k, -1.5f * k + (2 - Mathf.Abs(i)) * 1.4f * k, 1f * k, (2 - Mathf.Abs(i)) * 3f * k + 2f * k, UiKit.A(UiKit.Torii, 0.8f));
        }

        void Tunnel(Vector2 at, float k)
        {
            var r = UiKit.Node(_rt, "TunnelIcon", at.x, at.y, 22f * k, 16f * k);
            var arc = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.PI * i / 12f;
                arc.Add(new Vector2(-Mathf.Cos(a) * 8f * k, Mathf.Sin(a) * 8f * k - 4f * k));
            }
            arc.Insert(0, new Vector2(-8f * k, -8f * k));
            arc.Add(new Vector2(8f * k, -8f * k));
            var l = UiKit.Node(r, "Arch", 0, 0, 22f * k, 16f * k).gameObject.AddComponent<UIPolyline>();
            l.color = UiKit.Purple;
            l.raycastTarget = false;
            l.Style(3f * k, 1f);
            l.SetPoints(arc, false);
        }

        /// <summary>Пройденная часть текущего круга (0..1).</summary>
        public void SetProgress(float lap)
        {
            lap = Mathf.Clamp01(lap);
            if (Mathf.Abs(lap - _doneSet) < 0.002f) return;
            _doneSet = lap;
            _done.Range(0f, lap);
        }

        /// <summary>Своя стрелка: цвет игрока, направление движения, «пинг» раз в 1,5 с.</summary>
        public void SetMe(Vector3 world, Vector3 forward, Color c)
        {
            _me.gameObject.SetActive(true);
            var p = ToMap(world);
            _me.anchoredPosition = p;
            var f = Rot(new Vector2(forward.x, forward.z));
            _me.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(f.y, f.x) * Mathf.Rad2Deg - 90f);
            var fill = _me.Find("Fill");
            if (fill != null) fill.GetComponent<UiShape>().color = c;
            float t = Mathf.Repeat(Time.unscaledTime, 1.5f) / 1.5f;
            _ping.gameObject.SetActive(true);
            _ping.anchoredPosition = p;
            _ping.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.3f, t);
            _pingShape.color = UiKit.A(c, (1f - t) * 0.8f);
            _me.SetAsLastSibling();
        }

        /// <summary>Друг на карте: кружок его цвета с цифрой места, у лидера — корона.</summary>
        public void SetFriend(int i, Vector3 world, Color c, int place, bool leader, bool on)
        {
            while (_friends.Count <= i)
            {
                float k = _size / 300f;
                var rt = UiKit.Node(_rt, "Friend", 0, 0, 18f * k, 18f * k);
                var f = new Friend { Rt = rt };
                UiKit.Shape(rt, UiShape.Kind.Circle, 0, 0, 20f * k, 20f * k, new Color(0f, 0f, 0f, 0.7f));
                f.Dot = UiKit.Shape(rt, UiShape.Kind.Circle, 0, 0, 17f * k, 17f * k, c);
                f.Num = UiKit.Label(rt, "", 0, 0.5f, 18f * k, 18f * k, Mathf.RoundToInt(12f * k), new Color(0.05f, 0.03f, 0.1f), TextAnchor.MiddleCenter, true);
                var crown = UiKit.Shape(rt, UiShape.Kind.Polygon, 0, 13f * k, 14f * k, 9f * k, UiKit.Gold);
                crown.points = new List<Vector2> { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.22f, 0.05f), new Vector2(0f, 0.5f), new Vector2(-0.22f, 0.05f), new Vector2(-0.5f, 0.5f) };
                f.Crown = crown.gameObject;
                _friends.Add(f);
            }
            var fr = _friends[i];
            fr.Rt.gameObject.SetActive(on);
            if (!on) return;
            fr.Rt.anchoredPosition = ToMap(world);
            fr.Dot.color = c;
            if (fr.Place != place)
            {
                fr.Place = place;
                fr.Num.text = place > 0 ? place.ToString() : "";
            }
            fr.Crown.SetActive(leader);
        }

        public void HideFriendsFrom(int i)
        {
            for (; i < _friends.Count; i++) _friends[i].Rt.gameObject.SetActive(false);
        }

        /// <summary>Для меню: светящаяся точка бежит по трассе (круг за 6 с).</summary>
        public void Run(float seconds = 6f)
        {
            if (_runner == null)
            {
                float k = _size / 300f;
                _runner = UiKit.Shape(_rt, UiShape.Kind.Circle, 0, 0, 12f * k, 12f * k, Color.white).rectTransform;
                UiKit.Shape(_runner, UiShape.Kind.Circle, 0, 0, 28f * k, 28f * k, UiKit.A(UiKit.Pink, 0.35f)).rectTransform.SetAsFirstSibling();
            }
            float s = Mathf.Repeat(Time.unscaledTime / seconds, 1f) * _len;
            _runner.anchoredPosition = AtS(s, out _);
            _done.Range(0f, s / _len);
        }
    }
}
