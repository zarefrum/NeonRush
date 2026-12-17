using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>
    /// Машины друзей (или тестовых ботов) на кольце: та модель и краска, что выбрал друг; плавное движение;
    /// табличка над машиной (ник, место, полоска цвета); толкание — свою машину каждый двигает сам:
    /// догнал — упёрся и притормозил, борт в борт — расталкивает.
    /// </summary>
    public class RemoteCars : MonoBehaviour
    {
        /// <summary>Цвет игрока по номеру в комнате (метка на карте, ник, таблица, комната).</summary>
        public static Color ColorOf(byte id) => UiKit.Player(id);

        class Remote
        {
            public GameObject Go;
            public CarVisual Vis;
            public string Car;
            public int Paint;
            public RectTransform Tag;
            public Text Nick, Place;
            public UiShape Bar, Bg;
            public string ShownNick;
            public int ShownPlace = -1;
        }

        readonly Dictionary<byte, Remote> _cars = new Dictionary<byte, Remote>();
        readonly List<byte> _gone = new List<byte>();
        RectTransform _canvas;
        float _scrapeUntil;

        void Awake()
        {
            var go = new GameObject("Friends UI");
            go.transform.SetParent(transform, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 10;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _canvas = (RectTransform)go.transform;
        }

        void LateUpdate()
        {
            var rt = RingTrack.Active;
            var race = RingRace.I;
            if (rt == null || race == null || !RingRace.Multi) { HideAll(); return; }
            float now = Time.realtimeSinceStartup;
            var cam = Camera.main;
            var field = race.Field;

            foreach (var p in field)
            {
                if (race.IsMe(p)) continue;
                // доехавшие исчезают на финише, чтобы не мешать остальным
                bool show = p.InRace && p.HasPos && p.FinishPlace == 0 && now - p.Heard < 5f;
                if (!_cars.TryGetValue(p.Id, out var r) || r.Car != p.Car || r.Paint != p.Paint)
                {
                    if (r != null) Drop(r);
                    r = Make(p);
                    _cars[p.Id] = r;
                }
                if (r.Go.activeSelf != show) r.Go.SetActive(show);
                if (!show) { if (r.Tag.gameObject.activeSelf) r.Tag.gameObject.SetActive(false); continue; }

                var pos = rt.ToWorld(new Vector3(p.RX, 0f, p.RZ));
                r.Go.transform.SetPositionAndRotation(pos, rt.RotAt(p.RZ) * Quaternion.Euler(0f, p.RYaw, 0f));
                if (r.Vis != null)
                {
                    r.Vis.steerAngle = Mathf.Clamp(p.RYaw * 1.6f, -20f, 20f);
                    r.Vis.SpinWheels(p.Speed);
                    r.Vis.SetBrake(0f);
                }
                Tag(r, p, race, cam, pos);
            }

            // кто вышел из комнаты — убрать машину
            _gone.Clear();
            foreach (var kv in _cars)
            {
                bool here = false;
                foreach (var p in field) if (p.Id == kv.Key) here = true;
                if (!here) _gone.Add(kv.Key);
            }
            foreach (byte id in _gone) { Drop(_cars[id]); _cars.Remove(id); }

            Push(rt, race, now);
        }

        // табличка над машиной: ближе 250 м и спереди камеры; дальше — меньше и прозрачнее
        void Tag(Remote r, NetPlayer p, RingRace race, Camera cam, Vector3 pos)
        {
            bool on = false;
            if (cam != null)
            {
                var sp = cam.WorldToScreenPoint(pos + Vector3.up * 2.4f);
                float dist = Vector3.Distance(cam.transform.position, pos);
                if (sp.z > 0.5f && dist < 250f)
                {
                    on = true;
                    float w = _canvas.rect.width, h = _canvas.rect.height;
                    r.Tag.anchoredPosition = new Vector2(sp.x * w / Screen.width - w / 2f, sp.y * h / Screen.height - h / 2f + 22f);
                    float k = Mathf.Clamp01(dist / 250f);
                    r.Tag.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, k);
                    float a = Mathf.Lerp(1f, 0.45f, k);
                    if (r.ShownNick != p.Nick) { r.ShownNick = p.Nick; r.Nick.text = p.Nick; }
                    int place = race.IsRace ? race.PlaceOf(p) : 0;
                    if (place != r.ShownPlace) { r.ShownPlace = place; r.Place.text = place > 0 ? place.ToString() : ""; }
                    var c = RingRace.ColorOf(p);
                    r.Bar.color = UiKit.A(c, a);
                    r.Bg.color = UiKit.A(UiKit.Glass, 0.85f * a);
                    r.Nick.color = UiKit.A(Color.white, a);
                    r.Place.color = UiKit.A(c, a);
                }
            }
            if (r.Tag.gameObject.activeSelf != on) r.Tag.gameObject.SetActive(on);
        }

        /// <summary>Своя машина упирается в чужие: сзади — притормаживаем за ней, сбоку — расталкиваемся.</summary>
        void Push(RingTrack rt, RingRace race, float now)
        {
            var me = PlayerCarController.I;
            if (me == null || GameManager.I == null || GameManager.I.State != GameState.Racing) return;
            float L = rt.Length;
            foreach (var p in race.Field)
            {
                if (race.IsMe(p) || !p.InRace || !p.HasPos || p.FinishPlace > 0 || now - p.Heard > 1f) continue;
                float dz = Mathf.Repeat(p.RZ - me.Z + L / 2f, L) - L / 2f;
                float dx = p.RX - me.X;
                if (Mathf.Abs(dx) >= 1.9f || Mathf.Abs(dz) >= 4.4f) continue;
                if (Mathf.Abs(dz) > 2.4f)
                {
                    if (dz > 0f) me.Bump(me.Z + dz - 4.4f, Mathf.Min(me.SpeedMs, p.Speed * 0.97f)); // догнал — упёрся
                    else me.Slow(1.003f); // толкнули сзади — чуть подтолкнуло вперёд
                }
                else if (now > _scrapeUntil)
                {
                    me.Scrape(dx > 0f ? -1f : 1f, 0.05f, 0.996f); // борт в борт
                    _scrapeUntil = now + 0.12f;
                }
            }
        }

        Remote Make(NetPlayer p)
        {
            var car = Garage.Find(p.Car) ?? Garage.Current;
            GameObject go;
            try { go = car != null ? CarPaint.Build(car, p.Paint) : CarBuilder.Build(CarKind.Sport, NeonMaterials.I.playerPaint); }
            catch (System.Exception e)
            {
                Debug.LogWarning("Neon Rush: машина друга не собралась: " + e.Message);
                go = CarBuilder.Build(CarKind.Sport, NeonMaterials.I.playerPaint);
            }
            go.name = "Friend " + p.Nick;
            go.transform.SetParent(transform, false);
            foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;

            var tag = UiKit.Node(_canvas, "Tag", 0, 0, 260, 40);
            var r = new Remote { Go = go, Vis = go.GetComponent<CarVisual>(), Car = p.Car, Paint = p.Paint, Tag = tag };
            r.Bg = UiKit.Shape(tag, UiShape.Kind.Slant, 0, 0, 250, 38, UiKit.Glass);
            r.Bg.slant = 12f;
            r.Bar = UiKit.Shape(tag, UiShape.Kind.Slant, -112, 0, 14, 38, ColorOf(p.Id));
            r.Bar.slant = 6f;
            r.Place = UiKit.Label(tag, "", -92, 0, 36, 38, 24, ColorOf(p.Id), TextAnchor.MiddleCenter, true);
            r.Nick = UiKit.Label(tag, p.Nick, -70, 0, 180, 38, 21, Color.white, TextAnchor.MiddleLeft, true);
            UiKit.Shape(tag, UiShape.Kind.Triangle, 0, -26, 14, 10, UiKit.A(UiKit.Glass, 0.85f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            tag.gameObject.SetActive(false);
            return r;
        }

        static void Drop(Remote r)
        {
            if (r.Go != null) Destroy(r.Go);
            if (r.Tag != null) Destroy(r.Tag.gameObject);
        }

        void HideAll()
        {
            foreach (var r in _cars.Values)
            {
                if (r.Go != null && r.Go.activeSelf) r.Go.SetActive(false);
                if (r.Tag != null && r.Tag.gameObject.activeSelf) r.Tag.gameObject.SetActive(false);
            }
        }
    }
}
