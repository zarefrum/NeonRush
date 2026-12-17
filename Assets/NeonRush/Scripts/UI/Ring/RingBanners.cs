using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>
    /// Баннеры заезда: выезжают слева в верхней трети, держатся 2,5 с и уезжают вправо (по очереди).
    /// Плюс короткая плашка «+1 МЕСТО», большой таймер «ОСТАЛОСЬ 30» и мелкие строки справа («Макс вышел из гонки»).
    /// </summary>
    public class RingBanners : MonoBehaviour
    {
        RingRace _race;
        RectTransform _root;

        class Item { public string Title, Sub; public Color Color; public bool Flag; }
        readonly Queue<Item> _queue = new Queue<Item>();
        RectTransform _banner;
        UiShape _bannerBg, _bannerStripe, _flag;
        Text _bannerTitle, _bannerSub;
        float _shownAt = -99f;
        const float Hold = 2.5f, In = 0.35f, Out = 0.35f;

        RectTransform _chip;
        UiShape _chipBg;
        Text _chipText;
        float _chipAt = -99f;

        RectTransform _timer;
        Text _timerText, _timerWord;
        UiShape _timerRing;

        RectTransform _notes;
        readonly List<Text> _noteLines = new List<Text>();
        readonly List<float> _noteAt = new List<float>();

        public static RingBanners Create(Transform canvas, RingRace race)
        {
            var rt = UiKit.Node(canvas, "Banners", 0, 0, 0, 0);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var b = rt.gameObject.AddComponent<RingBanners>();
            b._race = race;
            b._root = rt;
            b.Build();
            return b;
        }

        void Build()
        {
            _banner = UiKit.Node(_root, "Banner", 0, 0, 760, 110);
            _banner.anchorMin = _banner.anchorMax = new Vector2(0.5f, 0.5f);
            _bannerBg = UiKit.Shape(_banner, UiShape.Kind.Slant, 0, 0, 760, 110, UiKit.Glass);
            _bannerBg.slant = 34f;
            _bannerStripe = UiKit.Shape(_banner, UiShape.Kind.Slant, -352, 0, 40, 110, UiKit.Pink);
            _bannerStripe.slant = 34f;
            _flag = UiKit.Shape(_banner, UiShape.Kind.Polygon, -300, 12, 34, 26, Color.white);
            _flag.points = new List<Vector2> { new Vector2(-0.5f, -0.5f), new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.35f), new Vector2(0.5f, -0.35f) };
            _bannerTitle = UiKit.Label(_banner, "", -280, 14, 660, 64, 50, Color.white, TextAnchor.MiddleLeft, true);
            _bannerSub = UiKit.Label(_banner, "", -280, -32, 660, 34, 24, UiKit.Dim, TextAnchor.MiddleLeft, true);
            UiKit.AddShadow(_bannerTitle, 3f, 0.5f);
            _banner.gameObject.SetActive(false);

            _chip = UiKit.Node(_root, "Chip", 0, 0, 260, 56);
            _chip.anchorMin = _chip.anchorMax = new Vector2(0.5f, 0.5f);
            _chip.anchoredPosition = new Vector2(0f, 60f);
            _chipBg = UiKit.Shape(_chip, UiShape.Kind.Slant, 0, 0, 260, 56, UiKit.Better);
            _chipBg.slant = 16f;
            _chipText = UiKit.Label(_chip, "", 0, 0, 260, 56, 32, UiKit.Hex(0x0B0818), TextAnchor.MiddleCenter, true);
            _chip.gameObject.SetActive(false);

            _timer = UiKit.Node(_root, "Timer", 0, 0, 220, 150);
            _timer.anchorMin = _timer.anchorMax = new Vector2(0.5f, 1f);
            _timer.anchoredPosition = new Vector2(0f, -110f);
            UiKit.Shape(_timer, UiShape.Kind.Circle, 0, 10, 124, 124, UiKit.GlassDeep);
            _timerRing = UiKit.Shape(_timer, UiShape.Kind.Ring, 0, 10, 124, 124, UiKit.Gold);
            _timerRing.thickness = 6f;
            _timerText = UiKit.Label(_timer, "30", 0, 14, 200, 80, 60, Color.white, TextAnchor.MiddleCenter, true);
            _timerWord = UiKit.Label(_timer, "ОСТАЛОСЬ", 0, -68, 260, 24, 17, Color.white, TextAnchor.MiddleCenter, true);
            UiKit.AddShadow(_timerWord, 2f, 0.8f);
            _timer.gameObject.SetActive(false);

            _notes = UiKit.Node(_root, "Notes", 0, 0, 600, 30);
            _notes.anchorMin = _notes.anchorMax = new Vector2(1f, 1f);
            _notes.anchoredPosition = new Vector2(-332f, -160f);
        }

        void Push(string title, string sub, Color c, bool flag = false)
        {
            if (_queue.Count > 3) _queue.Dequeue();
            _queue.Enqueue(new Item { Title = title, Sub = sub, Color = c, Flag = flag });
        }

        static string Signed(float d) => (d < 0f ? "−" : "+") + Mathf.Abs(d).ToString("0.00").Replace('.', ',');

        public void Lap(int lap, float last, float vsBest)
        {
            string sub = "прошлый круг  " + UiKit.Clock(last);
            if (!float.IsNaN(vsBest)) sub += $"   <color=#{UiKit.Html(vsBest <= 0f ? UiKit.Better : UiKit.Worse)}>{Signed(vsBest)}</color>";
            Push($"КРУГ {lap}", sub, UiKit.Cyan);
        }

        public void LastLap() => Push("ПОСЛЕДНИЙ КРУГ", "жми — до финиша один круг", UiKit.Gold, true);

        public void BestLap(float t) => Push("ЛУЧШИЙ КРУГ!", UiKit.Clock(t), UiKit.Record);

        public void Record(string title, float t) => Push(title, "лучший круг  " + UiKit.Clock(t), UiKit.Gold);

        public void FriendFinished(string nick, int place, Color c)
        {
            Push($"{nick.ToUpperInvariant()} ФИНИШИРОВАЛ", $"{place}-е место", c, true);
        }

        public void PlaceChange(int up)
        {
            if (up == 0) return;
            _chipAt = Time.unscaledTime;
            _chipBg.color = up > 0 ? UiKit.Better : UiKit.Worse;
            _chipText.text = (up > 0 ? "+" : "−") + Mathf.Abs(up) + " МЕСТО";
        }

        public void Note(string s)
        {
            var t = UiKit.Label(_notes, s, 300, 0, 600, 30, 20, Color.white, TextAnchor.MiddleRight, true);
            UiKit.AddShadow(t, 2f, 0.7f);
            _noteLines.Add(t);
            _noteAt.Add(Time.unscaledTime);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            var gm = GameManager.I;
            bool show = gm != null && (gm.State == GameState.Racing || gm.State == GameState.Paused);

            // баннер
            float t = now - _shownAt;
            if (t > In + Hold + Out && _queue.Count > 0 && show)
            {
                var it = _queue.Dequeue();
                _shownAt = now;
                t = 0f;
                _bannerTitle.text = it.Title;
                _bannerTitle.color = Color.Lerp(it.Color, Color.white, 0.25f);
                _bannerSub.text = it.Sub;
                _bannerStripe.color = it.Color;
                _flag.gameObject.SetActive(it.Flag);
                _bannerTitle.rectTransform.anchoredPosition = new Vector2(it.Flag ? -240f + 330f : -280f + 330f, 14f);
                _bannerSub.rectTransform.anchoredPosition = new Vector2(it.Flag ? -240f + 330f : -280f + 330f, -32f);
                _flag.color = it.Color == UiKit.Gold ? Color.white : it.Color;
            }
            bool on = t <= In + Hold + Out;
            _banner.gameObject.SetActive(on && show);
            if (on)
            {
                float x = t < In ? Mathf.Lerp(-1500f, 0f, UiKit.OutBack(t / In))
                    : t < In + Hold ? 0f
                    : Mathf.Lerp(0f, 1500f, UiKit.OutCubic((t - In - Hold) / Out) * UiKit.OutCubic((t - In - Hold) / Out));
                _banner.anchoredPosition = new Vector2(x, 250f);
            }

            // «+1 МЕСТО» — 1,2 с
            float ct = now - _chipAt;
            _chip.gameObject.SetActive(ct < 1.2f && show);
            if (ct < 1.2f) _chip.localScale = Vector3.one * (ct < 0.2f ? UiKit.OutBack(ct / 0.2f) : 1f) * (ct > 1f ? 1f - (ct - 1f) / 0.2f : 1f);

            // таймер «ОСТАЛОСЬ 30»
            float left = _race.EndsIn;
            bool timer = left >= 0f && gm != null && gm.State != GameState.Title && _race.IsRace;
            _timer.gameObject.SetActive(timer);
            if (timer)
            {
                int s = Mathf.CeilToInt(left);
                string txt = s.ToString();
                if (_timerText.text != txt) _timerText.text = txt;
                bool red = left <= 10f;
                var c = red ? UiKit.Worse : UiKit.Gold;
                _timerRing.color = c;
                _timerRing.SetFill(left / Room.FinishWait);
                _timerText.color = red ? Color.Lerp(Color.white, UiKit.Worse, 0.5f + 0.5f * Mathf.Sin(now * 8f)) : Color.white;
                _timer.localScale = Vector3.one * (red ? 1f + 0.06f * Mathf.Abs(Mathf.Sin(now * Mathf.PI)) : 1f);
                _timerWord.text = gm.State == GameState.Results ? "ДО КОНЦА ГОНКИ" : "ОСТАЛОСЬ";
            }

            // мелкие строки справа — 4 с
            for (int i = _noteLines.Count - 1; i >= 0; i--)
            {
                float a = now - _noteAt[i];
                if (a > 4f)
                {
                    Destroy(_noteLines[i].gameObject);
                    _noteLines.RemoveAt(i);
                    _noteAt.RemoveAt(i);
                    continue;
                }
                var c = _noteLines[i].color;
                c.a = a > 3.5f ? (4f - a) / 0.5f : 1f;
                _noteLines[i].color = c;
                _noteLines[i].rectTransform.anchoredPosition = new Vector2(0f, -(_noteLines.Count - 1 - i) * 30f);
            }
        }
    }
}
