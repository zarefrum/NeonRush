using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeonRush
{
    /// <summary>
    /// «Кольцо сакуры» — замкнутая трасса для гонки и катания с друзьями.
    /// Вся игра по-прежнему считает дорогу прямой: x — вбок от середины, z — пройденный путь вдоль дороги.
    /// Здесь эта прямая «сворачивается» в кольцо: ToWorld переводит точку прямой дороги в точку на кольце.
    /// Куски трассы строятся тем же SegmentBuilder, что и в обычных режимах, а потом изгибаются по кольцу.
    /// </summary>
    public class RingTrack : MonoBehaviour
    {
        public static RingTrack Active { get; private set; }

        /// <summary>Сколько кругов в гонке.</summary>
        public const int Laps = 3;

        const float Step = 5f;          // через сколько метров хранятся границы застройки
        const float OuterCap = 600f;    // дальше этого вбок ничего не строим
        const float MaxEdge = 4f;       // длинные детали режутся на куски не длиннее 4 м вдоль дороги

        // контрольные точки кольца (по часовой стрелке, x — восток, z — север); старт — первая точка
        static readonly Vector2[] Shape =
        {
            new Vector2(0, 0), new Vector2(-10, 330), new Vector2(60, 640), new Vector2(300, 830),
            new Vector2(600, 820), new Vector2(790, 660), new Vector2(840, 430), new Vector2(990, 250),
            new Vector2(1010, -20), new Vector2(880, -250), new Vector2(620, -330), new Vector2(350, -270),
            new Vector2(140, -230), new Vector2(20, -150),
        };

        // районы по порядку: аллея (старт), берег, красный мост, тоннель, долина — доли длины кольца
        static readonly ZoneType[] Zones = { ZoneType.City, ZoneType.Embankment, ZoneType.Bridge, ZoneType.Tunnel, ZoneType.Skyway };
        static readonly float[] ZoneShare = { 0.25f, 0.22f, 0.14f, 0.11f, 0.28f };

        Vector3[] _p;   // середина дороги через каждый метр
        float[] _h;     // направление дороги (градусы, как поворот вокруг Y)
        float[] _k;     // кривизна (1/радиус), плюс — поворот вправо
        float[] _limL, _limR; // насколько далеко вбок можно строить слева и справа (через Step метров)
        int _n;

        public float Length { get; private set; }
        public float MinRadius { get; private set; }
        public float MinGap { get; private set; }
        public int ChunkCount { get; private set; }
        public float BuildSeconds { get; private set; }

        readonly List<GameObject> _chunks = new List<GameObject>();
        readonly List<Vector3> _chunkCenter = new List<Vector3>();
        float _cullTimer;

        // ------------------------------------------------------------------ создание

        /// <summary>Построить кольцо (один раз за заезд). Одинаковое у всех игроков: всё задаётся числами, без случайностей.</summary>
        public static RingTrack Create()
        {
            if (Active != null) return Active;
            var go = new GameObject("Ring Track");
            var t = go.AddComponent<RingTrack>();
            Active = t;
            float t0 = Time.realtimeSinceStartup;
            t.MakeCurve();
            t.MakeLimits();
            t.BuildWorld();
            t.BuildStart();
            t.BuildSea();
            t.BuildSeconds = Time.realtimeSinceStartup - t0;
            return t;
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        void MakeCurve()
        {
            // гладкая замкнутая кривая (Catmull-Rom) через контрольные точки
            var raw = new List<Vector3>();
            int m = Shape.Length;
            for (int i = 0; i < m; i++)
            {
                Vector2 p0 = Shape[(i - 1 + m) % m], p1 = Shape[i], p2 = Shape[(i + 1) % m], p3 = Shape[(i + 2) % m];
                for (int j = 0; j < 400; j++)
                {
                    float t = j / 400f, t2 = t * t, t3 = t2 * t;
                    Vector2 q = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    raw.Add(new Vector3(q.x, 0f, q.y));
                }
            }
            raw.Add(raw[0]);
            float total = 0f;
            var cum = new float[raw.Count];
            for (int i = 1; i < raw.Count; i++) cum[i] = total += Vector3.Distance(raw[i - 1], raw[i]);

            // длина кольца — ровно целое число кусков по 100 м, чтобы кольцо сошлось без шва
            ChunkCount = Mathf.Max(10, Mathf.RoundToInt(total / RoadConfig.SegmentLength));
            _n = ChunkCount * (int)RoadConfig.SegmentLength;
            Length = _n;
            float scale = _n / total;
            _p = new Vector3[_n];
            int k = 0;
            for (int s = 0; s < _n; s++)
            {
                float want = s / scale;
                while (k < cum.Length - 2 && cum[k + 1] < want) k++;
                float t = Mathf.InverseLerp(cum[k], cum[k + 1], want);
                _p[s] = Vector3.Lerp(raw[k], raw[k + 1], t) * scale;
            }

            _h = new float[_n];
            for (int s = 0; s < _n; s++)
            {
                Vector3 d = _p[(s + 1) % _n] - _p[(s - 1 + _n) % _n];
                _h[s] = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
            var k0 = new float[_n];
            for (int s = 0; s < _n; s++)
                k0[s] = Mathf.DeltaAngle(_h[(s - 1 + _n) % _n], _h[(s + 1) % _n]) * Mathf.Deg2Rad / 2f;
            // сглаживаем кривизну (±15 м), иначе машину дёргало бы на стыках
            _k = new float[_n];
            const int w = 15;
            float sum = 0f;
            for (int i = -w; i <= w; i++) sum += k0[(i + _n) % _n];
            for (int s = 0; s < _n; s++)
            {
                _k[s] = sum / (2 * w + 1);
                sum += k0[(s + w + 1) % _n] - k0[(s - w + _n) % _n];
            }
            float maxK = 0f;
            foreach (float c in _k) maxK = Mathf.Max(maxK, Mathf.Abs(c));
            MinRadius = maxK > 1e-6f ? 1f / maxK : 99999f;
        }

        /// <summary>Сколько места вбок от дороги, пока не встретится другой участок кольца (или поворот не «сожмёт» застройку).</summary>
        void MakeLimits()
        {
            int m = Mathf.CeilToInt(_n / Step);
            var l = new float[m];
            var r = new float[m];
            MinGap = float.MaxValue;
            for (int i = 0; i < m; i++)
            {
                int s = Mathf.Min(_n - 1, Mathf.RoundToInt(i * Step));
                Vector3 c = _p[s], fwd = Fwd(_h[s]), right = Right(_h[s]);
                float limL = OuterCap, limR = OuterCap;
                float kk = _k[s];
                if (kk > 1e-5f) limR = Mathf.Min(limR, 0.8f / kk);   // поворот вправо — справа внутренняя сторона
                if (kk < -1e-5f) limL = Mathf.Min(limL, 0.8f / -kk);
                for (int q = 0; q < _n; q += 10)
                {
                    int ds = Mathf.Abs(q - s);
                    ds = Mathf.Min(ds, _n - ds);
                    if (ds < 250) continue; // свой же участок дороги
                    Vector3 d = _p[q] - c;
                    float dist = d.magnitude;
                    MinGap = Mathf.Min(MinGap, dist);
                    float side = Vector3.Dot(d, right), along = Mathf.Abs(Vector3.Dot(d, fwd));
                    if (along > Mathf.Abs(side) * 0.9f) continue; // не напротив
                    float half = dist * 0.5f;
                    if (side > 0f) limR = Mathf.Min(limR, half);
                    else limL = Mathf.Min(limL, half);
                }
                l[i] = Mathf.Max(30f, limL);
                r[i] = Mathf.Max(30f, limR);
            }
            // границы не должны скакать: берём минимум по соседям (±30 м)
            _limL = new float[m];
            _limR = new float[m];
            for (int i = 0; i < m; i++)
            {
                float a = float.MaxValue, b = float.MaxValue;
                for (int j = -6; j <= 6; j++)
                {
                    int q = (i + j + m) % m;
                    a = Mathf.Min(a, l[q]);
                    b = Mathf.Min(b, r[q]);
                }
                _limL[i] = a;
                _limR[i] = b;
            }
        }

        // ------------------------------------------------------------------ перевод «прямая дорога → кольцо»

        // ------------------------------------------------------------------ для карты (и в меню, где трассы ещё нет)

        public struct ZoneSpan { public ZoneType type; public float start, end; }

        static List<Vector2> _mapPts;
        static float _mapLen;
        static List<ZoneSpan> _spans;
        static int _turns = -1;

        /// <summary>Середина дороги через каждые 8 м (мировые x/z) — те же числа, что у построенной трассы, но без постройки.</summary>
        public static List<Vector2> MapPoints(out float length)
        {
            if (_mapPts == null)
            {
                var raw = new List<Vector2>();
                int m = Shape.Length;
                for (int i = 0; i < m; i++)
                {
                    Vector2 p0 = Shape[(i - 1 + m) % m], p1 = Shape[i], p2 = Shape[(i + 1) % m], p3 = Shape[(i + 2) % m];
                    for (int j = 0; j < 400; j++)
                    {
                        float t = j / 400f, t2 = t * t, t3 = t2 * t;
                        raw.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                    }
                }
                raw.Add(raw[0]);
                float total = 0f;
                var cum = new float[raw.Count];
                for (int i = 1; i < raw.Count; i++) cum[i] = total += Vector2.Distance(raw[i - 1], raw[i]);
                int chunks = Mathf.Max(10, Mathf.RoundToInt(total / RoadConfig.SegmentLength));
                int n = chunks * (int)RoadConfig.SegmentLength;
                float scale = n / total;
                _mapPts = new List<Vector2>();
                int k = 0;
                for (int s = 0; s < n; s += 8)
                {
                    float want = s / scale;
                    while (k < cum.Length - 2 && cum[k + 1] < want) k++;
                    float t = Mathf.InverseLerp(cum[k], cum[k + 1], want);
                    _mapPts.Add(Vector2.Lerp(raw[k], raw[k + 1], t) * scale);
                }
                _mapLen = n;
                _spans = new List<ZoneSpan>();
                int acc = 0;
                for (int z = 0; z < Zones.Length; z++)
                {
                    int start = acc;
                    acc += z == Zones.Length - 1 ? chunks - acc : Mathf.Max(2, Mathf.RoundToInt(ZoneShare[z] * chunks));
                    _spans.Add(new ZoneSpan { type = Zones[z], start = start * RoadConfig.SegmentLength, end = acc * RoadConfig.SegmentLength });
                }
            }
            length = _mapLen;
            return _mapPts;
        }

        /// <summary>Длина кольца в метрах (без постройки трассы).</summary>
        public static float MapLength
        {
            get { MapPoints(out float l); return l; }
        }

        /// <summary>Районы кольца: где начинается и кончается каждый (в метрах от старта).</summary>
        public static List<ZoneSpan> Spans
        {
            get { MapPoints(out _); return _spans; }
        }

        public static ZoneType ZoneAt(float z)
        {
            var spans = Spans;
            float s = Mathf.Repeat(z, _mapLen);
            foreach (var sp in spans) if (s >= sp.start && s < sp.end) return sp.type;
            return spans[0].type;
        }

        /// <summary>Сколько на кольце поворотов (считается по изгибу дороги).</summary>
        public static int Turns
        {
            get
            {
                if (_turns >= 0) return _turns;
                var p = MapPoints(out _);
                int n = p.Count, turns = 0, gap = 99;
                bool inTurn = false;
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = p[(i - 3 + n) % n], b = p[i], c = p[(i + 3) % n];
                    float turn = Mathf.Abs(Vector2.SignedAngle(b - a, c - b)) / Vector2.Distance(a, c); // градусов на метр
                    bool bend = turn > 0.09f; // радиус меньше ~640 м
                    if (bend && !inTurn && gap > 6) turns++;
                    gap = bend ? 0 : gap + 1;
                    inTurn = bend;
                }
                return _turns = turns;
            }
        }

        public static string ZoneEn(ZoneType t) => t == ZoneType.City ? "SAKURA ALLEY" : t == ZoneType.Embankment ? "SHORE" : t == ZoneType.Bridge ? "DRAGON BRIDGE" : t == ZoneType.Tunnel ? "TUNNEL" : "VALLEY";
        public static string ZoneRu(ZoneType t) => t == ZoneType.City ? "аллея сакуры" : t == ZoneType.Embankment ? "берег" : t == ZoneType.Bridge ? "красный мост" : t == ZoneType.Tunnel ? "тоннель" : "долина";
        public static Color ZoneColor(ZoneType t) => t == ZoneType.City ? UiKit.Sakura : t == ZoneType.Embankment ? UiKit.Cyan : t == ZoneType.Bridge ? UiKit.Torii : t == ZoneType.Tunnel ? UiKit.Purple : UiKit.Better;

        static Vector3 Fwd(float h) { float r = h * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)); }
        static Vector3 Right(float h) { float r = h * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(r), 0f, -Mathf.Sin(r)); }

        public float Wrap(float s)
        {
            s %= Length;
            return s < 0f ? s + Length : s;
        }

        void Sample(float z, out Vector3 c, out float h)
        {
            float s = Wrap(z);
            int i = (int)s;
            if (i >= _n) i = _n - 1;
            int j = (i + 1) % _n;
            float t = s - i;
            c = Vector3.LerpUnclamped(_p[i], _p[j], t);
            h = _h[i] + Mathf.DeltaAngle(_h[i], _h[j]) * t;
        }

        /// <summary>Точка прямой дороги (x вбок, y вверх, z вдоль) → точка на кольце.</summary>
        public Vector3 ToWorld(Vector3 v)
        {
            Sample(v.z, out var c, out float h);
            return c + Right(h) * v.x + Vector3.up * v.y;
        }

        /// <summary>Направление дороги в точке z.</summary>
        public Quaternion RotAt(float z)
        {
            Sample(z, out _, out float h);
            return Quaternion.Euler(0f, h, 0f);
        }

        /// <summary>Кривизна в точке z (1/радиус; плюс — поворот вправо).</summary>
        public float Curvature(float z)
        {
            float s = Wrap(z);
            int i = Mathf.Clamp((int)s, 0, _n - 1);
            return Mathf.Lerp(_k[i], _k[(i + 1) % _n], s - i);
        }

        /// <summary>Сколько можно строить вбок (side = -1 слева, +1 справа).</summary>
        float Limit(float z, float side)
        {
            float s = Wrap(z) / Step;
            int m = _limL.Length;
            int i = (int)s % m, j = (i + 1) % m;
            var a = side < 0f ? _limL : _limR;
            return Mathf.Lerp(a[i], a[j], s - (int)s);
        }

        Vector3 ToWorldClamped(Vector3 v)
        {
            float lim = Limit(v.z, Mathf.Sign(v.x));
            if (Mathf.Abs(v.x) > lim) v.x = Mathf.Sign(v.x) * lim;
            return ToWorld(v);
        }

        // ------------------------------------------------------------------ мир

        float _buildZ;

        /// <summary>Что из декораций не ставим: то, что залезло бы на другой участок кольца.</summary>
        bool Keep(Mesh mesh, Matrix4x4 m)
        {
            var b = mesh.bounds;
            Vector3 c = m.MultiplyPoint3x4(b.center);
            Vector3 e = m.MultiplyVector(b.extents);
            float ex = Mathf.Abs(e.x);
            float rad = new Vector2(e.x, e.z).magnitude;
            if (Mathf.Abs(c.x) - ex < 20f) return true;   // дорога, отбойники, фонари у дороги
            if (rad > 70f) return true;                   // земля и вода — обрезаются при изгибе
            return Mathf.Abs(c.x) + rad * 0.7f <= Limit(_buildZ + c.z, Mathf.Sign(c.x));
        }

        void BuildWorld()
        {
            bool ring = Modes.Ring;
            Modes.Ring = true; // строим днём, по-сакурному
            var starts = new int[Zones.Length];
            int acc = 0;
            for (int z = 0; z < Zones.Length; z++)
            {
                starts[z] = acc;
                acc += z == Zones.Length - 1 ? ChunkCount - acc : Mathf.Max(2, Mathf.RoundToInt(ZoneShare[z] * ChunkCount));
            }
            var container = new GameObject("Ring Chunks").transform;
            container.SetParent(transform, false);
            MeshBatcher.Filter = Keep;
            try
            {
                for (int i = 0; i < ChunkCount; i++)
                {
                    int zone = 0;
                    for (int z = 0; z < Zones.Length; z++) if (i >= starts[z]) zone = z;
                    int first = starts[zone], last = zone == Zones.Length - 1 ? ChunkCount - 1 : starts[zone + 1] - 1;
                    var spec = new ChunkSpec
                    {
                        type = Zones[zone],
                        zoneStart = i == first,
                        zoneEnd = i == last,
                        landmark = i == (first + last) / 2,
                    };
                    _buildZ = i * RoadConfig.SegmentLength;
                    var go = SegmentBuilder.Build(spec, 7700 + i * 31);
                    // посередине дороги ни отбойника, ни сплошной: гонка идёт по всей ширине
                    var med = go.transform.Find("Median");
                    if (med != null) med.gameObject.SetActive(false);
                    var line = go.transform.Find("MedianLine");
                    if (line != null) line.gameObject.SetActive(false);
                    Bend(go.transform, _buildZ);
                    go.transform.SetParent(container, false);
                    _chunks.Add(go);
                    _chunkCenter.Add(ToWorld(new Vector3(0f, 0f, _buildZ + 50f)));
                }
            }
            finally
            {
                MeshBatcher.Filter = null;
                Modes.Ring = ring;
            }
        }

        /// <summary>Изогнуть готовый кусок трассы (стоит на прямой дороге с начала z0) по кольцу.</summary>
        void Bend(Transform root, float z0)
        {
            root.SetPositionAndRotation(new Vector3(0f, 0f, z0), Quaternion.identity);
            // сначала запоминаем, где всё стоит на прямой дороге
            var lights = root.GetComponentsInChildren<Light>(true);
            var lightPos = new Vector3[lights.Length];
            var lightRot = new Quaternion[lights.Length];
            for (int i = 0; i < lights.Length; i++) { lightPos[i] = lights[i].transform.position; lightRot[i] = lights[i].transform.rotation; }
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            var mats = new List<Matrix4x4>();
            foreach (var f in filters) mats.Add(f.transform.localToWorldMatrix);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            // фонари — просто переносим на кольцо
            for (int i = 0; i < lights.Length; i++)
                lights[i].transform.SetPositionAndRotation(ToWorld(lightPos[i]), RotAt(lightPos[i].z) * lightRot[i]);
            for (int i = 0; i < filters.Length; i++)
            {
                var f = filters[i];
                if (f.sharedMesh == null) continue;
                // склеенные детали у каждого куска свои; любую другую сетку (общий куб, цилиндр) сначала копируем,
                // иначе изгиб испортил бы её во всей игре
                if (!f.sharedMesh.name.StartsWith("Combined_")) f.sharedMesh = Instantiate(f.sharedMesh);
                BendMesh(f.sharedMesh, mats[i]);
                // вершины уже в координатах мира: сама деталь стоит в нуле
                var t = f.transform;
                t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                t.localScale = Vector3.one;
            }
        }

        void BendMesh(Mesh mesh, Matrix4x4 m)
        {
            var src = mesh.vertices;
            var srcN = mesh.normals;
            var srcUv = mesh.uv;
            var srcC = mesh.colors32;
            var srcT = mesh.tangents;
            bool hasN = srcN != null && srcN.Length == src.Length;
            bool hasUv = srcUv != null && srcUv.Length == src.Length;
            bool hasC = srcC != null && srcC.Length == src.Length;
            bool hasT = srcT != null && srcT.Length == src.Length;

            var v = new List<Vector3>(src.Length * 2);
            var n = new List<Vector3>(src.Length * 2);
            var uv = new List<Vector2>(src.Length * 2);
            var col = new List<Color32>(hasC ? src.Length * 2 : 0);
            var tan = new List<Vector4>(hasT ? src.Length * 2 : 0);
            for (int i = 0; i < src.Length; i++)
            {
                v.Add(m.MultiplyPoint3x4(src[i]));
                n.Add(hasN ? m.MultiplyVector(srcN[i]).normalized : Vector3.up);
                uv.Add(hasUv ? srcUv[i] : Vector2.zero);
                if (hasC) col.Add(srcC[i]);
                if (hasT)
                {
                    Vector3 d = m.MultiplyVector(srcT[i]).normalized;
                    tan.Add(new Vector4(d.x, d.y, d.z, srcT[i].w));
                }
            }

            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out int idx)) return idx;
                idx = v.Count;
                v.Add((v[a] + v[b]) * 0.5f);
                n.Add((n[a] + n[b]).normalized);
                uv.Add((uv[a] + uv[b]) * 0.5f);
                if (hasC) col.Add(Color32.Lerp(col[a], col[b], 0.5f));
                if (hasT)
                {
                    Vector3 d = ((Vector3)tan[a] + (Vector3)tan[b]).normalized;
                    tan.Add(new Vector4(d.x, d.y, d.z, tan[a].w));
                }
                mid[key] = idx;
                return idx;
            }

            int subs = mesh.subMeshCount;
            var outTris = new List<int>[subs];
            var stack = new Stack<(int, int, int)>();
            for (int sm = 0; sm < subs; sm++)
            {
                var tris = mesh.GetTriangles(sm);
                var res = new List<int>(tris.Length * 2);
                for (int i = 0; i < tris.Length; i += 3) stack.Push((tris[i], tris[i + 1], tris[i + 2]));
                while (stack.Count > 0)
                {
                    var (a, b, c) = stack.Pop();
                    float ab = Mathf.Abs(v[a].z - v[b].z), bc = Mathf.Abs(v[b].z - v[c].z), ca = Mathf.Abs(v[c].z - v[a].z);
                    float big = Mathf.Max(ab, Mathf.Max(bc, ca));
                    if (big <= MaxEdge) { res.Add(a); res.Add(b); res.Add(c); continue; }
                    // режем самую длинную вдоль дороги сторону пополам; порядок вершин (лицевая сторона) сохраняется
                    if (big == ab) { int x = Mid(a, b); stack.Push((a, x, c)); stack.Push((x, b, c)); }
                    else if (big == bc) { int x = Mid(b, c); stack.Push((b, x, a)); stack.Push((x, c, a)); }
                    else { int x = Mid(c, a); stack.Push((c, x, b)); stack.Push((x, a, b)); }
                }
                outTris[sm] = res;
            }

            for (int i = 0; i < v.Count; i++)
            {
                float z = v[i].z;
                var rot = RotAt(z);
                v[i] = ToWorldClamped(v[i]);
                n[i] = rot * n[i];
                if (hasT)
                {
                    Vector3 d = rot * (Vector3)tan[i];
                    tan[i] = new Vector4(d.x, d.y, d.z, tan[i].w);
                }
            }

            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            if (hasC) mesh.SetColors(col);
            if (hasT) mesh.SetTangents(tan);
            mesh.subMeshCount = subs;
            for (int sm = 0; sm < subs; sm++) mesh.SetTriangles(outTris[sm], sm, false);
            mesh.RecalculateBounds();
        }

        /// <summary>Арка СТАРТ / ФИНИШ, клетчатая линия и стартовая решётка на 6 мест.</summary>
        void BuildStart()
        {
            var m = NeonMaterials.I;
            var b = new MeshBatcher();
            Material white = m.lampWhite, black = m.interior != null ? m.interior : m.asphalt;
            // арка
            foreach (int s in new[] { -1, 1 })
            {
                b.Box(new Vector3(s * 17.4f, 4.6f, 0f), new Vector3(1.3f, 9.2f, 1.3f), m.concreteDay != null ? m.concreteDay : m.concrete);
                b.Box(new Vector3(s * 17.4f, 9.3f, 0f), new Vector3(1.5f, 0.3f, 1.5f), m.neonPink);
            }
            b.Box(new Vector3(0f, 8.6f, 0f), new Vector3(36.2f, 1.9f, 1.0f), black);
            for (int i = 0; i < 24; i++)
                for (int row = 0; row < 2; row++)
                    if ((i + row) % 2 == 0)
                        foreach (int f in new[] { -1, 1 })
                            b.Box(new Vector3(-17.25f + i * 1.5f, 8.15f + row * 0.9f, f * 0.52f), new Vector3(1.5f, 0.9f, 0.04f), white);
            // клетчатая линия на асфальте
            for (int i = 0; i < 32; i++)
                for (int row = 0; row < 2; row++)
                    b.Box(new Vector3(-15.5f + i, 0.012f, 0.5f + row), new Vector3(1f, 0.01f, 1f), (i + row) % 2 == 0 ? white : black);
            // решётка: 3 ряда по 2 места
            for (int slot = 0; slot < 6; slot++)
            {
                Vector3 g = GridSlot(slot);
                b.Box(new Vector3(g.x, 0.012f, g.z + 2.6f), new Vector3(3.2f, 0.01f, 0.25f), white);
                foreach (int s in new[] { -1, 1 })
                    b.Box(new Vector3(g.x + s * 1.6f, 0.012f, g.z + 1.6f), new Vector3(0.25f, 0.01f, 2.2f), white);
            }
            var go = new GameObject("Start");
            go.transform.SetParent(transform, false);
            b.Build(go.transform, new[] { m.lampWhite, m.neonPink });
            Bend(go.transform, 0f);
        }

        /// <summary>Море под всем островом: закрывает щели там, где застройка обрезана.</summary>
        void BuildSea()
        {
            var m = NeonMaterials.I;
            if (m.water == null) return;
            Vector3 lo = _p[0], hi = _p[0];
            foreach (var p in _p) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            Vector3 c = (lo + hi) * 0.5f;
            float size = Mathf.Max(hi.x - lo.x, hi.z - lo.z) + 2400f;
            var mesh = Geo.Strip(-size / 2f, size / 2f, size, size / 40f, 40f, -26f);
            var go = Geo.Part(transform, "Sea", mesh, m.water, new Vector3(c.x, 0f, c.z - size / 2f), Quaternion.identity, Vector3.one, false);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Место на старте (0 — первое, слева впереди). x — вбок, z — вдоль (перед линией старта z меньше 0).</summary>
        public static Vector3 GridSlot(int slot)
        {
            int row = slot / 2;
            float x = (slot % 2 == 0 ? -1f : 1f) * 4.2f;
            return new Vector3(x, 0f, -8f - row * 10f - (slot % 2) * 3f);
        }

        // ------------------------------------------------------------------ дальние куски не рисуем

        void Update()
        {
            _cullTimer -= Time.unscaledDeltaTime;
            if (_cullTimer > 0f) return;
            _cullTimer = 0.25f;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            float far = Modes.Ring ? 1250f : 99999f;
            for (int i = 0; i < _chunks.Count; i++)
            {
                bool on = (_chunkCenter[i] - eye).sqrMagnitude < far * far;
                if (_chunks[i].activeSelf != on) _chunks[i].SetActive(on);
            }
        }
    }
}
