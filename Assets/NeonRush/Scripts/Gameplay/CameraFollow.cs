using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeonRush
{
    /// <summary>
    /// Камера: сзади-сверху, FOV растёт со скоростью (60° → 75°), тряска на скорости и при near miss,
    /// три вида (C), облёт машины в меню и кинематографичный ракурс при аварии.
    /// Также управляет эффектами пост-обработки (хроматическая аберрация на нитро, размытие).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        public static CameraFollow I { get; private set; }

        public enum Mode { Chase, Far, Hood, Cockpit }

        public Volume volume;
        public float baseFov = 60f;
        public float maxFov = 75f;
        public float nitroFovBonus = 13f;

        public Mode CurrentMode { get; private set; } = Mode.Chase;

        Camera _cam;
        float _camX;
        float _shake;
        float _orbit;
        Vector3 _crashCamPos;
        bool _crashCamSet;
        ChromaticAberration _ca;
        MotionBlur _mb;
        LensDistortion _ld;

        // голова водителя: сдвиг и наклоны (только для вида из салона)
        Vector3 _head, _hit, _hitVel;
        float _lookYaw, _lookRoll, _lookPitch, _prevSpeed, _accel;

        /// <summary>Камера сейчас внутри салона.</summary>
        public bool Inside { get; private set; }

        /// <summary>Толчок головы от удара: side −1..1 (0 — удар спереди), power 0..1.</summary>
        public void HeadHit(float side, float power)
        {
            _hitVel += new Vector3(-side * 0.9f, -0.25f, side == 0f ? 1.1f : 0.35f) * Mathf.Clamp01(power);
        }

        void Awake()
        {
            I = this;
            _cam = GetComponent<Camera>();
            _cam.farClipPlane = 1500f;
            _cam.nearClipPlane = 0.1f;
        }

        void Start()
        {
            CurrentMode = (Mode)(((SaveSystem.Data.camera % 4) + 4) % 4);
            if (volume != null && volume.profile != null)
            {
                volume.profile.TryGet(out _ca);
                volume.profile.TryGet(out _mb);
                volume.profile.TryGet(out _ld);
            }
            var p = PlayerCarController.I;
            if (p != null) _camX = p.X;
        }

        void OnEnable() => WorldShift.OnShift += Shift;
        void OnDisable() => WorldShift.OnShift -= Shift;

        void Shift(float dz)
        {
            transform.position -= new Vector3(0, 0, dz);
            _crashCamPos.z -= dz;
        }

        public void Set(Mode m) => CurrentMode = m;

        /// <summary>Включили нитро: толчок назад и тряска.</summary>
        public void NitroKick()
        {
            _kick = 1f;
            _hitVel += new Vector3(0f, 0.1f, -0.7f);
            Shake(0.35f);
        }

        float _kick;

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        void LateUpdate()
        {
            var p = PlayerCarController.I;
            var gm = GameManager.I;
            if (p == null) return;
            var state = gm != null ? gm.State : GameState.Racing;
            float dt = Time.unscaledDeltaTime;

            if (state == GameState.Racing && GameInput.CameraPressed)
            {
                CurrentMode = (Mode)(((int)CurrentMode + 1) % 4);
                SaveSystem.Data.camera = (int)CurrentMode;
                SaveSystem.Save();
            }

            // салон виден только изнутри; при аварии и в меню камера снаружи
            bool inside = CurrentMode == Mode.Cockpit && p.Cockpit != null &&
                          (state == GameState.Racing || state == GameState.Countdown || state == GameState.Paused);
            bool back = state == GameState.Racing && GameInput.LookBack;
            if (back) inside = false;
            Inside = inside;
            if (p.Cockpit != null) p.Cockpit.SetInside(inside);
            _cam.nearClipPlane = inside ? 0.03f : 0.1f;
            if (dt > 1e-4f)
            {
                _accel = Mathf.Lerp(_accel, Mathf.Clamp((p.SpeedMs - _prevSpeed) / dt, -40f, 15f), 1f - Mathf.Exp(-9f * dt));
                _prevSpeed = p.SpeedMs;
            }

            _kick = Mathf.MoveTowards(_kick, 0f, dt * 2.2f);
            Vector3 car = p.StraightPos; // считаем на «прямой» дороге; на кольце в конце переводим в мир
            var ring = RingTrack.Active;
            float speedN = Mathf.InverseLerp(60f, 300f, p.SpeedKmh);
            float targetFov = Mathf.Lerp(baseFov, maxFov, speedN) + (p.NitroActive ? nitroFovBonus : 0f) + _kick * 8f;

            // на кольце аварий нет, а после финиша камера едет за машиной как обычно
            var view = ring != null && (state == GameState.Crashed || state == GameState.Results) ? GameState.Racing : state;
            switch (view)
            {
                case GameState.Title when Showroom.I != null:
                    _cam.fieldOfView = targetFov = Showroom.I.Drive(transform, dt);
                    _cam.nearClipPlane = Showroom.I.Inside ? 0.03f : 0.1f;
                    break;
                case GameState.Title:
                {
                    _orbit += dt * 14f;
                    float a = _orbit * Mathf.Deg2Rad;
                    var pos = car + new Vector3(Mathf.Sin(a) * 8.5f, 2.6f, -Mathf.Cos(a) * 8.5f);
                    transform.position = pos;
                    transform.LookAt(car + Vector3.up * 0.7f);
                    targetFov = 50f;
                    break;
                }
                case GameState.Crashed:
                case GameState.Results:
                {
                    if (!_crashCamSet)
                    {
                        _crashCamSet = true;
                        float side = p.X > RoadConfig.LaneX(2) ? -1f : 1f;
                        _crashCamPos = car + new Vector3(side * 8f, 2.2f, 14f);
                        _shake = 0.6f;
                    }
                    transform.position = Vector3.Lerp(transform.position, _crashCamPos, 1f - Mathf.Exp(-6f * dt));
                    var look = Quaternion.LookRotation(car + Vector3.up * 0.6f - transform.position);
                    transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-10f * dt));
                    targetFov = 45f;
                    break;
                }
                default:
                {
                    _camX = Mathf.Lerp(_camX, p.X, 1f - Mathf.Exp(-11f * dt));
                    if (back)
                    {
                        // взгляд назад: с заднего бампера
                        var backPos = car + new Vector3(0f, Mathf.Clamp(p.Size.height * 0.8f, 1.1f, 2.4f), -p.Size.length / 2f - 0.15f);
                        transform.position = ring != null ? ring.ToWorld(backPos) : backPos;
                        transform.rotation = (ring != null ? ring.RotAt(car.z) : Quaternion.identity) * Quaternion.Euler(3f, 180f, 0f);
                        _cam.fieldOfView = targetFov = 62f;
                        break;
                    }
                    if (inside)
                    {
                        // тормоз тянет голову вперёд (до 3 см), газ — назад (до 2 см), поворот — вбок
                        var want = new Vector3(Mathf.Clamp(-p.LateralVelocity * 0.0016f, -0.02f, 0.02f), 0f,
                            _accel < 0f ? Mathf.Clamp(-_accel / 34f, 0f, 1f) * 0.03f : -Mathf.Clamp01(_accel / 10f) * 0.02f);
                        _head = Vector3.Lerp(_head, want, 1f - Mathf.Exp(-7f * dt));
                        // удар: короткий толчок и возврат примерно за 0,25 с
                        float h = Mathf.Min(dt, 0.02f);
                        _hitVel += (-_hit * 420f - _hitVel * 26f) * h;
                        _hit = Vector3.ClampMagnitude(_hit + _hitVel * h, 0.05f);

                        var br = p.Cockpit.BodyRotation;
                        transform.position = p.Cockpit.EyeWorld + br * (_head + _hit);
                        // взгляд доворачивает за рулём до 4°, горизонт валится не больше чем на 1,5°
                        _lookYaw = Mathf.Lerp(_lookYaw, p.Wheel * 4f, 1f - Mathf.Exp(-8f * dt));
                        _lookRoll = Mathf.Lerp(_lookRoll, Mathf.Clamp(Mathf.DeltaAngle(0f, br.eulerAngles.z) * 0.4f, -1.5f, 1.5f), 1f - Mathf.Exp(-9f * dt));
                        _lookPitch = Mathf.Lerp(_lookPitch, _accel < -8f ? 1.1f : 0f, 1f - Mathf.Exp(-6f * dt));
                        transform.rotation = Quaternion.Euler(3.5f + Mathf.DeltaAngle(0f, br.eulerAngles.x) * 0.6f + _lookPitch + _hit.z * 60f, br.eulerAngles.y + _lookYaw, _lookRoll - _hit.x * 40f);
                        targetFov = Mathf.Lerp(68f, 78f, speedN) + (p.NitroActive ? 7f : 0f) + _kick * 3f;
                        _shake = Mathf.Min(_shake, 0.02f);
                        if (state == GameState.Racing && p.SpeedKmh > 180f) _shake = Mathf.Max(_shake, 0.004f + Mathf.Min(1.2f, (p.SpeedKmh - 180f) / 110f) * 0.006f);
                        break;
                    }
                    Vector3 offset, lookAhead;
                    switch (CurrentMode)
                    {
                        case Mode.Far:
                            offset = new Vector3(0, 4.3f, -11.5f - speedN * 1.5f);
                            lookAhead = new Vector3(0, 1.0f, 9f);
                            break;
                        case Mode.Hood:
                            offset = new Vector3(0, 1.15f, 0.4f);
                            lookAhead = new Vector3(0, 1.0f, 25f);
                            break;
                        default:
                            offset = new Vector3(0, 1.95f, -6.3f - speedN * 1.2f - (p.NitroActive ? 0.5f : 0f) - _kick * 0.7f);
                            lookAhead = new Vector3(0, 1.15f, 8f);
                            break;
                    }
                    var basePos = new Vector3(CurrentMode == Mode.Hood ? p.X : _camX, 0, car.z);
                    var lookPoint = new Vector3(Mathf.Lerp(_camX, p.X, 0.6f), 0, car.z) + lookAhead;
                    if (ring != null)
                    {
                        // камера и точка, куда она смотрит, ставятся на кольцо — в повороте камера едет по дуге за машиной
                        transform.position = ring.ToWorld(basePos + offset);
                        transform.rotation = Quaternion.LookRotation(ring.ToWorld(lookPoint) - transform.position);
                    }
                    else
                    {
                        transform.position = basePos + offset;
                        transform.rotation = Quaternion.LookRotation(lookPoint - transform.position);
                    }
                    // лёгкий наклон горизонта в повороте
                    transform.rotation *= Quaternion.Euler(0, 0, -p.LateralVelocity * 0.16f);

                    if (state == GameState.Racing && p.SpeedKmh > 180f)
                        _shake = Mathf.Max(_shake, Mathf.Min(1.2f, (p.SpeedKmh - 180f) / 140f) * 0.06f);
                    break;
                }
            }

            // тряска
            if (_shake > 0.001f)
            {
                float t = Time.unscaledTime * 30f;
                var off = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * _shake;
                transform.position += transform.rotation * off;
                _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.2f);
            }

            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 1f - Mathf.Exp(-4f * dt));

            // пост-эффекты
            if (_ca != null)
            {
                float target = p.NitroActive ? 0.32f : 0.06f + speedN * 0.15f;
                _ca.intensity.value = Mathf.Lerp(_ca.intensity.value, target, 1f - Mathf.Exp(-6f * dt));
            }
            if (_mb != null && inside) _mb.intensity.value = 0f; // иначе смазывается торпедо
            else if (_mb != null)
                _mb.intensity.value = state == GameState.Racing ? Mathf.Lerp(0.05f, 0.45f, speedN) * Mathf.Min(1f, 200f / Mathf.Max(1f, p.SpeedKmh)) * (p.NitroActive ? 0.3f : 1f) : 0.05f; // на нитро смаз почти убран: видно огонь и машину
            if (_ld != null)
            {
                float target = p.NitroActive ? -0.2f : 0f;
                _ld.intensity.value = Mathf.Lerp(_ld.intensity.value, target, 1f - Mathf.Exp(-5f * dt));
            }
        }
    }
}
