using UnityEngine;

namespace NeonRush
{
    /// <summary>Медленно вращает объект (колесо обозрения).</summary>
    public class Rotator : MonoBehaviour
    {
        public Vector3 speed;

        void Update() => transform.Rotate(speed * Time.deltaTime, Space.Self);
    }
}
