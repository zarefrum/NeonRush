using UnityEngine;

namespace NeonRush
{
    /// <summary>
    /// Машина городского трафика. Едет по своей полосе, иногда перестраивается:
    /// сначала ~1 секунду мигает поворотником, потом плавно уходит в соседнюю полосу.
    /// </summary>
    public class TrafficCar : MonoBehaviour
    {
        public enum LaneChange { None, Signal, Moving }

        public CarKind kind;
        public CarVisual vis;
        public bool oncoming;

        public int lane;
        public int targetLane = -1;
        public float x, z;
        public float speed;       // м/с, текущая
        public float baseSpeed;   // м/с, желаемая

        public LaneChange laneChange;
        float _lcTimer;
        float _fromX;
        int _dir;

        // для near miss
        [System.NonSerialized] public bool tracking;
        [System.NonSerialized] public float minGap = 999f;

        // авария
        public bool wrecked;
        float _spin, _yaw, _sideVel;

        // касание игроком: машину качнуло и сдвинуло, но она едет дальше
        [System.NonSerialized] public float bumpCooldown;
        [System.NonSerialized] public bool touched; // за задетую машину near miss не даём
        float _bumpOffset, _bumpVel, _wobble;

        public CarSize Size => vis.size;

        /// <summary>Где машина на самом деле (с учётом сдвига после касания).</summary>
        public float VisualX => x + _bumpOffset;

        public const float SignalTime = 1.0f;
        public const float MoveTime = 1.3f;

        public void Init(int lane, float z, float speedMs, bool oncoming)
        {
            this.oncoming = oncoming;
            this.lane = lane;
            targetLane = -1;
            laneChange = LaneChange.None;
            this.z = z;
            x = oncoming ? RoadConfig.OncomingLaneX(lane) : RoadConfig.LaneX(lane);
            speed = baseSpeed = speedMs;
            tracking = false;
            minGap = 999f;
            wrecked = false;
            _spin = _yaw = _sideVel = 0f;
            bumpCooldown = 0f;
            touched = false;
            _bumpOffset = _bumpVel = _wobble = 0f;
            CarBuilder.SetIndicators(vis, 0, false);
            if (vis.body != null) vis.body.localRotation = Quaternion.identity;
            Apply();
        }

        /// <summary>Полосы, которые машина сейчас занимает (своя + куда перестраивается).</summary>
        public bool Occupies(int l) => lane == l || targetLane == l;

        public bool CanStartLaneChange => laneChange == LaneChange.None && !wrecked && !oncoming;

        public void StartLaneChange(int dir)
        {
            _dir = dir;
            targetLane = lane + dir;
            laneChange = LaneChange.Signal;
            _lcTimer = 0f;
        }

        public void Hit(float pushSide, float playerSpeed)
        {
            if (wrecked) return;
            wrecked = true;
            _spin = pushSide * Random.Range(150f, 300f);
            _sideVel = pushSide * 4f;
            speed = Mathf.Max(speed, playerSpeed * 0.6f);
            laneChange = LaneChange.None;
            CarBuilder.SetIndicators(vis, 0, false);
        }

        /// <summary>
        /// Игрок задел машину, но не разбил: её толкает в сторону (pushSide = ±1) и/или вперёд,
        /// корпус качается, потом машина возвращается в свою полосу.
        /// </summary>
        public void Bump(float pushSide, float forwardKick)
        {
            if (wrecked) return;
            touched = true;
            bumpCooldown = 0.35f;
            _bumpVel += pushSide * 3.5f;
            _wobble = pushSide * 9f;
            if (forwardKick > 0f) speed += forwardKick;
        }

        public void Tick(float dt)
        {
            if (bumpCooldown > 0f) bumpCooldown -= dt;
            // затухающий сдвиг после касания: машину откидывает и она плавно возвращается
            if (_bumpOffset != 0f || _bumpVel != 0f)
            {
                _bumpVel += -_bumpOffset * 6f * dt;      // пружина к центру полосы
                _bumpVel *= Mathf.Exp(-3.5f * dt);       // затухание
                _bumpOffset += _bumpVel * dt;
                _bumpOffset = Mathf.Clamp(_bumpOffset, -1.4f, 1.4f);
                if (Mathf.Abs(_bumpOffset) < 0.005f && Mathf.Abs(_bumpVel) < 0.02f) _bumpOffset = _bumpVel = 0f;
            }
            _wobble = Mathf.MoveTowards(_wobble, 0f, 25f * dt);

            if (wrecked)
            {
                speed = Mathf.MoveTowards(speed, 0f, 10f * dt);
                _sideVel = Mathf.MoveTowards(_sideVel, 0f, 5f * dt);
                _spin = Mathf.MoveTowards(_spin, 0f, 200f * dt);
                _yaw += _spin * dt;
                x = Mathf.Clamp(x + _sideVel * dt, 1.3f, RoadConfig.SideBarrierX - 1.3f);
                z += speed * dt;
                Apply();
                return;
            }

            z += (oncoming ? -speed : speed) * dt;

            switch (laneChange)
            {
                case LaneChange.Signal:
                    _lcTimer += dt;
                    Blink();
                    if (_lcTimer >= SignalTime)
                    {
                        laneChange = LaneChange.Moving;
                        _lcTimer = 0f;
                        _fromX = x;
                    }
                    break;

                case LaneChange.Moving:
                    _lcTimer += dt;
                    Blink();
                    float t = Mathf.Clamp01(_lcTimer / MoveTime);
                    float s = t * t * (3f - 2f * t);
                    x = Mathf.Lerp(_fromX, RoadConfig.LaneX(targetLane), s);
                    _yaw = Mathf.Sin(t * Mathf.PI) * _dir * 6f;
                    if (t >= 1f)
                    {
                        lane = targetLane;
                        targetLane = -1;
                        laneChange = LaneChange.None;
                        _yaw = 0f;
                        CarBuilder.SetIndicators(vis, 0, false);
                    }
                    break;
            }

            Apply();
        }

        void Blink()
        {
            bool on = Mathf.Repeat(_lcTimer, 0.36f) < 0.2f;
            CarBuilder.SetIndicators(vis, _dir, on);
        }

        void Apply()
        {
            transform.position = new Vector3(x + _bumpOffset, 0f, z);
            transform.rotation = Quaternion.Euler(0f, (oncoming ? 180f : 0f) + _yaw + _wobble, 0f);
            vis.SpinWheels(speed, kind == CarKind.Truck ? 0.55f : 0.36f);
        }
    }
}
