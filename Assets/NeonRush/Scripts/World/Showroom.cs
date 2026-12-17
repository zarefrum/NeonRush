using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>
    /// Гараж: ангар с мокрым бетоном, круглый подиум и ворота, за которыми видна выбранная карта.
    /// Здесь же стоят и раскрываются контейнеры-кейсы. Живёт только в меню, перед заездом убирается.
    /// </summary>
    public class Showroom : MonoBehaviour
    {
        public static Showroom I { get; private set; }

        const float Floor = 14f;              // ангар «висит» над дорогой: видно всю карту, а сам он никому не мешает
        const float Table = Floor + 0.2f;
        const float W = 9f, L = 10f, H = 6.4f; // половина ширины, половина длины, высота
        static readonly Vector3 Box = new Vector3(3.1f, 3.1f, 6.8f);

        Transform _table, _carRoot, _crate;
        GameObject _car;
        CarVisual _vis;
        Cockpit _cockpit;
        GarageCar _shown;
        int _shownPaint = -1, _crateType = -1;
        Material _ring, _gap, _shadowMat;
        Transform _shadow;
        Light _colorLight;
        ReflectionProbe _probe;
        int _age;

        // контейнер
        readonly Transform[] _walls = new Transform[4];
        Transform _lid;
        GameObject _gaps;
        float _dropY, _dropV, _open = -1f, _slow = 1f;
        bool _falling;
        Color _glow;
        float _glowK;

        // камера
        float _yaw = 205f, _pitch = 9f, _zoom = 1f, _yawV, _camYaw = 205f, _camPitch = 9f, _camDist = 7.4f, _spin = 1f, _fly;
        Vector2 _shift, _shiftNow;
        float _pivotH = 0.7f, _pivotNow = 0.7f, _distWant = 7.4f;
        float _lookYaw, _lookPitch, _fov = 44f, _fovWant = 44f;
        public bool Inside { get; private set; }

        // свет карты, чтобы вернуть перед заездом
        Color _sky, _eq, _gr;
        ParticleSystem _smoke, _confetti;

        public static void Ensure()
        {
            if (I == null) new GameObject("Showroom").AddComponent<Showroom>();
        }

        public static void Remove()
        {
            if (I == null) return;
            RenderSettings.ambientSkyColor = I._sky;
            RenderSettings.ambientEquatorColor = I._eq;
            RenderSettings.ambientGroundColor = I._gr;
            DestroyImmediate(I.gameObject);
            I = null;
        }

        void Awake()
        {
            I = this;
            _sky = RenderSettings.ambientSkyColor;
            _eq = RenderSettings.ambientEquatorColor;
            _gr = RenderSettings.ambientGroundColor;
            RenderSettings.ambientSkyColor = new Color(0.2f, 0.21f, 0.27f);
            RenderSettings.ambientEquatorColor = new Color(0.2f, 0.19f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.14f);
            Build();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ постройка

        static Material Tinted(Material src, Color c, float smooth, float metal)
        {
            var m = new Material(src);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        static void SetGlow(Material m, Color c, float k)
        {
            var h = new Color(c.r * k, c.g * k, c.b * k, 1f);
            m.SetColor("_BaseColor", h);
            m.SetColor("_Color", h);
        }

        static Vector3 P(float x, float y, float z) => new Vector3(x, Floor + y, z);

        void Build()
        {
            var m = NeonMaterials.I;
            var wall = Tinted(m.concrete, new Color(0.2f, 0.2f, 0.24f), 0.3f, 0f);
            var floor = Tinted(m.concrete, new Color(0.17f, 0.17f, 0.19f), 0.66f, 0f);
            var wet = Tinted(m.concrete, new Color(0.055f, 0.055f, 0.065f), 0.97f, 0f);
            var rib = Tinted(m.steel, new Color(0.14f, 0.15f, 0.2f), 0.5f, 0.5f);
            var beam = Tinted(m.steel, new Color(0.07f, 0.07f, 0.1f), 0.45f, 0.5f);
            var red = Tinted(m.steel, new Color(0.5f, 0.04f, 0.1f), 0.7f, 0.2f);
            var b = new MeshBatcher();

            b.Box(P(0, -0.1f, 0), new Vector3(W * 2f, 0.2f, L * 2f + 3f), floor);
            b.Box(P(0, H + 0.1f, 0), new Vector3(W * 2f + 0.6f, 0.2f, L * 2f + 0.6f), wall);
            b.Box(P(-W - 0.15f, H / 2f, 0), new Vector3(0.3f, H, L * 2f + 0.6f), wall);
            b.Box(P(W + 0.15f, H / 2f, 0), new Vector3(0.3f, H, L * 2f + 0.6f), wall);
            b.Box(P(0, H / 2f, -L - 0.15f), new Vector3(W * 2f, H, 0.3f), wall);
            // передняя стена с воротами
            const float gw = 5.6f, gh = 4.9f;
            foreach (float s in new[] { -1f, 1f })
                b.Box(P(s * (gw + W) / 2f, H / 2f, L + 0.15f), new Vector3(W - gw, H, 0.3f), wall);
            b.Box(P(0, (gh + H) / 2f, L + 0.15f), new Vector3(gw * 2f, H - gh, 0.3f), wall);
            // поднятая штора ворот
            for (int i = 0; i < 5; i++) b.Box(P(0, gh - 0.09f - i * 0.19f, L - 0.1f), new Vector3(gw * 2f, 0.16f, 0.07f), rib);

            for (float z = -L + 0.6f; z < L; z += 0.85f)
                foreach (float s in new[] { -1f, 1f })
                    b.Box(P(s * (W - 0.05f), H / 2f, z), new Vector3(0.12f, H, 0.3f), rib);
            for (float x = -W + 0.6f; x < W; x += 0.85f) b.Box(P(x, H / 2f, -L + 0.05f), new Vector3(0.3f, H, 0.12f), rib);
            for (float z = -L + 2f; z < L; z += 4f)
            {
                b.Box(P(0, H - 0.35f, z), new Vector3(W * 2f, 0.28f, 0.22f), beam);
                foreach (float s in new[] { -1f, 1f }) b.Box(P(s * (W - 0.25f), H / 2f, z), new Vector3(0.35f, H, 0.35f), beam);
            }

            // три длинные лампы
            foreach (float x in new[] { -3.8f, 0f, 3.8f })
            {
                b.Box(P(x, H - 0.72f, -0.5f), new Vector3(0.42f, 0.12f, 11.5f), beam);
                b.Box(P(x, H - 0.8f, -0.5f), new Vector3(0.26f, 0.06f, 11.2f), m.lampWhite);
            }
            // неон по стенам и вокруг ворот
            foreach (float s in new[] { -1f, 1f })
            {
                b.Box(P(s * (W - 0.16f), 2.9f, 0), new Vector3(0.05f, 0.06f, L * 2f - 1f), s < 0f ? m.neonPurple : m.neonPink);
                b.Box(P(s * (gw + 0.06f), gh / 2f, L - 0.06f), new Vector3(0.07f, gh, 0.07f), m.neonCyan);
            }
            b.Box(P(0, gh + 0.06f, L - 0.06f), new Vector3(gw * 2f + 0.2f, 0.07f, 0.07f), m.neonCyan);

            // мелочи: шины, шкаф, бочки
            for (int i = 0; i < 4; i++) b.Cylinder(P(-7.6f, 0.13f + i * 0.25f, 6.6f), 0.36f, 0.22f, Quaternion.identity, m.tyre);
            for (int i = 0; i < 3; i++) b.Cylinder(P(-6.75f, 0.13f + i * 0.25f, 7.1f), 0.36f, 0.22f, Quaternion.identity, m.tyre);
            for (int i = 0; i < 4; i++) b.Cylinder(P(7.5f, 0.13f + i * 0.25f, -7.4f), 0.36f, 0.22f, Quaternion.identity, m.tyre);
            b.Box(P(8.1f, 0.55f, 4.2f), new Vector3(0.9f, 1.1f, 2.2f), red);
            for (int i = 0; i < 4; i++) b.Box(P(7.64f, 0.24f + i * 0.25f, 4.2f), new Vector3(0.03f, 0.03f, 1.9f), m.steel);
            b.Cylinder(P(-7.9f, 0.45f, -6.6f), 0.3f, 0.9f, Quaternion.identity, red);
            b.Cylinder(P(-7.2f, 0.45f, -7.2f), 0.3f, 0.9f, Quaternion.identity, rib);

            // лужи
            var rnd = new System.Random(11);
            foreach (var p in new[] { new Vector4(-4.9f, 3.4f, 1.9f, 1.2f), new Vector4(4.6f, 1.2f, 1.3f, 2.1f), new Vector4(-4.3f, -4.6f, 1.6f, 1.1f), new Vector4(3.6f, -5.4f, 2f, 1.1f), new Vector4(0.7f, 6.6f, 2.8f, 1.2f) })
                b.AddMesh(Puddle(rnd, p.z, p.w), P(p.x, 0.004f, p.y), wet);
            b.Build(transform, new HashSet<Material> { m.lampWhite, m.neonPurple, m.neonPink, m.neonCyan, wet });

            // подиум
            _table = new GameObject("Table").transform;
            _table.SetParent(transform, false);
            _table.position = new Vector3(0f, Table, 0f);
            Geo.Part(_table, "Disc", RoundDisc(), Tinted(m.steel, new Color(0.1f, 0.1f, 0.13f), 0.82f, 0.35f), new Vector3(0, -0.1f, 0), Quaternion.identity, new Vector3(6.8f, 0.1f, 6.8f));
            _ring = new Material(m.neonPurple);
            Geo.Part(_table, "Ring", RoundDisc(), _ring, new Vector3(0, -0.12f, 0), Quaternion.identity, new Vector3(6.88f, 0.015f, 6.88f), false);
            _carRoot = new GameObject("CarRoot").transform;
            _carRoot.SetParent(_table, false);

            _shadowMat = new Material(Resources.Load<Shader>("Smoke"));
            _shadowMat.SetTexture("_MainTex", TextureFactory.Disc(128));
            _shadowMat.SetColor("_Tint", new Color(0f, 0f, 0f, 0.85f));
            _shadowMat.renderQueue = 2900;
            _shadow = Geo.Part(_table, "Shadow", CockpitMesh.Quad(1f, 1f, new Rect(0, 0, 1, 1)), _shadowMat, new Vector3(0, 0.006f, 0), Quaternion.Euler(90f, 0f, 0f), Vector3.one, false).transform;

            // свет
            Spot(new Vector3(-3.8f, H - 0.9f, 1.5f), new Vector3(0, 0.4f, 0), new Color(0.93f, 0.95f, 1f), 34f, 100f);
            Spot(new Vector3(3.8f, H - 0.9f, 1.5f), new Vector3(0, 0.4f, 0), new Color(0.93f, 0.95f, 1f), 34f, 100f);
            Spot(new Vector3(0f, H - 0.9f, -5f), new Vector3(0, 0.4f, 0), new Color(1f, 0.95f, 0.9f), 36f, 100f);
            PointLight(new Vector3(-7.5f, 2.6f, -2f), new Color(0.55f, 0.25f, 1f), 6f, 10f);
            PointLight(new Vector3(7.5f, 2.6f, -2f), new Color(1f, 0.25f, 0.65f), 5f, 10f);
            _colorLight = PointLight(new Vector3(0, 4.6f, 0), Color.white, 0f, 9f);

            Sign("NEON RUSH", P(0, 4.2f, -L + 0.3f), 180f, 1.2f, new Color(0.5f, 0.2f, 0.42f));
            Sign("ГАРАЖ 86", P(-W + 0.3f, 4.3f, -1f), -90f, 1f, new Color(0.18f, 0.42f, 0.48f));

            _smoke = Particles("Smoke", TextureFactory.Glow(64), 220);
            _confetti = Particles("Confetti", null, 400);
            var cm = _confetti.main;
            cm.gravityModifier = 0.28f;

            // отражения ангара на бетоне и кузове — снимаются один раз
            QualitySettings.realtimeReflectionProbes = true;
            var pg = new GameObject("Probe");
            pg.transform.SetParent(transform, false);
            pg.transform.position = P(0, 2.2f, 0);
            _probe = pg.AddComponent<ReflectionProbe>();
            _probe.mode = ReflectionProbeMode.Realtime;
            _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _probe.resolution = 256;
            _probe.hdr = true;
            _probe.size = new Vector3(W * 2f + 1f, 14f, L * 2f + 4f);
            _probe.center = Vector3.zero;
            _probe.boxProjection = true;
            _probe.importance = 10;
        }

        /// <summary>Гладкий круг: как цилиндр Unity, но 96 граней вместо 20.</summary>
        static Mesh RoundDisc()
        {
            const int n = 96;
            var v = new List<Vector3>();
            var nr = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * 0.5f + Vector3.up); nr.Add(d);
                v.Add(d * 0.5f - Vector3.up); nr.Add(d);
                v.Add(d * 0.5f + Vector3.up); nr.Add(Vector3.up);
                if (i == n) break;
                int k = i * 3;
                t.AddRange(new[] { k, k + 3, k + 1, k + 1, k + 3, k + 4 });
            }
            int c = v.Count;
            v.Add(Vector3.up); nr.Add(Vector3.up);
            for (int i = 0; i < n; i++) t.AddRange(new[] { c, i * 3 + 5, i * 3 + 2 });
            var m = new Mesh { name = "RoundDisc" };
            m.SetVertices(v);
            m.SetNormals(nr);
            m.SetUVs(0, new List<Vector2>(new Vector2[v.Count]));
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh Puddle(System.Random r, float rx, float rz)
        {
            const int n = 40;
            var v = new Vector3[n + 1];
            var nr = new Vector3[n + 1];
            var t = new int[n * 3];
            float a1 = (float)r.NextDouble() * 6f, a2 = (float)r.NextDouble() * 6f;
            nr[n] = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, k = 0.8f + 0.16f * Mathf.Sin(a * 3f + a1) + 0.09f * Mathf.Sin(a * 5f + a2);
                v[i] = new Vector3(Mathf.Cos(a) * rx * k, 0f, Mathf.Sin(a) * rz * k);
                nr[i] = Vector3.up;
                t[i * 3] = n; t[i * 3 + 1] = (i + 1) % n; t[i * 3 + 2] = i;
            }
            return new Mesh { name = "Puddle", vertices = v, normals = nr, uv = new Vector2[n + 1], triangles = t };
        }

        void Spot(Vector3 at, Vector3 to, Color c, float power, float angle)
        {
            var go = new GameObject("Lamp");
            go.transform.SetParent(transform, false);
            go.transform.position = at + Vector3.up * Floor;
            go.transform.LookAt(to + Vector3.up * Floor);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = c;
            l.intensity = power;
            l.range = 16f;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.45f;
            l.shadows = LightShadows.None;
        }

        Light PointLight(Vector3 at, Color c, float power, float range)
        {
            var go = new GameObject("Glow");
            go.transform.SetParent(transform, false);
            go.transform.position = at + Vector3.up * Floor;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = power;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        void Sign(string text, Vector3 pos, float yaw, float height, Color c)
        {
            var go = new GameObject("Sign", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * height / 100f;
            var cv = go.AddComponent<Canvas>();
            cv.renderMode = RenderMode.WorldSpace;
            ((RectTransform)go.transform).sizeDelta = new Vector2(900, 140);
            var tg = new GameObject("Text", typeof(RectTransform));
            tg.transform.SetParent(go.transform, false);
            var t = tg.AddComponent<Text>();
            t.font = UiFont.Get;
            t.text = text;
            t.fontSize = 100;
            t.fontStyle = UiFont.Strong;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = c;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        ParticleSystem Particles(string n, Texture2D tex, int max)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var em = ps.emission;
            em.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(tex == null ? 1f : 0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(tex == null ? 1f : 0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (tex != null)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1f));
            }
            else
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            }
            var mat = new Material(Resources.Load<Shader>("Smoke"));
            if (tex != null) mat.SetTexture("_MainTex", tex);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // ------------------------------------------------------------------ машина

        /// <summary>Спрятать машину (в комнате с друзьями машины показаны на карточках игроков).</summary>
        public void HideCar()
        {
            if (_car != null) _car.SetActive(false);
            UpdateShadow();
        }

        public void ShowCar(GarageCar c, int paint)
        {
            HideCrate();
            SetInside(false);
            if (c == null) return;
            if (c == _shown && paint == _shownPaint && _car != null) _car.SetActive(true);
            else PutCar(c, paint);
            CarFraming();
        }

        void PutCar(GarageCar c, int paint)
        {
            if (_car != null) Destroy(_car);
            _shown = c;
            _shownPaint = paint;
            _cockpit = null;
            _car = CarPaint.Build(c, paint);
            _car.transform.SetParent(_carRoot, false);
            _car.transform.localPosition = Vector3.zero;
            _car.transform.localRotation = Quaternion.identity;
            _vis = _car.GetComponent<CarVisual>();
            _vis.steerAngle = -16f;
            _vis.SpinWheels(0f);
            CarFraming();
        }

        void CarFraming()
        {
            _distWant = Mathf.Clamp(4.3f + _vis.size.length * 0.6f, 6.2f, 8.4f);
            _fovWant = _crate != null ? 50f : 44f;
            _pivotH = Mathf.Clamp(_vis.size.height * 0.45f, 0.5f, 1.25f);
            SetGlow(_ring, Garage.ColorOf(_shown.rarity), 1.35f);
            UpdateShadow();
        }

        void UpdateShadow()
        {
            bool on = _car != null && _car.activeSelf;
            _shadow.gameObject.SetActive(on || _crate != null);
            if (on) _shadow.localScale = new Vector3(_vis.size.width * 1.35f, _vis.size.length * 1.2f, 1f);
            else if (_crate != null) _shadow.localScale = new Vector3(Box.x * 1.4f, Box.z * 1.2f, 1f);
        }

        /// <summary>«Посмотреть салон»: камера садится на место водителя, мышью можно крутить головой.</summary>
        public void SetInside(bool on)
        {
            if (on && _car == null || on == Inside) return;
            if (on && _cockpit == null) _cockpit = Cockpit.Create(_vis, _shown.Id);
            Inside = on;
            _lookYaw = _lookPitch = 0f;
            if (_cockpit != null) _cockpit.SetInside(on);
        }

        // ------------------------------------------------------------------ кейс

        public void ShowCrate(int type)
        {
            SetInside(false);
            if (_car != null) _car.SetActive(false);
            if (_crate == null || _crateType != type || _open >= 0f)
            {
                HideCrate();
                BuildCrate(type);
                _dropY = 0f;
                _falling = false;
            }
            _distWant = 8.6f;
            _pivotH = 1.5f;
            _fovWant = 56f;
            ResetView();
            _table.rotation = Quaternion.Euler(0f, _yaw - 64f, 0f); // борт с рисунком — вполоборота к зрителю
            SetGlow(_ring, Garage.Crates[type].color, 1.35f);
            UpdateShadow();
        }

        void HideCrate()
        {
            if (_crate != null) Destroy(_crate.gameObject);
            _crate = null;
            _crateType = -1;
            _open = -1f;
            _glowK = 0f;
            if (_colorLight != null) _colorLight.intensity = 0f;
        }

        void BuildCrate(int type)
        {
            _crateType = type;
            var m = NeonMaterials.I;
            var tex = Resources.Load<Texture2D>("Crates/" + new[] { "street", "tokyo", "gt" }[type]);
            Material side;
            if (type == 1)
            {
                side = new Material(m.gaugeSolid); // неон светится сам
                side.SetColor("_BaseColor", new Color(1.25f, 1.25f, 1.25f, 1f));
            }
            else side = Tinted(m.concrete, Color.white, type == 0 ? 0.25f : 0.75f, 0f);
            side.SetTexture("_BaseMap", tex);
            var dark = Tinted(m.steel, type == 0 ? new Color(0.32f, 0.17f, 0.09f) : type == 1 ? new Color(0.1f, 0.06f, 0.2f) : new Color(0.07f, 0.07f, 0.08f), type == 0 ? 0.2f : 0.65f, type == 0 ? 0f : 0.4f);
            var edge = type == 0 ? Tinted(m.steel, new Color(0.2f, 0.11f, 0.07f), 0.25f, 0.1f) : type == 1 ? m.neonPurple : Tinted(m.steel, new Color(0.85f, 0.58f, 0.16f), 0.6f, 0.25f);
            _gap = new Material(m.neonPurple);

            _crate = new GameObject("Crate").transform;
            _crate.SetParent(_table, false);
            float w = Box.x / 2f, h = Box.y, l = Box.z / 2f;
            const float t = 0.1f;
            // 0/1 — длинные борта, 2/3 — торцы; ось поворота у нижнего края
            for (int i = 0; i < 4; i++)
            {
                var p = _walls[i] = new GameObject("Wall" + i).transform;
                p.SetParent(_crate, false);
                bool longSide = i < 2;
                float s = i % 2 == 0 ? 1f : -1f;
                p.localPosition = longSide ? new Vector3(s * w, 0f, 0f) : new Vector3(0f, 0f, s * l);
                p.localRotation = WallRotation(i); // +Z стенки смотрит наружу
                float len = longSide ? Box.z : Box.x;
                Geo.Part(p, "Plate", Geo.Cube, dark, new Vector3(0, h / 2f, -t / 2f), Quaternion.identity, new Vector3(len - 0.06f, h - 0.04f, t));
                if (longSide)
                {
                    var mesh = CockpitMesh.Quad(len - 0.3f, h - 0.3f, new Rect(0, 0, 1, 1));
                    bool flip = mesh.normals[0].z < 0f; // лицом наружу, какой бы стороной ни была сетка
                    Geo.Part(p, "Art", mesh, side, new Vector3(0, h / 2f, 0.012f), Quaternion.Euler(0f, flip ? 180f : 0f, 0f), Vector3.one, false);
                }
                else
                    foreach (float x in new[] { -1.05f, -0.4f, 0.4f, 1.05f })
                    {
                        Geo.Part(p, "Rod", Geo.Cylinder, edge, new Vector3(x, h / 2f, 0.05f), Quaternion.identity, new Vector3(0.07f, h * 0.46f, 0.07f));
                        Geo.Part(p, "Handle", Geo.Cube, edge, new Vector3(x * 0.82f, h * 0.42f, 0.08f), Quaternion.identity, new Vector3(0.36f, 0.06f, 0.05f));
                    }
                foreach (float y in new[] { 0.07f, h - 0.07f }) Geo.Part(p, "Rail", Geo.Cube, edge, new Vector3(0, y, 0.02f), Quaternion.identity, new Vector3(len - 0.1f, 0.12f, 0.1f));
            }
            // крыша держится на левом борту и падает вместе с ним
            _lid = new GameObject("Lid").transform;
            _lid.SetParent(_walls[1], false);
            _lid.localPosition = new Vector3(0f, h, 0f);
            Geo.Part(_lid, "Plate", Geo.Cube, dark, new Vector3(0, 0.03f, -w), Quaternion.identity, new Vector3(Box.z - 0.05f, 0.08f, Box.x - 0.05f));
            for (int i = 0; i < 9; i++) Geo.Part(_lid, "Rib", Geo.Cube, edge, new Vector3(-3f + i * 0.75f, 0.08f, -w), Quaternion.identity, new Vector3(0.14f, 0.05f, Box.x - 0.2f));

            // щели, из которых бьёт свет
            _gaps = new GameObject("Gaps");
            _gaps.transform.SetParent(_crate, false);
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                    Geo.Part(_gaps.transform, "V", Geo.Cube, _gap, new Vector3(sx * w, h / 2f, sz * l), Quaternion.identity, new Vector3(0.09f, h, 0.09f), false);
                Geo.Part(_gaps.transform, "T", Geo.Cube, _gap, new Vector3(sx * w, h + 0.01f, 0), Quaternion.identity, new Vector3(0.1f, 0.07f, Box.z), false);
            }
            foreach (float sz in new[] { -1f, 1f }) Geo.Part(_gaps.transform, "T", Geo.Cube, _gap, new Vector3(0, h + 0.01f, sz * l), Quaternion.identity, new Vector3(Box.x, 0.07f, 0.1f), false);
            _gaps.SetActive(false);
        }

        static Quaternion WallRotation(int i) => Quaternion.Euler(0f, i == 0 ? 90f : i == 1 ? -90f : i == 2 ? 0f : 180f, 0f);

        /// <summary>Контейнер падает сверху на подиум.</summary>
        public void Drop()
        {
            if (_crate == null) return;
            _dropY = 9f;
            _dropV = -4f;
            _falling = true;
        }

        /// <summary>Свет из щелей: цвет редкости и сила 0..1.</summary>
        public void Glow(Color c, float k)
        {
            _glow = c;
            _glowK = k;
        }

        /// <summary>Стенки падают, внутри стоит настоящая машина.</summary>
        public void Reveal(GarageCar win, bool legendary)
        {
            if (_crate == null) return;
            _falling = false;
            _dropY = 0f;
            PutCar(win, Garage.PaintOf(win));
            _open = 0f;
            _slow = legendary ? 0.42f : 1f;
            _fly = 1f;
            _gaps.SetActive(false);
            var sm = _smoke.main;
            sm.simulationSpeed = _slow;
            Smoke(80, 3.4f, 2.6f, Color.Lerp(new Color(0.75f, 0.75f, 0.8f), Garage.ColorOf(win.rarity), 0.35f), 0.5f);
            if (legendary) Confetti();
            CameraFollow.I?.Shake(0.35f);
        }

        void Smoke(int n, float radius, float size, Color c, float alpha)
        {
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2f, r = radius * Mathf.Sqrt(Random.value);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float s = Random.Range(0.5f, 0.66f);
                _smoke.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(0, Table + Random.Range(0.1f, 0.7f), 0) + dir * r,
                    velocity = dir * Random.Range(0.6f, 2.6f) + Vector3.up * Random.Range(0.1f, 0.9f),
                    startLifetime = Random.Range(1f, 2.2f),
                    startSize = Random.Range(0.6f, 1.2f) * size,
                    startColor = new Color(c.r * s, c.g * s, c.b * s, alpha),
                }, 1);
            }
        }

        void Confetti()
        {
            Color[] cs = { new Color(1f, 0.78f, 0.2f), new Color(1f, 0.3f, 0.7f), new Color(0.3f, 0.9f, 1f), new Color(0.65f, 0.35f, 1f), Color.white };
            for (int i = 0; i < 320; i++)
                _confetti.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(Random.Range(-5f, 5f), Floor + Random.Range(4f, 6f), Random.Range(-5f, 5f)),
                    velocity = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.5f, 1.2f), Random.Range(-1f, 1f)),
                    startLifetime = Random.Range(3f, 6f),
                    startSize = Random.Range(0.05f, 0.1f),
                    rotation = Random.value * 360f,
                    startColor = cs[i % cs.Length],
                }, 1);
        }

        // ------------------------------------------------------------------ камера

        /// <summary>Камера снова смотрит на ворота, машина — вполоборота к зрителю.</summary>
        public void ResetView()
        {
            _yaw = 205f;
            _camYaw = 205f + Mathf.DeltaAngle(205f, _camYaw);
            _pitch = 9f;
            _yawV = _fly = 0f;
            _table.rotation = Quaternion.Euler(0f, _yaw + 38f, 0f);
        }

        /// <summary>Где на экране стоит машина: 0 — центр, 1 — край.</summary>
        public void Frame(float x, float y) => _shift = new Vector2(x, y);

        /// <summary>Повернуть к зрителю (для проверочных снимков).</summary>
        public void Look(float yaw, float pitch)
        {
            _yaw = _camYaw = yaw;
            _pitch = _camPitch = pitch;
            _yawV = 0f;
        }

        public void Drag(Vector2 delta)
        {
            if (Inside)
            {
                _lookYaw = Mathf.Clamp(_lookYaw + delta.x * 0.12f, -100f, 100f);
                _lookPitch = Mathf.Clamp(_lookPitch - delta.y * 0.1f, -35f, 45f);
                return;
            }
            _yawV = delta.x * 0.25f / Mathf.Max(Time.unscaledDeltaTime, 0.004f);
            _yaw += delta.x * 0.25f;
            _pitch = Mathf.Clamp(_pitch - delta.y * 0.14f, 2f, 32f);
            _spin = -1.5f; // пока крутят рукой, подиум стоит
        }

        public void Zoom(float d) => _zoom = Mathf.Clamp(_zoom - d * 0.08f, 0.62f, 1.12f);

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _age++;
            if (_age == 2 || _age == 20) _probe.RenderProbe();

            _spin = Mathf.MoveTowards(_spin, 1f, dt);
            if (!Inside && (_crate == null || _open > 3f)) _table.Rotate(0f, 9f * Mathf.Max(0f, _spin) * dt, 0f);

            if (_crate == null) return;
            if (_falling)
            {
                _dropV -= 46f * dt;
                _dropY += _dropV * dt;
                if (_dropY <= 0f)
                {
                    _dropY = 0f;
                    if (_dropV < -8f)
                    {
                        Smoke(60, 3.6f, 2f, new Color(0.7f, 0.66f, 0.62f), 0.4f);
                        CameraFollow.I?.Shake(0.55f);
                        SoundFx.I?.Slam();
                        _dropV *= -0.13f;
                    }
                    else _falling = false;
                }
            }
            if (_open < 0f)
            {
                float t = Time.unscaledTime * 34f;
                _crate.localPosition = new Vector3((Mathf.PerlinNoise(t, 1f) - 0.5f) * 0.07f * _glowK, _dropY, (Mathf.PerlinNoise(2f, t) - 0.5f) * 0.07f * _glowK);
                if (_glowK > 0f)
                {
                    if (!_gaps.activeSelf) _gaps.SetActive(true);
                    SetGlow(_gap, _glow, 0.8f + 1.9f * _glowK);
                    SetGlow(_ring, _glow, 1.35f);
                    _colorLight.color = _glow;
                    _colorLight.intensity = 18f * _glowK;
                }
                return;
            }
            // стенки падают и чуть подпрыгивают
            _open += dt * _slow;
            _colorLight.intensity = Mathf.MoveTowards(_colorLight.intensity, 6f, dt * 20f);
            _crate.localPosition = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                float k = Mathf.Clamp01((_open - i * 0.06f) / 0.62f);
                float a = 93f * k * k;
                float after = _open - i * 0.06f - 0.62f;
                if (after > 0f) a -= Mathf.Abs(Mathf.Sin(after * 13f)) * 7f * Mathf.Exp(-after * 6f);
                _walls[i].localRotation = WallRotation(i) * Quaternion.Euler(a, 0f, 0f);
            }
            _lid.localRotation = Quaternion.Euler(Mathf.Clamp01((_open - 0.1f) / 0.75f) * 88f, 0f, 0f);
        }

        /// <summary>Ставит камеру меню. Возвращает угол обзора.</summary>
        public float Drive(Transform cam, float dt)
        {
            if (Inside && _cockpit != null)
            {
                cam.position = _cockpit.EyeWorld;
                cam.rotation = _cockpit.BodyRotation * Quaternion.Euler(4f + _lookPitch, _lookYaw, 0f);
                return 72f;
            }
            if (Mathf.Abs(_yawV) > 0.5f && _spin > -1.45f)
            {
                _yaw += _yawV * dt;
                _yawV *= Mathf.Exp(-5f * dt);
            }
            if (_fly > 0f)
            {
                // облёт после открытия
                float v = _fly * _fly;
                _fly = Mathf.MoveTowards(_fly, 0f, dt * _slow / 2.6f);
                _yaw += v * 170f * dt * _slow;
            }
            float f = 1f - Mathf.Exp(-9f * dt);
            _camYaw = Mathf.Lerp(_camYaw, _yaw, f);
            _camPitch = Mathf.Lerp(_camPitch, _pitch, f);
            _camDist = Mathf.Lerp(_camDist, _distWant * _zoom, 1f - Mathf.Exp(-5f * dt));
            _pivotNow = Mathf.Lerp(_pivotNow, _pivotH, 1f - Mathf.Exp(-5f * dt));
            _shiftNow = Vector2.Lerp(_shiftNow, _shift, 1f - Mathf.Exp(-6f * dt));
            var pivot = new Vector3(0f, Table + _pivotNow, 0f);
            var dir = Quaternion.Euler(_camPitch, _camYaw + 180f, 0f);
            var pos = pivot - dir * Vector3.forward * _camDist;
            pos.x = Mathf.Clamp(pos.x, -W + 0.6f, W - 0.6f);
            pos.z = Mathf.Clamp(pos.z, -L + 0.6f, L - 0.6f);
            pos.y = Mathf.Max(pos.y, Floor + 0.35f);
            cam.position = pos;
            _fov = Mathf.Lerp(_fov, _fovWant, 1f - Mathf.Exp(-4f * dt));
            float fov = _fov;
            float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), asp = (float)Screen.width / Screen.height;
            cam.rotation = Quaternion.LookRotation(pivot - pos) *
                           Quaternion.Euler(Mathf.Atan(_shiftNow.y * tan) * Mathf.Rad2Deg, -Mathf.Atan(_shiftNow.x * tan * asp) * Mathf.Rad2Deg, 0f);
            return fov;
        }
    }

    /// <summary>Картинки машин для карточек: рисуются по одной за кадр отдельной камерой и остаются в памяти.</summary>
    public class CarThumbs : MonoBehaviour
    {
        static readonly Dictionary<string, RenderTexture> Pics = new Dictionary<string, RenderTexture>();
        static readonly List<(GarageCar car, int paint)> Queue = new List<(GarageCar, int)>();
        static CarThumbs _me;
        static readonly Vector3 Stage = new Vector3(0f, -300f, 0f);
        Camera _cam;
        readonly List<Light> _lights = new List<Light>();
        GameObject _car;
        int _hold;

        /// <summary>Пустышка: камера смотрит в неё, пока снимать нечего. Если удалить камеру вместе с последней картинкой, та пропадает.</summary>
        static RenderTexture _idle;

        public static int Left => Queue.Count + (_me != null && _me._car != null ? 1 : 0);

        static string Key(GarageCar c, int paint) => c.Id + ":" + paint;

        public static RenderTexture Get(GarageCar c)
        {
            int paint = Garage.PaintOf(c);
            string key = Key(c, paint);
            if (Pics.TryGetValue(key, out var rt) && rt != null && rt.IsCreated()) { Wake(); return rt; }
            rt = new RenderTexture(384, 216, 24, RenderTextureFormat.ARGB32) { name = key, antiAliasing = 4 };
            rt.Create();
            Pics[key] = rt;
            Queue.Add((c, paint));
            Wake();
            return rt;
        }

        static void Wake()
        {
            if (Queue.Count == 0) return;
            if (_me == null) _me = new GameObject("CarThumbs").AddComponent<CarThumbs>();
            _me.enabled = true;
        }

        void Awake()
        {
            var g = new GameObject("ThumbCam");
            g.transform.SetParent(transform, false);
            _cam = g.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.allowHDR = false;
            _cam.nearClipPlane = 0.3f;
            _cam.farClipPlane = 60f;
            _cam.fieldOfView = 20f;
            _cam.depth = -10;
            foreach (var (p, c, k) in new[] { (new Vector3(5f, 7f, 6f), Color.white, 130f), (new Vector3(-6f, 5f, 2f), new Color(0.8f, 0.7f, 1f), 70f), (new Vector3(4f, 3f, -7f), new Color(0.6f, 0.9f, 1f), 60f) })
            {
                var l = new GameObject("ThumbLight").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.position = Stage + p;
                l.type = LightType.Point;
                l.color = c;
                l.intensity = k;
                l.range = 22f;
                _lights.Add(l);
            }
        }

        void LateUpdate()
        {
            if (_car != null && ++_hold < 3) return;
            _hold = 0;
            _cam.enabled = false;
            if (_car != null) DestroyImmediate(_car);
            _car = null;
            if (Queue.Count == 0)
            {
                if (_idle == null) _idle = new RenderTexture(16, 16, 16);
                _cam.targetTexture = _idle;
                foreach (var l in _lights) l.enabled = false;
                enabled = false;
                return;
            }
            foreach (var l in _lights) l.enabled = true;
            var (c, paint) = Queue[0];
            Queue.RemoveAt(0);
            _car = CarPaint.Build(c, paint);
            _car.transform.SetParent(transform, false);
            _car.transform.position = Stage;
            var size = _car.GetComponent<CarVisual>().size;
            var mid = Stage + new Vector3(0f, size.height * 0.45f, 0f);
            _cam.targetTexture = Pics[Key(c, paint)];
            _cam.transform.position = mid + new Vector3(0.82f, 0.3f, 1f).normalized * (size.length * 1.75f + 1.7f);
            _cam.transform.LookAt(mid);
            _cam.enabled = true;
        }

        void OnDestroy()
        {
            if (_me == this) _me = null;
        }
    }
}
