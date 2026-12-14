using System;
using System.IO;
using UnityEngine;

namespace NeonRush
{
    [Serializable]
    public class SaveData
    {
        public long bestScore;
        public float bestSpeedKmh;
        public float bestDistanceM;
        public int bestNearMisses;
        public long credits;
        public int runs;
        public int carIndex;
    }

    /// <summary>Сохранение в JSON-файл на ПК (папка игры в AppData\LocalLow).</summary>
    public static class SaveSystem
    {
        static SaveData _data;

        static string FilePath => Path.Combine(Application.persistentDataPath, "neonrush_save.json");

        public static SaveData Data
        {
            get
            {
                if (_data == null) Load();
                return _data;
            }
        }

        public static void Load()
        {
            try
            {
                _data = File.Exists(FilePath) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: не удалось прочитать сохранение: " + e.Message);
                _data = null;
            }
            if (_data == null) _data = new SaveData();
        }

        public static void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: не удалось сохранить: " + e.Message);
            }
        }
    }
}
