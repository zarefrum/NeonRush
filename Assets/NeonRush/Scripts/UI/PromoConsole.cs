using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonRush
{
    /// <summary>
    /// Промокоды. Сам код тут не написан (исходники открытые), хранится только его отпечаток SHA-256.
    /// Каждый код срабатывает один раз на профиль.
    /// </summary>
    public static class Promo
    {
        // отпечаток строки "neonrush:" + код маленькими буквами → сколько монет
        static readonly Dictionary<string, long> Codes = new Dictionary<string, long>
        {
            { "6188816e4db340f888823a908dda362cc01f5de901bd178e504ef2dc474f289b", 1000000 },
        };

        public enum Result { Ok, Used, Wrong }

        public static Result Use(string code, out long coins)
        {
            coins = 0;
            string h = Hash(code);
            if (!Codes.TryGetValue(h, out long sum)) return Result.Wrong;
            var d = SaveSystem.Data;
            if (d.promo.Contains(h)) return Result.Used;
            d.promo.Add(h);
            d.credits += sum;
            SaveSystem.Save();
            coins = sum;
            return Result.Ok;
        }

        static string Hash(string code)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(Encoding.UTF8.GetBytes("neonrush:" + code.Trim().ToLowerInvariant()))) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    /// <summary>Консоль для промокодов: клавиша Ё (~) или кнопка «ПРОМОКОД» в меню. В заезде не открывается.</summary>
    public class PromoConsole : MonoBehaviour
    {
        const int MaxLines = 5, MaxLength = 32;
        const string Ru = "йцукенгшщзфывапролдячсмить", En = "qwertyuiopasdfghjklzxcvbnm";
        static readonly Color Cyan = new Color(0.3f, 0.95f, 1f);

        static PromoConsole _i;
        static int _closedFrame = -1;

        /// <summary>Консоль занимает клавиатуру (и ещё кадр после закрытия, чтобы ESC не сработал и в меню).</summary>
        public static bool Busy => _i != null && _i._open || Time.frameCount <= _closedFrame;
        public static PromoConsole I => _i;
        public string Last { get; private set; } = "";

        Canvas _canvas;
        Text _log, _input;
        readonly List<string> _lines = new List<string>();
        string _text = "";
        bool _open;

        public static void Open()
        {
            if (_i == null)
            {
                _i = new GameObject("Promo Console").AddComponent<PromoConsole>();
                _i.Build();
            }
            if (_i._open) return;
            _i._open = true;
            _i._text = "";
            _i._canvas.enabled = true;
            GameInput.UiLock = true;
            if (_i._lines.Count == 0) _i.Print("Введи промокод и нажми ENTER.", "FFFFFF");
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

        /// <summary>Код всегда латиницей: если забыли переключить раскладку, русская буква станет той, что на той же клавише.</summary>
        void Char(char c)
        {
            if (_text.Length >= MaxLength) return;
            int k = Ru.IndexOf(char.ToLowerInvariant(c));
            if (k >= 0) c = char.IsUpper(c) ? char.ToUpperInvariant(En[k]) : En[k];
            if (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '-') _text += c;
        }

        public void Type(string s) { foreach (char c in s) Char(c); }

        public void Submit()
        {
            if (_text.Length == 0) return;
            string code = _text;
            _text = "";
            switch (Promo.Use(code, out long coins))
            {
                case Promo.Result.Ok:
                    Print($"{code}  —  промокод принят: +{ScoreManager.Fmt(coins)} монет!", "5CFF8F");
                    SoundFx.I?.Fanfare(1);
                    MenuUI.I?.Redraw();
                    break;
                case Promo.Result.Used:
                    Print($"{code}  —  ты уже вводил этот промокод.", "FFC84A");
                    SoundFx.I?.Ui(0.7f);
                    break;
                default:
                    Print($"{code}  —  такого промокода нет.", "FF6B6B");
                    SoundFx.I?.Ui(0.6f);
                    break;
            }
        }

        void Print(string s, string color)
        {
            Last = s;
            _lines.Add($"<color=#{color}>{s}</color>");
            if (_lines.Count > MaxLines) _lines.RemoveAt(0);
            _log.text = string.Join("\n", _lines);
        }

        void Update()
        {
            if (!_open) return;
            _input.text = ">  " + _text + (Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? "_" : "");
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            var g = Gamepad.current;
            if (k == null || k.escapeKey.wasPressedThisFrame || g != null && g.buttonEast.wasPressedThisFrame) { Close(); return; }
            if (k.backspaceKey.wasPressedThisFrame && _text.Length > 0) _text = _text.Substring(0, _text.Length - 1);
            if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) Type(GUIUtility.systemCopyBuffer ?? "");
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Submit();
#endif
        }

        // ------------------------------------------------------------------ вид
        void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            Box(0, 0, 4000, 4000, new Color(0f, 0f, 0f, 0.55f));
            Box(0, 250, 1300, 440, new Color(0.02f, 0.015f, 0.05f, 0.96f));
            Box(0, 470, 1300, 4, Cyan);
            Box(0, 30, 1300, 4, Cyan);
            Box(0, 88, 1220, 64, new Color(1f, 1f, 1f, 0.07f));
            Label("КОНСОЛЬ", 0, 430, 1220, 40, 34, Cyan, TextAnchor.MiddleLeft).fontStyle = UiFont.Strong;
            Label("ENTER — ввести      CTRL+V — вставить      ESC — закрыть", 0, 430, 1220, 40, 20, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleRight);
            _log = Label("", 0, 265, 1220, 260, 28, Color.white, TextAnchor.LowerLeft);
            _input = Label("", 10, 88, 1180, 60, 34, Color.white, TextAnchor.MiddleLeft);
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
