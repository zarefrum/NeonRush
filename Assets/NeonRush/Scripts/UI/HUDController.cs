using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>
    /// Весь интерфейс игры. Собирается кодом при запуске (префабы не нужны):
    /// очки и рекорд слева сверху, множитель по центру, спидометр справа снизу, район слева снизу,
    /// плюс экраны: меню, отсчёт, пауза, результаты.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        static readonly Color White = new Color(1f, 1f, 1f, 1f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
        static readonly Color Cyan = new Color(0.3f, 0.95f, 1f);
        static readonly Color Pink = new Color(1f, 0.25f, 0.7f);

        Font _font;
        Sprite _white, _ring, _disc;

        // HUD
        GameObject _hud;
        Text _score, _best, _clean, _mult, _zone, _zoneDist, _distance;
        SpeedometerUI _speedo;
        RectTransform _multRT;
        RectTransform _popupRoot;
        float _shownScore;
        float _multPulse;

        // экраны
        GameObject _pause, _results;
        Text _countdown;
        Text _resTitle, _resScore, _resLines, _resValues, _resHint;
        float _resultsTime;

        // режимы, ник, кейсы, музыка
        Text _track, _bomb, _bombWindow, _wrong, _test, _resCoins, _resNext;
        GameObject _nickPanel;
        Text _nickText, _nickHint;
        readonly List<(RectTransform rt, Vector2 v)> _coins = new List<(RectTransform, Vector2)>();
        int _coinsMade;
        string _nick = "";
        bool _nickOpen;
        Text _pauseHint;
        Text[] _ringHide;
        int _lockFrame;

        class Popup { public Text text; public RectTransform rt; public float age; public bool big; }
        readonly List<Popup> _popups = new List<Popup>();

        public static HUDController I { get; private set; }

        void Awake()
        {
            I = this;
            _font = UiFont.Get;
            var w = new Texture2D(4, 4);
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
            w.SetPixels32(px);
            w.Apply();
            _white = Sprite.Create(w, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            var ring = TextureFactory.Ring(256, 20f);
            _ring = Sprite.Create(ring, new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f));
            var disc = TextureFactory.Disc(128);
            _disc = Sprite.Create(disc, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f));

            BuildCanvas();
            gameObject.AddComponent<MenuUI>();
        }

        void Start()
        {
            if (ScoreManager.I != null)
            {
                ScoreManager.I.OnPopup += AddPopup;
                ScoreManager.I.OnMultiplierChanged += _ => _multPulse = 1f;
            }
            if (GameManager.I != null)
            {
                GameManager.I.OnStateChanged += OnState;
            }
            OnState(GameManager.I != null ? GameManager.I.State : GameState.Racing);
        }

        void OnDestroy()
        {
            if (_nickOpen) CloseNick();
            if (ScoreManager.I != null) ScoreManager.I.OnPopup -= AddPopup;
            if (GameManager.I != null)
            {
                GameManager.I.OnStateChanged -= OnState;
            }
        }

        // ------------------------------------------------------------------
        // Построение
        // ------------------------------------------------------------------
        void BuildCanvas()
        {
            var cgo = new GameObject("HUD Canvas");
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = cgo.transform;

            // ---------- HUD ----------
            _hud = Panel(root, "HUD");
            var hud = _hud.transform;

            _score = Label(hud, "Score", new Vector2(0, 1), new Vector2(40, -24), new Vector2(900, 70), 54, TextAnchor.UpperLeft, White, true);
            Glow(_score, Pink);
            _best = Label(hud, "Best", new Vector2(0, 1), new Vector2(44, -92), new Vector2(700, 30), 22, TextAnchor.UpperLeft, Dim, true);
            _clean = Label(hud, "Clean", new Vector2(0, 1), new Vector2(44, -120), new Vector2(700, 28), 19, TextAnchor.UpperLeft, Cyan, true);
            _clean.text = "CLEAN DRIVE";
            Glow(_clean, new Color(0, 0.6f, 1f, 0.6f));

            _mult = Label(hud, "Mult", new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(400, 64), 50, TextAnchor.UpperCenter, Pink, true);
            Glow(_mult, new Color(1f, 0f, 0.6f, 0.7f));
            _multRT = _mult.rectTransform;

            var pr = new GameObject("Popups", typeof(RectTransform));
            pr.transform.SetParent(hud, false);
            _popupRoot = (RectTransform)pr.transform;
            Anchor(_popupRoot, new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(10, 10));

            _speedo = SpeedometerUI.Create(hud, _font, 310f);

            _zone = Label(hud, "Zone", new Vector2(0, 0), new Vector2(44, 96), new Vector2(700, 34), 28, TextAnchor.LowerLeft, Cyan, true);
            Glow(_zone, new Color(0, 0.6f, 1f, 0.6f));
            _zoneDist = Label(hud, "ZoneDist", new Vector2(0, 0), new Vector2(46, 66), new Vector2(700, 28), 20, TextAnchor.LowerLeft, White, true);
            _distance = Label(hud, "Distance", new Vector2(0, 0), new Vector2(46, 38), new Vector2(700, 26), 18, TextAnchor.LowerLeft, Dim, true);

            // ---------- Отсчёт ----------
            _countdown = Label(root, "Countdown", new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(800, 240), 170, TextAnchor.MiddleCenter, White, true);
            Glow(_countdown, Pink);

            // ---------- Бомба, встречка, трек ----------
            _bomb = Label(hud, "Bomb", new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(500, 84), 72, TextAnchor.UpperCenter, White, true);
            Glow(_bomb, new Color(1f, 0.3f, 0f));
            _bombWindow = Label(hud, "BombWindow", new Vector2(0.5f, 1), new Vector2(0, -176), new Vector2(700, 34), 26, TextAnchor.UpperCenter, White, true);
            _wrong = Label(hud, "WrongWay", new Vector2(0.5f, 1), new Vector2(0, -88), new Vector2(700, 40), 30, TextAnchor.UpperCenter, new Color(1f, 0.6f, 0.2f), true);
            _wrong.text = "ВСТРЕЧКА  ×2";
            Glow(_wrong, new Color(1f, 0.3f, 0f));
            _test = Label(hud, "TestDrive", new Vector2(0.5f, 1), new Vector2(0, -88), new Vector2(1200, 40), 32, TextAnchor.UpperCenter, new Color(0.3f, 0.95f, 1f), true);
            Glow(_test, Cyan);
            _test.gameObject.SetActive(false);
            _track = Label(root, "Track", new Vector2(1, 1), new Vector2(-40, -30), new Vector2(900, 36), 26, TextAnchor.UpperRight, White, true);
            Glow(_track, Cyan);

            // ---------- Ник ----------
            _nickPanel = Panel(root, "Nick");
            var ns = Img(_nickPanel.transform, "Shade", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0f, 0.06f, 0.88f));
            Stretch(ns.rectTransform);
            var nt = Label(_nickPanel.transform, "Title", new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(1400, 90), 64, TextAnchor.MiddleCenter, White, true);
            nt.text = "КАК ТЕБЯ ЗОВУТ?";
            Glow(nt, Pink);
            _nickText = Label(_nickPanel.transform, "Value", new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1400, 110), 84, TextAnchor.MiddleCenter, Cyan, true);
            _nickHint = Label(_nickPanel.transform, "Hint", new Vector2(0.5f, 0.5f), new Vector2(0, -120), new Vector2(1600, 90), 28, TextAnchor.MiddleCenter, Dim, false);
            _nickHint.text = "Набери ник и нажми ENTER.      ESC — отмена\nУ каждого ника свои монеты, машины и рекорды на этом компьютере.";
            _nickPanel.SetActive(false);

            // ---------- Пауза ----------
            _pause = Panel(root, "Pause");
            var pause = _pause.transform;
            var ps = Img(pause, "Shade", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.65f));
            Stretch(ps.rectTransform);
            var pt = Label(pause, "Title", new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1000, 160), 130, TextAnchor.MiddleCenter, White, true);
            pt.text = "ПАУЗА";
            Glow(pt, Cyan);
            var ph = Label(pause, "Hint", new Vector2(0.5f, 0.5f), new Vector2(0, -275), new Vector2(1600, 110), 30, TextAnchor.MiddleCenter, Dim, true);
            ph.text = "ESC — продолжить      R — заново      M — закончить      TAB — выбор трека\nстрелки или мышь — громкость      − / + — руль";
            _pauseHint = ph;
            VolumePanel.Create(pause, new Vector2(0, -90), 1.5f, true);

            // ---------- Результаты ----------
            _results = Panel(root, "Results");
            var res = _results.transform;
            var rs = Img(res, "Shade", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0f, 0.06f, 0.72f));
            Stretch(rs.rectTransform);
            _resTitle = Label(res, "Title", new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1600, 120), 96, TextAnchor.MiddleCenter, White, true);
            Glow(_resTitle, Pink);
            _resScore = Label(res, "Score", new Vector2(0.5f, 0.5f), new Vector2(0, 200), new Vector2(1600, 140), 128, TextAnchor.MiddleCenter, Cyan, true);
            Glow(_resScore, new Color(0, 0.5f, 1f, 0.8f));
            // две колонки: названия справа налево, значения слева направо — ровно по центру экрана
            _resLines = Label(res, "Labels", new Vector2(0.5f, 0.5f), new Vector2(-20, -10), new Vector2(500, 300), 34, TextAnchor.MiddleRight, Dim, false);
            _resLines.rectTransform.pivot = new Vector2(1f, 0.5f);
            _resLines.lineSpacing = 1.15f;
            _resLines.text = "Дистанция\nМакс. скорость\nОбгоны впритык\nЛучшее комбо\nРекорд";
            _resValues = Label(res, "Values", new Vector2(0.5f, 0.5f), new Vector2(20, -10), new Vector2(500, 300), 34, TextAnchor.MiddleLeft, White, true);
            _resValues.rectTransform.pivot = new Vector2(0f, 0.5f);
            _resValues.lineSpacing = 1.15f;
            _resCoins = Label(res, "Coins", new Vector2(0.5f, 0.5f), new Vector2(0, -196), new Vector2(1600, 80), 60, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.32f), true);
            Glow(_resCoins, new Color(1f, 0.5f, 0f));
            _resNext = Label(res, "Next", new Vector2(0.5f, 0.5f), new Vector2(0, -282), new Vector2(1600, 90), 26, TextAnchor.MiddleCenter, White, false);
            _resHint = Label(res, "Hint", new Vector2(0.5f, 0.5f), new Vector2(0, -400), new Vector2(1600, 60), 38, TextAnchor.MiddleCenter, Pink, true);
            _resHint.text = "ENTER — ЕЩЁ РАЗ        ESC — В МЕНЮ";
        }

        // ------------------------------------------------------------------
        // Обновление
        // ------------------------------------------------------------------
        void OnState(GameState s)
        {
            _hud.SetActive(s == GameState.Countdown || s == GameState.Racing || s == GameState.Paused || s == GameState.Crashed);
            _pause.SetActive(s == GameState.Paused);
            if (_pauseHint != null) _pauseHint.text = GameManager.InRoom
                ? "ESC — продолжить      M — выйти в комнату      TAB — музыка\nс друзьями гонка на паузе не останавливается"
                : "ESC — продолжить      R — заново      M — закончить      TAB — выбор трека\nстрелки или мышь — громкость      − / + — руль";
            _results.SetActive(s == GameState.Results && !Modes.Ring); // у кольца свои итоги (RingRace)
            _countdown.gameObject.SetActive(s == GameState.Countdown || s == GameState.Racing);
            if (s == GameState.Results) _resultsTime = Time.unscaledTime;
            if (s == GameState.Title)
            {
                if (!SaveSystem.HasNick && GameInput.Auto == null) OpenNick();
            }
        }

        void Update()
        {
            var gm = GameManager.I;
            var p = PlayerCarController.I;
            var sc = ScoreManager.I;
            if (gm == null || p == null || sc == null) return;
            float dt = Time.unscaledDeltaTime;
            UpdateTrack();
            if (!_nickOpen && !PromoConsole.Busy && !MusicPicker.Busy && !AccountWindow.Busy && !RoomCodeWindow.Busy && GameInput.UiLock && Time.frameCount > _lockFrame) GameInput.UiLock = false;

            switch (gm.State)
            {
                case GameState.Title:
                    if (_nickOpen) UpdateNick();
                    return;
                case GameState.Results:
                    UpdateResults(gm, p, sc);
                    return;
            }

            // отсчёт 3-2-1-GO
            if (Modes.Ring) _countdown.text = ""; // на кольце — стартовые огни (StartLights)
            else if (gm.State == GameState.Countdown && Room.Holding)
            {
                // комната: ждём, пока трассу загрузят все
                _countdown.text = "<size=70>ЖДЁМ ДРУЗЕЙ" + new string('.', 1 + (int)(Time.unscaledTime * 2.5f) % 3) + "</size>";
                _countdown.rectTransform.localScale = Vector3.one;
                _countdown.color = new Color(1f, 1f, 1f, 0.9f);
            }
            else if (gm.State == GameState.Countdown)
            {
                int n = Mathf.CeilToInt(gm.CountdownLeft);
                _countdown.text = n.ToString();
                float frac = gm.CountdownLeft - Mathf.Floor(gm.CountdownLeft);
                _countdown.rectTransform.localScale = Vector3.one * (1f + frac * 0.6f);
                _countdown.color = new Color(1, 1, 1, Mathf.Clamp01(frac * 2f + 0.2f));
            }
            else if (gm.State == GameState.Racing && gm.RaceTime < 0.9f)
            {
                _countdown.text = "GO!";
                _countdown.color = new Color(0.3f, 1f, 1f, 1f - gm.RaceTime / 0.9f);
                _countdown.rectTransform.localScale = Vector3.one * (1f + gm.RaceTime * 0.5f);
            }
            else _countdown.text = "";

            // очки
            _shownScore = Mathf.Lerp(_shownScore, (float)sc.Score, 1f - Mathf.Exp(-12f * dt));
            if (Mathf.Abs(_shownScore - (float)sc.Score) < 1f) _shownScore = (float)sc.Score;
            _score.text = ScoreManager.Fmt(_shownScore);
            long best = System.Math.Max(SaveSystem.Data.bestByMode[(int)Modes.Current], (long)sc.Score);
            _best.text = "BEST  " + ScoreManager.Fmt(best);
            _clean.gameObject.SetActive(p.CleanDrive);

            // множитель
            _mult.text = "×" + sc.Multiplier;
            _mult.color = Color.Lerp(Cyan, Pink, (sc.Multiplier - 1) / 9f);
            _multPulse = Mathf.MoveTowards(_multPulse, 0f, dt * 3f);
            _multRT.localScale = Vector3.one * (1f + _multPulse * 0.45f);

            // режимы
            bool bomb = Modes.Current == GameMode.Bomb && BombTimer.I != null;
            _bomb.gameObject.SetActive(bomb);
            _bombWindow.gameObject.SetActive(bomb);
            _test.gameObject.SetActive(Modes.TestDrive);
            if (Modes.TestDrive) _test.text = $"ПРОБНЫЙ ЗАЕЗД:  {Garage.Current.name}   {Mathf.CeilToInt(Mathf.Max(0f, GameManager.TestDriveSeconds - gm.RaceTime))} с      ESC, M — в гараж";
            _wrong.gameObject.SetActive(ScoreManager.OnWrongSide && gm.State == GameState.Racing);
            _popupRoot.anchoredPosition = new Vector2(0, bomb ? -222f : Modes.OncomingRoad ? -136f : -100f);
            if (bomb)
            {
                float left = BombTimer.I.TimeLeft;
                bool hot = left < 10f && Mathf.Repeat(Time.unscaledTime * (left < 5f ? 5f : 2.5f), 1f) < 0.5f;
                _bomb.text = left.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                _bomb.color = hot ? new Color(1f, 0.2f, 0.15f) : left < 10f ? new Color(1f, 0.7f, 0.3f) : White;
                float w = BombTimer.I.WindowLeft;
                _bombWindow.text = gm.RaceTime < BombTimer.I.grace ? "РАЗГОНЯЙСЯ!" : $"ОБГОНИ ЗА  {Mathf.Max(0f, w).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}";
                _bombWindow.color = w < 2f ? new Color(1f, 0.35f, 0.3f) : White;
            }

            // спидометр
            _speedo.gameObject.SetActive(CameraFollow.I == null || !CameraFollow.I.Inside); // в салоне свои приборы
            _speedo.Tick(p, dt);

            // район
            var road = RoadGenerator.I;
            if (road != null)
            {
                _zone.text = road.CurrentZoneName;
                _zoneDist.text = $"{Mathf.RoundToInt(road.MetersToNextZone / 10f) * 10} m";
            }
            _distance.text = $"{p.Distance / 1000.0:0.00} km";
            if (Modes.Ring)
            {
                // на кольце нет очков, районов и встречки: круги и время показывает RingRace
                if (_ringHide == null) _ringHide = new[] { _score, _best, _clean, _mult, _zone, _zoneDist, _distance, _wrong, _bomb };
                foreach (var t in _ringHide) if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);
            }

            UpdatePopups(dt);
        }

        // ------------------------------------------------------------------
        // Музыка, ник, кейс
        // ------------------------------------------------------------------
        void UpdateTrack()
        {
            var mp = MusicPlayer.I;
            if (mp == null) return;
            float age = Time.unscaledTime - mp.ShownAt;
            bool menu = GameManager.I.State == GameState.Title || GameManager.I.State == GameState.Paused;
            float a = menu ? 0.8f : Mathf.Clamp01((4.5f - age) / 0.6f);
            _track.text = string.IsNullOrEmpty(mp.Now) ? (menu ? "музыка: положи mp3 в папку Music" : "") : "♪  " + mp.Now;
            _track.color = new Color(1, 1, 1, a);
            // в меню справа сверху монеты — название трека ниже
            bool title = GameManager.I.State == GameState.Title, main = title && MenuUI.I != null && MenuUI.I.Current == MenuUI.Screen.Main;
            _track.rectTransform.anchoredPosition = !title ? new Vector2(-40, -30) : main ? new Vector2(-30, -92) : new Vector2(-30, -1052);
            _track.fontSize = !title ? 26 : main ? 19 : 15;
        }

        public void OpenNick()
        {
            _nickOpen = true;
            _nick = "";
            GameInput.UiLock = true;
            _nickPanel.SetActive(true);
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null) UnityEngine.InputSystem.Keyboard.current.onTextInput += NickChar;
#endif
        }

        void NickChar(char c)
        {
            if (char.IsControl(c) || _nick.Length >= 16) return;
            if (char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-' || c == '.') _nick += c;
        }

        void CloseNick()
        {
            _nickOpen = false;
            _nickPanel.SetActive(false);
            _lockFrame = Time.frameCount; // тот же Enter не должен сразу начать заезд
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null) UnityEngine.InputSystem.Keyboard.current.onTextInput -= NickChar;
#endif
        }

        void UpdateNick()
        {
            _nickText.text = _nick + (Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? "|" : " ");
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) { CloseNick(); return; }
            if (k.backspaceKey.wasPressedThisFrame && _nick.Length > 0) _nick = _nick.Substring(0, _nick.Length - 1);
            bool ok = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
            bool cancel = k.escapeKey.wasPressedThisFrame;
#else
            bool ok = true, cancel = false;
#endif
            if (ok && _nick.Trim().Length > 0) Login(_nick);
            else if (cancel) CloseNick();
        }

        public void Login(string nick)
        {
            int map = SaveSystem.Data.map;
            SaveSystem.Login(nick);
            CloseNick();
            SaveSystem.Data.map = map; // карта уже построена — оставляем её
            SaveSystem.Save();
            PlayerCarController.I.Rebuild();
            RoadGenerator.I.ApplyMode();
            MenuUI.I?.Refresh();
        }

        void UpdateResults(GameManager gm, PlayerCarController p, ScoreManager sc)
        {
            float t = Time.unscaledTime - _resultsTime;
            float k = Mathf.Clamp01(t / 1.4f);
            k = 1f - (1f - k) * (1f - k);
            _resTitle.text = gm.NewRecord ? "НОВЫЙ РЕКОРД!" : BombTimer.I != null && BombTimer.I.Exploded ? "БУМ! ВРЕМЯ ВЫШЛО" : "ЗАЕЗД ОКОНЧЕН";
            _resTitle.color = gm.NewRecord
                ? Color.Lerp(Pink, Color.white, Mathf.PingPong(Time.unscaledTime * 3f, 1f))
                : Color.white;
            _resScore.text = ScoreManager.Fmt(sc.Score * k);

            var d = SaveSystem.Data;
            _resValues.text =
                $"{p.Distance / 1000.0:0.00} км\n" +
                $"{Mathf.RoundToInt(p.MaxReachedKmh)} км/ч\n" +
                $"{sc.NearMisses}\n" +
                $"×{sc.BestCombo}\n" +
                $"{ScoreManager.Fmt(d.bestByMode[(int)Modes.Current])}";
            float c = Mathf.Clamp01((t - 0.5f) / 1.3f);
            _resCoins.text = "+" + ScoreManager.Fmt(System.Math.Round(gm.CreditsEarned * (1.0 - System.Math.Pow(1.0 - c, 2)))) + " монет";
            string parts = $"очки {ScoreManager.Fmt(gm.CoinScore)}   ·   дистанция {ScoreManager.Fmt(gm.CoinDistance)}   ·   обгоны впритык {ScoreManager.Fmt(gm.CoinNear)}" + (gm.CoinQuests > 0 ? $"   ·   <color=#66FF99>задания дня {ScoreManager.Fmt(gm.CoinQuests)}</color>" : "");
            var crates = Garage.Crates;
            string next = null;
            for (int i = crates.Length - 1; i >= 0 && next == null; i--)
                if (d.credits >= crates[i].price) next = $"У тебя {ScoreManager.Fmt(d.credits)} — хватает на кейс «{crates[i].name}»!" + (i + 1 < crates.Length ? $"  До «{crates[i + 1].name}» ещё {ScoreManager.Fmt(crates[i + 1].price - d.credits)}" : "");
            _resNext.text = parts + "\n" + (next ?? $"У тебя {ScoreManager.Fmt(d.credits)}. До кейса «{crates[0].name}» не хватает {ScoreManager.Fmt(crates[0].price - d.credits)}");
            PourCoins(t, gm.CreditsEarned);
            _resHint.color = new Color(_resHint.color.r, _resHint.color.g, _resHint.color.b, t > 1f ? 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.5f)) : 0f);
        }

        /// <summary>Монеты сыплются сверху, пока счётчик растёт.</summary>
        void PourCoins(float t, long earned)
        {
            int want = (int)Mathf.Clamp(earned / 40f, 0f, 70f);
            if (t > 0.5f && _coinsMade < want && _coinsMade < (t - 0.5f) / 1.3f * want)
            {
                var im = Img(_results.transform, "Coin", new Vector2(0.5f, 0.5f), new Vector2(Random.Range(-420f, 420f), 600f), Vector2.one * Random.Range(22f, 34f), new Color(1f, Random.Range(0.72f, 0.86f), 0.28f));
                im.sprite = _disc;
                im.transform.SetSiblingIndex(1);
                _coins.Add((im.rectTransform, new Vector2(Random.Range(-60f, 60f), Random.Range(-300f, 0f))));
                _coinsMade++;
                if (_coinsMade % 4 == 0) SoundFx.I?.Tick();
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = 0; i < _coins.Count; i++)
            {
                var (rt, v) = _coins[i];
                if (rt == null) continue;
                v.y -= 1900f * dt;
                rt.anchoredPosition += v * dt;
                rt.localScale = new Vector3(Mathf.Abs(Mathf.Cos(Time.unscaledTime * 9f + i)), 1f, 1f);
                _coins[i] = (rt, v);
                if (rt.anchoredPosition.y < -700f) Destroy(rt.gameObject);
            }
        }

        // ------------------------------------------------------------------
        // Всплывающие надписи
        // ------------------------------------------------------------------
        void AddPopup(string text, Color color, bool big)
        {
            var lbl = Label(_popupRoot, "Popup", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000, big ? 46 : 34), big ? 36 : 26, TextAnchor.MiddleCenter, color, true);
            lbl.text = text;
            Glow(lbl, new Color(color.r * 0.6f, color.g * 0.3f, color.b, 0.8f));
            _popups.Insert(0, new Popup { text = lbl, rt = lbl.rectTransform, age = 0f, big = big });
            while (_popups.Count > 5)
            {
                Destroy(_popups[_popups.Count - 1].text.gameObject);
                _popups.RemoveAt(_popups.Count - 1);
            }
        }

        void UpdatePopups(float dt)
        {
            const float life = 1.6f;
            float y = 0f;
            for (int i = 0; i < _popups.Count; i++)
            {
                var p = _popups[i];
                p.age += dt;
                float h = p.big ? 44f : 32f;
                float pop = p.age < 0.1f ? 1f + (0.1f - p.age) * 2f : 1f;
                p.rt.localScale = Vector3.one * pop;
                var target = new Vector2(0, -y - h / 2f);
                p.rt.anchoredPosition = Vector2.Lerp(p.rt.anchoredPosition, target, 1f - Mathf.Exp(-14f * dt));
                var c = p.text.color;
                c.a = Mathf.Clamp01((life - p.age) / 0.4f);
                p.text.color = c;
                y += h;
            }
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                if (_popups[i].age > life)
                {
                    Destroy(_popups[i].text.gameObject);
                    _popups.RemoveAt(i);
                }
            }
        }

        // ------------------------------------------------------------------
        // Помощники
        // ------------------------------------------------------------------
        static GameObject Panel(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            return go;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        Text Label(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize,
            TextAnchor align, Color color, bool boldItalic)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.fontStyle = boldItalic ? UiFont.Strong : FontStyle.Normal;
            t.alignment = align;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            Anchor(t.rectTransform, anchor, pos, size);
            return t;
        }

        Image Img(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = _white;
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return img;
        }

        /// <summary>«Неоновое свечение» текста: цветная обводка + тень.</summary>
        static void Glow(Text t, Color c, float size = 3f)
        {
            // v4: «взрослый» стиль — без толстой цветной обводки, только тонкий цветной край и мягкая тень
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(c.r, c.g, c.b, 0.22f);
            o.effectDistance = new Vector2(1.2f, -1.2f);
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.55f);
            s.effectDistance = new Vector2(2, -2);
        }
    }
}
