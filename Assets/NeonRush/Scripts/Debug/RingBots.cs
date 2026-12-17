using System.Collections.Generic;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Только для автотестов (-ringbots N): N машин-ботов едут по кольцу с разной скоростью, без сети.
    /// Нужны, чтобы проверить интерфейс «с друзьями» (таблица мест, кружки на карте, ники над машинами, «ОСТАЛОСЬ 30», итоги).
    /// </summary>
    public class RingBots : MonoBehaviour
    {
        public static RingBots I { get; private set; }
        /// <summary>Сколько ботов поставить на старт (ставит автотест ключом -ringbots N).</summary>
        public static int Want;

        public readonly List<NetPlayer> Players = new List<NetPlayer>();
        public NetPlayer Me { get; private set; }
        public bool RaceOver { get; private set; }
        public float EndsAt { get; private set; } = -1f;
        int _finished;
        readonly List<float> _top = new List<float>();
        readonly List<float> _lapAt = new List<float>();
        float _clock; // своё время гонки: часы игрока останавливаются на его финише
        readonly List<float> _lane = new List<float>();

        public static void Create(int n)
        {
            if (I != null || n <= 0) return;
            var go = new GameObject("Ring Bots");
            I = go.AddComponent<RingBots>();
            n = Mathf.Min(n, 5);
            I.Me = new NetPlayer { Id = 0, Nick = SaveSystem.HasNick ? SaveSystem.Data.nick : "Ты", InRace = true };
            I.Players.Add(I.Me);
            var all = Garage.All;
            for (int i = 0; i < n; i++)
            {
                var car = all.Count > 0 ? all[(i * 3 + 1) % all.Count] : null;
                var slot = RingTrack.GridSlot(i + 1);
                I.Players.Add(new NetPlayer
                {
                    Id = (byte)(i + 1),
                    Nick = "Бот " + (i + 1),
                    Car = car != null ? car.Id : "",
                    Paint = i % 3,
                    InRace = true,
                    Z = slot.z, X = slot.x, RZ = slot.z, RX = slot.x,
                    HasPos = true,
                    Heard = Time.realtimeSinceStartup,
                });
                // скорости разные: кто-то быстрее игрока на автопилоте, кто-то медленнее
                I._top.Add(new[] { 79f, 74f, 70f, 66f, 58f }[i]);
                I._lapAt.Add(0f);
                I._lane.Add(new[] { 4.2f, -4.2f, 8.5f, -8.5f, 12f }[i]);
            }
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Update()
        {
            var gm = GameManager.I;
            var p = PlayerCarController.I;
            if (gm == null || p == null) return;
            Me.Z = p.Z;
            Me.X = p.X;
            Me.Speed = p.SpeedMs;
            Me.HasPos = true;
            bool go = gm.State == GameState.Racing || gm.State == GameState.Results || gm.State == GameState.Paused;
            float dt = Time.deltaTime;
            float lapLen = RingTrack.Active != null ? RingTrack.Active.Length : 3600f;
            float now = Time.realtimeSinceStartup;
            if (go) _clock += dt;
            for (int i = 1; i < Players.Count; i++)
            {
                var b = Players[i];
                b.Heard = now;
                if (!go || b.FinishPlace > 0 || RaceOver)
                {
                    b.Speed = Mathf.MoveTowards(b.Speed, 0f, 30f * dt);
                }
                else
                {
                    float k = RingTrack.Active != null ? Mathf.Abs(RingTrack.Active.Curvature(b.Z + 30f)) : 0f;
                    float top = _top[i - 1] * (k > 1f / 400f ? 0.8f : 1f);
                    b.Speed = Mathf.MoveTowards(b.Speed, top, 9f * dt);
                }
                int lapBefore = Mathf.FloorToInt(b.Z / lapLen);
                b.Z += b.Speed * dt;
                if (Mathf.FloorToInt(b.Z / lapLen) > lapBefore && lapBefore >= 0 && b.FinishPlace == 0)
                {
                    float lap = _clock - _lapAt[i - 1];
                    _lapAt[i - 1] = _clock;
                    if (b.BestLap < 0f || lap < b.BestLap) b.BestLap = lap;
                }
                b.X = Mathf.MoveTowards(b.X, _lane[i - 1], 1.2f * dt);
                b.Yaw = 0f;
                b.RZ = b.Z;
                b.RX = b.X;
                b.RYaw = 0f;
                if (b.FinishPlace == 0 && !RaceOver && b.Z >= lapLen * RingTrack.Laps && RingRace.I != null && RingRace.I.IsRace)
                    Finish(b, _clock);
            }
            if (EndsAt > 0f && !RaceOver && now > EndsAt) End();
        }

        void Finish(NetPlayer who, float time)
        {
            _finished++;
            who.FinishPlace = _finished;
            who.FinishTime = time;
            if (EndsAt < 0f) EndsAt = Time.realtimeSinceStartup + Room.FinishWait;
            bool all = true;
            foreach (var q in Players) if (q.FinishPlace == 0) all = false;
            if (all) End();
        }

        /// <summary>Свой финиш (зовёт RingRace).</summary>
        public void MyFinish(float time)
        {
            if (Me.FinishPlace == 0 && !RaceOver) Finish(Me, time);
        }

        void End()
        {
            RaceOver = true;
            foreach (var q in Players) if (q.FinishPlace == 0) q.FinishTime = -2f;
            RingRace.I?.ForceEnd();
        }

        public int PlaceOf(NetPlayer who, float myZ)
        {
            if (who.FinishPlace > 0) return who.FinishPlace;
            float z = who == Me ? myZ : who.Z;
            int place = 1;
            foreach (var p in Players)
            {
                if (p == who) continue;
                if (p.FinishPlace > 0) { place++; continue; }
                float pz = p == Me ? myZ : p.Z;
                if (pz > z) place++;
            }
            return place;
        }
    }
}
