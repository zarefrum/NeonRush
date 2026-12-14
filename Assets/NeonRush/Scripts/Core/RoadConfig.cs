using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Размеры дороги. Дорога идёт вдоль оси Z.
    /// Полосы игрока — справа от отбойника (x &gt; 0), встречка — слева (x &lt; 0).
    /// </summary>
    public static class RoadConfig
    {
        public const int LaneCount = 4;
        public const float LaneWidth = 3.5f;
        public const float CarriagewayStart = 0.8f;          // от центра до первой полосы
        public const float CarriagewayEnd = CarriagewayStart + LaneCount * LaneWidth; // 14.8
        public const float RoadHalfWidth = 16.5f;            // асфальт целиком
        public const float SideBarrierX = 15.9f;
        public const float SegmentLength = 100f;

        /// <summary>Центр полосы игрока (0 — у отбойника, 3 — крайняя правая).</summary>
        public static float LaneX(int lane) => CarriagewayStart + LaneWidth * 0.5f + LaneWidth * lane;

        /// <summary>Центр встречной полосы (x &lt; 0).</summary>
        public static float OncomingLaneX(int lane) => -LaneX(lane);

        /// <summary>В какой полосе находится точка x (для своей стороны).</summary>
        public static int LaneOf(float x) =>
            Mathf.Clamp(Mathf.FloorToInt((x - CarriagewayStart) / LaneWidth), 0, LaneCount - 1);

        public const float KmhToMs = 1f / 3.6f;
        public const float MsToKmh = 3.6f;
    }
}
