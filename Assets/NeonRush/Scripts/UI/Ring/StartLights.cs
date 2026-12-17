using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>
    /// Старт на кольце: 5 ламп загораются красным по одной, гаснут — «ГАЗ!». Снизу плашка трассы с лепестками сакуры.
    /// С друзьями, пока не все загрузили трассу, — «ЖДЁМ ДРУЗЕЙ…».
    /// </summary>
    public class StartLights : MonoBehaviour
    {
        RingRace _race;
        RectTransform _root, _lightsPanel, _intro;
        readonly UiShape[] _lamps = new UiShape[5];
        readonly UiShape[] _glow = new UiShape[5];
        Text _go, _wait;
        int _lit = -1;
        bool _goSaid;
        float _introAt = -1f;
        readonly List<RectTransform> _petals = new List<RectTransform>();
        readonly List<Vector3> _petalV = new List<Vector3>();

        static readonly Color Off = new Color(0.16f, 0.1f, 0.14f, 1f);
        static readonly Color Red = UiKit.Hex(0xFF2A2A);

        /// <summary>Сколько ламп горит (для ламп на стартовой арке).</summary>
        public static int Lit { get; private set; }

        public static StartLights Create(Transform canvas, RingRace race)
        {
            var rt = UiKit.Node(canvas, "Start Lights", 0, 0, 0, 0);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var s = rt.gameObject.AddComponent<StartLights>();
            s._race = race;
            s._root = rt;
            s.Build();
            return s;
        }

        void Build()
        {
            _lightsPanel = UiKit.Node(_root, "Lights", 0, 0, 470, 110);
            _lightsPanel.anchorMin = _lightsPanel.anchorMax = new Vector2(0.5f, 1f);
            _lightsPanel.anchoredPosition = new Vector2(0f, -110f);
            UiKit.Panel(_lightsPanel, 0, 0, 470, 110, 18f, UiKit.GlassDeep);
            for (int i = 0; i < 5; i++)
            {
                float x = -176 + i * 88;
                _glow[i] = UiKit.Shape(_lightsPanel, UiShape.Kind.Circle, x, 0, 96, 96, new Color(1f, 0.1f, 0.1f, 0f));
                UiKit.Shape(_lightsPanel, UiShape.Kind.Circle, x, 0, 64, 64, new Color(0f, 0f, 0f, 0.8f));
                _lamps[i] = UiKit.Shape(_lightsPanel, UiShape.Kind.Circle, x, 0, 56, 56, Off);
            }
            _wait = UiKit.Label(_root, "", 0, 0, 1000, 60, 40, Color.white, TextAnchor.MiddleCenter, true);
            var wr = _wait.rectTransform;
            wr.anchorMin = wr.anchorMax = new Vector2(0.5f, 1f);
            wr.anchoredPosition = new Vector2(0f, -205f);
            UiKit.AddShadow(_wait, 3f, 0.7f);
            _go = UiKit.Label(_root, "ГАЗ!", 0, 120, 1200, 260, 190, UiKit.Better, TextAnchor.MiddleCenter, true);
            UiKit.AddShadow(_go, 5f, 0.6f);
            _go.gameObject.SetActive(false);

            // плашка трассы
            _intro = UiKit.Node(_root, "Intro", 0, 0, 900, 92);
            _intro.anchorMin = _intro.anchorMax = new Vector2(0.5f, 0f);
            _intro.anchoredPosition = new Vector2(0f, -200f);
            UiKit.Panel(_intro, 0, 0, 900, 92, 18f);
            UiKit.Shape(_intro, UiShape.Kind.RoundRect, 0, -44, 860, 3, UiKit.Sakura, 1.5f);
            float km = RingTrack.Active != null ? RingTrack.Active.Length / 1000f : 3.6f;
            string what = _race.IsRace ? $"{RingTrack.Laps} КРУГА" : "ПРОСТО КАТАЕМСЯ";
            var t = UiKit.Label(_intro, $"КОЛЬЦО САКУРЫ  <color=#FFB7D5>·</color>  {what}  <color=#FFB7D5>·</color>  {km:0.0} КМ".Replace('.', ','), 0, 4, 880, 60, 38, Color.white, TextAnchor.MiddleCenter, true);
            UiKit.AddShadow(t, 2f, 0.6f);
            for (int i = 0; i < 18; i++)
            {
                var p = UiKit.Shape(_root, UiShape.Kind.Circle, 0, 0, 14, 9, UiKit.A(UiKit.Sakura, 0.9f));
                var r = p.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
                r.gameObject.SetActive(false);
                _petals.Add(r);
                _petalV.Add(Vector3.zero);
            }
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            float now = Time.unscaledTime;
            bool count = gm.State == GameState.Countdown;
            bool holding = count && Room.Holding;

            if (count && _introAt < 0f && !holding) _introAt = now;
            Intro(now);

            if (count)
            {
                _lightsPanel.gameObject.SetActive(true);
                int lit = holding ? 0 : Mathf.Clamp(Mathf.FloorToInt((3f - gm.CountdownLeft) / 0.5f), 0, 5);
                if (lit != _lit)
                {
                    if (lit > _lit && lit > 0) SoundFx.I?.Ui(0.9f + lit * 0.05f);
                    _lit = lit;
                    for (int i = 0; i < 5; i++) _lamps[i].color = i < lit ? Red : Off;
                }
                for (int i = 0; i < 5; i++) _glow[i].color = new Color(1f, 0.15f, 0.1f, i < lit ? 0.28f + 0.06f * Mathf.Sin(now * 9f + i) : 0f);
                _wait.text = holding ? "ЖДЁМ ДРУЗЕЙ" + new string('.', 1 + (int)(now * 2.5f) % 3) : "";
                Lit = lit;
                _go.gameObject.SetActive(false);
                _goSaid = false;
                return;
            }
            _wait.text = "";
            Lit = 0;
            if (gm.State == GameState.Racing && gm.RaceTime < 0.9f)
            {
                if (!_goSaid) { _goSaid = true; SoundFx.I?.Ui(2.2f); }
                for (int i = 0; i < 5; i++) { _lamps[i].color = Off; _glow[i].color = Color.clear; }
                float t = gm.RaceTime / 0.9f;
                _lightsPanel.gameObject.SetActive(t < 0.5f);
                _go.gameObject.SetActive(true);
                _go.color = UiKit.A(UiKit.Better, 1f - t * t);
                _go.rectTransform.localScale = Vector3.one * (0.8f + UiKit.OutBack(Mathf.Min(1f, t * 3f)) * 0.3f + t * 0.5f);
            }
            else
            {
                _lightsPanel.gameObject.SetActive(false);
                _go.gameObject.SetActive(false);
            }
        }

        // плашка трассы выезжает снизу на 2 с, по ней летят лепестки
        void Intro(float now)
        {
            if (_introAt < 0f) { _intro.gameObject.SetActive(false); return; }
            float t = now - _introAt;
            bool on = t < 2.6f;
            _intro.gameObject.SetActive(on);
            if (on)
            {
                float a = t < 0.4f ? UiKit.OutBack(t / 0.4f) : t > 2.2f ? 1f - UiKit.OutCubic((t - 2.2f) / 0.4f) : 1f;
                _intro.anchoredPosition = new Vector2(0f, Mathf.Lerp(-120f, 130f, a));
            }
            for (int i = 0; i < _petals.Count; i++)
            {
                var p = _petals[i];
                if (!on) { p.gameObject.SetActive(false); continue; }
                if (!p.gameObject.activeSelf)
                {
                    float seed = i * 0.6180339f;
                    p.anchoredPosition = new Vector2(-480f + Mathf.Repeat(seed * 997f, 960f), 130f + Mathf.Repeat(seed * 331f, 80f) - 40f);
                    _petalV[i] = new Vector3(60f + Mathf.Repeat(seed * 113f, 90f), 30f + Mathf.Repeat(seed * 71f, 60f), Mathf.Repeat(seed * 53f, 360f));
                    p.gameObject.SetActive(true);
                }
                var v = _petalV[i];
                p.anchoredPosition += new Vector2(v.x, v.y + Mathf.Sin(now * 3f + i) * 30f) * Time.unscaledDeltaTime;
                p.localRotation = Quaternion.Euler(0f, 0f, v.z + now * 120f * (i % 2 == 0 ? 1f : -1f));
            }
        }
    }
}
