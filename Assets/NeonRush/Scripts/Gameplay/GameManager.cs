using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeonRush
{
    public enum GameState { Title, Countdown, Racing, Paused, Crashed, Results }

    /// <summary>
    /// Состояния игры: меню → отсчёт 3-2-1 → заезд → (пауза) → авария (slow motion) → результаты.
    /// </summary>
    [DefaultExecutionOrder(-100)] // должен проснуться раньше всех: передаёт материалы остальным
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        /// <summary>«Ещё раз» — перезапуск сцены сразу с отсчёта, без меню.</summary>
        static bool _skipTitle;

        public NeonMaterials materials;
        public ModelLibrary models;

        [Header("Сложность")]
        [Tooltip("Каждые N секунд трафик плотнее, а минимальная скорость выше")]
        public float secondsPerLevel = 30f;

        [Header("Авария")]
        public float slowMotionScale = 0.25f;
        public float slowMotionRealSeconds = 1.5f;
        public float resultsDelayRealSeconds = 2.6f;

        public GameState State { get; private set; } = GameState.Title;
        public float CountdownLeft { get; private set; }
        public float RaceTime { get; private set; }
        public int Difficulty => Mathf.FloorToInt(RaceTime / secondsPerLevel);

        // результаты последнего заезда
        public bool NewRecord { get; private set; }
        public long CreditsEarned { get; private set; }
        /// <summary>Из чего сложились монеты: очки, дистанция, обгоны впритык, задания дня.</summary>
        public int CoinScore { get; private set; }
        public int CoinDistance { get; private set; }
        public int CoinNear { get; private set; }
        public int CoinQuests { get; private set; }
        public const float TestDriveSeconds = 30f;

        public event Action<GameState> OnStateChanged;
        public event Action OnCarChanged;

        GameState _beforePause;
        float _crashRealTime;

        void Awake()
        {
            I = this;
            NeonMaterials.SetInstance(materials);
            ModelLibrary.SetInstance(models);
            Time.timeScale = 1f;
            Application.targetFrameRate = 120;
            GameInput.UiLock = false;
            gameObject.AddComponent<BombTimer>();
            MapTheme.Apply();
            MusicPlayer.Ensure();
            SoundFx.Ensure();
            if (Modes.Ring) SetupRing();
        }

        /// <summary>«Кольцо сакуры»: вместо бесконечной дороги с трафиком — замкнутая трасса без трафика.</summary>
        void SetupRing()
        {
            var road = GetComponent<RoadGenerator>();
            if (road != null) road.enabled = false;
            var traffic = GetComponent<TrafficSpawner>();
            if (traffic != null) traffic.enabled = false;
            var near = FindFirstObjectByType<NearMissDetector>();
            if (near != null) near.enabled = false;
            RingTrack.Create();
            gameObject.AddComponent<RingRace>();
        }

        /// <summary>Финиш гонки на кольце: монеты и экран итогов.</summary>
        public void EndRing(long coins)
        {
            if (State != GameState.Racing && State != GameState.Paused) return; // с друзьями пауза не останавливает гонку
            Time.timeScale = 1f;
            var data = SaveSystem.Data;
            data.credits += coins;
            data.runs++;
            SaveSystem.Save();
            CreditsEarned = coins;
            SetState(GameState.Results);
        }

        void Start()
        {
            if (_skipTitle)
            {
                _skipTitle = false;
                StartCountdown();
            }
            else SetState(GameState.Title);
        }

        void SetState(GameState s)
        {
            State = s;
            OnStateChanged?.Invoke(s);
        }

        void Update()
        {
            switch (State)
            {
                case GameState.Title:
                    break; // всем управляет MenuUI

                case GameState.Countdown:
                    if (Room.Holding) break; // комната: ждём, пока трассу загрузят все
                    CountdownLeft -= Time.deltaTime;
                    if (CountdownLeft <= 0f) SetState(GameState.Racing);
                    break;

                case GameState.Racing:
                    RaceTime += Time.deltaTime;
                    if (Modes.TestDrive && RaceTime >= TestDriveSeconds) ToMenu();
                    else if (GameInput.PausePressed) Pause();
                    else if (GameInput.MusicListPressed) { Pause(); MusicPicker.Open(); }
                    break;

                case GameState.Paused:
                    if (GameInput.MusicListPressed) MusicPicker.Open();
                    else if (GameInput.PausePressed || GameInput.SubmitPressed) Resume();
                    else if (InRoom && (GameInput.RestartPressed || GameInput.MenuPressed)) ToMenu(); // с друзьями: заново нельзя, M — в комнату
                    else if (GameInput.RestartPressed) Restart();
                    else if (GameInput.MenuPressed)
                    {
                        // свободный режим сам не заканчивается — итоги показываем по выходу
                        if (Modes.Current == GameMode.Free && !Modes.TestDrive && !Modes.Ring) ShowResults();
                        else ToMenu();
                    }
                    break;

                case GameState.Crashed:
                    float t = Time.unscaledTime - _crashRealTime;
                    if (t > slowMotionRealSeconds)
                        Time.timeScale = Mathf.MoveTowards(Time.timeScale, 1f, Time.unscaledDeltaTime * 2f);
                    if (t > resultsDelayRealSeconds) { if (Modes.TestDrive || Modes.Ring) ToMenu(); else ShowResults(); }
                    break;

                case GameState.Results:
                    if (InRoom) { if (GameInput.SubmitPressed || GameInput.RestartPressed || GameInput.PausePressed || GameInput.MenuPressed) ToMenu(); }
                    else if (GameInput.SubmitPressed || GameInput.RestartPressed) Restart();
                    else if (GameInput.PausePressed || GameInput.MenuPressed) ToMenu();
                    break;
            }
        }

        /// <summary>Старт заезда из меню (то же, что нажать Enter).</summary>
        public void StartRace()
        {
            if (State == GameState.Title) StartCountdown();
        }

        /// <summary>«Прокатиться»: 30 секунд в свободном режиме на любой машине, монет не даёт.</summary>
        public void StartTestDrive(GarageCar c)
        {
            Garage.TestDrive = c;
            Modes.TestDrive = true;
            Restart();
        }

        void StartCountdown()
        {
            CountdownLeft = 3f;
            SetState(GameState.Countdown);
        }

        public void Pause()
        {
            if (State != GameState.Racing) return;
            _beforePause = State;
            Time.timeScale = InRoom ? 1f : 0f; // с друзьями время не останавливается
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            Time.timeScale = 1f;
            SetState(_beforePause);
        }

        public void Crash(Vector3 point)
        {
            if (State != GameState.Racing) return;
            _crashRealTime = Time.unscaledTime;
            Time.timeScale = slowMotionScale;
            SetState(GameState.Crashed);
        }

        void ShowResults()
        {
            Time.timeScale = 1f;
            var s = ScoreManager.I;
            var p = PlayerCarController.I;
            var data = SaveSystem.Data;

            long score = (long)Math.Round(s.Score);
            int mode = (int)Modes.Current;
            NewRecord = score > data.bestByMode[mode];
            if (NewRecord) data.bestByMode[mode] = score;
            if (mode == 0) data.bestScore = data.bestByMode[0];
            data.bestSpeedKmh = Mathf.Max(data.bestSpeedKmh, p.MaxReachedKmh);
            data.bestDistanceM = Mathf.Max(data.bestDistanceM, (float)p.Distance);
            data.bestNearMisses = Mathf.Max(data.bestNearMisses, s.NearMisses);
            bool free = Modes.Current == GameMode.Free;
            // новичок получает 800–1 500 за заезд, хороший заезд — до 5 000, свободный режим — почти ничего
            CoinScore = free ? 0 : (int)(4200.0 * (1.0 - Math.Exp(-score / 160000.0)));
            CoinDistance = free ? Mathf.Min(100, (int)(p.Distance / 200.0)) : (int)(Math.Min(p.Distance, 5000.0) * 0.12);
            CoinNear = free ? 0 : s.NearMisses * 8;
            int sum = CoinScore + CoinDistance + CoinNear;
            if (sum > 5000) CoinNear = Mathf.Max(0, CoinNear - (sum - 5000));
            sum = Mathf.Min(5000, CoinScore + CoinDistance + CoinNear);
            data.credits += sum;
            CoinQuests = Quests.Apply(free ? 0 : s.NearMisses, free ? 0 : s.Overtakes, p.BestCleanM, (float)p.Distance, p.MaxReachedKmh,
                Modes.Current == GameMode.Bomb ? RaceTime : 0f);
            CreditsEarned = sum + CoinQuests;
            data.runs++;
            SaveSystem.Save();

            SetState(GameState.Results);
        }

        public void Restart()
        {
            _skipTitle = true;
            Reload();
        }

        public void ToMenu()
        {
            _skipTitle = false;
            if (Modes.TestDrive) MenuUI.StartScreen = MenuUI.Screen.Garage;
            if (Modes.Ring) MenuUI.StartScreen = MenuUI.Screen.Race;
            if (InRoom) { MenuUI.StartScreen = MenuUI.Screen.Lobby; Room.I.BackToLobby(); }
            Modes.Ring = false;
            Modes.TestDrive = false;
            Garage.TestDrive = null;
            Reload();
        }

        static void Reload()
        {
            Time.timeScale = 1f;
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }

        public void CarChanged() { OnCarChanged?.Invoke(); if (Room.Active) Room.I.CarChanged(); }

        /// <summary>Заезд из комнаты с друзьями.</summary>
        public static bool InRoom => Room.Active && Room.I.InRace && Modes.Ring;

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
