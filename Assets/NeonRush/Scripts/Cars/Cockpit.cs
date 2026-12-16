using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Вид из салона. Изнутри модель машины прячется, остаётся только её настоящий капот,
    /// а торпедо, двери, стойки, руль, приборы, зеркала и руки собираются здесь. Поэтому нигде не торчит чужой кузов.
    /// Все размеры считаются от глаз водителя (_eye).
    /// </summary>
    public class Cockpit : MonoBehaviour
    {
        enum WheelType { Race, Retro, Road }

        struct Style
        {
            public Color top, lower, accent, stitch, cage;
        }

        static readonly Style[] Styles =
        {
            // чёрный с красным
            new Style { top = new Color(0.15f, 0.15f, 0.165f), lower = new Color(0.12f, 0.12f, 0.13f), accent = new Color(0.5f, 0.035f, 0.045f), stitch = new Color(0.95f, 0.1f, 0.1f), cage = new Color(0.62f, 0.63f, 0.66f) },
            // серый с синим
            new Style { top = new Color(0.27f, 0.29f, 0.33f), lower = new Color(0.17f, 0.18f, 0.21f), accent = new Color(0.05f, 0.17f, 0.52f), stitch = new Color(0.35f, 0.65f, 1f), cage = new Color(0.5f, 0.52f, 0.56f) },
            // бежевый
            new Style { top = new Color(0.23f, 0.17f, 0.135f), lower = new Color(0.5f, 0.4f, 0.29f), accent = new Color(0.6f, 0.48f, 0.34f), stitch = new Color(1f, 0.88f, 0.68f), cage = new Color(0.3f, 0.3f, 0.32f) },
        };

        static readonly string[] GearNames = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        const float WheelLock = 110f; // градусов в каждую сторону
        static readonly Vector3 WheelPos = new Vector3(0f, -0.252f, 0.36f), GaugePos = new Vector3(0f, -0.25f, 0.582f);

        /// <summary>Подгонка посадки без пересборки игры: -cockpit "x,y,z" (для тестов).</summary>
        static float[] _override;

        CarVisual _vis;
        Vector3 _eye;
        float _hw;              // половина ширины салона
        bool _raceCar;
        WheelType _type;
        Style _style;
        GameObject _interior;
        Transform _wheel, _charm;
        Transform[] _paddles = new Transform[2];
        DigitText _hubGear;
        GaugeCluster _gauges;
        DriverHands _hands;
        RearView _mirrors;
        Light _sweep;
        readonly List<Material> _own = new List<Material>();
        readonly List<Renderer> _model = new List<Renderer>();
        bool _visible, _hoodDone;
        float _hoodFrom; // у кого капот начинается дальше обычного: на сколько метров
        Vector2 _swing, _swingVel;
        float _lastSpeed;

        public Vector3 EyeWorld => _vis.body.TransformPoint(_eye);
        public Quaternion BodyRotation => _vis.body.rotation;
        public GaugeCluster Gauges => _gauges;

        public static Cockpit Create(CarVisual vis, string id)
        {
            var c = vis.gameObject.AddComponent<Cockpit>();
            c._vis = vis;
            var s = vis.size;
            c._hw = s.width * 0.45f;
            switch (id)
            {
                case "SkylineGT500":
                    c._eye = new Vector3(0.36f, 1.06f, -0.25f);
                    c._raceCar = true;
                    c._type = WheelType.Retro;
                    c._style = Styles[0];
                    break;
                case "HSV010GT":
                    c._eye = new Vector3(0.36f, 1.1f, -0.15f);
                    c._raceCar = true;
                    c._type = WheelType.Race;
                    c._style = Styles[1];
                    break;
                case "RX7FD": c.Seat(0.34f, 1.08f, -0.2f, WheelType.Road, 0); break;
                case "RX7FC": c.Seat(0.34f, 1.09f, -0.2f, WheelType.Road, 1); break;
                case "SkylineR34": c.Seat(0.36f, 1.18f, -0.2f, WheelType.Road, 1); c._hoodFrom = 0.26f; break;
                case "NSX": c.Seat(0.36f, 1.02f, 0.05f, WheelType.Road, 0); break;
                case "Z350": c.Seat(0.36f, 1.18f, -0.2f, WheelType.Road, 1); c._hoodFrom = 0.04f; break;
                case "AE86": c.Seat(0.34f, 1.1f, -0.1f, WheelType.Retro, 2); break;
                case "SilviaS15": c.Seat(0.36f, 0.98f, -0.2f, WheelType.Race, 0, true); break;
                case "ImprezaSTi": c.Seat(0.36f, 1.2f, -0.1f, WheelType.Road, 1); break;
                case "DeltaEvo": c.Seat(-0.34f, 1.12f, -0.1f, WheelType.Retro, 0); break;
                case "TealCoupe": c.Seat(-0.36f, 0.94f, -0.15f, WheelType.Race, 1, true); break;
                default:
                    bool van = id == "postvan" || id == "ambulance" || id == "minivanbody" || id == "school_bus";
                    c._eye = new Vector3(-s.width * 0.18f, s.height * 0.78f, van ? s.length * 0.5f - 1.9f : s.length * 0.02f);
                    c._type = WheelType.Road;
                    int k = 0;
                    foreach (char ch in id) k += ch;
                    c._style = Styles[k % Styles.Length];
                    break;
            }
            if (_override == null)
            {
                _override = new float[0];
                var args = System.Environment.GetCommandLineArgs();
                int i = System.Array.IndexOf(args, "-cockpit");
                if (i >= 0 && i + 1 < args.Length)
                    _override = System.Array.ConvertAll(args[i + 1].Split(','), v => float.Parse(v, CultureInfo.InvariantCulture));
            }
            if (_override.Length >= 3) c._eye = new Vector3(_override[0], _override[1], _override[2]);
            c.Build();
            c.Show(false);
            return c;
        }

        void Seat(float x, float y, float z, WheelType type, int style, bool race = false)
        {
            _eye = new Vector3(x, y, z);
            _type = type;
            _style = Styles[style];
            _raceCar = race;
            _hw = Mathf.Min(_hw, 0.86f); // обвесы и зеркала шире салона
        }

        Material Tint(Material src, Color col)
        {
            var m = new Material(src) { name = src.name + "_tint" + _own.Count };
            m.SetColor("_BaseColor", col);
            _own.Add(m);
            return m;
        }

        void OnDestroy()
        {
            foreach (var m in _own) Destroy(m);
        }

        // ------------------------------------------------------------------
        void Build()
        {
            var m = NeonMaterials.I;
            foreach (var r in _vis.GetComponentsInChildren<Renderer>(true))
                if (r.name != "Indicator" && r.name != "Flame") _model.Add(r);

            _interior = new GameObject("Cockpit");
            var t = _interior.transform;
            t.SetParent(_vis.body, false);
            t.localPosition = new Vector3(0f, _eye.y, _eye.z); // дальше всё считаем от глаз; x — от середины машины

            var top = Tint(m.dashLeather, _style.top);
            var lower = Tint(m.dashLeather, _style.lower);
            var accent = Tint(m.dashSuede, _style.accent);
            var liner = Tint(m.dashSuede, _style.top * 0.75f);
            var stitch = Tint(m.stitch, _style.stitch);
            var cage = Tint(m.dashSuede, _style.cage);

            var b = new MeshBatcher();
            Dash(b, m, top, lower, accent, stitch);
            Shell(b, m, top, lower, accent, liner, stitch, cage);
            Console_(b, m, top, lower, accent);
            b.Build(t);

            // приборка
            float ex = _eye.x, toCenter = -Mathf.Sign(ex);
            _gauges = GaugeCluster.Create(t, new Vector3(ex, 0f, 0f) + GaugePos, Quaternion.Euler(19f, 0f, 0f), _raceCar && _type == WheelType.Race, top,
                new Vector3(toCenter * 0.315f, 0.035f, 0f));

            if (_type == WheelType.Race) // экран чуть меньше и ниже, чтобы обод не закрывал лампочки
            {
                _gauges.transform.localScale = Vector3.one * 0.93f;
                _gauges.transform.localPosition += new Vector3(0f, -0.007f, 0f);
            }

            // руль
            var tilt = new GameObject("WheelTilt").transform;
            tilt.SetParent(t, false);
            tilt.localPosition = new Vector3(ex, 0f, 0f) + WheelPos;
            tilt.localRotation = Quaternion.Euler(18f, 0f, 0f);
            _wheel = new GameObject("SteeringWheel").transform;
            _wheel.SetParent(tilt, false);
            BuildWheel(m);

            var glove = Tint(m.dashSuede, new Color(0.46f, 0.47f, 0.5f)); // светлые, чтобы руки читались на тёмном салоне
            var suit = Tint(m.dashSuede, _raceCar ? new Color(0.27f, 0.29f, 0.35f) : new Color(0.2f, 0.23f, 0.3f));
            _hands = DriverHands.Create(tilt, WheelPos, glove, accent, suit);

            Mirrors(t, m, top);
            Charm(t, m);
            Lights(t);
        }

        // ------------------------------------------------------------------
        // Торпедо
        // ------------------------------------------------------------------

        /// <summary>Торпедо обнимает водителя: к дверям подаётся назад и чуть вверх.</summary>
        Vector2 Bend(float x)
        {
            float k = Mathf.Abs(x) / (_hw + 0.03f);
            return new Vector2(-0.1f * k * k * k * k, 0.012f * k * k);
        }

        void Dash(MeshBatcher b, NeonMaterials m, Material top, Material lower, Material accent, Material stitch)
        {
            float w = _hw + 0.05f;
            // верхняя подушка
            b.AddMesh(CockpitMesh.Sweep(new[]
            {
                new Vector2(1.16f, -0.318f), new Vector2(0.98f, -0.296f), new Vector2(0.8f, -0.28f), new Vector2(0.68f, -0.278f),
                new Vector2(0.618f, -0.292f), new Vector2(0.597f, -0.318f), new Vector2(0.603f, -0.346f), new Vector2(0.63f, -0.362f),
            }, -w, w, 44, Bend, 7f), Vector3.zero, top);
            // утопленная вставка из карбона
            b.AddMesh(CockpitMesh.Sweep(new[] { new Vector2(0.64f, -0.352f), new Vector2(0.618f, -0.372f), new Vector2(0.614f, -0.41f), new Vector2(0.622f, -0.45f), new Vector2(0.645f, -0.462f) },
                -w, w, 44, Bend, 26f), Vector3.zero, m.carbon);
            // нижняя часть до колен
            b.AddMesh(CockpitMesh.Sweep(new[]
            {
                new Vector2(0.65f, -0.448f), new Vector2(0.6f, -0.458f), new Vector2(0.588f, -0.49f), new Vector2(0.61f, -0.55f),
                new Vector2(0.67f, -0.64f), new Vector2(0.73f, -0.74f), new Vector2(0.78f, -1.0f),
            }, -w, w, 44, Bend, 7f), Vector3.zero, lower);

            // двойная строчка по кромке и цветной кант
            void Along(float z, float y, float r, Material mat, float uv)
            {
                var p = new List<Vector3>();
                var rad = new List<float>();
                for (int i = 0; i <= 44; i++)
                {
                    float x = Mathf.Lerp(-w, w, i / 44f);
                    var q = Bend(x);
                    p.Add(new Vector3(x, y + q.y, z + q.x));
                    rad.Add(r);
                }
                b.AddMesh(CockpitMesh.Tube(p, rad, 1f, null, 6, uv, false), Vector3.zero, mat);
            }
            Along(0.6255f, -0.2868f, 0.0016f, stitch, 120f);
            Along(0.6385f, -0.2826f, 0.0016f, stitch, 120f);
            Along(0.6025f, -0.4575f, 0.0035f, accent, 10f);

            // решётка обдува стекла
            for (int i = -9; i <= 9; i++)
                b.Box(new Vector3(i * 0.075f, -0.288f, 0.92f), new Vector3(0.055f, 0.006f, 0.02f), Quaternion.Euler(6f, 0, 0), m.tyre);

            // круглые дефлекторы
            float ex = _eye.x;
            foreach (float x in new[] { -0.075f, 0.075f, -_hw + 0.11f, _hw - 0.11f })
            {
                if (Mathf.Abs(x - ex) < 0.2f) continue; // там приборка
                var q = Bend(x);
                var c = new Vector3(x, -0.408f + q.y, 0.606f + q.x);
                b.AddMesh(CockpitMesh.Lathe(40, new Vector2(0.032f, 0.012f), new Vector2(0.033f, -0.002f), new Vector2(0.0365f, -0.007f), new Vector2(0.041f, -0.004f), new Vector2(0.042f, 0.012f)), c, m.gaugeRing);
                b.AddMesh(CockpitMesh.Disc(0.033f, 32), c + Vector3.forward * 0.009f, m.tyre);
                for (int k = -2; k <= 2; k++)
                    b.Box(c + new Vector3(0f, k * 0.0115f, 0.002f), new Vector3(2f * Mathf.Sqrt(0.032f * 0.032f - k * k * 0.0115f * 0.0115f), 0.0025f, 0.012f), Quaternion.Euler(22f, 0, 0), m.wheelLeather);
                b.AddMesh(CockpitMesh.Lathe(16, new Vector2(0.0002f, -0.008f), new Vector2(0.006f, -0.007f), new Vector2(0.008f, 0f)), c, m.gaugeRing);
            }

            // козырёк над приборами
            var lip = new List<Vector3>();
            var back = new List<Vector3>();
            for (int i = 0; i <= 28; i++)
            {
                float a = Mathf.Lerp(192f, -12f, i / 28f) * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                // сплюснутая дуга: широкая и низкая
                float x = Mathf.Sign(cs) * Mathf.Pow(Mathf.Abs(cs), 0.55f) * 0.232f, y = -0.262f + Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 0.7f) * 0.142f;
                lip.Add(new Vector3(ex + x, y + 0.006f, 0.515f + 0.02f * Mathf.Abs(x) / 0.232f));
                back.Add(new Vector3(ex + x * 0.97f, y - 0.018f, 0.86f));
            }
            var mid = new Vector3(ex, -0.262f, 0f);
            b.AddMesh(CockpitMesh.Bridge(lip, back, mid, false, 7f), Vector3.zero, top);
            b.AddMesh(CockpitMesh.Bridge(lip, back, mid, true, 7f), Vector3.zero, m.tyre);
            var lr = new List<float>();
            for (int i = 0; i < lip.Count; i++) lr.Add(0.0065f);
            b.AddMesh(CockpitMesh.Tube(lip, lr, 1f, null, 10, 30f), Vector3.zero, top);
            var seam = new List<Vector3>();
            foreach (var p in lip) seam.Add(p + (p - mid).normalized * 0.0045f + Vector3.forward * 0.016f);
            for (int i = 0; i < lr.Count; i++) lr[i] = 0.0014f;
            b.AddMesh(CockpitMesh.Tube(seam, lr, 1f, null, 6, 120f), Vector3.zero, stitch);
        }

        // ------------------------------------------------------------------
        // Двери, стойки, крыша, пол
        // ------------------------------------------------------------------
        void Shell(MeshBatcher b, NeonMaterials m, Material top, Material lower, Material accent, Material liner, Material stitch, Material cage)
        {
            float floor = Mathf.Max(-1.0f, 0.14f - _eye.y);
            b.Box(new Vector3(0, floor, 0.1f), new Vector3(_hw * 2.1f, 0.04f, 2.2f), liner);              // пол
            b.Box(new Vector3(0, -0.62f, 1.02f), new Vector3(_hw * 2.2f, 0.68f, 0.06f), m.tyre);           // моторный щит
            b.Box(new Vector3(0, -0.43f, 1.2f), new Vector3(_hw * 2f, 0.06f, 0.36f), Quaternion.Euler(8f, 0, 0), m.tyre); // жабо под стеклом
            b.Box(new Vector3(0, -0.45f, -0.75f), new Vector3(_hw * 2.1f, 1.2f, 0.05f), liner);           // задняя стенка

            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * _hw;
                // верх двери — мягкий валик под локоть
                b.AddMesh(CockpitMesh.Tube(0.042f, 8f, 5, new Vector3(x + s * 0.035f, -0.285f, 1.1f), new Vector3(x + s * 0.03f, -0.3f, 0.6f), new Vector3(x + s * 0.03f, -0.312f, 0.1f), new Vector3(x + s * 0.035f, -0.3f, -0.8f)), Vector3.zero, top);
                b.AddMesh(CockpitMesh.Tube(0.0015f, 120f, 5, new Vector3(x - s * 0.011f, -0.292f, 0.6f), new Vector3(x - s * 0.0115f, -0.305f, 0.1f), new Vector3(x - s * 0.007f, -0.293f, -0.8f)), Vector3.zero, stitch);
                // обивка, замшевая вставка, подлокотник, карман
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.08f, 0.78f, 1.95f), 0.03f), new Vector3(x + s * 0.04f, -0.7f, 0.12f), lower);
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.03f, 0.17f, 0.98f), 0.013f), new Vector3(x - s * 0.002f, -0.455f, 0.06f), accent);
                b.AddMesh(CockpitMesh.Tube(0.0015f, 120f, 1, new Vector3(x - s * 0.0185f, -0.385f, 0.5f), new Vector3(x - s * 0.0185f, -0.385f, -0.4f)), Vector3.zero, stitch);
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.085f, 0.05f, 0.62f), 0.022f), new Vector3(x - s * 0.015f, -0.58f, 0.02f), top);
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.05f, 0.14f, 0.6f), 0.02f), new Vector3(x - s * 0.012f, -0.86f, 0.12f), top);
                // ручка
                b.AddMesh(CockpitMesh.Tube(0.009f, 10f, 6, new Vector3(x - s * 0.01f, -0.455f, 0.42f), new Vector3(x - s * 0.045f, -0.45f, 0.39f), new Vector3(x - s * 0.047f, -0.45f, 0.27f), new Vector3(x - s * 0.01f, -0.455f, 0.24f)), Vector3.zero, m.gaugeRing);

                // стойка лобового стекла переходит в рейку крыши
                var p = new List<Vector3>
                {
                    new Vector3(x + s * 0.045f, -0.3f, 1.12f), new Vector3(x + s * 0.005f, -0.1f, 0.83f), new Vector3(x - s * 0.06f, 0.11f, 0.55f),
                    new Vector3(x - s * 0.115f, 0.225f, 0.33f), new Vector3(x - s * 0.135f, 0.27f, 0.05f), new Vector3(x - s * 0.135f, 0.265f, -0.75f),
                };
                var r = new List<float> { 0.04f, 0.036f, 0.034f, 0.036f, 0.04f, 0.04f };
                CockpitMesh.Smooth(ref p, ref r, 6);
                b.AddMesh(CockpitMesh.Tube(p, r, 1f, null, 14, 8f), Vector3.zero, liner);
                // средняя стойка
                b.AddMesh(CockpitMesh.Tube(0.055f, 8f, 4, new Vector3(x + s * 0.03f, -0.3f, -0.42f), new Vector3(x - s * 0.03f, 0f, -0.45f), new Vector3(x - s * 0.135f, 0.27f, -0.5f)), Vector3.zero, liner);

                if (_raceCar)
                {
                    // каркас безопасности
                    b.AddMesh(CockpitMesh.Tube(0.019f, 4f, 6, new Vector3(x - s * 0.035f, -0.95f, 0.72f), new Vector3(x - s * 0.045f, -0.42f, 0.8f), new Vector3(x - s * 0.06f, -0.1f, 0.72f), new Vector3(x - s * 0.115f, 0.1f, 0.47f), new Vector3(x - s * 0.165f, 0.2f, 0.25f), new Vector3(x - s * 0.18f, 0.225f, -0.5f)), Vector3.zero, cage);
                    b.AddMesh(CockpitMesh.Tube(0.019f, 4f, 1, new Vector3(x - s * 0.05f, -0.62f, 0.76f), new Vector3(x - s * 0.05f, -0.66f, -0.6f)), Vector3.zero, cage);
                }
            }

            // потолок и валик над лобовым стеклом
            b.AddMesh(CockpitMesh.RoundBox(new Vector3(_hw * 2f - 0.16f, 0.05f, 1.25f), 0.02f), new Vector3(0, 0.3f, -0.18f), liner);
            float hx = _hw - 0.115f;
            b.AddMesh(CockpitMesh.Tube(0.033f, 8f, 5, new Vector3(-hx, 0.232f, 0.33f), new Vector3(-hx * 0.5f, 0.246f, 0.42f), new Vector3(0f, 0.25f, 0.45f), new Vector3(hx * 0.5f, 0.246f, 0.42f), new Vector3(hx, 0.232f, 0.33f)), Vector3.zero, liner);

            // пассажирское сиденье: видны подушка и край спинки
            float px = -_eye.x;
            b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.5f, 0.16f, 0.52f), 0.06f), new Vector3(px, -0.74f, 0.06f), lower);
            b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.3f, 0.165f, 0.48f), 0.04f), new Vector3(px, -0.735f, 0.07f), accent);
            foreach (int s in new[] { -1, 1 })
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.09f, 0.17f, 0.5f), 0.04f), new Vector3(px + s * 0.225f, -0.69f, 0.06f), lower);
        }

        // ------------------------------------------------------------------
        // Центральная консоль, тумблеры, рычаг
        // ------------------------------------------------------------------
        void Console_(MeshBatcher b, NeonMaterials m, Material top, Material lower, Material accent)
        {
            var slope = Quaternion.Euler(-24f, 0f, 0f);
            b.Add(CockpitMesh.RoundBox(new Vector3(0.27f, 0.3f, 0.12f), 0.025f), Matrix4x4.TRS(new Vector3(0, -0.565f, 0.585f), slope, Vector3.one), top);
            b.Add(CockpitMesh.RoundBox(new Vector3(0.235f, 0.235f, 0.02f), 0.008f, 30f), Matrix4x4.TRS(new Vector3(0, -0.565f, 0.585f) + slope * new Vector3(0, 0.01f, -0.056f), slope, Vector3.one), m.carbon);
            b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.2f, 0.2f, 1.1f), 0.05f), new Vector3(0, -0.82f, 0.05f), lower);

            Vector3 On(float x, float y, float z) => new Vector3(0, -0.565f, 0.585f) + slope * new Vector3(x, y, z);
            var face = slope;
            // ряд тумблеров с защитными дужками
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * 0.042f;
                b.Add(CockpitMesh.Lathe(16, new Vector2(0.0002f, -0.003f), new Vector2(0.0085f, -0.002f), new Vector2(0.0095f, 0.003f)), Matrix4x4.TRS(On(x, 0.07f, -0.066f), face, Vector3.one), m.gaugeRing);
                b.Add(CockpitMesh.Tube(0.0032f, 10f, 1, Vector3.zero, new Vector3(0f, i == 1 ? -0.008f : 0.008f, -0.022f)), Matrix4x4.TRS(On(x, 0.07f, -0.067f), face, Vector3.one), m.steel);
                b.Add(CockpitMesh.Disc(0.0035f, 12), Matrix4x4.TRS(On(x, 0.047f, -0.0672f), face, Vector3.one), i == 1 ? m.neonOrange : i == 4 ? m.neonCyan : m.tyre);
            }
            // три крутилки
            for (int i = 0; i < 3; i++)
            {
                b.Add(CockpitMesh.Lathe(28, new Vector2(0.0002f, -0.02f), new Vector2(0.015f, -0.02f), new Vector2(0.0175f, -0.0175f), new Vector2(0.019f, 0.002f)), Matrix4x4.TRS(On((i - 1) * 0.07f, -0.005f, -0.066f), face, Vector3.one), m.wheelLeather);
                b.Add(CockpitMesh.RoundBox(new Vector3(0.0025f, 0.013f, 0.002f), 0.0008f), Matrix4x4.TRS(On((i - 1) * 0.07f, 0.002f, -0.0865f), face, Vector3.one), accent);
            }
            // кнопка запуска
            b.Add(CockpitMesh.Lathe(28, new Vector2(0.0002f, -0.007f), new Vector2(0.015f, -0.0065f), new Vector2(0.017f, 0f)), Matrix4x4.TRS(On(0f, -0.07f, -0.066f), face, Vector3.one), m.carPaints[4]);
            b.Add(CockpitMesh.Lathe(28, new Vector2(0.017f, -0.001f), new Vector2(0.019f, -0.006f), new Vector2(0.022f, -0.004f), new Vector2(0.023f, 0.002f)), Matrix4x4.TRS(On(0f, -0.07f, -0.066f), face, Vector3.one), m.gaugeRing);

            // рычаг ручника
            float side = Mathf.Sign(_eye.x) * 0.05f;
            b.AddMesh(CockpitMesh.Tube(0.009f, 10f, 5, new Vector3(side, -0.72f, 0.36f), new Vector3(side, -0.6f, 0.35f), new Vector3(side, -0.5f, 0.32f)), Vector3.zero, m.steel);
            b.AddMesh(CockpitMesh.Tube(0.0165f, 22f, 4, new Vector3(side, -0.53f, 0.33f), new Vector3(side, -0.43f, 0.297f)), Vector3.zero, m.wheelGrip);
            b.AddMesh(CockpitMesh.Lathe(20, new Vector2(0.018f, -0.01f), new Vector2(0.03f, 0f), new Vector2(0.05f, 0.02f)), new Vector3(side, -0.72f, 0.36f), top);
        }

        // ------------------------------------------------------------------
        // Руль
        // ------------------------------------------------------------------
        void BuildWheel(NeonMaterials m)
        {
            var leather = _type == WheelType.Retro ? Tint(m.dashSuede, new Color(0.1f, 0.1f, 0.11f)) : m.wheelLeather;
            var grip = _type == WheelType.Retro ? leather : m.wheelGrip;
            var red = m.carPaints[4];
            var b = new MeshBatcher();
            const float R = 0.168f;
            bool flat = _type == WheelType.Race;

            Vector3 Rim(float deg)
            {
                float a = deg * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R, 0f);
                if (flat && p.y < -0.118f) p.y = -0.118f + (p.y + 0.118f) * 0.22f; // низ плавно срезан
                return p;
            }
            void Arc(float a0, float a1, float r, Material mat, int seg)
            {
                var path = new List<Vector3>();
                var rad = new List<float>();
                for (int i = 0; i <= seg; i++) { path.Add(Rim(Mathf.Lerp(a0, a1, i / (float)seg))); rad.Add(r); }
                b.AddMesh(CockpitMesh.Tube(path, rad, 1f, Vector3.forward), Vector3.zero, mat);
            }
            Arc(42f, 138f, 0.0148f, leather, 26);
            Arc(212f, 328f, 0.0148f, leather, 30);
            foreach (float c in new[] { 0f, 180f })
            {
                var path = new List<Vector3>();
                var rad = new List<float>();
                for (int i = 0; i <= 22; i++)
                {
                    float k = i / 22f;
                    path.Add(Rim(c == 0f ? Mathf.Lerp(-34f, 44f, k) : Mathf.Lerp(136f, 214f, k)));
                    rad.Add(flat ? 0.0165f + 0.0018f * Mathf.Sin(k * Mathf.PI * 4f + 0.6f) : 0.0156f);
                }
                b.AddMesh(CockpitMesh.Tube(path, rad, 1f, Vector3.forward), Vector3.zero, grip);
            }
            var seamMat = _type == WheelType.Road ? m.steel : red;
            foreach (float a in new[] { 43f, 137f, 213f, 327f }) Arc(a - 0.9f, a + 0.9f, 0.0178f, seamMat, 2);
            if (_type != WheelType.Road) Arc(86f, 94f, 0.0157f, red, 4); // метка «прямо»

            void Spoke(Vector3 from, Vector3 to, float r0, float r1, Material mat, float fl = 0.32f)
            {
                var path = new List<Vector3>();
                var rad = new List<float>();
                for (int i = 0; i <= 8; i++)
                {
                    float k = i / 8f;
                    var p = Vector3.Lerp(from, to, k);
                    p.z = Mathf.Lerp(from.z, to.z, k * k);
                    path.Add(p);
                    rad.Add(Mathf.Lerp(r0, r1, Mathf.Sqrt(k)));
                }
                b.AddMesh(CockpitMesh.Tube(path, rad, fl, Vector3.forward), Vector3.zero, mat);
            }

            if (_type == WheelType.Race)
            {
                foreach (int s in new[] { -1, 1 })
                {
                    Spoke(new Vector3(s * 0.035f, -0.002f, 0.018f), new Vector3(s * 0.158f, 0.004f, 0f), 0.028f, 0.014f, m.carbon);
                    Spoke(new Vector3(s * 0.016f, -0.03f, 0.018f), new Vector3(s * 0.034f, -0.122f, 0f), 0.013f, 0.008f, m.carbon);
                    var cols = new[] { red, m.carPaints[5], m.carPaints[6], m.carPaints[3] };
                    for (int k = 0; k < 4; k++)
                    {
                        var c = new Vector3(s * (0.066f + (k % 2) * 0.023f), 0.0095f - (k / 2) * 0.023f, 0.0035f - (k % 2) * 0.002f);
                        b.AddMesh(CockpitMesh.Lathe(20, new Vector2(0.0002f, -0.0062f), new Vector2(0.0052f, -0.0056f), new Vector2(0.0062f, -0.003f), new Vector2(0.0066f, 0.004f)), c, cols[(k + (s < 0 ? 0 : 2)) % 4]);
                        b.AddMesh(CockpitMesh.Lathe(20, new Vector2(0.0066f, 0.003f), new Vector2(0.0075f, -0.0022f), new Vector2(0.0088f, -0.001f), new Vector2(0.0092f, 0.004f)), c, m.tyre);
                    }
                }
                // ступица с экраном: показывает передачу
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.094f, 0.066f, 0.03f), 0.012f, 34f), new Vector3(0, 0, 0.014f), m.carbon);
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.068f, 0.044f, 0.006f), 0.0028f), new Vector3(0, 0f, -0.0015f), m.tyre);
                _hubGear = DigitText.Create(_wheel, new Vector3(0f, 0f, -0.0052f), 0.03f, Tint(m.gaugeDigits, new Color(0.35f, 1.3f, 1.6f)));
            }
            else if (_type == WheelType.Retro)
            {
                // три алюминиевые спицы с отверстиями, глубокий вылет, как в гонках 90-х
                foreach (float a in new[] { 0f, 180f, 270f })
                {
                    var d = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0f);
                    Spoke(d * 0.03f + Vector3.forward * 0.045f, d * 0.158f, 0.021f, 0.0165f, m.gaugeRing, 0.16f);
                    for (int k = 0; k < 3; k++)
                    {
                        float q = 0.066f + k * 0.028f, u = (q - 0.03f) / 0.128f;
                        b.AddMesh(CockpitMesh.Lathe(18, new Vector2(0.0002f, -0.0002f), new Vector2(0.0078f - k * 0.0012f, 0f)), d * q + Vector3.forward * (Mathf.Lerp(0.045f, 0f, u * u) - 0.0036f), m.tyre);
                    }
                }
                b.AddMesh(CockpitMesh.Lathe(36, new Vector2(0.0002f, 0.026f), new Vector2(0.018f, 0.027f), new Vector2(0.024f, 0.031f), new Vector2(0.026f, 0.04f)), Vector3.zero, m.carPaints[5]);
                b.AddMesh(CockpitMesh.Lathe(36, new Vector2(0.026f, 0.036f), new Vector2(0.029f, 0.029f), new Vector2(0.041f, 0.032f), new Vector2(0.043f, 0.05f)), Vector3.zero, m.tyre);
                for (int k = 0; k < 6; k++)
                {
                    float a = (k * 60f + 30f) * Mathf.Deg2Rad;
                    b.AddMesh(CockpitMesh.Lathe(8, new Vector2(0.0002f, 0.0275f), new Vector2(0.0025f, 0.028f), new Vector2(0.003f, 0.032f)), new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.035f, m.gaugeRing);
                }
            }
            else
            {
                foreach (int s in new[] { -1, 1 })
                {
                    Spoke(new Vector3(s * 0.04f, 0f, 0.02f), new Vector3(s * 0.158f, 0.004f, 0f), 0.027f, 0.015f, m.wheelLeather, 0.4f);
                    b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.034f, 0.02f, 0.008f), 0.0035f), new Vector3(s * 0.092f, 0.004f, 0.0005f), m.steel);
                }
                Spoke(new Vector3(0f, -0.03f, 0.02f), new Vector3(0f, -0.158f, 0f), 0.026f, 0.016f, m.steel);
                b.AddMesh(CockpitMesh.Lathe(40, new Vector2(0.0002f, -0.008f), new Vector2(0.026f, -0.006f), new Vector2(0.04f, 0.002f), new Vector2(0.046f, 0.016f), new Vector2(0.045f, 0.034f)), Vector3.zero, m.wheelLeather);
                b.AddMesh(CockpitMesh.Lathe(28, new Vector2(0.0105f, -0.0078f), new Vector2(0.012f, -0.0105f), new Vector2(0.0145f, -0.0095f), new Vector2(0.0155f, -0.006f)), Vector3.zero, m.gaugeRing);
            }
            // рулевая колонка
            b.Cylinder(new Vector3(0, 0, 0.12f), 0.03f, 0.15f, Quaternion.Euler(90f, 0, 0), m.tyre);
            b.Build(_wheel);

            // лепестки передач — отдельно, они двигаются
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                var pv = new GameObject("Paddle" + i).transform;
                pv.SetParent(_wheel, false);
                pv.localPosition = new Vector3(s * 0.1f, 0.006f, 0.036f);
                var pb = new MeshBatcher();
                pb.Add(CockpitMesh.RoundBox(new Vector3(0.05f, 0.044f, 0.006f), 0.0028f, 34f), Matrix4x4.TRS(new Vector3(s * 0.02f, 0.006f, 0f), Quaternion.Euler(0, 0, s * 10f), Vector3.one), m.carbon);
                pb.Build(pv);
                _paddles[i] = pv;
            }
        }

        // ------------------------------------------------------------------
        // Зеркала, подвеска, свет
        // ------------------------------------------------------------------
        void Mirrors(Transform t, NeonMaterials m, Material top)
        {
            _mirrors = RearView.Create(_vis.transform, _vis.size);
            float ex = _eye.x, d = Mathf.Sign(ex);
            var b = new MeshBatcher();

            void One(Vector3 pos, float w, float h, float from, float to, Material shell, float yaw)
            {
                var rot = Quaternion.Euler(0f, yaw, 0f);
                b.Add(CockpitMesh.RoundBox(new Vector3(w + 0.014f, h + 0.014f, 0.03f), 0.012f), Matrix4x4.TRS(pos + rot * new Vector3(0, 0, 0.0165f), rot, Vector3.one), shell);
                _mirrors.Glass(t, pos, rot, w, h, from, to);
            }
            // поворот зеркала к водителю (наполовину, как у настоящих)
            float Yaw(Vector3 p) => Mathf.Atan2(p.x - ex, p.z) * Mathf.Rad2Deg * 0.75f;

            var c = new Vector3(0f, 0.148f, 0.47f);
            One(c, 0.205f, 0.062f, 0.02f, 0.98f, m.tyre, Yaw(c));
            b.AddMesh(CockpitMesh.Tube(0.006f, 10f, 4, c + new Vector3(0, 0.03f, 0.02f), c + new Vector3(0, 0.07f, 0.03f), c + new Vector3(0, 0.1f, 0.0f)), Vector3.zero, m.tyre);

            var near = new Vector3(d * (_hw + 0.17f), -0.185f, 0.78f);
            One(near, 0.16f, 0.095f, d > 0 ? 0.52f : 0f, d > 0 ? 1f : 0.48f, top, Yaw(near));
            b.AddMesh(CockpitMesh.Tube(0.012f, 8f, 1, near + new Vector3(-d * 0.06f, -0.03f, 0.03f), near + new Vector3(-d * 0.16f, -0.1f, 0.06f)), Vector3.zero, m.tyre);
            var far = new Vector3(-d * (_hw + 0.1f), -0.2f, 1.3f);
            One(far, 0.17f, 0.095f, d > 0 ? 0f : 0.52f, d > 0 ? 0.48f : 1f, top, Yaw(far));
            b.AddMesh(CockpitMesh.Tube(0.012f, 8f, 1, far + new Vector3(d * 0.06f, -0.03f, 0.03f), far + new Vector3(d * 0.1f, -0.14f, 0.05f)), Vector3.zero, m.tyre);
            b.Build(t);
        }

        /// <summary>Подвеска на зеркале: на карте сакуры — цветок с красной табличкой, в городе — пара неоновых кубиков.</summary>
        void Charm(Transform t, NeonMaterials m)
        {
            _charm = new GameObject("Charm").transform;
            _charm.SetParent(t, false);
            _charm.localPosition = new Vector3(0f, 0.115f, 0.485f);
            var b = new MeshBatcher();
            b.AddMesh(CockpitMesh.Tube(0.0011f, 10f, 1, Vector3.zero, new Vector3(0, -0.058f, 0)), Vector3.zero, m.carPaints[1]);
            if (Modes.Day)
            {
                var pink = Tint(m.dashSuede, new Color(1f, 0.55f, 0.7f));
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 72f + 90f;
                    b.Add(CockpitMesh.RoundBox(new Vector3(0.012f, 0.0085f, 0.003f), 0.0014f), Matrix4x4.TRS(new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.0068f, -0.058f + Mathf.Sin(a * Mathf.Deg2Rad) * 0.0068f, 0f), Quaternion.Euler(0, 0, a), Vector3.one), pink);
                }
                b.AddMesh(CockpitMesh.Lathe(12, new Vector2(0.0002f, -0.0035f), new Vector2(0.003f, -0.002f), new Vector2(0.0034f, 0f)), new Vector3(0, -0.058f, 0f), m.gold);
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.021f, 0.034f, 0.006f), 0.0026f), new Vector3(0, -0.087f, 0), m.redWood);
                b.AddMesh(CockpitMesh.RoundBox(new Vector3(0.0035f, 0.022f, 0.0015f), 0.0006f), new Vector3(0, -0.087f, -0.0032f), m.gold);
            }
            else
            {
                b.Add(CockpitMesh.RoundBox(Vector3.one * 0.019f, 0.0035f), Matrix4x4.TRS(new Vector3(-0.011f, -0.064f, 0), Quaternion.Euler(20f, 35f, 14f), Vector3.one), m.gaugeCharmPink);
                b.Add(CockpitMesh.RoundBox(Vector3.one * 0.019f, 0.0035f), Matrix4x4.TRS(new Vector3(0.011f, -0.076f, 0.002f), Quaternion.Euler(-12f, 15f, 33f), Vector3.one), m.gaugeCharmCyan);
            }
            b.Build(_charm);
        }

        void Lights(Transform t)
        {
            if (Modes.Day) return;
            Light Point(Vector3 pos, float range, float power, Color c)
            {
                var go = new GameObject("CabinLight");
                go.transform.SetParent(t, false);
                go.transform.localPosition = pos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = range;
                l.intensity = power;
                l.color = c;
                l.shadows = LightShadows.None;
                return l;
            }
            Point(new Vector3(0f, 0.16f, 0.05f), 2f, 0.55f, new Color(0.72f, 0.78f, 1f));
            _sweep = Point(new Vector3(0f, 0.3f, 0.5f), 2.2f, 0f, new Color(1f, 0.82f, 0.6f));
        }

        // ------------------------------------------------------------------
        // Капот из настоящей модели
        // ------------------------------------------------------------------

        /// <summary>Берёт из модели только то, что впереди лобового стекла и ниже глаз: капот и крылья.</summary>
        void BuildHood()
        {
            _hoodDone = true;
            float cut = _eye.z + 1.0f + _hoodFrom, maxY = _eye.y - 0.1f;
            var wallV = new List<Vector3>(); // чёрная стенка под задним краем капота: закрывает щель до торпеды
            var wallT = new List<int>();
            var root = new GameObject("Hood").transform;
            root.SetParent(_interior.transform, false);
            root.localPosition = -_interior.transform.localPosition; // координаты кузова
            var toBody = _vis.body.worldToLocalMatrix;
            foreach (var r in _model)
            {
                if (r == null || r.transform.IsChildOf(_interior.transform) || !(r is MeshRenderer)) continue;
                var src = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (src == null || !src.isReadable) continue;
                bool wheel = false;
                foreach (var w in _vis.wheels) if (w != null && r.transform.IsChildOf(w)) wheel = true;
                if (wheel) continue;

                var mx = toBody * r.transform.localToWorldMatrix;
                var sv = src.vertices;
                var sn = src.normals;
                var st = src.tangents;
                var su = src.uv;
                var pos = new Vector3[sv.Length];
                for (int i = 0; i < sv.Length; i++) pos[i] = mx.MultiplyPoint3x4(sv[i]);
                var map = new int[sv.Length];
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var tg = new List<Vector4>();
                var uv = new List<Vector2>();
                var subs = new List<List<int>>();
                var mats = new List<Material>();
                // точка на линии среза между двумя вершинами (или сама вершина)
                int Between(int p, int q, float t)
                {
                    v.Add(Vector3.Lerp(pos[p], pos[q], t));
                    var nv = sn.Length > 0 ? mx.MultiplyVector(Vector3.Lerp(sn[p], sn[q], t)) : Vector3.up;
                    n.Add(nv.sqrMagnitude > 1e-6f ? nv.normalized : Vector3.up);
                    if (st.Length > 0)
                    {
                        var tv = mx.MultiplyVector(Vector3.Lerp(st[p], st[q], t)).normalized;
                        if (tv.sqrMagnitude < 0.5f) tv = Vector3.right;
                        tg.Add(new Vector4(tv.x, tv.y, tv.z, st[p].w));
                    }
                    uv.Add(su.Length > 0 ? Vector2.Lerp(su[p], su[q], t) : Vector2.zero);
                    return v.Count - 1;
                }
                // треугольник, который пересекает линию среза: оставляем переднюю часть
                void Clip(int i0, int i1, int i2, List<int> outT)
                {
                    var src3 = new[] { i0, i1, i2 };
                    var poly = new List<int>();
                    var edge = new List<Vector3>();
                    for (int k = 0; k < 3; k++)
                    {
                        int p = src3[k], q = src3[(k + 1) % 3];
                        bool pin = pos[p].z >= cut, qin = pos[q].z >= cut;
                        if (pin) poly.Add(Between(p, p, 0f));
                        if (pin == qin) continue;
                        poly.Add(Between(p, q, (cut - pos[p].z) / (pos[q].z - pos[p].z)));
                        edge.Add(v[v.Count - 1]);
                    }
                    for (int k = 2; k < poly.Count; k++) { outT.Add(poly[0]); outT.Add(poly[k - 1]); outT.Add(poly[k]); }
                    if (edge.Count < 2) return;
                    int w = wallV.Count;
                    wallV.Add(edge[0]); wallV.Add(edge[1]);
                    wallV.Add(edge[0] + Vector3.down * 0.35f); wallV.Add(edge[1] + Vector3.down * 0.35f);
                    wallT.AddRange(new[] { w, w + 1, w + 2, w + 1, w + 3, w + 2, w, w + 2, w + 1, w + 1, w + 2, w + 3 });
                }
                var all = r.sharedMaterials;
                bool flip = mx.determinant < 0f;
                for (int s = 0; s < src.subMeshCount && s < all.Length; s++)
                {
                    if (all[s] == null) continue;
                    string mn = all[s].name.ToLowerInvariant();
                    if (mn.Contains("glass") || mn.Contains("window") || mn.Contains("cabin") || mn.Contains("interior")) continue;
                    var tri = src.GetTriangles(s);
                    var outT = new List<int>();
                    for (int i = 0; i < tri.Length; i += 3)
                    {
                        Vector3 a = pos[tri[i]], b = pos[tri[i + 1]], c = pos[tri[i + 2]];
                        if ((a.z < cut && b.z < cut && c.z < cut) || a.y > maxY || b.y > maxY || c.y > maxY) continue;
                        if (a.z < cut || b.z < cut || c.z < cut)
                        {
                            Clip(tri[i], tri[i + (flip ? 2 : 1)], tri[i + (flip ? 1 : 2)], outT);
                            continue;
                        }
                        for (int k = 0; k < 3; k++)
                        {
                            int q = tri[i + (flip && k > 0 ? 3 - k : k)];
                            if (map[q] == 0)
                            {
                                v.Add(pos[q]);
                                n.Add(sn.Length > 0 ? mx.MultiplyVector(sn[q]).normalized : Vector3.up);
                                if (st.Length > 0)
                                {
                                    var tv = mx.MultiplyVector(st[q]).normalized;
                                    tg.Add(new Vector4(tv.x, tv.y, tv.z, st[q].w));
                                }
                                uv.Add(su.Length > 0 ? su[q] : Vector2.zero);
                                map[q] = v.Count;
                            }
                            outT.Add(map[q] - 1);
                        }
                    }
                    if (outT.Count == 0) continue;
                    subs.Add(outT);
                    mats.Add(all[s]);
                }
                if (subs.Count == 0) continue;
                var mesh = new Mesh { name = "Hood", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                if (tg.Count == v.Count) mesh.SetTangents(tg);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = subs.Count;
                for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
                mesh.RecalculateBounds();
                var go = Geo.Part(root, "HoodPart", mesh, mats[0], Vector3.zero, Quaternion.identity, Vector3.one);
                go.GetComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            }
            if (wallV.Count == 0) return;
            var wall = new Mesh { name = "HoodWall", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            wall.SetVertices(wallV);
            // нормали задаём сами: у двусторонней стенки они взаимно уничтожаются, и свет даёт белую вспышку
            var wn = new Vector3[wallV.Count];
            var wt = new Vector4[wallV.Count];
            for (int i = 0; i < wn.Length; i++) { wn[i] = Vector3.back; wt[i] = new Vector4(1f, 0f, 0f, 1f); }
            wall.normals = wn;
            wall.tangents = wt;
            wall.uv = new Vector2[wallV.Count];
            wall.SetTriangles(wallT, 0);
            wall.RecalculateBounds();
            Geo.Part(root, "HoodWall", wall, NeonMaterials.I.tyre, Vector3.zero, Quaternion.identity, Vector3.one, false);
        }

        // ------------------------------------------------------------------
        /// <summary>Показать салон (камера внутри) или обычную машину.</summary>
        void Show(bool inside)
        {
            _visible = inside;
            if (inside && !_hoodDone) BuildHood();
            _interior.SetActive(inside);
            foreach (var r in _model) if (r != null) r.enabled = !inside;
        }

        public void SetInside(bool inside)
        {
            if (inside != _visible) Show(inside);
            _mirrors.Tick(inside);
        }

        void LateUpdate()
        {
            if (!_visible) return;
            var p = PlayerCarController.I;
            if (p == null) return;
            float dt = Time.deltaTime;
            float deg = p.Wheel * WheelLock;
            _wheel.localRotation = Quaternion.Euler(0, 0, -deg);
            _hands.Tick(deg, p.Gear, dt);
            for (int i = 0; i < 2; i++) _paddles[i].localRotation = Quaternion.Euler(0f, (i == 0 ? -1f : 1f) * 9f * _hands.Paddle(i), 0f);
            if (_hubGear != null) _hubGear.Put(p.SpeedKmh < 0.5f ? "N" : GearNames[Mathf.Clamp(p.Gear, 0, 9)]);
            _gauges.Tick(p, GameManager.I != null ? GameManager.I.State : GameState.Racing, dt);

            // подвеска качается от поворотов, разгона и торможения
            if (dt > 1e-4f)
            {
                float acc = Mathf.Clamp((p.SpeedMs - _lastSpeed) / dt, -40f, 40f);
                _lastSpeed = p.SpeedMs;
                var target = new Vector2(Mathf.Clamp(-p.LateralVelocity * 3.4f, -38f, 38f), Mathf.Clamp(acc * 0.75f, -28f, 28f));
                float h = Mathf.Min(dt, 0.033f);
                _swingVel += ((target - _swing) * 70f - _swingVel * 4.5f) * h;
                _swing += _swingVel * h;
                _charm.localRotation = Quaternion.Euler(_swing.y, 0f, _swing.x);
            }

            // ночью по салону пробегает свет уличных фонарей (они стоят через 25 м)
            if (_sweep != null)
            {
                float k = Mathf.Repeat((p.Z - 6f) / 25f, 1f);
                _sweep.transform.localPosition = new Vector3(0.35f, 0.34f, Mathf.Lerp(1.1f, -0.9f, k));
                float e = Mathf.Sin(k * Mathf.PI);
                _sweep.intensity = 1.5f * e * e * e;
            }
        }
    }
}
