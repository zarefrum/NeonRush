using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using Random = UnityEngine.Random;

namespace NeonRush
{
    /// <summary>Наклон картинки, как у букв логотипа.</summary>
    public class SkewEffect : BaseMeshEffect
    {
        public float k = 0.2f;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            float mid = graphic.rectTransform.rect.center.y;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.position.x += (v.position.y - mid) * k;
                vh.SetUIVertex(v, i);
            }
        }
    }

    /// <summary>
    /// Главное меню, гараж, магазин и кейсы. Экран целиком собирается заново из состояния игры методом Rebuild,
    /// поэтому цифры на нём всегда настоящие. Работает мышью, с клавиатуры и с геймпада.
    /// </summary>
    public class MenuUI : MonoBehaviour
    {
        public enum Screen { Main, Garage, Shop, Crates, Race, Lobby }

        public static MenuUI I { get; private set; }
        /// <summary>С какого экрана начать (после «Прокатиться» возвращаемся в гараж).</summary>
        public static Screen StartScreen = Screen.Main;
        static string _startCar = "";

        static readonly Color Cyan = new Color(0.3f, 0.95f, 1f), Pink = new Color(1f, 0.3f, 0.72f), Purple = new Color(0.62f, 0.32f, 1f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.32f), Dim = new Color(1f, 1f, 1f, 0.62f), Red = new Color(1f, 0.4f, 0.35f), Green = new Color(0.4f, 1f, 0.6f);
        static readonly Color Glass = new Color(0.035f, 0.025f, 0.075f, 0.8f), Line = new Color(1f, 1f, 1f, 0.16f);

        class Btn
        {
            public string key;
            public RectTransform rt;
            public Action act;
            public Image fill;
            public Color idle, hot;
            public bool on;
        }

        public Screen Current { get; private set; }
        /// <summary>Идёт открытие кейса (лента ещё крутится).</summary>
        public bool Opening { get; private set; }
        public GarageCar Won { get; private set; }

        Canvas _canvas;
        Transform _root;
        Font _font;
        Sprite _white, _disc;
        readonly List<Btn> _btns = new List<Btn>();
        string _focus = "play";
        Vector2 _mouseWas = new Vector2(-9999f, 0f); // ещё не знаем, где мышь
        bool _dragging, _active;
        float _navWait, _shownCoins = -1f;
        Text _coins, _note;
        float _noteUntil;

        // гараж
        GarageCar _car;
        int _paintView = -1, _strip;
        // магазин
        int _fRarity, _fType, _fOwned, _page;
        // кейсы
        int _crate;
        long _refund;
        bool _skip, _done;
        string _bonus = "";
        // окно вопроса
        string _ask, _askYes, _askNo;
        Action _askAct;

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
            _disc = Sprite.Create(TextureFactory.Ring(128, 64f), new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f));

            var go = new GameObject("Menu Canvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 8; // окно ника из HUDController — поверх
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        void Start()
        {
            if (GameManager.I == null) return;
            GameManager.I.OnStateChanged += OnState;
            OnState(GameManager.I.State);
        }

        void OnDestroy()
        {
            if (GameManager.I != null) GameManager.I.OnStateChanged -= OnState;
            if (I == this) I = null;
        }

        void OnState(GameState s)
        {
            bool menu = s == GameState.Title;
            if (menu == _active && menu) return;
            _active = menu;
            _canvas.enabled = menu;
            if (menu)
            {
                Showroom.Ensure();
                _car = Garage.Find(_startCar) ?? Garage.Current;
                _startCar = "";
                Go(StartScreen);
                StartScreen = Screen.Main;
            }
            else Showroom.Remove();
        }

        /// <summary>Сменился профиль игрока: другие монеты и машины.</summary>
        public void Refresh()
        {
            _car = Garage.Current;
            if (_active) Go(Current);
        }

        /// <summary>Перерисовать экран как есть: изменились монеты.</summary>
        public void Redraw() { if (_active && !Opening) Rebuild(); }

        // ------------------------------------------------------------------ переходы и действия

        public void Go(Screen s)
        {
            if (Opening) return;
            bool changed = s != Current;
            Current = s;
            _ask = null;
            _done = false;
            Won = null;
            _paintView = -1;
            if (s == Screen.Main || s == Screen.Race) _car = Garage.Current;
            if (changed) _focus = s == Screen.Race ? "ring" : s == Screen.Main ? "play" : s == Screen.Garage ? "car:" + _car?.Id : s == Screen.Shop ? "" : s == Screen.Lobby ? (Room.IsHost ? "start" : "ready") : "open";
            if (s == Screen.Lobby) _forceStart = false;
            if (s == Screen.Garage) CenterStrip();
            var sr = Showroom.I;
            if (sr != null)
            {
                if (changed && s != Screen.Crates) sr.ResetView();
                if (s == Screen.Crates) sr.ShowCrate(_crate);
                else sr.ShowCar(_car, Garage.PaintOf(_car));
                if (s == Screen.Main) sr.Frame(0.14f, 0.02f);
                else if (s == Screen.Race) sr.Frame(0.025f, -0.17f);
                else if (s == Screen.Lobby) { sr.Frame(0.02f, 0.2f); sr.HideCar(); }
                else if (s == Screen.Garage) sr.Frame(-0.16f, 0.2f);
                else if (s == Screen.Shop) sr.Frame(0f, 0f);
                else sr.Frame(0.04f, 0f);
            }
            Rebuild();
        }

        void CenterStrip() => _strip = Mathf.Clamp(Garage.All.IndexOf(_car) - 3, 0, Mathf.Max(0, Garage.All.Count - 8));

        /// <summary>Показать машину в гараже.</summary>
        public void View(GarageCar c)
        {
            if (c == null) return;
            _car = c;
            _paintView = -1;
            int i = Garage.All.IndexOf(c);
            if (i < _strip) _strip = i;
            if (i > _strip + 7) _strip = i - 7;
            Showroom.I?.ShowCar(c, Garage.PaintOf(c));
            Rebuild();
        }

        void Choose()
        {
            Garage.Select(_car);
            PlayerCarController.I.Rebuild();
            SoundFx.I?.Ui(1.3f);
            Rebuild();
        }

        public void Paint(int i)
        {
            if (Garage.IsOwned(_car) && Garage.PaintOwned(_car, i)) { UsePaint(i); return; }
            _paintView = i;
            Showroom.I?.ShowCar(_car, i);
            Rebuild();
        }

        public bool UsePaint(int i)
        {
            if (!Garage.UsePaint(_car, i)) { Say("Не хватает монет"); return false; }
            _paintView = -1;
            Showroom.I?.ShowCar(_car, i);
            if (_car == Garage.Current) PlayerCarController.I.Rebuild();
            SoundFx.I?.Ui(0.8f);
            Rebuild();
            return true;
        }

        public void AskBuy(GarageCar c)
        {
            long price = Garage.PriceOf(c), have = SaveSystem.Data.credits;
            if (have < price)
            {
                Ask($"«{c.name}» стоит {Fmt(price)}.\nНе хватает {Fmt(price - have)} монет — их дают за заезды и задания.", "ПОНЯТНО", null, null);
                return;
            }
            Ask($"Купить «{c.name}» за {Fmt(price)}?", "КУПИТЬ", "ОТМЕНА", () =>
            {
                Garage.LastSetBonus = "";
                if (!Garage.Buy(c)) return;
                SoundFx.I?.Fanfare(1);
                Go(Screen.Garage);
                View(c);
                Say(Garage.LastSetBonus != "" ? Garage.LastSetBonus : $"«{c.name}» теперь твоя!");
            });
        }

        void Ask(string text, string yes, string no, Action act)
        {
            _ask = text;
            _askYes = yes;
            _askNo = no;
            _askAct = act;
            _focus = "yes";
            Rebuild();
        }

        void Drive()
        {
            StartScreen = Screen.Garage;
            _startCar = _car.Id;
            GameManager.I.StartTestDrive(_car);
        }

        void Say(string s)
        {
            _noteUntil = Time.unscaledTime + 4f;
            if (_note != null) _note.text = s;
        }

        void PickCrate(int i)
        {
            _crate = i;
            Showroom.I?.ShowCrate(i);
            Rebuild();
        }

        // ------------------------------------------------------------------ открытие кейса

        /// <summary>Открыть выбранный кейс. Приз решён и записан до начала анимации.</summary>
        public bool OpenCrate(int type)
        {
            if (Opening) return false;
            if (!Garage.CanOpen(type)) { Say("Не хватает монет"); return false; }
            _crate = type;
            _done = false;
            Garage.LastSetBonus = "";
            Won = Garage.OpenCrate(type, out _refund);
            _bonus = Garage.LastSetBonus;
            Opening = true;
            _skip = false;
            StartCoroutine(Spin());
            return true;
        }

        IEnumerator Spin()
        {
            var sr = Showroom.I;
            sr.ShowCrate(_crate);
            sr.Frame(0f, -0.1f);
            sr.Drop();
            Rebuild();
            float t = 0f;
            while (t < 0.75f && !_skip) { t += Time.unscaledDeltaTime; yield return null; }

            // лента: карточки выпадают с теми же шансами, приз стоит на своём месте
            const float cw = 214f;
            const int winAt = 40;
            var hold = Box(_root, 0, 350, 1560, 186, new Color(0.02f, 0.015f, 0.05f, 0.82f));
            hold.gameObject.AddComponent<RectMask2D>();
            var belt = new GameObject("Belt", typeof(RectTransform)).GetComponent<RectTransform>();
            belt.SetParent(hold.transform, false);
            for (int i = 0; i < winAt + 6; i++)
                Card(belt, i * cw, 0, 204, 164, i == winAt ? Won : Garage.Teaser(_crate), true, 17);
            Box(_root, 0, 350, 4, 206, Gold);
            float stop = winAt * cw + (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.36f, 0.46f) * cw; // почти на границе
            const float dur = 3.7f;
            int last = -1;
            t = 0f;
            while (t < dur && !_skip)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3.3f);
                float x = stop * k;
                belt.anchoredPosition = new Vector2(-x, 0);
                int n = Mathf.FloorToInt(x / cw + 0.5f);
                if (n != last) { last = n; SoundFx.I?.Tick(); }
                yield return null;
            }
            belt.anchoredPosition = new Vector2(-stop, 0);

            // свет из щелей
            var col = Garage.ColorOf(Won.rarity);
            t = 0f;
            while (t < 0.65f && !_skip)
            {
                t += Time.unscaledDeltaTime;
                sr.Glow(col, Mathf.Clamp01(t / 0.55f));
                yield return null;
            }
            bool leg = Won.rarity == Rarity.Legendary;
            sr.Glow(col, 1f);
            sr.Reveal(Won, leg);
            sr.Frame(0f, 0.08f);
            SoundFx.I?.Fanfare(leg ? 2 : Won.rarity == Rarity.Epic ? 1 : 0);
            Clear();
            t = 0f;
            float wait = leg ? 1.9f : 1f;
            _skip = false;
            while (t < wait && !_skip) { t += Time.unscaledDeltaTime; yield return null; }
            Opening = false;
            _done = true;
            _focus = _refund > 0 ? "more" : "take";
            Rebuild();
        }

        // ------------------------------------------------------------------ постройка экранов

        void Clear()
        {
            _btns.Clear();
            if (_root != null) Destroy(_root.gameObject);
            var go = new GameObject("Root", typeof(RectTransform));
            go.transform.SetParent(_canvas.transform, false);
            _root = go.transform;
            _coins = null;
            _note = null;
        }

        public void Rebuild()
        {
            if (!_active) return;
            Clear();
            TopBar();
            if (Opening) { Txt(_root, "ENTER или клик — пропустить", 0, -490, 900, 24, Dim, TextAnchor.MiddleCenter, false); return; }
            switch (Current)
            {
                case Screen.Main: Main(); break;
                case Screen.Garage: GarageScreen(); break;
                case Screen.Shop: Shop(); break;
                case Screen.Crates: Crates(); break;
                case Screen.Race: RaceScreen(); break;
                case Screen.Lobby: LobbyScreen(); break;
            }
            _note = Txt(_root, _noteUntil > Time.unscaledTime && _note != null ? _note.text : "", 0, 420, 1400, 30, Gold, TextAnchor.MiddleCenter);
            if (_ask != null) Dialog();
            if (!_btns.Exists(b => b.key == _focus && b.on)) _focus = _btns.Find(b => b.on && b.key != "back")?.key ?? "back";
        }

        void TopBar()
        {
            var d = SaveSystem.Data;
            bool main = Current == Screen.Main;
            float x = -930f;
            if (!main && !Opening)
            {
                Button("back", -850, 484, 170, 54, "‹  НАЗАД", 24, Back, Purple);
                x = -735f;
                Txt(_root, Current == Screen.Garage ? "ГАРАЖ" : Current == Screen.Shop ? "МАГАЗИН" : Current == Screen.Race ? "ГОНКА С ДРУЗЬЯМИ" : Current == Screen.Lobby ? "КОМНАТА" : "КЕЙСЫ", x + 250, 484, 500, 50, Color.white, TextAnchor.MiddleLeft);
            }
            // пока ты в аккаунте, профиль не меняется (иначе облако разошлось бы с профилем) — кнопка ника открывает аккаунт
            else if (main) Button("nick", -770, 484, 320, 54, SaveSystem.HasNick ? "ИГРОК:  " + d.nick : "ИГРОК:  —", 24, () => { if (Account.SignedIn) AccountWindow.Open(); else HUDController.I.OpenNick(); }, Purple);
            if (main || Current == Screen.Race)
            {
                string acc = Account.SignedIn ? "В СЕТИ:  " + Short(Account.Username, 13) : Account.Now == Account.State.Busy ? "АККАУНТ:  ВХОД…" : "ВОЙТИ В АККАУНТ";
                Button("account", main ? 50 : 455, 484, 340, 54, acc, 24, AccountWindow.Open, Account.SignedIn ? Green : Cyan);
            }
            else Txt(_root, SaveSystem.HasNick ? d.nick : "", 455, 484, 400, 26, Dim, TextAnchor.MiddleRight);
            Panel(800, 484, 250, 54);
            Coin(_root, 708, 484, 30);
            _coins = Txt(_root, "", 815, 484, 180, 32, Gold, TextAnchor.MiddleLeft);
            if (_shownCoins < 0f) _shownCoins = d.credits;
        }

        static string Short(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";

        void Main()
        {
            var logo = Txt(_root, "NEON RUSH", -530, 345, 800, 132, new Color(1f, 0.6f, 0.92f), TextAnchor.MiddleLeft);
            var o = logo.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(1f, 0f, 0.7f, 0.35f);
            o.effectDistance = new Vector2(2, -2);
            Txt(_root, "ЕДЬ БЫСТРО.  ОБГОНЯЙ ВПРИТЫК.  НЕ ВРЕЖЬСЯ.", -530, 258, 800, 24, Cyan, TextAnchor.MiddleLeft);

            Button("promo", -480, 484, 220, 54, "ПРОМОКОД", 24, PromoConsole.Open, Gold);
            Button("music", -245, 484, 220, 54, "МУЗЫКА", 24, MusicPicker.Open, Pink);
            Button("play", -690, 152, 470, 100, "ИГРАТЬ", 54, () => GameManager.I.StartRace(), Pink, true, true);
            Button("garage", -808, 56, 232, 70, "ГАРАЖ", 34, () => Go(Screen.Garage), Purple);
            Button("shop", -572, 56, 232, 70, "МАГАЗИН", 34, () => Go(Screen.Shop), Purple);
            bool can = Garage.CanOpen(0);
            Button("crates", -690, -24, 470, 70, can ? "КЕЙСЫ  ●" : "КЕЙСЫ", 34, () => Go(Screen.Crates), can ? Gold : Purple);
            Button("race", -690, -104, 470, 70, "ГОНКА С ДРУЗЬЯМИ", 32, () => Go(Screen.Race), Cyan);

            Button("mode-", -896, -200, 58, 62, "‹", 40, () => Mode(-1), Cyan);
            Button("mode+", -484, -200, 58, 62, "›", 40, () => Mode(1), Cyan);
            Panel(-690, -200, 340, 62);
            Txt(_root, Modes.Name, -690, -200, 330, 34, Gold, TextAnchor.MiddleCenter);
            var info = Txt(_root, Modes.Info, -690, -266, 480, 20, Dim, TextAnchor.UpperCenter, false);
            info.horizontalOverflow = HorizontalWrapMode.Wrap;
            info.rectTransform.sizeDelta = new Vector2(480, 56);
            Button("map", -690, -340, 470, 60, "КАРТА:  " + Modes.MapName, 25, () => { Modes.CycleMap(); GameManager.I.ToMenu(); }, Cyan);

            // задания
            Panel(690, 226, 450, 340);
            Txt(_root, "ЗАДАНИЯ НА СЕГОДНЯ", 690, 362, 410, 27, Cyan, TextAnchor.MiddleLeft);
            for (int i = 0; i < 3; i++)
            {
                float y = 306 - i * 92;
                bool ok = Quests.Done(i);
                Txt(_root, Quests.Text(i), 690, y, 410, 22, ok ? Green : Color.white, TextAnchor.MiddleLeft, false);
                Txt(_root, ok ? "готово" : "+" + Fmt(Quests.Reward), 690, y - 28, 410, 20, ok ? Green : Gold, TextAnchor.MiddleRight);
                Txt(_root, $"{Fmt(Quests.Progress(i))} / {Fmt(Quests.Goal(i))}", 690, y - 28, 410, 18, Dim, TextAnchor.MiddleLeft, false);
                Bar(690, y - 50, 410, 7, (float)Quests.Progress(i) / Quests.Goal(i), ok ? Green : Cyan);
            }
            var d = SaveSystem.Data;
            Panel(690, -24, 450, 130);
            Txt(_root, $"Рекорд в режиме:  <color=#FFFFFF>{Fmt(d.bestByMode[(int)Modes.Current])}</color>\nЗаездов:  <color=#FFFFFF>{d.runs}</color>\nМашин в гараже:  <color=#FFFFFF>{Garage.OwnedCount} из {Garage.All.Count}</color>", 690, -24, 410, 24, Dim, TextAnchor.MiddleLeft, false);

            Panel(690, -166, 450, 130);
            for (int i = 0; i < 2; i++) Hot("vol" + i, 690, -145.5f - 41f * i, 430, 38, () => { }, i == 0 ? Pink : Cyan);
            VolumePanel.Create(_root, new Vector2(690, -166), 0.86f, false);

            if (_car != null)
            {
                Txt(_root, _car.name, 150, -318, 900, 46, Color.white, TextAnchor.MiddleCenter);
                Txt(_root, Garage.NameOf(_car.rarity), 150, -362, 900, 22, Garage.ColorOf(_car.rarity), TextAnchor.MiddleCenter);
            }
            Txt(_root, "ENTER — старт    W S — режим    A D — машина    E — карта    T — ник    L — аккаунт    K — кейсы    Ё — промокод    TAB — трек    N B V — музыка    − + — руль    Q — выход", 0, -436, 1880, 21, Dim, TextAnchor.MiddleCenter, false);
            Txt(_root, "В заезде:  W — газ   S — тормоз   A D — руль   SHIFT — нитро   C — камера   X — назад   Z — зеркала   ESC — пауза        Геймпад:  триггеры, левый стик, A — нитро, Y — камера", 0, -468, 1880, 19, new Color(1, 1, 1, 0.45f), TextAnchor.MiddleCenter, false);
            Txt(_root, "3D-модели: Sketchfab, CC BY 4.0 — VuckyZ, vecarz, Daniel Zhabotinsky, Comrade1280, Lexyc16, Socksthecat, MACULTARTS, begemot.988888, Kitso_3d, Blue3D, 99.Miles, KMB3D, YadroGames; шрифт Russo One (OFL) (полный список — CREDITS.txt)", 0, -512, 1900, 16, new Color(1, 1, 1, 0.34f), TextAnchor.MiddleCenter, false).fontSize = 14;
        }

        /// <summary>Экран «Гонка с друзьями»: кольцо сакуры одному или вместе.</summary>
        void RaceScreen()
        {
            Txt(_root, "КОЛЬЦО САКУРЫ", -510, 352, 800, 58, Pink, TextAnchor.MiddleLeft);
            var about = Txt(_root, "Кольцо с поворотами: чем быстрее, тем сильнее машину тянет наружу.", -690, 304, 470, 19, Dim, TextAnchor.UpperLeft, false);
            about.horizontalOverflow = HorizontalWrapMode.Wrap;
            about.rectTransform.sizeDelta = new Vector2(470, 50);
            about.rectTransform.pivot = new Vector2(0.5f, 1f);

            // две большие карточки режимов
            ModeCard("ring", 190, "ГОНКА  ·  3 КРУГА", "кто первым проедет 3 круга", Pink, true, () => StartRing(RingKind.Race));
            ModeCard("cruise", 54, "ПРОСТО КАТАЕМСЯ", "без времени и кругов", Purple, false, () => StartRing(RingKind.Cruise));

            // с друзьями
            Txt(_root, "С ДРУЗЬЯМИ  ·  до 6 игроков", -505, -38, 800, 24, Gold, TextAnchor.MiddleLeft);
            bool online = Online.Ready;
            Button("host", -690, -100, 470, 66, "СОЗДАТЬ КОМНАТУ", 30, Online.OpenHost, Cyan, online);
            Button("join", -690, -176, 470, 66, "ВОЙТИ ПО КОДУ", 30, Online.OpenJoin, Cyan, online);
            var st = Txt(_root, Online.Status, -690, -250, 470, 19, Room.StatusBad && Account.SignedIn ? Red : online ? Dim : Gold, TextAnchor.UpperLeft, false);
            st.horizontalOverflow = HorizontalWrapMode.Wrap;
            st.rectTransform.sizeDelta = new Vector2(470, 80);
            st.rectTransform.pivot = new Vector2(0.5f, 1f);

            // карточка трассы справа: карта с районами, цифры, рекорды
            var card = UiKit.Panel(_root, 630, 30, 580, 600, 20f, new Color(0.043f, 0.031f, 0.094f, 0.95f));
            UiKit.Shape(card.transform, UiShape.Kind.RoundRect, 0, 298, 540, 3, Pink, 1.5f);
            UiKit.Label(card.transform, "SAKURA RING", -262, 262, 400, 34, 26, Color.white, TextAnchor.MiddleLeft, true);
            UiKit.Label(card.transform, "карта трассы", 262, 262, 200, 24, 16, UiKit.Dim, TextAnchor.MiddleRight, true);
            var map = MiniMap.Create(card.transform, 0, 40, 380, true);
            map.Running = true;
            var d = SaveSystem.Data;
            float km = RingTrack.MapLength / 1000f;
            UiKit.Label(card.transform, $"{km:0.0} км  ·  {RingTrack.Turns} поворотов  ·  {RingTrack.Laps} круга".Replace('.', ','), 0, -184, 600, 30, 24, Color.white, TextAnchor.MiddleCenter, true);
            UiKit.Shape(card.transform, UiShape.Kind.RoundRect, 0, -212, 520, 1.5f, UiKit.Frame, 0f);
            UiKit.Label(card.transform, "ЛУЧШИЙ КРУГ", -250, -238, 260, 22, 15, UiKit.Dim, TextAnchor.MiddleLeft, true);
            UiKit.Label(card.transform, d.ringBestLap > 0f ? UiKit.Clock(d.ringBestLap) : "—", -250, -264, 260, 34, 28, Cyan, TextAnchor.MiddleLeft, true);
            UiKit.Label(card.transform, "ЛУЧШЕЕ ВРЕМЯ", 250, -238, 260, 22, 15, UiKit.Dim, TextAnchor.MiddleRight, true);
            UiKit.Label(card.transform, d.ringBestTime > 0f ? UiKit.Clock(d.ringBestTime) : "—", 250, -264, 260, 34, 28, Gold, TextAnchor.MiddleRight, true);
            Txt(_root, "ENTER — выбрать     ↑ ↓ — режим     ESC — назад     L — аккаунт     TAB — выбор трека", 0, -436, 1880, 21, Dim, TextAnchor.MiddleCenter, false);
        }

        /// <summary>Большая скошенная карточка режима: значок, название, подпись; у выбранной светится рамка и «дышит».</summary>
        void ModeCard(string key, float y, string title, string sub, Color accent, bool flag, Action act)
        {
            Button(key, -690, y, 470, 120, "", 30, act, accent, true, _focus == key);
            var t = Txt(_root, title, -590, y + 18, 380, 34, Color.white, TextAnchor.MiddleLeft);
            t.raycastTarget = false;
            Txt(_root, sub, -590, y - 24, 380, 19, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft, false);
            var icon = UiKit.Node(_root, "Icon", -858, y, 64, 64);
            if (flag)
            {
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        var c = UiKit.Node(icon, "Cell", -18 + i * 12, 12 - j * 12, 12, 12).gameObject.AddComponent<Image>();
                        c.color = (i + j) % 2 == 0 ? Color.white : new Color(0.05f, 0.05f, 0.08f, 1f);
                        c.raycastTarget = false;
                    }
                var pole = UiKit.Node(icon, "Pole", -27, -6, 4, 52).gameObject.AddComponent<Image>();
                pole.color = Color.white;
                pole.raycastTarget = false;
            }
            else
            {
                // цветок сакуры: 5 лепестков
                for (int i = 0; i < 5; i++)
                {
                    float a = (90f + i * 72f) * Mathf.Deg2Rad;
                    var pt = UiKit.Shape(icon, UiShape.Kind.Circle, Mathf.Cos(a) * 14f, Mathf.Sin(a) * 14f, 22, 26, UiKit.Sakura);
                    pt.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 72f);
                }
                UiKit.Shape(icon, UiShape.Kind.Circle, 0, 0, 12, 12, Gold);
            }
            if (_focus == key) icon.gameObject.AddComponent<Breath>();
        }

        bool _forceStart;

        void CopyCode()
        {
            if (!Room.Active) return;
            GUIUtility.systemCopyBuffer = Room.I.Code;
            Say("Код " + Room.I.Code + " скопирован — отправь его друзьям.");
            SoundFx.I?.Ui(1.3f);
        }

        void StartPressed()
        {
            var room = Room.I;
            if (!Room.IsHost || !room.AllInLobby) return;
            if (room.Players.Count > 1 && !room.AllReady && !_forceStart)
            {
                _forceStart = true;
                Say("Не все нажали «ГОТОВ». Нажми СТАРТ ещё раз — поедем сразу.");
                Rebuild();
                return;
            }
            _forceStart = false;
            room.StartRace();
        }

        /// <summary>Комната: код, режим, места игроков 3×2, старт у хозяина и «готов» у гостей, музыка хозяина.</summary>
        void LobbyScreen()
        {
            var room = Room.I;
            if (!Room.Active)
            {
                var st0 = Txt(_root, Room.Status != "" ? Room.Status : "Подключаюсь…", -530, 300, 800, 26, Room.StatusBad ? Red : Gold, TextAnchor.UpperLeft, false);
                st0.horizontalOverflow = HorizontalWrapMode.Wrap;
                st0.rectTransform.sizeDelta = new Vector2(800, 80);
                Button("leave", -690, 150, 470, 70, "НАЗАД", 30, () => { Room.Leave(); Go(Screen.Race); }, Purple);
                return;
            }
            bool host = Room.IsHost;
            // код комнаты — ячейки одной ширины
            Txt(_root, "КОД КОМНАТЫ", -505, 372, 800, 22, Dim, TextAnchor.MiddleLeft, false);
            string code = room.Code;
            for (int i = 0; i < 6; i++)
            {
                float cx = -888 + i * 79;
                UiKit.Panel(_root, cx, 302, 70, 92, 10f, new Color(0.06f, 0.045f, 0.12f, 0.95f));
                UiKit.Shape(_root, UiShape.Kind.RoundRect, cx, 260, 50, 4, Cyan, 2f);
                var ch = Txt(_root, i < code.Length ? code[i].ToString() : "", cx, 304, 70, 58, Color.white, TextAnchor.MiddleCenter);
                ch.fontStyle = UiFont.Strong;
            }
            Button("copy", -690, 204, 470, 56, "СКОПИРОВАТЬ КОД   ·   C", 25, CopyCode, Cyan);
            string modeText = room.Mode == RingKind.Race ? "ГОНКА · 3 КРУГА" : "ПРОСТО КАТАЕМСЯ";
            if (host) Button("mode", -690, 132, 470, 62, "РЕЖИМ:  " + modeText, 27, () => room.SetMode(room.Mode == RingKind.Race ? RingKind.Cruise : RingKind.Race), Purple);
            else
            {
                Panel(-690, 132, 470, 62);
                Txt(_root, "РЕЖИМ:  " + modeText, -690, 132, 450, 27, Color.white, TextAnchor.MiddleCenter);
                Txt(_root, "режим выбирает хозяин", -530, 92, 800, 16, Dim, TextAnchor.MiddleLeft, false);
            }
            if (host)
            {
                bool all = room.AllInLobby;
                bool ready = room.AllReady || room.Players.Count == 1;
                string lbl = !all ? "ЖДЁМ ВСЕХ ИЗ ЗАЕЗДА" : ready ? "СТАРТ" : _forceStart ? "ВСЁ РАВНО СТАРТ" : "СТАРТ";
                Button("start", -690, 30, 470, 100, lbl, lbl.Length > 12 ? 32 : 46, StartPressed, Pink, all, true);
            }
            else
            {
                bool r = room.Me != null && room.Me.Ready;
                Button("ready", -690, 30, 470, 100, r ? "ГОТОВ!" : "Я ГОТОВ", 46, () => room.SetReady(!r), r ? Green : Pink, true, true);
            }
            var st = Txt(_root, Room.Status, -530, -50, 800, 20, Room.StatusBad ? Red : Dim, TextAnchor.UpperLeft, false);
            st.horizontalOverflow = HorizontalWrapMode.Wrap;
            st.rectTransform.sizeDelta = new Vector2(800, 50);

            // музыка хозяина
            var mp = MusicPlayer.I;
            string track = host ? (mp != null ? mp.FileName : "") : room.HostTrack;
            UiKit.Panel(_root, -690, -150, 470, 76, 12f, new Color(0.043f, 0.031f, 0.094f, 0.95f));
            Txt(_root, "♪  ИГРАЕТ  ·  выбирает хозяин", -690, -128, 440, 16, Cyan, TextAnchor.MiddleCenter, false);
            Txt(_root, string.IsNullOrEmpty(track) ? "у хозяина музыка не играет" : System.IO.Path.GetFileNameWithoutExtension(track), -690, -156, 440, 22, Color.white, TextAnchor.MiddleCenter);
            if (!host && room.Me != null && room.Me.NoTrack && !string.IsNullOrEmpty(track))
                Txt(_root, "у тебя нет этого трека — играет твой", -690, -178, 440, 15, Gold, TextAnchor.MiddleCenter, false);
            Button("leave", -690, -246, 470, 60, host ? "ЗАКРЫТЬ КОМНАТУ" : "ВЫЙТИ", 27, Back, Purple);

            // места игроков 3×2
            Txt(_root, $"ИГРОКИ  {room.Players.Count} / {Room.MaxPlayers}", 350, 372, 1100, 22, Dim, TextAnchor.MiddleLeft, false);
            for (int i = 0; i < Room.MaxPlayers; i++)
            {
                float x = -30 + (i % 3) * 390, y = 236 - (i / 3) * 250;
                if (i >= room.Players.Count) { EmptySeat(x, y, i == room.Players.Count); continue; }
                Seat(x, y, room.Players[i], room);
            }
            Txt(_root, (host ? "ENTER — старт     W S — режим" : "ENTER — готов") + "     C — скопировать код     A D — машина     TAB — музыка     ESC — выйти из комнаты", 0, -436, 1880, 21, Dim, TextAnchor.MiddleCenter, false);
        }

        void Seat(float x, float y, NetPlayer p, Room room)
        {
            var col = UiKit.Player(p.Id);
            bool me = p.Id == room.MyId;
            var card = UiKit.Panel(_root, x, y, 370, 230, 16f, me ? new Color(col.r * 0.16f, col.g * 0.1f, col.b * 0.2f + 0.05f, 0.96f) : new Color(0.043f, 0.031f, 0.094f, 0.95f));
            var t = card.transform;
            UiKit.Shape(t, UiShape.Kind.RoundRect, 0, 112, 330, 4, col, 2f);
            var gc = Garage.Find(p.Car);
            if (gc != null) Pic(t, CarThumbs.Get(gc), 0, 30, 300, 169, Color.white);
            UiKit.Shape(t, UiShape.Kind.RoundRect, -177, -58, 6, 46, col, 3f);
            var nick = UiKit.Label(t, (me ? p.Nick + "  <color=#FFFFFF88>(ты)</color>" : p.Nick), -164, -48, 260, 34, 26, col, TextAnchor.MiddleLeft, true);
            UiKit.AddShadow(nick, 2f, 0.6f);
            UiKit.Label(t, gc != null ? gc.name : "машина", -164, -78, 240, 22, 16, UiKit.Dim, TextAnchor.MiddleLeft, true);
            if (p.Host)
            {
                var crown = UiKit.Shape(t, UiShape.Kind.Polygon, 150, 82, 34, 22, Gold);
                crown.points = new List<Vector2> { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.22f, 0.05f), new Vector2(0f, 0.5f), new Vector2(-0.22f, 0.05f), new Vector2(-0.5f, 0.5f) };
            }
            // готов / не готов / хозяин / в заезде
            string state = p.InRace ? "В ЗАЕЗДЕ" : p.Host ? "ХОЗЯИН" : p.Ready ? "ГОТОВ" : "НЕ ГОТОВ";
            Color sc = p.InRace ? Gold : p.Host ? Gold : p.Ready ? Green : new Color(1f, 1f, 1f, 0.45f);
            var chip = UiKit.Shape(t, UiShape.Kind.Slant, 110, -92, 150, 34, new Color(sc.r * 0.25f, sc.g * 0.25f, sc.b * 0.25f, 0.95f));
            chip.slant = 10f;
            UiKit.Label(t, state, 110, -92, 150, 34, 17, sc, TextAnchor.MiddleCenter, true);
        }

        void EmptySeat(float x, float y, bool next)
        {
            var card = UiKit.Shape(_root, UiShape.Kind.RoundRect, x, y, 370, 230, new Color(0.03f, 0.02f, 0.06f, 0.55f), 16f);
            // пунктирная рамка
            var t = card.transform;
            for (int k = 0; k < 14; k++) UiKit.Shape(t, UiShape.Kind.RoundRect, -165 + k * 25.4f, 112, 14, 2, new Color(1f, 1f, 1f, 0.25f), 1f);
            for (int k = 0; k < 14; k++) UiKit.Shape(t, UiShape.Kind.RoundRect, -165 + k * 25.4f, -112, 14, 2, new Color(1f, 1f, 1f, 0.25f), 1f);
            for (int k = 0; k < 9; k++) UiKit.Shape(t, UiShape.Kind.RoundRect, -182, -98 + k * 24.5f, 2, 14, new Color(1f, 1f, 1f, 0.25f), 1f);
            for (int k = 0; k < 9; k++) UiKit.Shape(t, UiShape.Kind.RoundRect, 182, -98 + k * 24.5f, 2, 14, new Color(1f, 1f, 1f, 0.25f), 1f);
            UiKit.Label(t, next ? "ЖДЁМ ДРУГА…" : "свободно", 0, 8, 340, 34, next ? 24 : 20, new Color(1f, 1f, 1f, next ? 0.6f : 0.3f), TextAnchor.MiddleCenter, true);
            if (next) UiKit.Label(t, "отправь ему код комнаты", 0, -26, 340, 24, 16, new Color(1f, 1f, 1f, 0.4f), TextAnchor.MiddleCenter, false);
        }

        static void StartRing(RingKind kind)
        {
            Modes.Ring = true;
            Modes.RingMode = kind;
            RingRace.GridSlot = 0;
            GameManager.I.Restart();
        }

        void Mode(int dir)
        {
            Modes.CycleMode(dir);
            RoadGenerator.I?.ApplyMode();
            SoundFx.I?.Ui(1f);
            Rebuild();
        }

        void NextCar(int dir)
        {
            PlayerCarController.I.CycleCar(dir);
            GameManager.I.CarChanged();
            _car = Garage.Current;
            Showroom.I?.ShowCar(_car, Garage.PaintOf(_car));
            if (Current == Screen.Lobby) Showroom.I?.HideCar(); // в комнате машины — на карточках игроков
            Rebuild();
        }

        void GarageScreen()
        {
            var all = Garage.All;
            bool own = Garage.IsOwned(_car);
            if (Showroom.I != null && Showroom.I.Inside)
            {
                // в салоне панели убраны, чтобы не закрывали приборы
                Button("cabin", 800, -484, 240, 58, "ВЫЙТИ", 24, () => { Showroom.I.SetInside(false); _focus = "cabin"; Rebuild(); }, Cyan);
                Txt(_root, "зажми мышь — оглядеться      ESC — выйти", 0, 430, 1000, 22, Dim, TextAnchor.MiddleCenter, false);
                return;
            }
            // коллекция
            Panel(-770, 330, 320, 190);
            Txt(_root, $"КОЛЛЕКЦИЯ  {Garage.OwnedCount} / {all.Count}", -770, 398, 284, 25, Color.white, TextAnchor.MiddleLeft);
            for (int r = 0; r < 4; r++)
            {
                var list = all.FindAll(c => (int)c.rarity == r);
                int n = list.FindAll(Garage.IsOwned).Count;
                bool full = SaveSystem.Data.setBonus.Contains(((Rarity)r).ToString());
                Txt(_root, Garage.NameOf((Rarity)r), -770, 362 - r * 27, 284, 19, Garage.ColorOf((Rarity)r), TextAnchor.MiddleLeft);
                Txt(_root, full ? "собрано" : $"{n} / {list.Count}", -770, 362 - r * 27, 284, 19, full ? Green : Color.white, TextAnchor.MiddleRight);
            }
            Txt(_root, $"вся редкость: +{Fmt(Garage.SetBonusCoins)}", -770, 250, 284, 17, Dim, TextAnchor.MiddleLeft, false);

            // лента машин
            Button("strip-", -934, -418, 44, 150, "‹", 44, () => { _strip = Mathf.Max(0, _strip - 4); Rebuild(); }, Cyan, _strip > 0);
            Button("strip+", 934, -418, 44, 150, "›", 44, () => { _strip = Mathf.Min(Mathf.Max(0, all.Count - 8), _strip + 4); Rebuild(); }, Cyan, _strip < all.Count - 8);
            for (int i = 0; i < 8 && i + _strip < all.Count; i++)
            {
                var c = all[i + _strip];
                float x = -784 + i * 224;
                var b = Hot("car:" + c.Id, x, -418, 214, 164, () => View(c), c == _car ? Cyan : Garage.ColorOf(c.rarity));
                Card(b, 0, 0, 214, 164, c, false, 18);
                if (c == _car) Frame(b, 214, 164, Cyan, 3);
                if (c == Garage.Current) Txt(b, "ВЫБРАНА", 0, 66, 200, 14, Green, TextAnchor.MiddleRight);
            }

            // карточка машины
            Panel(690, 74, 470, 680);
            Txt(_root, _car.name, 690, 378, 430, 34, Color.white, TextAnchor.MiddleLeft);
            Txt(_root, Garage.NameOf(_car.rarity), 690, 342, 430, 20, Garage.ColorOf(_car.rarity), TextAnchor.MiddleLeft);
            Txt(_root, own ? "в гараже" : "закрыта", 690, 342, 430, 20, own ? Green : Dim, TextAnchor.MiddleRight, false);
            Stats(690, 300, 430, _car);

            int worn = Garage.PaintOf(_car), look = _paintView >= 0 ? _paintView : worn;
            Txt(_root, _car.sport ? "РАСКРАСКА" : "ЦВЕТ", 690, 104, 430, 20, Cyan, TextAnchor.MiddleLeft);
            Txt(_root, Garage.PaintName(_car, look), 690, 104, 430, 20, Color.white, TextAnchor.MiddleRight, false);
            int cols = _car.sport ? 5 : 7;
            float step = 430f / cols;
            for (int i = 0; i < Garage.PaintCount(_car); i++)
            {
                int k = i;
                float x = 690 - 215 + step * (i % cols + 0.5f), y = 62 - i / cols * 54;
                var b = Hot("paint:" + i, x, y, step - 10, 44, () => Paint(k), Garage.PaintColor(_car, i));
                var fill = Box(b, 0, 0, step - 16, 38, Garage.PaintColor(_car, i));
                if (i == 0) Txt(b, _car.sport ? "ЗАВОД" : "РОД.", 0, 0, step, 13, Color.white, TextAnchor.MiddleCenter);
                else if (own && !Garage.PaintOwned(_car, i)) Box(b, step / 2f - 16, 12, 8, 8, Gold);
                if (i == look) Frame(b, step - 8, 46, Color.white, 2);
            }
            float yy = _car.sport ? 8 : -46;
            if (_paintView >= 0 && own)
            {
                int price = Garage.PaintPrice(_car, _paintView);
                bool can = SaveSystem.Data.credits >= price;
                Button("paintbuy", 690, yy - 4, 430, 48, can ? $"ПОКРАСИТЬ ЗА {Fmt(price)}" : $"НЕ ХВАТАЕТ {Fmt(price - SaveSystem.Data.credits)}", 22, () => UsePaint(_paintView), Gold, can);
            }
            else Txt(_root, own ? "жёлтая точка — краску ещё надо купить" : "красить можно свою машину, посмотреть — любую", 690, yy, 430, 16, Dim, TextAnchor.MiddleLeft, false);

            if (!own) Button("main", 690, -128, 430, 66, $"КУПИТЬ ЗА {Fmt(Garage.PriceOf(_car))}", 28, () => AskBuy(_car), Gold, true, true);
            else if (_car == Garage.Current) Button("main", 690, -128, 430, 66, "ВЫБРАНА", 28, () => { }, Green, false);
            else Button("main", 690, -128, 430, 66, "ВЫБРАТЬ", 30, Choose, Pink, true, true);
            Button("cabin", 580, -206, 210, 58, "САЛОН", 22, () => { Showroom.I.SetInside(true); Rebuild(); }, Cyan);
            Button("drive", 800, -206, 210, 58, "ПРОКАТИТЬСЯ", 22, Drive, Cyan);
            Fit(Txt(_root, "«Салон» — посмотреть изнутри, «Прокатиться» — 30 секунд", 690, -250, 450, 16, Dim, TextAnchor.MiddleCenter, false), 420);
            Txt(_root, "мышью крути машину, колёсико — ближе или дальше", -160, -312, 900, 18, Dim, TextAnchor.MiddleCenter, false);
        }

        static readonly string[] RarityNames = { "ВСЕ", "ОБЫЧНЫЕ", "РЕДКИЕ", "ЭПИЧЕСКИЕ", "ЛЕГЕНДАРНЫЕ" }, TypeNames = { "ВСЕ", "ГОРОДСКИЕ", "СПОРТИВНЫЕ" }, OwnNames = { "ВСЕ", "НЕ КУПЛЕНЫ", "КУПЛЕНЫ" };

        void Shop()
        {
            Box(_root, 0, 0, 2400, 1300, new Color(0.015f, 0.01f, 0.04f, 0.55f)).transform.SetAsFirstSibling();
            Chips("РЕДКОСТЬ", 392, RarityNames, _fRarity, i => _fRarity = i, "fr");
            Chips("ТИП", 142, TypeNames, _fType, i => _fType = i, "ft");
            Chips("НАЛИЧИЕ", -24, OwnNames, _fOwned, i => _fOwned = i, "fo");

            var deal = Garage.Deal;
            if (deal != null)
            {
                var b = Hot("deal", -780, -334, 310, 286, () => ShopClick(deal), Gold);
                Card(b, 0, -14, 290, 200, deal, true, 22);
                Frame(b, 310, 286, Gold, 2);
                Txt(b, "МАШИНА ДНЯ  −30 %", 0, 120, 290, 22, Gold, TextAnchor.MiddleCenter);
                Txt(b, Garage.IsOwned(deal) ? "уже в гараже" : $"{Fmt(Garage.PriceOf(deal))}   вместо {Fmt(Garage.BasePrice(deal))}", 0, -127, 290, 18, Garage.IsOwned(deal) ? Green : Color.white, TextAnchor.MiddleCenter);
            }

            var list = Garage.All.FindAll(c => !c.starter && (_fRarity == 0 || (int)c.rarity == _fRarity - 1) && (_fType == 0 || c.sport == (_fType == 2)) && (_fOwned == 0 || Garage.IsOwned(c) == (_fOwned == 2)));
            list.Sort((a, c) => a.rarity != c.rarity ? a.rarity.CompareTo(c.rarity) : a.sport.CompareTo(c.sport));
            const int per = 15;
            int pages = Mathf.Max(1, (list.Count + per - 1) / per);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            for (int i = 0; i < per && i + _page * per < list.Count; i++)
            {
                var c = list[i + _page * per];
                var b = Hot("shop:" + c.Id, -440 + i % 5 * 300, 318 - i / 5 * 262, 288, 250, () => ShopClick(c), Garage.ColorOf(c.rarity));
                Card(b, 0, 22, 280, 198, c, true, 22);
                bool own = Garage.IsOwned(c);
                bool sale = c == deal && !own;
                Txt(b, own ? "В ГАРАЖЕ" : Fmt(Garage.PriceOf(c)) + (sale ? "   −30 %" : ""), 0, -100, 280, 24, own ? Green : SaveSystem.Data.credits >= Garage.PriceOf(c) ? Gold : Dim, TextAnchor.MiddleCenter);
            }
            if (list.Count == 0) Txt(_root, "Таких машин нет — поменяй фильтр слева", 160, 60, 900, 30, Dim, TextAnchor.MiddleCenter, false);
            Button("page-", 60, -420, 70, 54, "‹", 36, () => { _page--; Rebuild(); }, Cyan, _page > 0);
            Txt(_root, $"{_page + 1} / {pages}", 160, -420, 120, 28, Color.white, TextAnchor.MiddleCenter);
            Button("page+", 260, -420, 70, 54, "›", 36, () => { _page++; Rebuild(); }, Cyan, _page < pages - 1);
            Txt(_root, "Всё продаётся только за игровые монеты. Настоящих денег в игре нет.", 160, -490, 1400, 19, Dim, TextAnchor.MiddleCenter, false);
        }

        void ShopClick(GarageCar c)
        {
            if (!Garage.IsOwned(c)) { AskBuy(c); return; }
            Go(Screen.Garage);
            View(c);
        }

        void Chips(string title, float y, string[] names, int now, Action<int> set, string key)
        {
            Txt(_root, title, -780, y, 310, 18, Cyan, TextAnchor.MiddleLeft);
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                Button(key + i, -780, y - 34 - i * 42, 310, 38, names[i], 18, () => { set(k); _page = 0; Rebuild(); }, i == now ? Pink : Purple, true, i == now);
            }
        }

        static string Percent(float p) => Mathf.RoundToInt(p * 100f) + " %";

        void Crates()
        {
            if (_done && Won != null) { WonScreen(); return; }
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var t = Garage.Crates[i];
                float y = 290 - i * 236;
                var b = Hot("crate" + i, -700, y, 460, 222, () => PickCrate(k), t.color);
                Box(b, 0, 0, 456, 218, Glass);
                Pic(b, Resources.Load<Texture2D>("Crates/" + new[] { "street", "tokyo", "gt" }[i]), -98, 34, 244, 122, Color.white);
                Txt(b, t.name, 132, 72, 180, 25, t.color, TextAnchor.MiddleCenter);
                Txt(b, t.hint, 132, 44, 180, 15, Dim, TextAnchor.MiddleCenter, false);
                Coin(b, 78, 4, 22);
                Txt(b, Fmt(t.price), 148, 4, 110, 28, SaveSystem.Data.credits >= t.price ? Gold : Dim, TextAnchor.MiddleLeft);
                for (int r = 0; r < 4; r++)
                {
                    float x = -168 + r * 112;
                    Txt(b, Percent(t.odds[r]), x, -56, 110, 24, t.odds[r] > 0f ? Garage.ColorOf((Rarity)r) : new Color(1, 1, 1, 0.25f), TextAnchor.MiddleCenter);
                    Txt(b, new[] { "обычная", "редкая", "эпич.", "легенд." }[r], x, -84, 110, 16, t.odds[r] > 0f ? Dim : new Color(1, 1, 1, 0.2f), TextAnchor.MiddleCenter, false);
                }
                if (i == _crate) Frame(b, 460, 222, t.color, 3);
            }
            var cr = Garage.Crates[_crate];
            Panel(720, 84, 400, 470);
            Txt(_root, "ШАНСЫ", 720, 286, 360, 27, Cyan, TextAnchor.MiddleLeft);
            for (int r = 0; r < 4; r++)
            {
                float y = 240 - r * 40;
                var col = Garage.ColorOf((Rarity)r);
                Txt(_root, Garage.NameOf((Rarity)r), 720, y, 360, 21, col, TextAnchor.MiddleLeft);
                Txt(_root, Percent(cr.odds[r]), 720, y, 360, 23, Color.white, TextAnchor.MiddleRight);
                Bar(720, y - 16, 360, 4, cr.odds[r], col);
            }
            int left = Garage.PityLeft;
            Txt(_root, left > 0 ? $"До гарантии осталось: {left}" : "Следующий кейс — с гарантией!", 720, 66, 360, 24, Gold, TextAnchor.MiddleLeft);
            Bar(720, 42, 360, 8, 1f - left / (float)Garage.PityLimit, Gold);
            Wrapped($"Если в {Garage.PityLimit} кейсах подряд не было эпической или легендарной, следующий даст её точно.", 720, 0, 360, 17);
            Wrapped($"Приз решается в момент оплаты и сразу записывается. Повтор возвращает {Mathf.RoundToInt(Garage.RefundPart * 100)} % цены: {Fmt((long)(cr.price * Garage.RefundPart))} монет.", 720, -80, 360, 17);

            bool can = Garage.CanOpen(_crate);
            Button("open", 100, -400, 560, 92, can ? $"ОТКРЫТЬ ЗА {Fmt(cr.price)}" : $"НЕ ХВАТАЕТ {Fmt(cr.price - SaveSystem.Data.credits)}", 36, () => OpenCrate(_crate), can ? Pink : Purple, can, true);
            Txt(_root, "Только за игровые монеты — настоящих денег в игре нет.", 100, -476, 1000, 19, Dim, TextAnchor.MiddleCenter, false);
        }

        void WonScreen()
        {
            var col = Garage.ColorOf(Won.rarity);
            Txt(_root, Garage.NameOf(Won.rarity) + (_refund > 0 ? "  ·  ПОВТОР" : "  ·  НОВАЯ МАШИНА!"), 0, 400, 1400, 32, col, TextAnchor.MiddleCenter);
            Txt(_root, Won.name, 0, 336, 1600, 78, Color.white, TextAnchor.MiddleCenter);
            if (_refund > 0) Txt(_root, $"Такая уже есть: вернули {Fmt(_refund)} монет", 0, 278, 1200, 25, Gold, TextAnchor.MiddleCenter);
            if (_bonus != "") Txt(_root, _bonus, 0, 244, 1200, 25, Green, TextAnchor.MiddleCenter);
            Panel(710, -60, 430, 260);
            Txt(_root, "ПО СРАВНЕНИЮ С ТВОЕЙ", 710, 44, 390, 18, Cyan, TextAnchor.MiddleLeft);
            Stats(710, 6, 390, Won);
            var cr = Garage.Crates[_crate];
            bool can = Garage.CanOpen(_crate);
            Button("take", -330, -420, 330, 76, "В ГАРАЖ", 30, () => { var w = Won; Go(Screen.Garage); View(w); }, Cyan);
            Button("more", 80, -420, 440, 76, can ? $"ЕЩЁ ОДИН ЗА {Fmt(cr.price)}" : $"НЕ ХВАТАЕТ {Fmt(cr.price - SaveSystem.Data.credits)}", 28, () => OpenCrate(_crate), can ? Pink : Purple, can, true);
            Button("list", 470, -420, 290, 76, "К КЕЙСАМ", 28, () => Go(Screen.Crates), Purple);
            Txt(_root, Garage.PityLeft > 0 ? $"До гарантии осталось: {Garage.PityLeft}" : "Следующий кейс — с гарантией!", 0, -490, 900, 22, Gold, TextAnchor.MiddleCenter);
        }

        void Dialog()
        {
            _btns.Clear(); // пока окно открыто, остальные кнопки не работают
            Box(_root, 0, 0, 2400, 1300, new Color(0f, 0f, 0f, 0.62f));
            Panel(0, 20, 860, 320);
            var t = Txt(_root, _ask, 0, 84, 780, 34, Color.white, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.rectTransform.sizeDelta = new Vector2(780, 160);
            Button("yes", _askNo == null ? 0 : 190, -74, 320, 72, _askYes, 28, () => { var a = _askAct; _ask = null; _focus = ""; Rebuild(); a?.Invoke(); }, Pink, true, true);
            if (_askNo != null) Button("no", -190, -74, 320, 72, _askNo, 28, CloseAsk, Purple);
        }

        void CloseAsk()
        {
            _ask = null;
            _focus = "";
            Rebuild();
        }

        void Back()
        {
            if (_ask != null) { CloseAsk(); return; }
            if (Opening) { _skip = true; return; }
            if (Showroom.I != null && Showroom.I.Inside) { Showroom.I.SetInside(false); Rebuild(); return; }
            if (_done) { Go(Screen.Crates); return; }
            if (Current == Screen.Lobby) { if (Room.Active) Ask(Room.IsHost ? "Закрыть комнату? Друзья выйдут в меню." : "Выйти из комнаты?", "ДА, ВЫЙТИ", "ОСТАТЬСЯ", () => Room.Leave()); else Go(Screen.Race); return; }
            if (Current != Screen.Main) Go(Screen.Main);
        }

        // ------------------------------------------------------------------ кирпичики

        static string Fmt(double v) => ScoreManager.Fmt(v);

        static RectTransform Place(GameObject go, Transform parent, float x, float y, float w, float h)
        {
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        Image Box(Transform parent, float x, float y, float w, float h, Color c)
        {
            var go = new GameObject("Box", typeof(RectTransform));
            Place(go, parent, x, y, w, h);
            var i = go.AddComponent<Image>();
            i.sprite = _white;
            i.color = c;
            i.raycastTarget = false;
            return i;
        }

        void Coin(Transform parent, float x, float y, float s)
        {
            var i = Box(parent, x, y, s, s, Gold);
            i.sprite = _disc;
            var k = Box(parent, x, y, s * 0.62f, s * 0.62f, new Color(0.8f, 0.5f, 0.1f));
            k.sprite = _disc;
        }

        void Pic(Transform parent, Texture t, float x, float y, float w, float h, Color c)
        {
            var go = new GameObject("Pic", typeof(RectTransform));
            Place(go, parent, x, y, w, h);
            var r = go.AddComponent<RawImage>();
            r.texture = t;
            r.color = c;
            r.raycastTarget = false;
        }

        void Frame(Transform parent, float w, float h, Color c, float t)
        {
            Box(parent, 0, h / 2f, w + t, t, c);
            Box(parent, 0, -h / 2f, w + t, t, c);
            Box(parent, -w / 2f, 0, t, h, c);
            Box(parent, w / 2f, 0, t, h, c);
        }

        void Panel(float x, float y, float w, float h)
        {
            var p = Box(_root, x, y, w, h, Glass);
            Frame(p.transform, w, h, Line, 1.5f);
            Box(p.transform, 0, h / 2f, w, 2.5f, new Color(Purple.r, Purple.g, Purple.b, 0.75f));
        }

        void Bar(float x, float y, float w, float h, float k, Color c)
        {
            Box(_root, x, y, w, h, new Color(1, 1, 1, 0.12f));
            k = Mathf.Clamp01(k);
            if (k > 0f) Box(_root, x - w / 2f + w * k / 2f, y, w * k, h, c);
        }

        Text Txt(Transform parent, string s, float x, float y, float w, int size, Color c, TextAnchor a, bool bold = true)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            Place(go, parent, x, y, w, size * 1.4f);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = bold ? UiFont.Strong : FontStyle.Normal;
            t.alignment = a;
            t.color = c;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = s;
            // длинное имя не вылезает из карточки
            if (bold && s.Length > 0 && !s.Contains("\n"))
            {
                float need = t.preferredWidth;
                if (need > w) t.fontSize = Mathf.Max(11, Mathf.FloorToInt(size * w / need));
            }
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.6f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        /// <summary>Уменьшить надпись, чтобы она поместилась в ширину.</summary>
        static void Fit(Text t, float w)
        {
            float need = t.preferredWidth;
            if (need > w) t.fontSize = Mathf.Max(11, Mathf.FloorToInt(t.fontSize * w / need));
        }

        void Wrapped(string s, float x, float y, float w, int size)
        {
            var t = Txt(_root, s, x, y, w, size, Dim, TextAnchor.MiddleLeft, false);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.rectTransform.sizeDelta = new Vector2(w, size * 5f);
        }

        /// <summary>Место, которое реагирует на мышь и фокус; содержимое кладут внутрь.</summary>
        Transform Hot(string key, float x, float y, float w, float h, Action act, Color accent)
        {
            var f = Box(_root, x, y, w, h, Glass);
            _btns.Add(new Btn { key = key, rt = f.rectTransform, act = act, fill = f, idle = Glass, hot = new Color(accent.r * 0.6f, accent.g * 0.6f, accent.b * 0.6f, 0.75f), on = true });
            return f.transform;
        }

        void Button(string key, float x, float y, float w, float h, string text, int size, Action act, Color accent, bool on = true, bool strong = false)
        {
            var idle = !on ? new Color(0.06f, 0.05f, 0.1f, 0.7f) : strong ? new Color(accent.r * 0.55f, accent.g * 0.55f, accent.b * 0.55f, 0.88f) : Glass;
            var f = Box(_root, x, y, w, h, idle);
            f.gameObject.AddComponent<SkewEffect>();
            var edge = Box(f.transform, 0, -h / 2f + 1.5f, w, 3f, on ? accent : Line);
            edge.rectTransform.anchoredPosition += new Vector2((-h / 2f + 1.5f) * 0.2f, 0f);
            Txt(f.transform, text, 0, 1, w - 26, size, on ? Color.white : new Color(1, 1, 1, 0.42f), TextAnchor.MiddleCenter);
            _btns.Add(new Btn { key = key, rt = f.rectTransform, act = act, fill = f, idle = idle, hot = new Color(accent.r * 0.85f, accent.g * 0.85f, accent.b * 0.85f, 0.95f), on = on });
        }

        /// <summary>Карточка машины: картинка, имя, цвет редкости. Закрытая — тёмный силуэт с замком.</summary>
        void Card(Transform parent, float x, float y, float w, float h, GarageCar c, bool clear, int size)
        {
            var go = new GameObject("Card", typeof(RectTransform));
            var t = Place(go, parent, x, y, w, h);
            var col = Garage.ColorOf(c.rarity);
            bool open = clear || Garage.IsOwned(c);
            float lit = open ? 0.16f : 0.3f; // на светлом фоне силуэт виднее
            Box(t, 0, 0, w - 4, h - 4, new Color(col.r * lit, col.g * lit, col.b * lit, 0.92f));
            float pw = w - 8, ph = pw * 216f / 384f;
            Pic(t, CarThumbs.Get(c), 0, h * 0.09f, pw, ph, open ? Color.white : new Color(0.02f, 0.015f, 0.04f, 1f));
            if (!open)
            {
                // замок
                Box(t, 0, h * 0.07f, 26, 20, new Color(1, 1, 1, 0.85f));
                Box(t, -8, h * 0.07f + 16, 4, 14, new Color(1, 1, 1, 0.85f));
                Box(t, 8, h * 0.07f + 16, 4, 14, new Color(1, 1, 1, 0.85f));
                Box(t, 0, h * 0.07f + 23, 20, 4, new Color(1, 1, 1, 0.85f));
            }
            Txt(t, c.name, 0, -h / 2f + size * 0.95f + 4, w - 16, size, Color.white, TextAnchor.MiddleCenter);
            Box(t, 0, -h / 2f + 3, w - 4, 4, col);
        }

        static readonly string[] StatNames = { "Скорость", "Разгон", "Управление", "Тормоза" };

        /// <summary>Полоски характеристик; стрелка показывает, лучше или хуже выбранной сейчас машины.</summary>
        void Stats(float x, float y, float w, GarageCar c)
        {
            var a = Garage.Stats(c);
            var b = Garage.Stats(Garage.Current);
            for (int i = 0; i < 4; i++)
            {
                float yy = y - i * 46;
                Txt(_root, StatNames[i], x, yy, w, 19, Color.white, TextAnchor.MiddleLeft, false);
                float d = a[i] - b[i];
                string mark = c == Garage.Current || Mathf.Abs(d) < 0.015f ? "=" : d > 0f ? "▲" : "▼";
                Txt(_root, (i == 0 ? Mathf.RoundToInt(PlayerCarController.I.maxSpeedKmh * c.speed) + " км/ч   " : "") + mark, x, yy, w, 18, mark == "=" ? Dim : d > 0f ? Green : Red, TextAnchor.MiddleRight);
                Bar(x, yy - 18, w, 7, Mathf.Max(0.04f, a[i]), Garage.ColorOf(c.rarity));
                Box(_root, x - w / 2f + w * Mathf.Clamp01(b[i]), yy - 18, 3, 13, Color.white); // отметка твоей машины
            }
        }

        // ------------------------------------------------------------------ управление

        void Update()
        {
            if (!_active || _root == null) return;
            float dt = Time.unscaledDeltaTime;
            _shownCoins = Mathf.MoveTowards(_shownCoins, SaveSystem.Data.credits, dt * Mathf.Max(3000f, Mathf.Abs(_shownCoins - SaveSystem.Data.credits) * 4f));
            if (_coins != null) _coins.text = Fmt(Mathf.Round(_shownCoins));
            if (_note != null && _noteUntil < Time.unscaledTime) _note.text = "";
            if (GameInput.Auto == null && !GameInput.UiLock) ReadInput(dt);
            foreach (var b in _btns)
            {
                bool hot = b.on && b.key == _focus;
                b.fill.color = Color.Lerp(b.fill.color, hot ? b.hot : b.idle, 1f - Mathf.Exp(-16f * dt));
                float s = Mathf.Lerp(b.rt.localScale.x, hot ? 1.025f : 1f, 1f - Mathf.Exp(-16f * dt));
                b.rt.localScale = new Vector3(s, s, 1f);
            }
        }

        public bool Press(string key)
        {
            var b = _btns.Find(q => q.key == key && q.on);
            if (b == null) return false;
            _focus = key;
            SoundFx.I?.Ui(1f);
            b.act();
            return true;
        }

        void ReadInput(float dt)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            var g = Gamepad.current;
            var m = Mouse.current;
            bool Key1(Key q) => k != null && k[q].wasPressedThisFrame;

            bool submit = Key1(Key.Enter) || Key1(Key.NumpadEnter) || Key1(Key.Space) || g != null && g.buttonSouth.wasPressedThisFrame;
            bool back = Key1(Key.Escape) || Key1(Key.Backspace) || g != null && g.buttonEast.wasPressedThisFrame;
            bool click = m != null && m.leftButton.wasPressedThisFrame;

            if (Opening)
            {
                if (submit || back || click) _skip = true;
                return;
            }

            // мышь: наведение, нажатие, вращение машины
            if (m != null)
            {
                Vector2 pos = m.position.ReadValue();
                Btn over = null;
                for (int i = _btns.Count - 1; i >= 0 && over == null; i--)
                    if (_btns[i].on && RectTransformUtility.RectangleContainsScreenPoint(_btns[i].rt, pos, null)) over = _btns[i];
                // выделение идёт за мышью, только если её двигают: иначе после смены карты Enter нажимал бы то, что под курсором
                if (over != null && _mouseWas.x > -9000f && (pos - _mouseWas).sqrMagnitude > 1f) _focus = over.key;
                _mouseWas = pos;
                if (click && over != null) { Press(over.key); return; }
                if (click && _ask == null && !VolumePanel.Busy) _dragging = true;
                if (!m.leftButton.isPressed) _dragging = false;
                if (_dragging && !VolumePanel.Busy) Showroom.I?.Drag(m.delta.ReadValue() * (1080f / Mathf.Max(1, UnityEngine.Screen.height)));
                float wheel = m.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f)
                {
                    float s = Mathf.Sign(wheel);
                    if (Current == Screen.Shop) Press(s > 0f ? "page-" : "page+");
                    else if (Current == Screen.Garage && pos.y < UnityEngine.Screen.height * 0.22f) Press(s > 0f ? "strip-" : "strip+");
                    else Showroom.I?.Zoom(s);
                    return;
                }
            }
            if (g != null && _ask == null)
            {
                var rs = g.rightStick.ReadValue();
                if (rs.sqrMagnitude > 0.04f) Showroom.I?.Drag(rs * dt * 620f);
            }

            if (Key1(Key.Backquote)) { PromoConsole.Open(); return; }
            if (Key1(Key.L) && _ask == null && (Current == Screen.Main || Current == Screen.Race)) { AccountWindow.Open(); return; }
            if (Current == Screen.Lobby && _ask == null && Room.Active)
            {
                if (Key1(Key.C)) { CopyCode(); return; }
                if (Room.IsHost && (Key1(Key.W) || Key1(Key.S))) { Room.I.SetMode(Room.I.Mode == RingKind.Race ? RingKind.Cruise : RingKind.Race); return; }
                if (Key1(Key.A)) { NextCar(-1); return; }
                if (Key1(Key.D)) { NextCar(1); return; }
            }
            if (Key1(Key.Tab)) { MusicPicker.Open(); return; }
            if (submit) { Press(_focus); return; }
            if (back) { Back(); return; }

            bool main = Current == Screen.Main && _ask == null;
            if (main)
            {
                if (Key1(Key.W)) { Mode(-1); return; }
                if (Key1(Key.S)) { Mode(1); return; }
                if (Key1(Key.A)) { NextCar(-1); return; }
                if (Key1(Key.D)) { NextCar(1); return; }
                if (Key1(Key.E)) { Press("map"); return; }
                if (Key1(Key.T)) { Press("nick"); return; }
                if (Key1(Key.K)) { Go(Screen.Crates); return; }
                if (Key1(Key.Q)) { GameManager.Quit(); return; }
            }

            // стрелки, крестовина и левый стик двигают выделение
            Vector2 dir = Vector2.zero;
            if (Key1(Key.LeftArrow) || !main && Key1(Key.A) || g != null && g.dpad.left.wasPressedThisFrame) dir.x = -1f;
            if (Key1(Key.RightArrow) || !main && Key1(Key.D) || g != null && g.dpad.right.wasPressedThisFrame) dir.x = 1f;
            if (Key1(Key.UpArrow) || !main && Key1(Key.W) || g != null && g.dpad.up.wasPressedThisFrame) dir.y = 1f;
            if (Key1(Key.DownArrow) || !main && Key1(Key.S) || g != null && g.dpad.down.wasPressedThisFrame) dir.y = -1f;
            _navWait -= dt;
            if (g != null && dir == Vector2.zero)
            {
                var ls = g.leftStick.ReadValue();
                if (ls.magnitude < 0.5f) _navWait = 0f;
                else if (_navWait <= 0f)
                {
                    _navWait = 0.22f;
                    dir = Mathf.Abs(ls.x) > Mathf.Abs(ls.y) ? new Vector2(Mathf.Sign(ls.x), 0f) : new Vector2(0f, Mathf.Sign(ls.y));
                }
            }
            if (dir != Vector2.zero) Move(dir);
#endif
        }

        void Move(Vector2 dir)
        {
            var from = _btns.Find(b => b.key == _focus);
            if (from == null) { _focus = _btns.Find(b => b.on)?.key; return; }
            // на полосе громкости вправо-влево меняет громкость
            if (_focus.StartsWith("vol") && dir.x != 0f) { GameVolume.Step(_focus == "vol0" ? 0 : 1, (int)dir.x); return; }
            // в ленте гаража вправо-влево листает машины
            if (_focus.StartsWith("car:") && dir.x != 0f)
            {
                int i = Garage.All.IndexOf(_car) + (int)dir.x;
                if (i >= 0 && i < Garage.All.Count)
                {
                    _focus = "car:" + Garage.All[i].Id;
                    View(Garage.All[i]);
                }
                return;
            }
            Btn best = null;
            float score = float.MaxValue;
            Vector2 p = from.rt.anchoredPosition;
            foreach (var b in _btns)
            {
                if (!b.on || b == from) continue;
                var d = b.rt.anchoredPosition - p;
                float along = Vector2.Dot(d, dir), side = Mathf.Abs(dir.x != 0f ? d.y : d.x);
                if (along < 4f) continue;
                float s = along + side * 2.2f;
                if (s < score) { score = s; best = b; }
            }
            if (best == null) return;
            _focus = best.key;
            SoundFx.I?.Ui(1.5f);
        }
    }
}
