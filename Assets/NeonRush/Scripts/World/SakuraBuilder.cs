using System.Collections.Generic;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Карта «Острова сакуры»: аллея сакуры с домиками, берег с островами, красный мост,
    /// горный тоннель и зелёная долина с пагодами. Куски по 100 м, как и в ночном городе.
    /// </summary>
    public static partial class SegmentBuilder
    {
        const int Variants = 5;
        static Mesh[] _canopy, _trunk, _karst;
        static Mesh _lantern;

        static void BuildSakura(ChunkSpec spec, System.Random rnd, Transform root, MeshBatcher b, NeonMaterials m)
        {
            Prepare();
            switch (spec.type)
            {
                case ZoneType.City: Avenue(spec, rnd, b, m); break;
                case ZoneType.Embankment: Coast(spec, rnd, b, m); break;
                case ZoneType.Bridge: RedBridge(spec, rnd, b, m); break;
                case ZoneType.Tunnel:
                    Tunnel(root, b, m, spec);
                    Grass(b, m, -0.4f);
                    for (int s = -1; s <= 1; s += 2)
                        for (int i = 0; i < 4; i++)
                            Karst(b, m, rnd, s * Range(rnd, 62f, 110f), Range(rnd, 0f, L), Range(rnd, 34f, 50f), Range(rnd, 45f, 110f), -3f);
                    break;
                default: Valley(spec, rnd, b, m); break;
            }
        }

        // ------------------------------------------------------------------ районы

        static void Avenue(ChunkSpec spec, System.Random rnd, MeshBatcher b, NeonMaterials m)
        {
            Grass(b, m, -0.04f);
            for (int s = -1; s <= 1; s += 2)
            {
                SideWalk(b, m, s);
                // два ряда сакуры: ближний нависает над дорогой
                for (float z = 4f; z < L; z += 11f)
                    Sakura(b, m, rnd, s * Range(rnd, 18.6f, 19.6f), z + Range(rnd, -1f, 1f), Range(rnd, 1.15f, 1.45f));
                for (float z = 9f; z < L; z += 15f)
                    if (rnd.NextDouble() < 0.7) Sakura(b, m, rnd, s * Range(rnd, 27f, 31f), z, Range(rnd, 0.9f, 1.3f));
                for (float z = 9.5f; z < L; z += 22f) StoneLantern(b, m, s * 17.2f, z);

                // домики с изогнутыми крышами
                float hz = Range(rnd, 0f, 8f);
                while (hz < L - 8f)
                {
                    float w = Range(rnd, 11f, 17f);
                    float d = Range(rnd, 9f, 13f);
                    House(b, m, s * (39f + d / 2f), hz + w / 2f, d, w, rnd.NextDouble() < 0.45 ? 2 : 1);
                    hz += w + Range(rnd, 4f, 10f);
                }
                for (int i = 0; i < 6; i++) Tree(b, m, rnd, s * Range(rnd, 58f, 85f), Range(rnd, 0f, L), Range(rnd, 1.6f, 2.6f));
                for (int i = 0; i < 3; i++)
                    Karst(b, m, rnd, s * Range(rnd, 170f, 380f), Range(rnd, 0f, L), Range(rnd, 30f, 60f), Range(rnd, 60f, 170f), -4f);
            }
            if (spec.zoneStart) Torii(b, m, 26f);
            else if (rnd.NextDouble() < 0.45) Garland(b, m, Range(rnd, 35f, 65f));
            else if (rnd.NextDouble() < 0.6) OverheadBillboard(b, m, rnd, Range(rnd, 40f, 60f));
            if (rnd.NextDouble() < 0.4) Pagoda(b, m, (rnd.NextDouble() < 0.5 ? -1 : 1) * Range(rnd, 66f, 80f), Range(rnd, 25f, 75f), 9f, 5, 0f);
        }

        static void Coast(ChunkSpec spec, System.Random rnd, MeshBatcher b, NeonMaterials m)
        {
            // слева — склон с домами, справа — пляж, море и острова
            b.AddMesh(Geo.Strip(-600f, -RoadConfig.RoadHalfWidth, L, 48f, 12f, -0.04f), Vector3.zero, m.grass);
            SideWalk(b, m, -1);
            SideWalk(b, m, 1);
            b.Box(new Vector3(21.4f, -1.2f, L / 2f), new Vector3(0.8f, 2.8f, L), m.stone);
            b.Box(new Vector3(34f, -2.6f, L / 2f), new Vector3(27f, 1f, L), Quaternion.Euler(0, 0, -5f), m.sand);
            Sea(b, m, 24f, 1100f, -3f);

            for (float z = 5f; z < L; z += 12.5f)
            {
                Sakura(b, m, rnd, -Range(rnd, 18.6f, 19.8f), z, Range(rnd, 1.1f, 1.4f));
                if (rnd.NextDouble() < 0.45) Sakura(b, m, rnd, Range(rnd, 19f, 19.8f), z + 5f, Range(rnd, 0.9f, 1.15f));
            }
            float hz = 4f;
            while (hz < L - 10f)
            {
                float w = Range(rnd, 11f, 16f);
                House(b, m, -Range(rnd, 36f, 42f), hz + w / 2f, 11f, w, rnd.NextDouble() < 0.5 ? 2 : 1);
                hz += w + Range(rnd, 6f, 16f);
            }
            for (int i = 0; i < 7; i++) Tree(b, m, rnd, -Range(rnd, 56f, 95f), Range(rnd, 0f, L), Range(rnd, 1.6f, 2.8f));
            for (int i = 0; i < 3; i++) Karst(b, m, rnd, -Range(rnd, 150f, 330f), Range(rnd, 0f, L), Range(rnd, 35f, 60f), Range(rnd, 70f, 160f), -4f);

            Island(b, m, rnd, spec.landmark ? 95f : Range(rnd, 110f, 190f), 50f, spec.landmark ? 34f : Range(rnd, 20f, 32f), spec.landmark || rnd.NextDouble() < 0.4);
            for (int i = 0; i < 4; i++)
                Karst(b, m, rnd, Range(rnd, 200f, 640f), Range(rnd, 0f, L), Range(rnd, 16f, 45f), Range(rnd, 35f, 150f), -6f);
            for (int i = 0; i < 4; i++)
                Rock(b, m, rnd, Range(rnd, 44f, 70f), Range(rnd, 0f, L), Range(rnd, 1.5f, 4f), -3.4f);
            if (!spec.landmark && rnd.NextDouble() < 0.5) Billboard(b, m, rnd, 31f, 7.5f, Range(rnd, 30f, 80f), 13f, -3f);
            if (spec.zoneStart) Torii(b, m, 20f);
        }

        static void RedBridge(ChunkSpec spec, System.Random rnd, MeshBatcher b, NeonMaterials m)
        {
            Sea(b, m, -1100f, 1100f, -22f);
            b.Box(new Vector3(0, -1.2f, L / 2f), new Vector3(RoadConfig.RoadHalfWidth * 2f + 3f, 2.2f, L), m.redWood);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 17.6f;
                // перила: красные столбики с золотыми макушками
                b.Box(new Vector3(x, 1.25f, L / 2f), new Vector3(0.22f, 0.22f, L), m.redWood);
                b.Box(new Vector3(x, 0.6f, L / 2f), new Vector3(0.14f, 0.14f, L), m.redWood);
                for (float z = 2.5f; z < L; z += 5f)
                {
                    b.Box(new Vector3(x, 0.8f, z), new Vector3(0.34f, 1.6f, 0.34f), m.redWood);
                    b.Add(Geo.Sphere, Matrix4x4.TRS(new Vector3(x, 1.75f, z), Quaternion.identity, Vector3.one * 0.42f), m.gold);
                }
            }
            Torii(b, m, 0f, 1.35f, 20.5f);
            if (spec.zoneEnd) Torii(b, m, L, 1.35f, 20.5f);
            BridgeCables(b, m);
            for (int s = -1; s <= 1; s += 2)
            {
                Island(b, m, rnd, s * Range(rnd, 75f, 170f), Range(rnd, 25f, 75f), Range(rnd, 22f, 36f), rnd.NextDouble() < 0.55, -22f);
                for (int i = 0; i < 5; i++)
                    Karst(b, m, rnd, s * Range(rnd, 190f, 620f), Range(rnd, 0f, L), Range(rnd, 18f, 50f), Range(rnd, 50f, 190f), -26f);
            }
        }

        static void Valley(ChunkSpec spec, System.Random rnd, MeshBatcher b, NeonMaterials m)
        {
            const float low = -9f;
            b.AddMesh(Geo.Strip(-600f, 600f, L, 100f, 12f, low), Vector3.zero, m.grass);
            b.Box(new Vector3(0, -0.9f, L / 2f), new Vector3(RoadConfig.RoadHalfWidth * 2f + 1f, 1.7f, L), m.stone);
            for (float z = 16f; z < L; z += 34f) b.Box(new Vector3(0, low / 2f - 0.6f, z), new Vector3(26f, -low, 3f), m.stone);
            for (int s = -1; s <= 1; s += 2)
            {
                // рисовые террасы с водой
                for (int i = 0; i < 5; i++)
                {
                    float x = s * (34f + i * 15f), y = low + 0.5f + i * 1.7f;
                    b.Box(new Vector3(x, y - 1.2f, L / 2f), new Vector3(15f, 3.4f, L), m.grass);
                    if (i % 2 == 0)
                        b.Box(new Vector3(x - s * 0.8f, y + 0.52f, L / 2f + Range(rnd, -8f, 8f)), new Vector3(10.5f, 0.06f, L * 0.72f), m.waterDay);
                }
                for (int i = 0; i < 6; i++) Sakura(b, m, rnd, s * Range(rnd, 22f, 27f), Range(rnd, 2f, L - 2f), Range(rnd, 1.3f, 1.9f), low);
                for (int i = 0; i < 9; i++) Tree(b, m, rnd, s * Range(rnd, 105f, 160f), Range(rnd, 0f, L), Range(rnd, 2f, 3.4f), -2f);
                for (int i = 0; i < 2; i++) House(b, m, s * Range(rnd, 64f, 92f), 20f + i * 50f + Range(rnd, 0f, 14f), 11f, 14f, 1 + rnd.Next(2), -2f);
                for (int i = 0; i < 4; i++)
                    Karst(b, m, rnd, s * Range(rnd, 190f, 520f), Range(rnd, 0f, L), Range(rnd, 35f, 70f), Range(rnd, 80f, 220f), -10f);
            }
            if (rnd.NextDouble() < 0.5) Pagoda(b, m, (rnd.NextDouble() < 0.5 ? -1 : 1) * 49f, Range(rnd, 30f, 70f), 12f, 7, -6f);
            else Billboard(b, m, rnd, 26f, 8.5f, Range(rnd, 30f, 80f), 13f, low);
        }

        // ------------------------------------------------------------------ детали

        static void Grass(MeshBatcher b, NeonMaterials m, float y)
        {
            foreach (int s in new[] { -1, 1 })
                b.AddMesh(Geo.Strip(s < 0 ? -600f : RoadConfig.RoadHalfWidth, s < 0 ? -RoadConfig.RoadHalfWidth : 600f, L, 48f, 12f, y), Vector3.zero, m.grass);
        }

        static void Sea(MeshBatcher b, NeonMaterials m, float x0, float x1, float y) =>
            b.AddMesh(Geo.Strip(x0, x1, L, (x1 - x0) / 25f, 25f, y), Vector3.zero, m.waterDay);

        static void SideWalk(MeshBatcher b, NeonMaterials m, int s)
        {
            float x0 = RoadConfig.RoadHalfWidth, x1 = 21f;
            b.AddMesh(Geo.Strip(s < 0 ? -x1 : x0, s < 0 ? -x0 : x1, L, 1.5f, 3f, 0.14f), Vector3.zero, m.paving);
            b.AddMesh(Geo.Strip(s < 0 ? -x1 : x0, s < 0 ? -x0 : x1, L, 0.6f, 7.5f, 0.16f), Vector3.zero, m.petalGround);
            b.AddMesh(Geo.Strip(s < 0 ? -RoadConfig.SideBarrierX : 12f, s < 0 ? -12f : RoadConfig.SideBarrierX, L, 0.5f, 7.5f, 0.015f), Vector3.zero, m.petalGround);
        }

        static void Sakura(MeshBatcher b, NeonMaterials m, System.Random rnd, float x, float z, float scale, float y = 0f)
        {
            int i = rnd.Next(Variants);
            var t = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, Range(rnd, 0f, 360f), 0), Vector3.one * scale);
            b.Add(_trunk[i], t, m.sakuraTrunk);
            b.Add(_canopy[i], t, m.blossom);
        }

        static void Tree(MeshBatcher b, NeonMaterials m, System.Random rnd, float x, float z, float scale, float y = 0f)
        {
            int i = rnd.Next(Variants);
            var t = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, Range(rnd, 0f, 360f), 0), new Vector3(scale, scale * 1.15f, scale));
            b.Add(_trunk[i], t, m.sakuraTrunk);
            b.Add(_canopy[i], t, m.leaves);
        }

        static void Karst(MeshBatcher b, NeonMaterials m, System.Random rnd, float x, float z, float r, float h, float y) =>
            b.Add(_karst[rnd.Next(Variants)], Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, Range(rnd, 0f, 360f), 0), new Vector3(r, h, r)), m.karst);

        static void Rock(MeshBatcher b, NeonMaterials m, System.Random rnd, float x, float z, float r, float y) =>
            b.Add(_karst[rnd.Next(Variants)], Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, Range(rnd, 0f, 360f), 0), new Vector3(r, r * 0.9f, r)), m.stone);

        static void Island(MeshBatcher b, NeonMaterials m, System.Random rnd, float x, float z, float r, bool pagoda, float sea = -3f)
        {
            // пляж — плоский купол, сверху зелёный холм
            b.Add(Geo.Sphere, Matrix4x4.TRS(new Vector3(x, sea, z), Quaternion.identity, new Vector3(r * 2.3f, 3f, r * 2.1f)), m.sand);
            b.Add(Geo.Sphere, Matrix4x4.TRS(new Vector3(x, sea, z), Quaternion.identity, new Vector3(r * 1.8f, r * 0.42f, r * 1.65f)), m.grass);
            float top = sea + r * 0.2f;
            for (int i = 0; i < 9; i++)
            {
                float a = Range(rnd, 0f, 6.28f), q = r * Range(rnd, 0.35f, 0.75f);
                float y = sea + r * 0.21f * Mathf.Sqrt(Mathf.Max(0f, 1f - q * q / (r * r * 0.74f))) - 0.3f;
                if (i < 6) Sakura(b, m, rnd, x + Mathf.Cos(a) * q, z + Mathf.Sin(a) * q * 0.9f, Range(rnd, 1.3f, 2f), y);
                else Tree(b, m, rnd, x + Mathf.Cos(a) * q, z + Mathf.Sin(a) * q * 0.9f, Range(rnd, 1.3f, 2f), y);
            }
            if (pagoda) Pagoda(b, m, x, z, r * 0.3f, 5, top - 0.6f);
            else Karst(b, m, rnd, x + r * 0.2f, z + r * 0.2f, r * 0.45f, r * Range(rnd, 0.9f, 1.8f), sea);
            for (int i = 0; i < 4; i++)
            {
                float a = Range(rnd, 0f, 6.28f);
                Rock(b, m, rnd, x + Mathf.Cos(a) * r * 1.15f, z + Mathf.Sin(a) * r * 1.05f, Range(rnd, 1.5f, 3.5f), sea - 0.6f);
            }
        }

        /// <summary>Красные ворота тории над всей дорогой.</summary>
        static void Torii(MeshBatcher b, NeonMaterials m, float z, float k = 1f, float px = 18.2f)
        {
            float H = 11.5f * k;
            foreach (int s in new[] { -1, 1 })
            {
                b.Cylinder(new Vector3(s * px, H / 2f, z), 0.75f * k, H, Quaternion.Euler(0, 0, s * 1.5f), m.redWood);
                b.Cylinder(new Vector3(s * (px + 0.15f), 0.6f, z), 1.0f * k, 1.6f, Quaternion.identity, m.tyre);
            }
            b.Box(new Vector3(0, H - 2.4f * k, z), new Vector3(px * 2f + 5f, 0.85f * k, 0.7f * k), m.redWood);
            b.Box(new Vector3(0, H - 1.2f * k, z), new Vector3(1.4f, 1.6f * k, 0.5f * k), m.redWood);
            b.Box(new Vector3(0, H - 1.2f * k, z - 0.3f * k), new Vector3(1.0f, 1.2f * k, 0.1f), m.gold);
            // верхняя балка изогнута: концы приподняты
            const int n = 8;
            float half = px + 4.5f;
            for (int i = 0; i < n; i++)
            {
                float x1 = Mathf.Lerp(-half, half, i / (float)n), x2 = Mathf.Lerp(-half, half, (i + 1f) / n);
                float Y(float x) => H + 0.2f + 1.5f * k * Mathf.Pow(Mathf.Abs(x) / half, 2.6f);
                var p1 = new Vector3(x1, Y(x1), z);
                var p2 = new Vector3(x2, Y(x2), z);
                var rot = Quaternion.FromToRotation(Vector3.right, p2 - p1);
                float len = (p2 - p1).magnitude + 0.12f;
                b.Box((p1 + p2) / 2f, new Vector3(len, 0.9f * k, 1.1f * k), rot, m.redWood);
                b.Box((p1 + p2) / 2f + Vector3.up * 0.62f * k, new Vector3(len, 0.4f * k, 1.6f * k), rot, m.tyre);
            }
        }

        static void StoneLantern(MeshBatcher b, NeonMaterials m, float x, float z)
        {
            b.Box(new Vector3(x, 0.25f, z), new Vector3(0.7f, 0.25f, 0.7f), m.stone);
            b.Cylinder(new Vector3(x, 0.9f, z), 0.14f, 1.2f, Quaternion.identity, m.stone);
            b.Box(new Vector3(x, 1.52f, z), new Vector3(0.62f, 0.12f, 0.62f), m.stone);
            b.Box(new Vector3(x, 1.8f, z), new Vector3(0.4f, 0.42f, 0.4f), m.houseWall);
            b.AddMesh(RoofMesh(0.45f, 0.45f, 0.28f, 0.4f, 0.1f), new Vector3(x, 2.0f, z), m.stone);
        }

        /// <summary>Гирлянда красных бумажных фонариков поперёк дороги.</summary>
        static void Garland(MeshBatcher b, NeonMaterials m, float z)
        {
            const float px = 17.4f;
            foreach (int s in new[] { -1, 1 })
            {
                b.Cylinder(new Vector3(s * px, 4.9f, z), 0.16f, 9.8f, Quaternion.identity, m.redWood);
                b.Add(Geo.Sphere, Matrix4x4.TRS(new Vector3(s * px, 9.9f, z), Quaternion.identity, Vector3.one * 0.5f), m.gold);
            }
            const int n = 14;
            float Y(float x) => 7.4f + 2.1f * (x / px) * (x / px);
            for (int i = 0; i < n; i++)
            {
                float x1 = Mathf.Lerp(-px, px, i / (float)n), x2 = Mathf.Lerp(-px, px, (i + 1f) / n);
                var p1 = new Vector3(x1, Y(x1), z);
                var p2 = new Vector3(x2, Y(x2), z);
                b.Box((p1 + p2) / 2f, new Vector3((p2 - p1).magnitude, 0.04f, 0.04f), Quaternion.FromToRotation(Vector3.right, p2 - p1), m.tyre);
                var c = (p1 + p2) / 2f + Vector3.down * 0.62f;
                b.Add(_lantern, Matrix4x4.TRS(c, Quaternion.identity, new Vector3(0.95f, 0.85f, 0.95f)), m.paperLantern);
                b.Cylinder(c + Vector3.up * 0.42f, 0.2f, 0.1f, Quaternion.identity, m.gold);
                b.Cylinder(c + Vector3.down * 0.42f, 0.2f, 0.1f, Quaternion.identity, m.gold);
                b.Box(c + Vector3.down * 0.68f, new Vector3(0.07f, 0.42f, 0.07f), m.gold);
            }
        }

        static void House(MeshBatcher b, NeonMaterials m, float x, float z, float d, float w, int floors, float y = 0f)
        {
            const float fh = 3.4f;
            b.Box(new Vector3(x, y + 0.2f, z), new Vector3(d + 1f, 0.6f, w + 1f), m.stone);
            float yy = y + 0.45f;
            for (int f = 0; f < floors; f++)
            {
                float k = 1f - f * 0.22f;
                WallBox(b, m.houseWall, new Vector3(x, yy + fh / 2f, z), new Vector3(d * k, fh, w * k), 6.8f, fh);
                yy += fh;
                bool last = f == floors - 1;
                b.AddMesh(RoofMesh(d * k, w * k, 1.5f, last ? 3.4f : 1.3f, last ? 0.5f : 0.78f), new Vector3(x, yy - 0.15f, z), m.roofTile);
                if (last) b.Box(new Vector3(x, yy + 3.3f, z), new Vector3(0.5f, 0.45f, w * k * 0.55f), m.roofTile);
                else yy += 0.35f;
            }
        }

        static void Pagoda(MeshBatcher b, NeonMaterials m, float x, float z, float w, int tiers, float y)
        {
            b.Box(new Vector3(x, y, z), new Vector3(w * 1.5f, 2.2f, w * 1.5f), m.stone);
            float yy = y + 1.1f, ww = w;
            for (int i = 0; i < tiers; i++)
            {
                float h = Mathf.Lerp(0.42f, 0.3f, i / (float)tiers) * w;
                WallBox(b, m.houseWall, new Vector3(x, yy + h / 2f, z), new Vector3(ww * 0.8f, h, ww * 0.8f), ww * 0.8f, h);
                foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    b.Box(new Vector3(x + sx * ww * 0.41f, yy + h / 2f, z + sz * ww * 0.41f), new Vector3(0.05f * w, h, 0.05f * w), m.redWood);
                b.Box(new Vector3(x, yy + h * 0.96f, z), new Vector3(ww * 0.98f, h * 0.1f, ww * 0.98f), m.redWood);
                b.Box(new Vector3(x, yy + h * 0.06f, z), new Vector3(ww * 0.95f, h * 0.12f, ww * 0.95f), m.redWood);
                yy += h;
                b.AddMesh(RoofMesh(ww * 0.85f, ww * 0.85f, w * 0.26f, w * 0.24f, i == tiers - 1 ? 0.08f : 0.62f), new Vector3(x, yy - 0.04f * w, z), m.roofTile);
                yy += w * 0.12f;
                ww *= 0.88f;
            }
            b.Cylinder(new Vector3(x, yy + w * 0.45f, z), w * 0.025f, w * 0.8f, Quaternion.identity, m.gold);
            for (int i = 0; i < 5; i++)
                b.Cylinder(new Vector3(x, yy + w * (0.25f + i * 0.11f), z), w * (0.085f - i * 0.011f), w * 0.02f, Quaternion.identity, m.gold);
        }

        /// <summary>Стены с текстурой фасада: повторяется целое число раз по ширине.</summary>
        static void WallBox(MeshBatcher b, Material mat, Vector3 c, Vector3 size, float tileW, float tileH)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            void Face(Vector3 nn, Vector3 right, float w)
            {
                int i = v.Count;
                var o = Vector3.Scale(nn, size) * 0.5f;
                float u = Mathf.Max(1f, Mathf.Round(w / tileW * 4f)) / 4f;
                foreach (var (a, e) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                {
                    v.Add(o + right * (a * w / 2f) + Vector3.up * (e * size.y / 2f));
                    n.Add(nn);
                    uv.Add(new Vector2(a < 0 ? 0 : u, e < 0 ? 0 : size.y / tileH));
                }
                t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            Face(Vector3.back, Vector3.right, size.x);
            Face(Vector3.forward, Vector3.left, size.x);
            Face(Vector3.left, Vector3.back, size.z);
            Face(Vector3.right, Vector3.forward, size.z);
            b.AddMesh(Make(v, n, uv, t), c, mat);
        }

        /// <summary>Восточная крыша: четыре вогнутых ската, углы загнуты вверх.</summary>
        static Mesh RoofMesh(float w, float d, float over, float h, float top)
        {
            const int rings = 5, seg = 6;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float hx = w / 2f + over, hz = d / 2f + over;
            float m = Mathf.Min(hx, hz);
            for (int side = 0; side < 4; side++)
            for (int pass = 0; pass < 2; pass++) // верх и низ (свес виден с дороги)
            {
                int start = v.Count;
                for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= seg; s++)
                {
                    float k = r / (float)rings, a = s / (float)seg * 2f - 1f;
                    float shrink = m * (1f - top) * k;       // верх меньше низа
                    float ex = hx - shrink, ez = hz - shrink;
                    float y = h * Mathf.Pow(k, 1.55f) + (1f - k) * (1f - k) * over * 0.42f * Mathf.Pow(Mathf.Abs(a), 3.5f);
                    float run;
                    Vector3 p;
                    switch (side)
                    {
                        case 0: p = new Vector3(a * ex, y, -ez); run = a * ex; break;
                        case 1: p = new Vector3(ex, y, a * ez); run = a * ez; break;
                        case 2: p = new Vector3(-a * ex, y, ez); run = a * ex; break;
                        default: p = new Vector3(-ex, y, -a * ez); run = a * ez; break;
                    }
                    if (pass == 1) p.y -= 0.07f * over;
                    v.Add(p);
                    uv.Add(new Vector2(run / 4f, (shrink + y) / 4f));
                }
                for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int i = start + r * (seg + 1) + s;
                    if (pass == 0) t.AddRange(new[] { i, i + seg + 1, i + 1, i + 1, i + seg + 1, i + seg + 2 });
                    else t.AddRange(new[] { i, i + 1, i + seg + 1, i + 1, i + seg + 2, i + seg + 1 });
                }
            }
            var mesh = Make(v, null, uv, t);
            mesh.RecalculateNormals();
            return mesh;
        }

        static Mesh Make(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            var mesh = new Mesh();
            mesh.SetVertices(v);
            if (n != null) mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ заготовки (делаются один раз)

        static void Prepare()
        {
            if (_canopy != null && _canopy[0] != null) return;
            _canopy = new Mesh[Variants];
            _trunk = new Mesh[Variants];
            _karst = new Mesh[Variants];
            for (int i = 0; i < Variants; i++)
            {
                TreeMeshes(new System.Random(100 + i * 17), out _trunk[i], out _canopy[i]);
                _karst[i] = KarstMesh(i * 31 + 5);
            }
            _lantern = Geo.Sphere;
        }

        static void TreeMeshes(System.Random rnd, out Mesh trunk, out Mesh canopy)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Limb(Vector3 a, Vector3 c, float r1, float r2)
            {
                const int sides = 7;
                int st = v.Count;
                var q = Quaternion.FromToRotation(Vector3.up, c - a);
                for (int e = 0; e < 2; e++)
                for (int s = 0; s <= sides; s++)
                {
                    float an = s * 2f * Mathf.PI / sides;
                    var d = q * new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an));
                    v.Add((e == 0 ? a : c) + d * (e == 0 ? r1 : r2));
                    n.Add(d);
                    uv.Add(new Vector2(s / (float)sides, e * (c - a).magnitude));
                }
                for (int s = 0; s < sides; s++)
                {
                    int i = st + s;
                    t.AddRange(new[] { i, i + sides + 1, i + 1, i + 1, i + sides + 1, i + sides + 2 });
                }
            }

            var blobs = new List<(Vector3 c, float r)>();
            var p0 = Vector3.zero;
            var p1 = new Vector3(Range(rnd, -0.2f, 0.2f), 1.3f, Range(rnd, -0.2f, 0.2f));
            var p2 = p1 + new Vector3(Range(rnd, -0.35f, 0.35f), 1.1f, Range(rnd, -0.35f, 0.35f));
            Limb(p0, p1, 0.3f, 0.21f);
            Limb(p1, p2, 0.21f, 0.17f);
            int branches = 5 + rnd.Next(2);
            for (int i = 0; i < branches; i++)
            {
                float a = (i + Range(rnd, -0.25f, 0.25f)) * 2f * Mathf.PI / branches;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var from = Vector3.Lerp(p1, p2, Range(rnd, 0.45f, 1f));
                var mid = from + dir * Range(rnd, 0.8f, 1.1f) + Vector3.up * Range(rnd, 0.7f, 1.0f);
                var end = mid + dir * Range(rnd, 0.8f, 1.3f) + Vector3.up * Range(rnd, 0.35f, 0.9f);
                Limb(from, mid, 0.13f, 0.085f);
                Limb(mid, end, 0.085f, 0.035f);
                blobs.Add((end, Range(rnd, 1.05f, 1.35f)));
                blobs.Add((mid + Vector3.up * 0.75f, Range(rnd, 0.9f, 1.15f)));
            }
            blobs.Add((p2 + Vector3.up * 1.9f, 1.35f));
            trunk = Make(v, n, uv, t);

            // крона: карточки с соцветиями на поверхности «облаков»; нормали — наружу, поэтому свет мягкий
            v = new List<Vector3>(); n = new List<Vector3>(); uv = new List<Vector2>(); t = new List<int>();
            var center = p2 + Vector3.up * 0.7f;
            foreach (var (c, r) in blobs)
            {
                for (int k = 0; k < 15; k++)
                {
                    var d = new Vector3(Range(rnd, -1f, 1f), Range(rnd, -0.7f, 1f), Range(rnd, -1f, 1f));
                    if (d.sqrMagnitude < 0.05f) d = Vector3.up;
                    d.Normalize();
                    var pos = c + Vector3.Scale(d, new Vector3(r, r * 0.72f, r)) * Range(rnd, 0.55f, 1f);
                    var look = Quaternion.LookRotation(Vector3.Slerp(d, new Vector3(Range(rnd, -1f, 1f), Range(rnd, -1f, 1f), Range(rnd, -1f, 1f)).normalized, 0.45f));
                    look *= Quaternion.Euler(0, 0, Range(rnd, 0f, 360f));
                    float s = Range(rnd, 0.55f, 0.85f);
                    var nn = (Vector3.Lerp((pos - center).normalized, d, 0.4f) + Vector3.up * 0.35f).normalized;
                    int i = v.Count;
                    v.Add(pos + look * new Vector3(-s, -s)); v.Add(pos + look * new Vector3(s, -s));
                    v.Add(pos + look * new Vector3(s, s)); v.Add(pos + look * new Vector3(-s, s));
                    for (int q = 0; q < 4; q++) n.Add(nn);
                    uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                    t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
            }
            canopy = Make(v, n, uv, t);
        }

        /// <summary>Скала-столб (как в бухтах Китая): радиус 1, высота 1, неровные бока и круглая макушка.</summary>
        static Mesh KarstMesh(int seed)
        {
            const int seg = 22, rings = 12;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int r = 0; r <= rings; r++)
            for (int s = 0; s <= seg; s++)
            {
                float k = r / (float)rings, a = (s % seg) * 2f * Mathf.PI / seg;
                float prof = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(k, 3.2f))) * Mathf.Lerp(1f, 0.72f, k);
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                float q = Mathf.PerlinNoise(seed + cx * 1.3f + 5f, cz * 1.3f + k * 1.6f + 5f) - 0.5f
                          + (Mathf.PerlinNoise(seed + cx * 3.4f + 9f, cz * 3.4f + k * 4f + 9f) - 0.5f) * 0.45f;
                float rad = prof * (1f + q * 0.75f);
                float y = k + (Mathf.PerlinNoise(seed + cx * 1.8f, cz * 1.8f + 3f) - 0.5f) * 0.16f * k;
                v.Add(new Vector3(cx * rad, y, cz * rad));
                uv.Add(new Vector2(s / (float)seg * 3f, Mathf.Clamp(k * 0.96f + 0.02f, 0f, 1f)));
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < seg; s++)
            {
                int i = r * (seg + 1) + s;
                t.AddRange(new[] { i, i + seg + 1, i + 1, i + 1, i + seg + 1, i + seg + 2 });
            }
            var m = Make(v, null, uv, t);
            m.RecalculateNormals();
            // шов: первая и последняя точки кольца — одно место, нормали должны совпасть
            var n = m.normals;
            for (int r = 0; r <= rings; r++)
            {
                int i = r * (seg + 1), j = i + seg;
                n[i] = n[j] = (n[i] + n[j]).normalized;
            }
            m.normals = n;
            return m;
        }
    }
}
