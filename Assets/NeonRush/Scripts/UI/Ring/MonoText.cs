using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>Текст, где каждая буква в ячейке одной ширины (у Russo One цифры разной ширины — время иначе «прыгает»).</summary>
    public class MonoText : MonoBehaviour
    {
        readonly List<Text> _cells = new List<Text>();
        string _shown;
        int _size;
        Color _color;
        bool _bold;
        TextAnchor _align;
        float _digitW, _punctW;

        public static MonoText Create(Transform parent, float x, float y, int size, Color c, bool bold, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var rt = UiKit.Node(parent, "Mono", x, y, 10, size * 1.3f);
            var m = rt.gameObject.AddComponent<MonoText>();
            m._size = size;
            m._color = c;
            m._bold = bold;
            m._align = align;
            m._digitW = size * 0.66f;
            m._punctW = size * 0.34f;
            return m;
        }

        public Color Color
        {
            get => _color;
            set
            {
                if (_color == value) return;
                _color = value;
                foreach (var t in _cells) t.color = value;
            }
        }

        float W(char ch) => ch == ':' || ch == '.' || ch == ',' || ch == ' ' ? _punctW : _digitW;

        public float Width
        {
            get
            {
                if (_shown == null) return 0f;
                float w = 0f;
                foreach (char ch in _shown) w += W(ch);
                return w;
            }
        }

        public void Set(string s)
        {
            if (s == _shown) return;
            _shown = s;
            while (_cells.Count < s.Length)
            {
                var t = UiKit.Label(transform, "", 0, 0, _digitW, _size * 1.3f, _size, _color, TextAnchor.MiddleCenter, _bold);
                UiKit.AddShadow(t, 2f, 0.5f);
                _cells.Add(t);
            }
            float total = Width;
            float x = _align == TextAnchor.MiddleLeft ? 0f : _align == TextAnchor.MiddleRight ? -total : -total / 2f;
            for (int i = 0; i < _cells.Count; i++)
            {
                var t = _cells[i];
                if (i >= s.Length) { t.text = ""; continue; }
                float w = W(s[i]);
                t.text = s[i].ToString();
                t.rectTransform.sizeDelta = new Vector2(w, _size * 1.3f);
                t.rectTransform.anchoredPosition = new Vector2(x + w / 2f, 0f);
                x += w;
            }
        }
    }
}
