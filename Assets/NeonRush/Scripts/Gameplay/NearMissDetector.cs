using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Следит за машинами рядом с игроком: близкие обгоны (near miss) и столкновения.
    /// Удар считается по силе: задел бортом или мягко догнал — искры и потеря скорости,
    /// влетел на большой разнице скоростей — авария.
    /// </summary>
    public class NearMissDetector : MonoBehaviour
    {
        [Tooltip("Зазор между бортами (м), меньше которого обгон считается близким")]
        public float nearMissGap = 1.2f;
        [Tooltip("Минимальная скорость для near miss, км/ч")]
        public float minSpeedKmh = 100f;
        [Tooltip("С такой разницы скоростей удар сзади заканчивает заезд, км/ч")]
        public float crashKmh = 100f;
        [Tooltip("Если машины перекрылись меньше чем на столько метров — это касание бортом")]
        public float clipWidth = 0.45f;

        public int Touches { get; private set; }
        float _cooldown;

        void Update()
        {
            var gm = GameManager.I;
            var p = PlayerCarController.I;
            var traffic = TrafficSpawner.I;
            if (gm == null || p == null || traffic == null || gm.State != GameState.Racing) return;
            _cooldown -= Time.deltaTime;

            foreach (var c in traffic.Active)
                if (Check(gm, p, c)) return;
            if (Modes.OncomingRoad)
                foreach (var c in traffic.Oncoming)
                    if (Check(gm, p, c)) return;
        }

        bool Check(GameManager gm, PlayerCarController p, TrafficCar c)
        {
            if (c.wrecked) return false;
            var ps = p.Size;
            var cs = c.Size;
            float dz = c.z - p.Z;
            float dx = Mathf.Abs(c.x - p.X);
            float halfL = (ps.length + cs.length) * 0.5f;
            float halfW = (ps.width + cs.width) * 0.5f;

            // столкновение (рамки чуть уменьшены, чтобы касание «по краю» прощалось)
            if (Mathf.Abs(dz) < halfL - 0.15f && dx < halfW - 0.08f)
                return Collide(gm, p, c, dz, halfL, halfW - dx);

            if (Mathf.Abs(dz) < halfL)
            {
                c.tracking = true;
                c.minGap = Mathf.Min(c.minGap, dx - halfW);
            }
            else if (c.tracking)
            {
                c.tracking = false;
                if (dz < 0f) // игрок впереди — обогнал
                {
                    if (!c.oncoming) ScoreManager.I?.Overtake();
                    if (c.minGap < nearMissGap && p.SpeedKmh >= minSpeedKmh)
                    {
                        ScoreManager.I?.NearMiss(Mathf.Max(0f, c.minGap), p.SpeedKmh, nearMissGap);
                        CameraFollow.I?.Shake(0.25f);
                    }
                }
                c.minGap = 999f;
            }
            return false;
        }

        /// <summary>true — заезд закончен.</summary>
        bool Collide(GameManager gm, PlayerCarController p, TrafficCar c, float dz, float halfL, float penX)
        {
            float side = Mathf.Sign(p.X - c.x); // куда отбросит игрока
            if (side == 0f) side = 1f;
            float closing = (p.SpeedMs - (c.oncoming ? -c.speed : c.speed)) * RoadConfig.MsToKmh;
            var at = new Vector3((c.x + p.X) / 2f, 0.6f, (c.z + p.Z) / 2f);
            bool fresh = _cooldown <= 0f;
            c.tracking = false;
            c.minGap = 999f;

            if (penX < clipWidth)
            {
                // чиркнули бортом
                p.Scrape(side, penX * 0.6f + 0.03f, fresh ? (closing > 60f ? 0.82f : 0.94f) : 1f);
                c.Push(-side * (penX * 0.6f + 0.25f));
                if (fresh) Touch(at, 18, 0.35f, 0.3f);
                return false;
            }

            if (dz < 0f)
            {
                // это нас догнали сзади — тормозит та машина
                c.z = p.Z - halfL;
                c.speed = Mathf.Min(c.speed, p.SpeedMs * 0.9f);
                return false;
            }

            if (closing < crashKmh)
            {
                // мягко догнали: упёрлись в бампер
                p.Bump(c.z - halfL, c.oncoming ? 0f : c.speed * 0.85f);
                if (fresh) Touch(at, 25, 0.45f, 0.45f);
                return false;
            }

            // удар на полном ходу
            c.Hit(-side, p.SpeedMs);
            if (Modes.Current == GameMode.Classic || Modes.Current == GameMode.Oncoming)
            {
                p.Crash(c.x);
                Effects.Sparks(at, 70, 1.4f);
                SoundFx.I?.Hit(1f);
                gm.Crash(at);
                return true;
            }
            // «Бомба» и «Свободный»: отскок, едем дальше
            p.Scrape(side, 0.2f, 0.35f);
            Touch(at, 60, 0.8f, 0.8f);
            return false;
        }

        void Touch(Vector3 at, int sparks, float shake, float loud)
        {
            _cooldown = 0.5f;
            Touches++;
            Effects.Sparks(at, sparks, 1.1f);
            CameraFollow.I?.Shake(shake);
            SoundFx.I?.Hit(loud);
            ScoreManager.I?.Touch();
        }
    }
}
