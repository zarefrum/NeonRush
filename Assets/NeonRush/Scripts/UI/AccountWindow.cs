using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonRush
{
    /// <summary>
    /// Окно аккаунта: вход и регистрация по логину и паролю, а после входа — кто вошёл, облако и «ВЫЙТИ».
    /// Клавиша L или кнопка в меню. Буквы всегда латинские: если раскладка русская, буква берётся с той же клавиши.
    /// </summary>
    public class AccountWindow : MonoBehaviour
    {
        const string Ru = "ёйцукенгшщзхъфывапролджэячсмитьбюЁЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭЯЧСМИТЬБЮ№";
        const string En = "`qwertyuiop[]asdfghjkl;'zxcvbnm,.~QWERTYUIOP{}ASDFGHJKL:\"ZXCVBNM<>#";
        static readonly Color Cyan = new Color(0.3f, 0.95f, 1f), Pink = new Color(1f, 0.3f, 0.72f), Purple = new Color(0.62f, 0.32f, 1f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.32f), Green = new Color(0.36f, 1f, 0.56f), Red = new Color(1f, 0.42f, 0.36f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.55f), FieldBg = new Color(1f, 1f, 1f, 0.06f), FieldOn = new Color(0.3f, 0.95f, 1f, 0.14f);

        static AccountWindow _i;
        static int _closedFrame = -1, _openedFrame = -1;

        /// <summary>Окно занимает клавиатуру (и ещё кадр после закрытия, чтобы ESC не сработал и в меню).</summary>
        public static bool Busy => _i != null && _i._open || Time.frameCount <= _closedFrame;
        public static AccountWindow I => _i;

        public bool Register { get; private set; }
        readonly string[] _val = { "", "", "" }; // логин, пароль, повтор пароля
        int _field;
        bool _open, _show;
        float _backHeld, _backRepeat;
        string _local = "";   // своя подсказка окна (не с сервера)
        bool _localBad;

        Canvas _canvas;
        GameObject _form, _info;
        RectTransform _tabIn, _tabUp, _main, _close;
        Image _tabInImg, _tabUpImg, _mainImg, _closeImg;
        Text _tabInText, _tabUpText, _mainText, _rules, _msg, _hint, _user, _nick, _cloud;
        readonly RectTransform[] _box = new RectTransform[3];
        readonly Image[] _boxImg = new Image[3], _boxLine = new Image[3];
        readonly Text[] _boxText = new Text[3], _boxLabel = new Text[3];

        public static void Open()
        {
            if (_i == null)
            {
                _i = new GameObject("Account Window").AddComponent<AccountWindow>();
                DontDestroyOnLoad(_i.gameObject);
                _i.Build();
            }
            if (_i._open) return;
            _i._open = true;
            _openedFrame = Time.frameCount;
            _i._canvas.enabled = true;
            _i._local = "";
            _i._field = _i._val[0].Length > 0 ? 1 : 0;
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
            _val[1] = _val[2] = ""; // пароль в памяти окна не держим
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null) Keyboard.current.onTextInput -= Char;
#endif
        }

        void OnDestroy()
        {
            Close();
            if (_i == this) _i = null;
        }

        // ------------------------------------------------------------------ ввод

        int Fields => Register ? 3 : 2;
        bool Locked => Account.Now != Account.State.Off;

        void Char(char c)
        {
            if (!_open || Locked || Time.frameCount == _openedFrame) return; // та же L, что открыла окно, не печатается
            int k = Ru.IndexOf(c);
            if (k >= 0) c = En[k];
            if (_field == 0)
            {
                if (_val[0].Length >= 20) return;
                if (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '.' || c == '-' || c == '@' || c == '_') _val[0] += c;
            }
            else if (_val[_field].Length < 30 && c > ' ' && c < 127) _val[_field] += c;
            _local = "";
        }

        public void Type(string s) { foreach (char c in s) Char(c); }

        public void SetTab(bool register)
        {
            if (Register == register || Locked) return;
            Register = register;
            _val[2] = "";
            if (_field >= Fields) _field = Fields - 1;
            _local = "";
            SoundFx.I?.Ui(1.4f);
        }

        void Next(int d)
        {
            _field = (_field + d + Fields) % Fields;
            SoundFx.I?.Ui(1.5f);
        }

        /// <summary>Главная кнопка: войти / создать аккаунт.</summary>
        public void Submit()
        {
            if (Locked) return;
            string bad = Account.CheckLogin(_val[0].Trim());
            if (bad == null && Register) bad = Account.CheckPassword(_val[1]);
            if (bad == null && !Register && _val[1].Length == 0) bad = "Введи пароль.";
            if (bad == null && Register && _val[2] != _val[1]) bad = "Пароли не совпадают — набери второй раз так же.";
            if (bad != null)
            {
                _local = bad;
                _localBad = true;
                SoundFx.I?.Ui(0.6f);
                return;
            }
            _local = "";
            Account.SignIn(_val[0].Trim(), _val[1], Register);
            _val[1] = _val[2] = "";
            _field = 1;
        }

        void Update()
        {
            if (!_open) return;
            Draw();
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            var g = Gamepad.current;
            var m = Mouse.current;
            if (k == null || k.escapeKey.wasPressedThisFrame || g != null && g.buttonEast.wasPressedThisFrame) { Close(); return; }
            if (Time.frameCount == _openedFrame) return;
            bool form = !Account.SignedIn;
            bool enter = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;

            if (m != null && m.leftButton.wasPressedThisFrame)
            {
                Vector2 pos = m.position.ReadValue();
                if (Hit(_close, pos)) { SoundFx.I?.Ui(1f); Close(); return; }
                if (Hit(_main, pos)) { SoundFx.I?.Ui(1f); if (form) Submit(); else Account.SignOut(); return; }
                if (form)
                {
                    if (Hit(_tabIn, pos)) SetTab(false);
                    else if (Hit(_tabUp, pos)) SetTab(true);
                    for (int i = 0; i < Fields; i++)
                        if (Hit(_box[i], pos)) _field = i;
                }
            }
            if (!form)
            {
                if (enter) Close(); // ENTER здесь не выходит из аккаунта — только кнопкой
                return;
            }
            if (k.f2Key.wasPressedThisFrame) _show = !_show;
            if (k.leftArrowKey.wasPressedThisFrame) SetTab(false);
            if (k.rightArrowKey.wasPressedThisFrame) SetTab(true);
            if (k.tabKey.wasPressedThisFrame) Next(k.shiftKey.isPressed ? -1 : 1);
            if (k.downArrowKey.wasPressedThisFrame) Next(1);
            if (k.upArrowKey.wasPressedThisFrame) Next(-1);
            if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) Type((GUIUtility.systemCopyBuffer ?? "").Trim());
            // стирание: нажал — одна буква, держишь — стирает дальше
            if (k.backspaceKey.isPressed)
            {
                bool now = k.backspaceKey.wasPressedThisFrame;
                _backHeld += Time.unscaledDeltaTime;
                if (_backHeld > 0.45f) { _backRepeat -= Time.unscaledDeltaTime; if (_backRepeat <= 0f) { _backRepeat = 0.045f; now = true; } }
                if (now && !Locked && _val[_field].Length > 0) _val[_field] = _val[_field].Substring(0, _val[_field].Length - 1);
            }
            else _backHeld = 0f;
            if (enter)
            {
                if (_field < Fields - 1 && _val[_field].Length > 0 && _val[_field + 1].Length == 0) Next(1);
                else Submit();
            }
#endif
        }

        static bool Hit(RectTransform rt, Vector2 pos) => rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, pos, null);

        /// <summary>Для тестов: где на экране кнопка (main — главная, close — закрыть).</summary>
        public Vector2 ScreenPoint(string name)
        {
            var rt = name == "main" ? _main : name == "close" ? _close : name == "tabIn" ? _tabIn : _tabUp;
            return RectTransformUtility.WorldToScreenPoint(null, rt.position);
        }

        /// <summary>Что сейчас написано в строке сообщения.</summary>
        public string Shown => _msg.text;

        // ------------------------------------------------------------------ вид

        void Draw()
        {
            var st = Account.Now;
            bool form = st != Account.State.In;
            _form.SetActive(form);
            _info.SetActive(!form);
            float t = Time.unscaledTime;

            if (form)
            {
                Tab(_tabInImg, _tabInText, !Register);
                Tab(_tabUpImg, _tabUpText, Register);
                for (int i = 0; i < 3; i++)
                {
                    bool on = i < Fields;
                    _box[i].gameObject.SetActive(on);
                    _boxLabel[i].gameObject.SetActive(on);
                    if (!on) continue;
                    bool hot = i == _field && st == Account.State.Off;
                    _boxImg[i].color = hot ? FieldOn : FieldBg;
                    _boxLine[i].color = hot ? Cyan : new Color(1f, 1f, 1f, 0.12f);
                    string v = i == 0 || _show ? _val[i] : new string('●', _val[i].Length);
                    bool caret = hot && Mathf.Repeat(t, 1f) < 0.5f;
                    _boxText[i].text = v.Length == 0 && !hot ? "<color=#FFFFFF55>" + Placeholder(i) + "</color>" : v + (caret ? "<color=#4DF2FF>|</color>" : "");
                    _boxText[i].fontSize = i > 0 && !_show && v.Length > 0 ? 22 : 30;
                }
                if (Register)
                {
                    var r = Account.PasswordRules(_val[1]);
                    string[] names = { "8–30 символов", "маленькая буква", "БОЛЬШАЯ буква", "цифра", "символ ! ? # _" };
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < 5; i++)
                    {
                        if (i > 0) sb.Append("<color=#FFFFFF44>   ·   </color>");
                        sb.Append(r[i] ? "<color=#5CFF8F>" : "<color=#FFFFFF77>").Append(names[i]).Append("</color>");
                    }
                    _rules.text = sb.ToString();
                    _rules.rectTransform.anchoredPosition = new Vector2(0f, -160f);
                }
                else
                {
                    _rules.text = "<color=#FFFFFF77>Нет аккаунта?  Открой «РЕГИСТРАЦИЯ» (стрелка →) — это бесплатно.</color>";
                    _rules.rectTransform.anchoredPosition = new Vector2(0f, -100f);
                }
                _mainText.text = st == Account.State.Busy ? "ПОДОЖДИ" + new string('.', 1 + (int)(t * 3f) % 3) : Register ? "СОЗДАТЬ АККАУНТ" : "ВОЙТИ";
                _mainImg.color = Color.Lerp(_mainImg.color, st == Account.State.Busy ? new Color(Pink.r, Pink.g, Pink.b, 0.35f) : Pink, 0.2f);
                _hint.text = "TAB ↑ ↓ — поле    ← → — вход / регистрация    ENTER — готово    F2 — показать пароль    ESC — закрыть";
            }
            else
            {
                _user.text = Account.Username;
                var d = SaveSystem.Data;
                _nick.text = "ИГРОК:  <color=#FFFFFF>" + (SaveSystem.HasNick ? d.nick : "—") + "</color>      МОНЕТ:  <color=#FFD152>" + ScoreManager.Fmt(d.credits) + "</color>";
                string cn = Account.CloudNote;
                _cloud.text = cn;
                _cloud.color = cn.StartsWith("Прогресс") ? Green : Gold;
                _mainText.text = "ВЫЙТИ ИЗ АККАУНТА";
                _mainImg.color = Color.Lerp(_mainImg.color, new Color(Purple.r, Purple.g, Purple.b, 0.8f), 0.2f);
                _hint.text = "ENTER / ESC — закрыть";
            }

            // строка сообщения: своя подсказка окна важнее серверной
            string msg = _local != "" ? _local : Account.Message;
            bool bad = _local != "" ? _localBad : Account.MessageBad;
            if (!Account.Allowed) { msg = "В этой сборке аккаунты выключены."; bad = true; }
            _msg.text = msg;
            _msg.color = bad ? Red : st == Account.State.Busy ? Gold : Green;
        }

        static string Placeholder(int i) => i == 0 ? "латиница, цифры и . - @ _" : i == 1 ? "пароль" : "ещё раз тот же пароль";

        static void Tab(Image img, Text txt, bool on)
        {
            img.color = on ? new Color(Pink.r, Pink.g, Pink.b, 0.9f) : new Color(1f, 1f, 1f, 0.06f);
            txt.color = on ? Color.white : Dim;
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

            Box(transform, 0, 0, 4000, 4000, new Color(0f, 0f, 0f, 0.72f));
            Box(transform, 0, -30, 920, 760, new Color(0.043f, 0.031f, 0.094f, 1f)); // без прозрачности: яркий неон меню просвечивал
            Box(transform, 0, 348, 920, 4, Cyan);
            Box(transform, 0, -408, 920, 4, Pink);
            var title = Label(transform, "АККАУНТ", -420, 295, 400, 50, 40, Cyan, TextAnchor.MiddleLeft, 0f);
            title.fontStyle = UiFont.Strong;
            Label(transform, "прогресс хранится в облаке Unity", 420, 295, 460, 40, 20, Dim, TextAnchor.MiddleRight, 1f);

            // форма входа
            _form = new GameObject("Form", typeof(RectTransform));
            _form.transform.SetParent(transform, false);
            var f = _form.transform;
            _tabIn = Plate(f, -220, 222, 420, 60, out _tabInImg);
            _tabInText = Label(f, "ВХОД", -220, 222, 420, 60, 28, Color.white, TextAnchor.MiddleCenter, 0.5f);
            _tabInText.fontStyle = UiFont.Strong;
            _tabUp = Plate(f, 220, 222, 420, 60, out _tabUpImg);
            _tabUpText = Label(f, "РЕГИСТРАЦИЯ", 220, 222, 420, 60, 28, Color.white, TextAnchor.MiddleCenter, 0.5f);
            _tabUpText.fontStyle = UiFont.Strong;
            string[] labels = { "ЛОГИН", "ПАРОЛЬ", "ПОВТОРИ ПАРОЛЬ" };
            for (int i = 0; i < 3; i++)
            {
                float y = 128 - i * 104;
                _boxLabel[i] = Label(f, labels[i], -420, y + 34, 600, 26, 20, Dim, TextAnchor.MiddleLeft, 0f);
                _box[i] = Plate(f, 0, y - 12, 840, 62, out _boxImg[i]);
                _boxLine[i] = Box(_box[i], 0, -29, 840, 4, Cyan);
                _boxText[i] = Label(_box[i], "", -400, 0, 800, 58, 30, Color.white, TextAnchor.MiddleLeft, 0f);
                _boxText[i].supportRichText = true;
            }
            _rules = Label(f, "", 0, -160, 860, 30, 20, Dim, TextAnchor.MiddleCenter, 0.5f);
            _rules.supportRichText = true;

            // после входа
            _info = new GameObject("Info", typeof(RectTransform));
            _info.transform.SetParent(transform, false);
            var n = _info.transform;
            Label(n, "ТЫ ВОШЁЛ КАК", -420, 200, 600, 30, 22, Dim, TextAnchor.MiddleLeft, 0f);
            _user = Label(n, "", -420, 140, 840, 70, 56, Color.white, TextAnchor.MiddleLeft, 0f);
            _user.fontStyle = UiFont.Strong;
            _nick = Label(n, "", -420, 62, 840, 36, 26, Dim, TextAnchor.MiddleLeft, 0f);
            _nick.supportRichText = true;
            Box(n, 0, 20, 840, 2, new Color(1f, 1f, 1f, 0.12f));
            _cloud = Label(n, "", -420, -22, 840, 36, 26, Green, TextAnchor.MiddleLeft, 0f);
            var about = Label(n, "Монеты, машины, краски и рекорды сами сохраняются в облако.\nНа другом компьютере просто войди в этот аккаунт — всё будет на месте.\nПока ты в аккаунте, профиль игрока меняется только после выхода.",
                -420, -110, 840, 110, 21, Dim, TextAnchor.UpperLeft, 0f);
            about.rectTransform.pivot = new Vector2(0f, 1f);
            about.rectTransform.anchoredPosition = new Vector2(-420, -52);

            // общее: сообщение, кнопки, подсказка
            _msg = Label(transform, "", 0, -212, 860, 34, 24, Green, TextAnchor.MiddleCenter, 0.5f);
            _main = Plate(transform, -150, -282, 540, 64, out _mainImg);
            _mainImg.color = Pink;
            _mainText = Label(_main, "", 0, 0, 540, 64, 30, Color.white, TextAnchor.MiddleCenter, 0.5f);
            _mainText.fontStyle = UiFont.Strong;
            _close = Plate(transform, 290, -282, 280, 64, out _closeImg);
            _closeImg.color = new Color(1f, 1f, 1f, 0.1f);
            Label(_close, "ЗАКРЫТЬ", 0, 0, 280, 64, 28, Color.white, TextAnchor.MiddleCenter, 0.5f).fontStyle = UiFont.Strong;
            _hint = Label(transform, "", 0, -370, 900, 30, 19, Dim, TextAnchor.MiddleCenter, 0.5f);
            _canvas.enabled = false;
        }

        static RectTransform Place(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static Image Box(Transform parent, float x, float y, float w, float h, Color c)
        {
            var im = Place(parent, "Box", x, y, w, h).gameObject.AddComponent<Image>();
            im.color = c;
            im.raycastTarget = false;
            return im;
        }

        static RectTransform Plate(Transform parent, float x, float y, float w, float h, out Image img)
        {
            img = Box(parent, x, y, w, h, FieldBg);
            return img.rectTransform;
        }

        /// <summary>Надпись; px — где у неё опора по ширине (0 — левый край в x, 1 — правый, 0.5 — центр).</summary>
        static Text Label(Transform parent, string s, float x, float y, float w, float h, int size, Color c, TextAnchor a, float px)
        {
            var t = Place(parent, "Text", x, y, w, h).gameObject.AddComponent<Text>();
            t.rectTransform.pivot = new Vector2(px, 0.5f);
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
