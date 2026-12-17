using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace NeonRush
{
    /// <summary>
    /// Тестовый режим. Запуск: NeonRush.exe -autoshot "папка"
    /// Игра сама стартует, едет на автопилоте, делает скриншоты и пишет отчёт report.txt, потом закрывается.
    /// Без ключа -autoshot ничего не делает.
    /// </summary>
    public class AutoShot : MonoBehaviour
    {
        string _dir;
        readonly StringBuilder _log = new StringBuilder();
        int _frames;
        float _fpsTime;
        float _minFps = 999f;
        int _targetLane = 1, _wrongLane;
        double _prevScore, _wrongScore;
        float _wrongTime, _forceSteer = 9f;
        bool _braking;
        float _wobble;
        bool _shooting;
        float _sinceShot;
        int _lastGc;
        readonly FrameTiming[] _ft = new FrameTiming[1];
        double _ftLast;
        int _hitches;
        int _lastBuilt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-autoshot")
                {
                    var go = new GameObject("AutoShot");
                    DontDestroyOnLoad(go);
                    var a = go.AddComponent<AutoShot>();
                    a._dir = i + 1 < args.Length ? args[i + 1] : Application.persistentDataPath;
                    Directory.CreateDirectory(a._dir);
                    Application.runInBackground = true; // тест не замирает, если кликнуть в другое окно
                    GameInput.Auto = new GameInput.AutoInput();
                    Setup();
                    if (Modes.Ring) GameManager.I.Restart(); // кольцо: сразу на старт
                    else GameManager.I.ToMenu(); // перезапуск сцены с нужной картой и режимом
                    return;
                }
            }
        }

        static string Arg(string key, string def)
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, key);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
        }

        // -mode 0..3, -map 0/1, -cam 0..3, -car id, -ram (не уворачиваться), -crates N, -nick имя
        void Start()
        {
            AudioListener.volume = 0f;
            _ram = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ram") >= 0;
            StartCoroutine(Run());
        }

        static void Setup()
        {
            var d = SaveSystem.Data;
            d.mode = int.Parse(Arg("-mode", "0"));
            d.map = int.Parse(Arg("-map", "0"));
            d.camera = int.Parse(Arg("-cam", "0"));
            d.mirrorsOff = Has("-nomirrors");
            RingBots.Want = int.Parse(Arg("-ringbots", "0"));
            if (Has("-ring") || Has("-cruise"))
            {
                Modes.Ring = true;
                Modes.RingMode = Has("-cruise") ? RingKind.Cruise : RingKind.Race;
            }
            string car = Arg("-car", "");
            if (car != "")
            {
                if (!d.owned.Contains(car)) d.owned.Add(car);
                d.carId = car;
            }
            SaveSystem.Save();
        }

        bool _ram;
        int _forceNitro = -1;

        /// <summary>-nitro: пустая дорога, снимки включения, работы и выключения, максимум скорости и время полного бака.</summary>
        IEnumerator NitroTest()
        {
            var p = PlayerCarController.I;
            int keep = TrafficSpawner.I.maxCount;
            TrafficSpawner.I.maxCount = 0;
            _forceNitro = 0;
            while (GameManager.I.State != GameState.Racing || p.SpeedKmh < p.TopSpeedKmh * 0.85f) yield return null;
            p.AddNitro(1f);
            float v0 = p.SpeedKmh, t0 = Time.time, peak = 0f, tPeak = 0f;
            _forceNitro = 1;
            yield return new WaitForSeconds(0.06f);
            yield return Shot("n1_on");
            yield return new WaitForSeconds(0.08f);
            yield return Shot("n2_ring");
            bool a = false, b = false, c = false;
            var cam = CameraFollow.I;
            while (p.NitroActive)
            {
                if (p.SpeedKmh > peak + 0.5f) // запоминаем, когда скорость перестала расти
                    { peak = p.SpeedKmh; tPeak = Time.time - t0; }
                float t = Time.time - t0;
                if (!a && t > 2.5f) { a = true; yield return Shot("n3_work"); }
                if (!b && t > 4f)
                {
                    // крупный план: камера рядом с трубами
                    b = true;
                    cam.enabled = false;
                    for (int s = 0; s < 2; s++)
                    {
                        for (int f = 0; f < 4; f++) { Close(cam.transform, p, s); yield return null; }
                        StartCoroutine(Shot("n4_close" + s));
                        for (int f = 0; f < 4; f++) { Close(cam.transform, p, s); yield return null; }
                    }
                    cam.enabled = true;
                }
                if (!c && t > 6f)
                {
                    c = true;
                    var m = cam.CurrentMode;
                    cam.Set(CameraFollow.Mode.Cockpit);
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot("n5_cabin");
                    cam.Set(m);
                }
                yield return null;
            }
            Log($"ИТОГ нитро {p.CarName}: {v0:0} -> {peak:0} км/ч за {tPeak:0.0} с, полный бак {Time.time - t0:0.0} с, обороты {p.Rpm:0.0}, дороги впереди хватает");
            yield return Shot("n6_off");
            _forceNitro = -1;
            TrafficSpawner.I.maxCount = keep;
        }

        static void Close(Transform cam, PlayerCarController p, int side)
        {
            Vector3 at = p.transform.position + new Vector3(0f, 0.45f, -p.Size.length / 2f - 0.5f);
            cam.position = at + (side == 0 ? new Vector3(2.1f, 0.65f, -2.1f) : new Vector3(0.2f, 0.75f, -3.2f));
            cam.LookAt(at);
        }
        static bool Has(string key) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), key) >= 0;

#if ENABLE_INPUT_SYSTEM
        static IEnumerator Press(Key k)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(k));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null;
            yield return null;
        }

        static IEnumerator Click(Vector2 at)
        {
            var m = Mouse.current;
            InputSystem.QueueStateEvent(m, new UnityEngine.InputSystem.LowLevel.MouseState { position = at });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(m, new UnityEngine.InputSystem.LowLevel.MouseState { position = at, buttons = 1 });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(m, new UnityEngine.InputSystem.LowLevel.MouseState { position = at });
            yield return null;
            yield return null;
        }

        /// <summary>Промокод: клавиша Ё, неверный код, верный (и русской раскладкой), повтор, закрытие. Код — в ключе, в исходниках его нет.</summary>
        IEnumerator PromoTest(string code)
        {
            GameInput.Auto = null;
            Application.runInBackground = true;
            foreach (var dev in new List<InputDevice>(InputSystem.devices))
                if (dev is Keyboard || dev is Mouse) InputSystem.DisableDevice(dev);
            InputSystem.AddDevice<Keyboard>().MakeCurrent();
            InputSystem.AddDevice<Mouse>().MakeCurrent();
            while (CarThumbs.Left > 0) yield return null;
            yield return Shot("p0_menu");
            yield return Press(Key.Backquote);
            Log($"Ё: консоль открыта={PromoConsole.Busy}, монет {SaveSystem.Data.credits}");
            const string en = "qwertyuiopasdfghjklzxcvbnm", ru = "йцукенгшщзфывапролдячсмить";
            string rus = "";
            foreach (char c in code) { int i = en.IndexOf(char.ToLowerInvariant(c)); rus += i >= 0 ? ru[i] : c; }
            foreach (string s in new[] { "qwe123", rus, code })
            {
                foreach (char c in s) InputSystem.QueueTextEvent(Keyboard.current, c);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Press(Key.Enter);
                string last = PromoConsole.I.Last;
                Log($"промокод: «{last.Substring(last.IndexOf('—') + 1).Trim()}» монет {SaveSystem.Data.credits}");
            }
            yield return Shot("p1_console");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(1.2f);
            Log($"Esc: консоль открыта={PromoConsole.Busy}, экран {MenuUI.I.Current}, клавиатура занята={GameInput.UiLock}");
            yield return Shot("p2_after");
            SaveSystem.Load();
            Log($"после перечитывания файла: монет {SaveSystem.Data.credits}, кодов {SaveSystem.Data.promo.Count}");
        }

        static IEnumerator TypeText(string s)
        {
            foreach (char c in s) InputSystem.QueueTextEvent(Keyboard.current, c);
            yield return null;
            yield return null;
            yield return null;
        }

        static IEnumerator Hold(Key k, float sec)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(k));
            yield return new WaitForSecondsRealtime(sec);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null;
            yield return null;
        }

        static IEnumerator WaitAccount(float timeout)
        {
            yield return null;
            yield return null;
            float t0 = Time.realtimeSinceStartup;
            while (Account.Now == Account.State.Busy && Time.realtimeSinceStartup - t0 < timeout) yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
        }

        /// <summary>Что лежит в облаке у вошедшего игрока (читаем прямо с сервера).</summary>
        IEnumerator Cloud(string tag)
        {
            var op = Online.Client.CloudSaveData.GetItems(OnlineConfig.ProjectId, Account.UserId, new List<string> { "save" });
            float t0 = Time.realtimeSinceStartup;
            while (!op.IsCompleted && Time.realtimeSinceStartup - t0 < 25f) yield return null;
            var r = op.Response;
            if (r == null || !r.IsSuccessful) { Log($"облако {tag}: ошибка {r?.StatusCode} {r?.ErrorType}"); yield break; }
            SaveData sd = null;
            if (r.Data?.Results != null)
                foreach (var it in r.Data.Results)
                    if (it.Key == "save") sd = SaveSystem.Parse(it.Value as string ?? it.Value?.ToString());
            Log($"облако {tag}: " + (sd == null ? "пусто" : $"ник «{sd.nick}», монет {sd.credits}, машин {sd.owned.Count}"));
        }

        void SwapDevices()
        {
            GameInput.Auto = null;
            Application.runInBackground = true;
            foreach (var dev in new List<InputDevice>(InputSystem.devices))
                if (dev is Keyboard || dev is Mouse) InputSystem.DisableDevice(dev);
            InputSystem.AddDevice<Keyboard>().MakeCurrent();
            InputSystem.AddDevice<Mouse>().MakeCurrent();
        }

        /// <summary>
        /// -online -account -creds файл: регистрация тестового игрока через окно (слабый пароль, русская раскладка),
        /// облако, выгрузка, выход, неверный пароль, вход с другого профиля — прогресс возвращается из облака.
        /// Логин и пароль дописываются только в файл -creds (в отчёт и в исходники не попадают).
        /// </summary>
        IEnumerator AccountTest()
        {
            SwapDevices();
            while (CarThumbs.Left > 0) yield return null;
            var rnd = new System.Random();
            const string abc = "abcdefghijkmnpqrstuvwxyz23456789";
            string suf = "";
            for (int i = 0; i < 6; i++) suf += abc[rnd.Next(abc.Length)];
            string user = "nrtest_" + suf, pass = "Nr" + suf.ToUpperInvariant().Substring(0, 2) + suf + "!" + rnd.Next(10, 99);
            string creds = Arg("-creds", "");
            if (creds != "") File.AppendAllText(creds, $"{System.DateTime.Now:yyyy-MM-dd HH:mm}   логин: {user}   пароль: {pass}   (тестовый игрок автотеста Neon Rush)\r\n");
            Log($"тестовый игрок {user} (пароль — только в файле -creds)");
            string nickA = "ТестА_" + suf, nickB = "ТестБ_" + suf;
            HUDController.I.Login(nickA);
            SaveSystem.Data.credits = 4321;
            SaveSystem.Save();
            MenuUI.I.Redraw();
            yield return new WaitForSecondsRealtime(0.5f);
            Log($"профиль «{SaveSystem.Data.nick}», монет {SaveSystem.Data.credits}, вход={Account.Now}");
            yield return Shot("a0_menu");

            yield return Press(Key.L);
            Log($"L: окно аккаунта открыто={AccountWindow.Busy}");
            yield return Shot("a1_window");
            yield return Press(Key.RightArrow);
            Log($"→: регистрация={AccountWindow.I.Register}");
            yield return TypeText(user);
            yield return Press(Key.Tab);
            yield return TypeText("abc");
            yield return Press(Key.Tab);
            yield return TypeText("abc");
            yield return Press(Key.Enter);
            Log($"слабый пароль: «{AccountWindow.I.Shown}», вход={Account.Now}");
            yield return Shot("a2_weak");

            // пароль первый раз — русской раскладкой, второй — латиницей: должны совпасть
            const string ru = "ёйцукенгшщзхъфывапролджэячсмитьбюЁЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭЯЧСМИТЬБЮ";
            const string en = "`qwertyuiop[]asdfghjkl;'zxcvbnm,.~QWERTYUIOP{}ASDFGHJKL:\"ZXCVBNM<>";
            string rus = "";
            foreach (char c in pass) { int i = en.IndexOf(c); rus += i >= 0 ? ru[i] : c; }
            yield return Press(Key.UpArrow);
            yield return Hold(Key.Backspace, 1.2f);
            yield return TypeText(rus);
            yield return Press(Key.Tab);
            yield return Hold(Key.Backspace, 1.2f);
            yield return TypeText(pass);
            yield return Shot("a3_filled");
            yield return Press(Key.Enter);
            yield return WaitAccount(40f);
            var d = SaveSystem.Data;
            Log($"ИТОГ регистрация: вход={Account.Now}, логин {Account.Username}, сообщение «{AccountWindow.I.Shown}», облако «{Account.CloudNote}», профиль «{d.nick}» привязан={Account.UserId != "" && d.account == Account.UserId}, монет {d.credits}");
            yield return Shot("a4_signed");
            if (!Account.SignedIn) yield break;
            yield return Cloud("после регистрации");

            SaveSystem.Data.credits += 12345;
            SaveSystem.Save();
            Account.UploadSoon();
            float t0 = Time.realtimeSinceStartup;
            yield return null;
            while (Account.Dirty && Time.realtimeSinceStartup - t0 < 25f) yield return null;
            Log($"выгрузка +12345: несохранённое={Account.Dirty}, облако «{Account.CloudNote}»");
            yield return Cloud("после +12345");
            long expect = SaveSystem.Data.credits;

            yield return Click(AccountWindow.I.ScreenPoint("main"));
            yield return WaitAccount(25f);
            Log($"ИТОГ выход кнопкой: вход={Account.Now}, сообщение «{AccountWindow.I.Shown}», монет на ПК {SaveSystem.Data.credits}");
            yield return Shot("a5_out");

            yield return Press(Key.LeftArrow);
            yield return TypeText("Wrong123!x");
            yield return Press(Key.Enter);
            yield return WaitAccount(40f);
            Log($"ИТОГ неверный пароль: вход={Account.Now}, сообщение «{AccountWindow.I.Shown}»");
            yield return Shot("a6_wrong");

            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(0.4f);
            HUDController.I.Login(nickB);
            Log($"другой профиль «{SaveSystem.Data.nick}», монет {SaveSystem.Data.credits}");
            string bk = Path.Combine(SaveSystem.Dir, "backups");
            int backups = Directory.Exists(bk) ? Directory.GetFiles(bk).Length : 0;
            yield return Press(Key.L);
            yield return TypeText(pass);
            yield return Press(Key.Enter);
            yield return WaitAccount(40f);
            int backups2 = Directory.Exists(bk) ? Directory.GetFiles(bk).Length : 0;
            Log($"ИТОГ вход с другого профиля: вход={Account.Now}, профиль «{SaveSystem.Data.nick}», монет {SaveSystem.Data.credits} (в облаке было {expect}), новых копий в backups {backups2 - backups}");
            yield return Shot("a7_back");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(1f);
            Log($"Esc: окно открыто={AccountWindow.Busy}, клавиатура занята={GameInput.UiLock}, экран {MenuUI.I.Current}");
            yield return Shot("a8_menu");
            yield return Press(Key.T);
            Log($"T в аккаунте: открылось окно аккаунта={AccountWindow.Busy}");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(0.5f);
        }

        /// <summary>-online -accountauto: вход без пароля по запомненной сессии; +1 монета, выход — прогресс уходит в облако при закрытии.</summary>
        IEnumerator AccountAutoTest()
        {
            float t0 = Time.realtimeSinceStartup;
            while ((!Account.SignedIn || Account.Now == Account.State.Busy) && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            var d = SaveSystem.Data;
            Log($"ИТОГ автовход: вход={Account.Now}, логин {Account.Username}, облако «{Account.CloudNote}», профиль «{d.nick}», монет {d.credits}");
            if (Account.SignedIn) yield return Cloud("при запуске");
            yield return Shot("b0_auto");
            SaveSystem.Data.credits += 1;
            SaveSystem.Save();
            Log($"+1 монета, несохранённое={Account.Dirty} — выходим, прогресс должен уйти в облако при закрытии");
        }

        /// <summary>
        /// Комната с друзьями (несколько копий игры, mp_test.ps1): -online -mpanon -profile X -mpnick Ник и
        /// -mphost файл (создаёт комнату, пишет код в файл, ждёт -mpplayers игроков, старт) или -mpjoin файл (входит по коду, «готов»).
        /// Дальше гонка 3 круга на автопилоте (-mpnonitro — без нитро, -mpdelay N — стоит N секунд на старте), итоги, возврат в комнату, общая музыка, закрытие комнаты.
        /// Клавиши в фоновом окне не доходят, поэтому кнопки здесь нажимаются вызовами тех же методов.
        /// </summary>
        IEnumerator RoomTest()
        {
            bool host = Has("-mphost");
            string codeFile = Arg(host ? "-mphost" : "-mpjoin", "");
            int need = int.Parse(Arg("-mpplayers", "2"));
            string nick = Arg("-mpnick", host ? "Хозяин" : "Гость");
            float delay = float.Parse(Arg("-mpdelay", "0"), System.Globalization.CultureInfo.InvariantCulture);
            bool nitro = !Has("-mpnonitro");
            if (SaveSystem.Data.nick != nick) SaveSystem.Login(nick);
            yield return WaitAccount(30f);
            if (!Account.SignedIn) { Account.SignInGuest(); yield return WaitAccount(30f); }
            Log($"вход: {Account.Now}, имя {Account.Username}, гость={Account.Guest}, ник {SaveSystem.Data.nick}, {Account.Message}");
            if (!Account.SignedIn) { Log("ИТОГ комната: не вошёл в аккаунт"); yield break; }
            MenuUI.I.Go(MenuUI.Screen.Race);
            yield return new WaitForSecondsRealtime(0.6f);
            Log($"экран «Гонка с друзьями»: комнаты доступны={Online.Ready}, надпись «{Online.Status}»");
            yield return Shot("m0_race");

            float t0 = Time.realtimeSinceStartup;
            if (host)
            {
                Online.OpenHost();
                while (!Room.Active && Time.realtimeSinceStartup - t0 < 40f) yield return null;
                if (!Room.Active) { Log($"ИТОГ комната: не создалась — «{Room.Status}»"); yield break; }
                Log($"комната создана за {Time.realtimeSinceStartup - t0:0.0} с, код {Room.I.Code}, экран {MenuUI.I.Current}");
                File.WriteAllText(codeFile, Room.I.Code);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("m1_lobby_empty");
                t0 = Time.realtimeSinceStartup;
                while (Room.Active && Room.I.Players.Count < need && Time.realtimeSinceStartup - t0 < 150f) yield return null;
                Log($"в комнате {Room.I.Players.Count} из {need}: {Names()}");
                t0 = Time.realtimeSinceStartup;
                while (Room.Active && !Room.I.AllReady && Time.realtimeSinceStartup - t0 < 40f) yield return null;
                yield return new WaitForSecondsRealtime(1f);
                Log($"все готовы={Room.I.AllReady}: {Names()}");
                yield return Shot("m2_lobby_full");
                Room.I.StartRace();
            }
            else
            {
                string code = "";
                while (Time.realtimeSinceStartup - t0 < 150f)
                {
                    try { if (File.Exists(codeFile)) code = File.ReadAllText(codeFile).Trim(); } catch (IOException) { }
                    if (code.Length >= 6) break;
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                if (code.Length < 6) { Log("ИТОГ комната: код не появился"); yield break; }
                Online.OpenJoin();
                yield return null;
                yield return null;
                RoomCodeWindow.I.Type(code.ToLowerInvariant()); // маленькими — окно само сделает большие
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("m1_code");
                t0 = Time.realtimeSinceStartup;
                RoomCodeWindow.I.Submit();
                while (!Room.Active && Time.realtimeSinceStartup - t0 < 30f) yield return null;
                if (!Room.Active) { Log($"ИТОГ комната: не вошёл по коду {code} — «{Room.Status}»"); yield break; }
                Log($"вошёл в комнату за {Time.realtimeSinceStartup - t0:0.0} с, мой номер {Room.I.MyId}, экран {MenuUI.I.Current}: {Names()}");
                yield return new WaitForSecondsRealtime(1.5f);
                PlayerCarController.I.CycleCar(Room.I.MyId == 1 ? 1 : 2); // другая машина — видно, что друзья видят мою
                GameManager.I.CarChanged();
                yield return new WaitForSecondsRealtime(0.5f);
                Room.I.SetReady(true);
                yield return new WaitForSecondsRealtime(1f);
                yield return Shot("m2_lobby_guest");
            }

            // заезд
            t0 = Time.realtimeSinceStartup;
            while (!(Room.Active && Room.I.InRace && RingRace.I != null && PlayerCarController.I != null && RingTrack.Active != null) && Time.realtimeSinceStartup - t0 < 90f) yield return null;
            if (!Room.Active || RingRace.I == null) { Log($"ИТОГ комната: заезд не начался — «{Room.Status}»"); yield break; }
            Log($"трасса загружена за {Time.realtimeSinceStartup - t0:0.0} с, место на старте {RingRace.GridSlot + 1}, режим {Modes.RingMode}, ждём остальных={Room.Holding}");
            if (Room.Holding) { yield return new WaitForSecondsRealtime(0.3f); yield return Shot("m3_wait"); }
            float th = Time.realtimeSinceStartup;
            while (Room.Holding && Time.realtimeSinceStartup - th < 40f) yield return null;
            Log($"ждали остальных {Time.realtimeSinceStartup - th:0.0} с");
            while (GameManager.I.State == GameState.Countdown) yield return null;
            var p = PlayerCarController.I;
            var rt = RingTrack.Active;
            var auto = GameInput.Auto ?? (GameInput.Auto = new GameInput.AutoInput());
            float lane = (RingRace.GridSlot - 1) * 4.5f;
            float r0 = Time.time, nextLog = 0f;
            bool shotA = false, shotB = false;
            int contacts = 0;
            float lastSpeed = 0f;
            while (Room.Active && GameManager.I.State != GameState.Results && Time.time - r0 < 330f)
            {
                float t = Time.time - r0;
                float drift = -p.SpeedMs * p.SpeedMs * rt.Curvature(p.Z) * PlayerCarController.CornerPush;
                bool go = t >= delay;
                auto.throttle = go ? 1f : 0f;
                auto.brake = go ? 0f : 1f;
                auto.steer = Mathf.Clamp(-(p.X - lane) * 0.22f - p.LateralVelocity * 0.06f - drift / 12f, -1f, 1f);
                auto.nitro = go && nitro && Mathf.Abs(rt.Curvature(p.Z + 20f)) < 1f / 900f && p.Nitro > 0.25f;
                if (lastSpeed - p.SpeedMs > 4f) contacts++;
                lastSpeed = p.SpeedMs;
                if (t >= nextLog)
                {
                    nextLog += 10f;
                    var sb = new StringBuilder();
                    float now = Time.realtimeSinceStartup;
                    foreach (var q in Room.I.Players)
                        if (q.Id != Room.I.MyId) sb.Append($" | {q.Nick}: путь {q.Z:0}, на экране {q.RZ:0}, x {q.RX:0.0}, пакет {(q.Heard > 0 ? now - q.Heard : -1f):0.00} с назад, финиш {q.FinishPlace}");
                    Log($"t={t:0} место {RingRace.I.Place}/{RingRace.I.Racers} круг {RingRace.I.LapsDone + 1} путь {p.Z:0} скорость {p.SpeedKmh:0}{sb}");
                }
                if (!shotA && t > 6f && t > delay) { shotA = true; yield return Shot("m4_race_a"); }
                if (!shotB && t > 45f) { shotB = true; yield return Shot("m5_race_b"); }
                yield return null;
            }
            auto.throttle = 0f;
            auto.nitro = false;
            auto.steer = 0f;
            auto.brake = 1f;
            var rr = RingRace.I;
            Log($"ИТОГ заезд: состояние {GameManager.I.State}, место {rr.Place}/{rr.Racers}, не доехал={rr.Dnf}, время {RingRace.Fmt(rr.FinishTime)}, монет +{rr.Coins}, резких торможений {contacts}");
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("m6_results");
            t0 = Time.realtimeSinceStartup;
            while (Room.Active && !Room.I.RaceOver && Time.realtimeSinceStartup - t0 < 45f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            Log($"ИТОГ таблица: гонка окончена={Room.Active && Room.I.RaceOver}, место {rr.Place}, монет +{rr.Coins}: {Standings()}");
            yield return Shot("m7_results_final");

            // назад в комнату (как ENTER на итогах)
            GameManager.I.ToMenu();
            t0 = Time.realtimeSinceStartup;
            while ((MenuUI.I == null || MenuUI.I.Current != MenuUI.Screen.Lobby || RingTrack.Active != null) && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            Log($"после итогов: экран {MenuUI.I?.Current}, в комнате={Room.Active}, в заезде={Room.Active && Room.I.InRace}: {Names()}");
            yield return Shot("m8_lobby_after");

            if (host)
            {
                t0 = Time.realtimeSinceStartup;
                while (Room.Active && !Room.I.AllInLobby && Time.realtimeSinceStartup - t0 < 60f) yield return null;
                Log($"все вернулись в комнату={Room.I.AllInLobby}: {Names()}");
                var mp = MusicPlayer.I;
                string before = mp.FileName;
                mp.Next();
                yield return new WaitForSecondsRealtime(6f);
                Log($"ИТОГ музыка хозяина: было «{before}», стало «{mp.FileName}», играет={mp.Playing}, позиция {mp.Position:0.0} с");
                yield return Shot("m9_lobby_music");
                yield return new WaitForSecondsRealtime(8f);
                Log($"музыка хозяина через 8 с: «{mp.FileName}», позиция {mp.Position:0.0} с");
                Room.Leave();
                yield return new WaitForSecondsRealtime(1.5f);
                Log($"ИТОГ закрыл комнату: в комнате={Room.Active}, экран {MenuUI.I.Current}, надпись «{Room.Status}»");
            }
            else
            {
                var mp = MusicPlayer.I;
                string seen = mp.FileName;
                t0 = Time.realtimeSinceStartup;
                float nextM = 0f;
                while (Room.Active && Time.realtimeSinceStartup - t0 < 120f)
                {
                    if (Time.realtimeSinceStartup - t0 >= nextM)
                    {
                        nextM += 3f;
                        Log($"музыка: у хозяина «{Room.I.HostTrack}», у меня «{mp.FileName}» {mp.Position:0.0} с, играет={mp.Playing}, следую={MusicPlayer.Synced}");
                    }
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(1f);
                Log($"ИТОГ гость: комната закрыта={!Room.Active}, надпись «{Room.Status}», экран {MenuUI.I.Current}");
                yield return Shot("m9_closed");
            }
        }

        static string Names()
        {
            if (!Room.Active) return "(не в комнате)";
            var sb = new StringBuilder();
            foreach (var q in Room.I.Players) sb.Append($"[{q.Id} {q.Nick} {q.Car} готов={q.Ready} в заезде={q.InRace}] ");
            return sb.ToString();
        }

        static string Standings()
        {
            if (!Room.Active) return "(не в комнате)";
            var sb = new StringBuilder();
            foreach (var q in Room.I.Players) sb.Append($"[{q.Nick}: место {q.FinishPlace}, время {RingRace.Fmt(q.FinishTime)}] ");
            return sb.ToString();
        }

        /// <summary>-ring / -cruise: автопилот проезжает кольцо (держится середины, нитро на прямых), снимки, круги, FPS.</summary>
        IEnumerator RingTest()
        {
            while (RingTrack.Active == null || RingRace.I == null || PlayerCarController.I == null) yield return null;
            var rt = RingTrack.Active;
            var p = PlayerCarController.I;
            var auto = GameInput.Auto;
            Log($"кольцо: длина {rt.Length:0} м, кусков {rt.ChunkCount}, мин. радиус {rt.MinRadius:0} м, мин. расстояние между участками {rt.MinGap:0} м, построено за {rt.BuildSeconds:0.00} с");
            Log($"старт: x={p.X:0.0} z={p.Z:0.0}, режим {Modes.RingMode}, состояние {GameManager.I.State}, текущий режим игры {Modes.Current}");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("r0_grid");
            while (GameManager.I.State == GameState.Countdown && GameManager.I.CountdownLeft > 0.35f) yield return null;
            if (GameManager.I.State == GameState.Countdown) yield return Shot("r0_lights");
            while (GameManager.I.State == GameState.Countdown) yield return null;
            yield return new WaitForSeconds(0.15f);
            yield return Shot("r0_go");
            bool race = RingRace.I.IsRace;
            int lapsSeen = 0;
            bool bannerShot = false, waveShot = false, bigShot = false;
            float t0 = Time.time, nextLog = 0f, nextShot = 2f, limit = race ? 300f : 45f;
            int shot = 1, frames = 0, scrapes = 0;
            float fpsTime = 0f, minFps = 999f, maxAbsX = 0f;
            bool wasEdge = false, cornerShot = false, cockpitShot = false;
            while (GameManager.I.State != GameState.Results && Time.time - t0 < limit)
            {
                float k = rt.Curvature(p.Z + 20f);
                float drift = -p.SpeedMs * p.SpeedMs * rt.Curvature(p.Z) * PlayerCarController.CornerPush;
                auto.throttle = 1f;
                auto.brake = 0f;
                auto.steer = Mathf.Clamp(-p.X * 0.22f - p.LateralVelocity * 0.06f - drift / 12f, -1f, 1f);
                auto.nitro = Mathf.Abs(k) < 1f / 900f && p.Nitro > 0.25f;
                float dt = Time.unscaledDeltaTime;
                if (Time.time - t0 > 1f)
                {
                    frames++;
                    fpsTime += dt;
                    if (dt > 0f) minFps = Mathf.Min(minFps, 1f / dt);
                }
                maxAbsX = Mathf.Max(maxAbsX, Mathf.Abs(p.X));
                bool edge = Mathf.Abs(p.X) > RoadConfig.SideBarrierX - 1.6f;
                if (edge && !wasEdge) scrapes++;
                wasEdge = edge;
                float t = Time.time - t0;
                if (t >= nextLog)
                {
                    nextLog += 5f;
                    Log($"t={t:0} скорость={p.SpeedKmh:0} x={p.X:0.0} путь={p.Z:0} круг={RingRace.I.LapsDone + 1} радиус={(Mathf.Abs(rt.Curvature(p.Z)) > 1e-5f ? 1f / Mathf.Abs(rt.Curvature(p.Z)) : 99999f):0} нитро={p.Nitro:0.00}");
                }
                if (!cornerShot && Mathf.Abs(rt.Curvature(p.Z)) > 1f / 350f && p.SpeedKmh > 150f)
                {
                    cornerShot = true;
                    yield return Shot("r_corner_chase");
                    CameraFollow.I.Set(CameraFollow.Mode.Cockpit);
                    yield return new WaitForSeconds(0.6f);
                    yield return Shot("r_corner_cockpit");
                    CameraFollow.I.Set((CameraFollow.Mode)SaveSystem.Data.camera);
                }
                if (!cockpitShot && t > 70f)
                {
                    cockpitShot = true;
                    CameraFollow.I.Set(CameraFollow.Mode.Far);
                    yield return new WaitForSeconds(0.6f);
                    yield return Shot("r_far");
                    CameraFollow.I.Set((CameraFollow.Mode)SaveSystem.Data.camera);
                }
                if (t >= nextShot)
                {
                    nextShot += race ? 14f : 10f;
                    yield return Shot($"r{shot++}");
                }
                if (race && RingRace.I.LapsDone != lapsSeen)
                {
                    lapsSeen = RingRace.I.LapsDone;
                    if (!bannerShot && lapsSeen >= 1)
                    {
                        bannerShot = true;
                        yield return new WaitForSecondsRealtime(0.7f);
                        yield return Shot("r_banner_lap");
                    }
                }
                if (race && RingRace.I.Finished && RingRace.I.FinishedAt > 0f)
                {
                    float since = Time.unscaledTime - RingRace.I.FinishedAt;
                    if (!waveShot && since > 0.25f) { waveShot = true; yield return Shot("r_finish_wave"); }
                    if (!bigShot && since > 1.1f) { bigShot = true; yield return Shot("r_finish_big"); }
                }
                yield return null;
            }
            // волна и «ФИНИШ» — первые 2 с после финиша (если не успели снять в цикле)
            while (race && RingRace.I.Finished && Time.unscaledTime - RingRace.I.FinishedAt < 1.3f)
            {
                float since = Time.unscaledTime - RingRace.I.FinishedAt;
                if (!waveShot && since > 0.25f) { waveShot = true; yield return Shot("r_finish_wave"); }
                if (!bigShot && since > 1.1f) { bigShot = true; yield return Shot("r_finish_big"); }
                yield return null;
            }
            auto.throttle = 0f;
            auto.nitro = false;
            auto.steer = 0f;
            var rr = RingRace.I;
            Log($"ИТОГ кольцо: состояние {GameManager.I.State}, кругов {rr.LapsDone}, время {RingRace.Fmt(rr.FinishTime)}, круги [{string.Join(", ", rr.LapTimes.ConvertAll(RingRace.Fmt))}], лучший {RingRace.Fmt(rr.BestLap)}, монет +{rr.Coins}, касаний отбойника {scrapes}, макс |x| {maxAbsX:0.0}, путь {p.Distance:0} м");
            Log($"FPS средний={(fpsTime > 0f ? frames / fpsTime : 0f):0} минимальный={minFps:0}");
            yield return new WaitForSecondsRealtime(race ? 3.6f : 1.5f);
            yield return Shot("r9_results");
            if (RingBots.I != null)
            {
                var sb = new StringBuilder();
                foreach (var q in RingBots.I.Players) sb.Append($"[{q.Nick}: место {RingRace.I.PlaceOf(q)}, финиш {q.FinishPlace}, время {RingRace.Fmt(q.FinishTime)}] ");
                Log($"ИТОГ боты: моё место {RingRace.I.Place}/{RingRace.I.Racers}, не доехал={RingRace.I.Dnf}: {sb}");
                float w0 = Time.realtimeSinceStartup;
                while (!RingBots.I.RaceOver && Time.realtimeSinceStartup - w0 < 40f) yield return null;
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("r9_results_final");
            }
            Log($"рекорды: круг {RingRace.Fmt(SaveSystem.Data.ringBestLap)}, время {RingRace.Fmt(SaveSystem.Data.ringBestTime)}, монет {SaveSystem.Data.credits}");
        }

        /// <summary>-music: окно выбора трека — TAB, поиск, ENTER, порядок, листание, ESC; в заезде TAB ставит паузу.</summary>
        /// <summary>-racemenu: меню → «Гонка с друзьями» → гонка → пауза, M → обратно; «Катаемся»; потом обычный заезд.</summary>
        IEnumerator RaceMenuTest()
        {
            GameInput.Auto = null;
            Application.runInBackground = true;
            foreach (var dev in new List<InputDevice>(InputSystem.devices))
                if (dev is Keyboard || dev is Mouse) InputSystem.DisableDevice(dev);
            InputSystem.AddDevice<Keyboard>().MakeCurrent();
            InputSystem.AddDevice<Mouse>().MakeCurrent();
            while (CarThumbs.Left > 0) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot("q0_main");
            MenuUI.I.Go(MenuUI.Screen.Race);
            yield return new WaitForSecondsRealtime(0.5f);
            Log($"экран: {MenuUI.I.Current}, комнаты доступны={Online.Ready}");
            yield return Shot("q1_race");
            yield return Press(Key.Enter);
            float w = 0f;
            while ((RingRace.I == null || GameManager.I == null || GameManager.I.State != GameState.Racing) && w < 20f) { w += Time.unscaledDeltaTime; yield return null; }
            Log($"ENTER на «ГОНКА»: кольцо={Modes.Ring}, вид={Modes.RingMode}, состояние {GameManager.I.State}, трафик включён={TrafficSpawner.I != null && TrafficSpawner.I.enabled}, дорога включена={RoadGenerator.I != null && RoadGenerator.I.enabled}");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(0.3f);
            Log($"ESC: состояние {GameManager.I.State}");
            yield return Shot("q2_pause");
            yield return Press(Key.M);
            w = 0f;
            while ((MenuUI.I == null || GameManager.I == null || GameManager.I.State != GameState.Title || RingTrack.Active != null) && w < 20f) { w += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSecondsRealtime(1.5f);
            Log($"M на паузе: состояние {GameManager.I.State}, экран {MenuUI.I.Current}, кольцо={Modes.Ring}");
            yield return Shot("q3_back");
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            w = 0f;
            while ((RingRace.I == null || GameManager.I == null || GameManager.I.State != GameState.Racing) && w < 20f) { w += Time.unscaledDeltaTime; yield return null; }
            Log($"↓ и ENTER: кольцо={Modes.Ring}, вид={Modes.RingMode}, состояние {GameManager.I.State}");
            GameInput.Auto = new GameInput.AutoInput { throttle = 1f };
            yield return new WaitForSeconds(6f);
            yield return Shot("q4_cruise");
            GameInput.Auto = null;
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Press(Key.M);
            w = 0f;
            while ((MenuUI.I == null || GameManager.I == null || GameManager.I.State != GameState.Title || RingTrack.Active != null) && w < 20f) { w += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSecondsRealtime(1f);
            Log($"из «Катаемся» в меню: экран {MenuUI.I.Current}, кольцо={Modes.Ring}");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(0.5f);
            Log($"ESC: экран {MenuUI.I.Current}");
            yield return Press(Key.Enter);
            w = 0f;
            while ((GameManager.I == null || GameManager.I.State != GameState.Racing) && w < 20f) { w += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSeconds(3f);
            Log($"обычный заезд: состояние {GameManager.I.State}, кольцо={Modes.Ring}, трасса-кольцо={(RingTrack.Active != null)}, трафик={TrafficSpawner.I != null && TrafficSpawner.I.enabled}, режим {Modes.Current}, карта {Modes.Map}");
            yield return Shot("q5_normal");
        }

        IEnumerator MusicTest()
        {
            GameInput.Auto = null;
            Application.runInBackground = true;
            foreach (var dev in new List<InputDevice>(InputSystem.devices))
                if (dev is Keyboard || dev is Mouse) InputSystem.DisableDevice(dev);
            InputSystem.AddDevice<Keyboard>().MakeCurrent();
            InputSystem.AddDevice<Mouse>().MakeCurrent();
            while (CarThumbs.Left > 0) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            var mp = MusicPlayer.I;
            bool shuffleWas = mp.Shuffle;
            Log($"музыка: треков {mp.Count}, играет «{mp.TitleOf(mp.Index)}», сохранён «{SaveSystem.Data.track}»");
            yield return Shot("m0_menu");
            yield return Press(Key.Tab);
            yield return new WaitForSecondsRealtime(0.3f);
            Log($"TAB в меню: окно открыто={MusicPicker.IsOpen}, в списке {MusicPicker.I.Shown}");
            yield return Shot("m1_list");
            foreach (char c in "morg") InputSystem.QueueTextEvent(Keyboard.current, c);
            yield return new WaitForSecondsRealtime(0.3f);
            Log($"поиск «{MusicPicker.I.Query}»: найдено {MusicPicker.I.Shown}");
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(2f);
            Log($"ENTER: играет «{mp.TitleOf(mp.Index)}» звук={mp.Playing} длина={mp.Length:0}с, сохранён «{SaveSystem.Data.track}»");
            yield return Shot("m2_search");
            for (int i = 0; i < 4; i++) yield return Press(Key.Backspace);
            Log($"стёр поиск: «{MusicPicker.I.Query}», в списке {MusicPicker.I.Shown}");
            yield return Press(Key.RightArrow);
            Log($"→: вперемешку={mp.Shuffle}");
            yield return Press(Key.LeftArrow);
            Log($"←: вперемешку={mp.Shuffle}");
            for (int i = 0; i < 25; i++) yield return Press(Key.DownArrow);
            yield return Shot("m3_scroll");
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(1.5f);
            Log($"25 раз вниз и ENTER: играет «{mp.TitleOf(mp.Index)}» (номер {mp.Index + 1}) звук={mp.Playing}");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(0.5f);
            Log($"ESC: окно открыто={MusicPicker.IsOpen}, экран {MenuUI.I.Current}, клавиатура занята={GameInput.UiLock}, состояние {GameManager.I.State}");

            GameManager.I.StartRace();
            while (GameManager.I.State != GameState.Racing) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            yield return Press(Key.Tab);
            yield return new WaitForSecondsRealtime(0.3f);
            Log($"TAB в заезде: состояние {GameManager.I.State}, окно открыто={MusicPicker.IsOpen}, время {Time.timeScale}");
            yield return Shot("m4_race");
            yield return Press(Key.Tab);
            yield return new WaitForSecondsRealtime(0.3f);
            Log($"TAB ещё раз: окно открыто={MusicPicker.IsOpen}, состояние {GameManager.I.State}");
            yield return Press(Key.Tab);
            yield return new WaitForSecondsRealtime(0.3f);
            Log($"TAB на паузе: окно открыто={MusicPicker.IsOpen}");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(0.3f);
            Log($"ESC закрыл окно: окно открыто={MusicPicker.IsOpen}, состояние {GameManager.I.State}");
            yield return Shot("m5_pause");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(0.5f);
            Log($"ESC ещё раз: состояние {GameManager.I.State}");
            string want = SaveSystem.Data.track;
            SaveSystem.Load();
            Log($"после перечитывания файла: сохранён «{SaveSystem.Data.track}» (ждали «{want}»), вперемешку={SaveSystem.Data.shuffle}");
            if (mp.Shuffle != shuffleWas) mp.Shuffle = shuffleWas;
        }

        /// <summary>-keys: настоящие нажатия клавиш в меню и в заезде.</summary>
        IEnumerator Keys()
        {
            var auto = GameInput.Auto;
            GameInput.Auto = null;
            Application.runInBackground = true; // чтобы чужие окна не мешали проверке
            // настоящие мышь и клавиатуру отключаем: нажимает только проверка
            foreach (var dev in new List<InputDevice>(InputSystem.devices))
                if (dev is Keyboard || dev is Mouse) InputSystem.DisableDevice(dev);
            InputSystem.AddDevice<Keyboard>().MakeCurrent();
            InputSystem.AddDevice<Mouse>().MakeCurrent();
            yield return Press(Key.T);
            foreach (char c in "Алекс_7") InputSystem.QueueTextEvent(Keyboard.current, c);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("k1_nick");
            yield return Press(Key.Enter);
            Log($"ник введён: «{SaveSystem.Data.nick}», состояние={GameManager.I.State} (должно быть Title)");
            for (int i = 0; i < 4; i++) { yield return Press(Key.S); Log("режим S: " + Modes.Name); }
            yield return Press(Key.D);
            Log("машина D: " + PlayerCarController.I.CarName);
            for (int i = 0; i < 3; i++) yield return Press(Key.Equals);
            Log("руль +++: " + SaveSystem.Data.steerSens);
            for (int i = 0; i < 2; i++) yield return Press(Key.Minus);
            Log("руль --: " + SaveSystem.Data.steerSens);
            SaveSystem.Data.credits = 7000;
            yield return Press(Key.K);
            Log($"K: экран {MenuUI.I.Current}");
            yield return Press(Key.Enter);
            yield return new WaitForSecondsRealtime(1.5f);
            Log($"кейс открывается={MenuUI.I.Opening}, монет {SaveSystem.Data.credits}, выпало {MenuUI.I.Won?.name}");
            yield return Press(Key.Space);
            yield return new WaitForSecondsRealtime(3.5f);
            Log($"пропуск пробелом: открывается={MenuUI.I.Opening}, машин {Garage.OwnedCount}");
            yield return Press(Key.Escape);
            yield return Press(Key.Escape);
            Log($"Esc, Esc: экран {MenuUI.I.Current}");
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Log($"вниз, Enter: экран {MenuUI.I.Current} (должно быть Garage)");
            yield return Press(Key.RightArrow);
            yield return Press(Key.RightArrow);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("k2_garage");
            yield return Press(Key.Escape);
            yield return Press(Key.V);
            Log("музыка V: выключена=" + SaveSystem.Data.musicOff);
            yield return Press(Key.V);
            var map = Modes.Map;
            yield return Press(Key.E);
            yield return new WaitForSecondsRealtime(3f);
            Log($"карта E: {map} -> {Modes.Map}");
            yield return Press(Key.Enter);
            yield return null;
            Log("старт Enter: состояние=" + GameManager.I.State + ", окно в фокусе=" + Application.isFocused);
            yield return new WaitForSecondsRealtime(4f);
            for (int i = 0; i < 4; i++) { yield return Press(Key.C); Log("камера C: " + CameraFollow.I.CurrentMode); }
            yield return Press(Key.Escape);
            Log("пауза Esc: состояние=" + GameManager.I.State);
            yield return Press(Key.LeftArrow);
            yield return Press(Key.LeftArrow);
            Log($"громкость музыки стрелками: {GameVolume.Get(0):0.00} (должно быть 0,30), у источника {MusicPlayer.I.GetComponent<AudioSource>().volume:0.00}");
            yield return Press(Key.DownArrow);
            for (int i = 0; i < 3; i++) yield return Press(Key.RightArrow);
            Log($"громкость звуков стрелками: {GameVolume.Get(1):0.00} (должно быть 0,80)");
            yield return Shot("k3_pause");
            var bar = FindFirstObjectByType<VolumePanel>().Bar(0);
            foreach (float f in new[] { 0.5f, 0.1f, -0.5f })
            {
                Vector2 at = bar.TransformPoint(new Vector3(bar.rect.width * f, 0f));
                yield return Click(at);
                Log($"мышь на {f + 0.5f:0.0} полосы: музыка {GameVolume.Get(0):0.00}");
            }
            yield return Press(Key.V);
            Log($"V после нуля: музыка {GameVolume.Get(0):0.00}");
            yield return Press(Key.M);
            yield return new WaitForSecondsRealtime(2.5f);
            Log("M из паузы: состояние=" + GameManager.I.State);
            GameInput.Auto = auto;
        }
#endif

        /// <summary>-menu: снимки всех экранов, трёх кейсов и замер FPS в гараже.</summary>
        IEnumerator Menu()
        {
            var m = MenuUI.I;
            var d = SaveSystem.Data;
            while (CarThumbs.Left > 0) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            d.credits = 1000000;
            m.Go(MenuUI.Screen.Garage);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("m1_garage");
            yield return GarageFps("гараж");
            foreach (string id in new[] { "NSX", "SedanBody" })
            {
                var c = Garage.Find(id);
                m.View(c);
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Shot("m2_locked_" + id);
                Garage.Buy(c);
                m.View(c);
                m.Paint(id == "NSX" ? 1 : 11);
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Shot("m3_paint_" + id);
                long before = d.credits;
                Log($"покраска {id}: {m.UsePaint(id == "NSX" ? 1 : 11)}, списано {before - d.credits}, стоит {Garage.PaintName(c, Garage.PaintOf(c))}");
            }
            Showroom.I.SetInside(true);
            m.Rebuild();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("m4_cabin");
            Showroom.I.SetInside(false);
            m.Go(MenuUI.Screen.Shop);
            while (CarThumbs.Left > 0) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("m5_shop");
            m.AskBuy(Garage.Find("AE86"));
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("m6_ask");
            Rarity[] want = { Rarity.Common, Rarity.Epic, Rarity.Legendary };
            for (int i = 0; i < 3; i++)
            {
                m.Go(MenuUI.Screen.Main);
                m.Go(MenuUI.Screen.Crates);
                m.Press("crate" + i);
                yield return new WaitForSecondsRealtime(1f);
                yield return Shot($"c{i}_closed");
                Garage.TestRarity = want[i];
                float t0 = Time.realtimeSinceStartup;
                m.OpenCrate(i);
                yield return new WaitForSecondsRealtime(0.55f);
                yield return Shot($"c{i}_drop");
                yield return new WaitForSecondsRealtime(1.8f);
                yield return Shot($"c{i}_spin");
                while (Time.realtimeSinceStartup - t0 < 5.05f) yield return null;
                yield return Shot($"c{i}_glow");
                yield return new WaitForSecondsRealtime(0.35f);
                yield return Shot($"c{i}_fall");
                while (m.Opening) yield return null;
                Log($"кейс {i}: весь показ {Time.realtimeSinceStartup - t0:0.0} с, выпало {m.Won.name}");
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shot($"c{i}_won");
                Garage.TestRarity = null;
            }
            m.Go(MenuUI.Screen.Main);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("m7_main");
        }

        IEnumerator GarageFps(string what)
        {
            int n = 0;
            float t = 0f, worst = 0f;
            while (t < 4f)
            {
                yield return null;
                n++;
                t += Time.unscaledDeltaTime;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            }
            Log($"FPS {what}: {n / t:0}, самый долгий кадр {worst * 1000f:0} мс");
        }

        /// <summary>-econ: 10 000 кейсов каждого вида, гарантия, возврат, покупки без монет.</summary>
        void Econ()
        {
            var d = SaveSystem.Data;
            string keep = JsonUtility.ToJson(d);
            SaveSystem.Mute = true;
            for (int c = 0; c < 3; c++)
            {
                var got = new int[4];
                for (int i = 0; i < 10000; i++) got[(int)Garage.Roll(c, Random.value, false)]++;
                float worst = 0f;
                string s = "";
                for (int r = 0; r < 4; r++)
                {
                    worst = Mathf.Max(worst, Mathf.Abs(got[r] / 10000f - Garage.Crates[c].odds[r]));
                    s += $" {got[r] / 100f:0.0}% (в таблице {Garage.Crates[c].odds[r] * 100f:0})";
                }
                Log($"ИТОГ шансы «{Garage.Crates[c].name}», 10 000 кейсов:{s}; наибольшая разница {worst * 100f:0.00} % — {(worst <= 0.01f ? "ОК" : "ПЛОХО")}");

                // настоящие открытия: списание, гарантия, повтор
                int dry = 0, maxDry = 0, badMoney = 0, badRefund = 0, repeats = 0, badGuard = 0;
                for (int i = 0; i < 10000; i++)
                {
                    if (i % 60 == 0) { d.owned.Clear(); d.setBonus.Clear(); }
                    int price = Garage.Crates[c].price;
                    d.credits = price;
                    int own = Garage.OwnedCount;
                    bool guard = d.pity >= Garage.PityLimit;
                    int bonus = d.setBonus.Count;
                    var w = Garage.OpenCrate(c, out long refund);
                    if (guard && w.rarity < Rarity.Epic) badGuard++;
                    dry = w.rarity >= Rarity.Epic ? 0 : dry + 1;
                    maxDry = Mathf.Max(maxDry, dry);
                    bool rep = Garage.OwnedCount == own;
                    if (rep) repeats++;
                    if (refund != (rep ? (long)(price * 0.4f) : 0)) badRefund++;
                    if (d.credits != refund + (d.setBonus.Count - bonus) * Garage.SetBonusCoins) badMoney++;
                }
                Log($"ИТОГ открытия «{Garage.Crates[c].name}»: без эпической подряд не больше {maxDry}, гарантия не сработала {badGuard}, повторов {repeats}, ошибок возврата {badRefund}, ошибок в монетах {badMoney}");
            }
            d.credits = 4999;
            d.owned.Clear();
            bool opened = Garage.OpenCrate(0, out _) != null, bought = Garage.Buy(Garage.Find("NSX")), painted = Garage.UsePaint(Garage.All[0], 4) && d.credits < 0;
            Log($"ИТОГ без монет: кейс открылся={opened}, машина куплена={bought}, минус на счету={painted || d.credits < 0}, монет {d.credits}");
            d.credits = 0;
            Log($"ИТОГ с нулём: покраска={Garage.UsePaint(Garage.All[0], 2)}, монет {d.credits}");
            JsonUtility.FromJsonOverwrite(keep, d);
            SaveSystem.Mute = false;
        }

        /// <summary>-feel: замер руля (тап, удержание, перекладка) и торможения до нуля.</summary>
        IEnumerator Feel()
        {
            var p = PlayerCarController.I;
            while (GameManager.I.State != GameState.Racing || p.SpeedKmh < 150f) yield return null;
            _forceSteer = 0f;
            yield return new WaitForSeconds(0.6f);
            foreach (float hold in new[] { 0.08f, 0.15f, 0.3f })
            {
                float x0 = p.X, side = p.X > RoadConfig.SideBarrierX / 2f ? -1f : 1f;
                _forceSteer = side;
                yield return new WaitForSeconds(hold);
                _forceSteer = 0f;
                yield return new WaitForSeconds(0.6f);
                Log($"руль: нажатие {hold:0.00} с -> сдвиг {Mathf.Abs(p.X - x0):0.00} м (полоса {RoadConfig.LaneX(1) - RoadConfig.LaneX(0):0.0} м), скорость {p.SpeedKmh:0}");
            }
            {
                float side = p.X > RoadConfig.SideBarrierX / 2f ? -1f : 1f, x0 = p.X, t0 = Time.time;
                _forceSteer = side;
                while (Mathf.Abs(p.X - x0) < RoadConfig.LaneX(1) - RoadConfig.LaneX(0) && Time.time - t0 < 2f) yield return null;
                Log($"руль: смена полосы удержанием за {Time.time - t0:0.00} с");
                yield return Shot("f_turn");
                _forceSteer = -side;
                t0 = Time.time;
                while (p.LateralVelocity * side > 0f && Time.time - t0 < 2f) yield return null;
                Log($"руль: перекладка — машина пошла обратно через {Time.time - t0:0.00} с");
                yield return new WaitForSeconds(0.2f);
            }
            _forceSteer = 9f;
            float v0 = p.SpeedKmh, b0 = Time.time, z0 = (float)p.Distance;
            _braking = true;
            while (p.SpeedKmh > 0.5f && Time.time - b0 < 15f) yield return null;
            Log($"тормоз: {v0:0} -> {p.SpeedKmh:0.0} км/ч за {Time.time - b0:0.0} с, {p.Distance - z0:0} м");
            yield return new WaitForSeconds(1f);
            Log($"стоим: {p.SpeedKmh:0.0} км/ч, состояние={GameManager.I.State}");
            _braking = false;
        }

        /// <summary>-dash: стрелки на 30, 120 и 280 км/ч, поворот в обе стороны, взгляд назад, зеркала выкл.</summary>
        IEnumerator Dash()
        {
            var p = PlayerCarController.I;
            while (GameManager.I.State != GameState.Racing) yield return null;
            foreach (float v in new[] { 30f, 120f, 280f, 340f })
            {
                float t0 = Time.time;
                while (p.SpeedKmh < v && Time.time - t0 < 45f) yield return null;
                yield return Shot("d_" + v);
                var g = p.Cockpit != null ? p.Cockpit.Gauges : null;
                if (g != null) Log($"приборка: настоящая {p.SpeedKmh:0.0}, стрелка {g.ShownKmh:0.0} км/ч, обороты {p.Rpm:0.0}, передача {p.Gear}");
                if (v == 120f)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        _forceSteer = p.X > RoadConfig.SideBarrierX / 2f ? -1f : 1f;
                        if (s > 0f) _forceSteer = -_forceSteer;
                        yield return new WaitForSeconds(0.3f);
                        yield return Shot(_forceSteer < 0f ? "d_left" : "d_right");
                        _forceSteer = 9f;
                        yield return new WaitForSeconds(0.8f);
                    }
            }
            GameInput.Auto.lookBack = true;
            yield return new WaitForSeconds(0.2f);
            yield return Shot("d_back");
            GameInput.Auto.lookBack = false;
            yield return new WaitForSeconds(0.3f);
        }

        void Log(string s)
        {
            _log.AppendLine($"[{Time.realtimeSinceStartup:0.0}s] {s}");
            File.WriteAllText(Path.Combine(_dir, "report.txt"), _log.ToString());
        }

        IEnumerator Shot(string name)
        {
            _shooting = true;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            Log("скриншот " + name);
            yield return null;
            yield return null;
            _shooting = false;
        }

        IEnumerator Run()
        {
            Log($"старт, экран {Screen.width}x{Screen.height}, видеокарта {SystemInfo.graphicsDeviceName}");
            if (Modes.Ring)
            {
                yield return RingTest();
                Application.Quit();
                yield break;
            }
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot("1_menu");
#if ENABLE_INPUT_SYSTEM
            if (Has("-mphost") || Has("-mpjoin"))
            {
                yield return RoomTest();
                yield return new WaitForSecondsRealtime(1f);
                Application.Quit();
                yield break;
            }
            if (Has("-account") || Has("-accountauto"))
            {
                if (Has("-account")) yield return AccountTest();
                else yield return AccountAutoTest();
                Application.Quit();
                yield break;
            }
#endif
            var mp = MusicPlayer.I;
            Log($"музыка: треков={mp.Count} играет={mp.Playing} длина={mp.Length:0}с «{mp.Now}»");
            if (mp.Count > 1)
            {
                mp.Next();
                yield return new WaitForSecondsRealtime(1.5f);
                Log($"следующий трек: играет={mp.Playing} длина={mp.Length:0}с «{mp.Now}»");
            }
            string nick = Arg("-nick", "");
            if (nick != "")
            {
                HUDController.I.Login(nick);
                Log($"ник: {SaveSystem.Data.nick}, монет {SaveSystem.Data.credits}, машин {Garage.OwnedCount}");
            }
            if (Has("-econ")) Econ();
            if (Has("-savecheck"))
            {
                var sd = SaveSystem.Data;
                Log($"ИТОГ сохранение: ник «{sd.nick}», монет {sd.credits}, рекорд {sd.bestScore}, заездов {sd.runs}, машины [{string.Join(", ", sd.owned)}], кейсов {sd.crates}, выбрана {Garage.Current.name}");
            }
            if (Has("-killopen"))
            {
                // «выключили свет» посреди открытия: процесс убивается сразу, без сохранения на выходе
                SaveSystem.Data.credits = 50000;
                SaveSystem.Save();
                MenuUI.I.Go(MenuUI.Screen.Crates);
                MenuUI.I.OpenCrate(1);
                Log($"ИТОГ до обрыва: выпало {MenuUI.I.Won.Id}, монет {SaveSystem.Data.credits}, кейсов {SaveSystem.Data.crates}");
                yield return new WaitForSecondsRealtime(1.5f);
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }
            if (Has("-menu"))
            {
                yield return Menu();
                Application.Quit();
                yield break;
            }
            string tour = Arg("-tour", "");
            if (tour != "")
            {
                // пробный заезд на одной машине: три вида и возврат в гараж
                foreach (string id in tour.Split(','))
                {
                    SaveSystem.Data.camera = 0;
                    var tc = Garage.Find(id);
                    if (SaveSystem.Data.ownedPaints.Count == 0 && tc.sport) SaveSystem.Data.paints.Add(id + ":" + (1 + id.Length % 4));
                    GameManager.I.StartTestDrive(tc);
                    yield return null;
                    yield return null;
                    while (GameManager.I.State != GameState.Racing) yield return null;
                    yield return new WaitForSecondsRealtime(4f);
                    yield return Shot("t_" + id + "_out");
                    CameraFollow.I.Set(CameraFollow.Mode.Cockpit);
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return Shot("t_" + id + "_in");
                    CameraFollow.I.Set(CameraFollow.Mode.Chase);
                    if (Has("-fulltour"))
                    {
                        while (GameManager.I.State == GameState.Racing && Modes.TestDrive) yield return null;
                        yield return new WaitForSecondsRealtime(1.5f);
                        Log($"ИТОГ пробный заезд кончился: состояние {GameManager.I.State}, экран {MenuUI.I.Current}, монет {SaveSystem.Data.credits}");
                        yield return Shot("t_" + id + "_back");
                    }
                }
                Application.Quit();
                yield break;
            }

#if ENABLE_INPUT_SYSTEM
            if (Has("-racemenu"))
            {
                yield return RaceMenuTest();
                Application.Quit();
                yield break;
            }
            if (Has("-music"))
            {
                yield return MusicTest();
                Application.Quit();
                yield break;
            }
            if (Has("-promo"))
            {
                yield return PromoTest(Arg("-promo", ""));
                Application.Quit();
                yield break;
            }
            if (Has("-keys"))
            {
                yield return Keys();
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit();
                yield break;
            }
#endif
            GameManager.I.StartRace();
            if (Has("-feel")) StartCoroutine(Feel());
            if (Has("-dash")) StartCoroutine(Dash());
            if (Has("-nitro")) StartCoroutine(NitroTest());
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("2_countdown");

            float[] at = { 6f, 13f, 21f, 30f, 40f };
            int next = 0;
            float startReal = Time.realtimeSinceStartup;
            while (true)
            {
                var gm = GameManager.I;
                if (gm.State == GameState.Racing && next < at.Length && gm.RaceTime >= at[next])
                {
                    var sc = ScoreManager.I;
                    var p = PlayerCarController.I;
                    Log($"t={gm.RaceTime:0.0} скорость={p.SpeedKmh:0} очки={sc.Score:0} ×{sc.Multiplier} nearMiss={sc.NearMisses} касаний={p.GetComponent<NearMissDetector>().Touches} x={p.X:0.0} бомба={BombTimer.I.TimeLeft:0.0} район={RoadGenerator.I.CurrentZoneName} машин={TrafficSpawner.I.Active.Count}");
                    yield return Shot($"3_race_{next + 1}");
                    next++;
                }
                if (gm.State == GameState.Crashed) break;
                if (next >= at.Length) break;
                if (Time.realtimeSinceStartup - startReal > 70f) break;
                yield return null;
            }

            var g = GameManager.I;
            if (g.State == GameState.Crashed)
            {
                Log($"авария на t={g.RaceTime:0.0}");
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("4_crash");
                while (g.State != GameState.Results) yield return null;
                yield return new WaitForSecondsRealtime(2f);
                yield return Shot("5_results");
            }

            var s = ScoreManager.I;
            var pl = PlayerCarController.I;
            Log($"ИТОГ: режим={Modes.Name} карта={Modes.MapName} состояние={g.State} касаний={pl.GetComponent<NearMissDetector>().Touches} очки={s.Score:0} nearMiss={s.NearMisses} обгонов={s.Overtakes} макс.скорость={pl.MaxReachedKmh:0} дистанция={pl.Distance:0} м");
            if (Modes.OncomingRoad) Log($"на встречной: {_wrongTime:0.0} с, очков там {_wrongScore:0}");
            Log($"FPS средний={(_fpsTime > 0 ? _frames / _fpsTime : 0):0} минимальный={_minFps:0}");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        void Update()
        {
            var gm = GameManager.I;
            var p = PlayerCarController.I;
            var traffic = TrafficSpawner.I;
            if (gm == null || p == null || traffic == null) return;
            if (Modes.Ring) return; // на кольце рулит RingTest

            if (gm.State == GameState.Racing && gm.RaceTime > 1f)
            {
                _frames++;
                _fpsTime += Time.unscaledDeltaTime;
                if (_shooting) _sinceShot = 0f; else _sinceShot += Time.unscaledDeltaTime;
                // сохранение скриншота само тормозит игру — эти кадры в минимум не идут
                if (Time.unscaledDeltaTime > 0 && _sinceShot > 0.4f) _minFps = Mathf.Min(_minFps, 1f / Time.unscaledDeltaTime);
                int built = RoadGenerator.I.ChunksBuilt;
                int gcNow = System.GC.CollectionCount(0);
                if (Time.unscaledDeltaTime > 0.022f && _sinceShot > 0.4f)
                    Log($"  рывок {Time.unscaledDeltaTime * 1000f:0} мс, t={gm.RaceTime:0.0}, район={RoadGenerator.I.CurrentZoneName}, кусков +{built - _lastBuilt}, сборок мусора +{gcNow - _lastGc}, окно в фокусе={Application.isFocused}");
                _lastGc = gcNow;
                // кто задержал кадр: процессор, поток рисования, видеокарта или ожидание показа
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, _ft) > 0 && _ft[0].frameStartTimestamp != _ftLast)
                {
                    _ftLast = _ft[0].frameStartTimestamp;
                    if (_ft[0].cpuFrameTime > 22.0 && _sinceShot > 0.5f)
                        Log($"  замер {++_hitches}: кадр {_ft[0].cpuFrameTime:0} | главный поток {_ft[0].cpuMainThreadFrameTime:0} | ожидание показа {_ft[0].cpuMainThreadPresentWaitTime:0} | поток рисования {_ft[0].cpuRenderThreadFrameTime:0} | видеокарта {_ft[0].gpuFrameTime:0} мс");
                }
                _lastBuilt = built;
            }

            if (gm.State == GameState.Racing && ScoreManager.OnWrongSide)
            {
                if (_wrongTime < 1.5f && _wrongTime + Time.deltaTime >= 1.5f) StartCoroutine(Shot("w_wrong_side"));
                _wrongTime += Time.deltaTime;
                _wrongScore += ScoreManager.I.Score - _prevScore;
            }
            _prevScore = ScoreManager.I.Score;
            if (GameInput.Auto == null) return;

            // автопилот: едем в полосе, где дальше всего свободно; иногда прижимаемся к соседям (near miss)
            var auto = GameInput.Auto;
            auto.throttle = 1f;
            // встречка: через 8 секунд заезда едем по чужой стороне
            if (Modes.OncomingRoad && gm.RaceTime > 4f && (p.X < 1f || !traffic.Oncoming.Exists(c => c.z > p.Z - 5f && c.z < p.Z + 150f && c.x > -5f)))
            {
                float far = -1f;
                int pick = _wrongLane;
                for (int l = 0; l < RoadConfig.LaneCount; l++)
                {
                    float d = 400f;
                    foreach (var c in traffic.Oncoming)
                        if (c.lane == l && c.z > p.Z - 6f) d = Mathf.Min(d, c.z - p.Z);
                    if (Mathf.Abs(l - _wrongLane) > 1) continue; // только в соседнюю полосу
                    if (l != _wrongLane) d -= 45f;
                    if (d > far) { far = d; pick = l; }
                }
                _wrongLane = pick;
                auto.steer = Mathf.Clamp((RoadConfig.OncomingLaneX(_wrongLane) - p.X) * 0.9f, -1f, 1f);
                auto.brake = 0f;
                auto.nitro = false;
                return;
            }
            auto.nitro = _forceNitro >= 0 ? _forceNitro == 1 : p.Nitro > 0.6f || p.NitroActive && p.Nitro > 0.1f;

            float best = -1f;
            int bestLane = _targetLane;
            float[] free = new float[RoadConfig.LaneCount];
            for (int l = 0; l < RoadConfig.LaneCount; l++)
            {
                float d = 400f;
                foreach (var c in traffic.Active)
                {
                    if (!c.Occupies(l)) continue;
                    float gap = (c.z - c.Size.length / 2f) - (p.Z + p.Size.length / 2f);
                    if (gap > -2f) d = Mathf.Min(d, Mathf.Max(0f, gap));
                }
                free[l] = d;
                // соседние полосы ближе — им бонус, чтобы не метаться через всю дорогу
                float score = d - Mathf.Abs(l - _targetLane) * 12f;
                if (score > best) { best = score; bestLane = l; }
            }
            if (free[bestLane] > free[_targetLane] + 25f || free[_targetLane] < 35f) _targetLane = bestLane;

            _wobble += Time.deltaTime;
            float targetX = RoadConfig.LaneX(_targetLane) + Mathf.Sin(_wobble * 1.3f) * 0.3f;
            // если в соседней полосе рядом машина — прижимаемся к ней (проверка near miss)
            foreach (var c in traffic.Active)
            {
                float dz = c.z - p.Z;
                if (dz < -3f || dz > 12f || c.laneChange != TrafficCar.LaneChange.None) continue;
                if (Mathf.Abs(c.lane - _targetLane) != 1) continue;
                targetX += Mathf.Sign(c.x - RoadConfig.LaneX(_targetLane)) * 0.85f;
                break;
            }
            auto.steer = Mathf.Clamp((targetX - p.X) * 0.9f, -1f, 1f);
            auto.brake = free[_targetLane] < 12f && p.SpeedKmh > 120f ? 1f : 0f;
            if (_forceSteer < 5f) { auto.steer = _forceSteer; auto.brake = 0f; auto.nitro = false; }
            if (_braking) { auto.brake = 1f; auto.throttle = 0f; auto.nitro = false; }
            if (_ram) // проверка ударов: держимся одной полосы и не тормозим
            {
                auto.steer = Mathf.Clamp((RoadConfig.LaneX(1) - p.X) * 0.9f, -1f, 1f);
                auto.brake = 0f;
            }
            if (auto.brake > 0f) auto.throttle = 0f;
        }
    }
}
