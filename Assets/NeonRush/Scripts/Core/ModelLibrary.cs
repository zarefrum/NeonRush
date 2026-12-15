using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeonRush
{
    /// <summary>Одна готовая 3D-модель (машина, здание, фонарь…). Размеры — в метрах.</summary>
    [Serializable]
    public class ModelEntry
    {
        public string id;
        public string display;
        public string set;
        public CarKind kind;
        public GameObject prefab;
        public float length, width, height;
        public float wheelRadius;

        public CarSize Size => new CarSize { length = length, width = width, height = height };
    }

    /// <summary>
    /// Список всех скачанных моделей (Sketchfab, CC BY 4.0). Заполняется меню «Neon Rush → Собрать сцену»
    /// из папки Assets/NeonRush/Models. Если моделей нет — игра строит всё из коробок, как раньше.
    /// Модели смотрят носом/фасадом в +Z, низ — на y = 0, центр — в 0.
    /// </summary>
    public class ModelLibrary : ScriptableObject
    {
        public List<ModelEntry> players = new List<ModelEntry>();
        public List<ModelEntry> traffic = new List<ModelEntry>();
        public List<ModelEntry> buildingsLow = new List<ModelEntry>();
        public List<ModelEntry> buildingsTall = new List<ModelEntry>();
        public List<ModelEntry> skyline = new List<ModelEntry>();
        public List<ModelEntry> streetLights = new List<ModelEntry>();
        public List<ModelEntry> barriers = new List<ModelEntry>();

        /// <summary>Материал-заглушка «краска кузова»: у машин трафика меняется на случайный цвет.</summary>
        public Material paintSlot;

        /// <summary>Материалы крашеного кузова спортивных машин: на них ложится гоночная раскраска.</summary>
        public List<Material> bodyPaint = new List<Material>();

        [TextArea(3, 20)] public string credits;

        static ModelLibrary _instance;
        public static ModelLibrary I => _instance;

        public static void SetInstance(ModelLibrary lib)
        {
            if (lib != null) _instance = lib;
        }

        public static bool HasCars => _instance != null && _instance.traffic.Count > 0;
        public static bool HasPlayers => _instance != null && _instance.players.Count > 0;
        public static bool HasBuildings => _instance != null && (_instance.buildingsLow.Count + _instance.buildingsTall.Count) > 0;

        /// <summary>Машины трафика нужного типа.</summary>
        public ModelEntry RandomTraffic(CarKind kind, System.Random rnd = null)
        {
            var list = new List<ModelEntry>();
            foreach (var e in traffic)
                if (e.kind == kind) list.Add(e);
            if (list.Count == 0) list = traffic;
            if (list.Count == 0) return null;
            int i = rnd != null ? rnd.Next(list.Count) : UnityEngine.Random.Range(0, list.Count);
            return list[i];
        }

        public static ModelEntry Pick(List<ModelEntry> list, System.Random rnd)
        {
            if (list == null || list.Count == 0) return null;
            return list[rnd.Next(list.Count)];
        }

        /// <summary>Ставит копию модели в parent.</summary>
        public static GameObject Spawn(ModelEntry e, Transform parent, Vector3 localPos, float yaw, float scale = 1f)
        {
            var go = Instantiate(e.prefab, parent, false);
            go.name = e.id;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }
    }
}
