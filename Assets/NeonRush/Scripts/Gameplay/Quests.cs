using System;
using UnityEngine;

namespace NeonRush
{
    /// <summary>Три задания на день. Набор меняется в полночь, награда выдаётся сама после заезда.</summary>
    public static class Quests
    {
        public const int Reward = 1500;

        enum Kind { NearMisses, CleanMetres, BombSeconds, Overtakes, TopSpeed, Metres }

        static readonly (Kind k, int goal, string text, bool sum)[] Pool =
        {
            (Kind.NearMisses, 20, "20 обгонов впритык", true),
            (Kind.CleanMetres, 5000, "Проехать 5 км без касаний", false),
            (Kind.BombSeconds, 60, "Продержаться 60 секунд с бомбой", false),
            (Kind.Overtakes, 100, "Обогнать 100 машин", true),
            (Kind.TopSpeed, 280, "Разогнаться до 280 км/ч", false),
            (Kind.Metres, 8000, "Проехать 8 км за день", true),
        };

        static int Index(int slot)
        {
            int day = (int)(DateTime.Now.Date - new DateTime(2026, 1, 1)).TotalDays;
            return ((day + slot * 2) % Pool.Length + Pool.Length) % Pool.Length;
        }

        static SaveData Today()
        {
            var d = SaveSystem.Data;
            string now = DateTime.Now.ToString("yyyy-MM-dd");
            if (d.questDay != now)
            {
                d.questDay = now;
                d.questProgress = new int[3];
                d.questPaid = new bool[3];
            }
            return d;
        }

        public static string Text(int slot) => Pool[Index(slot)].text;
        public static int Goal(int slot) => Pool[Index(slot)].goal;
        public static int Progress(int slot) => Mathf.Min(Today().questProgress[slot], Goal(slot));
        public static bool Done(int slot) => Today().questPaid[slot];

        /// <summary>Засчитать заезд. Возвращает, сколько монет принесли выполненные задания.</summary>
        public static int Apply(int nearMisses, int overtakes, float cleanMetres, float metres, float topKmh, float bombSeconds)
        {
            var d = Today();
            int coins = 0;
            for (int i = 0; i < 3; i++)
            {
                var q = Pool[Index(i)];
                int v = q.k == Kind.NearMisses ? nearMisses : q.k == Kind.Overtakes ? overtakes : q.k == Kind.CleanMetres ? (int)cleanMetres
                    : q.k == Kind.Metres ? (int)metres : q.k == Kind.TopSpeed ? (int)topKmh : (int)bombSeconds;
                d.questProgress[i] = q.sum ? d.questProgress[i] + v : Mathf.Max(d.questProgress[i], v);
                if (d.questPaid[i] || d.questProgress[i] < q.goal) continue;
                d.questPaid[i] = true;
                coins += Reward;
            }
            d.credits += coins;
            return coins;
        }
    }
}
