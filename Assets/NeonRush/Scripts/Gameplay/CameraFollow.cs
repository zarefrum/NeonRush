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

        public enum Mode { Chase, Far, Hood }

        public Volume volume;
        public float baseFov = 60f;
        public float maxFov = 75f;
        public float nitroFovBonus = 7f;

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

        void Awake()
        {
            I = this;
            _cam = GetComponent<Camera>();
            _cam.farClipPlane = 1500f;
            _cam.nearClipPlane = 0.1f;
        }

        void Start()
        {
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

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        void LateUpdate()
        {
            var p = PlayerCarController.I;
            var gm = GameManager.I;
            if (p == null) return;
            var state = gm != null ? gm.State : GameState.Racing;
            float dt = Time.unscaledDeltaTime;

            if (state == GameState.Racing && GameInput.CameraPressed)
                CurrentMode = (Mode)(((int)CurrentMode + 1) % 3);

            Vector3 car = p.transform.position;
            float speedN = Mathf.InverseLerp(60f, 300f, p.SpeedKmh);
            float targetFov = Mathf.Lerp(baseFov, maxFov, speedN) + (p.NitroActive ? nitroFovBonus : 0f);

            switch (state)
            {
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
                    _camX = Mathf.Lerp(_camX, p.X, 1f - Mathf.Exp(-7f * dt));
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
                            offset = new Vector3(0, 1.95f, -6.3f - speedN * 1.2f - (p.NitroActive ? 0.8f : 0f));
                            lookAhead = new Vector3(0, 1.15f, 8f);
                            break;
                    }
                    var basePos = new Vector3(CurrentMode == Mode.Hood ? p.X : _camX, 0, car.z);
                    transform.position = basePos + offset;
                    var lookPoint = new Vector3(Mathf.Lerp(_camX, p.X, 0.6f), 0, car.z) + lookAhead;
                    transform.rotation = Quaternion.LookRotation(lookPoint - transform.position);
                    // лёгкий наклон горизонта в повороте
                    transform.rotation *= Quaternion.Euler(0, 0, -p.LateralVelocity * 0.25f);

                    if (state == GameState.Racing && p.SpeedKmh > 180f)
                        _shake = Mathf.Max(_shake, (p.SpeedKmh - 180f) / 140f * 0.06f);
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
                float target = p.NitroActive ? 0.75f : 0.06f + speedN * 0.15f;
                _ca.intensity.value = Mathf.Lerp(_ca.intensity.value, target, 1f - Mathf.Exp(-6f * dt));
            }
            if (_mb != null)
                _mb.intensity.value = state == GameState.Racing ? Mathf.Lerp(0.05f, 0.45f, speedN) + (p.NitroActive ? 0.2f : 0f) : 0.05f;
            if (_ld != null)
            {
                float target = p.NitroActive ? -0.18f : 0f;
                _ld.intensity.value = Mathf.Lerp(_ld.intensity.value, target, 1f - Mathf.Exp(-5f * dt));
            }
        }
    }
}
