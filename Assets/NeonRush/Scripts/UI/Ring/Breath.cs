using UnityEngine;

namespace NeonRush
{
    /// <summary>Лёгкое «дыхание» (увеличение-уменьшение) у выбранного элемента.</summary>
    public class Breath : MonoBehaviour
    {
        public float Amount = 0.06f, Speed = 2.4f;

        void Update()
        {
            transform.localScale = Vector3.one * (1f + Amount * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Speed)));
        }
    }
}
