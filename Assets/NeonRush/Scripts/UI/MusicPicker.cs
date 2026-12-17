using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonRush
{
    /// <summary>
    /// Окно выбора трека: TAB или кнопка «МУЗЫКА». Список песен из папки Music,
    /// поиск (просто печатай), ↑ ↓ и колёсико — листать, ENTER или клик — включить,
    /// ← → — подряд / вперемешку, ESC или TAB — закрыть.
    /// </summary>
    public class MusicPicker : MonoBehaviour
    {
        const int Rows = 12, MaxTitle = 62;
        const float RowH = 46f, TopY = 232f, RowW = 1100f;
        static readonly Color Cyan = new Color(0.3f, 0.95f, 1f);
        static readonly Color Pink = new Color(1f, 0.35f, 0.8f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.5f);

        static MusicPicker _i;
        static int _closedFrame = -1, _openedFrame = -1;

        /// <summary>Окно занимает клавиатуру (и ещё кадр после закрытия, чтобы ESC не сработал и в игре).</summary>
        public static bool Busy => _i != null && _i._open || Time.frameCount <= _closedFrame;
        public static MusicPicker I => _i;
        public static bool IsOpen => _i != null && _i._open;

        Canvas _canvas;
        Text _search, _count, _order, _hint;
        readonly Image[] _rowBg = new Image[Rows];
        readonly Text[] _rowText = new Text[Rows], _rowNum = new Text[Rows];
        RectTransform _orderBtn;
        readonly List<int> _shown = new List<int>(); // номера треков, подходящих под поиск
        string _query = "";
        int _cursor, _top;
        bool _open;

        /// <summary>Можно ли сейчас самому переключать треки (в комнате это делает только хозяин).</summary>
        public static System.Func<bool> CanPick = () => true;

        public static void Open()
        {
            if (_i == null)
            {
                _i = new GameObject("Music Picker").AddComponent<MusicPicker>();
                DontDestroyOnLoad(_i.gameObject);
                _i.Build();
            }
            if (_i._open) return;
            _i._open = true;
            _openedFrame = Time.frameCount;
            _i._query = "";
            _i._canvas.enabled = true;
            GameInput.UiLock = true;
            _i.Filter(true);
            SoundFx.I?.Ui(1.2f);
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null) Keyboard.current.onTextInput += _i.Char;
#endif
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            _closedFrame = Time.frameCount;
            _canvas.enabled = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null) Keyboard.current.onTextInput -= Char;
#endif
        }

        void OnDestroy()
        {
            Close();
            if (_i == this) _i = null;
        }

        // ------------------------------------------------------------------ список

        public int Shown => _shown.Count;
        public string Query => _query;

        /// <summary>Пересобрать список под поиск. keepPlaying — поставить курсор на играющий трек.</summary>
        void Filter(bool keepPlaying)
        {
            var mp = MusicPlayer.I;
            _shown.Clear();
            int n = mp != null ? mp.Count : 0;
            string q = _query.Trim().ToLowerInvariant();
            for (int i = 0; i < n; i++)
                if (q.Length == 0 || mp.TitleOf(i).ToLowerInvariant().Contains(q)) _shown.Add(i);
            _cursor = 0;
            if (keepPlaying && mp != null)
            {
                int k = _shown.IndexOf(mp.Index);
                if (k >= 0) _cursor = k;
            }
            _top = Mathf.Clamp(_cursor - Rows / 2, 0, Mathf.Max(0, _shown.Count - Rows));
            Draw();
        }

        void MoveCursor(int d)
        {
            if (_shown.Count == 0) return;
            _cursor = Mathf.Clamp(_cursor + d, 0, _shown.Count - 1);
            if (_cursor < _top) _top = _cursor;
            if (_cursor >= _top + Rows) _top = _cursor - Rows + 1;
            Draw();
        }

        void Scroll(int d)
        {
            _top = Mathf.Clamp(_top + d, 0, Mathf.Max(0, _shown.Count - Rows));
            _cursor = Mathf.Clamp(_cursor, _top, Mathf.Min(_shown.Count - 1, _top + Rows - 1));
            Draw();
        }

        /// <summary>Включить трек под курсором.</summary>
        public void PlayCursor()
        {
            var mp = MusicPlayer.I;
            if (mp == null || _cursor < 0 || _cursor >= _shown.Count) return;
            if (!CanPick())
            {
                mp.Note("трек выбирает хозяин комнаты");
                SoundFx.I?.Ui(0.6f);
                return;
            }
            mp.PlayAt(_shown[_cursor]);
            SoundFx.I?.Ui(1.5f);
            Draw();
        }

        public void ToggleOrder()
        {
            var mp = MusicPlayer.I;
            if (mp == null) return;
            mp.Shuffle = !mp.Shuffle;
            SoundFx.I?.Ui(1.3f);
            Draw();
        }

        /// <summary>Для тестов: напечатать текст в поиск.</summary>
        public void Type(string s) { foreach (char c in s) Char(c); }

        void Char(char c)
        {
            if (char.IsControl(c) || _query.Length >= 30) return;
            if (_query.Length == 0 && c == ' ') return;
            _query += c;
            Filter(false);
        }

        void Draw()
        {
            var mp = MusicPlayer.I;
            int total = mp != null ? mp.Count : 0;
            _count.text = total == 0 ? "" : _query.Length > 0 ? $"найдено {_shown.Count} из {total}" : $"{total} {Tracks(total)}";
            for (int r = 0; r < Rows; r++)
            {
                int k = _top + r;
                bool has = k < _shown.Count;
                _rowBg[r].enabled = has;
                _rowText[r].text = "";
                _rowNum[r].text = "";
                if (!has) continue;
                int i = _shown[k];
                bool playing = mp != null && i == mp.Index;
                bool cur = k == _cursor;
                string t = mp.TitleOf(i);
                if (t.Length > MaxTitle) t = t.Substring(0, MaxTitle - 1).TrimEnd() + "…";
                _rowNum[r].text = playing ? "▶" : (i + 1).ToString();
                _rowNum[r].color = playing ? Pink : Dim;
                _rowText[r].text = t;
                _rowText[r].color = playing ? Pink : Color.white;
                _rowBg[r].color = cur ? new Color(Cyan.r, Cyan.g, Cyan.b, 0.2f) : playing ? new Color(1f, 0.35f, 0.8f, 0.1f) : new Color(1f, 1f, 1f, r % 2 == 0 ? 0.035f : 0.015f);
            }
            if (total == 0) _rowText[0].text = "<color=#FFFFFF80>Песен нет. Положи mp3, ogg или wav в папку Music рядом с игрой и перезапусти игру.</color>";
            else if (_shown.Count == 0) _rowText[0].text = "<color=#FFFFFF80>Ничего не нашлось. BACKSPACE — стереть поиск.</color>";
            _order.text = mp != null && mp.Shuffle ? "ПОРЯДОК:  ВПЕРЕМЕШКУ" : "ПОРЯДОК:  ПОДРЯД";
        }

        static string Tracks(int n)
        {
            int a = n % 100, b = n % 10;
            if (a >= 11 && a <= 14) return "треков";
            return b == 1 ? "трек" : b >= 2 && b <= 4 ? "трека" : "треков";
        }

        // ------------------------------------------------------------------ управление

        void Update()
        {
            if (!_open) return;
            if (Time.frameCount == _openedFrame) return; // та же клавиша TAB, что открыла окно, не должна его сразу закрыть
            _search.text = "ПОИСК:   " + _query + (Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? "_" : "") +
                           (_query.Length == 0 ? "   <color=#FFFFFF55>просто начни печатать название</color>" : "");
            // играющий трек мог смениться сам (кончился или хозяин переключил)
            if (Time.frameCount % 15 == 0) Draw();
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            var g = Gamepad.current;
            var m = Mouse.current;
            if (k == null) { Close(); return; }
            if (k.escapeKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame || g != null && g.buttonEast.wasPressedThisFrame) { Close(); return; }
            if (k.backspaceKey.wasPressedThisFrame && _query.Length > 0)
            {
                _query = k.ctrlKey.isPressed ? "" : _query.Substring(0, _query.Length - 1);
                Filter(_query.Length == 0);
            }
            if (k.upArrowKey.wasPressedThisFrame || g != null && g.dpad.up.wasPressedThisFrame) MoveCursor(-1);
            if (k.downArrowKey.wasPressedThisFrame || g != null && g.dpad.down.wasPressedThisFrame) MoveCursor(1);
            if (k.pageUpKey.wasPressedThisFrame) MoveCursor(-Rows);
            if (k.pageDownKey.wasPressedThisFrame) MoveCursor(Rows);
            if (k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame || g != null && g.buttonWest.wasPressedThisFrame) ToggleOrder();
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || g != null && g.buttonSouth.wasPressedThisFrame) PlayCursor();
            if (m != null)
            {
                float wheel = m.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) Scroll(wheel > 0f ? -3 : 3);
                Vector2 pos = m.position.ReadValue();
                bool click = m.leftButton.wasPressedThisFrame;
                if (click && RectTransformUtility.RectangleContainsScreenPoint(_orderBtn, pos, null)) { ToggleOrder(); return; }
                for (int r = 0; r < Rows; r++)
                {
                    if (_top + r >= _shown.Count) break;
                    if (!RectTransformUtility.RectangleContainsScreenPoint(_rowBg[r].rectTransform, pos, null)) continue;
                    if (m.delta.ReadValue().sqrMagnitude > 0.5f && _cursor != _top + r) { _cursor = _top + r; Draw(); }
                    if (click) { _cursor = _top + r; PlayCursor(); }
                    break;
                }
            }
#endif
        }

        // ------------------------------------------------------------------ вид

        void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 31;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            Box(0, 0, 4000, 4000, new Color(0f, 0f, 0f, 0.6f));
            Box(0, 0, 1200, 850, new Color(0.02f, 0.015f, 0.05f, 1f)); // без прозрачности: яркий неон меню просвечивал
            Box(0, 425, 1200, 4, Pink);
            Box(0, -425, 1200, 4, Pink);
            var title = Label("МУЗЫКА", -560, 375, 600, 50, 40, Pink, TextAnchor.MiddleLeft);
            title.fontStyle = UiFont.Strong;
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            _count = Label("", 560, 375, 500, 40, 24, Dim, TextAnchor.MiddleRight);
            _count.rectTransform.pivot = new Vector2(1f, 0.5f);
            Box(0, 300, RowW, 58, new Color(1f, 1f, 1f, 0.07f));
            _search = Label("", -530, 300, 1060, 50, 26, Color.white, TextAnchor.MiddleLeft);
            _search.rectTransform.pivot = new Vector2(0f, 0.5f);
            _search.supportRichText = true;

            for (int r = 0; r < Rows; r++)
            {
                float y = TopY - r * RowH;
                var bg = Place("Row", 0, y, RowW, RowH - 4).gameObject.AddComponent<Image>();
                bg.raycastTarget = false;
                _rowBg[r] = bg;
                var num = Label("", -480, y, 60, RowH - 4, 24, Dim, TextAnchor.MiddleRight); // номера одной колонкой, названия начинаются ровно
                num.rectTransform.pivot = new Vector2(1f, 0.5f);
                _rowNum[r] = num;
                var t = Label("", -455, y, 985, RowH - 4, 24, Color.white, TextAnchor.MiddleLeft);
                t.rectTransform.pivot = new Vector2(0f, 0.5f);
                t.supportRichText = true;
                _rowText[r] = t;
            }

            var ob = Place("Order", -330, -335, 440, 54);
            var obImg = ob.gameObject.AddComponent<Image>();
            obImg.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.16f);
            obImg.raycastTarget = false;
            _orderBtn = ob;
            _order = Label("", -330, -335, 420, 50, 24, Cyan, TextAnchor.MiddleCenter);
            _hint = Label("ENTER или клик — включить      ↑ ↓ колёсико — листать      ← → — порядок      ESC / TAB — закрыть",
                0, -392, 1160, 34, 19, Dim, TextAnchor.MiddleCenter);
            Label("N — дальше   B — назад   V — выкл.", 330, -335, 440, 40, 20, Dim, TextAnchor.MiddleCenter);
            _canvas.enabled = false;
        }

        RectTransform Place(string n, float x, float y, float w, float h)
        {
            var rt = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(transform, false);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        void Box(float x, float y, float w, float h, Color c)
        {
            var im = Place("Box", x, y, w, h).gameObject.AddComponent<Image>();
            im.color = c;
            im.raycastTarget = false;
        }

        Text Label(string s, float x, float y, float w, float h, int size, Color c, TextAnchor a)
        {
            var t = Place("Text", x, y, w, h).gameObject.AddComponent<Text>();
            t.font = UiFont.Get;
            t.fontSize = size;
            t.alignment = a;
            t.color = c;
            t.text = s;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
