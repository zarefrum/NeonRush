using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeonRush
{
    /// <summary>
    /// Всё, что видно при нитро: огонь в три слоя из настоящих труб машины, искры, свет на дороге,
    /// ударная волна при включении, следы от стоп-сигналов, линии скорости и «выстрел» при выключении.
    /// Частицы живут в координатах машины, поэтому сдвиг мира (WorldShift) им не мешает.
    /// </summary>
    public class NitroFx : MonoBehaviour
    {
        /// <summary>
        /// Где у машины трубы: x, y, радиус, глубина от заднего края — по четыре числа на трубу, в метрах.
        /// Измерено по моделям. Если машины тут нет, берётся пара труб по бокам.
        /// </summary>
        static readonly Dictionary<string, float[]> Pipes = new Dictionary<string, float[]>
        {
            { "HSV010GT", new[] { 0f, .29f, .08f, .20f } },
            { "SkylineGT500", new[] { -.35f, .24f, .06f, .05f, .35f, .24f, .06f, .05f } },
            { "RX7FD", new[] { .55f, .28f, .045f, .10f, .475f, .28f, .045f, .10f } },
            { "SkylineR34", new[] { -.42f, .28f, .07f, .12f } },
            { "NSX", new[] { -.52f, .26f, .05f, .13f, .52f, .26f, .05f, .13f } },
            { "AE86", new[] { -.44f, .29f, .045f, .10f } },
            { "RX7FC", new[] { -.55f, .30f, .05f, .10f, .55f, .30f, .05f, .10f } },
            { "SilviaS15", new[] { -.08f, .18f, .04f, .15f, .08f, .18f, .04f, .15f } },
            { "ImprezaSTi", new[] { -.37f, .29f, .07f, .06f } },
            { "Z350", new[] { -.42f, .293f, .04f, .05f, .42f, .293f, .04f, .05f } },
            { "DeltaEvo", new[] { -.54f, .31f, .055f, .16f } },
            { "TealCoupe", new[] { -.30f, .20f, .055f, .25f, .30f, .20f, .055f, .25f } },
            { "Kiri86", new[] { -.41f, .32f, .04f, .09f, .41f, .32f, .04f, .09f } },
            { "Riverside", new[] { -.39f, .30f, .035f, .30f } },
            { "Illinois", new[] { -.52f, .335f, .035f, .08f, .52f, .335f, .035f, .08f } },
            { "Kiri10", new[] { -.39f, .36f, .05f, .05f, .39f, .36f, .05f, .05f } },
            { "CanyonTaxi", new[] { -.38f, .285f, .035f, .23f } },
            { "ConquerPickup", new[] { .51f, .45f, .035f, .26f, .41f, .45f, .035f, .26f } },
            { "CompactBody", new[] { 0f, .27f, .035f, .10f } },
            { "HatchbackBody", new[] { -.385f, .29f, .035f, .04f } },
            { "minivanbody", new[] { .445f, .225f, .03f, .10f } },
            { "PickupBody", new[] { -.505f, .35f, .035f, .10f, .505f, .35f, .035f, .10f } },
            { "SedanBody", new[] { -.425f, .285f, .045f, .03f, .425f, .285f, .045f, .03f } },
            { "Sportbody", new[] { -.225f, .14f, .045f, .09f, .225f, .14f, .045f, .09f } },
            { "WagonBody", new[] { -.43f, .285f, .045f, .03f, .43f, .285f, .045f, .03f } },
            { "police_sedan", new[] { -.505f, .345f, .045f, .05f, .505f, .345f, .045f, .05f } },
            { "taxi", new[] { -.51f, .335f, .045f, .10f, .51f, .335f, .045f, .10f } },
            { "ambulance", new[] { -.45f, .28f, .05f, .30f, .45f, .28f, .05f, .30f } },
            { "postvan", new[] { -.40f, .33f, .05f, .02f, .40f, .33f, .05f, .02f } },
            { "school_bus", new[] { -.40f, .30f, .06f, .30f, .40f, .30f, .06f, .30f } },
        };

        static Mesh _drop;

        class Pipe
        {
            public Vector3 pos;
            public float k;            // толщина и длина по сравнению с обычной трубой
            public float seed;
            public Transform[] layers; // край, тело, ядро
        }

        // радиус (в радиусах трубы), длина, м
        static readonly float[] LayerR = { 3.4f, 2.3f, 1.35f };
        static readonly float[] LayerL = { 2.6f, 2.0f, 1.15f };

        readonly List<Pipe> _pipes = new List<Pipe>();
        readonly Material[] _flame = new Material[3];
        readonly List<Material> _own = new List<Material>();
        readonly List<Texture2D> _tex = new List<Texture2D>();
        CarVisual _vis;
        ParticleSystem _glow, _sparks, _lines;
        Material _groundMat, _ringMat, _trailMat;
        Transform _ring;
        Renderer _ground;
        LineRenderer[] _trails;
        float _power, _age, _ringAge = 9f, _pop, _flash, _emit, _emitLines;
        bool _was;

        /// <summary>Сила огня 0..1 — для камеры и проверок.</summary>
        public float Power => _power;

        public static NitroFx Attach(CarVisual vis, string id)
        {
            var go = new GameObject("NitroFx");
            go.transform.SetParent(vis.body, false);
            var fx = go.AddComponent<NitroFx>();
            fx.Build(vis, id);
            return fx;
        }

        // ------------------------------------------------------------------ сборка

        void Build(CarVisual vis, string id)
        {
            _vis = vis;
            float bright = Modes.Day ? 1.7f : 1f; // днём огню нужно спорить с солнцем
            _flame[0] = FlameMat(new Color(0.30f, 0.16f, 1.00f) * 1.5f * bright, new Color(0.80f, 0.10f, 0.85f) * 0.9f * bright, 0.55f, 1.0f, 0f, 3f, 2.2f, 7f);
            _flame[1] = FlameMat(new Color(0.16f, 0.55f, 1.00f) * 2.4f * bright, new Color(0.10f, 0.18f, 1.00f) * 1.2f * bright, 0.40f, 0.85f, 0f, 4f, 1.5f, 10f);
            _flame[2] = FlameMat(new Color(0.75f, 0.93f, 1.00f) * 4.5f * bright, new Color(0.20f, 0.60f, 1.00f) * 2.2f * bright, 0.15f, 0.45f, 1.5f, 5f, 1.1f, 14f);

            if (!Pipes.TryGetValue(id ?? "", out var p))
            {
                float x = Mathf.Min(0.5f, vis.size.width * 0.25f);
                p = new[] { -x, .30f, .05f, .05f, x, .30f, .05f, .05f };
            }
            int count = p.Length / 4;
            for (int i = 0; i < count; i++)
            {
                var pipe = new Pipe
                {
                    pos = new Vector3(p[i * 4], p[i * 4 + 1], -vis.size.length / 2f + p[i * 4 + 3]),
                    k = Mathf.Clamp(p[i * 4 + 2] / 0.05f, 0.8f, 1.5f) * (count == 1 ? 1.3f : 1f),
                    seed = i * 3.7f,
                    layers = new Transform[3],
                };
                for (int l = 0; l < 3; l++)
                {
                    var go = Part("Flame", Drop, _flame[l]);
                    go.transform.localPosition = pipe.pos;
                    go.SetActive(false);
                    pipe.layers[l] = go.transform;
                }
                _pipes.Add(pipe);
            }

            var dot = Own(TextureFactory.Glow(64));
            _glow = Particles("Flame", GlowMat(dot, Color.white * 2f * bright), 160, false);
            _sparks = Particles("Flame", GlowMat(dot, Color.white * 4f * bright), 300, true, 0.03f, 1f);

            // пятно света на асфальте
            _groundMat = GlowMat(dot, Color.black);
            var g = Part("Flame", CockpitMesh.Quad(1f, 1f, new Rect(0f, 0f, 1f, 1f)), _groundMat);
            g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            g.transform.localScale = new Vector3(4.6f, 7.5f, 1f);
            _ground = g.GetComponent<Renderer>();
            _ground.enabled = false;

            // ударная волна
            _ringMat = GlowMat(Own(TextureFactory.Ring(256, 5f)), Color.black);
            _ring = Part("Flame", CockpitMesh.Quad(1f, 1f, new Rect(0f, 0f, 1f, 1f)), _ringMat).transform;
            _ring.gameObject.SetActive(false);

            // следы от стоп-сигналов
            _trailMat = GlowMat(dot, new Color(1f, 0.08f, 0.06f) * 2.6f * bright);
            _trails = new LineRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Flame");
                go.transform.SetParent(transform, false);
                var t = _trails[i] = go.AddComponent<LineRenderer>();
                t.sharedMaterial = _trailMat;
                t.useWorldSpace = true;
                t.positionCount = 10;
                t.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.25f);
                t.shadowCastingMode = ShadowCastingMode.Off;
                t.receiveShadows = false;
                t.enabled = false;
            }

            // линии скорости висят на камере
            _lines = Particles("SpeedLines", GlowMat(dot, Color.white * 0.9f * bright), 200, true, 0.045f, 1f);
        }

        Material FlameMat(Color a, Color b, float wobble, float erode, float beads, float count, float soft, float flow)
        {
            var m = new Material(Resources.Load<Shader>("Flame"));
            m.SetColor("_ColA", a);
            m.SetColor("_ColB", b);
            m.SetFloat("_Wobble", wobble);
            m.SetFloat("_Erode", erode);
            m.SetFloat("_Beads", beads);
            m.SetFloat("_BeadCount", count);
            m.SetFloat("_Soft", soft);
            m.SetFloat("_Flow", flow);
            _own.Add(m);
            return m;
        }

        Material GlowMat(Texture2D tex, Color tint)
        {
            var m = new Material(Resources.Load<Shader>("Glow"));
            m.SetTexture("_MainTex", tex);
            tint.a = 1f;
            m.SetColor("_Tint", tint);
            _own.Add(m);
            return m;
        }

        Texture2D Own(Texture2D t) { _tex.Add(t); return t; }

        // имя «Flame» важно: по нему салон понимает, что это не деталь кузова
        GameObject Part(string n, Mesh mesh, Material mat)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        ParticleSystem Particles(string n, Material mat, int max, bool stretch, float velScale = 0f, float len = 1f)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = max;
            var em = ps.emission;
            em.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = velScale;
                r.lengthScale = len;
            }
            return ps;
        }

        /// <summary>«Капля» длиной 1 м и радиусом 1 м: у трубы круглая, к концу сходится в точку.</summary>
        static Mesh Drop
        {
            get
            {
                if (_drop != null) return _drop;
                const int A = 20, T = 22;
                var v = new List<Vector3>();
                var uv = new List<Vector2>();
                var tri = new List<int>();
                for (int j = 0; j <= T; j++)
                {
                    float t = j / (float)T;
                    float r = Mathf.Pow(1f - t, 0.75f) * (0.8f + 2.2f * t * (1f - t));
                    for (int i = 0; i <= A; i++)
                    {
                        float a = i / (float)A * Mathf.PI * 2f;
                        v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -t));
                        uv.Add(new Vector2(i / (float)A, t));
                    }
                }
                for (int j = 0; j < T; j++)
                for (int i = 0; i < A; i++)
                {
                    int q = j * (A + 1) + i, w = q + A + 1;
                    tri.Add(q); tri.Add(w); tri.Add(q + 1);
                    tri.Add(q + 1); tri.Add(w); tri.Add(w + 1);
                }
                _drop = new Mesh { name = "FlameDrop" };
                _drop.SetVertices(v);
                _drop.SetUVs(0, uv);
                _drop.SetTriangles(tri, 0);
                _drop.bounds = new Bounds(new Vector3(0f, 0f, -0.5f), new Vector3(3f, 3f, 1.4f));
                return _drop;
            }
        }

        void OnDestroy()
        {
            foreach (var m in _own) Destroy(m);
            foreach (var t in _tex) Destroy(t);
            if (_lines != null) Destroy(_lines.gameObject);
        }

        // ------------------------------------------------------------------ каждый кадр

        void LateUpdate()
        {
            var p = PlayerCarController.I;
            if (p == null) return;
            float dt = Time.deltaTime;
            bool on = p.NitroActive;
            if (on && !_was) Ignite();
            if (!on && _was) Backfire(p);
            _was = on;
            if (dt <= 0f) return; // пауза

            _age += dt;
            _power = Mathf.MoveTowards(_power, on ? 1f : 0f, dt * (on ? 9f : 7f));
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 4.5f);
            _pop = Mathf.MoveTowards(_pop, 0f, dt * 7f);
            float flick = 0.82f + 0.36f * Mathf.PerlinNoise(Time.time * 23f, 0.3f);

            Flames(dt, flick);
            Ring(dt);
            GroundLight(p, flick);
            Trails(p);
            Streaks(p, dt, on);
        }

        void Flames(float dt, float flick)
        {
            bool show = _power > 0.01f;
            float burst = 1f + 0.9f * _flash; // первый язык длиннее остальных
            foreach (var m in _flame) m.SetFloat("_Power", _power * (1f + _flash));
            foreach (var pipe in _pipes)
                for (int l = 0; l < 3; l++)
                {
                    var t = pipe.layers[l];
                    if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
                    if (!show) continue;
                    float n = Mathf.PerlinNoise(Time.time * 17f + l * 5f, pipe.seed);
                    float len = LayerL[l] * pipe.k * (0.78f + 0.44f * n) * burst * Mathf.Lerp(0.25f, 1f, _power);
                    float r = 0.05f * LayerR[l] * pipe.k * (0.92f + 0.16f * n);
                    t.localScale = new Vector3(r, r, len);
                }

            if (!show) return;
            _emit += dt * _power * 60f;
            while (_emit >= 1f)
            {
                _emit -= 1f;
                foreach (var pipe in _pipes)
                {
                    // сияние у среза трубы
                    _glow.Emit(new ParticleSystem.EmitParams
                    {
                        position = pipe.pos + new Vector3(0f, 0f, -0.08f), velocity = new Vector3(0f, 0f, -2f),
                        startLifetime = 0.07f, startSize = 0.6f * pipe.k * flick, startColor = new Color(0.45f, 0.7f, 1f, 0.5f),
                    }, 1);
                    // искры: от белых до синих
                    if (Random.value < 0.75f / _pipes.Count + 0.15f)
                        _sparks.Emit(new ParticleSystem.EmitParams
                        {
                            position = pipe.pos + new Vector3(0f, 0f, -0.3f) + Random.insideUnitSphere * 0.04f,
                            velocity = new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(-0.6f, 1.8f), Random.Range(-22f, -10f)),
                            startLifetime = Random.Range(0.12f, 0.32f), startSize = Random.Range(0.018f, 0.045f),
                            startColor = Color.Lerp(new Color(0.35f, 0.6f, 1f), Color.white, Random.value),
                        }, 1);
                }
            }
        }

        void Ignite()
        {
            _flash = 1f;
            _ringAge = 0f;
            SoundFx.I?.NitroStart();
            CameraFollow.I?.NitroKick();
            GameInput.Rumble(0.8f, 0.3f);
            foreach (var pipe in _pipes)
                for (int i = 0; i < 26; i++)
                    _sparks.Emit(new ParticleSystem.EmitParams
                    {
                        position = pipe.pos, velocity = new Vector3(Random.Range(-5f, 5f), Random.Range(-1f, 5f), Random.Range(-20f, -4f)),
                        startLifetime = Random.Range(0.15f, 0.45f), startSize = Random.Range(0.03f, 0.07f), startColor = new Color(0.7f, 0.88f, 1f),
                    }, 1);
        }

        /// <summary>Нитро отпустили: оранжевый хлопок из трубы.</summary>
        void Backfire(PlayerCarController p)
        {
            if (p.IsCrashed || GameManager.I == null || GameManager.I.State != GameState.Racing) return;
            _pop = 1f;
            SoundFx.I?.NitroStop();
            foreach (var pipe in _pipes)
            {
                for (int i = 0; i < 9; i++)
                    _glow.Emit(new ParticleSystem.EmitParams
                    {
                        position = pipe.pos + new Vector3(0f, 0f, -0.1f * i * 0.5f) + Random.insideUnitSphere * 0.07f,
                        velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0f, 0.8f), Random.Range(-4f, -1f)),
                        startLifetime = Random.Range(0.12f, 0.28f), startSize = Random.Range(0.3f, 0.6f) * pipe.k,
                        startColor = Color.Lerp(new Color(1f, 0.35f, 0.06f), new Color(1f, 0.75f, 0.3f), Random.value),
                    }, 1);
                for (int i = 0; i < 14; i++)
                    _sparks.Emit(new ParticleSystem.EmitParams
                    {
                        position = pipe.pos, velocity = new Vector3(Random.Range(-3f, 3f), Random.Range(-1f, 3f), Random.Range(-14f, -4f)),
                        startLifetime = Random.Range(0.15f, 0.4f), startSize = Random.Range(0.02f, 0.05f), startColor = new Color(1f, 0.6f, 0.2f),
                    }, 1);
            }
        }

        void Ring(float dt)
        {
            _ringAge += dt;
            float u = _ringAge / 0.38f;
            bool show = u < 1f;
            if (_ring.gameObject.activeSelf != show) _ring.gameObject.SetActive(show);
            if (!show) return;
            float e = 1f - (1f - u) * (1f - u);
            _ring.localPosition = new Vector3(0f, 0.55f, -_vis.size.length / 2f - 0.3f - e * 1.2f);
            _ring.localScale = Vector3.one * Mathf.Lerp(0.4f, 4.4f, e);
            _ringMat.SetColor("_Tint", new Color(0.45f, 0.75f, 1f) * (1f - u) * (1f - u) * 0.9f + new Color(0f, 0f, 0f, 1f));
        }

        /// <summary>
        /// Отблеск на асфальте. Это светящееся пятно, а не лампа: от настоящей лампы мокрая дорога
        /// даёт яркий блик далеко от огня. Лежит ровно на дороге и не наклоняется вместе с кузовом.
        /// </summary>
        void GroundLight(PlayerCarController p, float flick)
        {
            float blue = _power * flick + _flash * 1.2f;
            _ground.enabled = blue > 0.01f || _pop > 0.01f;
            if (!_ground.enabled) return;
            var car = p.transform;
            _ground.transform.SetPositionAndRotation(car.position + car.rotation * new Vector3(0f, 0.04f, -_vis.size.length / 2f - 1.5f), car.rotation * Quaternion.Euler(90f, 0f, 0f));
            Color c = _pop > blue ? new Color(1f, 0.42f, 0.12f) * _pop : new Color(0.2f, 0.42f, 1f) * blue;
            _groundMat.SetColor("_Tint", c * (Modes.Day ? 0.45f : 0.6f) + new Color(0f, 0f, 0f, 1f));
        }

        void Trails(PlayerCarController p)
        {
            bool show = _power > 0.02f;
            float L = _vis.size.length, W = _vis.size.width;
            for (int s = 0; s < 2; s++)
            {
                var t = _trails[s];
                t.enabled = show;
                if (!show) continue;
                t.widthMultiplier = 0.16f * _power;
                t.startColor = new Color(1f, 1f, 1f, 0.75f * _power);
                t.endColor = new Color(1f, 1f, 1f, 0f);
                Vector3 from = transform.TransformPoint(new Vector3((s == 0 ? -1f : 1f) * (W / 2f - 0.3f), _vis.size.height * 0.5f, -L / 2f - 0.02f));
                // машина уходит вбок — след изгибается за ней
                float bend = p.LateralVelocity / Mathf.Max(p.SpeedMs, 10f);
                for (int i = 0; i < t.positionCount; i++)
                {
                    float d = i * 0.27f * _power;
                    t.SetPosition(i, from + new Vector3(-bend * d, 0f, -d));
                }
            }
        }

        void Streaks(PlayerCarController p, float dt, bool on)
        {
            var cam = CameraFollow.I;
            if (cam == null) return;
            var t = _lines.transform;
            if (t.parent != null) t.SetParent(null, false);
            t.position = cam.transform.position;
            t.rotation = Quaternion.identity;
            if (!on || GameInput.LookBack || GameManager.I == null || GameManager.I.State != GameState.Racing) return;
            _emitLines += dt * 75f;
            while (_emitLines >= 1f)
            {
                _emitLines -= 1f;
                // кольцо вокруг камеры: центр экрана остаётся чистым
                float a = Random.Range(-0.15f, 1.15f) * Mathf.PI, r = Random.Range(4.2f, 8.5f);
                _lines.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.8f, 42f),
                    velocity = new Vector3(0f, 0f, -Mathf.Max(60f, p.SpeedMs * 1.5f)),
                    startLifetime = 0.5f, startSize = Random.Range(0.025f, 0.05f),
                    startColor = new Color(0.7f, 0.85f, 1f, Random.Range(0.15f, 0.4f)),
                }, 1);
            }
        }
    }
}
