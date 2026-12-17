using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>
    /// Заезд по «Кольцу сакуры»: гонка на 3 круга или просто катание. Здесь только логика — круги, время, сектора,
    /// отрыв от лучшего круга, места (с друзьями или тестовыми ботами), финиш и монеты.
    /// Всё, что видно на экране, рисуют RingHud, StartLights, RingBanners и RingResults.
    /// Круг считается по пройденному пути вдоль дороги: срезать или поехать назад на кольце нельзя.
    /// </summary>
    public class RingRace : MonoBehaviour
    {
        public static RingRace I { get; private set; }

        public bool IsRace => Modes.RingMode == RingKind.Race;
        public int LapsDone { get; private set; }
        public float Clock { get; private set; }
        /// <summary>Время текущего круга.</summary>
        public float LapClock => Clock - _lapStart;
        public float BestLap { get; private set; } = -1f;
        public readonly List<float> LapTimes = new List<float>();
        public bool Finished { get; private set; }
        public float FinishTime { get; private set; } = -1f;
        public float FinishedAt { get; private set; } = -1f; // unscaledTime момента финиша
        public long Coins { get; private set; }
        public bool NewBestLap { get; private set; }
        public bool NewBestTime { get; private set; }
        /// <summary>Гонка закончилась раньше, чем доехал (с друзьями: 30 с после первого финиша).</summary>
        public bool Dnf { get; private set; }
        /// <summary>Место на старте (в комнате с друзьями у каждого своё).</summary>
        public static int GridSlot;
        /// <summary>Место в гонке и сколько всего машин (без друзей — 1 из 1).</summary>
        public int Place { get; private set; } = 1;
        public int Racers { get; private set; } = 1;

        /// <summary>Отрыв от лучшего круга в этой же точке трассы (NaN — не с чем сравнить).</summary>
        public float Delta { get; private set; } = float.NaN;
        public const int Sectors = 3;
        /// <summary>Сектора текущего круга: отрыв от рекорда сектора (NaN — ещё не пройден) и цвет: 0 хуже, 1 лучше прошлого круга, 2 рекорд.</summary>
        public readonly float[] SectorDelta = { float.NaN, float.NaN, float.NaN };
        public readonly int[] SectorKind = new int[Sectors];
        public int Sector { get; private set; }

        public static bool Online => Room.Active && Room.I.InRace;
        public static bool Bots => RingBots.I != null;
        /// <summary>Едем не одни: с друзьями или с тестовыми ботами.</summary>
        public static bool Multi => Online || Bots;

        readonly List<NetPlayer> _none = new List<NetPlayer>();
        /// <summary>Все в заезде (и ты). Смотри InField: вернувшиеся в комнату до финиша — уже не в гонке.</summary>
        public List<NetPlayer> Field => Online ? Room.I.Players : Bots ? RingBots.I.Players : _none;
        public NetPlayer Me => Online ? Room.I.Me : Bots ? RingBots.I.Me : null;
        public bool IsMe(NetPlayer q) => q != null && q == Me;
        public static bool InField(NetPlayer q) => q.InRace || q.FinishPlace > 0;
        public static Color ColorOf(NetPlayer q) => UiKit.Player(q != null ? q.Id : 0);
        public Color MyColor => ColorOf(Me);

        public int PlaceOf(NetPlayer q)
        {
            if (q == null) return Place;
            var p = PlayerCarController.I;
            float z = p != null ? p.Z : 0f;
            return Online ? Room.I.PlaceOf(q, z) : Bots ? RingBots.I.PlaceOf(q, z) : 1;
        }

        /// <summary>Путь игрока (свой — точный, чужой — последний пришедший).</summary>
        public float ZOf(NetPlayer q) => IsMe(q) && PlayerCarController.I != null ? PlayerCarController.I.Z : q.Z;

        public bool RaceOver => Online ? Room.I.RaceOver : Bots && RingBots.I.RaceOver;

        /// <summary>Сколько секунд осталось до конца гонки после первого финиша (-1 — таймера нет).</summary>
        public float EndsIn
        {
            get
            {
                float at = Online ? Room.I.EndsAt : Bots ? RingBots.I.EndsAt : -1f;
                return at > 0f && !RaceOver ? Mathf.Max(0f, at - Time.realtimeSinceStartup) : -1f;
            }
        }

        const float SplitStep = 50f;
        float _lapStart, _secStart;
        float _waitPlace = -1f, _slowUntil = -1f;
        bool _slowing;
        readonly List<float> _marks = new List<float>();
        readonly float[] _lastSectors = new float[Sectors];
        readonly HashSet<byte> _saidFinish = new HashSet<byte>();
        readonly HashSet<byte> _inRace = new HashSet<byte>();
        readonly List<byte> _gone = new List<byte>();
        int _shownPlace;
        float _placeQuietUntil;

        RingHud _hud;
        StartLights _lights;
        RingBanners _banners;
        RingResults _results;

        public RingBanners Banners => _banners;

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
            if (_slowing) Time.timeScale = 1f;
        }

        void Start()
        {
            var p = PlayerCarController.I;
            var g = RingTrack.GridSlot(GridSlot);
            if (p != null) p.Place(g.x, g.z);
            if (RingBots.Want > 0 && !Online && IsRace) RingBots.Create(RingBots.Want);
            Build();
            if (Online)
            {
                gameObject.AddComponent<RemoteCars>();
                Room.I.Loaded();
            }
            else if (Bots) gameObject.AddComponent<RemoteCars>();
            if (GameManager.I != null) GameManager.I.OnStateChanged += OnState;
            OnState(GameManager.I != null ? GameManager.I.State : GameState.Countdown);
        }

        void Build()
        {
            var go = new GameObject("Ring UI");
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11; // над обычным HUD, под окнами паузы
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _hud = RingHud.Create(go.transform, this);
            _lights = StartLights.Create(go.transform, this);
            _banners = RingBanners.Create(go.transform, this);
            _results = RingResults.Create(go.transform, this);
        }

        void Update()
        {
            var gm = GameManager.I;
            var p = PlayerCarController.I;
            var rt = RingTrack.Active;
            if (gm == null || p == null || rt == null) return;
            float now = Time.unscaledTime;

            // с друзьями пауза гонку не останавливает — часы идут (одному на паузе время стоит само)
            if ((gm.State == GameState.Racing || gm.State == GameState.Paused) && !Finished)
            {
                Clock += Time.deltaTime;
                if (IsRace) Laps(p, rt);
            }

            if (Multi) Standings(gm, now);

            // замедление на финише (1,5 с)
            if (_slowUntil > 0f)
            {
                if (now < _slowUntil && gm.State != GameState.Paused) { Time.timeScale = 0.5f; _slowing = true; }
                else
                {
                    _slowUntil = -1f;
                    if (_slowing && gm.State != GameState.Paused) Time.timeScale = 1f;
                    _slowing = false;
                }
            }
        }

        void Laps(PlayerCarController p, RingTrack rt)
        {
            float len = rt.Length;
            float d = p.Z - LapsDone * len; // путь внутри текущего круга
            if (d >= 0f)
            {
                // отметки каждые 50 м и отрыв от лучшего круга в этой точке
                while (_marks.Count * SplitStep <= d && _marks.Count * SplitStep < len) _marks.Add(LapClock);
                var best = SaveSystem.Data.ringSplits;
                float f = d / SplitStep;
                int i = Mathf.FloorToInt(f);
                if (i >= 1 && best.Count > i + 1) Delta = LapClock - Mathf.Lerp(best[i], best[i + 1], f - i);
                // сектора
                int sec = Mathf.Clamp((int)(d / (len / Sectors)), 0, Sectors - 1);
                while (Sector < sec)
                {
                    SectorDone(Sector, LapClock - _secStart);
                    _secStart = LapClock;
                    Sector++;
                }
            }
            int done = Mathf.Max(0, Mathf.FloorToInt(p.Z / len));
            while (LapsDone < done && LapsDone < RingTrack.Laps)
            {
                float lap = Clock - _lapStart;
                SectorDone(Sectors - 1, lap - _secStart);
                float prevBest = BestLap;
                LapTimes.Add(lap);
                if (BestLap < 0f || lap < BestLap) BestLap = lap;
                var data = SaveSystem.Data;
                bool record = data.ringBestLap <= 0f || lap < data.ringBestLap;
                if (record)
                {
                    data.ringBestLap = lap;
                    data.ringSplits.Clear();
                    data.ringSplits.AddRange(_marks);
                    NewBestLap = true;
                    SaveSystem.Save();
                }
                _lapStart = Clock;
                _secStart = 0f;
                Sector = 0;
                _marks.Clear();
                Delta = float.NaN;
                for (int k = 0; k < Sectors; k++) SectorDelta[k] = float.NaN;
                LapsDone++;
                if (LapsDone >= RingTrack.Laps) { Finish(); break; }
                // баннеры: рекорд кольца / лучший круг / новый круг, и «последний круг»
                if (record && prevBest > 0f) _banners.Record("РЕКОРД КОЛЬЦА!", lap);
                else if (prevBest > 0f && lap <= BestLap) _banners.BestLap(lap);
                else _banners.Lap(LapsDone + 1, lap, prevBest > 0f ? lap - prevBest : float.NaN);
                if (LapsDone == RingTrack.Laps - 1) _banners.LastLap();
                SoundFx.I?.Ui(1.6f);
            }
        }

        void SectorDone(int i, float t)
        {
            if (t <= 0f) return;
            var rec = SaveSystem.Data.ringSectors;
            while (rec.Count < Sectors) rec.Add(0f);
            float prev = _lastSectors[i];
            if (rec[i] <= 0f || t < rec[i])
            {
                SectorDelta[i] = rec[i] > 0f ? t - rec[i] : 0f;
                SectorKind[i] = 2;
                rec[i] = t;
            }
            else
            {
                SectorDelta[i] = t - rec[i];
                SectorKind[i] = prev > 0f && t < prev ? 1 : 0;
            }
            _lastSectors[i] = t;
            _hud?.FlashSector(i);
        }

        /// <summary>С друзьями или ботами: места, кто доехал, кто ушёл, обгоны.</summary>
        void Standings(GameManager gm, float now)
        {
            var field = Field;
            int n = 0;
            foreach (var q in field) if (InField(q)) n++;
            Racers = Mathf.Max(1, n);
            if (!Finished) Place = PlaceOf(Me);

            // свой финиш с друзьями: ждём от хозяина место (не дольше 4 с)
            if (_waitPlace > 0f)
            {
                var me = Me;
                if (me != null && me.FinishPlace > 0 || now > _waitPlace)
                {
                    _waitPlace = -1f;
                    if (me != null && me.FinishPlace > 0) Place = me.FinishPlace;
                    Award();
                }
            }

            if (gm.State != GameState.Racing && gm.State != GameState.Paused && gm.State != GameState.Results) return;
            // обгоны (не в первые секунды и не после финиша)
            if (!Finished && IsRace && gm.State == GameState.Racing && Clock > 4f)
            {
                if (_shownPlace == 0) _shownPlace = Place;
                if (Place != _shownPlace && now > _placeQuietUntil)
                {
                    _banners.PlaceChange(_shownPlace - Place);
                    _shownPlace = Place;
                    _placeQuietUntil = now + 0.6f;
                }
            }
            else _shownPlace = Place;

            // друзья доехали / вышли из гонки
            foreach (var q in field)
            {
                if (IsMe(q)) continue;
                if (q.FinishPlace > 0 && IsRace && _saidFinish.Add(q.Id))
                    _banners.FriendFinished(q.Nick, q.FinishPlace, ColorOf(q));
                if (q.InRace) _inRace.Add(q.Id);
                else if (_inRace.Remove(q.Id) && q.FinishPlace == 0) _banners.Note(q.Nick + " вышел из гонки");
            }
            _gone.Clear();
            foreach (byte id in _inRace)
            {
                bool here = false;
                foreach (var q in field) if (q.Id == id) here = true;
                if (!here) _gone.Add(id);
            }
            foreach (byte id in _gone) { _inRace.Remove(id); _banners.Note("друг вышел из комнаты"); }
        }

        void Finish()
        {
            Finished = true;
            FinishTime = Clock;
            FinishedAt = Time.unscaledTime;
            var d = SaveSystem.Data;
            NewBestTime = d.ringBestTime <= 0f || FinishTime < d.ringBestTime;
            if (NewBestTime) d.ringBestTime = FinishTime;
            SoundFx.I?.Fanfare(1);
            _slowUntil = Time.unscaledTime + 1.5f;
            if (Online)
            {
                Room.I.Finish(FinishTime, BestLap);
                _waitPlace = Time.unscaledTime + 4f;
                return;
            }
            if (Bots)
            {
                RingBots.I.MyFinish(FinishTime);
                Place = RingBots.I.Me.FinishPlace;
            }
            Award();
        }

        void Award()
        {
            // за место: один — 1 000; с друзьями 1-е 5 000, 2-е 3 000, 3-е 2 000, дальше 1 000
            Coins = Racers <= 1 ? 1000 : Place == 1 ? 5000 : Place == 2 ? 3000 : Place == 3 ? 2000 : 1000;
            GameManager.I.EndRing(Coins);
        }

        /// <summary>С друзьями: гонка кончилась (все доехали или прошло 30 с после первого). Кто не доехал — 500 монет.</summary>
        public void ForceEnd()
        {
            if (GameManager.I == null || !IsRace) return;
            if (Finished)
            {
                if (_waitPlace > 0f)
                {
                    _waitPlace = -1f;
                    var me = Me;
                    if (me != null && me.FinishPlace > 0) Place = me.FinishPlace;
                    Award();
                }
                return;
            }
            Finished = true;
            Dnf = true;
            FinishTime = -1f;
            FinishedAt = Time.unscaledTime;
            if (Multi) Place = PlaceOf(Me);
            Coins = 500;
            GameManager.I.EndRing(Coins);
        }

        public static string Fmt(float t)
        {
            if (t < 0f) return "—";
            int m = (int)(t / 60f);
            return $"{m}:{t - m * 60f:00.00}";
        }

        void OnState(GameState s)
        {
            _hud?.OnState(s);
            _results?.OnState(s);
        }
    }
}
