using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NeonRush
{
    [Serializable]
    public class SaveData
    {
        public string nick = "";
        public long bestScore;              // рекорд обычного режима
        public long[] bestByMode = new long[4];
        public float bestSpeedKmh;
        public float bestDistanceM;
        public int bestNearMisses;
        public long credits;
        public int runs;
        public int carIndex;                // старый формат (до гаража)
        public string carId = "";
        public List<string> owned = new List<string>();
        public int mode, map, camera;
        public int crates;
        public bool musicOff;
        public float musicVol = 0.5f, sfxVol = 0.5f; // громкость 0..1; в старых сохранениях её нет — останется обычная
        public bool mirrorsOff;             // зеркала в салоне выключены (клавиша Z)
        public int steerSens;               // чувствительность руля: -2..+2, 0 — обычная
        // версия 7: кейсы, покраска, задания
        public int pity;                    // сколько кейсов подряд не было эпической или лучше
        public List<string> paints = new List<string>();      // выбранная краска: «машина:номер»
        public List<string> ownedPaints = new List<string>(); // купленные краски: «машина:номер»
        public List<string> setBonus = new List<string>();    // за какие собранные редкости бонус уже выдан
        public List<string> promo = new List<string>();       // отпечатки уже введённых промокодов
        public string questDay = "";
        public int[] questProgress = new int[3];
        public bool[] questPaid = new bool[3];
    }

    /// <summary>
    /// Сохранение на ПК (папка игры в AppData\LocalLow). У каждого ника — свой профиль:
    /// свои монеты, машины и рекорды. Первый ник забирает прогресс из старой версии игры.
    /// </summary>
    public static class SaveSystem
    {
        static SaveData _data;

        static bool Test => Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") >= 0;
        static string Root => Test ? Path.Combine(Application.persistentDataPath, "test") : Application.persistentDataPath;
        static string OldPath => Path.Combine(Root, "neonrush_save.json");
        static string Profiles => Path.Combine(Root, "profiles");
        static string LastPath => Path.Combine(Root, "last_profile.txt");

        public static SaveData Data
        {
            get
            {
                if (_data == null) Load();
                return _data;
            }
        }

        public static bool HasNick => !string.IsNullOrEmpty(Data.nick);

        static string FileFor(string nick)
        {
            var key = nick.Trim().ToLowerInvariant();
            foreach (char c in Path.GetInvalidFileNameChars()) key = key.Replace(c, '_');
            return Path.Combine(Profiles, "p_" + key + ".json");
        }

        static SaveData Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (d == null) return null;
                if (d.bestByMode == null || d.bestByMode.Length != 4) d.bestByMode = new long[4];
                if (d.owned == null) d.owned = new List<string>();
                if (d.paints == null) d.paints = new List<string>();
                if (d.ownedPaints == null) d.ownedPaints = new List<string>();
                if (d.promo == null) d.promo = new List<string>();
                if (d.setBonus == null) d.setBonus = new List<string>();
                if (d.questProgress == null || d.questProgress.Length != 3) d.questProgress = new int[3];
                if (d.questPaid == null || d.questPaid.Length != 3) d.questPaid = new bool[3];
                d.bestByMode[0] = Math.Max(d.bestByMode[0], d.bestScore);
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: не удалось прочитать сохранение: " + e.Message);
                return null;
            }
        }

        public static void Load()
        {
            string nick = null;
            try { if (File.Exists(LastPath)) nick = File.ReadAllText(LastPath).Trim(); } catch (Exception) { }
            _data = !string.IsNullOrEmpty(nick) ? Read(FileFor(nick)) : null;
            if (_data == null) _data = Read(OldPath) ?? new SaveData();
        }

        /// <summary>Вход под ником: открывает профиль или создаёт новый.</summary>
        public static void Login(string nick)
        {
            nick = nick.Trim();
            if (nick.Length == 0) return;
            if (HasNick) Save();
            var d = Read(FileFor(nick));
            if (d == null)
            {
                d = HasNick ? new SaveData() : Data; // первый ник забирает старый прогресс
                d.nick = nick;
            }
            _data = d;
            Save();
            try { File.WriteAllText(LastPath, d.nick); } catch (Exception) { }
        }

        /// <summary>Только для проверок: не писать файл на каждое действие.</summary>
        public static bool Mute;

        public static void Save()
        {
            if (Mute) return;
            try
            {
                Directory.CreateDirectory(Profiles);
                // сначала во временный файл: если свет погаснет посреди записи, старое сохранение уцелеет
                string path = HasNick ? FileFor(Data.nick) : OldPath, tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
                if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
                else File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: не удалось сохранить: " + e.Message);
            }
        }
    }
}
