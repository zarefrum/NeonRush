using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonRush
{
    /// <summary>Громкость музыки и звуков игры. Хранится в профиле игрока, 50 % — обычная.</summary>
    public static class GameVolume
    {
        /// <summary>0 — музыка, 1 — мотор, удары и звуки меню.</summary>
        public static float Get(int i) => i == 0 ? (SaveSystem.Data.musicOff ? 0f : SaveSystem.Data.musicVol) : SaveSystem.Data.sfxVol;

        /// <summary>Во сколько раз громче или тише обычного играют звуки игры.</summary>
        public static float Sfx => SaveSystem.Data.sfxVol * 2f;

        public static void Set(int i, float v, bool save = true)
        {
            var d = SaveSystem.Data;
            v = Mathf.Clamp01(Mathf.Round(v * 100f) / 100f);
            if (i == 0) { d.musicVol = v; d.musicOff = false; }
            else d.sfxVol = v;
            if (save) SaveSystem.Save();
        }

        public static void Step(int i, int dir)
        {
            Set(i, Mathf.Round(Get(i) * 10f + dir) / 10f);
            if (i == 1) SoundFx.I?.Ui(1.4f); // сразу слышно, как стало
        }
    }

    /// <summary>Две полосы громкости: в главном меню и на паузе. Мышью полосу можно тянуть.</summary>
    public class VolumePanel : MonoBehaviour
    {
        const float W = 230f;
        static readonly Color Pink = new Color(1f, 0.3f, 0.72f), Cyan = new Color(0.3f, 0.95f, 1f);

        /// <summary>Мышь занята полосой — машину в это время не крутим.</summary>
        public static bool Busy { get; private set; }

        readonly RectTransform[] _bar = new RectTransform[2], _fill = new RectTransform[2], _knob = new RectTransform[2];
        readonly Text[] _pct = new Text[2], _name = new Text[2];
        bool _keys;
        int _drag = -1, _row;

        /// <summary>keys — управлять ещё стрелками и крестовиной (на паузе).</summary>
        public static VolumePanel Create(Transform parent, Vector2 pos, float scale, bool keys)
        {
            var go = new GameObject("Volume", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(450, 110);
            rt.localScale = Vector3.one * scale;
            var p = go.AddComponent<VolumePanel>();
            p._keys = keys;
            for (int i = 0; i < 2; i++) p.Row(i);
            p.Show();
            return p;
        }

        public RectTransform Bar(int i) => _bar[i];

        void Row(int i)
        {
            float y = 24f - 48f * i;
            var col = i == 0 ? Pink : Cyan;
            _name[i] = Label(i == 0 ? "МУЗЫКА" : "ЗВУКИ", -140, y, 140, TextAnchor.MiddleLeft);
            _bar[i] = Box(transform, 30, y, W, 40, new Color(0, 0, 0, 0.004f)); // зона для мыши выше самой полосы
            Box(_bar[i], 0, 0, W, 10, new Color(1f, 1f, 1f, 0.2f));
            _fill[i] = Box(_bar[i], 0, 0, W, 10, col);
            _knob[i] = Box(_bar[i], 0, 0, 10, 26, Color.white);
            _pct[i] = Label("", 190, y, 70, TextAnchor.MiddleRight);
        }

        RectTransform Box(Transform parent, float x, float y, float w, float h, Color c)
        {
            var g = new GameObject("Box", typeof(RectTransform));
            g.transform.SetParent(parent, false);
            var im = g.AddComponent<Image>();
            im.color = c;
            im.raycastTarget = false;
            im.rectTransform.anchoredPosition = new Vector2(x, y);
            im.rectTransform.sizeDelta = new Vector2(w, h);
            return im.rectTransform;
        }

        Text Label(string s, float x, float y, float w, TextAnchor a)
        {
            var g = new GameObject("Text", typeof(RectTransform));
            g.transform.SetParent(transform, false);
            var t = g.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontStyle = FontStyle.BoldAndItalic;
            t.fontSize = 24;
            t.alignment = a;
            t.text = s;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.rectTransform.anchoredPosition = new Vector2(x, y);
            t.rectTransform.sizeDelta = new Vector2(w, 40);
            return t;
        }

        void Show()
        {
            for (int i = 0; i < 2; i++)
            {
                float v = GameVolume.Get(i);
                _fill[i].sizeDelta = new Vector2(W * v, 10);
                _fill[i].anchoredPosition = new Vector2(W * (v - 1f) / 2f, 0);
                _knob[i].anchoredPosition = new Vector2(W * (v - 0.5f), 0);
                _pct[i].text = v <= 0f ? "ВЫКЛ" : Mathf.RoundToInt(v * 100f) + "%";
                _name[i].color = _pct[i].color = !_keys || _row == i ? Color.white : new Color(1, 1, 1, 0.55f);
            }
        }

        void OnDisable()
        {
            if (_drag >= 0) SaveSystem.Save();
            _drag = -1;
            Busy = false;
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m != null && !GameInput.UiLock)
            {
                Vector2 pos = m.position.ReadValue();
                if (m.leftButton.wasPressedThisFrame)
                    for (int i = 0; i < 2; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(_bar[i], pos, null)) _drag = _row = i;
                if (_drag >= 0)
                {
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_bar[_drag], pos, null, out var at))
                        GameVolume.Set(_drag, at.x / W + 0.5f, false);
                    if (!m.leftButton.isPressed)
                    {
                        if (_drag == 1) SoundFx.I?.Ui(1.4f);
                        SaveSystem.Save();
                        _drag = -1;
                    }
                }
                Busy = _drag >= 0;
            }
            if (_keys)
            {
                var k = Keyboard.current;
                var g = Gamepad.current;
                bool up = k != null && (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) || g != null && g.dpad.up.wasPressedThisFrame;
                bool down = k != null && (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) || g != null && g.dpad.down.wasPressedThisFrame;
                if (up) _row = 0;
                if (down) _row = 1;
                int dir = GameInput.CarSwitch; // A D, стрелки влево-вправо, крестовина
                if (dir != 0) GameVolume.Step(_row, dir);
            }
#endif
            Show();
        }
    }
}
