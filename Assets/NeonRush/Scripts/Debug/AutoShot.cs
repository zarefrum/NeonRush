using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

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
        int _targetLane = 1;
        float _wobble;
        bool _shooting;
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
                    GameInput.Auto = new GameInput.AutoInput();
                    return;
                }
            }
        }

        void Start() => StartCoroutine(Run());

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
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot("1_menu");

            GameManager.I.StartRace();
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("2_countdown");

            float[] at = { 6f, 14f, 24f, 36f };
            int next = 0;
            float startReal = Time.realtimeSinceStartup;
            while (true)
            {
                var gm = GameManager.I;
                if (gm.State == GameState.Racing && next < at.Length && gm.RaceTime >= at[next])
                {
                    var sc = ScoreManager.I;
                    var p = PlayerCarController.I;
                    Log($"t={gm.RaceTime:0.0} скорость={p.SpeedKmh:0} очки={sc.Score:0} ×{sc.Multiplier} nearMiss={sc.NearMisses} район={RoadGenerator.I.CurrentZoneName} машин={TrafficSpawner.I.Active.Count}");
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
            Log($"ИТОГ: очки={s.Score:0} nearMiss={s.NearMisses} обгонов={s.Overtakes} макс.скорость={pl.MaxReachedKmh:0} дистанция={pl.Distance:0} м");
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

            if (gm.State == GameState.Racing && gm.RaceTime > 1f)
            {
                _frames++;
                _fpsTime += Time.unscaledDeltaTime;
                if (Time.unscaledDeltaTime > 0) _minFps = Mathf.Min(_minFps, 1f / Time.unscaledDeltaTime);
                int built = RoadGenerator.I.ChunksBuilt;
                if (Time.unscaledDeltaTime > 0.06f && !_shooting)
                    Log($"  рывок {Time.unscaledDeltaTime * 1000f:0} мс, t={gm.RaceTime:0.0}, район={RoadGenerator.I.CurrentZoneName}, построено кусков={built} (+{built - _lastBuilt})");
                _lastBuilt = built;
            }

            // автопилот: едем в полосе, где дальше всего свободно; иногда прижимаемся к соседям (near miss)
            var auto = GameInput.Auto;
            auto.throttle = 1f;
            auto.nitro = p.Nitro > 0.6f || p.NitroActive && p.Nitro > 0.1f;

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
            if (auto.brake > 0f) auto.throttle = 0f;
        }
    }
}
