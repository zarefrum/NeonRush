using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonRush
{
    /// <summary>
    /// Интерфейс заезда на кольце: табло (место, круг, время, отрыв, сектора), «башня» мест с друзьями,
    /// панель карты (район, круг, сектора), плашка «Катаемся». Удержание H — большая карта.
    /// </summary>
    public class RingHud : MonoBehaviour
    {
        RingRace _race;
        RectTransform _root;

        // табло
        GameObject _board;
        Text _placeNum, _placeOf, _placeWord, _lapWord, _lapNum, _total, _best, _delta;
        MonoText _lapTime;
        readonly List<UiShape> _pips = new List<UiShape>();
        readonly UiShape[] _secBg = new UiShape[RingRace.Sectors];
        readonly Text[] _secText = new Text[RingRace.Sectors];
        readonly float[] _secFlash = new float[RingRace.Sectors];

        // катаемся
        GameObject _cruise;
        Text _cruiseText, _cruiseZone;

        // башня мест
        RectTransform _tower;
        readonly List<Row> _rows = new List<Row>();
        readonly List<NetPlayer> _order = new List<NetPlayer>();

        // карта
        RectTransform _mapPanel;
        MiniMap _map;
        Text _zoneEn, _zoneRu, _mapLap;
        readonly UiShape[] _secBar = new UiShape[RingRace.Sectors];
        float _big; // 0 — обычная, 1 — большая
        Vector2 _mapSmallPos;

        float _nextText;
        string _lastLap = "", _lastTotal = "", _lastBest = "", _lastDelta = "", _lastPlace = "";
        ZoneType _zone = (ZoneType)(-1);

        class Row
        {
            public RectTransform Rt;
            public UiShape Bg, Bar;
            public Text Pos, Nick, Gap;
            public float Y = float.NaN;
        }

        const float Pad = 32f;

        public static RingHud Create(Transform canvas, RingRace race)
        {
            var rt = UiKit.Node(canvas, "Ring HUD", 0, 0, 0, 0);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var h = rt.gameObject.AddComponent<RingHud>();
            h._race = race;
            h._root = rt;
            h.Build();
            return h;
        }

        // точка относительно левого верхнего / левого нижнего угла экрана
        RectTransform Corner(string name, Vector2 anchor, float x, float y, float w, float h)
        {
            var r = UiKit.Node(_root, name, x, y, w, h);
            r.anchorMin = r.anchorMax = anchor;
            return r;
        }

        void Build()
        {
            bool race = _race.IsRace;
            bool multi = RingRace.Multi;
            if (race)
            {
                // ---------- табло 460×190
                var b = Corner("Board", new Vector2(0f, 1f), Pad + 230f, -Pad - 95f, 460f, 190f);
                _board = b.gameObject;
                UiKit.Panel(b, 0, 0, 460, 190, 14f);
                UiKit.Shape(b, UiShape.Kind.RoundRect, -228f, 0, 4f, 150f, UiKit.Pink, 2f);
                if (multi)
                {
                    _placeNum = UiKit.Label(b, "1", -205, 58, 60, 56, 50, Color.white, TextAnchor.MiddleLeft, true);
                    _placeOf = UiKit.Label(b, "/1", -172, 52, 70, 40, 26, UiKit.Dim, TextAnchor.MiddleLeft, true);
                    _placeWord = UiKit.Label(b, "МЕСТО", -122, 52, 100, 40, 20, UiKit.Gold, TextAnchor.MiddleLeft, true);
                    _lapWord = UiKit.Label(b, "КРУГ", 20, 56, 80, 30, 18, UiKit.Dim, TextAnchor.MiddleLeft, true);
                    _lapNum = UiKit.Label(b, "1 / 3", 205, 56, 100, 40, 30, Color.white, TextAnchor.MiddleRight, true);
                    for (int i = 0; i < RingTrack.Laps; i++) _pips.Add(UiKit.Shape(b, UiShape.Kind.Slant, 88 + i * 26, 56, 22, 12, UiKit.Dim, 0f));
                }
                else
                {
                    _lapWord = UiKit.Label(b, "КРУГ", -205, 56, 100, 40, 26, UiKit.Dim, TextAnchor.MiddleLeft, true);
                    _lapNum = UiKit.Label(b, "1 / 3", -130, 58, 140, 56, 48, Color.white, TextAnchor.MiddleLeft, true);
                    for (int i = 0; i < RingTrack.Laps; i++) _pips.Add(UiKit.Shape(b, UiShape.Kind.Slant, 120 + i * 32, 58, 28, 14, UiKit.Dim, 0f));
                }
                foreach (var pip in _pips) pip.slant = 6f;
                _lapTime = MonoText.Create(b, -205, 6, 46, UiKit.Cyan, true);
                _delta = UiKit.Label(b, "", 205, 6, 160, 40, 28, UiKit.Better, TextAnchor.MiddleRight, true);
                _total = UiKit.Label(b, "", -205, -36, 200, 28, 19, UiKit.Dim, TextAnchor.MiddleLeft, true);
                _best = UiKit.Label(b, "", 205, -36, 220, 28, 19, UiKit.Dim, TextAnchor.MiddleRight, true);
                for (int i = 0; i < RingRace.Sectors; i++)
                {
                    float x = -146 + i * 146;
                    _secBg[i] = UiKit.Shape(b, UiShape.Kind.Slant, x, -72, 138, 28, new Color(1f, 1f, 1f, 0.07f), 0f);
                    _secBg[i].slant = 10f;
                    _secText[i] = UiKit.Label(b, $"S{i + 1}  ····", x, -72, 136, 28, 17, UiKit.Dim, TextAnchor.MiddleCenter, true);
                }
            }
            else
            {
                // ---------- «катаемся»
                var c = Corner("Cruise", new Vector2(0f, 1f), Pad + 210f, -Pad - 48f, 420f, 96f);
                _cruise = c.gameObject;
                UiKit.Panel(c, 0, 0, 420, 96, 14f);
                UiKit.Shape(c, UiShape.Kind.RoundRect, -208f, 0, 4f, 70f, UiKit.Sakura, 2f);
                _cruiseText = UiKit.Label(c, "", -185, 16, 380, 40, 30, Color.white, TextAnchor.MiddleLeft, true);
                _cruiseZone = UiKit.Label(c, "", -185, -22, 380, 30, 18, UiKit.Sakura, TextAnchor.MiddleLeft, true);
            }

            // ---------- башня мест (с друзьями / ботами)
            if (multi)
            {
                float top = race ? -Pad - 190f - 18f : -Pad - 96f - 18f;
                _tower = Corner("Tower", new Vector2(0f, 1f), Pad + 160f, top, 320f, 40f);
            }

            // ---------- карта 380×420 внизу слева
            _mapPanel = Corner("Map Panel", new Vector2(0f, 0f), Pad + 190f, Pad + 210f, 380f, 420f);
            _mapSmallPos = _mapPanel.anchoredPosition;
            UiKit.Panel(_mapPanel, 0, 0, 380, 420, 16f);
            _zoneEn = UiKit.Label(_mapPanel, "", -170, 186, 260, 30, 20, Color.white, TextAnchor.MiddleLeft, true);
            _zoneRu = UiKit.Label(_mapPanel, "", -170, 164, 260, 20, 14, UiKit.Dim, TextAnchor.MiddleLeft, false);
            _mapLap = UiKit.Label(_mapPanel, "", 170, 178, 160, 30, 18, UiKit.Dim, TextAnchor.MiddleRight, true);
            UiKit.Shape(_mapPanel, UiShape.Kind.RoundRect, 0, 146, 344, 1.5f, UiKit.Frame, 0f);
            _map = MiniMap.Create(_mapPanel, 0, -8, 300, false);
            for (int i = 0; i < RingRace.Sectors; i++)
            {
                UiKit.Shape(_mapPanel, UiShape.Kind.RoundRect, -114 + i * 114, -186, 108, 8, new Color(1f, 1f, 1f, 0.1f), 4f);
                _secBar[i] = UiKit.Shape(_mapPanel, UiShape.Kind.RoundRect, -114 + i * 114, -186, 108, 8, UiKit.Cyan, 4f);
            }
            var hint = UiKit.Label(_mapPanel, "H — большая карта", 0, -204, 340, 18, 12, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleCenter, false);
            hint.name = "Hint";
        }

        public void OnState(GameState s)
        {
            bool on = s == GameState.Countdown || s == GameState.Racing || s == GameState.Paused;
            gameObject.SetActive(on);
        }

        /// <summary>Сектор пройден — ячейка вспыхивает.</summary>
        public void FlashSector(int i) => _secFlash[i] = Time.unscaledTime;

        void Update()
        {
            var p = PlayerCarController.I;
            var rt = RingTrack.Active;
            if (p == null || rt == null) return;
            float now = Time.unscaledTime;
            bool race = _race.IsRace;

            // район и круг
            var zone = RingTrack.ZoneAt(p.Z);
            if (zone != _zone)
            {
                _zone = zone;
                _zoneEn.text = RingTrack.ZoneEn(zone);
                _zoneEn.color = Color.Lerp(RingTrack.ZoneColor(zone), Color.white, 0.35f);
                _zoneRu.text = RingTrack.ZoneRu(zone);
                if (_cruiseZone != null) _cruiseZone.text = RingTrack.ZoneEn(zone) + "  ·  " + RingTrack.ZoneRu(zone);
            }
            int lap = Mathf.Clamp(_race.LapsDone + 1, 1, RingTrack.Laps);
            float lapFrac = Mathf.Clamp01((p.Z - _race.LapsDone * rt.Length) / rt.Length);
            if (_race.Finished) lapFrac = 1f;

            if (race) Board(now, lap);
            else if (now >= _nextText)
            {
                _nextText = now + 0.1f;
                _cruiseText.text = $"КАТАЕМСЯ  <color=#FFFFFFAA>·</color>  {p.Distance / 1000.0:0.0} км".Replace('.', ',');
            }

            if (_tower != null) Tower(now);

            // карта
            _mapLap.text = race ? $"КРУГ {lap}/{RingTrack.Laps}" : "";
            _map.SetProgress(lapFrac);
            _map.SetMe(p.transform.position, p.transform.forward, _race.MyColor);
            if (RingRace.Multi)
            {
                int i = 0, leader = -1, bestPlace = 99;
                foreach (var q in _race.Field)
                {
                    if (_race.IsMe(q) || !RingRace.InField(q)) continue;
                    int place = _race.PlaceOf(q);
                    if (place < bestPlace) { bestPlace = place; leader = q.Id; }
                }
                foreach (var q in _race.Field)
                {
                    if (_race.IsMe(q)) continue;
                    bool on = q.InRace && q.HasPos && q.FinishPlace == 0;
                    int place = _race.PlaceOf(q);
                    _map.SetFriend(i++, on ? rt.ToWorld(new Vector3(q.RX, 0f, q.RZ)) : Vector3.zero, RingRace.ColorOf(q), place, q.Id == leader && _race.Place != 1, on);
                }
                _map.HideFriendsFrom(i);
            }
            float sl = rt.Length / RingRace.Sectors;
            float inLap = lapFrac * rt.Length;
            for (int s = 0; s < RingRace.Sectors; s++)
            {
                float k = Mathf.Clamp01((inLap - s * sl) / sl);
                var bar = _secBar[s];
                bar.rectTransform.sizeDelta = new Vector2(Mathf.Max(0.01f, 108f * k), 8f);
                bar.rectTransform.anchoredPosition = new Vector2(-114 + s * 114 - 54f + 54f * k, -186f);
                bar.color = race && !float.IsNaN(_race.SectorDelta[s]) ? SectorColor(_race.SectorKind[s]) : UiKit.Cyan;
            }

            // большая карта по удержанию H
            bool hold = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            hold = kb != null && kb.hKey.isPressed && !GameInput.UiLock;
#endif
            _big = Mathf.MoveTowards(_big, hold ? 1f : 0f, Time.unscaledDeltaTime / 0.25f);
            float e = UiKit.OutCubic(_big);
            _mapPanel.localScale = Vector3.one * Mathf.Lerp(1f, 1.75f, e);
            _mapPanel.anchoredPosition = Vector2.Lerp(_mapSmallPos, new Vector2(Pad + 190f * 1.75f + 40f, Pad + 210f * 1.75f + 20f), e);
        }

        static Color SectorColor(int kind) => kind == 2 ? UiKit.Record : kind == 1 ? UiKit.Better : UiKit.Gold;

        void Board(float now, int lap)
        {
            // круги: пройденные — розовые, текущий — пульсирует, будущие — тусклые
            for (int i = 0; i < _pips.Count; i++)
            {
                Color c = i < _race.LapsDone ? UiKit.Pink : i == _race.LapsDone ? Color.Lerp(UiKit.Pink, Color.white, 0.5f + 0.5f * Mathf.Sin(now * 5f)) : new Color(1f, 1f, 1f, 0.18f);
                if (i == _race.LapsDone) c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(now * 3f));
                _pips[i].color = c;
            }
            string ln = $"{lap} / {RingTrack.Laps}";
            if (ln != _lastLap) { _lastLap = ln; _lapNum.text = ln; }
            if (_placeNum != null)
            {
                string pl = _race.Place + "|" + _race.Racers;
                if (pl != _lastPlace)
                {
                    _lastPlace = pl;
                    _placeNum.text = _race.Place.ToString();
                    _placeNum.color = _race.Place == 1 ? UiKit.Gold : _race.Place == 2 ? UiKit.Silver : _race.Place == 3 ? UiKit.Bronze : Color.white;
                    _placeOf.text = "/" + _race.Racers;
                }
            }
            _lapTime.Set(UiKit.Clock(_race.Finished ? (_race.LapTimes.Count > 0 ? _race.LapTimes[_race.LapTimes.Count - 1] : 0f) : _race.LapClock));
            if (now < _nextText) { Sectors(now); return; }
            _nextText = now + 0.1f;
            string total = "ВСЕГО  " + UiKit.Clock(_race.Clock);
            if (total != _lastTotal) { _lastTotal = total; _total.text = total; }
            float rec = SaveSystem.Data.ringBestLap;
            string best = "ЛУЧШИЙ  " + (_race.BestLap > 0f ? UiKit.Clock(_race.BestLap) : rec > 0f ? UiKit.Clock(rec) : "—");
            if (best != _lastBest) { _lastBest = best; _best.text = best; }
            float d = _race.Delta;
            string delta = float.IsNaN(d) || _race.Finished ? "" : (d < 0f ? "−" : "+") + Mathf.Abs(d).ToString("0.00").Replace('.', ',') + (d < 0f ? " ▼" : " ▲");
            if (delta != _lastDelta)
            {
                _lastDelta = delta;
                _delta.text = delta;
                _delta.color = d < 0f ? UiKit.Better : UiKit.Worse;
            }
            Sectors(now);
        }

        void Sectors(float now)
        {
            for (int i = 0; i < RingRace.Sectors; i++)
            {
                float d = _race.SectorDelta[i];
                bool done = !float.IsNaN(d);
                Color c = done ? SectorColor(_race.SectorKind[i]) : UiKit.Dim;
                float flash = Mathf.Clamp01(1f - (now - _secFlash[i]) / 0.8f);
                _secBg[i].color = done ? UiKit.A(c, 0.16f + 0.5f * flash) : new Color(1f, 1f, 1f, i == _race.Sector ? 0.12f : 0.06f);
                string s = done ? $"S{i + 1}  {(d <= 0f ? "−" : "+")}{Mathf.Abs(d):0.00}".Replace('.', ',') : $"S{i + 1}  ····";
                if (_secText[i].text != s) _secText[i].text = s;
                _secText[i].color = done ? Color.Lerp(c, Color.white, flash * 0.6f) : UiKit.Dim;
            }
        }

        // ---------- башня мест: «1 ▌ Алекс ..... ЛИДЕР»
        void Tower(float now)
        {
            _order.Clear();
            foreach (var q in _race.Field) if (RingRace.InField(q)) _order.Add(q);
            _order.Sort((a, b) => _race.PlaceOf(a).CompareTo(_race.PlaceOf(b)));
            while (_rows.Count < _order.Count) _rows.Add(MakeRow());
            NetPlayer leader = _order.Count > 0 ? _order[0] : null;
            float lz = leader != null ? _race.ZOf(leader) : 0f;
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (i >= _order.Count) { r.Rt.gameObject.SetActive(false); continue; }
                r.Rt.gameObject.SetActive(true);
                var q = _order[i];
                bool me = _race.IsMe(q);
                int place = _race.PlaceOf(q);
                var col = RingRace.ColorOf(q);
                float target = -i * 42f;
                r.Y = float.IsNaN(r.Y) ? target : Mathf.Lerp(r.Y, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.08f));
                r.Rt.anchoredPosition = new Vector2(0f, r.Y);
                r.Bg.color = me ? UiKit.A(Color.Lerp(UiKit.Glass, col, 0.28f), 0.95f) : UiKit.Glass;
                r.Bar.color = col;
                string pos = place.ToString();
                if (r.Pos.text != pos) r.Pos.text = pos;
                if (r.Nick.text != q.Nick) r.Nick.text = q.Nick;
                r.Nick.color = me ? Color.white : UiKit.A(Color.white, 0.85f);
                string gap;
                if (q.FinishPlace > 0) gap = "<color=#FFFFFF>■</color> " + UiKit.Clock(q.FinishTime);
                else if (q == leader) gap = "ЛИДЕР";
                else
                {
                    float speed = Mathf.Max(20f, me && PlayerCarController.I != null ? PlayerCarController.I.SpeedMs : q.Speed);
                    gap = "+" + ((lz - _race.ZOf(q)) / speed).ToString("0.0").Replace('.', ',');
                }
                if (r.Gap.text != gap) r.Gap.text = gap;
                r.Gap.color = q == leader && q.FinishPlace == 0 ? UiKit.Gold : UiKit.Dim;
            }
        }

        Row MakeRow()
        {
            var rt = UiKit.Node(_tower, "Row", 0, 0, 320, 38);
            var r = new Row { Rt = rt };
            r.Bg = UiKit.Shape(rt, UiShape.Kind.RoundRect, 0, 0, 320, 38, UiKit.Glass, 8f);
            r.Pos = UiKit.Label(rt, "", -143, 0, 30, 38, 22, Color.white, TextAnchor.MiddleCenter, true);
            r.Bar = UiKit.Shape(rt, UiShape.Kind.RoundRect, -122, 0, 5, 26, UiKit.Pink, 2f);
            r.Nick = UiKit.Label(rt, "", -110, 0, 150, 38, 19, Color.white, TextAnchor.MiddleLeft, true);
            r.Gap = UiKit.Label(rt, "", 150, 0, 130, 38, 17, UiKit.Dim, TextAnchor.MiddleRight, true);
            return r;
        }
    }
}
