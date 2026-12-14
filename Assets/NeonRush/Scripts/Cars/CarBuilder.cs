using UnityEngine;

namespace NeonRush
{
    public enum CarKind { Sedan, SUV, Van, Truck, Sport }

    /// <summary>Размеры машины (метры).</summary>
    public struct CarSize
    {
        public float length, width, height;

        public static CarSize Of(CarKind k)
        {
            switch (k)
            {
                case CarKind.SUV: return new CarSize { length = 4.8f, width = 2.0f, height = 1.75f };
                case CarKind.Van: return new CarSize { length = 5.3f, width = 2.05f, height = 2.3f };
                case CarKind.Truck: return new CarSize { length = 11.5f, width = 2.5f, height = 3.7f };
                case CarKind.Sport: return new CarSize { length = 4.6f, width = 2.0f, height = 1.15f };
                default: return new CarSize { length = 4.5f, width = 1.85f, height = 1.4f };
            }
        }
    }

    /// <summary>Лепит машину из коробок. Перед машины смотрит в +Z.</summary>
    public static class CarBuilder
    {
        public static GameObject Build(CarKind kind, Material paint)
        {
            var m = NeonMaterials.I;
            var s = CarSize.Of(kind);
            var root = new GameObject(kind.ToString());
            var vis = root.AddComponent<CarVisual>();
            vis.size = s;

            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            vis.body = body;

            var b = new MeshBatcher();
            float L = s.length, W = s.width, H = s.height;
            const float clearance = 0.18f;
            float wheelR = kind == CarKind.Truck ? 0.55f : 0.36f;

            switch (kind)
            {
                case CarKind.Truck:
                {
                    // кабина
                    float cabL = 2.4f;
                    float cabZ = L / 2f - cabL / 2f;
                    b.Box(new Vector3(0, 0.55f + 1.25f, cabZ), new Vector3(W, 2.5f, cabL), paint);
                    b.Box(new Vector3(0, 2.3f, cabZ + cabL / 2f + 0.01f), new Vector3(W * 0.85f, 0.9f, 0.05f), m.glass);
                    // фургон-прицеп
                    float boxL = L - cabL - 0.3f;
                    b.Box(new Vector3(0, 0.6f + (H - 0.6f) / 2f, -L / 2f + boxL / 2f), new Vector3(W, H - 0.6f, boxL), m.carPaints[1]);
                    b.Box(new Vector3(W / 2f + 0.01f, 1.0f, -L / 2f + boxL / 2f), new Vector3(0.02f, 0.08f, boxL * 0.95f), m.neonOrange);
                    b.Box(new Vector3(-W / 2f - 0.01f, 1.0f, -L / 2f + boxL / 2f), new Vector3(0.02f, 0.08f, boxL * 0.95f), m.neonOrange);
                    break;
                }
                case CarKind.Sport:
                {
                    b.Box(new Vector3(0, clearance + 0.32f, 0), new Vector3(W, 0.55f, L), paint);
                    b.Box(new Vector3(0, clearance + 0.8f, -0.2f), new Vector3(W * 0.78f, 0.45f, L * 0.42f), m.glass);
                    b.Box(new Vector3(0, clearance + 0.62f, L * 0.22f), new Vector3(W * 0.9f, 0.18f, L * 0.3f), paint); // капот
                    // антикрыло
                    b.Box(new Vector3(0, clearance + 0.95f, -L / 2f + 0.25f), new Vector3(W * 0.95f, 0.06f, 0.35f), m.carPaints[2]);
                    b.Box(new Vector3(0.6f, clearance + 0.75f, -L / 2f + 0.3f), new Vector3(0.06f, 0.35f, 0.2f), m.carPaints[2]);
                    b.Box(new Vector3(-0.6f, clearance + 0.75f, -L / 2f + 0.3f), new Vector3(0.06f, 0.35f, 0.2f), m.carPaints[2]);
                    // неоновая подсветка днища
                    b.Box(new Vector3(0, 0.08f, 0), new Vector3(W * 0.8f, 0.03f, L * 0.8f), m.neonPink);
                    break;
                }
                default:
                {
                    float lowerH = H * 0.5f;
                    b.Box(new Vector3(0, clearance + lowerH / 2f, 0), new Vector3(W, lowerH, L), paint);
                    float cabinL = kind == CarKind.Van ? L * 0.8f : L * 0.5f;
                    float cabinZ = kind == CarKind.Van ? -L * 0.08f : -L * 0.06f;
                    float cabinH = H - lowerH - clearance;
                    b.Box(new Vector3(0, clearance + lowerH + cabinH / 2f, cabinZ), new Vector3(W * 0.9f, cabinH, cabinL), paint);
                    // окна — чуть шире и короче кабины
                    b.Box(new Vector3(0, clearance + lowerH + cabinH * 0.55f, cabinZ), new Vector3(W * 0.92f, cabinH * 0.55f, cabinL * 0.9f), m.glass);
                    if (kind == CarKind.SUV)
                        b.Box(new Vector3(0, H + 0.05f, cabinZ), new Vector3(W * 0.7f, 0.08f, cabinL * 0.8f), m.tyre); // рейлинги
                    break;
                }
            }

            // фары и задние огни
            float lightY = kind == CarKind.Truck ? 0.9f : clearance + 0.38f;
            float zFront = L / 2f + 0.01f, zBack = -L / 2f - 0.01f;
            float lx = W / 2f - 0.3f;
            b.Box(new Vector3(lx, lightY, zFront), new Vector3(0.45f, 0.14f, 0.05f), m.headLight);
            b.Box(new Vector3(-lx, lightY, zFront), new Vector3(0.45f, 0.14f, 0.05f), m.headLight);
            if (kind == CarKind.Sport)
            {
                b.Box(new Vector3(0, lightY + 0.05f, zBack), new Vector3(W * 0.9f, 0.08f, 0.05f), m.tailLight); // сплошная полоса
            }
            b.Box(new Vector3(lx, lightY + 0.05f, zBack), new Vector3(0.5f, 0.16f, 0.05f), m.tailLight);
            b.Box(new Vector3(-lx, lightY + 0.05f, zBack), new Vector3(0.5f, 0.16f, 0.05f), m.tailLight);

            b.Build(body, new[] { m.tailLight, m.headLight, m.neonPink, m.neonOrange });

            // колёса
            float wx = W / 2f - 0.12f;
            float wz = L / 2f - (kind == CarKind.Truck ? 1.2f : 0.85f);
            var wheelList = new System.Collections.Generic.List<Transform>();
            foreach (float zz in kind == CarKind.Truck ? new[] { wz, -wz, -wz + 1.3f } : new[] { wz, -wz })
            foreach (int sx in new[] { -1, 1 })
            {
                var w = Geo.Part(root.transform, "Wheel", Geo.Cylinder, m.tyre,
                    new Vector3(sx * wx, wheelR, zz), Quaternion.Euler(0, 0, 90f),
                    new Vector3(wheelR * 2f, 0.14f, wheelR * 2f));
                wheelList.Add(w.transform);
            }
            vis.wheels = wheelList.ToArray();

            // поворотники (отдельно — мигают)
            Renderer Ind(float x, float z)
            {
                var go = Geo.Part(body, "Indicator", Geo.Cube, m.indicatorOff,
                    new Vector3(x, lightY + 0.22f, z), Quaternion.identity, new Vector3(0.16f, 0.1f, 0.07f), false);
                return go.GetComponent<Renderer>();
            }
            vis.leftIndicators = new[] { Ind(-W / 2f + 0.05f, zFront), Ind(-W / 2f + 0.05f, zBack) };
            vis.rightIndicators = new[] { Ind(W / 2f - 0.05f, zFront), Ind(W / 2f - 0.05f, zBack) };

            return root;
        }

        /// <summary>
        /// Машина из готовой 3D-модели. paint — краска кузова (для трафика), null — оставить как в модели.
        /// </summary>
        public static GameObject BuildModel(ModelEntry e, Material paint)
        {
            var m = NeonMaterials.I;
            var root = new GameObject(e.id);
            var vis = root.AddComponent<CarVisual>();
            vis.size = e.Size;
            vis.modelWheels = true;
            vis.wheelRadius = e.wheelRadius;
            vis.hideIndicatorsWhenOff = true;

            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            vis.body = body;

            var model = Object.Instantiate(e.prefab, body, false);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;

            var wheels = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in model.transform)
                if (t.name.StartsWith("Wheel_")) wheels.Add(t);
            vis.wheels = wheels.ToArray();

            var lib = ModelLibrary.I;
            if (paint != null && lib != null && lib.paintSlot != null)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] == lib.paintSlot) { mats[i] = paint; changed = true; }
                    if (changed) r.sharedMaterials = mats;
                }
            }

            // поворотники: маленькие огоньки по углам, видны только когда мигают
            float L = e.length, W = e.width;
            float y = Mathf.Clamp(e.height * 0.45f, 0.55f, 1.3f);
            Renderer Ind(float x, float z)
            {
                var go = Geo.Part(body, "Indicator", Geo.Cube, m.indicatorOn,
                    new Vector3(x, y, z), Quaternion.identity, new Vector3(0.14f, 0.08f, 0.08f), false);
                var r = go.GetComponent<Renderer>();
                r.enabled = false;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return r;
            }
            float ix = W / 2f - 0.16f, zf = L / 2f - 0.05f, zb = -L / 2f + 0.05f;
            vis.leftIndicators = new[] { Ind(-ix, zf), Ind(-ix, zb) };
            vis.rightIndicators = new[] { Ind(ix, zf), Ind(ix, zb) };
            return root;
        }

        /// <summary>Синие языки пламени из выхлопа (для нитро). Изначально скрыты.</summary>
        public static void AddFlames(CarVisual vis)
        {
            var m = NeonMaterials.I;
            var list = new System.Collections.Generic.List<Transform>();
            foreach (float x in new[] { -0.45f, 0.45f })
            {
                var f = Geo.Part(vis.body, "Flame", Geo.Sphere, m.flameBlue,
                    new Vector3(x, 0.38f, -vis.size.length / 2f - 0.35f), Quaternion.identity,
                    new Vector3(0.22f, 0.22f, 0.9f), false);
                f.SetActive(false);
                list.Add(f.transform);
            }
            vis.flames = list.ToArray();
        }

        public static void SetIndicators(CarVisual vis, int dir, bool on)
        {
            var m = NeonMaterials.I;
            if (vis.hideIndicatorsWhenOff)
            {
                foreach (var r in vis.leftIndicators) r.enabled = on && dir < 0;
                foreach (var r in vis.rightIndicators) r.enabled = on && dir > 0;
                return;
            }
            foreach (var r in vis.leftIndicators) r.sharedMaterial = (on && dir < 0) ? m.indicatorOn : m.indicatorOff;
            foreach (var r in vis.rightIndicators) r.sharedMaterial = (on && dir > 0) ? m.indicatorOn : m.indicatorOff;
        }
    }
}
