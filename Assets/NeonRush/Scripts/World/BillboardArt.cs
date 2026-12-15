using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Картинки для больших билбордов вдоль трассы.
    /// Берёт все .png / .jpg из папки StreamingAssets/Billboards:
    ///   в проекте — Assets/StreamingAssets/Billboards,
    ///   в собранной игре — NeonRush_Data/StreamingAssets/Billboards (туда можно докидывать картинки после установки).
    /// Если картинок нет — билборды просто не строятся.
    /// </summary>
    public static class BillboardArt
    {
        public struct Entry
        {
            public Material mat;
            public float aspect; // ширина / высота
        }

        static List<Entry> _entries;

        public static IReadOnlyList<Entry> Entries
        {
            get
            {
                if (_entries == null) Load();
                return _entries;
            }
        }

        public static bool Has => Entries.Count > 0;

        public static string Folder => Path.Combine(Application.streamingAssetsPath, "Billboards");

        static void Load()
        {
            _entries = new List<Entry>();
            try
            {
                if (!Directory.Exists(Folder)) return;
                var files = new List<string>();
                foreach (var f in Directory.GetFiles(Folder))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") files.Add(f);
                }
                files.Sort();

                var shader = NeonMaterials.I != null && NeonMaterials.I.unlitShader != null
                    ? NeonMaterials.I.unlitShader
                    : Shader.Find("Universal Render Pipeline/Unlit");

                foreach (var f in files)
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = Path.GetFileNameWithoutExtension(f) };
                    if (!tex.LoadImage(File.ReadAllBytes(f), false))
                    {
                        Object.Destroy(tex);
                        continue;
                    }
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.anisoLevel = 4;
                    tex.Apply(true, true); // мип-карты, чтобы издалека не рябило; память видеокарты, не RAM

                    var m = new Material(shader) { name = "Billboard_" + tex.name };
                    m.SetTexture("_BaseMap", tex);
                    m.SetTexture("_MainTex", tex);
                    // чуть ярче белого — экран светится в ночи, но лица не «выгорают» от bloom
                    var c = new Color(1.25f, 1.25f, 1.25f, 1f);
                    m.SetColor("_BaseColor", c);
                    m.SetColor("_Color", c);
                    m.enableInstancing = true;

                    _entries.Add(new Entry { mat = m, aspect = Mathf.Clamp((float)tex.width / tex.height, 0.5f, 3f) });
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Neon Rush: не удалось загрузить картинки для билбордов: " + e.Message);
            }
        }
    }
}
