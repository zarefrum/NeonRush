using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Следит за машинами рядом с игроком: засекает близкие обгоны (near miss) и столкновения.
    /// Пока машины идут бок о бок, запоминаем самый маленький зазор между ними.
    /// Когда игрок обогнал машину — если зазор был меньше порога, это near miss.
    /// Столкновение: с crashSpeedKmh (250 км/ч) — авария и конец заезда,
    /// ниже — касание: искры, отскок, потеря скорости и комбо, игра идёт дальше.
    /// </summary>
    public class NearMissDetector : MonoBehaviour
    {
        [Tooltip("Зазор между бортами (м), меньше которого обгон считается близким")]
        public float nearMissGap = 1.2f;
        [Tooltip("Минимальная скорость для near miss, км/ч")]
        public float minSpeedKmh = 100f;

        void Update()
        {
            var gm = GameManager.I;
            var p = PlayerCarController.I;
            var traffic = TrafficSpawner.I;
            if (gm == null || p == null || traffic == null || gm.State != GameState.Racing) return;

            var ps = p.Size;
            foreach (var c in traffic.Active)
            {
                if (c.wrecked) continue;
                var cs = c.Size;
                float cx = c.VisualX;
                float dz = c.z - p.Z;
                float dx = Mathf.Abs(cx - p.X);
                float halfL = (ps.length + cs.length) * 0.5f;
                float halfW = (ps.width + cs.width) * 0.5f;

                // столкновение (рамки чуть уменьшены, чтобы касание «по краю» прощалось)
                if (Mathf.Abs(dz) < halfL - 0.15f && dx < halfW - 0.08f)
                {
                    float side = Mathf.Sign(cx - p.X);
                    if (side == 0f) side = 1f;
                    var hitPoint = new Vector3((cx + p.X) / 2f, 0.6f, (c.z + p.Z) / 2f);

                    if (p.SpeedKmh >= p.crashSpeedKmh)
                    {
                        c.Hit(side, p.SpeedMs);
                        p.Crash(cx);
                        Effects.Sparks(hitPoint, 70, 1.4f);
                        gm.Crash(hitPoint);
                        return;
                    }

                    if (c.bumpCooldown > 0f) continue;
                    Bump(p, c, side, dz, dx, halfL, halfW, hitPoint);
                    continue;
                }

                bool overlap = Mathf.Abs(dz) < halfL;
                if (overlap)
                {
                    c.tracking = true;
                    c.minGap = Mathf.Min(c.minGap, dx - halfW);
                }
                else if (c.tracking)
                {
                    c.tracking = false;
                    if (dz < 0f && !c.touched) // игрок впереди — обогнал (задетая машина не в счёт)
                    {
                        ScoreManager.I?.Overtake();
                        if (c.minGap < nearMissGap && p.SpeedKmh >= minSpeedKmh)
                        {
                            ScoreManager.I?.NearMiss(Mathf.Max(0f, c.minGap), p.SpeedKmh, nearMissGap);
                            CameraFollow.I?.Shake(0.25f);
                        }
                    }
                    c.minGap = 999f;
                }
            }
        }

        /// <summary>
        /// Касание без аварии. Смотрим, где машины пересеклись сильнее:
        /// по ширине — это удар бортом (расталкиваем в стороны),
        /// по длине — въехали в корму (игрок встаёт за машиной и теряет скорость).
        /// </summary>
        static void Bump(PlayerCarController p, TrafficCar c, float side, float dz, float dx, float halfL, float halfW, Vector3 hitPoint)
        {
            float penX = halfW - dx;           // насколько машины залезли друг в друга по ширине
            float penZ = halfL - Mathf.Abs(dz); // и по длине

            if (penX <= penZ * 0.6f || dz <= 0f)
            {
                // бортом: игрока отталкивает от машины, машину — от игрока
                p.SideBump(-side * (penX + 0.15f));
                c.Bump(side, 0f);
            }
            else
            {
                // в корму машины впереди
                p.RearBump(c.z - halfL + 0.1f, c.speed);
                c.Bump(Random.value < 0.5f ? -0.4f : 0.4f, 2.5f);
            }

            c.tracking = false;
            c.minGap = 999f;
            Effects.Sparks(hitPoint, 30, 1f);
            CameraFollow.I?.Shake(0.35f);
            ScoreManager.I?.Bump();
        }
    }
}
