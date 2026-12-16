using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace NeonRush.EditorTools
{
    /// <summary>
    /// Подключает скачанные модели из Assets/NeonRush/Models (их готовит Blender-скрипт convert_sketchfab.py):
    /// настраивает импорт FBX и текстур, создаёт материалы URP и собирает ModelLibrary для игры.
    /// </summary>
    public static class ModelSetup
    {
        const string ModelsDir = "Assets/NeonRush/Models";
        const string Gen = "Assets/NeonRush/Generated";
        const string MatDir = Gen + "/ModelMaterials";

        [Serializable]
        class MfMat
        {
            public string name, baseMap, normalMap, emissionMap, alpha;
            public float[] baseColor, emission;
            public float metallic, smoothness;
            public bool paint;
        }

        [Serializable]
        class MfItem
        {
            public string name, display, kind, fbx, child;
            public float length, width, height, wheelRadius;
            public int tris;
        }

        [Serializable]
        class Mf
        {
            public string id, category, author, title, url, license;
            public MfItem[] items;
            public MfMat[] materials;
        }

        public static ModelLibrary Build(NeonMaterials mats)
        {
            if (!AssetDatabase.IsValidFolder(ModelsDir))
            {
                Debug.Log("Neon Rush: папки с моделями нет — машины и дома будут из коробок");
                return null;
            }
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Gen, "ModelMaterials");

            var manifests = new List<(Mf mf, string dir)>();
            foreach (var path in Directory.GetFiles(ModelsDir, "manifest.json", SearchOption.AllDirectories))
            {
                var mf = JsonUtility.FromJson<Mf>(File.ReadAllText(path));
                manifests.Add((mf, Path.GetDirectoryName(path).Replace('\\', '/')));
            }
            manifests.Sort((a, b) => string.CompareOrdinal(a.mf.id, b.mf.id));

            // --- 1. текстуры ---
            var normals = new HashSet<string>();
            foreach (var (mf, _) in manifests)
                foreach (var m in mf.materials)
                    if (!string.IsNullOrEmpty(m.normalMap)) normals.Add(m.normalMap);
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var file in Directory.GetFiles(ModelsDir + "/Textures", "*.png"))
                {
                    string p = file.Replace('\\', '/');
                    var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (imp == null) continue;
                    bool isNormal = normals.Contains("Textures/" + Path.GetFileName(p));
                    var type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    if (imp.textureType == type && imp.anisoLevel == 4 && imp.maxTextureSize == 2048) continue;
                    imp.textureType = type;
                    imp.sRGBTexture = !isNormal;
                    imp.mipmapEnabled = true;
                    imp.anisoLevel = 4;
                    imp.maxTextureSize = 2048;
                    imp.textureCompression = TextureImporterCompression.Compressed;
                    imp.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            // --- 2. материалы ---
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var paintSlot = LoadOrCreate(MatDir + "/ModelPaint.mat", lit);
            paintSlot.SetColor("_BaseColor", new Color(0.5f, 0.5f, 0.52f));
            paintSlot.SetFloat("_Smoothness", 0.8f);

            var lib = ScriptableObject.CreateInstance<ModelLibrary>();
            lib.paintSlot = paintSlot;
            var credits = new StringBuilder();
            credits.AppendLine("NEON RUSH — 3D-модели (Sketchfab, лицензия Creative Commons Attribution 4.0)");
            credits.AppendLine("https://creativecommons.org/licenses/by/4.0/");
            credits.AppendLine("Модели переведены в FBX, уменьшены текстуры, изменены материалы и положение (ночной стиль игры).");
            credits.AppendLine();

            foreach (var (mf, dir) in manifests)
            {
                credits.AppendLine($"«{mf.title}» — {mf.author} — {mf.url} — {mf.license}");

                var remap = new Dictionary<string, Material>
                {
                    { "NR_Paint", paintSlot },
                    { "NR_Glass", mats.glass },
                    { "NR_HeadLight", mats.headLight },
                    { "NR_TailLight", mats.tailLight },
                };
                foreach (var mm in mf.materials)
                {
                    if (mf.category == "streetlight" && mm.name.EndsWith("__light"))
                    {
                        remap[mm.name] = mats.lampWarm; // плафон фонаря светится
                        continue;
                    }
                    var made = MakeMaterial(mm, mf.category, lit);
                    if (mm.paint)
                    {
                        // чистый «металлик» ночью чёрный — оставляем лак с лёгким блеском
                        made.SetFloat("_Metallic", Mathf.Min(0.25f, made.GetFloat("_Metallic")));
                        made.SetFloat("_Smoothness", Mathf.Max(0.8f, made.GetFloat("_Smoothness")));
                        lib.bodyPaint.Add(made);
                    }
                    remap[mm.name] = made;
                }

                var fbxDone = new HashSet<string>();
                foreach (var it in mf.items)
                {
                    string fbx = dir + "/" + it.fbx;
                    if (fbxDone.Add(fbx)) SetupModel(fbx, remap);
                }

                foreach (var it in mf.items)
                {
                    string fbx = dir + "/" + it.fbx;
                    var go = FindPrefab(fbx, it.child);
                    if (go == null)
                    {
                        Debug.LogWarning("Neon Rush: не нашёл модель " + fbx + " / " + it.child);
                        continue;
                    }
                    var e = new ModelEntry
                    {
                        id = it.name,
                        display = it.display,
                        set = mf.id,
                        prefab = go,
                        length = it.length,
                        width = it.width,
                        height = it.height,
                        wheelRadius = it.wheelRadius,
                        kind = ParseKind(it.kind),
                    };
                    switch (mf.category)
                    {
                        case "player": lib.players.Add(e); break;
                        case "traffic": lib.traffic.Add(e); break;
                        case "building":
                            if (mf.id.StartsWith("B23") || e.height < 30f) lib.buildingsLow.Add(e);
                            else lib.buildingsTall.Add(e);
                            break;
                        case "skyline":
                            if (it.name.IndexOf("flare", StringComparison.OrdinalIgnoreCase) < 0) lib.skyline.Add(e);
                            break;
                        case "streetlight":
                            if (it.name == "polySurface102") lib.streetLights.Add(e); // высокий фонарь со стрелой
                            break;
                        case "barrier": lib.barriers.Add(e); break;
                    }
                }
            }
            credits.AppendLine();
            credits.AppendLine("Шрифт Russo One — Jovanny Lemonad — https://fonts.google.com/specimen/Russo+One — SIL Open Font License 1.1 (текст: RussoOne-OFL.txt)");
            lib.credits = credits.ToString();

            string libPath = Gen + "/ModelLibrary.asset";
            AssetDatabase.DeleteAsset(libPath);
            AssetDatabase.CreateAsset(lib, libPath);
            AssetDatabase.SaveAssets();

            // файл с авторами — в корень проекта (при сборке копируется к игре)
            string projectDir = Directory.GetParent(Application.dataPath).FullName;
            File.WriteAllText(Path.Combine(projectDir, "CREDITS.txt"), lib.credits, new UTF8Encoding(true));

            Debug.Log($"Neon Rush: модели — игрок {lib.players.Count}, трафик {lib.traffic.Count}, дома {lib.buildingsLow.Count}+{lib.buildingsTall.Count}, " +
                      $"горизонт {lib.skyline.Count}, фонари {lib.streetLights.Count}, блоки {lib.barriers.Count}");
            foreach (var e in lib.traffic)
                Debug.Log($"Neon Rush:   {e.id} {e.kind} L={e.length:0.00} W={e.width:0.00} H={e.height:0.00} r={e.wheelRadius:0.00}");
            return AssetDatabase.LoadAssetAtPath<ModelLibrary>(libPath);
        }

        static CarKind ParseKind(string s)
        {
            if (!string.IsNullOrEmpty(s) && Enum.TryParse(s, out CarKind k)) return k;
            return CarKind.Sedan;
        }

        static Material LoadOrCreate(string path, Shader shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = shader;
            m.enableInstancing = true;
            return m;
        }

        static string Safe(string n)
        {
            var sb = new StringBuilder();
            foreach (char c in n) sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            return sb.ToString();
        }

        static Texture2D Tex(string rel) =>
            string.IsNullOrEmpty(rel) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(ModelsDir + "/" + rel);

        static Material MakeMaterial(MfMat mm, string category, Shader lit)
        {
            var m = LoadOrCreate(MatDir + "/" + Safe(mm.name) + ".mat", lit);
            var bc = mm.baseColor != null && mm.baseColor.Length >= 3
                ? new Color(mm.baseColor[0], mm.baseColor[1], mm.baseColor[2], 1f)
                : Color.white;
            // в glTF цвет линейный, в материале Unity — sRGB
            m.SetColor("_BaseColor", bc.gamma);
            var baseMap = Tex(mm.baseMap);
            m.SetTexture("_BaseMap", baseMap);

            var nrm = Tex(mm.normalMap);
            m.SetTexture("_BumpMap", nrm);
            if (nrm != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");

            m.SetFloat("_Metallic", Mathf.Clamp01(mm.metallic));
            float smooth = Mathf.Clamp(mm.smoothness, 0.05f, 0.92f);
            if (category == "building" || category == "skyline") smooth = Mathf.Min(smooth, 0.35f);
            if (category == "traffic" || category == "player") smooth = Mathf.Max(smooth, 0.5f);
            m.SetFloat("_Smoothness", smooth);

            // свечение
            var emiMap = Tex(mm.emissionMap);
            Color emi = Color.black;
            Texture emiTex = null;
            if (emiMap != null)
            {
                float k = category == "skyline" ? 1.6f : 1.2f;
                emi = Color.white * (mm.emission != null && mm.emission.Length > 0 ? Mathf.Max(0.5f, mm.emission[0]) : 1f) * k;
                emiTex = emiMap;
            }
            else if (category == "building" && baseMap != null)
            {
                // ночью фасады чуть подсвечены городом — иначе в темноте их не видно
                emi = new Color(0.2f, 0.18f, 0.17f); // v3: окна и фасады заметно светятся
                emiTex = baseMap;
            }
            else if (mm.emission != null && mm.emission.Length >= 3 && Mathf.Max(mm.emission[0], mm.emission[1], mm.emission[2]) > 0.01f)
            {
                emi = new Color(mm.emission[0], mm.emission[1], mm.emission[2]);
            }
            if (emi.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emi);
                m.SetTexture("_EmissionMap", emiTex);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.SetTexture("_EmissionMap", null);
            }

            // вырезы по прозрачности (решётки, наклейки, листья)
            bool clip = mm.alpha == "clip";
            m.SetFloat("_AlphaClip", clip ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            if (clip)
            {
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            else
            {
                m.DisableKeyword("_ALPHATEST_ON");
                m.renderQueue = -1;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void SetupModel(string path, Dictionary<string, Material> remap)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null)
            {
                Debug.LogWarning("Neon Rush: нет FBX " + path);
                return;
            }
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.importAnimation = false;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.importVisibility = false;
            string pack = Path.GetFileName(Path.GetDirectoryName(path));
            imp.isReadable = pack.StartsWith("P") || pack.StartsWith("T"); // машины: из них вырезается капот для вида из салона
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in remap)
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            imp.SaveAndReimport();
        }

        static GameObject FindPrefab(string fbx, string child)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (root == null) return null;
            if (string.IsNullOrEmpty(child)) return root;
            var t = root.transform.Find(child);
            if (t != null) return t.gameObject;
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                if (tr.name == child) return tr.gameObject;
            return null;
        }
    }
}
