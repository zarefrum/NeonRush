using System;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Очки, множитель ×1…×10, комбо и бонусы. Все очки умножаются на текущий множитель.
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        public static ScoreManager I { get; private set; }

        [Header("Дистанция")]
        [Tooltip("Очки в секунду = k × (скорость − 80)²")]
        public float distanceK = 0.02f;

        [Header("Множитель")]
        public int maxMultiplier = 10;
        [Tooltip("Ниже этой скорости множитель сбрасывается")]
        public float resetBelowKmh = 100f;
        [Tooltip("Сколько секунд без риска — и множитель начинает падать")]
        public float calmTimeout = 10f;
        public float decayStep = 3f;

        [Header("Бонусы")]
        public float highSpeedKmh = 180f;
        public float highSpeedEvery = 5f;
        public int highSpeedBonus = 300;
        public float comboWindow = 3f;

        public double Score { get; private set; }
        public int Multiplier { get; private set; } = 1;
        public int NearMisses { get; private set; }
        public int Overtakes { get; private set; }
        public int BestCombo { get; private set; }
        public int Combo { get; private set; }

        /// <summary>Всплывающая надпись: текст, цвет, «крупная ли».</summary>
        public event Action<string, Color, bool> OnPopup;
        public event Action<int> OnMultiplierChanged;

        public static readonly Color Cyan = new Color(0.3f, 0.95f, 1f);
        public static readonly Color Pink = new Color(1f, 0.3f, 0.75f);
        public static readonly Color Yellow = new Color(1f, 0.85f, 0.3f);

        float _comboTimer, _calmTimer, _decayTimer, _highTimer;

        void Awake() => I = this;

        public void Popup(string text, Color c, bool big) => OnPopup?.Invoke(text, c, big);

        /// <summary>×2 на встречной полосе, почти ничего в свободном режиме.</summary>
        static double Factor => Modes.ScoreFactor * (OnWrongSide ? 2 : 1);
        public static bool OnWrongSide => Modes.OncomingRoad && PlayerCarController.I != null && PlayerCarController.I.X < 0f;
        void Gain(double v) => Score += v * Factor;

        /// <summary>Не смертельный удар: комбо пропадает, множитель падает вдвое.</summary>
        public void Touch()
        {
            Combo = 0;
            SetMultiplier(Mathf.Max(1, Multiplier / 2));
            BombTimer.I?.OnHit();
        }

        void Update()
        {
            var gm = GameManager.I;
            var p = PlayerCarController.I;
            if (gm == null || p == null || gm.State != GameState.Racing) return;
            if (Modes.Ring) return; // на кольце нет очков: там круги и время

            float dt = Time.deltaTime;
            float v = p.SpeedKmh;

            // очки за дистанцию: на 100 км/ч почти ничего, на 200+ — быстро
            if (v > 80f)
            {
                float d = v - 80f;
                Gain(distanceK * d * d * dt * Multiplier);
            }

            // HIGH SPEED
            if (v >= highSpeedKmh)
            {
                _highTimer += dt;
                if (_highTimer >= highSpeedEvery)
                {
                    _highTimer = 0f;
                    MultiplierUp();
                    int bonus = highSpeedBonus * Multiplier;
                    Gain(bonus);
                    _calmTimer = 0f;
                    OnPopup?.Invoke($"HIGH SPEED +{Fmt(bonus * Factor)}", Yellow, false);
                }
            }
            else _highTimer = 0f;

            // сброс множителя на малой скорости (после разгона)
            if (v < resetBelowKmh && Multiplier > 1 && gm.RaceTime > 4f)
            {
                SetMultiplier(1);
                OnPopup?.Invoke("MULTIPLIER LOST", new Color(1f, 0.35f, 0.35f), false);
            }

            // долго без риска — множитель потихоньку падает
            _calmTimer += dt;
            if (_calmTimer > calmTimeout && Multiplier > 1)
            {
                _decayTimer += dt;
                if (_decayTimer >= decayStep)
                {
                    _decayTimer = 0f;
                    SetMultiplier(Multiplier - 1);
                }
            }
            else _decayTimer = 0f;

            if (_comboTimer > 0f)
            {
                _comboTimer -= dt;
                if (_comboTimer <= 0f) Combo = 0;
            }
        }

        public void Overtake()
        {
            Overtakes++;
            PlayerCarController.I?.AddNitro(0.025f);
            BombTimer.I?.OnOvertake(false);
        }

        public void NearMiss(float gap, float speedKmh, float maxGap)
        {
            float closeness = 1f - Mathf.Clamp01(gap / maxGap);
            float speedN = Mathf.Clamp01((speedKmh - 100f) / 200f);
            int bonus = Mathf.RoundToInt(500f + 1000f * (0.55f * closeness + 0.45f * speedN));

            NearMisses++;
            Combo++;
            BestCombo = Mathf.Max(BestCombo, Combo);
            _comboTimer = comboWindow;
            _calmTimer = 0f;
            MultiplierUp();

            int total = bonus * Multiplier;
            Gain(total);
            BombTimer.I?.OnOvertake(true);
            OnPopup?.Invoke($"NEAR MISS +{Fmt(total * Factor)}", Cyan, true);

            if (Combo >= 2)
            {
                int extra = 250 * Combo * Multiplier;
                Gain(extra);
                OnPopup?.Invoke($"COMBO ×{Combo} +{Fmt(extra * Factor)}", Pink, false);
            }

            PlayerCarController.I?.AddNitro(0.14f);
        }

        void MultiplierUp() => SetMultiplier(Mathf.Min(maxMultiplier, Multiplier + 1));

        void SetMultiplier(int m)
        {
            m = Mathf.Clamp(m, 1, maxMultiplier);
            if (m == Multiplier) return;
            Multiplier = m;
            OnMultiplierChanged?.Invoke(m);
        }

        /// <summary>15331 → «15 331».</summary>
        public static string Fmt(double n)
        {
            long v = (long)Math.Round(n);
            var s = v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            return s.Replace(",", " ");
        }
    }
}
