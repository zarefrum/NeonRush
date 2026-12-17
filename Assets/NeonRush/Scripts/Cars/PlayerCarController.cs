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
        public float brakeDecel = 36f;
        public float coastDecel = 2.5f;

        [Header("Руль")]
        public float steerSpeedLow = 14f;   // м/с вбок на малой скорости
        public float steerSpeedHigh = 12.5f; // м/с вбок на максимальной
        [Tooltip("Как быстро руль выкручивается / возвращается / перекладывается, долей в секунду")]
        public float steerIn = 9f;
        public float steerOut = 13f;
        public float steerCounter = 20f;
        [Tooltip("Насколько быстро машина слушается руля")]
        public float steerGrip = 22f;

        [Header("Нитро")]
        public float nitroBoost = 0.6f;     // +60% к максимальной скорости
        [Tooltip("Во сколько раз нитро разгоняет сильнее обычного газа")]
        public float nitroAccel = 2.6f;
        public float nitroDrainPerSec = 0.1f; // полный бак — 10 секунд

        public float SpeedMs { get; private set; }
        public float SpeedKmh => SpeedMs * RoadConfig.MsToKmh;
        public float MaxReachedKmh { get; private set; }
        public float Nitro { get; private set; } = 0.6f;
        /// <summary>На сколько секунд хватит нитро.</summary>
        public float NitroSeconds => Nitro / nitroDrainPerSec;
        public bool NitroActive { get; private set; }
        public double Distance { get; private set; }
        bool _clean = true;
        double _cleanFrom;
        public bool CleanDrive
        {
            get => _clean;
            private set { _clean = value; if (!value) _cleanFrom = Distance; }
        }
        /// <summary>Самый длинный кусок без касаний, метры (для задания дня).</summary>
        public float BestCleanM { get; private set; }
        public float LateralVelocity => _latVel;
        public float X => _x;
        public float Z => _z;
        /// <summary>Где машина на «прямой» дороге (x вбок, z вдоль). В обычных режимах совпадает с положением в мире.</summary>
        public Vector3 StraightPos => new Vector3(_x, 0f, _z);

        /// <summary>Насколько поворот кольца тянет машину наружу (м/с бокового сноса на v²/R).</summary>
        public const float CornerPush = 0.3f;
        const float RingNitroPerSec = 0.045f;

        /// <summary>Перевод точки прямой дороги в мир (на кольце — на кольцо).</summary>
        static Vector3 W(Vector3 v) => RingTrack.Active != null ? RingTrack.Active.ToWorld(v) : v;

        /// <summary>Поставить машину на место (старт гонки, возврат на трассу).</summary>
        public void Place(float x, float z)
        {
            _x = x;
            _z = z;
            _latVel = 0f;
            _yaw = 0f;
            _wheel = 0f;
            SpeedMs = 0f;
            ApplyTransform(0f);
        }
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

        /// <summary>Обороты мотора, тысяч в минуту. Растут внутри передачи и падают при переключении.</summary>
        public float Rpm { get; private set; } = 1f;
        /// <summary>Когда был последний удар (Time.time) — для лампочки на приборке.</summary>
        public float LastHit { get; private set; } = -99f;

        static readonly float[] GearLo = { 0f, 40f, 75f, 115f, 160f, 210f };
        static readonly float[] GearHi = { 40f, 75f, 115f, 160f, 210f, 390f };

        void UpdateRpm(GameState state, float dt)
        {
            int g = Gear;
            float u = Mathf.Clamp01((SpeedKmh - GearLo[g - 1]) / (GearHi[g - 1] - GearLo[g - 1]));
            float target = g == 1 ? Mathf.Lerp(1.0f, 7.6f, u) : Mathf.Lerp(4.0f, 8.4f, u);
            if (NitroActive) target += 0.25f;
            if (state == GameState.Countdown) target = 1f + 5f * GameInput.Throttle; // на старте можно погазовать
            else if (state == GameState.Racing && GameInput.Throttle < 0.05f && !NitroActive) target = Mathf.Max(1f, target - 0.7f);
            if (g == 6 && u > 0.92f) target += Mathf.Sin(Time.time * 55f) * 0.08f; // упёрлись в отсечку
            Rpm = Mathf.Lerp(Rpm, Mathf.Clamp(target, 0f, 9f), 1f - Mathf.Exp(-(target < Rpm ? 22f : 14f) * dt));
        }

        void Jolt(float side, float power)
        {
            LastHit = Time.time;
            CameraFollow.I?.HeadHit(side, power);
            GameInput.Rumble(0.25f + power * 0.6f, 0.12f + power * 0.25f);
        }

        CarVisual _vis;
        float _x, _z, _latVel;
        float _wheel, _hold; // положение руля -1..1 и сколько секунд его держат
        /// <summary>Положение руля: -1 влево до упора, +1 вправо.</summary>
        public float Wheel => _wheel;
        float _yaw, _roll, _pitch;
        bool _crashed;
        float _crashSpin;
        float _scrapeCooldown;

        GameObject _car;

        /// <summary>Сколько машин можно выбрать в гараже.</summary>
        public static int CarCount => ModelLibrary.HasPlayers ? Garage.OwnedCount : 1;

        /// <summary>Название выбранной машины (для меню).</summary>
        public string CarName
        {
            get
            {
                if (!ModelLibrary.HasPlayers) return "NEON GT";
                return Garage.Current.name;
            }
        }

        /// <summary>Огонь и остальные эффекты нитро.</summary>
        public NitroFx Fx { get; private set; }

        /// <summary>Салон (вид от первого лица).</summary>
        public Cockpit Cockpit { get; private set; }
        float _speedFactor = 1f, _accelFactor = 1f, _gripFactor = 1f, _brakeFactor = 1f;
        public float TopSpeedKmh => maxSpeedKmh * _speedFactor;

        void Awake()
        {
            I = this;
            BuildCar();

            _x = RoadConfig.LaneX(1);
            _z = 0f;
            transform.SetPositionAndRotation(new Vector3(_x, 0, _z), Quaternion.identity);
        }

        void BuildCar()
        {
            if (_car != null) Destroy(_car);
            var gc = ModelLibrary.HasPlayers ? Garage.Current : null;
            _speedFactor = gc != null ? gc.speed : 1f;
            _accelFactor = gc != null ? gc.accel : 1f;
            _gripFactor = gc != null ? 1f + (gc.grip - 1f) * 0.6f : 1f;
            _brakeFactor = gc != null ? gc.brake : 1f;
            _car = gc != null
                ? CarPaint.Build(gc, Garage.PaintOf(gc))
                : CarBuilder.Build(CarKind.Sport, NeonMaterials.I.playerPaint);
            _car.name = "PlayerCar";
            _car.transform.SetParent(transform, false);
            _vis = _car.GetComponent<CarVisual>();
            Fx = NitroFx.Attach(_vis, gc != null ? gc.model.id : "");
            if (!Modes.Day) AddCarLights(_car.transform);
            Cockpit = Cockpit.Create(_vis, gc != null ? gc.model.id : "");
        }

        /// <summary>Выбор машины в меню: dir = -1 / +1.</summary>
        public void CycleCar(int dir)
        {
            int n = CarCount;
            if (n <= 1) return;
            Garage.Cycle(dir);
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

        /// <summary>Пересобрать машину (выпала новая из кейса, вошли под другим ником).</summary>
        public void Rebuild() => BuildCar();

        /// <summary>Левая граница дороги: отбойник посередине, а в режиме «Встречка» — край встречной.</summary>
        static float LeftEdge => Modes.OncomingRoad || Modes.Ring ? -RoadConfig.SideBarrierX + 0.22f : 0.32f;

        /// <summary>Мгновенно сбросить часть скорости (keep — какая доля останется).</summary>
        public void Slow(float keep) => SpeedMs *= keep;

        /// <summary>Чиркнули бортом: отскок в сторону и небольшая потеря скорости.</summary>
        public void Scrape(float side, float push, float keep)
        {
            _x += side * push;
            _latVel = side * 3.5f;
            SpeedMs *= keep;
            CleanDrive = false;
            if (push > 0.04f || keep < 1f) Jolt(side, keep < 0.9f ? 0.8f : 0.4f);
        }

        /// <summary>Догнали машину: прижимаемся за ней и едем чуть медленнее неё.</summary>
        public void Bump(float maxZ, float speedMs)
        {
            _z = Mathf.Min(_z, maxZ);
            if (SpeedMs - speedMs > 2f) Jolt(0f, Mathf.InverseLerp(0f, 25f, SpeedMs - speedMs));
            SpeedMs = Mathf.Min(SpeedMs, Mathf.Max(0f, speedMs));
            CleanDrive = false;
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

            if (_z > WorldShift.Threshold && !_crashed && RingTrack.Active == null)
                WorldShift.Shift(WorldShift.Threshold);

            UpdateRpm(state, dt);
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
            else
            {
                NitroActive = false;
                // на кольце нет трафика и обгонов — нитро само копится: полный бак примерно за 22 секунды
                if (RingTrack.Active != null) Nitro = Mathf.Min(1f, Nitro + RingNitroPerSec * dt);
            }

            // --- скорость ---
            float vMax = TopSpeedKmh * (NitroActive ? 1f + nitroBoost : 1f) * RoadConfig.KmhToMs;
            float v = SpeedMs;

            if (NitroActive)
            {
                // раньше нитро разгоняло выше предела
                if (v < vMax) v = Mathf.Min(vMax, v + acceleration * _accelFactor * nitroAccel * dt);
            }
            else if (throttle > 0.01f)
            {
                float k = Mathf.Clamp01(v / vMax);
                v += acceleration * _accelFactor * throttle * (1f - k * k * 0.85f) * dt;
            }

            if (brake > 0.01f) v -= brakeDecel * _brakeFactor * brake * dt;
            else if (throttle <= 0.01f && !NitroActive)
            {
                v -= coastDecel * dt;
            }

            // после нитро — плавно возвращаемся к обычному максимуму
            if (v > vMax) v = Mathf.Max(vMax, v - 7f * dt);

            SpeedMs = Mathf.Max(0f, v);
            MaxReachedKmh = Mathf.Max(MaxReachedKmh, SpeedKmh);

            // --- руль ---
            float speedN = Mathf.InverseLerp(20f, maxSpeedKmh * RoadConfig.KmhToMs, SpeedMs);
            float maxLat = Mathf.Lerp(steerSpeedLow, steerSpeedHigh, speedN);
            maxLat = Mathf.Min(maxLat * _gripFactor, SpeedMs * 0.42f); // стоя на месте вбок не поедешь

            // Руль выкручивается не мгновенно, но быстро; назад возвращается быстрее, перекладка — ещё быстрее.
            // Короткое нажатие даёт точный небольшой сдвиг, удержание — резкий уход в сторону.
            float sens = 1f + 0.15f * SaveSystem.Data.steerSens;
            bool counter = steer * _wheel < -0.001f;
            float rate = counter ? steerCounter : Mathf.Abs(steer) > Mathf.Abs(_wheel) ? steerIn : steerOut;
            _wheel = Mathf.MoveTowards(_wheel, steer, rate * sens * dt);
            _hold = Mathf.Abs(steer) < 0.05f || counter ? 0f : _hold + dt;
            float punch = Mathf.Lerp(0.72f, 1.12f, Mathf.Clamp01(_hold / 0.35f));
            float want = _wheel * punch * maxLat * sens;
            // на повороте кольца машину тянет наружу: чем быстрее, тем сильнее (v²/R)
            if (RingTrack.Active != null) want -= SpeedMs * SpeedMs * RingTrack.Active.Curvature(_z) * CornerPush;
            _latVel = Mathf.Lerp(_latVel, want, 1f - Mathf.Exp(-steerGrip * sens * dt));
            if (Mathf.Abs(steer) < 0.05f && Mathf.Abs(_latVel) < 0.05f) _latVel = 0f;
            _x += _latVel * dt;

            float half = Size.width * 0.5f;
            float minX = LeftEdge + half;
            float maxX = RoadConfig.SideBarrierX - 0.22f - half;
            _scrapeCooldown -= dt;
            if (_x < minX || _x > maxX)
            {
                _x = Mathf.Clamp(_x, minX, maxX);
                _latVel = 0f;
                _hold = 0f;
                SpeedMs *= 1f - 0.35f * dt; // трение об отбойник
                if (_scrapeCooldown <= 0f)
                {
                    _scrapeCooldown = 0.25f;
                    CleanDrive = false;
                    Jolt(_x < (minX + maxX) / 2f ? 1f : -1f, 0.2f);
                    SoundFx.I?.Hit(0.15f);
                    Effects.Sparks(W(new Vector3(_x < (minX + maxX) / 2f ? _x - half : _x + half, 0.5f, _z + 1f)), 12);
                    CameraFollow.I?.Shake(0.15f);
                }
            }

            _z += SpeedMs * dt;
            Distance += SpeedMs * dt;
            BestCleanM = Mathf.Max(BestCleanM, (float)(Distance - _cleanFrom));
        }

        void CrashSlide(float dt)
        {
            SpeedMs = Mathf.MoveTowards(SpeedMs, 0f, 16f * dt);
            _latVel = Mathf.MoveTowards(_latVel, 0f, 6f * dt);
            _crashSpin = Mathf.MoveTowards(_crashSpin, 0f, 300f * dt);
            _yaw += _crashSpin * dt;
            _x = Mathf.Clamp(_x + _latVel * dt, LeftEdge + 1f, RoadConfig.SideBarrierX - 1.2f);
            _z += SpeedMs * dt;
            NitroActive = false;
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
            GameInput.Rumble(1f, 0.6f);
        }

        void ApplyTransform(float dt)
        {
            transform.position = W(new Vector3(_x, 0f, _z));

            if (!_crashed)
            {
                // нос поворачивает первым (от руля), а не догоняет уже сдвинувшуюся машину
                float lead = Mathf.Lerp(_latVel, _wheel * steerSpeedHigh, 0.45f);
                float targetYaw = Mathf.Atan2(lead, Mathf.Max(SpeedMs, 16f)) * Mathf.Rad2Deg * 1.45f;
                _yaw = Mathf.Lerp(_yaw, targetYaw, 1f - Mathf.Exp(-20f * dt));
                // кузов кренится наружу поворота
                _roll = Mathf.Lerp(_roll, Mathf.Clamp(_latVel * 0.32f, -4f, 4f), 1f - Mathf.Exp(-9f * dt));
                float pitchTarget = GameInput.Brake > 0.1f && SpeedMs > 1f ? 1.6f : (GameInput.Throttle > 0.1f || NitroActive ? -0.8f : 0f);
                if (GameManager.I != null && GameManager.I.State != GameState.Racing) pitchTarget = 0f;
                _pitch = Mathf.Lerp(_pitch, pitchTarget, 1f - Mathf.Exp(-5f * dt));
            }
            transform.rotation = (RingTrack.Active != null ? RingTrack.Active.RotAt(_z) : Quaternion.identity) * Quaternion.Euler(0f, _yaw, 0f);
            _vis.body.localRotation = Quaternion.Euler(_pitch, 0f, _roll);
            _vis.steerAngle = _crashed ? 0f : _wheel * Mathf.Lerp(24f, 9f, Mathf.InverseLerp(5f, 45f, SpeedMs));
            _vis.SpinWheels(SpeedMs);
            var gs = GameManager.I != null ? GameManager.I.State : GameState.Racing;
            _vis.SetBrake(gs == GameState.Racing ? Mathf.Clamp01(GameInput.Brake * 1.5f) : gs == GameState.Countdown ? 1f : 0f);
        }
    }
}
