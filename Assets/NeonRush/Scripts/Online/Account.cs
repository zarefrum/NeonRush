using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Unity.Services.Apis;
using Unity.Services.Apis.CloudSave;
using Unity.Services.Apis.PlayerAuthentication;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Аккаунт: вход по логину и паролю (Unity Player Authentication) и прогресс в облаке (Cloud Save).
    /// Пароль нигде не хранится. На диске лежит только «билет сессии», чтобы в следующий раз войти без пароля.
    ///
    /// Как сверяется прогресс (ключ «save» в облаке):
    ///  • в облаке пусто — текущий профиль привязывается к аккаунту и уходит в облако;
    ///  • профиль уже привязан к этому аккаунту и облако с тех пор не менялось — облако догоняет этот ПК;
    ///  • иначе (играли на другом ПК или профиль не привязан) — берём облако, а файл, который перезапишется,
    ///    сначала копируется в папку backups.
    /// </summary>
    public static class Account
    {
        public enum State { Off, Busy, In }

        public static State Now { get; private set; } = State.Off;
        public static bool SignedIn => Now == State.In;
        public static string UserId { get; private set; } = "";
        public static string Username { get; private set; } = "";
        /// <summary>Последнее сообщение для окна аккаунта (ошибка или что происходит).</summary>
        public static string Message { get; private set; } = "";
        public static bool MessageBad { get; private set; }
        /// <summary>Строка про облако: когда сохранено, или что не так.</summary>
        public static string CloudNote { get; private set; } = "";
        public static event Action Changed;

        const string SaveKey = "save";
        const float UploadEvery = 30f;

        static bool _cloudOk, _uploading, _refreshing, _quitAsked, _quitReady;
        static int _uploadedVersion = -1;
        static float _nextUpload, _tokenUntil, _retrySessionAt = -1f, _quitAt;
        static Runner _runner;

        static bool Test => Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") >= 0;
        /// <summary>В автотестах сеть включается только ключом -online (обычные тесты облако не трогают).</summary>
        public static bool Allowed => Online.Configured && (!Test || Array.IndexOf(Environment.GetCommandLineArgs(), "-online") >= 0);
        static string SessionPath => Path.Combine(SaveSystem.Dir, "account_session.json");
        static string Project => OnlineConfig.ProjectId;
        static string Env => OnlineConfig.Environment;

        [Serializable]
        class Session { public string user = "", token = ""; public bool guest; }

        /// <summary>Гость без логина и облака — только для автотестов комнат (-mpanon).</summary>
        public static bool Guest { get; private set; }

        public static async void SignInGuest()
        {
            if (Now == State.Busy || SignedIn || !Allowed) return;
            var s = ReadSession();
            if (s != null && s.guest)
            {
                await SignInWithSession(s, true);
                if (SignedIn) return;
            }
            Say(State.Busy, "Вхожу гостем…", false);
            try
            {
                var r = await Online.Client.SignUpAnonymously(Project, Env);
                if (!r.IsSuccessful || r.Data == null) { Say(State.Off, AuthError(r, false), true); return; }
                Guest = true;
                UserId = r.Data.UserId ?? "";
                Username = "гость_" + (UserId.Length >= 4 ? UserId.Substring(0, 4) : UserId);
                _tokenUntil = Time.realtimeSinceStartup + Mathf.Max(120, r.Data.ExpiresIn) * 0.8f;
                WriteSession(Username, r.Data.SessionToken, true);
                Say(State.In, "Вошёл гостем.", false);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: гость: " + e);
                Say(State.Off, "Не получилось войти гостем.", true);
            }
        }

        /// <summary>Есть несохранённые в облако изменения.</summary>
        public static bool Dirty => SignedIn && _cloudOk && SaveSystem.Data.account == UserId && SaveSystem.Version != _uploadedVersion;

        // ------------------------------------------------------------------ запуск

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_runner != null || !Allowed) return;
            var go = new GameObject("Account");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
            Application.wantsToQuit += WantsToQuit;
            var s = ReadSession();
            if (s != null) _ = SignInWithSession(s, true);
        }

        class Runner : MonoBehaviour
        {
            GameState _lastState;

            void Update()
            {
                float now = Time.realtimeSinceStartup;
                if (_quitAsked && !_quitReady && (!_uploading || now > _quitAt))
                {
                    _quitReady = true;
                    Application.Quit();
                    return;
                }
                if (Now == State.Off && _retrySessionAt > 0f && now > _retrySessionAt)
                {
                    _retrySessionAt = -1f;
                    var s = ReadSession();
                    if (s != null) _ = SignInWithSession(s, true);
                }
                // после заезда прогресс уходит в облако сразу, не дожидаясь 30 с
                var st = GameManager.I != null ? GameManager.I.State : GameState.Title;
                if (st == GameState.Results && _lastState != GameState.Results) UploadSoon();
                _lastState = st;
                if (!SignedIn) return;
                if (!_refreshing && now > _tokenUntil) _ = Refresh();
                if (Dirty && !_uploading && !_refreshing && now >= _nextUpload) _ = Upload();
            }
        }

        /// <summary>Попросить выгрузить прогресс поскорее (после заезда).</summary>
        public static void UploadSoon() { _nextUpload = 0f; }

        static bool WantsToQuit()
        {
            if (_quitReady || !Dirty) return true;
            // выходим через пару секунд: сначала прогресс в облако (не дольше 4 с)
            if (!_quitAsked)
            {
                _quitAsked = true;
                _quitAt = Time.realtimeSinceStartup + 4f;
                if (!_uploading) _ = Upload();
            }
            return false;
        }

        // ------------------------------------------------------------------ вход и выход

        /// <summary>Логин: 3–20 символов — латинские буквы, цифры и . - @ _</summary>
        public static string CheckLogin(string u)
        {
            if (u.Length < 3) return "Логин — от 3 символов.";
            if (u.Length > 20) return "Логин — не длиннее 20 символов.";
            foreach (char c in u)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '.' || c == '-' || c == '@' || c == '_'))
                    return "В логине можно только латинские буквы, цифры и . - @ _";
            return null;
        }

        /// <summary>Что из правил пароля выполнено: длина, строчная, заглавная, цифра, символ.</summary>
        public static bool[] PasswordRules(string p)
        {
            var r = new bool[5];
            r[0] = p.Length >= 8 && p.Length <= 30;
            foreach (char c in p)
            {
                if (c >= 'a' && c <= 'z') r[1] = true;
                else if (c >= 'A' && c <= 'Z') r[2] = true;
                else if (c >= '0' && c <= '9') r[3] = true;
                else if (c > ' ' && c < 127) r[4] = true;
            }
            return r;
        }

        public static string CheckPassword(string p)
        {
            var r = PasswordRules(p);
            if (!r[0]) return p.Length > 30 ? "Пароль — не длиннее 30 символов." : "Пароль — от 8 символов.";
            if (!r[1] || !r[2]) return "В пароле нужны и маленькие, и БОЛЬШИЕ латинские буквы.";
            if (!r[3]) return "В пароле нужна хотя бы одна цифра.";
            if (!r[4]) return "В пароле нужен хотя бы один символ, например ! ? # _ -";
            return null;
        }

        /// <summary>Вход (create = false) или регистрация (create = true).</summary>
        public static async void SignIn(string user, string pass, bool create)
        {
            if (Now == State.Busy || !Allowed) return;
            user = (user ?? "").Trim();
            string bad = CheckLogin(user) ?? (create ? CheckPassword(pass ?? "") : string.IsNullOrEmpty(pass) ? "Введи пароль." : null);
            if (bad != null) { Say(Now, bad, true); return; }
            Say(State.Busy, create ? "Создаю аккаунт…" : "Вхожу…", false);
            try
            {
                var req = new UsernamePasswordRequest(user, pass);
                var r = create
                    ? await Online.Client.SignUpWithUsernamePassword(Project, req, Env)
                    : await Online.Client.SignInWithUsernamePassword(Project, req, Env);
                if (!r.IsSuccessful || r.Data == null)
                {
                    Debug.Log($"Neon Rush: аккаунт: {(create ? "регистрация" : "вход")} не прошли: {r.StatusCode} {r.ErrorType} {r.Content}");
                    Say(State.Off, AuthError(r, create), true);
                    return;
                }
                await AfterAuth(r.Data, user, create ? "Аккаунт создан!" : "Ты вошёл!");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: аккаунт: " + e);
                Say(State.Off, "Что-то пошло не так. Попробуй ещё раз.", true);
            }
        }

        static async Task SignInWithSession(Session s, bool quiet)
        {
            if (Now == State.Busy) return;
            Say(State.Busy, "Вхожу в аккаунт " + s.user + "…", false);
            try
            {
                var r = await Online.Client.SignInWithSessionToken(Project, new SignInWithSessionTokenRequest(null, s.token), Env);
                if (!r.IsSuccessful || r.Data == null)
                {
                    Debug.Log($"Neon Rush: аккаунт: вход по сессии не прошёл: {r.StatusCode} {r.ErrorType}");
                    if (r.ErrorType == ApiErrorType.Network)
                    {
                        _retrySessionAt = Time.realtimeSinceStartup + 60f; // нет интернета — попробуем позже сами
                        Say(State.Off, "Нет связи с сервером — играем без сети. Войду сам, когда интернет появится.", true);
                    }
                    else Say(State.Off, "Вход устарел — войди ещё раз по логину и паролю.", true);
                    return;
                }
                await AfterAuth(r.Data, s.user, quiet ? "" : "Ты вошёл!");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: аккаунт: " + e);
                Say(State.Off, "Не получилось войти автоматически.", true);
            }
        }

        static async Task AfterAuth(AuthenticationResponse a, string userHint, string hello)
        {
            UserId = a.UserId ?? a.User?.Id ?? "";
            Username = !string.IsNullOrEmpty(a.User?.Username) ? a.User.Username : userHint;
            _tokenUntil = Time.realtimeSinceStartup + Mathf.Max(120, a.ExpiresIn) * 0.8f;
            _retrySessionAt = -1f;
            var old = ReadSession();
            Guest = old != null && old.guest && old.token != "" && userHint == old.user;
            WriteSession(Username, a.SessionToken, Guest);
            if (!Guest)
            {
                Say(State.Busy, "Загружаю прогресс из облака…", false);
                await Sync();
            }
            Say(State.In, hello, false);
        }

        /// <summary>Выход: сначала догружаем прогресс в облако, потом забываем вход. Прогресс на ПК остаётся.</summary>
        public static async void SignOut()
        {
            if (!SignedIn) return;
            if (Dirty)
            {
                Say(State.Busy, "Сохраняю прогресс в облако…", false);
                await Upload();
            }
            Online.Client.ClearCredentials();
            WriteSession("", "");
            Guest = false;
            UserId = "";
            Username = "";
            _cloudOk = false;
            CloudNote = "";
            Say(State.Off, "Ты вышел из аккаунта. Прогресс остался и на этом ПК.", false);
        }

        static async Task Refresh()
        {
            _refreshing = true;
            try
            {
                var s = ReadSession();
                if (s == null) { _tokenUntil = Time.realtimeSinceStartup + 60f; return; }
                var r = await Online.Client.SignInWithSessionToken(Project, new SignInWithSessionTokenRequest(null, s.token), Env);
                if (r.IsSuccessful && r.Data != null)
                {
                    _tokenUntil = Time.realtimeSinceStartup + Mathf.Max(120, r.Data.ExpiresIn) * 0.8f;
                    WriteSession(Username, r.Data.SessionToken, Guest);
                }
                else _tokenUntil = Time.realtimeSinceStartup + 30f; // попробуем ещё раз через полминуты
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: аккаунт: обновление входа: " + e.Message);
                _tokenUntil = Time.realtimeSinceStartup + 30f;
            }
            finally { _refreshing = false; }
        }

        // ------------------------------------------------------------------ облако

        static async Task Sync()
        {
            _cloudOk = false;
            ApiResponse<GetItemsResponse> g;
            try { g = await Online.Client.CloudSaveData.GetItems(Project, UserId, new List<string> { SaveKey }); }
            catch (Exception e) { Debug.LogWarning("Neon Rush: облако: " + e.Message); g = null; }
            if (g == null || !g.IsSuccessful)
            {
                Debug.Log($"Neon Rush: облако: чтение не прошло: {g?.StatusCode} {g?.ErrorType} {g?.Content}");
                CloudNote = "Облако не ответило — прогресс пока только на этом ПК.";
                return;
            }
            Item item = null;
            if (g.Data?.Results != null)
                foreach (var it in g.Data.Results)
                    if (it.Key == SaveKey) item = it;

            var d = SaveSystem.Data;
            if (item == null)
            {
                // облако пустое: привязываем профиль. Если он уже чей-то — для этого аккаунта новый профиль.
                if (!string.IsNullOrEmpty(d.account) && d.account != UserId)
                {
                    d = new SaveData { nick = Username };
                    Game(d);
                }
                else if (!SaveSystem.HasNick)
                {
                    // профиль без ника: копия с ником = логин (файл с таким ником, если есть, уйдёт в backups)
                    d = SaveSystem.Parse(JsonUtility.ToJson(d)) ?? new SaveData();
                    d.nick = Username;
                    Game(d);
                }
                d.account = UserId;
                d.cloudLock = "";
                SaveSystem.Adopt(d);
                _cloudOk = true;
                _uploadedVersion = -1;
                await Upload();
                return;
            }
            if (d.account == UserId && d.cloudLock == item.WriteLock)
            {
                // облако не менялось с прошлой сверки — догоняем его этим ПК
                _cloudOk = true;
                if (SaveSystem.Version != _uploadedVersion) await Upload();
                else CloudNote = "Прогресс в облаке.";
                return;
            }
            string json = item.Value as string ?? item.Value?.ToString();
            var cloud = SaveSystem.Parse(json);
            if (cloud == null)
            {
                CloudNote = "Облачная копия не читается — её не трогаю, прогресс только на этом ПК.";
                Debug.LogWarning("Neon Rush: облако: копия не разобралась, длина " + (json?.Length ?? 0));
                return;
            }
            cloud.account = UserId;
            cloud.cloudLock = item.WriteLock ?? "";
            if (string.IsNullOrEmpty(cloud.nick)) cloud.nick = Username;
            Game(cloud);
            _cloudOk = true;
            _uploadedVersion = SaveSystem.Version;
            CloudNote = "Прогресс загружен из облака.";
        }

        /// <summary>Сделать профиль текущим и показать его в игре (машина, меню).</summary>
        static void Game(SaveData d)
        {
            var old = SaveSystem.Data;
            int map = old.map;
            SaveSystem.Adopt(d);
            if (old == d) return;
            SaveSystem.Data.map = map; // карта уже построена — оставляем её
            SaveSystem.Save();
            try
            {
                if (GameManager.I != null && GameManager.I.State == GameState.Title)
                {
                    PlayerCarController.I?.Rebuild();
                    RoadGenerator.I?.ApplyMode();
                    MenuUI.I?.Refresh();
                }
            }
            catch (Exception e) { Debug.LogWarning("Neon Rush: аккаунт: обновление меню: " + e.Message); }
        }

        static async Task Upload()
        {
            if (_uploading || !_cloudOk || !SignedIn && Now != State.Busy) return;
            var d = SaveSystem.Data;
            if (d.account != UserId) return;
            _uploading = true;
            _nextUpload = Time.realtimeSinceStartup + UploadEvery;
            int ver = SaveSystem.Version;
            try
            {
                var body = new SetItemBody(SaveKey, JsonUtility.ToJson(d), string.IsNullOrEmpty(d.cloudLock) ? null : d.cloudLock);
                var r = await Online.Client.CloudSaveData.SetItem(Project, UserId, body);
                if (r.IsSuccessful && r.Data != null)
                {
                    if (SaveSystem.Data == d)
                    {
                        bool more = SaveSystem.Version != ver;
                        d.cloudLock = r.Data.WriteLock ?? "";
                        SaveSystem.Save(); // метку облака — в файл
                        _uploadedVersion = more ? ver : SaveSystem.Version;
                    }
                    CloudNote = "Прогресс в облаке · " + DateTime.Now.ToString("HH:mm");
                    return;
                }
                Debug.Log($"Neon Rush: облако: запись не прошла: {r.StatusCode} {r.ErrorType} {r.Content}");
                if (r.StatusCode == 409)
                {
                    // в облако уже записали с другого ПК — берём ту копию (эта уйдёт в backups)
                    _uploading = false;
                    await Sync();
                    Say(Now, "Прогресс обновлён с другого компьютера.", false);
                    return;
                }
                if (r.StatusCode == 401) _tokenUntil = 0f; // вход устарел — обновим и повторим
                _nextUpload = Time.realtimeSinceStartup + 60f;
                CloudNote = "Облако не отвечает — сохраню позже.";
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: облако: " + e.Message);
                _nextUpload = Time.realtimeSinceStartup + 60f;
                CloudNote = "Облако не отвечает — сохраню позже.";
            }
            finally { _uploading = false; }
        }

        // ------------------------------------------------------------------ мелочи

        static string AuthError(ApiResponse r, bool create)
        {
            if (r.ErrorType == ApiErrorType.Network) return "Нет связи с сервером Unity. Проверь интернет.";
            string c = (r.Content ?? "").ToLowerInvariant();
            switch (r.StatusCode)
            {
                case 409: return "Такой логин уже занят — придумай другой.";
                case 429: return "Слишком много попыток. Подожди минуту.";
                case 401:
                case 403:
                case 404: return create ? "Сервер не дал создать аккаунт." : "Неверный логин или пароль.";
                case 400:
                    if (c.Contains("password")) return create ? "Сервер не принял пароль: 8–30 символов, маленькая и большая буква, цифра и символ." : "Неверный логин или пароль.";
                    if (c.Contains("username")) return create ? "Сервер не принял логин: 3–20 символов, латиница, цифры и . - @ _" : "Неверный логин или пароль.";
                    return create ? "Сервер не принял данные." : "Неверный логин или пароль.";
            }
            return $"Ошибка сервера ({r.StatusCode}). Попробуй ещё раз.";
        }

        static void Say(State s, string msg, bool bad)
        {
            Now = s;
            Message = msg ?? "";
            MessageBad = bad;
            Changed?.Invoke();
            MenuUI.I?.Redraw();
        }

        static Session ReadSession()
        {
            try
            {
                if (!File.Exists(SessionPath)) return null;
                var s = JsonUtility.FromJson<Session>(File.ReadAllText(SessionPath));
                return s != null && !string.IsNullOrEmpty(s.token) ? s : null;
            }
            catch (Exception) { return null; }
        }

        static void WriteSession(string user, string token, bool guest = false)
        {
            try
            {
                if (string.IsNullOrEmpty(token) && !File.Exists(SessionPath)) return;
                Directory.CreateDirectory(SaveSystem.Dir);
                File.WriteAllText(SessionPath, JsonUtility.ToJson(new Session { user = user ?? "", token = token ?? "", guest = guest }));
            }
            catch (Exception e) { Debug.LogWarning("Neon Rush: аккаунт: не удалось запомнить вход: " + e.Message); }
        }
    }
}
