using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Режим «Бомба». Общее время тикает; каждый обгон добавляет секунды. Если долго никого не обгонять
    /// или врезаться — минус время и минус скорость. Время вышло — взрыв.
    /// </summary>
    public class BombTimer : MonoBehaviour
    {
        public static BombTimer I { get; private set; }

        public float startTime = 30f, maxTime = 45f;
        public float overtakeBonus = 1.6f, nearMissBonus = 1.2f;
        public float missPenalty = 5f, hitPenalty = 6f;
        public float grace = 5f;

        public float TimeLeft { get; private set; }
        /// <summary>За сколько секунд надо обогнать следующую машину.</summary>
        public float WindowLeft { get; private set; }
        public bool Exploded { get; private set; }
        static float Window => Mathf.Max(3f, 6f - 0.4f * GameManager.I.Difficulty);

        void Awake()
        {
            I = this;
            TimeLeft = startTime;
            WindowLeft = 6f;
        }

        static bool On => Modes.Current == GameMode.Bomb && GameManager.I.State == GameState.Racing;

        void Update()
        {
            if (!On || GameManager.I.RaceTime < grace) return;
            TimeLeft -= Time.deltaTime;
            WindowLeft -= Time.deltaTime;
            if (WindowLeft <= 0f)
            {
                WindowLeft = Window;
                Penalty(missPenalty, "НЕ ОБОГНАЛ");
                PlayerCarController.I.Slow(0.7f);
            }
            if (TimeLeft <= 0f) Explode();
        }

        public void OnOvertake(bool near)
        {
            if (!On) return;
            float add = near ? nearMissBonus : overtakeBonus;
            TimeLeft = Mathf.Min(maxTime, TimeLeft + add);
            WindowLeft = Window;
            if (!near) ScoreManager.I.Popup($"+{add:0.0} СЕК", new Color(0.4f, 1f, 0.6f), false);
        }

        public void OnHit()
        {
            if (On) Penalty(hitPenalty, "УДАР");
        }

        void Penalty(float sec, string why)
        {
            TimeLeft = Mathf.Max(0f, TimeLeft - sec);
            ScoreManager.I.Popup($"{why}  −{sec:0} СЕК", new Color(1f, 0.35f, 0.3f), true);
        }

        void Explode()
        {
            if (Exploded) return;
            Exploded = true;
            TimeLeft = 0f;
            var p = PlayerCarController.I;
            var at = p.transform.position + Vector3.up * 0.8f;
            Effects.Explosion(at);
            p.Crash(p.X + (Random.value < 0.5f ? 1f : -1f));
            SoundFx.I?.Hit(1f);
            GameManager.I.Crash(at);
        }
    }
}
