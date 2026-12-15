using System.Collections.Generic;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Появление и движение трафика. Машины берутся из пула (не создаются заново каждый раз).
    /// Алгоритм всегда оставляет хотя бы одну свободную полосу, чтобы заезд был проходимым.
    /// </summary>
    public class TrafficSpawner : MonoBehaviour
    {
        public static TrafficSpawner I { get; private set; }

        public float spawnAhead = 330f;
        public float despawnBehind = 120f; // машины позади видны в зеркалах
        public int baseCount = 16;
        public int countPerLevel = 3;
        public int maxCount = 40;
        public int oncomingCount = 16;

        public readonly List<TrafficCar> Active = new List<TrafficCar>();
        readonly List<TrafficCar> _oncoming = new List<TrafficCar>();
        public List<TrafficCar> Oncoming => _oncoming;
        readonly Dictionary<CarKind, Stack<TrafficCar>> _pool = new Dictionary<CarKind, Stack<TrafficCar>>();
        Transform _container;
        bool _prewarmed;
        GameState _lastState;

        PlayerCarController Player => PlayerCarController.I;

        void Awake()
        {
            I = this;
            _container = new GameObject("Traffic").transform;
        }

        void OnEnable() => WorldShift.OnShift += Shift;
        void OnDisable() => WorldShift.OnShift -= Shift;

        void Shift(float dz)
        {
            foreach (var c in Active) c.z -= dz;
            foreach (var c in _oncoming) c.z -= dz;
        }

        int Level => GameManager.I != null ? GameManager.I.Difficulty : 0;
        int TargetCount => Mathf.Min(maxCount, baseCount + countPerLevel * Level);
        float LaneChangePerSec => 0.025f + 0.012f * Level;

        void Update()
        {
            if (Player == null) return;
            float dt = Time.deltaTime;
            float pz = Player.Z;

            var state = GameManager.I != null ? GameManager.I.State : GameState.Racing;
            if (!_prewarmed)
            {
                _prewarmed = true;
                Prewarm(pz);
            }
            else if (state == GameState.Countdown && _lastState != GameState.Countdown)
            {
                // старт заезда из меню: заново раскидываем машины перед игроком
                // (в этот момент камера переключается, поэтому подмены не видно)
                for (int i = Active.Count - 1; i >= 0; i--) Release(Active[i]);
                Active.Clear();
                Prewarm(pz);
            }
            _lastState = state;

            Follow(dt);
            FollowOncoming(dt);

            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var c = Active[i];
                c.Tick(dt);
                if (c.z < pz - despawnBehind - c.Size.length || c.z > pz + spawnAhead + 250f)
                {
                    Release(c);
                    Active.RemoveAt(i);
                }
            }

            for (int i = _oncoming.Count - 1; i >= 0; i--)
            {
                var c = _oncoming[i];
                c.Tick(dt);
                if (c.z < pz - 130f)
                {
                    Release(c);
                    _oncoming.RemoveAt(i);
                }
            }

            // новые машины появляются далеко впереди (в дымке)
            // считаем только тех, кто рядом и впереди: машины в зеркалах не уменьшают поток
            int near = 0, nearOn = 0;
            foreach (var c in Active) if (c.z > pz - 45f) near++;
            foreach (var c in _oncoming) if (c.z > pz - 60f) nearOn++;
            if (near < TargetCount) TrySpawn(pz + spawnAhead + Random.Range(0f, 60f));
            if (nearOn < oncomingCount) SpawnOncoming(pz + spawnAhead + Random.Range(40f, 160f));

            if (GameManager.I == null || GameManager.I.State == GameState.Racing)
                LaneChanges(dt);
        }

        /// <summary>Раскидывает машины по видимой дороге впереди игрока.</summary>
        void Prewarm(float pz)
        {
            for (int i = 0; i < 60 && Active.Count < TargetCount; i++)
                TrySpawn(pz + Random.Range(25f, spawnAhead));
            for (int i = 0; i < oncomingCount * 3 && _oncoming.Count < oncomingCount; i++)
                SpawnOncoming(pz + Random.Range(-30f, spawnAhead + 100f));
        }

        // ------------------------------------------------------------------
        // Движение: машина не въезжает в того, кто впереди
        // ------------------------------------------------------------------
        void Follow(float dt)
        {
            foreach (var c in Active)
            {
                if (c.wrecked) continue;
                float aheadGap = float.MaxValue;
                float aheadSpeed = c.baseSpeed;

                foreach (var o in Active)
                {
                    if (o == c) continue;
                    if (!(o.Occupies(c.lane) || (c.targetLane >= 0 && o.Occupies(c.targetLane)))) continue;
                    float gap = (o.z - o.Size.length / 2f) - (c.z + c.Size.length / 2f);
                    if (gap >= -0.5f && gap < aheadGap)
                    {
                        aheadGap = gap;
                        aheadSpeed = o.wrecked ? 0f : o.speed;
                    }
                }

                // игрок тоже препятствие: трафик не таранит его сзади
                var p = Player;
                if (!p.IsCrashed && Mathf.Abs(p.X - c.x) < (p.Size.width + c.Size.width) * 0.5f + 0.4f)
                {
                    float gap = (p.Z - p.Size.length / 2f) - (c.z + c.Size.length / 2f);
                    if (gap >= -0.5f && gap < aheadGap)
                    {
                        aheadGap = gap;
                        aheadSpeed = p.SpeedMs;
                    }
                }

                float desired = c.baseSpeed;
                if (aheadGap < 30f) desired = Mathf.Min(desired, aheadSpeed + (aheadGap - 10f) * 0.3f);
                if (aheadGap < 6f) desired = Mathf.Min(desired, aheadSpeed * 0.85f);
                desired = Mathf.Max(0f, desired);
                float rate = desired < c.speed ? 9f : 2.5f;
                c.speed = Mathf.MoveTowards(c.speed, desired, rate * dt);
            }
        }

        /// <summary>Встречные не въезжают друг в друга и в разбитые машины.</summary>
        void FollowOncoming(float dt)
        {
            foreach (var c in _oncoming)
            {
                if (c.wrecked) continue;
                float desired = c.baseSpeed;
                foreach (var o in _oncoming)
                {
                    if (o == c || o.lane != c.lane) continue;
                    float gap = (c.z - c.Size.length / 2f) - (o.z + o.Size.length / 2f);
                    if (gap > -1f && gap < 22f) desired = Mathf.Min(desired, (o.wrecked ? 0f : o.speed) + (gap - 8f) * 0.3f);
                }
                c.speed = Mathf.MoveTowards(c.speed, Mathf.Max(0f, desired), (desired < c.speed ? 12f : 3f) * dt);
            }
        }

        // ------------------------------------------------------------------
        // Перестроения
        // ------------------------------------------------------------------
        void LaneChanges(float dt)
        {
            var p = Player;
            foreach (var c in Active)
            {
                if (!c.CanStartLaneChange) continue;
                // только машины перед игроком и недалеко — чтобы игрок видел поворотник
                float dz = c.z - p.Z;
                if (dz < 25f || dz > 200f) continue;
                float chance = LaneChangePerSec * (c.kind == CarKind.Truck ? 0.4f : 1f);
                if (Random.value > chance * dt) continue;

                int dir = Random.value < 0.5f ? -1 : 1;
                if (c.lane + dir < 0 || c.lane + dir >= RoadConfig.LaneCount) dir = -dir;
                int target = c.lane + dir;

                if (!LaneClear(target, c.z, c.Size.length / 2f + 14f, c)) continue;
                if (!KeepsFreeLane(c.z, target, c)) continue;
                c.StartLaneChange(dir);
            }
        }

        bool LaneClear(int lane, float z, float margin, TrafficCar except)
        {
            foreach (var o in Active)
            {
                if (o == except || !o.Occupies(lane)) continue;
                if (Mathf.Abs(o.z - z) < margin + o.Size.length / 2f) return false;
            }
            return true;
        }

        /// <summary>Проверка: если занять полосу extraLane около z, останется ли хоть одна свободная полоса.</summary>
        bool KeepsFreeLane(float z, int extraLane, TrafficCar except)
        {
            const float window = 32f;
            for (int l = 0; l < RoadConfig.LaneCount; l++)
            {
                if (l == extraLane) continue;
                bool blocked = false;
                foreach (var o in Active)
                {
                    if (o == except || !o.Occupies(l)) continue;
                    if (Mathf.Abs(o.z - z) < window + o.Size.length / 2f) { blocked = true; break; }
                }
                if (!blocked) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Появление
        // ------------------------------------------------------------------
        CarKind RandomKind()
        {
            float truck = 0.12f + 0.02f * Level;
            float r = Random.value;
            if (r < truck) return CarKind.Truck;
            r = Random.value;
            if (r < 0.5f) return CarKind.Sedan;
            if (r < 0.78f) return CarKind.SUV;
            return CarKind.Van;
        }

        bool TrySpawn(float z)
        {
            var kind = RandomKind();
            var size = CarSize.Of(kind);
            if (kind == CarKind.Truck) size.length = 10f; // автобусы и грузовики разной длины — берём с запасом
            int[] lanes = { 0, 1, 2, 3 };
            for (int i = 0; i < lanes.Length; i++)
            {
                int j = Random.Range(i, lanes.Length);
                (lanes[i], lanes[j]) = (lanes[j], lanes[i]);
            }

            foreach (int lane in lanes)
            {
                if (!LaneClear(lane, z, size.length / 2f + 12f, null)) continue;
                if (!KeepsFreeLane(z, lane, null)) continue;

                // левые полосы быстрее, правые медленнее; грузовики медленные
                float kmh = Mathf.Lerp(112f, 72f, lane / 3f) + Random.Range(-10f, 10f);
                if (kind == CarKind.Truck) kmh = Mathf.Min(kmh, Random.Range(62f, 88f));
                kmh = Mathf.Clamp(kmh, 60f, 120f);

                var car = Get(kind);
                car.Init(lane, z, kmh * RoadConfig.KmhToMs, false);
                Active.Add(car);
                return true;
            }
            return false;
        }

        void SpawnOncoming(float z)
        {
            var kind = RandomKind();
            int lane = Random.Range(0, RoadConfig.LaneCount);
            foreach (var o in _oncoming)
                if (o.lane == lane && Mathf.Abs(o.z - z) < 30f) return;
            if (Modes.OncomingRoad)
            {
                // на встречке всегда есть куда увернуться: рядом не больше двух машин
                int near = 0;
                foreach (var o in _oncoming) if (Mathf.Abs(o.z - z) < 45f) near++;
                if (near >= 2) return;
            }
            var car = Get(kind);
            car.Init(lane, z, Random.Range(75f, 115f) * RoadConfig.KmhToMs, true);
            _oncoming.Add(car);
        }

        TrafficCar Get(CarKind kind)
        {
            if (_pool.TryGetValue(kind, out var st) && st.Count > 0)
            {
                var c = st.Pop();
                c.gameObject.SetActive(true);
                return c;
            }
            var mats = NeonMaterials.I;
            var paint = mats.carPaints[Random.Range(0, mats.carPaints.Length)];
            GameObject go;
            var model = ModelLibrary.HasCars ? ModelLibrary.I.RandomTraffic(kind) : null;
            go = model != null ? CarBuilder.BuildModel(model, paint) : CarBuilder.Build(kind, paint);
            go.transform.SetParent(_container, false);
            var car = go.AddComponent<TrafficCar>();
            car.kind = kind;
            car.vis = go.GetComponent<CarVisual>();
            return car;
        }

        void Release(TrafficCar c)
        {
            c.gameObject.SetActive(false);
            if (!_pool.TryGetValue(c.kind, out var st)) _pool[c.kind] = st = new Stack<TrafficCar>();
            st.Push(c);
        }
    }
}
