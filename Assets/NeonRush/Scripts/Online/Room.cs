using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Apis.Relay;
using UnityEngine;

namespace NeonRush
{
    /// <summary>Игрок в комнате (и свой, и чужой).</summary>
    public class NetPlayer
    {
        public byte Id;
        public string Nick = "", Car = "";
        public int Paint;
        public bool Ready, InRace, NoTrack;
        public float FinishTime = -1f; // -1 — ещё едет, -2 — не доехал
        public float BestLap = -1f;    // лучший круг (приходит вместе с финишем)
        public int FinishPlace;        // 1.. — место на финише, 0 — ещё нет
        // движение: последнее полученное и то, что рисуем (сглаженное)
        public float Z, X, Yaw, Speed, Steer;
        public bool Nitro, HasPos;
        public ushort Seq;
        public float Heard = -1f;
        public float RZ, RX, RYaw;
        public NetworkConnection Conn; // только у хозяина
        public bool Host => Id == 0;
    }

    /// <summary>
    /// Комната до 6 игроков через Unity Relay: код комнаты — это код Relay (6 знаков).
    /// Связь «звездой» через хозяина: он ведёт список игроков, старт, финиш и итоги, пересылает остальным
    /// положение машин (каждый сам шлёт своё 20 раз в секунду) и задаёт общую музыку.
    /// </summary>
    public class Room : MonoBehaviour
    {
        public const int MaxPlayers = 6;
        const int Protocol = 2;
        const float SendEvery = 0.05f;
        /// <summary>Сколько секунд ждать остальных после первого финиша.</summary>
        public const float FinishWait = 30f;

        // сообщения
        const byte MHello = 1, MWelcome = 2, MRefuse = 3, MRoster = 4, MReady = 5, MStart = 6, MLoaded = 7, MGo = 8,
                   MState = 9, MFinish = 10, MStandings = 11, MEnd = 12, MMusic = 14, MBye = 15;

        public enum Role { None, Host, Client }

        public static Room I { get; private set; }
        public static bool Active => I != null && I.Me != null && I._role != Role.None;
        public static bool IsHost => Active && I._role == Role.Host;
        public static bool IsClient => Active && I._role == Role.Client;
        /// <summary>Гонка из комнаты: отсчёт ждёт, пока все загрузят трассу.</summary>
        public static bool Holding => Active && I.InRace && !I._go;
        public static event Action Changed;

        public Role Kind => _role;
        public string Code { get; private set; } = "";
        public RingKind Mode { get; private set; } = RingKind.Race;
        public byte MyId { get; private set; }
        public readonly List<NetPlayer> Players = new List<NetPlayer>();
        public NetPlayer Me => Find(MyId);
        public bool InRace { get; private set; }
        public bool Busy { get; private set; }
        public static string Status { get; private set; } = "";
        public static bool StatusBad { get; private set; }
        /// <summary>Когда закончится гонка (после первого финиша — 30 с), по времени Time.realtimeSinceStartup; -1 — не идёт.</summary>
        public float EndsAt { get; private set; } = -1f;
        public bool RaceOver { get; private set; }
        public string HostTrack { get; private set; } = "";

        Role _role;
        NetworkDriver _driver;
        NetworkPipeline _rel, _fast;
        NetworkConnection _conn; // у гостя — связь с хозяином
        readonly List<NetworkConnection> _pending = new List<NetworkConnection>();
        bool _go, _connected;
        float _joinUntil, _nextSend, _nextMusic, _goTimeout = -1f;
        ushort _seq;
        readonly List<byte> _grid = new List<byte>();
        readonly HashSet<byte> _loaded = new HashSet<byte>();
        readonly List<byte> _finish = new List<byte>();
        string _lastTrack = "";
        bool _noTrackSaid;

        public NetPlayer Find(byte id)
        {
            foreach (var p in Players) if (p.Id == id) return p;
            return null;
        }

        static void Ensure()
        {
            if (I != null) return;
            var go = new GameObject("Room");
            DontDestroyOnLoad(go);
            I = go.AddComponent<Room>();
            MusicPicker.CanPick = () => !MusicPlayer.Synced;
        }

        static void Say(string s, bool bad = false)
        {
            Status = s ?? "";
            StatusBad = bad;
            Fire();
        }

        static void Fire()
        {
            Changed?.Invoke();
            MenuUI.I?.Redraw();
        }

        // ------------------------------------------------------------------ создать / войти / выйти

        public static async void Host()
        {
            Ensure();
            if (I.Busy || I._role != Role.None) return;
            if (!Account.SignedIn) { Say("Сначала войди в аккаунт.", true); return; }
            I.Busy = true;
            Say("Создаю комнату…");
            try
            {
                var client = Online.Client.RelayAllocations;
                string region = await PickRegion();
                var ar = await client.CreateAllocation(new AllocationRequest(MaxPlayers - 1, region));
                if (!ar.IsSuccessful || ar.Data?.Data?.Allocation == null) { Fail("Не получилось создать комнату", ar); return; }
                var a = ar.Data.Data.Allocation;
                var jr = await client.CreateJoincode(new JoinCodeRequest(a.AllocationId));
                if (!jr.IsSuccessful || jr.Data?.Data == null) { Fail("Не получилось получить код комнаты", jr); return; }
                var ep = Endpoint(a.ServerEndpoints);
                if (ep == null) { Fail("Сервер Relay не дал адрес", null); return; }
                var data = new RelayServerData(ep.Host, (ushort)ep.Port, a.AllocationIdBytes, a.ConnectionData, a.ConnectionData, a.Key, ep.Secure);
                I.CreateDriver(ref data);
                if (I._driver.Bind(NetworkEndpoint.AnyIpv4) != 0 || I._driver.Listen() != 0) { I.Shutdown(); Say("Не получилось открыть комнату на этом ПК.", true); return; }
                I.Code = jr.Data.Data.JoinCode.ToUpperInvariant();
                I._role = Role.Host;
                I.MyId = 0;
                I.Players.Clear();
                I.Players.Add(I.MakeMe(0));
                I.Mode = RingKind.Race;
                I.Busy = false;
                Application.runInBackground = true;
                Debug.Log($"Neon Rush: комната создана, регион {a.Region}, адрес {ep.Host}:{ep.Port}");
                Say("Комната готова — отправь код друзьям.");
                MenuUI.I?.Go(MenuUI.Screen.Lobby);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: комната: " + e);
                I.Shutdown();
                Say("Не получилось создать комнату. Проверь интернет.", true);
            }
        }

        public static async void Join(string code)
        {
            Ensure();
            if (I.Busy || I._role != Role.None) return;
            if (!Account.SignedIn) { Say("Сначала войди в аккаунт.", true); return; }
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length < 6) { Say("В коде комнаты 6 знаков.", true); return; }
            I.Busy = true;
            Say("Подключаюсь к комнате " + code + "…");
            try
            {
                var r = await Online.Client.RelayAllocations.JoinRelay(new JoinRequest(code));
                if (!r.IsSuccessful || r.Data?.Data?.Allocation == null)
                {
                    I.Busy = false;
                    Debug.Log($"Neon Rush: комната: вход по коду не прошёл: {r.StatusCode} {r.Content}");
                    Say(r.StatusCode == 404 || r.StatusCode == 400 ? "Комнаты с таким кодом нет — проверь код." : "Не получилось войти в комнату. Проверь интернет.", true);
                    return;
                }
                var a = r.Data.Data.Allocation;
                var ep = Endpoint(a.ServerEndpoints);
                if (ep == null) { Fail("Сервер Relay не дал адрес", null); return; }
                var data = new RelayServerData(ep.Host, (ushort)ep.Port, a.AllocationIdBytes, a.ConnectionData, a.HostConnectionData, a.Key, ep.Secure);
                I.CreateDriver(ref data);
                I._conn = I._driver.Connect(data.Endpoint);
                I.MyId = 255; // номер выдаст хозяин
                I._role = Role.Client;
                I.Code = code;
                I._joinUntil = Time.realtimeSinceStartup + 15f;
                Application.runInBackground = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Neon Rush: комната: " + e);
                I.Shutdown();
                Say("Не получилось войти в комнату. Проверь интернет.", true);
            }
        }

        /// <summary>Выйти из комнаты (хозяин закрывает её для всех).</summary>
        public static void Leave(string why = "")
        {
            if (I == null) return;
            if (I._role == Role.Host) I.SendAll(MBye, (ref DataStreamWriter w) => { }, true);
            else if (I._role == Role.Client && I._connected) I.SendHost(MBye, (ref DataStreamWriter w) => { }, true);
            if (I._driver.IsCreated) I._driver.ScheduleFlushSend().Complete();
            I.Shutdown();
            Say(why, why != "");
        }

        static void Fail(string what, Unity.Services.Apis.ApiResponse r)
        {
            if (r != null) Debug.Log($"Neon Rush: комната: {what}: {r.StatusCode} {r.ErrorType} {r.Content}");
            I.Shutdown();
            Say(r != null && r.ErrorType == Unity.Services.Apis.ApiErrorType.Network ? "Нет связи с сервером Unity. Проверь интернет." : what + ".", true);
        }

        /// <summary>Ближе к России — быстрее: Финляндия, Польша, Нидерланды. Если их нет — какой даст сервер.</summary>
        static async Task<string> PickRegion()
        {
            try
            {
                var r = await Online.Client.RelayAllocations.ListRegions();
                if (r.IsSuccessful && r.Data?.Data?.Regions != null)
                    foreach (string want in new[] { "europe-north1", "europe-central2", "europe-west4", "europe-west1" })
                        foreach (var reg in r.Data.Data.Regions)
                            if (reg.Id == want) return want;
            }
            catch (Exception e) { Debug.Log("Neon Rush: регионы Relay: " + e.Message); }
            return null;
        }

        static RelayServerEndpoint Endpoint(List<RelayServerEndpoint> list)
        {
            if (list == null) return null;
            foreach (var e in list) if (e.ConnectionType == "dtls") return e;
            foreach (var e in list) if (e.ConnectionType == "udp") return e;
            return null;
        }

        void CreateDriver(ref RelayServerData data)
        {
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref data);
            settings.WithNetworkConfigParameters(disconnectTimeoutMS: 12000);
            _driver = NetworkDriver.Create(settings);
            _rel = _driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));
            _fast = NetworkPipeline.Null;
        }

        void Shutdown()
        {
            bool race = InRace;
            if (_driver.IsCreated) _driver.Dispose();
            _driver = default;
            _conn = default;
            _pending.Clear();
            _role = Role.None;
            _connected = false;
            Busy = false;
            InRace = false;
            _go = false;
            RaceOver = false;
            EndsAt = -1f;
            Players.Clear();
            Code = "";
            HostTrack = "";
            Application.runInBackground = Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") >= 0;
            if (race && GameManager.I != null && Modes.Ring) GameManager.I.ToMenu();
            else if (MenuUI.I != null && MenuUI.I.Current == MenuUI.Screen.Lobby) MenuUI.I.Go(MenuUI.Screen.Race);
        }

        void OnDestroy()
        {
            if (_driver.IsCreated) _driver.Dispose();
            if (I == this) I = null;
        }

        NetPlayer MakeMe(byte id)
        {
            var c = Garage.Current;
            return new NetPlayer
            {
                Id = id,
                Nick = SaveSystem.HasNick ? SaveSystem.Data.nick : Account.Username,
                Car = c != null ? c.Id : "",
                Paint = c != null ? Garage.PaintOf(c) : 0,
            };
        }

        // ------------------------------------------------------------------ лобби

        /// <summary>Готов / не готов (гость).</summary>
        public void SetReady(bool ready)
        {
            var me = Me;
            if (me == null) return;
            me.Ready = ready;
            SendMine();
            Fire();
        }

        /// <summary>Сменил машину в комнате — остальные увидят её.</summary>
        public void CarChanged()
        {
            var me = Me;
            if (me == null) return;
            var c = Garage.Current;
            me.Car = c != null ? c.Id : "";
            me.Paint = c != null ? Garage.PaintOf(c) : 0;
            SendMine();
        }

        void SendMine()
        {
            var me = Me;
            if (me == null) return;
            if (_role == Role.Host) { BroadcastRoster(); return; }
            SendHost(MReady, (ref DataStreamWriter w) =>
            {
                w.WriteByte((byte)((me.Ready ? 1 : 0) | (me.InRace ? 2 : 0) | (me.NoTrack ? 4 : 0)));
                WriteStr(ref w, me.Car, 40);
                w.WriteInt(me.Paint);
                WriteStr(ref w, me.Nick, 60);
            }, true);
        }

        /// <summary>Хозяин меняет режим: гонка или катаемся.</summary>
        public void SetMode(RingKind m)
        {
            if (_role != Role.Host) return;
            Mode = m;
            BroadcastRoster();
            Fire();
        }

        /// <summary>Все в комнате (не в заезде) — можно стартовать.</summary>
        public bool AllInLobby
        {
            get { foreach (var p in Players) if (p.InRace) return false; return true; }
        }

        public bool AllReady
        {
            get { foreach (var p in Players) if (!p.Host && !p.Ready) return false; return true; }
        }

        /// <summary>Хозяин: старт для всех.</summary>
        public void StartRace()
        {
            if (_role != Role.Host || !AllInLobby) return;
            _grid.Clear();
            foreach (var p in Players) _grid.Add(p.Id);
            _loaded.Clear();
            _finish.Clear();
            SendAll(MStart, (ref DataStreamWriter w) =>
            {
                w.WriteByte((byte)Mode);
                w.WriteByte((byte)_grid.Count);
                foreach (byte id in _grid) w.WriteByte(id);
            }, true);
            BeginRace(Mode, new List<byte>(_grid));
        }

        void BeginRace(RingKind mode, List<byte> grid)
        {
            Mode = mode;
            InRace = true;
            _go = false;
            RaceOver = false;
            EndsAt = -1f;
            _goTimeout = Time.realtimeSinceStartup + 25f;
            foreach (var p in Players)
            {
                p.FinishTime = -1f;
                p.BestLap = -1f;
                p.FinishPlace = 0;
                p.HasPos = false;
                p.Heard = -1f;
                p.Ready = false;
                p.InRace = grid.Contains(p.Id);
            }
            int slot = Mathf.Max(0, grid.IndexOf(MyId));
            Modes.Ring = true;
            Modes.RingMode = mode;
            RingRace.GridSlot = slot;
            MusicPicker.I?.Close();
            GameManager.I.Restart();
        }

        /// <summary>Трасса построена — сообщить хозяину (из RingRace.Start).</summary>
        public void Loaded()
        {
            if (!InRace) return;
            if (_role == Role.Host) { _loaded.Add(MyId); CheckGo(); }
            else SendHost(MLoaded, (ref DataStreamWriter w) => { }, true);
        }

        void CheckGo()
        {
            if (_go) return;
            foreach (var p in Players)
                if (p.InRace && !_loaded.Contains(p.Id)) return;
            Go();
        }

        void Go()
        {
            _go = true;
            SendAll(MGo, (ref DataStreamWriter w) => { }, true);
        }

        /// <summary>Сколько игроков уже загрузили трассу (для надписи «ждём друзей»).</summary>
        public string LoadedText
        {
            get
            {
                int n = 0, all = 0;
                foreach (var p in Players) if (p.InRace) all++;
                n = _role == Role.Host ? _loaded.Count : 0;
                return _role == Role.Host ? $"{n} из {all}" : "";
            }
        }

        /// <summary>Свой финиш (время заезда).</summary>
        public void Finish(float time, float bestLap)
        {
            if (!InRace) return;
            if (_role == Role.Host) OnFinish(MyId, time, bestLap);
            else SendHost(MFinish, (ref DataStreamWriter w) => { w.WriteFloat(time); w.WriteFloat(bestLap); }, true);
        }

        /// <summary>Вернулся из заезда в комнату (ESC/ENTER на итогах, выход из паузы).</summary>
        public void BackToLobby()
        {
            if (!InRace) return;
            InRace = false;
            _go = false;
            var me = Me;
            if (me != null) { me.InRace = false; me.HasPos = false; }
            SendMine();
            Fire();
        }

        // ------------------------------------------------------------------ сеть: каждый кадр

        void Update()
        {
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();
            float now = Time.realtimeSinceStartup;

            if (_role == Role.Host)
            {
                NetworkConnection c;
                while ((c = _driver.Accept()) != default) _pending.Add(c);
            }

            NetworkEvent.Type ev;
            while (_driver.IsCreated && (ev = _driver.PopEvent(out var conn, out var reader)) != NetworkEvent.Type.Empty)
            {
                if (ev == NetworkEvent.Type.Connect && _role == Role.Client)
                {
                    _connected = true;
                    var me = MakeMe(255);
                    SendHost(MHello, (ref DataStreamWriter w) =>
                    {
                        w.WriteInt(Protocol);
                        WriteStr(ref w, me.Nick, 60);
                        WriteStr(ref w, me.Car, 40);
                        w.WriteInt(me.Paint);
                    }, true);
                }
                else if (ev == NetworkEvent.Type.Data) Handle(conn, ref reader);
                else if (ev == NetworkEvent.Type.Disconnect) OnDisconnect(conn);
                if (!_driver.IsCreated) return;
            }

            if (_role == Role.Client && !_connected && Busy && now > _joinUntil)
            {
                Shutdown();
                Say("Комната не отвечает. Проверь код и попроси друга не закрывать игру.", true);
                return;
            }

            if (InRace && now >= _nextSend) { _nextSend = now + SendEvery; SendState(); }
            if (_role == Role.Host)
            {
                if (InRace && !_go && _goTimeout > 0f && now > _goTimeout) Go(); // кто-то завис на загрузке — не ждём вечно
                if (InRace && Mode == RingKind.Race && EndsAt > 0f && !RaceOver && now > EndsAt) EndRace();
                if (now >= _nextMusic) { _nextMusic = now + 2f; SendMusic(); }
            }
            Smooth(Time.unscaledDeltaTime);
        }

        void OnDisconnect(NetworkConnection conn)
        {
            if (_role == Role.Client)
            {
                bool wasIn = _connected;
                Shutdown();
                Say(wasIn ? "Связь с хозяином комнаты пропала." : "Не получилось подключиться к комнате.", true);
                return;
            }
            _pending.Remove(conn);
            var p = Players.Find(q => q.Conn == conn);
            if (p == null) return;
            Players.Remove(p);
            _loaded.Remove(p.Id);
            BroadcastRoster();
            if (InRace) { CheckGo(); CheckAllFinished(); }
            Fire();
        }

        // ------------------------------------------------------------------ приём

        void Handle(NetworkConnection conn, ref DataStreamReader r)
        {
            byte type = r.ReadByte();
            if (_role == Role.Host) HostHandle(conn, type, ref r);
            else ClientHandle(type, ref r);
        }

        void HostHandle(NetworkConnection conn, byte type, ref DataStreamReader r)
        {
            var p = Players.Find(q => q.Conn == conn);
            switch (type)
            {
                case MHello:
                {
                    int proto = r.ReadInt();
                    string nick = ReadStr(ref r), car = ReadStr(ref r);
                    int paint = r.ReadInt();
                    string refuse = proto != Protocol ? "У тебя другая версия игры — обновитесь до одной." :
                        Players.Count >= MaxPlayers ? "Комната полная (6 из 6)." :
                        InRace ? "Гонка уже идёт — подожди конца и зайди снова." : null;
                    if (refuse != null)
                    {
                        Send(conn, MRefuse, (ref DataStreamWriter w) => WriteStr(ref w, refuse, 200), true);
                        _driver.ScheduleFlushSend().Complete();
                        _driver.Disconnect(conn);
                        _pending.Remove(conn);
                        return;
                    }
                    _pending.Remove(conn);
                    byte id = 1;
                    while (Find(id) != null) id++;
                    var np = new NetPlayer { Id = id, Nick = Unique(nick), Car = car, Paint = paint, Conn = conn };
                    Players.Add(np);
                    Send(conn, MWelcome, (ref DataStreamWriter w) => w.WriteByte(id), true);
                    BroadcastRoster();
                    _nextMusic = 0f;
                    Say(np.Nick + " зашёл в комнату.");
                    break;
                }
                case MReady:
                {
                    if (p == null) return;
                    byte f = r.ReadByte();
                    p.Ready = (f & 1) != 0;
                    p.InRace = (f & 2) != 0;
                    p.NoTrack = (f & 4) != 0;
                    p.Car = ReadStr(ref r);
                    p.Paint = r.ReadInt();
                    ReadStr(ref r);
                    BroadcastRoster();
                    Fire();
                    break;
                }
                case MLoaded:
                    if (p == null) return;
                    _loaded.Add(p.Id);
                    CheckGo();
                    break;
                case MState:
                    if (p == null) return;
                    ReadState(ref r, p);
                    Forward(p);
                    break;
                case MFinish:
                    if (p == null) return;
                    { float t = r.ReadFloat(); OnFinish(p.Id, t, r.ReadFloat()); }
                    break;
                case MBye:
                    if (p == null) return;
                    _driver.Disconnect(conn);
                    OnDisconnect(conn);
                    Say(p.Nick + " вышел из комнаты.");
                    break;
            }
        }

        string Unique(string nick)
        {
            nick = string.IsNullOrWhiteSpace(nick) ? "Игрок" : nick.Trim();
            string n = nick;
            for (int i = 2; Players.Exists(q => q.Nick == n); i++) n = nick + " " + i;
            return n;
        }

        void ClientHandle(byte type, ref DataStreamReader r)
        {
            switch (type)
            {
                case MWelcome:
                    MyId = r.ReadByte();
                    Busy = false;
                    Say("Ты в комнате. Нажми «ГОТОВ», когда будешь готов.");
                    MenuUI.I?.Go(MenuUI.Screen.Lobby);
                    break;
                case MRefuse:
                {
                    string why = ReadStr(ref r);
                    Shutdown();
                    Say(why, true);
                    break;
                }
                case MRoster:
                {
                    Mode = (RingKind)r.ReadByte();
                    int n = r.ReadByte();
                    var keep = new List<NetPlayer>(Players);
                    Players.Clear();
                    for (int i = 0; i < n; i++)
                    {
                        byte id = r.ReadByte();
                        var p = keep.Find(q => q.Id == id) ?? new NetPlayer { Id = id };
                        p.Nick = ReadStr(ref r);
                        p.Car = ReadStr(ref r);
                        p.Paint = r.ReadInt();
                        byte f = r.ReadByte();
                        if (id != MyId) // своё состояние знаем сами
                        {
                            p.Ready = (f & 1) != 0;
                            p.InRace = (f & 2) != 0;
                            p.NoTrack = (f & 4) != 0;
                        }
                        Players.Add(p);
                    }
                    Fire();
                    break;
                }
                case MStart:
                {
                    var mode = (RingKind)r.ReadByte();
                    int n = r.ReadByte();
                    var grid = new List<byte>();
                    for (int i = 0; i < n; i++) grid.Add(r.ReadByte());
                    if (grid.Contains(MyId)) BeginRace(mode, grid);
                    break;
                }
                case MGo:
                    _go = true;
                    break;
                case MState:
                {
                    byte id = r.ReadByte();
                    var p = Find(id);
                    if (p != null && id != MyId) ReadStateBody(ref r, p);
                    break;
                }
                case MStandings:
                {
                    float endsIn = r.ReadFloat();
                    int n = r.ReadByte();
                    for (int i = 0; i < n; i++)
                    {
                        var p = Find(r.ReadByte());
                        float t = r.ReadFloat(), best = r.ReadFloat();
                        if (p != null) { p.FinishTime = t; p.BestLap = best; p.FinishPlace = i + 1; }
                    }
                    EndsAt = endsIn >= 0f ? Time.realtimeSinceStartup + endsIn : -1f;
                    Fire();
                    break;
                }
                case MEnd:
                    RaceOver = true;
                    RingRace.I?.ForceEnd();
                    Fire();
                    break;
                case MMusic:
                {
                    string file = ReadStr(ref r);
                    float at = r.ReadFloat();
                    bool on = r.ReadByte() != 0;
                    OnMusic(file, at, on);
                    break;
                }
                case MBye:
                    Shutdown();
                    Say("Хозяин закрыл комнату.", true);
                    break;
            }
        }

        // ------------------------------------------------------------------ финиш и итоги (хозяин)

        void OnFinish(byte id, float time, float bestLap)
        {
            var p = Find(id);
            if (p == null || p.FinishPlace > 0 || RaceOver) return;
            _finish.Add(id);
            p.FinishTime = time;
            p.BestLap = bestLap;
            p.FinishPlace = _finish.Count;
            if (EndsAt < 0f) EndsAt = Time.realtimeSinceStartup + FinishWait;
            BroadcastStandings();
            CheckAllFinished();
            Fire();
        }

        void CheckAllFinished()
        {
            if (!InRace || Mode != RingKind.Race || _finish.Count == 0 || RaceOver) return;
            foreach (var p in Players) if (p.InRace && p.FinishPlace == 0) return;
            EndRace();
        }

        void EndRace()
        {
            RaceOver = true;
            SendAll(MEnd, (ref DataStreamWriter w) => { }, true);
            RingRace.I?.ForceEnd();
            Fire();
        }

        void BroadcastStandings()
        {
            float endsIn = EndsAt > 0f ? Mathf.Max(0f, EndsAt - Time.realtimeSinceStartup) : -1f;
            SendAll(MStandings, (ref DataStreamWriter w) =>
            {
                w.WriteFloat(endsIn);
                w.WriteByte((byte)_finish.Count);
                foreach (byte id in _finish)
                {
                    w.WriteByte(id);
                    var q = Find(id);
                    w.WriteFloat(q != null ? q.FinishTime : 0f);
                    w.WriteFloat(q != null ? q.BestLap : -1f);
                }
            }, true);
        }

        /// <summary>Место игрока сейчас: финишировавшие по порядку финиша, остальные — по пройденному пути.</summary>
        public int PlaceOf(NetPlayer who, float myZ)
        {
            if (who.FinishPlace > 0) return who.FinishPlace;
            float z = who.Id == MyId ? myZ : who.Z;
            int place = 1;
            foreach (var p in Players)
            {
                if (p == who) continue;
                if (p.FinishPlace > 0) { place++; continue; } // доехавшие — впереди, даже если уже вернулись в комнату
                if (!p.InRace) continue;
                float pz = p.Id == MyId ? myZ : p.Z;
                if (pz > z) place++;
            }
            return place;
        }

        public int Racers
        {
            get { int n = 0; foreach (var p in Players) if (p.InRace) n++; return Mathf.Max(1, n); }
        }

        // ------------------------------------------------------------------ движение

        void SendState()
        {
            var car = PlayerCarController.I;
            var me = Me;
            if (car == null || me == null || RingTrack.Active == null) return;
            me.Z = car.Z;
            me.X = car.X;
            me.Speed = car.SpeedMs;
            me.HasPos = true;
            _seq++;
            byte flags = (byte)(car.NitroActive ? 1 : 0);
            float yaw = car.transform.eulerAngles.y - RingTrack.Active.RotAt(car.Z).eulerAngles.y;
            void Body(ref DataStreamWriter w)
            {
                w.WriteByte(MyId);
                w.WriteUShort(_seq);
                w.WriteFloat(me.Z);
                w.WriteFloat(me.X);
                w.WriteFloat(Mathf.DeltaAngle(0f, yaw));
                w.WriteFloat(me.Speed);
                w.WriteByte(flags);
            }
            if (_role == Role.Host)
            {
                foreach (var p in Players)
                    if (p.Id != MyId && p.Conn.IsCreated && _driver.BeginSend(_fast, p.Conn, out var w) == 0) { w.WriteByte(MState); Body(ref w); _driver.EndSend(w); }
            }
            else if (_conn.IsCreated && _connected && _driver.BeginSend(_fast, _conn, out var w2) == 0) { w2.WriteByte(MState); Body(ref w2); _driver.EndSend(w2); }
        }

        void ReadState(ref DataStreamReader r, NetPlayer p)
        {
            r.ReadByte(); // id — хозяин знает его по связи
            ReadStateBody(ref r, p);
        }

        static void ReadStateBody(ref DataStreamReader r, NetPlayer p)
        {
            ushort seq = r.ReadUShort();
            float z = r.ReadFloat(), x = r.ReadFloat(), yaw = r.ReadFloat(), speed = r.ReadFloat();
            byte f = r.ReadByte();
            // старый пакет (пришёл позже нового) — пропускаем
            if (p.Heard >= 0f && (short)(seq - p.Seq) <= 0) return;
            p.Seq = seq;
            p.Z = z;
            p.X = x;
            p.Yaw = yaw;
            p.Speed = speed;
            p.Nitro = (f & 1) != 0;
            if (!p.HasPos) { p.RZ = z; p.RX = x; p.RYaw = yaw; }
            p.HasPos = true;
            p.Heard = Time.realtimeSinceStartup;
        }

        /// <summary>Хозяин пересылает положение гостя остальным.</summary>
        void Forward(NetPlayer from)
        {
            foreach (var p in Players)
            {
                if (p == from || p.Id == MyId || !p.Conn.IsCreated) continue;
                if (_driver.BeginSend(_fast, p.Conn, out var w) != 0) continue;
                w.WriteByte(MState);
                w.WriteByte(from.Id);
                w.WriteUShort(from.Seq);
                w.WriteFloat(from.Z);
                w.WriteFloat(from.X);
                w.WriteFloat(from.Yaw);
                w.WriteFloat(from.Speed);
                w.WriteByte((byte)(from.Nitro ? 1 : 0));
                _driver.EndSend(w);
            }
        }

        /// <summary>Плавное движение чужих машин: досчитываем путь по скорости и мягко догоняем.</summary>
        void Smooth(float dt)
        {
            float now = Time.realtimeSinceStartup;
            foreach (var p in Players)
            {
                if (p.Id == MyId || !p.HasPos) continue;
                float age = Mathf.Min(now - p.Heard, 0.35f);
                float tz = p.Z + p.Speed * age;
                if (Mathf.Abs(tz - p.RZ) > 25f) { p.RZ = tz; p.RX = p.X; }
                float k = 1f - Mathf.Exp(-12f * dt);
                p.RZ += p.Speed * dt;
                p.RZ = Mathf.Lerp(p.RZ, tz, k);
                p.RX = Mathf.Lerp(p.RX, p.X, k);
                p.RYaw = Mathf.LerpAngle(p.RYaw, p.Yaw, k);
            }
        }

        // ------------------------------------------------------------------ музыка хозяина

        void SendMusic()
        {
            var mp = MusicPlayer.I;
            if (mp == null || Players.Count < 2) return;
            string file = mp.FileName;
            float at = mp.Position;
            bool on = mp.Playing;
            SendAll(MMusic, (ref DataStreamWriter w) =>
            {
                WriteStr(ref w, file, 400);
                w.WriteFloat(at);
                w.WriteByte((byte)(on ? 1 : 0));
            }, false);
        }

        /// <summary>Хозяин сменил трек — сразу сказать всем.</summary>
        public void MusicChanged() { if (_role == Role.Host) _nextMusic = 0f; }

        void OnMusic(string file, float at, bool on)
        {
            HostTrack = file;
            var mp = MusicPlayer.I;
            if (mp == null || string.IsNullOrEmpty(file)) return;
            bool has = mp.Has(file);
            var me = Me;
            if (me != null && me.NoTrack != !has) { me.NoTrack = !has; SendMine(); }
            if (!has)
            {
                if (_lastTrack != file || !_noTrackSaid)
                {
                    _noTrackSaid = true;
                    mp.Note("у тебя нет трека «" + System.IO.Path.GetFileNameWithoutExtension(file) + "» — играет твоя музыка");
                }
                _lastTrack = file;
                return;
            }
            _noTrackSaid = false;
            _lastTrack = file;
            if (on) mp.Follow(file, at + 0.08f);
        }

        // ------------------------------------------------------------------ отправка

        void Send(NetworkConnection c, byte type, WriteBody body, bool reliable)
        {
            if (!_driver.IsCreated || !c.IsCreated) return;
            if (_driver.BeginSend(reliable ? _rel : _fast, c, out var w) != 0) return;
            w.WriteByte(type);
            body(ref w);
            if (w.HasFailedWrites) { _driver.AbortSend(w); return; }
            _driver.EndSend(w);
        }

        public delegate void WriteBody(ref DataStreamWriter w);

        void SendHost(byte type, WriteBody body, bool reliable)
        {
            if (_role == Role.Client) Send(_conn, type, body, reliable);
        }

        void SendAll(byte type, WriteBody body, bool reliable)
        {
            if (_role != Role.Host) return;
            foreach (var p in Players)
                if (p.Id != MyId) Send(p.Conn, type, body, reliable);
        }

        void BroadcastRoster()
        {
            if (_role != Role.Host) return;
            SendAll(MRoster, (ref DataStreamWriter w) =>
            {
                w.WriteByte((byte)Mode);
                w.WriteByte((byte)Players.Count);
                foreach (var p in Players)
                {
                    w.WriteByte(p.Id);
                    WriteStr(ref w, p.Nick, 60);
                    WriteStr(ref w, p.Car, 40);
                    w.WriteInt(p.Paint);
                    w.WriteByte((byte)((p.Ready ? 1 : 0) | (p.InRace ? 2 : 0) | (p.NoTrack ? 4 : 0)));
                }
            }, true);
            Fire();
        }

        static void WriteStr(ref DataStreamWriter w, string s, int maxBytes)
        {
            s ??= "";
            var b = Encoding.UTF8.GetBytes(s);
            while (b.Length > maxBytes && s.Length > 0) { s = s.Substring(0, s.Length - 1); b = Encoding.UTF8.GetBytes(s); }
            w.WriteUShort((ushort)b.Length);
            foreach (byte x in b) w.WriteByte(x);
        }

        static string ReadStr(ref DataStreamReader r)
        {
            int n = r.ReadUShort();
            if (n > 1024) return "";
            var b = new byte[n];
            for (int i = 0; i < n; i++) b[i] = r.ReadByte();
            return Encoding.UTF8.GetString(b);
        }
    }
}
