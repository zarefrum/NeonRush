using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeonRush
{
    /// <summary>Надпись из картинки digits.png: чёткая на любом расстоянии, в отличие от обычного 3D-текста.</summary>
    public class DigitText : MonoBehaviour
    {
        const string Glyphs = "0123456789.×-NR:";
        static readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        static readonly List<Vector2> uv = new List<Vector2>();
        static readonly List<int> t = new List<int>();
        Mesh _mesh;
        string _now;
        float _h;
        Material _mat;

        public static DigitText Create(Transform parent, Vector3 pos, float height, Material mat)
        {
            var go = new GameObject("Digits");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var d = go.AddComponent<DigitText>();
            d._h = height;
            d._mesh = new Mesh();
            d._mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = d._mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = d._mat = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return d;
        }

        public Color Color { set => _mat.SetColor("_BaseColor", value); }

        static float Advance(char c) => c == '.' || c == ':' ? 0.34f : c == '×' ? 0.62f : 0.66f;

        public void Put(string s)
        {
            if (s == _now) return;
            _now = s;
            // в клетке 256×320 высота цифры ~212 пикселей
            float cellH = _h * 320f / 212f, cellW = cellH * 0.8f, w = 0f;
            foreach (char c in s) w += Advance(c) * _h;
            // общие списки, чтобы каждый кадр не сорить в памяти
            v.Clear(); n.Clear(); uv.Clear(); t.Clear();
            float x = -w / 2f;
            foreach (char c in s)
            {
                float a = Advance(c) * _h, cx = x + a / 2f;
                x += a;
                int i = Glyphs.IndexOf(c);
                if (i < 0) continue;
                int k = v.Count;
                float u0 = (i % 4) / 4f, v1 = 1f - (i / 4) / 4f;
                v.Add(new Vector3(cx - cellW / 2f, -cellH / 2f, 0)); v.Add(new Vector3(cx + cellW / 2f, -cellH / 2f, 0));
                v.Add(new Vector3(cx + cellW / 2f, cellH / 2f, 0)); v.Add(new Vector3(cx - cellW / 2f, cellH / 2f, 0));
                for (int q = 0; q < 4; q++) n.Add(Vector3.back);
                uv.Add(new Vector2(u0, v1 - 0.25f)); uv.Add(new Vector2(u0 + 0.25f, v1 - 0.25f));
                uv.Add(new Vector2(u0 + 0.25f, v1)); uv.Add(new Vector2(u0, v1));
                t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2);
            }
            _mesh.Clear();
            _mesh.SetVertices(v);
            _mesh.SetNormals(n);
            _mesh.SetUVs(0, uv);
            _mesh.SetTriangles(t, 0);
            _mesh.RecalculateBounds();
        }

        void OnDestroy() => Destroy(_mesh);
    }

    /// <summary>
    /// Приборка в салоне. Классическая: тахометр и спидометр со стрелками, между ними передача.
    /// Гоночная: экран с огромной передачей и 12 лампочек оборотов сверху.
    /// </summary>
    public class GaugeCluster : MonoBehaviour
    {
        const float StartDeg = 135f, Sweep = 270f, MaxRpm = 9f, MaxKmh = 320f, R = 0.079f;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string[] Num = MakeNumbers(), Tenths = MakeTenths(), Times = MakeTimes();

        static string[] MakeTenths()
        {
            var a = new string[2000]; // 0.0 … 199.9
            for (int i = 0; i < a.Length; i++) a[i] = (i / 10f).ToString("0.0", Inv);
            return a;
        }

        static string[] MakeTimes()
        {
            var a = new string[100];
            for (int i = 0; i < a.Length; i++) a[i] = "×" + i;
            return a;
        }

        static string Tenth(float x) => Tenths[Mathf.Clamp(Mathf.RoundToInt(x * 10f), 0, Tenths.Length - 1)];

        static string[] MakeNumbers()
        {
            var a = new string[500];
            for (int i = 0; i < a.Length; i++) a[i] = i.ToString();
            return a;
        }

        readonly List<Material> _own = new List<Material>();
        bool _race;
        Transform _rpmNeedle, _kmhNeedle, _rpmShadow, _kmhShadow, _rpmBar;
        DigitText _gear, _speed, _rpm, _mult, _bomb;
        Renderer[] _leds, _nitro;
        Material _off, _green, _yellow, _red, _blue, _nitroOn, _nitroOff, _barMat, _nitroLamp, _hitLamp;
        GameObject _bombBox;
        float _vRpm, _vKmh, _rpmVel, _kmhVel, _sweepT = -1f;
        GameState _last;

        /// <summary>Что сейчас показывает стрелка спидометра (для проверки в тестах).</summary>
        public float ShownKmh => _vKmh;

        Material Own(Material src, Color c)
        {
            var m = new Material(src);
            m.SetColor("_BaseColor", c);
            _own.Add(m);
            return m;
        }

        void OnDestroy() { foreach (var m in _own) Destroy(m); }

        static GameObject Put(Transform p, string name, Mesh mesh, Material mat, Vector3 pos) =>
            Geo.Part(p, name, mesh, mat, pos, Quaternion.identity, Vector3.one, false);

        /// <param name="bombPos">куда поставить таймер бомбы (в координатах приборки)</param>
        public static GaugeCluster Create(Transform parent, Vector3 pos, Quaternion rot, bool race, Material body, Vector3 bombPos)
        {
            var go = new GameObject("Gauges");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var g = go.AddComponent<GaugeCluster>();
            g._race = race;
            g.Build(body, bombPos);
            return g;
        }

        void Build(Material body, Vector3 bombPos)
        {
            var m = NeonMaterials.I;
            var t = transform;
            bool day = Modes.Day;
            float lum = day ? 1.15f : 1f;
            _nitroOn = Own(m.gaugeSolid, new Color(0.3f, 0.75f, 1.7f));
            _nitroOff = Own(m.gaugeSolid, new Color(0.05f, 0.07f, 0.12f));
            _off = Own(m.gaugeSolid, new Color(0.045f, 0.045f, 0.055f));
            _nitroLamp = Own(m.gaugeIcons, Color.white);
            _hitLamp = Own(m.gaugeIcons, Color.white);

            if (_race) BuildRace(m, lum);
            else BuildClassic(m, body, day, lum);

            // таймер бомбы
            _bombBox = new GameObject("Bomb");
            _bombBox.transform.SetParent(t, false);
            _bombBox.transform.localPosition = bombPos;
            var bb = new MeshBatcher();
            bb.AddMesh(CockpitMesh.RoundBox(new Vector3(0.125f, 0.056f, 0.04f), 0.01f), new Vector3(0, 0, 0.021f), m.tyre);
            bb.AddMesh(CockpitMesh.RoundBox(new Vector3(0.108f, 0.041f, 0.004f), 0.0018f), new Vector3(0, 0, 0.0005f), _off);
            bb.Build(_bombBox.transform);
            var red = new Color(2.2f, 0.12f, 0.08f);
            _bomb = DigitText.Create(_bombBox.transform, new Vector3(0.014f, 0f, -0.003f), 0.026f, Own(m.gaugeDigits, red));
            Put(_bombBox.transform, "Icon", CockpitMesh.Quad(0.026f, 0.026f, Icon(2)), Own(m.gaugeIcons, red), new Vector3(-0.04f, 0f, -0.003f));
            _bombBox.SetActive(Modes.Current == GameMode.Bomb);
        }

        static Rect Icon(int i) => new Rect((i % 2) * 0.5f, i < 2 ? 0.5f : 0f, 0.5f, 0.5f);
        static readonly Rect Full = new Rect(0, 0, 1, 1);

        void BuildClassic(NeonMaterials m, Material body, bool day, float lum)
        {
            var t = transform;
            // ночью цифры подсвечены тёплым, днём просто белые
            var face = day ? new Color(lum, lum, lum) : new Color(1.35f, 0.98f, 0.62f);
            var b = new MeshBatcher();
            b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.4f, 0.19f, 0.05f), 0.022f), new Vector3(0, 0, 0.0295f), body);
            foreach (float x in new[] { -0.1f, 0.1f })
            {
                // глубокий колодец и металлическое кольцо
                b.AddMesh(CockpitMesh.Lathe(64, new Vector2(R - 0.001f, 0.0035f), new Vector2(R - 0.001f, -0.008f), new Vector2(R, -0.011f)), new Vector3(x, 0, 0), m.tyre);
                b.AddMesh(CockpitMesh.Lathe(64, new Vector2(R, -0.009f), new Vector2(R + 0.0015f, -0.0128f), new Vector2(R + 0.0035f, -0.014f),
                    new Vector2(R + 0.0055f, -0.0125f), new Vector2(R + 0.007f, -0.008f), new Vector2(R + 0.007f, 0.008f)), new Vector3(x, 0, 0), m.gaugeRing);
            }
            b.Build(t);

            _rpmNeedle = Dial(m, new Vector3(-0.1f, 0f, 0f), Own(m.gaugeTach, face), out _rpmShadow);
            _kmhNeedle = Dial(m, new Vector3(0.1f, 0f, 0f), Own(m.gaugeSpeed, face), out _kmhShadow);

            var dig = day ? new Color(1.05f, 1.08f, 1.12f) : new Color(1.4f, 1.02f, 0.66f);
            _speed = DigitText.Create(t, new Vector3(0.1f, -0.0205f, 0.0025f), 0.013f, Own(m.gaugeDigits, dig));
            _gear = DigitText.Create(t, new Vector3(0f, 0.062f, 0.0035f), 0.036f, Own(m.gaugeDigits, new Color(1.5f, 1.05f, 0.25f)));
            // между приборами внизу: заряд нитро столбиком и лампочки
            _nitro = new Renderer[6];
            for (int i = 0; i < _nitro.Length; i++)
                _nitro[i] = Put(t, "Nitro" + i, CockpitMesh.RoundBox(new Vector3(0.007f + i * 0.0012f, 0.0032f, 0.002f), 0.0009f), _nitroOff, new Vector3(0f, -0.084f + i * 0.0052f, 0.0035f)).GetComponent<Renderer>();
            Put(t, "NitroIcon", CockpitMesh.Quad(0.018f, 0.018f, Icon(0)), _nitroLamp, new Vector3(-0.0175f, -0.079f, 0.003f));
            Put(t, "HitIcon", CockpitMesh.Quad(0.017f, 0.017f, Icon(1)), _hitLamp, new Vector3(0.0185f, -0.079f, 0.003f));
        }

        Transform Dial(NeonMaterials m, Vector3 c, Material face, out Transform shadow)
        {
            var t = transform;
            Put(t, "Face", CockpitMesh.Disc(R), face, c + new Vector3(0, 0, 0.0035f));
            shadow = Put(t, "Shadow", CockpitMesh.Quad(0.016f, 0.086f, Full, 0.5f, 0.024f), m.needleShadow, c + new Vector3(0.0022f, -0.003f, 0.0028f)).transform;

            var needle = new GameObject("Needle").transform;
            needle.SetParent(t, false);
            needle.localPosition = c + new Vector3(0, 0, -0.0035f);
            var nm = Own(m.gaugeSolid, new Color(1.5f, 0.16f, 0.05f));
            var path = new List<Vector3> { new Vector3(0, -0.017f, 0), new Vector3(0, 0.02f, 0), new Vector3(0, 0.066f, 0.001f) };
            Put(needle, "Hand", CockpitMesh.Tube(path, new List<float> { 0.0023f, 0.0017f, 0.0007f }, 0.55f, Vector3.forward, 10), nm, Vector3.zero);
            Put(needle, "Cap", CockpitMesh.Lathe(32, new Vector2(0.0005f, -0.0052f), new Vector2(0.006f, -0.005f), new Vector2(0.0088f, -0.0035f), new Vector2(0.0095f, -0.0005f), new Vector2(0.0095f, 0.004f)), m.wheelLeather, Vector3.zero);
            Put(t, "Glass", CockpitMesh.Disc(R - 0.0005f), m.gaugeGlass, c + new Vector3(0, 0, -0.0105f));
            return needle;
        }

        const float SW = 0.316f, SH = 0.158f;

        /// <summary>Пиксель картинки race_screen.png (1024×512) → точка на экране.</summary>
        static Vector3 Px(float x, float y, float z) => new Vector3((x - 512f) / 1024f * SW, (256f - y) / 512f * SH, z);

        void BuildRace(NeonMaterials m, float lum)
        {
            var t = transform;
            var b = new MeshBatcher();
            b.AddMesh(CockpitMesh.RoundBox(new Vector3(SW + 0.034f, SH + 0.046f, 0.036f), 0.015f, 34f), new Vector3(0, 0.007f, 0.0195f), m.carbon);
            b.AddMesh(CockpitMesh.RoundBox(new Vector3(SW + 0.01f, SH + 0.01f, 0.006f), 0.0028f), new Vector3(0, 0, 0.0025f), m.tyre);
            foreach (int sx in new[] { -1, 1 })
                foreach (int sy in new[] { -1, 1 })
                    b.AddMesh(CockpitMesh.Lathe(12, new Vector2(0.0002f, -0.0025f), new Vector2(0.003f, -0.002f), new Vector2(0.0038f, 0.001f)), new Vector3(sx * (SW / 2f + 0.0095f), 0.007f + sy * (SH / 2f + 0.0155f), 0.001f), m.gaugeRing);
            b.Build(t);
            Put(t, "Screen", CockpitMesh.Quad(SW, SH, Full), Own(m.gaugeScreen, new Color(lum, lum, lum) * 1.3f), new Vector3(0, 0, -0.0012f));

            _green = Own(m.gaugeSolid, new Color(0.15f, 2.1f, 0.35f));
            _yellow = Own(m.gaugeSolid, new Color(2.2f, 1.5f, 0.12f));
            _red = Own(m.gaugeSolid, new Color(2.6f, 0.12f, 0.1f));
            _blue = Own(m.gaugeSolid, new Color(0.25f, 0.6f, 3.2f));
            _leds = new Renderer[12];
            var dome = CockpitMesh.Lathe(20, new Vector2(0.0002f, -0.004f), new Vector2(0.003f, -0.0034f), new Vector2(0.0052f, -0.0018f), new Vector2(0.006f, 0.001f));
            for (int i = 0; i < 12; i++)
                _leds[i] = Put(t, "Led" + i, dome, _off, new Vector3((i - 5.5f) * 0.0245f, SH / 2f + 0.0145f, 0f)).GetComponent<Renderer>();

            var white = new Color(1.15f, 1.22f, 1.3f);
            _gear = DigitText.Create(t, Px(512, 318, -0.002f), 0.074f, Own(m.gaugeDigits, new Color(1.6f, 1.2f, 0.2f)));
            _speed = DigitText.Create(t, Px(184, 212, -0.002f), 0.034f, Own(m.gaugeDigits, white));
            _rpm = DigitText.Create(t, Px(840, 212, -0.002f), 0.034f, Own(m.gaugeDigits, white));
            _mult = DigitText.Create(t, Px(840, 420, -0.002f), 0.034f, Own(m.gaugeDigits, new Color(1.5f, 0.45f, 1.2f)));
            _barMat = Own(m.gaugeSolid, Color.cyan);
            _rpmBar = Put(t, "RpmBar", CockpitMesh.Quad(952f / 1024f * SW, 42f / 512f * SH, Full, 0f), _barMat, Px(36, 48, -0.0018f)).transform;
            _nitro = new Renderer[8];
            for (int i = 0; i < _nitro.Length; i++)
            {
                float h = 46f + i * 6f;
                _nitro[i] = Put(t, "Nitro" + i, CockpitMesh.Quad(26f / 1024f * SW, h / 512f * SH, Full), _nitroOff, Px(56 + i * 36.5f, 472 - h / 2f, -0.0018f)).GetComponent<Renderer>();
            }
            Put(t, "NitroIcon", CockpitMesh.Quad(0.016f, 0.016f, Icon(0)), _nitroLamp, Px(60, 338, -0.002f));
            Put(t, "HitIcon", CockpitMesh.Quad(0.016f, 0.016f, Icon(1)), _hitLamp, Px(964, 128, -0.002f));
            Put(t, "Glass", CockpitMesh.Quad(SW, SH, Full), m.gaugeGlassScreen, new Vector3(0, 0, -0.0032f));
        }

        public void Tick(PlayerCarController p, GameState state, float dt)
        {
            // запуск: стрелки пробегают до упора и обратно
            if (state == GameState.Countdown && _last != GameState.Countdown) _sweepT = 0f;
            _last = state;
            float rpm = p.Rpm, kmh = p.SpeedKmh;
            bool sweeping = _sweepT >= 0f && _sweepT < 1.5f;
            if (sweeping)
            {
                _sweepT += dt;
                float k = _sweepT < 0.7f ? Mathf.SmoothStep(0f, 1f, _sweepT / 0.65f) : Mathf.SmoothStep(1f, 0f, (_sweepT - 0.75f) / 0.65f);
                rpm = Mathf.Max(rpm, k * MaxRpm);
                kmh = Mathf.Max(kmh, k * MaxKmh);
            }
            // у стрелок есть масса: чуть запаздывают и мягко встают на место
            _vRpm = Mathf.SmoothDamp(_vRpm, Mathf.Min(rpm, MaxRpm), ref _rpmVel, 0.05f, 200f, dt);
            _vKmh = Mathf.SmoothDamp(_vKmh, Mathf.Min(kmh, MaxKmh), ref _kmhVel, 0.03f, 4000f, dt);

            _speed.Put(Num[Mathf.Clamp(Mathf.RoundToInt(p.SpeedKmh), 0, Num.Length - 1)]);
            _gear.Put(p.SpeedKmh < 0.5f ? "N" : Num[p.Gear]);

            bool ready = p.Nitro >= 0.15f;
            float blink = Mathf.Repeat(Time.unscaledTime * 5f, 1f);
            for (int i = 0; i < _nitro.Length; i++) _nitro[i].sharedMaterial = p.Nitro * _nitro.Length > i + 0.35f ? _nitroOn : _nitroOff;
            var blue = new Color(0.3f, 0.75f, 1.9f);
            _nitroLamp.SetColor("_BaseColor", p.NitroActive ? (blink < 0.5f ? new Color(1.6f, 2f, 3f) : blue) : ready || sweeping ? blue : new Color(0.1f, 0.11f, 0.14f));
            bool hit = Time.time - p.LastHit < 1.2f && blink < 0.6f;
            _hitLamp.SetColor("_BaseColor", hit || sweeping ? new Color(2.4f, 0.5f, 0.05f) : new Color(0.1f, 0.1f, 0.11f));

            if (_race)
            {
                _rpm.Put(Tenth(_vRpm));
                _mult.Put(Times[Mathf.Clamp(ScoreManager.I != null ? ScoreManager.I.Multiplier : 1, 0, 99)]);
                _rpmBar.localScale = new Vector3(Mathf.Clamp01(_vRpm / MaxRpm), 1f, 1f);
                _barMat.SetColor("_BaseColor", _vRpm > 7.5f ? new Color(2f, 0.15f, 0.1f) : _vRpm > 6.2f ? new Color(1.6f, 1.1f, 0.15f) : new Color(0.2f, 1.1f, 1.4f));
                bool shift = _vRpm > 8f && !sweeping;
                int lit = Mathf.FloorToInt(Mathf.InverseLerp(sweeping ? 0f : 3.8f, 8f, _vRpm) * 12.01f);
                for (int i = 0; i < 12; i++)
                    _leds[i].sharedMaterial = shift ? (Mathf.Repeat(Time.unscaledTime * 12f, 1f) < 0.5f ? _blue : _off)
                        : i >= lit ? _off : i < 5 ? _green : i < 9 ? _yellow : _red;
            }
            else
            {
                float a = StartDeg - Sweep * _vRpm / MaxRpm, s = StartDeg - Sweep * _vKmh / MaxKmh;
                _rpmNeedle.localRotation = _rpmShadow.localRotation = Quaternion.Euler(0, 0, a);
                _kmhNeedle.localRotation = _kmhShadow.localRotation = Quaternion.Euler(0, 0, s);
            }

            if (_bombBox.activeSelf && BombTimer.I != null)
            {
                float left = Mathf.Max(0f, BombTimer.I.TimeLeft);
                _bomb.Put(Tenth(left));
                bool dim = left < 10f && Mathf.Repeat(Time.unscaledTime * (left < 5f ? 5f : 2.5f), 1f) < 0.4f;
                _bomb.Color = dim ? new Color(0.3f, 0.02f, 0.02f) : new Color(2.2f, 0.12f, 0.08f);
            }
        }
    }
}
