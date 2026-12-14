using System;

namespace NeonRush
{
    /// <summary>
    /// «Плавающий центр мира». Когда машина уезжает далеко (3 км), весь мир сдвигается назад,
    /// чтобы координаты не становились огромными (иначе через десятки км всё начинает дрожать).
    /// Игрок этого не замечает.
    /// </summary>
    public static class WorldShift
    {
        public const float Threshold = 3000f;

        /// <summary>Сдвиг по Z (положительное число — мир уезжает назад на столько метров).</summary>
        public static event Action<float> OnShift;

        public static void Shift(float dz) => OnShift?.Invoke(dz);
    }
}
