using System.Collections.Generic;
using UnityEngine;

namespace NeonRush
{
    public enum ZoneType { City, Embankment, Bridge, Tunnel, Skyway }

    /// <summary>Что строить в куске трассы.</summary>
    public struct ChunkSpec
    {
        public ZoneType type;
        public bool zoneStart;   // первый кусок зоны (въезд в тоннель, пилоны моста)
        public bool zoneEnd;     // последний кусок зоны (выезд из тоннеля)
        public bool landmark;    // колесо обозрения на набережной

        public string Key => $"{type}_{(zoneStart ? 1 : 0)}{(zoneEnd ? 1 : 0)}{(landmark ? 1 : 0)}";
    }

    /// <summary>
    /// Собирает кусок трассы длиной 100 м из коробок: дорога, отбойники, здания, неон, фонари.
    /// Позже коробки можно заменить готовыми 3D-моделями — логика игры от этого не изменится.
    /// </summary>
    public static partial class SegmentBuilder
    {
        const float L = RoadConfig.SegmentLength;

        public static GameObject Build(ChunkSpec spec, int seed)
        {
            var mats = NeonMaterials.I;
            var rnd = new System.Random(seed);
            var root = new GameObject("Chunk_" + spec.Key);
            var b = new MeshBatcher();
            var neon = new HashSet<Material>
            {
                mats.neonCyan, mats.neonPink, mats.neonPurple, mats.neonYellow, mats.neonOrange,
                mats.lampWhite, mats.lampWarm, mats.skyline,
                mats.reflector, mats.lightPool, mats.lightPoolWarm, mats.aviation, mats.shopWindow,
            };
            if (mats.billboards != null) neon.UnionWith(mats.billboards);
            if (mats.petalGround != null) neon.Add(mats.petalGround);
            if (mats.signsV != null) neon.UnionWith(mats.signsV);
            if (mats.signsH != null) neon.UnionWith(mats.signsH);

            Road(b, mats);
            Median(root.transform, mats);
            if (Modes.Day)
            {
                BuildSakura(spec, rnd, root.transform, b, mats);
                b.Build(root.transform, neon);
                return root;
            }

            switch (spec.type)
            {
                case ZoneType.City:
                    Ground(b, mats, -0.05f);
                    Sidewalks(b, mats);
                    CitySide(root.transform, b, mats, rnd, -1);
                    CitySide(root.transform, b, mats, rnd, +1);
                    StreetLights(root.transform, b, mats, rnd, LampKind.Warm);
                    if (rnd.NextDouble() < 0.5) OverheadBillboard(b, mats, rnd, Range(rnd, 30f, 70f));
                    else if (rnd.NextDouble() < 0.4) Gantry(b, mats, Range(rnd, 20f, 80f));
                    Barriers(root.transform, rnd);
                    Skyline(root.transform, b, mats, rnd, 160f, 2);
                    break;

                case ZoneType.Embankment:
                    Ground(b, mats, -0.05f, -1);
                    Sidewalks(b, mats);
                    CitySide(root.transform, b, mats, rnd, -1);
                    Water(b, mats, 17f, 75f, -1.2f);
                    b.AddMesh(Geo.Strip(75f, 600f, L, 1f, L, -0.05f), Vector3.zero, mats.ground);
                    Palms(b, mats, rnd, +1, 18.5f);
                    // отели и дома на другом берегу (за колесом обозрения — дальше)
                    CitySide(root.transform, b, mats, rnd, +1, spec.landmark ? 130f : 80f, true);
                    Railing(b, mats, 17.2f);
                    StreetLights(root.transform, b, mats, rnd, LampKind.Cool);
                    SkylineSide(root.transform, b, mats, rnd, +1, 380f, 4);
                    SkylineSide(root.transform, b, mats, rnd, -1, 170f, 2);
                    if (spec.landmark) FerrisWheel(root.transform, mats);
                    else if (rnd.NextDouble() < 0.6) Billboard(b, mats, rnd, 25f, 8.5f, Range(rnd, 30f, 80f), 13f, -2f);
                    break;

                case ZoneType.Bridge:
                    Water(b, mats, -600f, 600f, -22f);
                    b.Box(new Vector3(0, -1.6f, L / 2), new Vector3(RoadConfig.RoadHalfWidth * 2 + 1f, 3f, L), mats.concrete);
                    // архитектурная подсветка пролёта снизу — отдельными тёплыми прожекторами
                    for (float z = 6f; z < L; z += 12.5f)
                        foreach (int s in new[] { -1, 1 })
                            b.Box(new Vector3(s * (RoadConfig.RoadHalfWidth + 0.3f), -2.9f, z), new Vector3(0.5f, 0.3f, 0.8f), mats.lampWarm);
                    // опоры в начале каждого пролёта (и в конце моста), тросы провисают между ними
                    BridgeTowers(b, mats, 0f);
                    if (spec.zoneEnd) BridgeTowers(b, mats, L);
                    BridgeCables(b, mats);
                    SkylineSide(root.transform, b, mats, rnd, +1, 320f, 4);
                    SkylineSide(root.transform, b, mats, rnd, -1, 320f, 4);
                    break;

                case ZoneType.Tunnel:
                    Tunnel(root.transform, b, mats, spec);
                    break;

                case ZoneType.Skyway:
                    Skyway(b, mats, rnd);
                    StreetLights(root.transform, b, mats, rnd, LampKind.Sodium);
                    if (rnd.NextDouble() < 0.5) Billboard(b, mats, rnd, 25f, 9f, Range(rnd, 30f, 80f), 13f, -26f);
                    Skyline(root.transform, b, mats, rnd, 260f, 3);
                    break;
            }

            b.Build(root.transform, neon);
            return root;
        }

        // ------------------------------------------------------------------

        static void Road(MeshBatcher b, NeonMaterials m)
        {
            float hw = RoadConfig.RoadHalfWidth;
            b.AddMesh(Geo.Strip(-hw, hw, L, 1f, 18f), Vector3.zero, Modes.Day && m.asphaltDay != null ? m.asphaltDay : m.asphalt);
            // боковые отбойники
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * RoadConfig.SideBarrierX;
                b.Box(new Vector3(x, 0.4f, L / 2), new Vector3(0.4f, 0.8f, L), m.concrete);
                for (float z = 6f; z < L; z += 8f)
                    b.Box(new Vector3(x - s * 0.21f, 0.6f, z), new Vector3(0.03f, 0.07f, 0.12f), m.reflector);
            }
        }

        /// <summary>Середина дороги: бетонный отбойник, а в режиме «Встречка» — двойная сплошная.</summary>
        static void Median(Transform root, NeonMaterials m)
        {
            var b = new MeshBatcher();
            b.Box(new Vector3(0, 0.45f, L / 2), new Vector3(0.6f, 0.9f, L), Modes.Day && m.concreteDay != null ? m.concreteDay : m.concrete);
            b.Box(new Vector3(0, 0.94f, L / 2), new Vector3(0.22f, 0.08f, L), m.steel);
            for (float z = 2f; z < L; z += 8f)
            {
                b.Box(new Vector3(-0.31f, 0.62f, z), new Vector3(0.03f, 0.07f, 0.12f), m.reflector);
                b.Box(new Vector3(0.31f, 0.62f, z), new Vector3(0.03f, 0.07f, 0.12f), m.reflector);
            }
            var wall = new GameObject("Median").transform;
            wall.SetParent(root, false);
            b.Build(wall, new[] { m.reflector });

            var line = new GameObject("MedianLine").transform;
            line.SetParent(root, false);
            b.Box(new Vector3(0, 0.012f, L / 2), new Vector3(1.1f, 0.012f, L), m.ground); // закрывает полосу под отбойником
            foreach (int s in new[] { -1, 1 })
                b.Box(new Vector3(s * 0.2f, 0.022f, L / 2), new Vector3(0.15f, 0.012f, L), m.carPaints[5]);
            b.Build(line, new[] { m.ground, m.carPaints[5] });
            ApplyMode(root);
        }

        public static void ApplyMode(Transform chunk)
        {
            chunk.Find("Median").gameObject.SetActive(!Modes.OncomingRoad);
            chunk.Find("MedianLine").gameObject.SetActive(Modes.OncomingRoad);
        }

        /// <summary>Рекламный щит с картинкой из Art/Billboards. over — над дорогой, иначе сбоку на ногах.</summary>
        static void Billboard(MeshBatcher b, NeonMaterials m, System.Random rnd, float x, float y, float z, float w, float legs)
        {
            if (m.billboards == null || m.billboards.Length == 0) return;
            float h = w * 448f / 1024f;
            b.Box(new Vector3(x, y, z), new Vector3(w + 0.5f, h + 0.5f, 0.4f), m.steel);
            Sign(b, m.billboards[rnd.Next(m.billboards.Length)], new Vector3(x, y, z - 0.23f), w, h, 0f);
            float top = y - h / 2f;
            foreach (int s in new[] { -1, 1 })
            {
                float lx = x + s * w * 0.32f;
                b.Box(new Vector3(lx, (top + legs) / 2f, z + 0.1f), new Vector3(0.35f, top - legs, 0.35f), m.steel);
            }
            if (Modes.Day) return;
            for (int i = -1; i <= 1; i++) // подсветка снизу
                b.Box(new Vector3(x + i * w * 0.3f, y - h / 2f - 0.5f, z - 0.9f), new Vector3(0.6f, 0.14f, 0.25f), m.lampWarm);
        }

        /// <summary>Щит на рамке прямо над полосами игрока — мимо не проедешь.</summary>
        static void OverheadBillboard(MeshBatcher b, NeonMaterials m, System.Random rnd, float z)
        {
            if (m.billboards == null || m.billboards.Length == 0) return;
            float px = RoadConfig.SideBarrierX + 0.7f;
            foreach (int s in new[] { -1, 1 })
                b.Box(new Vector3(s * px, 5.5f, z), new Vector3(0.5f, 11f, 0.5f), m.steel);
            b.Box(new Vector3(0, 7.2f, z + 0.1f), new Vector3(px * 2f, 0.4f, 0.4f), m.steel);
            b.Box(new Vector3(0, 10.8f, z + 0.1f), new Vector3(px * 2f, 0.4f, 0.4f), m.steel);
            const float w = 11.5f, h = w * 448f / 1024f;
            b.Box(new Vector3(7.8f, 9.2f, z), new Vector3(w + 0.4f, h + 0.4f, 0.35f), m.steel);
            Sign(b, m.billboards[rnd.Next(m.billboards.Length)], new Vector3(7.8f, 9.2f, z - 0.2f), w, h, 0f);
        }

        static void Ground(MeshBatcher b, NeonMaterials m, float y, int onlySide = 0)
        {
            if (onlySide <= 0) b.AddMesh(Geo.Strip(-600f, -RoadConfig.RoadHalfWidth, L, 1f, L, y), Vector3.zero, m.ground);
            if (onlySide >= 0) b.AddMesh(Geo.Strip(RoadConfig.RoadHalfWidth, 600f, L, 1f, L, y), Vector3.zero, m.ground);
        }

        static void Sidewalks(MeshBatcher b, NeonMaterials m)
        {
            foreach (int s in new[] { -1, 1 })
                b.Box(new Vector3(s * 19f, 0.05f, L / 2), new Vector3(5f, 0.2f, L), m.concrete);
        }

        static void Water(MeshBatcher b, NeonMaterials m, float x0, float x1, float y)
        {
            b.AddMesh(Geo.Strip(x0, x1, L, 1f, L, y), Vector3.zero, m.water);
        }

        /// <summary>Ряд зданий с одной стороны дороги: плотная стена домов + второй ряд высоток позади.</summary>
        static void CitySide(Transform root, MeshBatcher b, NeonMaterials m, System.Random rnd, int side,
            float nearBase = 21f, bool tallOnly = false)
        {
            var lib = ModelLibrary.HasBuildings ? ModelLibrary.I : null;
            float yaw = side > 0 ? -90f : 90f;
            if (lib != null)
            {
                // первый ряд: дома почти вплотную друг к другу, фасадом к дороге
                float z = (float)rnd.NextDouble() * 3f - 3f;
                int guard = 0;
                while (z < L && guard++ < 40)
                {
                    var list = tallOnly || (rnd.NextDouble() > 0.68 && lib.buildingsTall.Count > 0) ? lib.buildingsTall : lib.buildingsLow;
                    if (list.Count == 0) list = lib.buildingsLow.Count > 0 ? lib.buildingsLow : lib.buildingsTall;
                    var e = ModelLibrary.Pick(list, rnd);
                    float along = e.width, mDepth = e.length;
                    float nearM = nearBase + Range(rnd, 0f, 1.2f);
                    ModelLibrary.Spawn(e, root, new Vector3(side * (nearM + mDepth / 2f), 0f, z + along / 2f), yaw);
                    ModelSigns(b, m, rnd, side, side * (nearM - 0.3f), z, along, e.height);
                    z += along + Range(rnd, 0.1f, 1.2f);
                }
                // второй ряд: высотки позади, их видно над низкими домами
                if (lib.buildingsTall.Count > 0)
                {
                    for (float z2 = Range(rnd, 0f, 20f); z2 < L; z2 += Range(rnd, 26f, 40f))
                    {
                        var e = ModelLibrary.Pick(lib.buildingsTall, rnd);
                        float x2 = side * (nearBase + 32f + Range(rnd, 0f, 18f) + e.length / 2f);
                        ModelLibrary.Spawn(e, root, new Vector3(x2, 0f, z2), yaw + rnd.Next(2) * 180f, Range(rnd, 1f, 1.5f));
                    }
                }
                return;
            }

            // запасной вариант без моделей: башни из коробок
            float zz = (float)rnd.NextDouble() * 6f;
            while (zz < L - 6f)
            {
                float depth = Range(rnd, 12f, 28f);
                if (zz + depth > L) depth = L - zz;
                float width = Range(rnd, 14f, 30f);
                float h = rnd.NextDouble() < 0.25 ? Range(rnd, 70f, 140f) : Range(rnd, 18f, 65f);
                float near = nearBase + 1.5f + Range(rnd, 0f, 6f);
                var mat = m.buildings[rnd.Next(m.buildings.Length)];
                b.TiledBox(new Vector3(side * (near + width / 2f), h / 2f, zz + depth / 2f), new Vector3(width, h, depth), 20f, mat);
                ModelSigns(b, m, rnd, side, side * (near - 0.25f), zz, depth, h);
                zz += depth + Range(rnd, 3f, 9f);
            }
        }

        static Mesh _signQuad;

        /// <summary>Вертикальный прямоугольник 1×1, лицом к −Z (надпись читается, если смотреть на него).</summary>
        static Mesh SignQuad()
        {
            if (_signQuad != null) return _signQuad;
            var q = new Mesh { name = "SignQuad" };
            q.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            q.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            q.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            q.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            q.RecalculateBounds();
            return _signQuad = q;
        }

        static void Sign(MeshBatcher b, Material mat, Vector3 center, float w, float h, float yaw)
        {
            b.Add(SignQuad(), Matrix4x4.TRS(center, Quaternion.Euler(0, yaw, 0), new Vector3(w, h, 1f)), mat);
        }

        /// <summary>Неоновые вывески с надписями на фасаде: «лезвия» поперёк фасада и вывески магазинов внизу.</summary>
        static void ModelSigns(MeshBatcher b, NeonMaterials m, System.Random rnd, int side, float faceX, float z0, float along, float h)
        {
            bool hasV = m.signsV != null && m.signsV.Length > 0;
            bool hasH = m.signsH != null && m.signsH.Length > 0;
            // вертикальная вывеска-«лезвие»: торчит из фасада к дороге, видна издалека
            if (hasV && h > 10f && rnd.NextDouble() < 0.7)
            {
                float sh = Mathf.Min(h * 0.55f, Range(rnd, 7f, 13f));
                float sw = sh / 4f;
                float y = Range(rnd, 4.5f, Mathf.Max(5f, h - sh - 1f)) + sh / 2f;
                float z = z0 + along * Range(rnd, 0.15f, 0.85f);
                var c = new Vector3(faceX - side * (sw / 2f + 0.3f), y, z);
                var mat = m.signsV[rnd.Next(m.signsV.Length)];
                b.Box(c, new Vector3(sw + 0.1f, sh + 0.1f, 0.25f), m.steel);              // короб
                Sign(b, mat, c + new Vector3(0, 0, -0.14f), sw, sh, 0f);                   // к игроку
                Sign(b, mat, c + new Vector3(0, 0, 0.14f), sw, sh, 180f);                  // обратная сторона
                b.Box(new Vector3(faceX - side * 0.15f, y, z), new Vector3(0.3f, 0.2f, 0.2f), m.steel); // крепление
            }
            // вывески магазинов на первом этаже — на фасаде, лицом к дороге
            if (hasH)
            {
                for (float z = z0 + Range(rnd, 1f, 4f); z < z0 + along - 4f; z += Range(rnd, 7f, 14f))
                {
                    if (rnd.NextDouble() < 0.35) continue;
                    float w = Range(rnd, 3.5f, 5.5f);
                    Sign(b, m.signsH[rnd.Next(m.signsH.Length)], new Vector3(faceX - side * 0.05f, 3.9f, z + w / 2f), w, w / 4f, side > 0 ? 90f : -90f);
                    // тёплый свет витрины
                    b.Box(new Vector3(faceX + side * 0.05f, 1.6f, z + w / 2f), new Vector3(0.05f, 2.2f, w * 0.9f), m.shopWindow);
                }
            }
            // авиа-огонь на высоких крышах
            if (h > 45f && rnd.NextDouble() < 0.6)
                b.Box(new Vector3(faceX + side * 4f, h + 0.6f, z0 + along / 2f), new Vector3(0.6f, 0.6f, 0.6f), m.aviation);
        }

        /// <summary>Иногда на тротуаре стоят бетонные блоки (дорожные работы).</summary>
        static void Barriers(Transform root, System.Random rnd)
        {
            var lib = ModelLibrary.I;
            if (lib == null || lib.barriers.Count == 0 || rnd.NextDouble() > 0.35) return;
            int side = rnd.NextDouble() < 0.5 ? -1 : 1;
            float z = Range(rnd, 5f, L - 20f);
            int n = rnd.Next(2, 5);
            var e = ModelLibrary.Pick(lib.barriers, rnd);
            for (int i = 0; i < n; i++)
                ModelLibrary.Spawn(e, root, new Vector3(side * 17.6f, 0.15f, z + i * (e.width + 0.15f)), 90f);
        }

        static Material PickNeon(NeonMaterials m, System.Random rnd)
        {
            switch (rnd.Next(5))
            {
                case 0: return m.neonCyan;
                case 1: return m.neonPink;
                case 2: return m.neonPurple;
                case 3: return m.neonYellow;
                default: return m.neonPink;
            }
        }

        /// <summary>Далёкие силуэты небоскрёбов с обеих сторон.</summary>
        static void Skyline(Transform root, MeshBatcher b, NeonMaterials m, System.Random rnd, float dist, int count)
        {
            SkylineSide(root, b, m, rnd, -1, dist, count);
            SkylineSide(root, b, m, rnd, +1, dist, count);
        }

        static void SkylineSide(Transform root, MeshBatcher b, NeonMaterials m, System.Random rnd, int side, float dist, int count)
        {
            var lib = ModelLibrary.I;
            for (int i = 0; i < count; i++)
            {
                // ночные небоскрёбы с горящими окнами (готовые модели)
                if (lib != null && lib.skyline.Count > 0 && rnd.NextDouble() < 0.7)
                {
                    var e = ModelLibrary.Pick(lib.skyline, rnd);
                    float sc = Range(rnd, 0.9f, 1.3f);
                    float half = Mathf.Max(e.width, e.length) * sc / 2f;
                    float sx = side * (dist + half + Range(rnd, 0f, 120f));
                    ModelLibrary.Spawn(e, root, new Vector3(sx, -20f, Range(rnd, 0f, L)), rnd.Next(4) * 90f, sc);
                    continue;
                }
                float w = Range(rnd, 25f, 60f);
                float h = Range(rnd, 60f, 230f);
                float x = side * (dist + Range(rnd, 0f, 120f));
                float z = Range(rnd, 0f, L);
                b.TiledBox(new Vector3(x, h / 2f - 20f, z), new Vector3(w, h, w), 24f, m.skyline);
                if (rnd.NextDouble() < 0.35)
                {
                    b.Box(new Vector3(x, h - 20f + 6f, z), new Vector3(0.8f, 12f, 0.8f), m.steel); // шпиль
                    b.Box(new Vector3(x, h - 20f + 12.4f, z), new Vector3(1.2f, 1.2f, 1.2f), m.aviation); // авиа-огонь
                }
            }
        }

        enum LampKind { Warm, Cool, Sodium }

        static Mesh _unitQuad;

        /// <summary>Мягкое светлое пятно на асфальте под фонарём (без настоящего источника света — дёшево).</summary>
        static void LightPool(MeshBatcher b, Material mat, float x, float z, float radius)
        {
            if (_unitQuad == null) _unitQuad = Geo.Strip(-0.5f, 0.5f, 1f, 1f, 1f, 0f);
            b.Add(_unitQuad, Matrix4x4.TRS(new Vector3(x, 0.03f, z - radius), Quaternion.identity, new Vector3(radius * 2f, 1f, radius * 2f)), mat);
        }

        static void StreetLights(Transform root, MeshBatcher b, NeonMaterials m, System.Random rnd, LampKind kind)
        {
            const float step = 25f;
            var lib = ModelLibrary.I;
            var lamp = lib != null && lib.streetLights.Count > 0 ? lib.streetLights[0] : null;
            var pool = kind == LampKind.Sodium ? m.lightPoolWarm : m.lightPool;
            var head = m.lampWarm;
            Color lightCol = kind == LampKind.Warm ? new Color(1f, 0.84f, 0.62f)
                           : kind == LampKind.Cool ? new Color(0.86f, 0.92f, 1f)
                           : new Color(1f, 0.6f, 0.25f);
            float headX = RoadConfig.SideBarrierX - 3.4f; // где висит плафон (над крайней полосой)
            for (int i = 0; i < 4; i++)
            {
                float z = i * step + 6f;
                int side = (i % 2 == 0) ? 1 : -1;
                float x = side * (RoadConfig.SideBarrierX + 0.6f);
                if (lamp != null)
                {
                    // готовый фонарь: стрела смотрит на дорогу; высота ~9 м
                    float sc = 9f / Mathf.Max(1f, lamp.height);
                    ModelLibrary.Spawn(lamp, root, new Vector3(x, 0f, z), side > 0 ? -90f : 90f, sc);
                    ModelLibrary.Spawn(lamp, root, new Vector3(-x, 0f, z + 12f), side > 0 ? 90f : -90f, sc);
                }
                else
                {
                    b.Box(new Vector3(x, 4.5f, z), new Vector3(0.22f, 9f, 0.22f), m.steel);
                    b.Box(new Vector3(x - side * 1.6f, 8.9f, z), new Vector3(3.2f, 0.18f, 0.25f), m.steel);
                    b.Box(new Vector3(x - side * 2.9f, 8.75f, z), new Vector3(1.2f, 0.12f, 0.5f), head);
                    b.Box(new Vector3(-x, 4.5f, z + 12f), new Vector3(0.22f, 9f, 0.22f), m.steel);
                    b.Box(new Vector3(-x + side * 1.6f, 8.9f, z + 12f), new Vector3(3.2f, 0.18f, 0.25f), m.steel);
                    b.Box(new Vector3(-x + side * 2.9f, 8.75f, z + 12f), new Vector3(1.2f, 0.12f, 0.5f), head);
                }
                // пятна света под КАЖДЫМ фонарём
                LightPool(b, pool, side * headX, z, 8f);
                LightPool(b, pool, -side * headX, z + 12f, 8f);

                // настоящий свет — у каждого второго (экономим видеокарту)
                if (i % 2 == 0)
                    AddLight(root, new Vector3(side * headX, 8f, z), lightCol, 22f, 6f);
            }
        }

        /// <summary>Металлические перила вдоль набережной.</summary>
        static void Railing(MeshBatcher b, NeonMaterials m, float x)
        {
            b.Box(new Vector3(x, 1.05f, L / 2), new Vector3(0.08f, 0.08f, L), m.steel);
            b.Box(new Vector3(x, 0.6f, L / 2), new Vector3(0.05f, 0.05f, L), m.steel);
            for (float z = 1f; z < L; z += 2.5f)
                b.Box(new Vector3(x, 0.55f, z), new Vector3(0.07f, 1.1f, 0.07f), m.steel);
        }

        /// <summary>П-образная рама с зелёными указателями над дорогой (как на шоссе).</summary>
        static void Gantry(MeshBatcher b, NeonMaterials m, float z)
        {
            float px = RoadConfig.SideBarrierX + 0.7f;
            const float H = 7.2f;
            foreach (int s in new[] { -1, 1 })
                b.Box(new Vector3(s * px, H / 2f, z), new Vector3(0.45f, H, 0.45f), m.steel);
            b.Box(new Vector3(0, H, z), new Vector3(px * 2f + 0.5f, 0.35f, 0.5f), m.steel);
            b.Box(new Vector3(0, H - 0.6f, z), new Vector3(px * 2f, 0.12f, 0.3f), m.steel);
            // указатели — по одному над каждым направлением; снизу маленькие лампы подсветки
            foreach (int s in new[] { -1, 1 })
            {
                float cx = s * 8f;
                b.Box(new Vector3(cx, H + 0.2f, z - 0.35f), new Vector3(7.5f, 2.6f, 0.12f), m.signGreen);
                b.Box(new Vector3(cx, H + 0.2f, z - 0.42f), new Vector3(7.1f, 0.06f, 0.02f), m.lampWhite);
                for (int k = -1; k <= 1; k++)
                    b.Box(new Vector3(cx + k * 2.4f, H - 1.2f, z - 0.8f), new Vector3(0.4f, 0.12f, 0.25f), m.lampWhite);
            }
        }

        static void AddLight(Transform root, Vector3 pos, Color c, float range, float intensity)
        {
            var go = new GameObject("PointLight");
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        static void Palms(MeshBatcher b, NeonMaterials m, System.Random rnd, int side, float x)
        {
            for (float z = Range(rnd, 2f, 8f); z < L; z += Range(rnd, 10f, 16f))
            {
                float h = Range(rnd, 7f, 11f);
                float px = side * x;
                float lean = Range(rnd, -6f, 6f);
                var trunkRot = Quaternion.Euler(0, 0, lean);
                b.Cylinder(new Vector3(px, h / 2f, z), 0.22f, h, trunkRot, m.palmTrunk);
                var top = new Vector3(px, 0, z) + trunkRot * new Vector3(0, h, 0);
                // пушистая крона: 12 листьев, каждый изогнут дугой вниз из 3 частей и сужается к концу
                for (int k = 0; k < 12; k++)
                {
                    float yaw = k * 30f + Range(rnd, -12f, 12f);
                    float pitch = Range(rnd, -15f, 10f);
                    var p = top;
                    for (int seg = 0; seg < 3; seg++)
                    {
                        float len = 1.5f - seg * 0.15f;
                        var rot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pitch + seg * 24f, 0, 0);
                        var fwd = rot * Vector3.forward;
                        b.Box(p + fwd * (len / 2f), new Vector3(0.95f - seg * 0.25f, 0.05f, len), rot, m.palmLeaf);
                        p += fwd * len;
                    }
                }
                b.Box(top, new Vector3(0.6f, 0.6f, 0.6f), trunkRot, m.palmTrunk);
            }
        }

        static void FerrisWheel(Transform root, NeonMaterials m)
        {
            var wheel = new GameObject("FerrisWheel");
            wheel.transform.SetParent(root, false);
            const float R = 30f;
            var center = new Vector3(95f, R + 6f, 55f);

            // опоры
            var legs = new MeshBatcher();
            foreach (int s in new[] { -1, 1 })
            {
                var basePos = new Vector3(center.x, 0, center.z + s * 14f);
                var dir = (center - basePos);
                var rot = Quaternion.FromToRotation(Vector3.up, dir.normalized);
                legs.Box((center + basePos) / 2f, new Vector3(1.2f, dir.magnitude, 1.2f), rot, m.steel);
            }
            legs.Build(wheel.transform);

            // вращающееся колесо
            var rotor = new GameObject("Rotor");
            rotor.transform.SetParent(wheel.transform, false);
            rotor.transform.localPosition = center;
            rotor.transform.localRotation = Quaternion.Euler(0, 90f, 0); // плоскость колеса смотрит на дорогу
            var rb = new MeshBatcher();
            const int spokes = 24;
            for (int i = 0; i < spokes; i++)
            {
                float a = i * Mathf.PI * 2f / spokes;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                var rot = Quaternion.FromToRotation(Vector3.up, dir);
                rb.Box(dir * (R / 2f), new Vector3(0.3f, R, 0.3f), rot, m.steel);
                rb.Box(dir * (R / 2f), new Vector3(0.1f, R, 0.1f), rot, m.lampWhite);
                // обод
                float a2 = (i + 1) * Mathf.PI * 2f / spokes;
                var p1 = dir * R;
                var p2 = new Vector3(Mathf.Cos(a2), Mathf.Sin(a2), 0) * R;
                var seg = p2 - p1;
                rb.Box((p1 + p2) / 2f, new Vector3(0.45f, seg.magnitude + 0.1f, 0.45f),
                    Quaternion.FromToRotation(Vector3.up, seg.normalized), m.lampWhite);
                // кабинки: тёплый свет внутри, несколько цветных
                rb.Box(p1 + Vector3.down * 1.4f, new Vector3(1.6f, 2f, 1.6f), i % 4 == 0 ? m.neonPink : (i % 4 == 2 ? m.neonCyan : m.lampWarm));
            }
            rb.Box(Vector3.zero, new Vector3(3f, 3f, 3f), m.lampWhite);
            rb.Build(rotor.transform);
            rotor.AddComponent<Rotator>().speed = new Vector3(0, 0, 4f);
        }

        static void BridgeTowers(MeshBatcher b, NeonMaterials m, float z)
        {
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * 18.5f;
                b.Box(new Vector3(x, 22f, z), new Vector3(2.2f, 50f, 2.6f), m.steel);
                // прожекторы у основания и огни по высоте опоры
                for (float y = 3f; y < 46f; y += 8f)
                    b.Box(new Vector3(x - s * 1.15f, y, z), new Vector3(0.15f, 0.4f, 0.4f), m.lampWarm);
                b.Box(new Vector3(x, 47.4f, z), new Vector3(0.8f, 0.8f, 0.8f), m.aviation);
            }
            b.Box(new Vector3(0, 44f, z), new Vector3(39f, 2f, 2f), m.steel);
        }

        /// <summary>Светящиеся тросы — веером от верха опор вниз к дороге.</summary>
        static void BridgeCables(MeshBatcher b, NeonMaterials m)
        {
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * 17.5f;
                // главный провисающий трос (парабола)
                const int n = 10;
                for (int i = 0; i < n; i++)
                {
                    float z1 = i * L / n, z2 = (i + 1) * L / n;
                    float y1 = Sag(z1), y2 = Sag(z2);
                    var p1 = new Vector3(x, y1, z1);
                    var p2 = new Vector3(x, y2, z2);
                    var d = p2 - p1;
                    b.Box((p1 + p2) / 2f, new Vector3(0.3f, d.magnitude + 0.05f, 0.3f),
                        Quaternion.FromToRotation(Vector3.up, d.normalized), m.steel);
                }
                // гирлянда огней вдоль главного троса (как на настоящих вантовых мостах)
                for (float z = 2.5f; z < L; z += 5f)
                    b.Box(new Vector3(x, Sag(z) + 0.3f, z), new Vector3(0.35f, 0.35f, 0.35f), m.lampWhite);
                // вертикальные подвесы
                for (float z = 4f; z < L; z += 8f)
                {
                    float y = Sag(z);
                    b.Box(new Vector3(x, y / 2f + 0.5f, z), new Vector3(0.06f, y - 1f, 0.06f), m.steel);
                }
            }
        }

        // трос провисает от 44 м у опоры до 6 м в середине пролёта (пролёт ~ 100 м)
        static float Sag(float z)
        {
            float t = Mathf.Abs(z - L / 2f) / (L / 2f); // 1 у краёв, 0 в середине
            return Mathf.Lerp(6f, 44f, t * t);
        }

        static void Tunnel(Transform root, MeshBatcher b, NeonMaterials m, ChunkSpec spec)
        {
            const float H = 7.6f;
            float hw = RoadConfig.RoadHalfWidth + 0.3f;
            foreach (int s in new[] { -1, 1 })
            {
                b.Box(new Vector3(s * hw, H / 2f, L / 2f), new Vector3(0.6f, H, L), m.tunnelWall);
                // аварийные огоньки на стене через 12 м вместо LED-полос
                for (float z = 4f; z < L; z += 12f)
                    b.Box(new Vector3(s * (hw - 0.32f), 1.0f, z), new Vector3(0.05f, 0.18f, 0.3f), m.reflector);
            }
            b.Box(new Vector3(0, H + 0.25f, L / 2f), new Vector3(hw * 2f + 0.6f, 0.5f, L), m.tunnelWall);

            // ряды ламп на потолке
            float[] xs = { -11f, -5f, 5f, 11f };
            for (float z = 2f; z < L; z += 6f)
                foreach (float x in xs)
                {
                    b.Box(new Vector3(x, H - 0.05f, z), new Vector3(0.6f, 0.08f, 3.2f), m.lampWhite);
                    LightPool(b, m.lightPool, x * 0.9f, z, 4.5f);
                }

            for (float z = 10f; z < L; z += 33f)
            {
                AddLight(root, new Vector3(8f, H - 1f, z), new Color(1f, 0.97f, 0.9f), 20f, 3f);
                AddLight(root, new Vector3(-8f, H - 1f, z + 16f), new Color(1f, 0.97f, 0.9f), 20f, 3f);
            }

            // портал въезда / выезда: большая стена вокруг дыры тоннеля
            void Portal(float z)
            {
                if (Modes.Day)
                {
                    // днём вместо голой стены — каменная кладка, скалы вокруг и ворота
                    b.Box(new Vector3(0, H + 2.2f, z), new Vector3(40f, 4.4f, 3f), m.stone);
                    b.Box(new Vector3(0, H + 4.6f, z - 0.3f), new Vector3(41f, 0.6f, 4f), m.roofTile);
                    foreach (int q in new[] { -1, 1 }) b.Box(new Vector3(q * (hw + 4f), H / 2f, z), new Vector3(8f, H, 3f), m.stone);
                    if (z > L / 2f) return;
                    var r = new System.Random(77);
                    foreach (int q in new[] { -1, 1 })
                    {
                        Karst(b, m, r, q * 50f, z + 14f, 25f, 62f, -3f);
                        Karst(b, m, r, q * 34f, z + 16f, 11f, 30f, -3f);
                    }
                    Karst(b, m, r, 0f, z + 33f, 24f, 48f, H);
                    Karst(b, m, r, -15f, z + 22f, 14f, 24f, H);
                    Karst(b, m, r, 17f, z + 22f, 14f, 28f, H);
                    return;
                }
                b.Box(new Vector3(0, H + 8f, z), new Vector3(90f, 16f, 3f), m.concrete);
                b.Box(new Vector3(-(hw + 22f), H / 2f, z), new Vector3(44f, H, 3f), m.concrete);
                b.Box(new Vector3(hw + 22f, H / 2f, z), new Vector3(44f, H, 3f), m.concrete);
                b.Box(new Vector3(0, H + 3.5f, z - 1.6f), new Vector3(12f, 1.8f, 0.1f), m.signGreen);
                for (int k = -1; k <= 1; k++)
                    b.Box(new Vector3(k * 4f, H + 2.3f, z - 1.9f), new Vector3(0.4f, 0.12f, 0.25f), m.lampWhite);
            }
            if (spec.zoneStart) Portal(1.5f);
            if (spec.zoneEnd) Portal(L - 1.5f);
        }

        static void Skyway(MeshBatcher b, NeonMaterials m, System.Random rnd)
        {
            const float low = -26f;
            // опоры под эстакадой
            for (float z = 12f; z < L; z += 33f)
                b.Box(new Vector3(0, low / 2f - 0.6f, z), new Vector3(6f, -low, 3f), m.concrete);
            b.Box(new Vector3(0, -1.1f, L / 2f), new Vector3(RoadConfig.RoadHalfWidth * 2f + 1f, 2f, L), m.concrete);
            // город внизу
            b.AddMesh(Geo.Strip(-600f, 600f, L, 1f, L, low), Vector3.zero, m.ground);
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 10; i++)
                {
                    float w = Range(rnd, 10f, 24f);
                    float h = Range(rnd, 6f, 22f);
                    float x = s * Range(rnd, 25f, 160f);
                    float z = Range(rnd, 0f, L);
                    b.TiledBox(new Vector3(x, low + h / 2f, z), new Vector3(w, h, w), 20f, m.buildings[rnd.Next(m.buildings.Length)]);
                }
                // огни улиц внизу
                for (int i = 0; i < 3; i++)
                {
                    float x = s * Range(rnd, 30f, 200f);
                    var lm = rnd.NextDouble() < 0.6 ? m.neonOrange : m.lampWarm;
                    for (float z = Range(rnd, 0f, 6f); z < L; z += 6f)
                        b.Box(new Vector3(x, low + 6f, z), new Vector3(0.6f, 0.3f, 0.6f), lm); // фонари улиц внизу — точками
                }
            }
        }

        static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
    }
}
