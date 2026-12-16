using UnityEngine;
using UnityEngine.UI;

namespace NeonRush
{
    /// <summary>
    /// Спидометр в стиле «тахометр гоночной игры» (GDD 16.6):
    /// тёмный полупрозрачный круг, толстая белая дуга по краю (270°), обороты 0–9 (×1000) с крупными и мелкими
    /// делениями, красная зона 7–9, тонкая стрелка оборотов (растёт внутри передачи и падает при переключении),
    /// большая белая курсивная скорость + KM/H, жёлтая плашка передачи слева, сегментная шкала нитро снизу.
    /// На нитро дуга светится синим. Все картинки рисуются кодом при запуске (с мягкими краями).
    /// </summary>
    public class SpeedometerUI : MonoBehaviour
    {
        const int Tex = 512;
        const float StartDeg = 225f, SweepDeg = 270f, MaxRpm = 9f, RedRpm = 7.5f;

        static readonly Color Cyan = new Color(0.35f, 0.95f, 1f);
        static readonly Color NitroBlue = new Color(0.35f, 0.55f, 1f);
        static readonly Color Red = new Color(1f, 0.16f, 0.2f);
        static readonly Color Yellow = new Color(1f, 0.82f, 0.1f);

        Image _halo, _rpmArc, _needleGlow, _shift;
        RectTransform _needle, _needleGlowRT;
        Text _speed, _gear, _unit;
        Image[] _nitroSeg;
        Text _nitroLabel;
        int _nitroShown = -1;
        Image _gearBox;
        Image _needleShadow;
        float _rpm, _rpmVel, _gearFlash;
        int _lastGear = 1;

        // ------------------------------------------------------------------
        public static SpeedometerUI Create(Transform parent, Font font, float size)
        {
            var go = new GameObject("Speedometer", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-36f, 58f);
            rt.sizeDelta = new Vector2(size, size);
            var s = go.AddComponent<SpeedometerUI>();
            s.Build(font, size);
            return s;
        }

        void Build(Font font, float S)
        {
            var t = transform;
            float k = S / 400f; // все размеры ниже заданы для круга 400 px

            var glowTex = SoftDisc(128);
            _halo = Img(t, "Halo", glowTex, Vector2.zero, new Vector2(S * 1.25f, S * 1.25f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.18f));
            var m = NeonMaterials.I;
            if (m.hudFace != null)
            {
                // готовые картинки: циферблат с цифрами, ниже — металлическое кольцо и стекло
                Img(t, "Shade", glowTex, new Vector2(4, -6) * k, new Vector2(S * 1.16f, S * 1.16f), new Color(0, 0, 0, 0.55f));
                Img(t, "Face", FromTexture(m.hudFace), Vector2.zero, new Vector2(S, S), Color.white);
            }
            else Img(t, "Face", FaceTexture(), Vector2.zero, new Vector2(S, S), Color.white);

            // светящаяся дуга оборотов (поверх белой)
            _rpmArc = Img(t, "RpmArc", RingTexture(0.9f, 0.945f, true), Vector2.zero, new Vector2(S, S), Cyan);
            _rpmArc.type = Image.Type.Filled;
            _rpmArc.fillMethod = Image.FillMethod.Radial360;
            _rpmArc.fillOrigin = (int)Image.Origin360.Bottom;
            _rpmArc.fillClockwise = true;
            _rpmArc.rectTransform.localRotation = Quaternion.Euler(0, 0, -45f);

            // цифры 0..9
            for (int i = 0; i <= 9 && m.hudFace == null; i++)
            {
                float a = (StartDeg - SweepDeg * i / MaxRpm) * Mathf.Deg2Rad;
                var pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (S * 0.5f * 0.64f);
                var lbl = Label(t, font, "N" + i, pos, new Vector2(60, 44) * k, Mathf.RoundToInt(34 * k),
                    i >= RedRpm ? Red : new Color(1, 1, 1, 0.92f));
                lbl.text = i.ToString();
            }
            if (m.hudFace == null)
            {
            var x1000 = Label(t, font, "x1000", new Vector2(0, S * 0.24f), new Vector2(200, 30) * k, Mathf.RoundToInt(17 * k), new Color(1, 1, 1, 0.5f));
            x1000.text = "x1000 r/min";
            x1000.fontStyle = FontStyle.Italic;
            }

            var needleTex0 = NeedleTexture();
            // лампа переключения передачи
            _shift = Img(t, "ShiftLight", glowTex, new Vector2(0, S * 0.335f), new Vector2(30, 30) * k, new Color(1, 0.2f, 0.2f, 0f));

            // передача — над осью, под стрелкой
            _gearBox = Img(t, "GearBox", RoundRect(64, 80, 12), new Vector2(0f, S * 0.125f), new Vector2(46, 54) * k, Yellow);
            _gear = Label(_gearBox.transform, font, "Gear", Vector2.zero, new Vector2(46, 54) * k, Mathf.RoundToInt(40 * k), new Color(0.05f, 0.04f, 0.06f));
            _gear.fontStyle = UiFont.Strong;
            _needleShadow = Img(t, "NeedleShadow", needleTex0, new Vector2(4f, -5f) * k, new Vector2(22 * k, S * 0.45f), new Color(0, 0, 0, 0.5f));
            _needleShadow.rectTransform.pivot = new Vector2(0.5f, 0.06f);

            // стрелка: мягкое свечение + тонкая белая игла
            var needleTex = needleTex0;
            _needleGlow = Img(t, "NeedleGlow", glowTex, Vector2.zero, new Vector2(26, S * 0.5f) * 1f, new Color(1f, 0.3f, 0.3f, 0.35f));
            _needleGlowRT = _needleGlow.rectTransform;
            _needleGlowRT.pivot = new Vector2(0.5f, 0.08f);
            var nd = Img(t, "Needle", needleTex, Vector2.zero, new Vector2(18 * k, S * 0.47f), Color.white);
            _needle = nd.rectTransform;
            _needle.pivot = new Vector2(0.5f, 0.06f);
            Img(t, "HubRing", RingTexture(0.55f, 1f, false), Vector2.zero, new Vector2(34, 34) * k, new Color(1, 1, 1, 0.9f));
            Img(t, "Hub", SoftDisc(64, true), Vector2.zero, new Vector2(22, 22) * k, new Color(0.05f, 0.04f, 0.08f, 1f));

            // скорость
            _speed = Label(t, font, "Speed", new Vector2(-2 * k, -S * 0.165f), new Vector2(240, 96) * k, Mathf.RoundToInt(72 * k), Color.white);
            _speed.fontStyle = UiFont.Strong;
            _speed.alignment = TextAnchor.MiddleCenter;
            _speed.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var sh = _speed.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.8f);
            sh.effectDistance = new Vector2(3, -3);
            _unit = Label(t, font, "Unit", new Vector2(0f, -S * 0.275f), new Vector2(120, 30) * k, Mathf.RoundToInt(22 * k), new Color(1, 1, 1, 0.75f));
            _unit.text = "КМ/Ч";
            _unit.fontStyle = UiFont.Strong;

            if (m.hudFace != null)
            {
                Img(t, "Ring", FromTexture(m.hudRing), Vector2.zero, new Vector2(S * 1.045f, S * 1.045f), Color.white);
                Img(t, "Glass", FromTexture(m.gaugeGlass.GetTexture("_BaseMap") as Texture2D), Vector2.zero, new Vector2(S, S), new Color(1, 1, 1, 0.55f));
            }

            // нитро — 12 сегментов по дуге снизу
            var nl = Label(t, font, "NitroLabel", new Vector2(0, -S * 0.385f), new Vector2(160, 26) * k, Mathf.RoundToInt(18 * k), new Color(0.6f, 0.75f, 1f, 0.85f));
            _nitroLabel = nl;
            nl.fontStyle = UiFont.Strong;
            _nitroSeg = new Image[12];
            for (int i = 0; i < _nitroSeg.Length; i++)
            {
                float u = (i + 0.5f) / _nitroSeg.Length;
                float a = (-90f - 36f + 72f * u) * Mathf.Deg2Rad;  // дуга внизу ±36°
                var pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (S * 0.5f * 1.1f);
                var seg = Img(t, "Nitro" + i, null, pos, new Vector2(15, 8) * k, NitroBlue);
                seg.rectTransform.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 90f);
                _nitroSeg[i] = seg;
            }
        }

        // ------------------------------------------------------------------
        /// <summary>Обновление каждый кадр (вызывает HUD).</summary>
        public void Tick(PlayerCarController p, float dt)
        {
            float kmh = p.SpeedKmh;
            int gear = p.Gear;
            if (gear != _lastGear)
            {
                _gearFlash = 1f;
                _lastGear = gear;
            }
            _rpm = Mathf.SmoothDamp(_rpm, Mathf.Min(p.Rpm, MaxRpm), ref _rpmVel, 0.04f, 60f, dt);

            float tRpm = Mathf.Clamp01(_rpm / MaxRpm);
            float ang = StartDeg - SweepDeg * tRpm;
            _needle.localRotation = Quaternion.Euler(0, 0, ang - 90f);
            _needleGlowRT.localRotation = _needle.localRotation;
            _needleShadow.rectTransform.localRotation = _needle.localRotation;
            _rpmArc.fillAmount = tRpm * 0.75f;

            bool red = _rpm >= RedRpm;
            Color arc = p.NitroActive
                ? Color.Lerp(NitroBlue, Color.white, 0.25f + 0.25f * Mathf.PingPong(Time.unscaledTime * 6f, 1f))
                : (red ? Color.Lerp(Cyan, Red, Mathf.InverseLerp(RedRpm, 8.2f, _rpm)) : Cyan);
            _rpmArc.color = arc;
            _halo.color = new Color(arc.r, arc.g, arc.b, p.NitroActive ? 0.32f : 0.14f);
            _needleGlow.color = new Color(1f, red ? 0.2f : 0.5f, red ? 0.2f : 0.6f, 0.3f);
            _shift.color = new Color(1f, 0.25f, 0.2f, _rpm > 8.0f ? (Mathf.PingPong(Time.unscaledTime * 10f, 1f) > 0.5f ? 1f : 0.2f) : 0f);

            _speed.text = Mathf.RoundToInt(kmh).ToString();
            _gear.text = gear.ToString();
            _gearFlash = Mathf.MoveTowards(_gearFlash, 0f, dt * 4f);
            _gearBox.rectTransform.localScale = Vector3.one * (1f + _gearFlash * 0.18f);
            _gearBox.color = Color.Lerp(Yellow, Color.white, _gearFlash * 0.6f);

            float n = p.Nitro;
            int tenths = Mathf.CeilToInt(p.NitroSeconds * 10f);
            if (tenths != _nitroShown)
            {
                _nitroShown = tenths;
                _nitroLabel.text = $"НИТРО {tenths / 10},{tenths % 10} с";
            }
            for (int i = 0; i < _nitroSeg.Length; i++)
            {
                float segFill = Mathf.Clamp01(n * _nitroSeg.Length - i);
                Color c = p.NitroActive ? Color.Lerp(NitroBlue, Color.white, Mathf.PingPong(Time.unscaledTime * 8f + i * 0.1f, 1f)) : NitroBlue;
                c.a = 0.18f + 0.82f * segFill * (n >= 0.15f || p.NitroActive ? 1f : 0.5f);
                _nitroSeg[i].color = c;
            }
        }

        // ------------------------------------------------------------------
        // Картинки
        // ------------------------------------------------------------------
        static float Cov(float signedDistPx) => Mathf.Clamp01(0.5f - signedDistPx);

        /// <summary>Угол точки в градусах (0 = вправо, против часовой) → значение шкалы 0..9 или -1 вне шкалы.</summary>
        static float ScaleValue(float angDeg)
        {
            float d = StartDeg - angDeg;
            while (d < -45f) d += 360f;
            while (d >= 315f) d -= 360f;
            if (d < 0f || d > SweepDeg) return -1f;
            return d / SweepDeg * MaxRpm;
        }

        static Sprite FaceTexture()
        {
            var px = new Color[Tex * Tex];
            float R = Tex * 0.5f;
            for (int y = 0; y < Tex; y++)
            for (int x = 0; x < Tex; x++)
            {
                float dx = x + 0.5f - R, dy = y + 0.5f - R;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float rn = r / R;
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                float v = ScaleValue(ang);

                // 1) тёмный стеклянный круг: градиент к краю + тонкие диагональные полоски (карбон)
                float disc = Cov(r - R * 0.985f);
                float carbon = ((x + y) / 6 % 2 == 0) ? 0.012f : 0f;
                Color c = new Color(0.025f + carbon, 0.02f + carbon, 0.055f + carbon, Mathf.Lerp(0.72f, 0.9f, rn) * disc);
                // блик сверху
                float hl = Mathf.Clamp01(1f - ((dy / R - 0.55f) * (dy / R - 0.55f) * 6f + (dx / R) * (dx / R) * 1.6f)) * 0.07f;
                c = Blend(c, new Color(1, 1, 1, hl * disc));

                // 2) толстая белая дуга по краю (только на шкале 0..9)
                if (v >= 0f)
                {
                    float arc = Cov(Mathf.Abs(r - R * 0.91f) - R * 0.045f);
                    c = Blend(c, new Color(1, 1, 1, 0.16f * arc)); // подложка под светящуюся дугу
                    float edge = Cov(Mathf.Abs(r - R * 0.965f) - R * 0.012f);
                    c = Blend(c, new Color(1, 1, 1, 0.95f * edge)); // тонкий белый кант
                    // красная зона 7..9
                    if (v >= RedRpm)
                    {
                        float band = Cov(Mathf.Abs(r - R * 0.825f) - R * 0.022f);
                        c = Blend(c, new Color(Red.r, Red.g, Red.b, 0.95f * band));
                    }
                }

                // 3) деления: крупные каждые 1000, средние 500, мелкие 250
                float vv = v < 0f ? -1f : v;
                if (vv >= -0.001f)
                {
                    float step = 0.25f;
                    float nearest = Mathf.Round(vv / step) * step;
                    if (nearest >= 0f && nearest <= MaxRpm)
                    {
                        float dAngDeg = (nearest - vv) / MaxRpm * SweepDeg;
                        float perp = Mathf.Abs(Mathf.Sin(dAngDeg * Mathf.Deg2Rad)) * r;
                        bool major = Mathf.Abs(nearest - Mathf.Round(nearest)) < 0.01f;
                        bool half = !major && Mathf.Abs(nearest * 2f - Mathf.Round(nearest * 2f)) < 0.01f;
                        float len = major ? 0.13f : half ? 0.085f : 0.05f;
                        float wid = major ? 3.2f : half ? 2.0f : 1.4f;
                        float r1 = R * 0.86f, r0 = r1 - R * len;
                        float inside = Mathf.Max(r0 - r, r - r1);
                        float tick = Cov(perp - wid * 0.5f) * Cov(inside);
                        Color tc = nearest >= RedRpm ? new Color(1f, 0.3f, 0.32f) : Color.white;
                        c = Blend(c, new Color(tc.r, tc.g, tc.b, (major ? 1f : 0.8f) * tick));
                    }
                }

                // 4) внутреннее тонкое кольцо вокруг центра
                float inner = Cov(Mathf.Abs(r - R * 0.4f) - 0.8f);
                c = Blend(c, new Color(1, 1, 1, 0.08f * inner));
                px[y * Tex + x] = c;
            }
            return MakeSprite(px, Tex, Tex);
        }

        static Sprite FromTexture(Texture2D tex) => Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);

        static Sprite RingTexture(float rIn, float rOut, bool soft)
        {
            int n = soft ? Tex : 64;
            var px = new Color[n * n];
            float R = n * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - R, dy = y + 0.5f - R;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Cov(Mathf.Max(R * rIn - r, r - R * rOut));
                if (soft) // светлее к середине кольца — эффект неоновой трубки
                {
                    float mid = (rIn + rOut) * 0.5f * R, half = (rOut - rIn) * 0.5f * R;
                    float core = 1f - Mathf.Clamp01(Mathf.Abs(r - mid) / half);
                    a *= 0.55f + 0.45f * core;
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
                else px[y * n + x] = new Color(1, 1, 1, a);
            }
            return MakeSprite(px, n, n);
        }

        static Sprite NeedleTexture()
        {
            int w = 32, h = 256;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = (y + 0.5f) / h;
                float half = Mathf.Lerp(5.5f, 1.2f, v);       // сужается к концу
                if (v < 0.06f) half = 4f;                      // хвостик за осью
                float d = Mathf.Abs(x + 0.5f - w * 0.5f) - half;
                float tip = Cov((v - 0.985f) * h);
                float a = Cov(d) * tip;
                Color c = v > 0.62f ? Color.Lerp(Color.white, new Color(1f, 0.35f, 0.35f), (v - 0.62f) / 0.38f) : Color.white;
                px[y * w + x] = new Color(c.r, c.g, c.b, a);
            }
            return MakeSprite(px, w, h);
        }

        static Sprite SoftDisc(int n, bool hard = false)
        {
            var px = new Color[n * n];
            float R = n * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - R, dy = y + 0.5f - R;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / R;
                float a = hard ? Cov((r - 0.97f) * R) : Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                px[y * n + x] = new Color(1, 1, 1, a);
            }
            return MakeSprite(px, n, n);
        }

        static Sprite RoundRect(int w, int h, float rad)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - rad);
                float qy = Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - rad);
                float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - rad;
                px[y * w + x] = new Color(1, 1, 1, Cov(d));
            }
            return MakeSprite(px, w, h);
        }

        static Color Blend(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a < 1e-5f) return new Color(0, 0, 0, 0);
            Color c = (src * src.a + dst * dst.a * (1f - src.a)) / a;
            c.a = a;
            return c;
        }

        static Sprite MakeSprite(Color[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
            tex.SetPixels(px);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        // ------------------------------------------------------------------
        static Image Img(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return img;
        }

        static Text Label(Transform parent, Font font, string name, Vector2 pos, Vector2 size, int fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = UiFont.Strong;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return t;
        }
    }
}
