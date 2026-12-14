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
        GameObject _title, _pause, _results;
        Text _countdown, _titleHint, _titleStats, _titleCar;
        Text _resTitle, _resScore, _resLines, _resValues, _resHint;
        float _resultsTime;

        class Popup { public Text text; public RectTransform rt; public float age; public bool big; }
        readonly List<Popup> _popups = new List<Popup>();

        void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
                GameManager.I.OnCarChanged += UpdateCarName;
            }
            OnState(GameManager.I != null ? GameManager.I.State : GameState.Racing);
        }

        void OnDestroy()
        {
            if (ScoreManager.I != null) ScoreManager.I.OnPopup -= AddPopup;
            if (GameManager.I != null)
            {
                GameManager.I.OnStateChanged -= OnState;
                GameManager.I.OnCarChanged -= UpdateCarName;
            }
        }

        void UpdateCarName()
        {
            var p = PlayerCarController.I;
            if (_titleCar == null || p == null) return;
            _titleCar.text = PlayerCarController.CarCount > 1 ? $"<   {p.CarName}   >" : p.CarName;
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

            // ---------- Меню ----------
            _title = Panel(root, "Title");
            var title = _title.transform;
            var shade = Img(title, "Shade", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0f, 0.06f, 0.45f));
            Stretch(shade.rectTransform);
            var logo = Label(title, "Logo", new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(1600, 220), 190, TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.9f), true);
            logo.text = "NEON RUSH";
            Glow(logo, new Color(1f, 0f, 0.7f, 0.9f), 6f);
            var tag = Label(title, "Tagline", new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1600, 50), 34, TextAnchor.MiddleCenter, Cyan, true);
            tag.text = "ЕДЬ БЫСТРО.  ОБГОНЯЙ ВПРИТЫК.  НЕ ВРЕЖЬСЯ.";
            _titleHint = Label(title, "Hint", new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1200, 70), 54, TextAnchor.MiddleCenter, White, true);
            _titleHint.text = "ENTER — СТАРТ";
            Glow(_titleHint, Pink);
            _titleStats = Label(title, "Stats", new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(1400, 44), 30, TextAnchor.MiddleCenter, Dim, true);
            _titleCar = Label(title, "Car", new Vector2(0.5f, 0.5f), new Vector2(0, -235), new Vector2(1200, 60), 46, TextAnchor.MiddleCenter, Cyan, true);
            Glow(_titleCar, new Color(0, 0.6f, 1f, 0.6f));
            var carHint = Label(title, "CarHint", new Vector2(0.5f, 0.5f), new Vector2(0, -285), new Vector2(1200, 34), 24, TextAnchor.MiddleCenter, Dim, false);
            carHint.text = "A / D  или  ← / →  — выбрать машину";
            var credits = Label(title, "Credits", new Vector2(0.5f, 0), new Vector2(0, 128), new Vector2(1800, 34), 18, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.35f), false);
            credits.text = ModelLibrary.I != null && !string.IsNullOrEmpty(ModelLibrary.I.credits)
                ? "3D-модели: Sketchfab, лицензия CC BY 4.0 — VuckyZ, vecarz, Daniel Zhabotinsky, Comrade1280, 99.Miles, KMB3D, YadroGames (полный список — CREDITS.txt)"
                : "";
            var controls = Label(title, "Controls", new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(1800, 80), 26, TextAnchor.MiddleCenter, Dim, false);
            controls.text = "W / ↑  газ      S / ↓  тормоз      A D / ← →  руль      SHIFT  нитро      C  камера      ESC  пауза      Q  выход\n" +
                            "Геймпад: триггеры — газ/тормоз, левый стик — руль, A — нитро, Y — камера, Start — пауза";

            // ---------- Пауза ----------
            _pause = Panel(root, "Pause");
            var pause = _pause.transform;
            var ps = Img(pause, "Shade", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.65f));
            Stretch(ps.rectTransform);
            var pt = Label(pause, "Title", new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1000, 160), 130, TextAnchor.MiddleCenter, White, true);
            pt.text = "ПАУЗА";
            Glow(pt, Cyan);
            var ph = Label(pause, "Hint", new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1600, 60), 36, TextAnchor.MiddleCenter, Dim, true);
            ph.text = "ESC — продолжить      R — заново      M — в меню";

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
            _resLines = Label(res, "Labels", new Vector2(0.5f, 0.5f), new Vector2(-20, -60), new Vector2(500, 360), 36, TextAnchor.MiddleRight, Dim, false);
            _resLines.rectTransform.pivot = new Vector2(1f, 0.5f);
            _resLines.lineSpacing = 1.15f;
            _resLines.text = "Дистанция\nМакс. скорость\nNear miss\nЛучшее комбо\nРекорд\nКредиты";
            _resValues = Label(res, "Values", new Vector2(0.5f, 0.5f), new Vector2(20, -60), new Vector2(500, 360), 36, TextAnchor.MiddleLeft, White, true);
            _resValues.rectTransform.pivot = new Vector2(0f, 0.5f);
            _resValues.lineSpacing = 1.15f;
            _resHint = Label(res, "Hint", new Vector2(0.5f, 0.5f), new Vector2(0, -330), new Vector2(1600, 60), 38, TextAnchor.MiddleCenter, Pink, true);
            _resHint.text = "ENTER — ЕЩЁ РАЗ        ESC — В МЕНЮ";
        }

        // ------------------------------------------------------------------
        // Обновление
        // ------------------------------------------------------------------
        void OnState(GameState s)
        {
            _hud.SetActive(s == GameState.Countdown || s == GameState.Racing || s == GameState.Paused || s == GameState.Crashed);
            _title.SetActive(s == GameState.Title);
            _pause.SetActive(s == GameState.Paused);
            _results.SetActive(s == GameState.Results);
            _countdown.gameObject.SetActive(s == GameState.Countdown || s == GameState.Racing);
            if (s == GameState.Results) _resultsTime = Time.unscaledTime;
            if (s == GameState.Title)
            {
                var d = SaveSystem.Data;
                UpdateCarName();
                _titleStats.text = $"РЕКОРД  {ScoreManager.Fmt(d.bestScore)}        КРЕДИТЫ  {ScoreManager.Fmt(d.credits)}        ЗАЕЗДОВ  {d.runs}";
            }
        }

        void Update()
        {
            var gm = GameManager.I;
            var p = PlayerCarController.I;
            var sc = ScoreManager.I;
            if (gm == null || p == null || sc == null) return;
            float dt = Time.unscaledDeltaTime;

            switch (gm.State)
            {
                case GameState.Title:
                    _titleHint.color = new Color(1, 1, 1, 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.5f)));
                    return;
                case GameState.Results:
                    UpdateResults(gm, p, sc);
                    return;
            }

            // отсчёт 3-2-1-GO
            if (gm.State == GameState.Countdown)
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
            long best = System.Math.Max(SaveSystem.Data.bestScore, (long)sc.Score);
            _best.text = "BEST  " + ScoreManager.Fmt(best);
            _clean.gameObject.SetActive(p.CleanDrive);

            // множитель
            _mult.text = "×" + sc.Multiplier;
            _mult.color = Color.Lerp(Cyan, Pink, (sc.Multiplier - 1) / 9f);
            _multPulse = Mathf.MoveTowards(_multPulse, 0f, dt * 3f);
            _multRT.localScale = Vector3.one * (1f + _multPulse * 0.45f);

            // спидометр
            _speedo.Tick(p, dt);

            // район
            var road = RoadGenerator.I;
            if (road != null)
            {
                _zone.text = road.CurrentZoneName;
                _zoneDist.text = $"{Mathf.RoundToInt(road.MetersToNextZone / 10f) * 10} m";
            }
            _distance.text = $"{p.Distance / 1000.0:0.00} km";

            UpdatePopups(dt);
        }

        void UpdateResults(GameManager gm, PlayerCarController p, ScoreManager sc)
        {
            float t = Time.unscaledTime - _resultsTime;
            float k = Mathf.Clamp01(t / 1.4f);
            k = 1f - (1f - k) * (1f - k);
            _resTitle.text = gm.NewRecord ? "НОВЫЙ РЕКОРД!" : "ЗАЕЗД ОКОНЧЕН";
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
                $"{ScoreManager.Fmt(d.bestScore)}\n" +
                $"+{ScoreManager.Fmt(gm.CreditsEarned)}   (всего {ScoreManager.Fmt(d.credits)})";
            _resHint.color = new Color(_resHint.color.r, _resHint.color.g, _resHint.color.b, t > 1f ? 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.5f)) : 0f);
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
            t.fontStyle = boldItalic ? FontStyle.BoldAndItalic : FontStyle.Normal;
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
