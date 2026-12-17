using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonRush
{
    /// <summary>Окно «Войти по коду»: 6 знаков кода комнаты (раскладка не важна, CTRL+V вставляет).</summary>
    public class RoomCodeWindow : MonoBehaviour
    {
        const string Ru = "йцукенгшщзфывапролдячсмитьЙЦУКЕНГШЩЗФЫВАПРОЛДЯЧСМИТЬ";
        const string En = "qwertyuiopasdfghjklzxcvbnmQWERTYUIOPASDFGHJKLZXCVBNM";
        static readonly Color Cyan = new Color(0.3f, 0.95f, 1f), Pink = new Color(1f, 0.3f, 0.72f), Dim = new Color(1f, 1f, 1f, 0.55f);

        static RoomCodeWindow _i;
        static int _closedFrame = -1, _openedFrame = -1;
        public static bool Busy => _i != null && _i._open || Time.frameCount <= _closedFrame;
        public static RoomCodeWindow I => _i;

        Canvas _canvas;
        readonly Text[] _cells = new Text[6];
        readonly Image[] _cellBg = new Image[6];
        Text _msg;
        string _code = "";
        bool _open;

        public static void Open()
        {
            if (_i == null)
            {
                _i = new GameObject("Room Code Window").AddComponent<RoomCodeWindow>();
                DontDestroyOnLoad(_i.gameObject);
                _i.Build();
            }
            if (_i._open) return;
            _i._open = true;
            _i._code = "";
            _openedFrame = Time.frameCount;
            _i._canvas.enabled = true;
            GameInput.UiLock = true;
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

        void Char(char c)
        {
            if (!_open || _code.Length >= 6 || Time.frameCount == _openedFrame) return;
            int k = Ru.IndexOf(c);
            if (k >= 0) c = En[k];
            c = char.ToUpperInvariant(c);
            if (c >= 'A' && c <= 'Z' || c >= '0' && c <= '9') _code += c;
        }

        public void Type(string s) { foreach (char c in s) Char(c); }

        public void Submit()
        {
            if (_code.Length < 6) { SoundFx.I?.Ui(0.6f); return; }
            string code = _code;
            Close();
            Room.Join(code);
        }

        void Update()
        {
            if (!_open) return;
            for (int i = 0; i < 6; i++)
            {
                bool caret = i == _code.Length && Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
                _cells[i].text = i < _code.Length ? _code[i].ToString() : caret ? "_" : "";
                _cellBg[i].color = i == _code.Length ? new Color(Cyan.r, Cyan.g, Cyan.b, 0.18f) : new Color(1f, 1f, 1f, 0.07f);
            }
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null || k.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (Time.frameCount == _openedFrame) return;
            if (k.backspaceKey.wasPressedThisFrame && _code.Length > 0) _code = _code.Substring(0, _code.Length - 1);
            if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) { _code = ""; Type((GUIUtility.systemCopyBuffer ?? "").Trim()); }
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Submit();
#endif
        }

        void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            Box(0, 0, 4000, 4000, new Color(0f, 0f, 0f, 0.72f));
            Box(0, 0, 900, 440, new Color(0.043f, 0.031f, 0.094f, 1f));
            Box(0, 218, 900, 4, Cyan);
            Box(0, -218, 900, 4, Pink);
            var t = Label("ВОЙТИ ПО КОДУ", 0, 160, 860, 50, 40, Cyan);
            t.fontStyle = UiFont.Strong;
            Label("Код комнаты — 6 знаков. Его видит друг, который создал комнату.", 0, 108, 860, 30, 21, Dim);
            for (int i = 0; i < 6; i++)
            {
                float x = -275 + i * 110;
                _cellBg[i] = Box(x, 10, 92, 112, new Color(1f, 1f, 1f, 0.07f));
                Box(x, -46, 92, 4, Cyan);
                _cells[i] = Label("", x, 10, 92, 112, 70, Color.white);
                _cells[i].fontStyle = UiFont.Strong;
            }
            _msg = Label("ENTER — войти      CTRL+V — вставить      ESC — закрыть", 0, -150, 860, 30, 21, Dim);
            _canvas.enabled = false;
        }

        Image Box(float x, float y, float w, float h, Color c)
        {
            var rt = new GameObject("Box", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(transform, false);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            var im = rt.gameObject.AddComponent<Image>();
            im.color = c;
            im.raycastTarget = false;
            return im;
        }

        Text Label(string s, float x, float y, float w, float h, int size, Color c)
        {
            var rt = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(transform, false);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UiFont.Get;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = c;
            t.text = s;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
