using System.Collections.Generic;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Покраска машин из гаража. Номер 0 — родной вид. У городских машин дальше 12 цветов, у спортивных — гоночные раскраски:
    /// рисунок ложится по второй развёртке (борта, верх, нос, корма), её готовит Blender/convert_sketchfab.py.
    /// </summary>
    public static class CarPaint
    {
        static readonly string[] LiveryFiles = { "", "neon_wave", "sakura", "tiger", "sky_line" };

        // у этих машин цвет кузова нарисован прямо на картинке: какой цвет менять и на каком материале
        static readonly Dictionary<string, (Color32 key, string mat)> Drawn = new Dictionary<string, (Color32, string)>
        {
            { "CompactBody", (new Color32(0, 190, 250, 255), "__Body") }, { "HatchbackBody", (new Color32(254, 232, 0, 255), "__Body_1") },
            { "WagonBody", (new Color32(91, 148, 158, 255), "__Body_8") }, { "SedanBody", (new Color32(157, 139, 42, 255), "__Body_5") },
            { "minivanbody", (new Color32(92, 0, 0, 255), "__Body_2") }, { "PickupBody", (new Color32(0, 102, 44, 255), "__Body_4") },
            { "Sportbody", (new Color32(249, 2, 2, 255), "__Body_6") }, { "postvan", (new Color32(7, 49, 107, 255), "__postvan") },
            { "taxi", (new Color32(235, 144, 27, 255), "__taxi") }, { "police_sedan", (new Color32(178, 178, 178, 255), "__police_sedan") },
            { "ambulance", (new Color32(205, 0, 8, 255), "__ambulance") }, { "school_bus", (new Color32(181, 141, 0, 255), "__schoolbus_tex") },
        };

        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static readonly Dictionary<Mesh, Mesh> LiveryMeshes = new Dictionary<Mesh, Mesh>();
        static Material _recolor;

        /// <summary>Машина из гаража в нужной краске.</summary>
        public static GameObject Build(GarageCar c, int paint)
        {
            var go = CarBuilder.BuildModel(c.model, c.sport ? null : Slot(c, paint));
            if (paint > 0)
            {
                if (c.sport) Livery(go, paint);
                else if (Drawn.ContainsKey(c.Id)) Repaint(go, c, paint);
            }
            go.GetComponent<CarVisual>().OwnTailLights();
            return go;
        }

        static Material Slot(GarageCar c, int paint)
        {
            var paints = NeonMaterials.I.carPaints;
            if (paint <= 0) return paints[(c.name.Length * 3 + c.name[0]) % paints.Length];
            string key = "color" + paint;
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(paints[0]) { name = key };
            m.SetColor("_BaseColor", Garage.PaintColor(c, paint));
            return Cache[key] = m;
        }

        static void Repaint(GameObject go, GarageCar c, int paint)
        {
            var d = Drawn[c.Id];
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.EndsWith(d.mat)) continue;
                    mats[i] = Recolored(mats[i], d.key, Garage.PaintColor(c, paint), c.Id + ":" + paint);
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static Material Recolored(Material src, Color key, Color to, string id)
        {
            if (Cache.TryGetValue(id, out var m) && m != null && m.mainTexture is RenderTexture old && old.IsCreated()) return m;
            if (_recolor == null) _recolor = new Material(Resources.Load<Shader>("Recolor"));
            var tex = src.GetTexture("_BaseMap");
            var rt = new RenderTexture(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = true, anisoLevel = 4, name = id };
            _recolor.SetColor("_Key", key.linear);
            _recolor.SetColor("_To", to.linear);
            Color.RGBToHSV(key, out _, out float sat, out _);
            _recolor.SetFloat("_Neutral", sat < 0.1f ? 1f : 0f);
            Graphics.Blit(tex, rt, _recolor);
            m = new Material(src) { name = src.name };
            m.SetTexture("_BaseMap", rt);
            return Cache[id] = m;
        }

        static void Livery(GameObject go, int paint)
        {
            var lib = ModelLibrary.I;
            string key = "livery" + paint;
            if (!Cache.TryGetValue(key, out var mat) || mat == null)
            {
                mat = new Material(NeonMaterials.I.carPaints[0]) { name = key };
                mat.SetColor("_BaseColor", Color.white);
                mat.SetTexture("_BaseMap", Resources.Load<Texture2D>("Liveries/" + LiveryFiles[paint]));
                mat.SetFloat("_Metallic", 0.05f);
                Cache[key] = mat;
            }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>();
                var mats = r.sharedMaterials;
                var subs = new List<int>();
                for (int i = 0; i < mats.Length; i++)
                    if (lib.bodyPaint.Contains(mats[i])) subs.Add(i);
                if (subs.Count == 0) continue;
                mf.sharedMesh = LiveryMesh(mf.sharedMesh, subs);
                foreach (int i in subs) mats[i] = mat;
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Та же сетка, но у крашеных деталей развёртка заменена на лист раскраски.</summary>
        static Mesh LiveryMesh(Mesh src, List<int> subs)
        {
            if (LiveryMeshes.TryGetValue(src, out var done) && done != null) return done;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<Vector4>();
            var uv = new List<Vector2>(); var uv2 = new List<Vector2>();
            src.GetVertices(v); src.GetNormals(n); src.GetTangents(t); src.GetUVs(0, uv); src.GetUVs(1, uv2);
            if (uv2.Count != v.Count) return src;
            var tris = new List<int>[src.subMeshCount];
            var other = new bool[v.Count];
            for (int s = 0; s < tris.Length; s++)
            {
                tris[s] = new List<int>();
                src.GetTriangles(tris[s], s);
                if (!subs.Contains(s)) foreach (int i in tris[s]) other[i] = true;
            }
            var copy = new Dictionary<int, int>();
            foreach (int s in subs)
                for (int k = 0; k < tris[s].Count; k++)
                {
                    int i = tris[s][k];
                    if (!copy.TryGetValue(i, out int j))
                    {
                        j = i;
                        if (other[i])
                        {
                            j = v.Count;
                            v.Add(v[i]); n.Add(n[i]); uv.Add(uv2[i]);
                            if (t.Count > 0) t.Add(t[i]);
                        }
                        else uv[i] = uv2[i];
                        copy[i] = j;
                    }
                    tris[s][k] = j;
                }
            var m = new Mesh { name = src.name + "_livery", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = tris.Length };
            m.SetVertices(v); m.SetNormals(n);
            if (t.Count == v.Count) m.SetTangents(t);
            m.SetUVs(0, uv);
            for (int s = 0; s < tris.Length; s++) m.SetTriangles(tris[s], s);
            m.RecalculateBounds();
            return LiveryMeshes[src] = m;
        }
    }
}
