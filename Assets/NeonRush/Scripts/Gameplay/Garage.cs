using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace NeonRush
{
    public enum Rarity { Common, Rare, Epic, Legendary }

    public class GarageCar
    {
        public ModelEntry model;
        public string name;
        public Rarity rarity;
        public bool starter;
        public bool sport;   // спортивная: вместо 12 цветов — гоночные раскраски
        /// <summary>Во сколько раз отличается от обычной: максимальная скорость, разгон, руль, тормоза.</summary>
        public float speed = 1f, accel = 1f, grip = 1f, brake = 1f;
        public string Id => model.id;
    }

    /// <summary>Вид кейса. Шансы — по порядку: обычная, редкая, эпическая, легендарная.</summary>
    public class CrateType
    {
        public string name, hint;
        public int price;
        public float[] odds;
        public Color color;
    }

    /// <summary>Машины игрока, кейсы, магазин и покраска. Всё — только за игровые монеты, настоящих денег в игре нет.</summary>
    public static class Garage
    {
        public const float RefundPart = 0.4f;
        public const int PityLimit = 10;
        public const float DealPart = 0.7f;
        public const int SetBonusCoins = 5000;

        public static readonly CrateType[] Crates =
        {
            new CrateType { name = "УЛИЧНЫЙ", hint = "ржавчина и граффити", price = 5000, odds = new[] { 0.60f, 0.30f, 0.09f, 0.01f }, color = new Color(1f, 0.55f, 0.25f) },
            new CrateType { name = "ТОКИО", hint = "неон большого города", price = 15000, odds = new[] { 0f, 0.65f, 0.30f, 0.05f }, color = new Color(1f, 0.3f, 0.75f) },
            new CrateType { name = "ЛЕГЕНДА GT", hint = "карбон и золото", price = 40000, odds = new[] { 0f, 0f, 0.80f, 0.20f }, color = new Color(1f, 0.8f, 0.3f) },
        };

        static readonly int[] Prices = { 12000, 30000, 80000, 200000 };

        // id, имя, редкость, скорость, разгон, руль, тормоза
        static readonly (string id, string name, Rarity r, float v, float a, float g, float b)[] Prizes =
        {
            ("CompactBody", "КОМПАКТ", Rarity.Common, 0.94f, 0.95f, 1.04f, 0.98f),
            ("HatchbackBody", "ХЭТЧБЕК", Rarity.Common, 0.96f, 0.98f, 1.02f, 0.98f),
            ("WagonBody", "УНИВЕРСАЛ", Rarity.Common, 0.96f, 0.94f, 0.96f, 1.00f),
            ("SedanBody", "СЕДАН", Rarity.Common, 0.97f, 0.96f, 0.98f, 0.98f),
            ("minivanbody", "МИНИВЭН", Rarity.Common, 0.93f, 0.92f, 0.93f, 0.95f),
            ("postvan", "ПОЧТА", Rarity.Common, 0.92f, 0.92f, 0.92f, 0.95f),
            ("Kiri10", "KIRI 10", Rarity.Rare, 1.00f, 1.00f, 1.03f, 1.00f),
            ("Riverside", "RIVERSIDE", Rarity.Rare, 1.02f, 0.98f, 0.97f, 0.97f),
            ("Illinois", "ILLINOIS", Rarity.Rare, 1.01f, 1.00f, 0.98f, 0.98f),
            ("taxi", "ТАКСИ", Rarity.Rare, 0.99f, 1.02f, 1.00f, 1.04f),
            ("PickupBody", "ПИКАП", Rarity.Rare, 0.98f, 1.04f, 0.95f, 1.00f),
            ("Kiri86", "KIRI 86", Rarity.Epic, 1.04f, 1.04f, 1.08f, 1.04f),
            ("ConquerPickup", "CONQUER", Rarity.Epic, 1.03f, 1.12f, 0.98f, 1.04f),
            ("CanyonTaxi", "CANYON TAXI", Rarity.Epic, 1.05f, 1.06f, 1.00f, 1.06f),
            ("Sportbody", "СПОРТКУПЕ", Rarity.Epic, 1.07f, 1.06f, 1.05f, 1.05f),
            ("police_sedan", "ПОЛИЦИЯ", Rarity.Legendary, 1.10f, 1.12f, 1.06f, 1.12f),
            ("ambulance", "СКОРАЯ", Rarity.Legendary, 1.08f, 1.15f, 1.00f, 1.15f),
            ("school_bus", "ШКОЛЬНЫЙ АВТОБУС", Rarity.Legendary, 1.10f, 1.05f, 0.95f, 1.10f),
            // новые машины (модели категории player)
            ("RX7FC", "MAZDA RX-7 FC", Rarity.Rare, 1.02f, 1.02f, 1.02f, 1.02f),
            ("AE86", "TOYOTA AE86", Rarity.Rare, 0.97f, 1.03f, 1.12f, 1.03f),
            ("TealCoupe", "WIDEBODY DRIFT", Rarity.Rare, 1.03f, 1.04f, 1.05f, 1.00f),
            ("RX7FD", "MAZDA RX-7 FD", Rarity.Epic, 1.06f, 1.05f, 1.14f, 1.05f),
            ("SilviaS15", "SILVIA S15", Rarity.Epic, 1.06f, 1.08f, 1.10f, 1.04f),
            ("ImprezaSTi", "IMPREZA WRX STi", Rarity.Epic, 1.05f, 1.12f, 1.05f, 1.18f),
            ("Z350", "NISSAN 350Z", Rarity.Epic, 1.07f, 1.07f, 1.10f, 1.08f),
            ("DeltaEvo", "DELTA INTEGRALE", Rarity.Epic, 1.04f, 1.14f, 1.08f, 1.10f),
            ("SkylineR34", "SKYLINE R34 GT-R", Rarity.Legendary, 1.10f, 1.22f, 1.10f, 1.12f),
            ("NSX", "HONDA NSX", Rarity.Legendary, 1.11f, 1.12f, 1.20f, 1.14f),
        };

        static readonly string[] Starters = { "HSV010GT", "SkylineGT500" };

        static List<GarageCar> _all;
        static ModelLibrary _for;

        public static List<GarageCar> All
        {
            get
            {
                if (_all != null && _for == ModelLibrary.I) return _all;
                _for = ModelLibrary.I;
                _all = new List<GarageCar>();
                if (_for == null) return _all;
                foreach (var e in _for.players)
                    if (Array.IndexOf(Starters, e.id) >= 0)
                        _all.Add(new GarageCar { model = e, name = e.display, rarity = Rarity.Epic, starter = true, sport = true });
                foreach (var p in Prizes)
                {
                    bool sport = false;
                    var e = _for.traffic.Find(t => t.id == p.id);
                    if (e == null) { e = _for.players.Find(t => t.id == p.id); sport = e != null; }
                    if (e == null) { Debug.LogWarning("Neon Rush: нет модели для гаража: " + p.id); continue; }
                    _all.Add(new GarageCar { model = e, name = p.name, rarity = p.r, sport = sport, speed = p.v, accel = p.a, grip = p.g, brake = p.b });
                }
                return _all;
            }
        }

        public static GarageCar Find(string id) => All.Find(c => c.Id == id);
        public static bool IsOwned(GarageCar c) => c.starter || SaveSystem.Data.owned.Contains(c.Id);

        public static int OwnedCount
        {
            get { int n = 0; foreach (var c in All) if (IsOwned(c)) n++; return n; }
        }

        /// <summary>Машина на пробном заезде («Прокатиться»): её можно ещё не иметь.</summary>
        public static GarageCar TestDrive;

        public static GarageCar Current
        {
            get
            {
                if (All.Count == 0) return null;
                if (TestDrive != null) return TestDrive;
                var d = SaveSystem.Data;
                foreach (var c in All) if (c.Id == d.carId && IsOwned(c)) return c;
                return All[Mathf.Clamp(d.carIndex, 0, All.Count - 1)].starter ? All[Mathf.Clamp(d.carIndex, 0, All.Count - 1)] : All[0];
            }
        }

        public static void Cycle(int dir)
        {
            var list = All.FindAll(IsOwned);
            if (list.Count < 2) return;
            int i = list.IndexOf(Current);
            Select(list[((i + dir) % list.Count + list.Count) % list.Count]);
        }

        public static void Select(GarageCar c)
        {
            if (!IsOwned(c)) return;
            SaveSystem.Data.carId = c.Id;
            SaveSystem.Save();
        }

        // ------------------------------------------------------------------ кейсы

        public static bool CanOpen(int crate) => SaveSystem.Data.credits >= Crates[crate].price && All.Exists(c => !c.starter);
        public static int PityLeft => Mathf.Max(0, PityLimit - SaveSystem.Data.pity);

        /// <summary>Редкость по шансам кейса. r — случайное число 0..1; guaranteed — не хуже эпической.</summary>
        public static Rarity Roll(int crate, float r, bool guaranteed)
        {
            var o = Crates[crate].odds;
            if (guaranteed) return r * (o[2] + o[3]) < o[3] ? Rarity.Legendary : Rarity.Epic;
            if (r < o[3]) return Rarity.Legendary;
            if (r < o[3] + o[2]) return Rarity.Epic;
            return r < o[3] + o[2] + o[1] || o[0] <= 0f ? Rarity.Rare : Rarity.Common;
        }

        static GarageCar Pick(Rarity want)
        {
            var pool = All.FindAll(c => !c.starter && c.rarity == want);
            if (pool.Count == 0) pool = All.FindAll(c => !c.starter);
            return pool[Random.Range(0, pool.Count)];
        }

        /// <summary>Карточка для ленты: выпадает с теми же шансами, что и приз.</summary>
        public static GarageCar Teaser(int crate) => Pick(Roll(crate, Random.value, false));

        /// <summary>Только для проверочных снимков (AutoShot): какую редкость выдать.</summary>
        public static Rarity? TestRarity;

        /// <summary>Открыть кейс: монеты списываются и приз записывается сразу, до анимации. refund > 0 — повтор.</summary>
        public static GarageCar OpenCrate(int crate, out long refund)
        {
            refund = 0;
            if (!CanOpen(crate)) return null;
            var d = SaveSystem.Data;
            d.credits -= Crates[crate].price;
            d.crates++;
            var rarity = TestRarity ?? Roll(crate, Random.value, d.pity >= PityLimit);
            d.pity = rarity >= Rarity.Epic ? 0 : d.pity + 1;
            var win = Pick(rarity);
            if (IsOwned(win))
            {
                refund = (long)(Crates[crate].price * RefundPart);
                d.credits += refund;
            }
            else Give(win);
            SaveSystem.Save();
            return win;
        }

        // ------------------------------------------------------------------ магазин

        /// <summary>Машина дня: одна на всех, меняется в полночь.</summary>
        public static GarageCar Deal
        {
            get
            {
                var pool = All.FindAll(c => !c.starter);
                if (pool.Count == 0) return null;
                int day = (int)(DateTime.Now.Date - new DateTime(2026, 1, 1)).TotalDays;
                return pool[((day * 7 + 3) % pool.Count + pool.Count) % pool.Count];
            }
        }

        public static int BasePrice(GarageCar c) => Prices[(int)c.rarity];
        public static int PriceOf(GarageCar c) => c == Deal ? Mathf.RoundToInt(BasePrice(c) * DealPart) : BasePrice(c);

        public static bool Buy(GarageCar c)
        {
            if (c == null) return false;
            int price = PriceOf(c);
            if (IsOwned(c) || SaveSystem.Data.credits < price) return false;
            SaveSystem.Data.credits -= price;
            Give(c);
            SaveSystem.Save();
            return true;
        }

        /// <summary>Последний выданный бонус за собранную редкость (для надписи на экране).</summary>
        public static string LastSetBonus = "";

        static void Give(GarageCar c)
        {
            var d = SaveSystem.Data;
            if (!d.owned.Contains(c.Id)) d.owned.Add(c.Id);
            string key = c.rarity.ToString();
            if (d.setBonus.Contains(key) || All.Exists(x => x.rarity == c.rarity && !IsOwned(x))) return;
            d.setBonus.Add(key);
            d.credits += SetBonusCoins;
            LastSetBonus = $"Собраны все «{NameOf(c.rarity)}»: +{ScoreManager.Fmt(SetBonusCoins)} монет";
        }

        // ------------------------------------------------------------------ покраска

        public static readonly (string name, Color c)[] Colors =
        {
            ("Родной цвет", new Color(0.5f, 0.52f, 0.56f)), ("Белый", new Color(0.9f, 0.9f, 0.92f)), ("Серебро", new Color(0.62f, 0.64f, 0.68f)), ("Графит", new Color(0.16f, 0.17f, 0.2f)),
            ("Чёрный", new Color(0.02f, 0.02f, 0.025f)), ("Красный", new Color(0.75f, 0.03f, 0.04f)), ("Вишня", new Color(0.3f, 0.02f, 0.07f)),
            ("Оранжевый", new Color(0.95f, 0.3f, 0.03f)), ("Жёлтый", new Color(0.95f, 0.68f, 0.05f)), ("Зелёный", new Color(0.03f, 0.35f, 0.16f)),
            ("Бирюза", new Color(0.03f, 0.5f, 0.55f)), ("Синий", new Color(0.04f, 0.14f, 0.62f)), ("Фиолетовый", new Color(0.28f, 0.07f, 0.55f)),
        };
        public static readonly string[] Liveries = { "Заводская", "Neon Wave", "Сакура", "Ночной тигр", "Голубая линия" };
        public static readonly Color[] LiveryColors =
        {
            new Color(0.5f, 0.52f, 0.56f), new Color(0.6f, 0.15f, 0.95f), new Color(1f, 0.55f, 0.75f), new Color(1f, 0.5f, 0.05f), new Color(0.35f, 0.7f, 0.95f),
        };

        public static int PaintCount(GarageCar c) => c.sport ? Liveries.Length : Colors.Length;
        public static string PaintName(GarageCar c, int i) => c.sport ? Liveries[i] : Colors[i].name;
        public static Color PaintColor(GarageCar c, int i) => c.sport ? LiveryColors[i] : Colors[i].c;

        /// <summary>Номер 0 — родной вид, он бесплатный.</summary>
        public static int PaintPrice(GarageCar c, int i) => i == 0 ? 0 : c.sport ? 1500 + 500 * (i - 1) : 500 + 250 * (i % 5);
        public static bool PaintOwned(GarageCar c, int i) => i == 0 || SaveSystem.Data.ownedPaints.Contains(c.Id + ":" + i);

        public static int PaintOf(GarageCar c)
        {
            foreach (var s in SaveSystem.Data.paints)
            {
                int k = s.LastIndexOf(':');
                if (k > 0 && s.Substring(0, k) == c.Id && int.TryParse(s.Substring(k + 1), out int i) && i >= 0 && i < PaintCount(c)) return i;
            }
            return 0;
        }

        /// <summary>Купить краску (если ещё нет) и надеть её.</summary>
        public static bool UsePaint(GarageCar c, int i)
        {
            if (!IsOwned(c)) return false;
            var d = SaveSystem.Data;
            if (!PaintOwned(c, i))
            {
                int price = PaintPrice(c, i);
                if (d.credits < price) return false;
                d.credits -= price;
                d.ownedPaints.Add(c.Id + ":" + i);
            }
            d.paints.RemoveAll(s => s.StartsWith(c.Id + ":"));
            d.paints.Add(c.Id + ":" + i);
            SaveSystem.Save();
            return true;
        }

        // ------------------------------------------------------------------ характеристики для полосок (0..1)

        public static float[] Stats(GarageCar c) => new[]
        {
            Mathf.InverseLerp(0.86f, 1.16f, c.speed), Mathf.InverseLerp(0.82f, 1.28f, c.accel),
            Mathf.InverseLerp(0.84f, 1.24f, c.grip), Mathf.InverseLerp(0.86f, 1.22f, c.brake),
        };

        public static Color ColorOf(Rarity r) =>
            r == Rarity.Common ? new Color(0.75f, 0.8f, 0.88f) : r == Rarity.Rare ? new Color(0.3f, 0.7f, 1f)
            : r == Rarity.Epic ? new Color(0.8f, 0.36f, 1f) : new Color(1f, 0.78f, 0.2f);

        public static string NameOf(Rarity r) =>
            r == Rarity.Common ? "ОБЫЧНАЯ" : r == Rarity.Rare ? "РЕДКАЯ" : r == Rarity.Epic ? "ЭПИЧЕСКАЯ" : "ЛЕГЕНДАРНАЯ";
    }
}
