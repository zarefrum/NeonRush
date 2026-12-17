using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonRush
{
    /// <summary>
    /// Финиш на кольце: волна клетчатого флага, крупно «ФИНИШ» и место; через 2 с — экран итогов:
    /// слева таблица (место, ник, машина, время, лучший круг, отрыв), справа — круги столбиками, рекорды, монеты, карта.
    /// Кнопки настоящие: мышь и клавиатура (ENTER/ESC обрабатывает GameManager).
    /// </summary>
    public class RingResults : MonoBehaviour
    {
        RingRace _race;
        RectTransform _root, _wave, _finish, _panel;
        Text _finishTitle, _finishSub;
        readonly List<Image> _waveCells = new List<Image>();
        GameObject _shade;

        // итоги
        Text _title, _sub, _coins;
        RectTransform _table, _laps;
        readonly List<RowView> _rows = new List<RowView>();
        readonly List<NetPlayer> _order = new List<NetPlayer>();
        Btn _again, _menu;
        float _shownAt = -1f, _nextFill;
        long _coinShown = -1;
        bool _built;
        int _rowsDone = -1;

        class RowView
        {
            public RectTransform Rt;
            public UiShape Bg, Bar;
            public Text Place, Nick, Car, Time, Best, Gap;
        }

        class Btn
        {
            public RectTransform Rt;
            public UiShape Bg, Frame;
            public Text Label;
            public System.Action Act;
            public Color Accent;
        }

        public static RingResults Create(Transform canvas, RingRace race)
        {
            var rt = UiKit.Node(canvas, "Results", 0, 0, 0, 0);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var r = rt.gameObject.AddComponent<RingResults>();
            r._race = race;
            r._root = rt;
            r.BuildFinish();
            return r;
        }

        void BuildFinish()
        {
            // волна клетчатого флага по диагонали
            _wave = UiKit.Node(_root, "Wave", 0, 0, 1, 1);
            _wave.localRotation = Quaternion.Euler(0f, 0f, -28f);
            const float c = 70f;
            for (int i = 0; i < 6; i++)
                for (int j = -22; j <= 22; j++)
                {
                    var im = UiKit.Node(_wave, "Cell", (i - 2.5f) * c, j * c, c, c).gameObject.AddComponent<Image>();
                    im.color = (i + j) % 2 == 0 ? new Color(1f, 1f, 1f, 0.92f) : new Color(0.03f, 0.03f, 0.05f, 0.92f);
                    im.raycastTarget = false;
                    _waveCells.Add(im);
                }
            _wave.gameObject.SetActive(false);

            _finish = UiKit.Node(_root, "Finish", 0, 60, 1400, 300);
            _finishTitle = UiKit.Label(_finish, "ФИНИШ", 0, 40, 1400, 190, 170, Color.white, TextAnchor.MiddleCenter, true);
            UiKit.AddShadow(_finishTitle, 6f, 0.6f);
            _finishSub = UiKit.Label(_finish, "", 0, -90, 1400, 80, 64, UiKit.Gold, TextAnchor.MiddleCenter, true);
            UiKit.AddShadow(_finishSub, 4f, 0.6f);
            _finish.gameObject.SetActive(false);
        }

        public void OnState(GameState s)
        {
            if (s == GameState.Results && _shownAt < 0f) _shownAt = Time.unscaledTime;
        }

        static Color PlaceColor(int p) => p == 1 ? UiKit.Gold : p == 2 ? UiKit.Silver : p == 3 ? UiKit.Bronze : Color.white;

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || !_race.IsRace) return;
            float now = Time.unscaledTime;
            float since = _race.FinishedAt > 0f ? now - _race.FinishedAt : -1f;

            // волна флага 0,6 с
            bool wave = since >= 0f && since < 0.9f && !_race.Dnf;
            _wave.gameObject.SetActive(wave);
            if (wave)
            {
                float t = since / 0.6f;
                _wave.anchoredPosition = new Vector2(Mathf.Lerp(-1700f, 1700f, t), 0f);
                float a = since > 0.6f ? 1f - (since - 0.6f) / 0.3f : 1f;
                foreach (var im in _waveCells) { var col = im.color; col.a = 0.92f * a; im.color = col; }
            }

            // «ФИНИШ» и место — до экрана итогов
            bool showResults = gm.State == GameState.Results && since >= 2f;
            bool big = since >= 0f && !showResults && (gm.State == GameState.Results || gm.State == GameState.Racing);
            _finish.gameObject.SetActive(big);
            if (big)
            {
                float k = UiKit.OutBack(Mathf.Clamp01(since / 0.35f));
                _finish.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, k);
                if (_race.Dnf)
                {
                    _finishTitle.text = "ГОНКА ОКОНЧЕНА";
                    _finishTitle.color = Color.white;
                    _finishSub.text = "не успел за 30 секунд";
                    _finishSub.color = UiKit.Dim;
                }
                else if (RingRace.Multi && _race.Racers > 1)
                {
                    bool known = gm.State == GameState.Results;
                    _finishSub.text = known ? $"{_race.Place}-Е МЕСТО" : "";
                    _finishSub.color = PlaceColor(_race.Place);
                }
                else
                {
                    _finishSub.text = UiKit.Clock(_race.FinishTime);
                    _finishSub.color = UiKit.Cyan;
                }
            }

            if (_panel != null) _panel.gameObject.SetActive(showResults);
            if (_shade != null) _shade.SetActive(showResults);
            if (!showResults) return;
            if (!_built) BuildResults();
            float st = now - (_race.FinishedAt + 2f);
            _panel.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, UiKit.OutCubic(st / 0.3f));
            if (now >= _nextFill) { _nextFill = now + 0.25f; Fill(st); }
            Rows(st);
            Coins(st);
            Buttons();
        }

        // ------------------------------------------------------------------ экран итогов

        void BuildResults()
        {
            _built = true;
            var shade = UiKit.Node(_root, "Shade", 0, 0, 4000, 4000).gameObject.AddComponent<Image>();
            shade.color = new Color(0f, 0f, 0f, 0.5f);
            shade.raycastTarget = false;
            _shade = shade.gameObject;
            _panel = UiKit.Node(_root, "Panel", 0, 0, 1500, 780);
            UiKit.Panel(_panel, 0, 0, 1500, 780, 22f, UiKit.Hex(0x0B0818, 0.97f));
            UiKit.Shape(_panel, UiShape.Kind.RoundRect, 0, 388, 1440, 4, UiKit.Pink, 2f);
            _title = UiKit.Label(_panel, "", -710, 320, 900, 100, 84, Color.white, TextAnchor.MiddleLeft, true);
            UiKit.AddShadow(_title, 4f, 0.5f);
            _sub = UiKit.Label(_panel, "", -706, 262, 900, 36, 24, UiKit.Dim, TextAnchor.MiddleLeft, true);

            // таблица слева
            _table = UiKit.Node(_panel, "Table", -300, 0, 860, 400);
            var head = new[] { ("МЕСТО", -405f, TextAnchor.MiddleLeft), ("ИГРОК", -330f, TextAnchor.MiddleLeft), ("ВРЕМЯ", 200f, TextAnchor.MiddleRight), ("ЛУЧШИЙ КРУГ", 330f, TextAnchor.MiddleRight), ("ОТРЫВ", 425f, TextAnchor.MiddleRight) };
            foreach (var (t, x, a) in head) UiKit.Label(_table, t, x, 200, 160, 24, 15, UiKit.Dim, a, true);

            // карточка справа: круги столбиками, рекорды, монеты, карта
            var card = UiKit.Node(_panel, "Card", 480, 10, 460, 560);
            UiKit.Panel(card, 0, 0, 460, 560, 16f, UiKit.Hex(0x120D24, 0.98f));
            UiKit.Label(card, "ТВОИ КРУГИ", -205, 248, 300, 26, 17, UiKit.Dim, TextAnchor.MiddleLeft, true);
            _laps = UiKit.Node(card, "Laps", 0, 150, 420, 160);
            var map = MiniMap.Create(card, 122, -72, 170, false);
            map.SetProgress(1f);
            _coins = UiKit.Label(card, "", -205, -218, 420, 60, 46, UiKit.Gold, TextAnchor.MiddleLeft, true);
            UiKit.AddShadow(_coins, 3f, 0.5f);
            var rec = UiKit.Label(card, "", -205, -60, 240, 150, 19, Color.white, TextAnchor.MiddleLeft, true);
            rec.name = "Records";
            rec.verticalOverflow = VerticalWrapMode.Overflow;
            var sb = new System.Text.StringBuilder();
            if (_race.NewBestTime && !_race.Dnf) sb.Append("<color=#5CFF8F>НОВЫЙ РЕКОРД\nВРЕМЕНИ</color>\n");
            if (_race.NewBestLap) sb.Append("<color=#B36BFF>НОВЫЙ РЕКОРД\nКРУГА</color>\n");
            if (sb.Length == 0) sb.Append($"<color=#FFFFFF9E>РЕКОРД КРУГА\n</color>{UiKit.Clock(SaveSystem.Data.ringBestLap)}");
            rec.text = sb.ToString();
            BuildLaps();

            bool room = GameManager.InRoom;
            _again = MakeBtn(room ? "В КОМНАТУ" : "ЕЩЁ РАЗ", room ? "ENTER" : "ENTER", -330, -330, 420, UiKit.Pink, () => { if (GameManager.InRoom) GameManager.I.ToMenu(); else GameManager.I.Restart(); });
            _menu = room ? null : MakeBtn("В МЕНЮ", "ESC", 110, -330, 340, UiKit.Purple, () => GameManager.I.ToMenu());
        }

        void BuildLaps()
        {
            var laps = _race.LapTimes;
            if (laps.Count == 0)
            {
                UiKit.Label(_laps, "круги не пройдены", 0, 0, 400, 30, 20, UiKit.Dim, TextAnchor.MiddleCenter, true);
                return;
            }
            float max = 0f, min = float.MaxValue;
            foreach (float l in laps) { max = Mathf.Max(max, l); min = Mathf.Min(min, l); }
            float w = 400f / laps.Count;
            for (int i = 0; i < laps.Count; i++)
            {
                float k = Mathf.Lerp(0.45f, 1f, max > min ? (laps[i] - min) / (max - min) : 1f);
                float h = 110f * k;
                float x = -200f + w * (i + 0.5f);
                bool best = Mathf.Approximately(laps[i], _race.BestLap);
                var bar = UiKit.Shape(_laps, UiShape.Kind.RoundRect, x, -55f + h / 2f, w * 0.56f, h, best ? UiKit.Record : UiKit.A(UiKit.Cyan, 0.8f), 6f);
                bar.name = "Lap" + (i + 1);
                UiKit.Label(_laps, UiKit.Clock(laps[i]), x, -55f + h + 16f, w, 24, 17, best ? UiKit.Record : Color.white, TextAnchor.MiddleCenter, true);
                UiKit.Label(_laps, $"КРУГ {i + 1}", x, -72f, w, 22, 14, UiKit.Dim, TextAnchor.MiddleCenter, true);
            }
        }

        void Fill(float st)
        {
            bool multi = RingRace.Multi && _race.Racers > 1;
            _title.text = _race.Dnf ? "НЕ ДОЕХАЛ" : multi ? $"{_race.Place}-Е МЕСТО" : "ФИНИШ!";
            _title.color = _race.Dnf ? Color.white : multi ? PlaceColor(_race.Place) : Color.white;
            float left = _race.EndsIn;
            _sub.text = left >= 0f ? $"ждём остальных — до конца гонки {Mathf.CeilToInt(left)} с" : multi ? "гонка окончена" : "КОЛЬЦО САКУРЫ  ·  " + RingTrack.Laps + " КРУГА";
            _sub.color = left >= 0f && left <= 10f ? UiKit.Worse : UiKit.Dim;

            _order.Clear();
            if (RingRace.Multi) { foreach (var q in _race.Field) if (RingRace.InField(q)) _order.Add(q); }
            _order.Sort((a, b) => _race.PlaceOf(a).CompareTo(_race.PlaceOf(b)));
            int count = RingRace.Multi ? _order.Count : 1;
            while (_rows.Count < count) _rows.Add(MakeRow(_rows.Count));
            float first = -1f;
            foreach (var q in _order) if (q.FinishPlace == 1) first = q.FinishTime;
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (i >= count) { r.Rt.gameObject.SetActive(false); continue; }
                if (!RingRace.Multi)
                {
                    SetRow(r, 1, SaveSystem.HasNick ? SaveSystem.Data.nick : "Ты", Garage.Current != null ? Garage.Current.name : "", UiKit.Clock(_race.FinishTime), UiKit.Clock(_race.BestLap), "", UiKit.Pink, true);
                    continue;
                }
                var q = _order[i];
                bool me = _race.IsMe(q);
                int place = _race.PlaceOf(q);
                var car = Garage.Find(q.Car);
                float time = me ? _race.FinishTime : q.FinishTime;
                float best = me ? _race.BestLap : q.BestLap;
                string t = q.FinishPlace > 0 || me && !_race.Dnf && _race.Finished ? UiKit.Clock(time)
                    : _race.RaceOver || q.FinishTime <= -2f || me && _race.Dnf ? "НЕ ФИНИШИРОВАЛ"
                    : "В ПУТИ" + new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3);
                string gap = q.FinishPlace > 1 && first > 0f ? "+" + (time - first).ToString("0.00").Replace('.', ',') : q.FinishPlace == 1 ? "—" : "";
                SetRow(r, place, q.Nick, car != null ? car.name : "", t, best > 0f ? UiKit.Clock(best) : "—", gap, RingRace.ColorOf(q), me);
            }
        }

        RowView MakeRow(int i)
        {
            var rt = UiKit.Node(_table, "Row", 0, 160 - i * 62, 860, 56);
            var r = new RowView { Rt = rt };
            r.Bg = UiKit.Shape(rt, UiShape.Kind.RoundRect, 0, 0, 860, 56, new Color(1f, 1f, 1f, 0.05f), 10f);
            r.Place = UiKit.Label(rt, "", -405, 0, 60, 56, 34, Color.white, TextAnchor.MiddleLeft, true);
            r.Bar = UiKit.Shape(rt, UiShape.Kind.RoundRect, -345, 0, 6, 38, UiKit.Pink, 3f);
            r.Nick = UiKit.Label(rt, "", -330, 10, 300, 30, 24, Color.white, TextAnchor.MiddleLeft, true);
            r.Car = UiKit.Label(rt, "", -330, -15, 300, 22, 15, UiKit.Dim, TextAnchor.MiddleLeft, true);
            r.Time = UiKit.Label(rt, "", 200, 0, 220, 56, 24, Color.white, TextAnchor.MiddleRight, true);
            r.Best = UiKit.Label(rt, "", 330, 0, 120, 56, 20, UiKit.Dim, TextAnchor.MiddleRight, true);
            r.Gap = UiKit.Label(rt, "", 425, 0, 90, 56, 20, UiKit.Dim, TextAnchor.MiddleRight, true);
            return r;
        }

        void SetRow(RowView r, int place, string nick, string car, string time, string best, string gap, Color c, bool me)
        {
            r.Rt.gameObject.SetActive(true);
            r.Place.text = place.ToString();
            r.Place.color = PlaceColor(place);
            r.Bar.color = c;
            r.Nick.text = nick;
            r.Car.text = car;
            r.Time.text = time;
            r.Time.color = time.StartsWith("НЕ") ? UiKit.Worse : time.StartsWith("В ПУТИ") ? UiKit.Gold : Color.white;
            r.Time.fontSize = time.Length > 9 ? 18 : 24;
            r.Best.text = best;
            r.Gap.text = gap;
            r.Bg.color = me ? UiKit.A(c, 0.16f) : new Color(1f, 1f, 1f, 0.05f);
        }

        // строки появляются по очереди сверху вниз (по 0,08 с)
        void Rows(float st)
        {
            if (st > 1.6f && _rowsDone == _rows.Count) return;
            _rowsDone = st > 1.6f ? _rows.Count : 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                float k = UiKit.OutCubic(Mathf.Clamp01((st - 0.15f - i * 0.08f) / 0.25f));
                var rt = _rows[i].Rt;
                rt.anchoredPosition = new Vector2(Mathf.Lerp(-60f, 0f, k), 160 - i * 62);
                foreach (var g in rt.GetComponentsInChildren<Graphic>()) g.canvasRenderer.SetAlpha(k);
            }
        }

        // монеты «накручиваются» за 1 с, со звуком
        void Coins(float st)
        {
            float k = Mathf.Clamp01((st - 0.4f) / 1f);
            long v = (long)Mathf.Round(_race.Coins * k);
            if (v == _coinShown) return;
            if (k < 1f && (int)(k * 14f) != (int)(Mathf.Clamp01((st - 0.4f - Time.unscaledDeltaTime) / 1f) * 14f)) SoundFx.I?.Tick();
            _coinShown = v;
            _coins.text = "+" + ScoreManager.Fmt(v) + " <size=26>монет</size>";
        }

        // ------------------------------------------------------------------ кнопки

        Btn MakeBtn(string text, string key, float x, float y, float w, Color accent, System.Action act)
        {
            var rt = UiKit.Node(_panel, "Btn " + text, x, y, w, 76);
            var b = new Btn { Rt = rt, Act = act, Accent = accent };
            b.Bg = UiKit.Shape(rt, UiShape.Kind.Slant, 0, 0, w, 76, UiKit.A(accent, 0.9f));
            b.Bg.slant = 20f;
            b.Label = UiKit.Label(rt, text, -w / 2f + 34f, 0, w - 120f, 76, 34, Color.white, TextAnchor.MiddleLeft, true);
            UiKit.Label(rt, key, w / 2f - 30f, 0, 100, 76, 18, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleRight, true);
            return b;
        }

        void Buttons()
        {
            Hover(_again);
            Hover(_menu);
        }

        void Hover(Btn b)
        {
            if (b == null) return;
            bool over = false, click = false;
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m != null)
            {
                Vector2 pos = m.position.ReadValue();
                over = RectTransformUtility.RectangleContainsScreenPoint(b.Rt, pos, null);
                click = over && m.leftButton.wasPressedThisFrame;
            }
#endif
            float s = over ? 1.05f : 1f;
            b.Rt.localScale = Vector3.Lerp(b.Rt.localScale, Vector3.one * s, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f));
            b.Bg.color = over ? Color.Lerp(b.Accent, Color.white, 0.2f) : UiKit.A(b.Accent, 0.9f);
            if (click)
            {
                SoundFx.I?.Ui(1.2f);
                b.Act?.Invoke();
            }
        }
    }
}
