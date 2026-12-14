using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeonRush.EditorTools
{
    /// <summary>
    /// Меню «Neon Rush» в редакторе Unity:
    ///  • «Собрать сцену» — создаёт материалы, пост-обработку и готовую сцену с игрой;
    ///  • «Собрать игру (.exe)» — собирает игру для Windows в папку Build рядом с проектом.
    /// </summary>
    public static class NeonRushSetup
    {
        const string Root = "Assets/NeonRush";
        const string Gen = Root + "/Generated";
        const string ScenePath = Root + "/Scenes/NeonRush.unity";

        [MenuItem("Neon Rush/Собрать сцену", priority = 0)]
        public static void BuildSceneMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
            EditorUtility.DisplayDialog("Neon Rush",
                "Сцена готова: " + ScenePath + "\n\nНажми Play (▶) вверху редактора, чтобы играть.", "Ок");
        }

        [MenuItem("Neon Rush/Собрать игру (.exe)", priority = 20)]
        public static void BuildExeMenu()
        {
            string path = BuildExe();
            if (path != null) EditorUtility.RevealInFinder(path);
        }

        /// <summary>Для запуска из командной строки: -executeMethod NeonRush.EditorTools.NeonRushSetup.BatchSetup</summary>
        public static void BatchSetup() => BuildScene();

        /// <summary>-executeMethod NeonRush.EditorTools.NeonRushSetup.BatchBuild</summary>
        public static void BatchBuild()
        {
            BuildScene();
            if (BuildExe() == null) EditorApplication.Exit(1);
        }

        // ------------------------------------------------------------------

        public static void BuildScene()
        {
            EnsureFolder(Root, "Generated");
            EnsureFolder(Gen, "Textures");
            EnsureFolder(Gen, "Materials");
            EnsureFolder(Root, "Scenes");

            var mats = CreateMaterials();
            var models = ModelSetup.Build(mats);
            var profile = CreateVolumeProfile();
            var sky = CreateSky(out var skyCube);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // --- ночное освещение и дымка (v2: темнее и контрастнее) ---
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // v3: светлая городская ночь — окружающий свет в ~3 раза сильнее
            // v4: меньше «заливки», больше контраста — светят фонари, окна и вывески
            RenderSettings.ambientSkyColor = new Color(0.22f, 0.23f, 0.32f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.2f, 0.25f);
            RenderSettings.ambientGroundColor = new Color(0.1f, 0.09f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.34f, 0.27f, 0.4f); // дымка: даль растворяется, огни в ней светятся
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 650f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = skyCube;
            RenderSettings.reflectionIntensity = 0.9f;

            var moon = new GameObject("Moon Light");
            var ml = moon.AddComponent<Light>();
            ml.type = LightType.Directional;
            ml.color = new Color(0.85f, 0.87f, 1f);
            ml.intensity = 0.55f;
            ml.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(40f, -30f, 0f);

            // --- камера ---
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.01f, 0.01f, 0.025f);
            cam.fieldOfView = 60f;
            cam.farClipPlane = 1500f;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.transform.position = new Vector3(RoadConfig.LaneX(1), 2.4f, -6.6f);
            var follow = camGo.AddComponent<CameraFollow>();

            // --- пост-обработка ---
            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
            follow.volume = vol;

            // --- игра ---
            var game = new GameObject("Game");
            var gm = game.AddComponent<GameManager>();
            gm.materials = mats;
            gm.models = models;
            game.AddComponent<ScoreManager>();
            var road = game.AddComponent<RoadGenerator>();
            game.AddComponent<TrafficSpawner>();
            game.AddComponent<HUDController>();

            var player = new GameObject("Player");
            player.AddComponent<PlayerCarController>();
            player.AddComponent<NearMissDetector>();
            road.target = player.transform;

            EditorSceneManager.SaveScene(scene, ScenePath);

            // сцена — первая в списке сборки
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != ScenePath) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();

            AssetDatabase.SaveAssets();
            Debug.Log("Neon Rush: сцена собрана → " + ScenePath);
        }

        static string BuildExe()
        {
            string projectDir = Directory.GetParent(Application.dataPath).FullName;
            string outDir = Path.Combine(projectDir, "Build");
            string exe = Path.Combine(outDir, "NeonRush.exe");
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.Log("Neon Rush: игра собрана → " + exe);
                string credits = Path.Combine(projectDir, "CREDITS.txt");
                if (File.Exists(credits)) File.Copy(credits, Path.Combine(outDir, "CREDITS.txt"), true);
                return exe;
            }
            Debug.LogError("Neon Rush: сборка не удалась: " + report.summary.result);
            return null;
        }

        // ------------------------------------------------------------------

        static NeonMaterials CreateMaterials()
        {
            var mats = ScriptableObject.CreateInstance<NeonMaterials>();
            mats.Populate(SaveTexture);
            LoadSigns(mats);

            // каждый материал — отдельный файл .mat
            foreach (var f in typeof(NeonMaterials).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType == typeof(Material))
                {
                    var m = (Material)f.GetValue(mats);
                    if (m != null) SaveMaterial(m);
                }
                else if (f.FieldType == typeof(Material[]))
                {
                    var arr = (Material[])f.GetValue(mats);
                    if (arr != null) foreach (var m in arr) if (m != null) SaveMaterial(m);
                }
            }

            string path = Gen + "/NeonMaterials.asset";
            AssetDatabase.CreateAsset(mats, path);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<NeonMaterials>(path);
        }

        /// <summary>Вывески с надписями: картинки рисует Blender/make_signs.py, здесь из них делаются светящиеся материалы.</summary>
        static void LoadSigns(NeonMaterials mats)
        {
            const string dir = "Assets/NeonRush/Art/Signs";
            var v = new System.Collections.Generic.List<Material>();
            var h = new System.Collections.Generic.List<Material>();
            if (AssetDatabase.IsValidFolder(dir))
            {
                foreach (var f in Directory.GetFiles(dir, "*.png"))
                {
                    string p = f.Replace('\\', '/');
                    var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (imp != null && (imp.wrapMode != TextureWrapMode.Clamp || imp.maxTextureSize != 512))
                    {
                        imp.wrapMode = TextureWrapMode.Clamp;
                        imp.maxTextureSize = 512;
                        imp.anisoLevel = 4;
                        imp.SaveAndReimport();
                    }
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                    if (tex == null) continue;
                    var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = Path.GetFileNameWithoutExtension(p) };
                    m.SetTexture("_BaseMap", tex);
                    m.SetColor("_BaseColor", new Color(2.6f, 2.6f, 2.6f, 1f)); // HDR — буквы светятся через bloom
                    m.enableInstancing = true;
                    (Path.GetFileName(p).StartsWith("signV") ? v : h).Add(m);
                }
            }
            mats.signsV = v.ToArray();
            mats.signsH = h.ToArray();
        }

        static void SaveMaterial(Material m)
        {
            string path = Gen + "/Materials/" + m.name + ".mat";
            AssetDatabase.CreateAsset(m, path);
        }

        static Texture2D SaveTexture(Texture2D tex, string name)
        {
            string path = Gen + "/Textures/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 8;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            Object.DestroyImmediate(tex);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static VolumeProfile CreateVolumeProfile()
        {
            string path = Gen + "/NeonVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(false);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }

            var bloom = Add<Bloom>();
            bloom.intensity.Override(0.75f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.78f);

            var tone = Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);

            var color = Add<ColorAdjustments>();
            color.postExposure.Override(0.8f);
            color.contrast.Override(18f);
            color.saturation.Override(4f);

            // тени — в сине-фиолетовый, света — в тёплый («киношная» ночь)
            var split = Add<SplitToning>();
            split.shadows.Override(new Color(0.48f, 0.47f, 0.56f));
            split.highlights.Override(new Color(0.6f, 0.55f, 0.5f));
            split.balance.Override(-10f);

            var vig = Add<Vignette>();
            vig.intensity.Override(0.3f);
            vig.color.Override(new Color(0.08f, 0f, 0.12f));
            vig.smoothness.Override(0.45f);

            var ca = Add<ChromaticAberration>();
            ca.intensity.Override(0f);

            var mb = Add<MotionBlur>();
            mb.intensity.Override(0.1f);
            mb.quality.Override(MotionBlurQuality.Medium);

            var ld = Add<LensDistortion>();
            ld.intensity.Override(0f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ------------------------------------------------------------------
        // Ночное небо: градиент, звёзды, луна, облака у горизонта
        // ------------------------------------------------------------------
        static readonly Color SkyHorizon = new Color(0.48f, 0.30f, 0.56f);   // #7A4C8F
        static readonly Vector3 MoonDir = new Vector3(0.32f, 0.36f, 0.88f).normalized;

        static Color SkyColor(Vector3 d, bool details)
        {
            float h = d.y;
            var zenith = new Color(0.105f, 0.118f, 0.275f);   // #1B1E46
            var middle = new Color(0.227f, 0.18f, 0.43f);     // #3A2E6E
            var glow = new Color(0.69f, 0.38f, 0.6f);         // #B0609A — засветка города у горизонта
            Color c;
            if (h < 0f) c = Color.Lerp(SkyHorizon, new Color(0.16f, 0.11f, 0.2f), Mathf.Clamp01(-h * 4f));
            else
            {
                float t = Mathf.Clamp01(h * 2.0f);
                c = t < 0.35f ? Color.Lerp(SkyHorizon, middle, t / 0.35f) : Color.Lerp(middle, zenith, Mathf.Pow((t - 0.35f) / 0.65f, 0.8f));
                c = Color.Lerp(c, glow, Mathf.Exp(-h * 22f) * 0.6f);
            }
            // луна и ореол
            float md = Vector3.Dot(d, MoonDir);
            float ang = Mathf.Acos(Mathf.Clamp(md, -1f, 1f)) * Mathf.Rad2Deg;
            c += new Color(0.35f, 0.38f, 0.55f) * Mathf.Exp(-ang / 5f) * 0.3f;
            if (!details) return c;

            if (h > 0f)
            {
                // облака: тёмные полосы, снизу подсвечены городом
                float lon = Mathf.Atan2(d.x, d.z);
                float n = Mathf.PerlinNoise(lon * 3.0f + 20f, h * 14f) * 0.6f + Mathf.PerlinNoise(lon * 9f + 5f, h * 40f) * 0.4f;
                float band = Mathf.Clamp01((n - 0.48f) * 3f) * Mathf.Clamp01(1f - h * 2.2f);
                // облака сиреневые, снизу подсвечены городом розовым
                var cloud = Color.Lerp(new Color(0.35f, 0.25f, 0.47f), new Color(0.6f, 0.35f, 0.56f), Mathf.Exp(-h * 6f));
                c = Color.Lerp(c, cloud, band * 0.75f);

                // звёзды (меньше у горизонта и за облаками)
                var p = d * 900f;
                int ix = Mathf.FloorToInt(p.x), iy = Mathf.FloorToInt(p.y), iz = Mathf.FloorToInt(p.z);
                uint hsh = (uint)(ix * 73856093) ^ (uint)(iy * 19349663) ^ (uint)(iz * 83492791);
                hsh ^= hsh >> 13; hsh *= 0x5bd1e995; hsh ^= hsh >> 15;
                float r = (hsh & 0xFFFF) / 65535f;
                if (r > 0.9994f) // город засвечивает небо — звёзд мало, только высоко
                {
                    float b = (r - 0.9994f) / 0.0006f;
                    float vis = Mathf.Clamp01((h - 0.3f) * 3f) * (1f - band) * 0.6f;
                    var tint = ((hsh >> 16) & 3) == 0 ? new Color(0.8f, 0.85f, 1f) : new Color(1f, 0.95f, 0.88f);
                    c += tint * (0.25f + b * 0.75f) * vis;
                }
            }
            // диск луны
            if (ang < 1.3f)
            {
                float edge = Mathf.Clamp01((1.3f - ang) / 0.25f);
                float crater = 0.85f + 0.15f * Mathf.PerlinNoise(d.x * 300f, d.y * 300f);
                c = Color.Lerp(c, new Color(1f, 0.97f, 0.9f) * crater, edge);
            }
            return c;
        }

        static Material CreateSky(out Cubemap cube)
        {
            const int W = 2048, H = 1024;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float lat = (y + 0.5f) / H * Mathf.PI - Mathf.PI / 2f;
                for (int x = 0; x < W; x++)
                {
                    // как в Skybox/Panoramic: середина картинки — направление +Z
                    float lon = (0.5f - (x + 0.5f) / W) * 2f * Mathf.PI;
                    var d = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
                    var c = SkyColor(d, true);
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            string texPath = Gen + "/Textures/night_sky.png";
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.mipmapEnabled = false;
            imp.wrapModeU = TextureWrapMode.Repeat;
            imp.wrapModeV = TextureWrapMode.Clamp;
            imp.maxTextureSize = 2048;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            var skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            string matPath = Gen + "/Materials/NightSky.mat";
            AssetDatabase.DeleteAsset(matPath);
            var mat = new Material(Shader.Find("Skybox/Panoramic"));
            mat.SetTexture("_MainTex", skyTex);
            mat.SetFloat("_Mapping", 1f);
            mat.SetFloat("_ImageType", 0f);
            mat.SetFloat("_Exposure", 1.0f);
            mat.SetFloat("_Rotation", 0f);
            AssetDatabase.CreateAsset(mat, matPath);

            // маленький кубмап неба — для отражений на машинах
            const int S = 64;
            cube = new Cubemap(S, TextureFormat.RGBA32, false);
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            var fp = new Color[S * S];
            foreach (var f in faces)
            {
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                    Vector3 d;
                    switch (f)
                    {
                        case CubemapFace.PositiveX: d = new Vector3(1, -v, -u); break;
                        case CubemapFace.NegativeX: d = new Vector3(-1, -v, u); break;
                        case CubemapFace.PositiveY: d = new Vector3(u, 1, v); break;
                        case CubemapFace.NegativeY: d = new Vector3(u, -1, -v); break;
                        case CubemapFace.PositiveZ: d = new Vector3(u, -v, 1); break;
                        default: d = new Vector3(-u, -v, -1); break;
                    }
                    var c = SkyColor(d.normalized, false) * 1.2f;
                    c.a = 1f;
                    fp[y * S + x] = c;
                }
                cube.SetPixels(fp, f);
            }
            cube.Apply();
            string cubePath = Gen + "/Textures/night_sky_cube.asset";
            AssetDatabase.DeleteAsset(cubePath);
            AssetDatabase.CreateAsset(cube, cubePath);
            cube = AssetDatabase.LoadAssetAtPath<Cubemap>(cubePath);
            return AssetDatabase.LoadAssetAtPath<Material>(matPath);
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
