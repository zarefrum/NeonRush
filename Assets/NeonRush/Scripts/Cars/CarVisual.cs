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
                wheels[i].localRotation = _wheelBase[i] * Quaternion.AngleAxis(_spin, _wheelAxis[i]);
        }
    }
}
