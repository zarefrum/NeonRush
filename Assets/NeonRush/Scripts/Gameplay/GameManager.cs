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
                    if (GameInput.SubmitPressed) StartCountdown();
                    if (GameInput.QuitPressed) Quit();
                    int sw = GameInput.CarSwitch;
                    if (sw != 0 && PlayerCarController.I != null)
                    {
                        PlayerCarController.I.CycleCar(sw);
                        OnCarChanged?.Invoke();
                    }
                    break;

                case GameState.Countdown:
                    CountdownLeft -= Time.deltaTime;
                    if (CountdownLeft <= 0f) SetState(GameState.Racing);
                    break;

                case GameState.Racing:
                    RaceTime += Time.deltaTime;
                    if (GameInput.PausePressed) Pause();
                    break;

                case GameState.Paused:
                    if (GameInput.PausePressed || GameInput.SubmitPressed) Resume();
                    else if (GameInput.RestartPressed) Restart();
                    else if (GameInput.MenuPressed) ToMenu();
                    break;

                case GameState.Crashed:
                    float t = Time.unscaledTime - _crashRealTime;
                    if (t > slowMotionRealSeconds)
                        Time.timeScale = Mathf.MoveTowards(Time.timeScale, 1f, Time.unscaledDeltaTime * 2f);
                    if (t > resultsDelayRealSeconds) ShowResults();
                    break;

                case GameState.Results:
                    if (GameInput.SubmitPressed || GameInput.RestartPressed) Restart();
                    else if (GameInput.PausePressed || GameInput.MenuPressed) ToMenu();
                    break;
            }
        }

        /// <summary>Старт заезда из меню (то же, что нажать Enter).</summary>
        public void StartRace()
        {
            if (State == GameState.Title) StartCountdown();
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
            Time.timeScale = 0f;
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
            NewRecord = score > data.bestScore;
            if (NewRecord) data.bestScore = score;
            data.bestSpeedKmh = Mathf.Max(data.bestSpeedKmh, p.MaxReachedKmh);
            data.bestDistanceM = Mathf.Max(data.bestDistanceM, (float)p.Distance);
            data.bestNearMisses = Mathf.Max(data.bestNearMisses, s.NearMisses);
            CreditsEarned = score / 100 + s.NearMisses * 5;
            data.credits += CreditsEarned;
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
            Reload();
        }

        static void Reload()
        {
            Time.timeScale = 1f;
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
