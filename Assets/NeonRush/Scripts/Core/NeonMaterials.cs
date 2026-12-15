using System;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Все материалы и текстуры игры. В редакторе их создаёт меню «Neon Rush → Собрать сцену»
    /// и сохраняет в папку Assets/NeonRush/Generated. Если ассета нет — создаются на лету.
    /// </summary>
    public class NeonMaterials : ScriptableObject
    {
        public Shader litShader;
        public Shader unlitShader;

        [Header("Дорога")]
        public Material asphalt;
        public Material concrete;
        public Material ground;
        public Material water;

        [Header("Неон")]
        public Material neonCyan;
        public Material neonPink;
        public Material neonPurple;
        public Material neonYellow;
        public Material neonOrange;
        public Material lampWhite;
        public Material lampWarm;

        [Header("Реалистичный свет (v3)")]
        public Material reflector;      // катафоты на отбойниках
        public Material lightPool;      // мягкое пятно света фонаря на асфальте
        public Material lightPoolWarm;  // то же, натриевый оранжевый
        public Material signGreen;      // зелёные дорожные указатели
        public Material aviation;       // красные огни на крышах
        public Material shopWindow;     // мягкий тёплый свет витрин
        public Material[] signsV;       // вертикальные вывески с надписями (HOTEL, OCEAN…)
        public Material[] billboards;   // щиты с лицами команды (Art/Billboards)

        [Header("Карта «Острова сакуры» (картинки рисует Blender/make_sakura_art.py)")]
        public Material asphaltDay;
        public Material concreteDay;
        public Material interior;       // пластик салона
        public Material wheelLeather;   // кожа руля
        public Material wheelGrip;      // хваты руля (перфорация)
        [Header("Салон и приборы (Blender/make_cockpit_art.py)")]
        public Material dashLeather;    // кожа с зерном
        public Material dashSuede;      // замша
        public Material carbon;
        public Material stitch;         // строчка
        public Material gaugeRing;      // металл приборов
        public Material gaugeSolid;     // ровный светящийся цвет: стрелки, лампочки
        public Material gaugeTach;
        public Material gaugeSpeed;
        public Material gaugeScreen;
        public Material gaugeDigits;
        public Material gaugeIcons;
        public Material gaugeGlass;
        public Material gaugeGlassScreen;
        public Material needleShadow;
        public Material gaugeCharmPink;
        public Material gaugeCharmCyan;
        public Material mirror;
        public Texture2D hudFace;       // спидометр в углу экрана
        public Texture2D hudRing;
        public Material waterDay;
        public Material grass;
        public Material sand;
        public Material blossom;        // соцветия сакуры (с прозрачностью)
        public Material leaves;         // зелёная листва
        public Material petal;          // летящий лепесток
        public Material petalGround;    // лепестки на земле
        public Material sakuraTrunk;
        public Material roofTile;
        public Material houseWall;
        public Material redWood;
        public Material gold;
        public Material stone;
        public Material karst;          // скалы с зелёными макушками
        public Material paperLantern;
        public Material paving;
        public Material skyDay;
        public Cubemap cubeDay;

        public Material[] signsH;       // вывески магазинов (PIZZA, DINER…)

        [Header("Здания")]
        public Material[] buildings;
        public Material skyline;

        [Header("Тоннель, мост, природа")]
        public Material tunnelWall;
        public Material steel;
        public Material palmTrunk;
        public Material palmLeaf;

        [Header("Машины")]
        public Material[] carPaints;
        public Material playerPaint;
        public Material glass;
        public Material tyre;
        public Material tailLight;
        public Material headLight;
        public Material indicatorOn;
        public Material indicatorOff;
        public Material flameBlue;
        public Material sparks;

        static NeonMaterials _instance;

        public static NeonMaterials I
        {
            get
            {
                if (_instance == null)
                {
                    _instance = CreateInstance<NeonMaterials>();
                    _instance.name = "NeonMaterials (runtime)";
                    _instance.Populate(null);
                }
                return _instance;
            }
        }

        public static void SetInstance(NeonMaterials m)
        {
            if (m != null && m.asphalt != null) _instance = m;
        }

        // ---------------------------------------------------------------------
        // Создание
        // ---------------------------------------------------------------------

        /// <summary>
        /// Создаёт все материалы. persist — функция, которая сохраняет текстуру как ассет
        /// и возвращает сохранённую копию (в редакторе). В игре передаётся null.
        /// </summary>
        public void Populate(Func<Texture2D, string, Texture2D> persist)
        {
            litShader = FindShader("Universal Render Pipeline/Lit", "Standard");
            unlitShader = FindShader("Universal Render Pipeline/Unlit", "Unlit/Color");

            Texture2D Keep(Texture2D t, string n) => persist != null ? persist(t, n) : t;

            var roadTex = Keep(TextureFactory.Road(), "road");
            asphalt = Lit("Asphalt", Color.white, 0.62f, 0f);
            SetTex(asphalt, roadTex);

            concrete = Lit("Concrete", new Color(0.46f, 0.45f, 0.47f), 0.25f, 0f);
            ground = Lit("Ground", new Color(0.12f, 0.11f, 0.13f), 0.2f, 0f);
            water = Lit("Water", new Color(0.012f, 0.016f, 0.03f), 0.82f, 0f);
            // вода не отражает светлое небо целиком (иначе она «как снег»), только блики огней
            water.SetFloat("_EnvironmentReflections", 0f);
            water.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

            neonCyan = Neon("NeonCyan", new Color(0.1f, 0.85f, 1f), 2.6f);
            neonPink = Neon("NeonPink", new Color(1f, 0.15f, 0.65f), 2.6f);
            neonPurple = Neon("NeonPurple", new Color(0.6f, 0.2f, 1f), 2.6f);
            neonYellow = Neon("NeonYellow", new Color(1f, 0.8f, 0.2f), 2.2f);
            neonOrange = Neon("NeonOrange", new Color(1f, 0.45f, 0.1f), 2.2f);
            lampWhite = Neon("LampWhite", new Color(1f, 0.97f, 0.9f), 2.4f);
            lampWarm = Neon("LampWarm", new Color(1f, 0.82f, 0.6f), 6f); // яркие плафоны: bloom даёт ореол

            reflector = Neon("Reflector", new Color(1f, 0.75f, 0.35f), 1.4f);
            var glow = Keep(TextureFactory.Glow(128), "glow");
            lightPool = Additive("LightPool", new Color(1f, 0.86f, 0.66f, 0.6f), glow);
            lightPoolWarm = Additive("LightPoolWarm", new Color(1f, 0.55f, 0.2f, 0.6f), glow);
            signGreen = Lit("SignGreen", new Color(0.05f, 0.36f, 0.18f), 0.4f, 0f);
            SetEmission(signGreen, new Color(0.03f, 0.22f, 0.1f), null);
            aviation = Neon("Aviation", new Color(1f, 0.08f, 0.05f), 3f);
            shopWindow = Neon("ShopWindow", new Color(1f, 0.78f, 0.52f), 0.95f);

            buildings = new Material[3];
            Color[][] windowSets =
            {
                new[] { new Color(1f, 0.8f, 0.5f), new Color(0.6f, 0.85f, 1f) },
                new[] { new Color(0.85f, 0.92f, 1f), new Color(1f, 0.78f, 0.45f), new Color(0.4f, 0.85f, 1f) },
                new[] { new Color(1f, 0.85f, 0.6f), new Color(0.8f, 0.5f, 1f) },
            };
            for (int i = 0; i < buildings.Length; i++)
            {
                var tex = Keep(TextureFactory.Windows(1000 + i * 77, windowSets[i]), "windows" + i);
                var m = Lit("Building" + i, Color.white, 0.55f, 0.2f);
                SetTex(m, tex);
                SetEmission(m, Color.white * 1.5f, tex);
                buildings[i] = m;
            }

            var skyTex = Keep(TextureFactory.Windows(4242, new[] { new Color(1f, 0.75f, 0.5f), new Color(0.6f, 0.4f, 1f) }, 0.22f), "skyline");
            skyline = Lit("Skyline", Color.white, 0.2f, 0f);
            SetTex(skyline, skyTex);
            SetEmission(skyline, Color.white * 1.2f, skyTex);

            tunnelWall = Lit("TunnelWall", new Color(0.55f, 0.56f, 0.6f), 0.5f, 0f);
            steel = Lit("Steel", new Color(0.35f, 0.38f, 0.45f), 0.6f, 0.7f);
            palmTrunk = Lit("PalmTrunk", new Color(0.24f, 0.18f, 0.13f), 0.2f, 0f);
            palmLeaf = Lit("PalmLeaf", new Color(0.07f, 0.2f, 0.1f), 0.35f, 0f);
            SetEmission(palmLeaf, new Color(0.01f, 0.035f, 0.02f), null);

            Color[] paints =
            {
                new Color(0.75f, 0.75f, 0.78f), // серебро
                new Color(0.9f, 0.9f, 0.92f),   // белый
                new Color(0.05f, 0.05f, 0.06f), // чёрный
                new Color(0.1f, 0.2f, 0.6f),    // синий
                new Color(0.45f, 0.05f, 0.08f), // вишня
                new Color(0.85f, 0.65f, 0.1f),  // жёлтый (такси)
                new Color(0.1f, 0.35f, 0.25f),  // зелёный
                new Color(0.35f, 0.36f, 0.4f),  // графит
            };
            carPaints = new Material[paints.Length];
            for (int i = 0; i < paints.Length; i++)
                carPaints[i] = Lit("Paint" + i, paints[i], 0.8f, 0.15f);

            playerPaint = Lit("PlayerPaint", new Color(0.95f, 0.04f, 0.05f), 0.85f, 0.1f);
            glass = Lit("Glass", new Color(0.02f, 0.02f, 0.04f), 0.95f, 0.2f);
            tyre = Lit("Tyre", new Color(0.02f, 0.02f, 0.02f), 0.25f, 0f);
            tailLight = Neon("TailLight", new Color(1f, 0.05f, 0.05f), 2.6f);
            headLight = Neon("HeadLight", new Color(1f, 0.97f, 0.85f), 3f);
            indicatorOn = Neon("IndicatorOn", new Color(1f, 0.55f, 0f), 4f);
            indicatorOff = Lit("IndicatorOff", new Color(0.25f, 0.12f, 0f), 0.6f, 0f);
            flameBlue = Neon("FlameBlue", new Color(0.2f, 0.5f, 1f), 5f);
            sparks = Neon("Sparks", new Color(1f, 0.6f, 0.2f), 5f);
        }

        static Shader FindShader(string name, string fallback)
        {
            var s = Shader.Find(name);
            if (s == null) s = Shader.Find(fallback);
            return s;
        }

        Material Lit(string n, Color c, float smooth, float metal)
        {
            var m = new Material(litShader) { name = n };
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Светящийся материал без освещения: HDR-цвет даёт свечение через Bloom.</summary>
        Material Neon(string n, Color c, float intensity)
        {
            var m = new Material(unlitShader) { name = n };
            var hdr = new Color(c.r * intensity, c.g * intensity, c.b * intensity, 1f);
            m.SetColor("_BaseColor", hdr);
            m.SetColor("_Color", hdr);
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Прозрачный «добавочный» материал: светлое пятно, которое ничего не закрывает, а только подсвечивает.</summary>
        Material Additive(string n, Color c, Texture2D tex)
        {
            var m = new Material(unlitShader) { name = n };
            m.SetColor("_BaseColor", c);
            m.SetColor("_Color", c);
            SetTex(m, tex);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.enableInstancing = true;
            return m;
        }

        static void SetTex(Material m, Texture2D t)
        {
            m.SetTexture("_BaseMap", t);
            m.SetTexture("_MainTex", t);
        }

        static void SetEmission(Material m, Color c, Texture2D map)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c);
            if (map != null) m.SetTexture("_EmissionMap", map);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
    }

    /// <summary>Рисует текстуры кодом — чтобы не нужны были картинки.</summary>
    public static class TextureFactory
    {
        /// <summary>
        /// Асфальт с разметкой. По ширине текстура = вся дорога (33 м),
        /// по высоте = 18 м (повторяется вдоль трассы).
        /// </summary>
        public static Texture2D Road()
        {
            const int W = 512, H = 512;
            const float roadW = RoadConfig.RoadHalfWidth * 2f; // 33 м
            const float tileL = 18f;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "Road", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color32[W * H];
            var rnd = new System.Random(7);

            float pxPerM = W / roadW;
            float[] dashed =
            {
                RoadConfig.CarriagewayStart + RoadConfig.LaneWidth,
                RoadConfig.CarriagewayStart + RoadConfig.LaneWidth * 2,
                RoadConfig.CarriagewayStart + RoadConfig.LaneWidth * 3,
            };

            for (int y = 0; y < H; y++)
            {
                float zm = y / (float)H * tileL;
                for (int x = 0; x < W; x++)
                {
                    float xm = x / pxPerM - RoadConfig.RoadHalfWidth;
                    float ax = Mathf.Abs(xm);
                    float n = (float)rnd.NextDouble();
                    // серый асфальт (не чёрный) + тёмная накатанная колея посередине полос
                    float lanePos = Mathf.Repeat(ax - RoadConfig.CarriagewayStart, RoadConfig.LaneWidth) / RoadConfig.LaneWidth;
                    float track = (Mathf.Abs(lanePos - 0.28f) < 0.08f || Mathf.Abs(lanePos - 0.72f) < 0.08f) ? -7f : 0f;
                    byte g = (byte)Mathf.Clamp(34 + n * 12 + track, 0, 255);
                    var c = new Color32(g, g, (byte)(g + 4), 255);

                    // колея: чуть темнее посередине полос
                    // сплошные края
                    if (Mathf.Abs(ax - (RoadConfig.CarriagewayStart + 0.12f)) < 0.09f)
                        c = new Color32(230, 180, 40, 255);           // жёлтая у отбойника
                    else if (Mathf.Abs(ax - (RoadConfig.CarriagewayEnd - 0.1f)) < 0.09f)
                        c = new Color32(220, 220, 225, 255);          // белая с края
                    else
                    {
                        foreach (var d in dashed)
                        {
                            if (Mathf.Abs(ax - d) < 0.08f && zm < 6f)
                            {
                                c = new Color32(215, 215, 220, 255);
                                break;
                            }
                        }
                    }
                    px[y * W + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Фасад с окнами 8×8. Часть окон горит разными цветами.</summary>
        public static Texture2D Windows(int seed, Color[] lit, float litChance = 0.45f)
        {
            const int S = 128, cells = 8, cell = S / cells;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true)
            {
                name = "Windows" + seed,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[S * S];
            var rnd = new System.Random(seed);
            var facade = new Color32(30, 28, 36, 255);
            for (int i = 0; i < px.Length; i++) px[i] = facade;

            for (int cy = 0; cy < cells; cy++)
            for (int cx = 0; cx < cells; cx++)
            {
                Color col;
                if (rnd.NextDouble() < litChance)
                {
                    col = lit[rnd.Next(lit.Length)] * (0.55f + 0.45f * (float)rnd.NextDouble());
                }
                else
                {
                    float d = 0.07f + 0.05f * (float)rnd.NextDouble();
                    col = new Color(d, d, d * 1.25f);
                }
                var c32 = (Color32)col;
                c32.a = 255;
                for (int y = 3; y < cell - 3; y++)
                for (int x = 2; x < cell - 2; x++)
                    px[(cy * cell + y) * S + cx * cell + x] = c32;
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Кольцо для спидометра (белое, красится в UI).</summary>
        public static Texture2D Ring(int size, float thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Ring", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f - 1f;
            float inner = r - thickness;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - size * 0.5f + 0.5f, dy = y - size * 0.5f + 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Очень мягкое пятно (свет фонаря на асфальте): яркий центр, плавно гаснет к краю.</summary>
        public static Texture2D Glow(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Glow", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - r + 0.5f, dy = y - r + 0.5f;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / r);
                float a = Mathf.Pow(1f - d, 2.2f);
                if (d > 0.97f) a = 0f;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Мягкий круг (подложка, свечение).</summary>
        public static Texture2D Disc(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Disc", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - r + 0.5f, dy = y - r + 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                float a = Mathf.Clamp01((1f - d) * 3f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
