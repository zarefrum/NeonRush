using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Машина игрока. Аркадное управление: без настоящей физики, машина плавно смещается
    /// между полосами, кренится и поворачивает нос. На скорости руль чуть менее чувствительный.
    /// </summary>
    public class PlayerCarController : MonoBehaviour
    {
        public static PlayerCarController I { get; private set; }

        [Header("Скорость")]
        public float maxSpeedKmh = 220f;
        [Tooltip("Ускорение на низкой скорости, м/с². 9.3 ≈ 0–100 за 3 секунды")]
        public float acceleration = 9.3f;
        public float brakeDecel = 34f;
        public float coastDecel = 2.5f;
        [Tooltip("Пока зажат тормоз, можно сбросить скорость ниже минимальной — до этой, км/ч")]
        public float brakeFloorKmh = 45f;

        [Header("Минимальная скорость (растёт со сложностью)")]
        public float startMinKmh = 70f;
        public float minKmhPerLevel = 10f;
        public float minKmhCap = 150f;

        [Header("Руль")]
        public float steerSpeedLow = 11f;   // м/с вбок на малой скорости
        public float steerSpeedHigh = 9.5f; // м/с вбок на максимальной
        public float steerResponse = 60f;   // как быстро набирается боковая скорость, м/с²
        [Tooltip("Во сколько раз быстрее машина выпрямляется или перекладывается в другую сторону")]
        public float steerReturnBoost = 2.2f;

        [Header("Столкновения")]
        [Tooltip("С этой скорости удар — авария. Ниже — касание: искры, отскок, потеря скорости")]
        public float crashSpeedKmh = 250f;

        // Сцена хранит старые значения полей. Если она собрана до v5 — подставляем новые настройки в Awake.
        [SerializeField, HideInInspector] int tuningVersion;
        const int TuningVersion = 5;

        [Header("Нитро")]
        public float nitroBoost = 0.3f;     // +30% к максимальной скорости
        public float nitroDrainPerSec = 0.22f;

        public float SpeedMs { get; private set; }
        public float SpeedKmh => SpeedMs * RoadConfig.MsToKmh;
        public float MaxReachedKmh { get; private set; }
        public float Nitro { get; private set; } = 0.35f;
        public bool NitroActive { get; private set; }
        public double Distance { get; private set; }
        public bool CleanDrive { get; private set; } = true;
        public float LateralVelocity => _latVel;
        public float X => _x;
        public float Z => _z;
        public CarSize Size => _vis.size;
        public bool IsCrashed => _crashed;
        public int Gear
        {
            get
            {
                float k = SpeedKmh;
                if (k < 40) return 1;
                if (k < 75) return 2;
                if (k < 115) return 3;
                if (k < 160) return 4;
                if (k < 210) return 5;
                return 6;
            }
        }

        CarVisual _vis;
        float _x, _z, _latVel;
        float _yaw, _roll, _pitch;
        bool _crashed;
        float _crashSpin;
        float _scrapeCooldown;

        GameObject _car;

        /// <summary>Сколько машин можно выбрать в гараже.</summary>
        public static int CarCount => ModelLibrary.HasPlayers ? ModelLibrary.I.players.Count : 1;

        /// <summary>Название выбранной машины (для меню).</summary>
        public string CarName
        {
            get
            {
                if (!ModelLibrary.HasPlayers) return "NEON GT";
                return ModelLibrary.I.players[CarIndex].display;
            }
        }

        public int CarIndex => Mathf.Clamp(SaveSystem.Data.carIndex, 0, CarCount - 1);

        void Awake()
        {
            I = this;
            ApplyTuningUpgrade();
            BuildCar();

            _x = RoadConfig.LaneX(1);
            _z = 0f;
            transform.SetPositionAndRotation(new Vector3(_x, 0, _z), Quaternion.identity);
        }

        void ApplyTuningUpgrade()
        {
            if (tuningVersion >= TuningVersion) return;
            brakeDecel = 34f;
            brakeFloorKmh = 45f;
            steerSpeedLow = 11f;
            steerSpeedHigh = 9.5f;
            steerResponse = 60f;
            steerReturnBoost = 2.2f;
            crashSpeedKmh = 250f;
            tuningVersion = TuningVersion;
        }

        void BuildCar()
        {
            if (_car != null) Destroy(_car);
            _car = ModelLibrary.HasPlayers
                ? CarBuilder.BuildModel(ModelLibrary.I.players[CarIndex], null)
                : CarBuilder.Build(CarKind.Sport, NeonMaterials.I.playerPaint);
            _car.name = "PlayerCar";
            _car.transform.SetParent(transform, false);
            _vis = _car.GetComponent<CarVisual>();
            CarBuilder.AddFlames(_vis);
            AddCarLights(_car.transform);
        }

        /// <summary>Выбор машины в меню: dir = -1 / +1.</summary>
        public void CycleCar(int dir)
        {
            int n = CarCount;
            if (n <= 1) return;
            SaveSystem.Data.carIndex = ((CarIndex + dir) % n + n) % n;
            SaveSystem.Save();
            BuildCar();
        }

        /// <summary>Фары (свет на дорогу) и мягкая подсветка сверху, чтобы машину было видно ночью.</summary>
        static void AddCarLights(Transform car)
        {
            var head = new GameObject("Headlights");
            head.transform.SetParent(car, false);
            head.transform.localPosition = new Vector3(0f, 0.9f, 2.2f);
            head.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            var hl = head.AddComponent<Light>();
            hl.type = LightType.Spot;
            hl.color = new Color(1f, 0.95f, 0.85f);
            hl.range = 45f;
            hl.spotAngle = 70f;
            hl.innerSpotAngle = 35f;
            hl.intensity = 6f;
            hl.shadows = LightShadows.None;

            var top = new GameObject("BodyLight");
            top.transform.SetParent(car, false);
            top.transform.localPosition = new Vector3(0f, 3.2f, -2.5f);
            var tl = top.AddComponent<Light>();
            tl.type = LightType.Point;
            tl.color = new Color(1f, 0.8f, 0.95f);
            tl.range = 9f;
            tl.intensity = 3f;
            tl.shadows = LightShadows.None;
        }

        void OnEnable() => WorldShift.OnShift += Shift;
        void OnDisable() => WorldShift.OnShift -= Shift;

        void Shift(float dz) => _z -= dz;

        public float MinSpeedKmh
        {
            get
            {
                var gm = GameManager.I;
                int level = gm != null ? gm.Difficulty : 0;
                return Mathf.Min(minKmhCap, startMinKmh + minKmhPerLevel * level);
            }
        }

        public void AddNitro(float amount) => Nitro = Mathf.Clamp01(Nitro + amount);

        void Update()
        {
            float dt = Time.deltaTime;
            var state = GameManager.I != null ? GameManager.I.State : GameState.Racing;

            switch (state)
            {
                case GameState.Racing:
                    Drive(dt);
                    break;
                case GameState.Crashed:
                case GameState.Results:
                    CrashSlide(dt);
                    break;
                default:
                    // меню и отсчёт — стоим на месте
                    SpeedMs = 0f;
                    break;
            }

            if (_z > WorldShift.Threshold && !_crashed)
                WorldShift.Shift(WorldShift.Threshold);

            ApplyTransform(dt);
        }

        void Drive(float dt)
        {
            float throttle = GameInput.Throttle;
            float brake = GameInput.Brake;
            float steer = GameInput.Steer;

            // --- нитро ---
            bool wantNitro = GameInput.Nitro;
            if (wantNitro && (NitroActive ? Nitro > 0f : Nitro >= 0.15f))
            {
                NitroActive = true;
                Nitro = Mathf.Max(0f, Nitro - nitroDrainPerSec * dt);
                if (Nitro <= 0f) NitroActive = false;
            }
            else NitroActive = false;

            // --- скорость ---
            float vMax = maxSpeedKmh * (NitroActive ? 1f + nitroBoost : 1f) * RoadConfig.KmhToMs;
            float vMin = MinSpeedKmh * RoadConfig.KmhToMs;
            float v = SpeedMs;

            if (NitroActive)
            {
                v += acceleration * 1.5f * dt;
            }
            else if (throttle > 0.01f)
            {
                float k = Mathf.Clamp01(v / vMax);
                v += acceleration * throttle * (1f - k * k * 0.85f) * dt;
            }

            bool braking = brake > 0.01f;
            if (braking)
            {
                // на высокой скорости тормоз чуть злее: 250 → 100 км/ч примерно за секунду
                float k = 1f + 0.35f * Mathf.Clamp01(v / vMax);
                v -= brakeDecel * brake * k * dt;
                // пока тормоз зажат, можно уйти ниже минимальной скорости, но не до нуля
                float floor = Mathf.Min(vMin, brakeFloorKmh * RoadConfig.KmhToMs);
                if (v < floor) v = floor;
            }
            else if (throttle <= 0.01f && !NitroActive)
            {
                if (v > vMin) v -= coastDecel * dt;
            }

            // отпустил тормоз ниже минимальной — машина сама подтягивается (раннер не останавливается)
            if (!braking && v < vMin) v = Mathf.Min(vMin, v + acceleration * 0.8f * dt);
            // после нитро — плавно возвращаемся к обычному максимуму
            if (v > vMax) v = Mathf.Max(vMax, v - 7f * dt);

            SpeedMs = Mathf.Max(0f, v);
            MaxReachedKmh = Mathf.Max(MaxReachedKmh, SpeedKmh);

            // --- руль ---
            float speedN = Mathf.InverseLerp(20f, maxSpeedKmh * RoadConfig.KmhToMs, SpeedMs);
            float maxLat = Mathf.Lerp(steerSpeedLow, steerSpeedHigh, speedN);
            float targetLat = steer * maxLat;
            // выпрямление и перекладка в другую сторону — быстрее, чем набор: машина не «плывёт»
            bool settling = Mathf.Abs(targetLat) < Mathf.Abs(_latVel) || targetLat * _latVel < 0f;
            float resp = steerResponse * (settling ? steerReturnBoost : 1f);
            _latVel = Mathf.MoveTowards(_latVel, targetLat, resp * dt);
            _x += _latVel * dt;

            float half = Size.width * 0.5f;
            float minX = 0.32f + half;
            float maxX = RoadConfig.SideBarrierX - 0.22f - half;
            _scrapeCooldown -= dt;
            if (_x < minX || _x > maxX)
            {
                _x = Mathf.Clamp(_x, minX, maxX);
                _latVel = 0f;
                SpeedMs *= 1f - 0.35f * dt; // трение об отбойник
                if (_scrapeCooldown <= 0f)
                {
                    _scrapeCooldown = 0.25f;
                    CleanDrive = false;
                    Effects.Sparks(new Vector3(_x < RoadConfig.SideBarrierX / 2f ? _x - half : _x + half, 0.5f, _z + 1f), 12);
                    CameraFollow.I?.Shake(0.15f);
                }
            }

            _z += SpeedMs * dt;
            Distance += SpeedMs * dt;
        }

        void CrashSlide(float dt)
        {
            SpeedMs = Mathf.MoveTowards(SpeedMs, 0f, 16f * dt);
            _latVel = Mathf.MoveTowards(_latVel, 0f, 6f * dt);
            _crashSpin = Mathf.MoveTowards(_crashSpin, 0f, 300f * dt);
            _yaw += _crashSpin * dt;
            _x = Mathf.Clamp(_x + _latVel * dt, 1.2f, RoadConfig.SideBarrierX - 1.2f);
            _z += SpeedMs * dt;
            NitroActive = false;
        }

        /// <summary>
        /// Касание бортом: машину отталкивает в сторону от другой, она немного теряет скорость.
        /// pushX — на сколько сдвинуть (со знаком), чтобы машины перестали пересекаться.
        /// </summary>
        public void SideBump(float pushX)
        {
            if (_crashed) return;
            float half = Size.width * 0.5f;
            _x = Mathf.Clamp(_x + pushX, 0.32f + half, RoadConfig.SideBarrierX - 0.22f - half);
            _latVel = Mathf.Sign(pushX) * 4.5f; // отскок
            SpeedMs *= 0.88f;
            NitroActive = false;
            CleanDrive = false;
        }

        /// <summary>
        /// Удар в корму машины впереди: встаём сразу за ней и сбрасываем скорость чуть ниже её.
        /// </summary>
        public void RearBump(float maxZ, float otherSpeedMs)
        {
            if (_crashed) return;
            if (_z > maxZ) _z = maxZ;
            SpeedMs = Mathf.Min(SpeedMs, Mathf.Max(0f, otherSpeedMs * 0.85f));
            NitroActive = false;
            CleanDrive = false;
        }

        /// <summary>Вызывается при столкновении с машиной трафика.</summary>
        public void Crash(float otherX)
        {
            if (_crashed) return;
            _crashed = true;
            CleanDrive = false;
            NitroActive = false;
            float side = Mathf.Sign(_x - otherX);
            if (side == 0f) side = Random.value < 0.5f ? -1f : 1f;
            _latVel = side * 7f;
            _crashSpin = side * Random.Range(260f, 420f);
            SpeedMs *= 0.65f;
        }

        void ApplyTransform(float dt)
        {
            transform.position = new Vector3(_x, 0f, _z);

            if (!_crashed)
            {
                float targetYaw = Mathf.Atan2(_latVel, Mathf.Max(SpeedMs, 6f)) * Mathf.Rad2Deg * 1.3f;
                _yaw = Mathf.Lerp(_yaw, targetYaw, 1f - Mathf.Exp(-12f * dt));
                _roll = Mathf.Lerp(_roll, Mathf.Clamp(-_latVel * 0.9f, -6f, 6f), 1f - Mathf.Exp(-8f * dt));
                float pitchTarget = GameInput.Brake > 0.1f ? 1.2f : (GameInput.Throttle > 0.1f || NitroActive ? -0.8f : 0f);
                if (GameManager.I != null && GameManager.I.State != GameState.Racing) pitchTarget = 0f;
                _pitch = Mathf.Lerp(_pitch, pitchTarget, 1f - Mathf.Exp(-5f * dt));
            }
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _vis.body.localRotation = Quaternion.Euler(_pitch, 0f, _roll);
            _vis.SpinWheels(SpeedMs);

            // огонь нитро
            if (_vis.flames != null)
            {
                foreach (var f in _vis.flames)
                {
                    f.gameObject.SetActive(NitroActive);
                    if (NitroActive)
                    {
                        float len = 0.7f + Mathf.PerlinNoise(Time.time * 25f, f.localPosition.x * 10f) * 0.9f;
                        f.localScale = new Vector3(0.22f, 0.22f, len);
                        var p = f.localPosition;
                        p.z = -Size.length / 2f - len * 0.4f;
                        f.localPosition = p;
                    }
                }
            }
        }
    }
}
