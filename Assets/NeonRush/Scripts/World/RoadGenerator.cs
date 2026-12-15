using System.Collections.Generic;
using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Бесконечная трасса. Впереди всегда достраиваются куски по 100 м, позади — убираются в пул
    /// и потом используются снова. Куски объединены в «районы»: город, набережная, мост, тоннель, эстакада.
    /// </summary>
    public class RoadGenerator : MonoBehaviour
    {
        public static RoadGenerator I { get; private set; }

        public Transform target;
        public float aheadDistance = 750f;
        public float behindDistance = 160f;

        class Chunk
        {
            public GameObject go;
            public string key;
            public float startZ;
            public ZoneType type;
            public float zoneEndZ;
        }

        readonly List<Chunk> _active = new List<Chunk>();
        readonly Dictionary<string, Stack<GameObject>> _pool = new Dictionary<string, Stack<GameObject>>();
        readonly Dictionary<string, int> _built = new Dictionary<string, int>();

        float _nextZ = -200f;
        ZoneType _zone;
        bool _hasZone;
        int _zoneLeft, _zoneIndex, _zoneLength, _landmarkIndex = -1;
        float _zoneEndZ;
        float _sinceBridge;
        System.Random _rnd;
        Transform _container;

        public ZoneType CurrentZone { get; private set; }
        public string CurrentZoneName => ZoneName(CurrentZone);
        public float MetersToNextZone { get; private set; }
        /// <summary>Сколько кусков трассы построено с нуля (для отладки).</summary>
        public int ChunksBuilt { get; private set; }

        public static string ZoneName(ZoneType t)
        {
            if (Modes.Day)
                switch (t)
                {
                    case ZoneType.City: return "SAKURA AVENUE";
                    case ZoneType.Embankment: return "ISLAND COAST";
                    case ZoneType.Bridge: return "DRAGON BRIDGE";
                    case ZoneType.Tunnel: return "MOUNTAIN PASS";
                    default: return "JADE VALLEY";
                }
            switch (t)
            {
                case ZoneType.City: return "DOWNTOWN";
                case ZoneType.Embankment: return "PORT NEON";
                case ZoneType.Bridge: return "SKYLINE BRIDGE";
                case ZoneType.Tunnel: return "UNDERPASS 7";
                default: return "SKYWAY";
            }
        }

        void Awake()
        {
            I = this;
            _rnd = new System.Random(System.Environment.TickCount);
            _container = new GameObject("Road").transform;
        }

        void OnEnable() => WorldShift.OnShift += Shift;
        void OnDisable() => WorldShift.OnShift -= Shift;

        void Start() => Tick();

        void Update() => Tick();

        void Tick()
        {
            float pz = target != null ? target.position.z : 0f;

            while (_nextZ < pz + aheadDistance) SpawnNext();

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var c = _active[i];
                if (c.startZ + RoadConfig.SegmentLength < pz - behindDistance)
                {
                    c.go.SetActive(false);
                    if (!_pool.TryGetValue(c.key, out var st)) _pool[c.key] = st = new Stack<GameObject>();
                    st.Push(c.go);
                    _active.RemoveAt(i);
                }
            }

            foreach (var c in _active)
            {
                if (pz >= c.startZ && pz < c.startZ + RoadConfig.SegmentLength)
                {
                    CurrentZone = c.type;
                    MetersToNextZone = Mathf.Max(0f, c.zoneEndZ - pz);
                    break;
                }
            }
        }

        void SpawnNext()
        {
            if (!_hasZone || _zoneLeft <= 0) StartZone();

            var spec = new ChunkSpec
            {
                type = _zone,
                zoneStart = _zoneIndex == 0,
                zoneEnd = _zoneIndex == _zoneLength - 1,
                landmark = _zoneIndex == _landmarkIndex,
            };

            var go = Take(spec);
            SegmentBuilder.ApplyMode(go.transform);
            go.transform.position = new Vector3(0, 0, _nextZ);
            go.SetActive(true);
            _active.Add(new Chunk { go = go, key = spec.Key, startZ = _nextZ, type = _zone, zoneEndZ = _zoneEndZ });

            _nextZ += RoadConfig.SegmentLength;
            _zoneIndex++;
            _zoneLeft--;
            _sinceBridge += RoadConfig.SegmentLength;
            if (_zone == ZoneType.Bridge) _sinceBridge = 0f;
        }

        GameObject Take(ChunkSpec spec)
        {
            string key = spec.Key;
            // Чтобы город не повторялся, держим до 4 разных вариантов каждого вида куска
            _built.TryGetValue(key, out int built);
            if (_pool.TryGetValue(key, out var st) && st.Count > 0 && (built >= 4 || _rnd.NextDouble() < 0.5))
                return st.Pop();

            _built[key] = built + 1;
            ChunksBuilt++;
            var go = SegmentBuilder.Build(spec, _rnd.Next());
            go.transform.SetParent(_container, false);
            return go;
        }

        /// <summary>В меню сменили режим — убрать или вернуть отбойник на уже построенной дороге.</summary>
        public void ApplyMode()
        {
            foreach (var c in _active) SegmentBuilder.ApplyMode(c.go.transform);
        }

        void StartZone()
        {
            ZoneType next;
            if (!_hasZone)
            {
                next = Modes.Day ? ZoneType.City : ZoneType.Embankment; // старт: аллея сакуры / ночью — набережная с колесом обозрения, как в видео
            }
            else if (_sinceBridge >= 2000f && _zone != ZoneType.Bridge)
            {
                next = ZoneType.Bridge;
            }
            else
            {
                var options = new List<(ZoneType t, float w)>
                {
                    (ZoneType.City, 3f), (ZoneType.Embankment, 2f), (ZoneType.Tunnel, 1.5f), (ZoneType.Skyway, 1.5f),
                };
                if (_sinceBridge >= 1000f) options.Add((ZoneType.Bridge, 2f));
                options.RemoveAll(o => o.t == _zone); // одна и та же зона два раза подряд не идёт

                float sum = 0f;
                foreach (var o in options) sum += o.w;
                float r = (float)_rnd.NextDouble() * sum;
                next = options[options.Count - 1].t;
                foreach (var o in options)
                {
                    if (r < o.w) { next = o.t; break; }
                    r -= o.w;
                }
            }

            int len;
            switch (next)
            {
                case ZoneType.City: len = _rnd.Next(3, 7); break;
                case ZoneType.Embankment: len = _hasZone ? _rnd.Next(3, 6) : 6; break;
                case ZoneType.Bridge: len = _rnd.Next(3, 5); break;
                case ZoneType.Tunnel: len = _rnd.Next(2, 4); break;
                default: len = _rnd.Next(3, 6); break;
            }

            _landmarkIndex = -1;
            if (next == ZoneType.Embankment)
                _landmarkIndex = _hasZone ? (_rnd.NextDouble() < 0.6 ? _rnd.Next(1, len) : -1) : 2;

            _zone = next;
            _hasZone = true;
            _zoneLength = len;
            _zoneLeft = len;
            _zoneIndex = 0;
            _zoneEndZ = _nextZ + len * RoadConfig.SegmentLength;
        }

        void Shift(float dz)
        {
            var d = new Vector3(0, 0, dz);
            foreach (var c in _active)
            {
                c.go.transform.position -= d;
                c.startZ -= dz;
                c.zoneEndZ -= dz;
            }
            _nextZ -= dz;
            _zoneEndZ -= dz;
        }
    }
}
