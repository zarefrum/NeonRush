namespace NeonRush
{
    public enum GameMode { Classic, Oncoming, Bomb, Free }
    public enum GameMap { NeonCity, Sakura }
    public enum RingKind { Race, Cruise }

    /// <summary>Выбранные режим и карта, их названия и правила.</summary>
    public static class Modes
    {
        /// <summary>Пробный заезд из гаража: свободный режим на 30 секунд.</summary>
        public static bool TestDrive;
        public static GameMode Current => TestDrive || Ring ? GameMode.Free : (GameMode)(((SaveSystem.Data.mode % 4) + 4) % 4);
        public static GameMap Map => (GameMap)(((SaveSystem.Data.map % 2) + 2) % 2);
        /// <summary>Заезд по «Кольцу сакуры» (гонка или катание с друзьями).</summary>
        public static bool Ring;
        public static RingKind RingMode;
        public static bool Day => Map == GameMap.Sakura || Ring;
        public static bool OncomingRoad => Current == GameMode.Oncoming;

        static readonly string[] Names = { "ОБЫЧНЫЙ", "ВСТРЕЧКА", "БОМБА", "СВОБОДНЫЙ" };
        static readonly string[] Infos =
        {
            "обгоняй впритык; сильный удар заканчивает заезд",
            "отбойника нет: на встречной полосе очки ×2, лобовой удар — конец",
            "обгоняй, пока тикает таймер; не обогнал или врезался — минус время и скорость",
            "катайся сколько хочешь, удары не останавливают; очков очень мало",
        };
        static readonly string[] Maps = { "НЕОНОВЫЙ ГОРОД", "ОСТРОВА САКУРЫ" };

        public static string Name => Names[(int)Current];
        public static string Info => Infos[(int)Current];
        public static string MapName => Maps[(int)Map];
        public static float ScoreFactor => Current == GameMode.Free ? 0.02f : 1f;

        public static void CycleMode(int dir)
        {
            SaveSystem.Data.mode = ((int)Current + dir + 4) % 4;
            SaveSystem.Save();
        }

        public static void CycleMap()
        {
            SaveSystem.Data.map = ((int)Map + 1) % 2;
            SaveSystem.Save();
        }
    }
}
