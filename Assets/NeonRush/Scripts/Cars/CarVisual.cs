using UnityEngine;

namespace NeonRush
{
    /// <summary>Детали машины, которые нужно трогать из кода (поворотники, огонь нитро, кузов для крена).</summary>
    public class CarVisual : MonoBehaviour
    {
        public Transform body;
        public Renderer[] leftIndicators;
        public Renderer[] rightIndicators;
        public Transform[] flames;
        public Transform[] wheels;
        public CarSize size;

        [Header("Готовая 3D-модель")]
        public bool modelWheels;          // колёса из модели: крутятся вокруг своей оси
        public float wheelRadius;          // 0 — взять по умолчанию
        public bool hideIndicatorsWhenOff; // поворотники видны только когда мигают

        float _spin;
        Quaternion[] _wheelBase;
        Vector3[] _wheelAxis;

        /// <summary>Поворот передних колёс, градусы.</summary>
        public float steerAngle;

        Material _tail;
        Color _tailBase, _tailEmi;
        float _brake = -1f;

        /// <summary>Своя копия стоп-сигналов: ярче горят только у этой машины.</summary>
        public void OwnTailLights()
        {
            var src = NeonMaterials.I.tailLight;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != src) continue;
                    if (_tail == null)
                    {
                        _tail = new Material(src) { name = "TailLight (своя)" };
                        if (_tail.HasProperty("_BaseColor")) _tailBase = _tail.GetColor("_BaseColor");
                        if (_tail.HasProperty("_EmissionColor")) _tailEmi = _tail.GetColor("_EmissionColor");
                    }
                    mats[i] = _tail;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
            SetBrake(0f);
        }

        /// <summary>Стоп-сигналы: 0 — просто габариты, 1 — тормоз в пол.</summary>
        public void SetBrake(float k)
        {
            if (_tail == null || Mathf.Abs(k - _brake) < 0.01f) return;
            _brake = k;
            float s = Mathf.Lerp(0.38f, 2.2f, k);
            if (_tail.HasProperty("_BaseColor")) _tail.SetColor("_BaseColor", _tailBase * s);
            if (_tail.HasProperty("_EmissionColor")) _tail.SetColor("_EmissionColor", _tailEmi * s);
        }

        void OnDestroy()
        {
            if (_tail != null) Destroy(_tail);
        }

        /// <summary>Крутит колёса со скоростью машины (м/с).</summary>
        public void SpinWheels(float speedMs, float radius = 0.36f)
        {
            if (wheels == null || wheels.Length == 0) return;
            if (wheelRadius > 0.05f) radius = wheelRadius;
            _spin += speedMs / (2f * Mathf.PI * radius) * 360f * Time.deltaTime;
            _spin %= 360f;

            if (!modelWheels)
            {
                foreach (var w in wheels)
                    w.localRotation = Quaternion.Euler(_spin, 0, 90f);
                return;
            }

            if (_wheelBase == null || _wheelBase.Length != wheels.Length)
            {
                // запоминаем исходный поворот колеса и ось «поперёк машины» в его координатах
                _wheelBase = new Quaternion[wheels.Length];
                _wheelAxis = new Vector3[wheels.Length];
                for (int i = 0; i < wheels.Length; i++)
                {
                    _wheelBase[i] = wheels[i].localRotation;
                    _wheelAxis[i] = Quaternion.Inverse(_wheelBase[i]) * Vector3.right;
                }
            }
            for (int i = 0; i < wheels.Length; i++)
            {
                var rot = _wheelBase[i] * Quaternion.AngleAxis(_spin, _wheelAxis[i]);
                wheels[i].localRotation = wheels[i].name.StartsWith("Wheel_F") ? Quaternion.AngleAxis(steerAngle, Vector3.up) * rot : rot;
            }
        }
    }
}
