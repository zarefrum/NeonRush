using UnityEngine;

namespace NeonRush
{
    /// <summary>Звук мотора и ударов. Звуки считаются кодом при запуске, файлов не нужно.</summary>
    public class SoundFx : MonoBehaviour
    {
        public static SoundFx I { get; private set; }
        const int Rate = 44100;
        AudioSource _engine, _wind, _hits, _tyres, _nitro;
        AudioClip _nitroGo, _nitroPop;
        AudioClip _hit, _click, _thud, _tick, _slam;
        readonly AudioClip[] _fanfare = new AudioClip[3];
        AudioSource _ui;
        AudioLowPassFilter _muffle; // из салона мотор и ветер звучат глуше
        int _gear = 1;
        float _inside;

        public static void Ensure()
        {
            if (I != null) return;
            var go = new GameObject("SoundFx");
            DontDestroyOnLoad(go);
            I = go.AddComponent<SoundFx>();
        }

        void Awake()
        {
            // мотор: низкая «пила» из гармоник с лёгкой неровностью, ровно 1 секунда — склейки не слышно
            var eng = new float[Rate];
            for (int i = 0; i < Rate; i++)
            {
                float t = i / (float)Rate, s = 0f;
                for (int h = 1; h <= 9; h++) s += Mathf.Sin(2f * Mathf.PI * 55f * h * t + h * h) / Mathf.Pow(h, 1.15f);
                s *= 1f + 0.25f * Mathf.Sin(2f * Mathf.PI * 27f * t);
                eng[i] = (float)System.Math.Tanh(s * 0.7f) * 0.5f;
            }
            _engine = Loop(eng, "engine");

            var rnd = new System.Random(5);
            var wind = new float[Rate * 2];
            float lp = 0f;
            for (int i = 0; i < wind.Length; i++)
            {
                lp += ((float)rnd.NextDouble() * 2f - 1f - lp) * 0.08f;
                float edge = Mathf.Min(1f, Mathf.Min(i, wind.Length - 1 - i) / 2000f);
                wind[i] = lp * (0.6f + 0.4f * edge);
            }
            _wind = Loop(wind, "wind");

            int n = Rate * 7 / 10;
            var hit = new float[n];
            float l2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                l2 += ((float)rnd.NextDouble() * 2f - 1f - l2) * 0.35f;
                hit[i] = l2 * Mathf.Exp(-t * 9f) + Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 14f) * 0.8f
                         + Mathf.Sin(2f * Mathf.PI * 1730f * t) * Mathf.Exp(-t * 22f) * 0.12f;
            }
            _hit = AudioClip.Create("hit", n, 1, Rate, false);
            _hit.SetData(hit, 0);
            _muffle = gameObject.AddComponent<AudioLowPassFilter>();
            _muffle.cutoffFrequency = 22000f;

            // удары, щелчки и шины — на отдельном объекте, чтобы фильтр салона их не глушил
            var other = new GameObject("SoundFxCabin");
            other.transform.SetParent(transform, false);
            _hits = other.AddComponent<AudioSource>();
            _hits.spatialBlend = 0f;

            // щелчок передачи: два коротких стука металла
            var click = new float[Rate / 8];
            for (int i = 0; i < click.Length; i++)
            {
                float t = i / (float)Rate, u = t - 0.035f;
                click[i] = ((float)rnd.NextDouble() * 2f - 1f) * (Mathf.Exp(-t * 420f) * 0.5f + (u > 0f ? Mathf.Exp(-u * 300f) * 0.7f : 0f))
                           + Mathf.Sin(2f * Mathf.PI * 1150f * t) * Mathf.Exp(-t * 130f) * 0.25f
                           + (u > 0f ? Mathf.Sin(2f * Mathf.PI * 310f * u) * Mathf.Exp(-u * 70f) * 0.4f : 0f);
            }
            _click = AudioClip.Create("click", click.Length, 1, Rate, false);
            _click.SetData(click, 0);

            // глухой стук кузова изнутри
            var thud = new float[Rate / 2];
            float l3 = 0f;
            for (int i = 0; i < thud.Length; i++)
            {
                float t = i / (float)Rate;
                l3 += ((float)rnd.NextDouble() * 2f - 1f - l3) * 0.06f;
                thud[i] = Mathf.Sin(2f * Mathf.PI * (52f - 22f * t) * t) * Mathf.Exp(-t * 11f) * 0.9f + l3 * Mathf.Exp(-t * 16f) * 1.6f;
            }
            _thud = AudioClip.Create("thud", thud.Length, 1, Rate, false);
            _thud.SetData(thud, 0);

            // звуки меню — отдельный источник, чтобы высота удара их не сбивала
            _ui = other.AddComponent<AudioSource>();
            _ui.spatialBlend = 0f;
            var tick = new float[Rate / 25];
            for (int i = 0; i < tick.Length; i++)
            {
                float t = i / (float)Rate;
                tick[i] = (Mathf.Sin(2f * Mathf.PI * 2100f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 900f * t) * 0.5f) * Mathf.Exp(-t * 190f);
            }
            _tick = Clip("tick", tick);
            // контейнер падает на подиум: бас, грохот железа и звон
            var slam = new float[Rate * 3 / 2];
            float l4 = 0f;
            for (int i = 0; i < slam.Length; i++)
            {
                float t = i / (float)Rate;
                l4 += ((float)rnd.NextDouble() * 2f - 1f - l4) * 0.2f;
                slam[i] = (float)System.Math.Tanh(Mathf.Sin(2f * Mathf.PI * (48f - 14f * t) * t) * Mathf.Exp(-t * 5f) * 1.3f + l4 * Mathf.Exp(-t * 7f) * 1.7f
                    + (Mathf.Sin(2f * Mathf.PI * 183f * t) + Mathf.Sin(2f * Mathf.PI * 297f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 611f * t) * 0.4f) * Mathf.Exp(-t * 4.5f) * 0.22f) * 0.9f;
            }
            _slam = Clip("slam", slam);
            // приз: короткий аккорд, эпический — длиннее, легендарный — восходящий перебор
            float[][] notes = { new[] { 392f, 523.3f }, new[] { 392f, 523.3f, 659.3f, 784f }, new[] { 261.6f, 329.6f, 392f, 523.3f, 659.3f, 784f, 1046.5f, 1318.5f } };
            for (int q = 0; q < 3; q++)
            {
                var f = new float[(int)(Rate * (q == 2 ? 3.4f : q == 1 ? 1.8f : 1f))];
                for (int n2 = 0; n2 < notes[q].Length; n2++)
                {
                    int from = (int)(Rate * n2 * (q == 2 ? 0.14f : 0.1f));
                    for (int i = from; i < f.Length; i++)
                    {
                        float t = (i - from) / (float)Rate, w = 2f * Mathf.PI * notes[q][n2] * t;
                        f[i] += (Mathf.Sin(w) + 0.45f * Mathf.Sin(2f * w) + 0.2f * Mathf.Sin(3f * w) + 0.4f * Mathf.Sin(w * 1.004f)) * Mathf.Min(1f, t * 90f) * Mathf.Exp(-t * (q == 2 ? 1.6f : 3.2f)) * 0.2f;
                    }
                }
                for (int i = 0; i < f.Length; i++) f[i] = (float)System.Math.Tanh(f[i]) * Mathf.Min(1f, (f.Length - i) / 3000f);
                _fanfare[q] = Clip("fanfare" + q, f);
            }

            // нитро, звук работы: шипение газа и низкий рваный гул
            var jet = new float[Rate * 2];
            float j1 = 0f, j2 = 0f, j3 = 0f;
            for (int i = 0; i < jet.Length; i++)
            {
                float t = i / (float)Rate, w = (float)rnd.NextDouble() * 2f - 1f;
                j1 += (w - j1) * 0.5f;                 // шипение: верх без самого низа
                j2 += (j1 - j2) * 0.12f;
                j3 += (w - j3) * 0.02f;                // гул
                float edge = Mathf.Min(1f, Mathf.Min(i, jet.Length - 1 - i) / 1500f);
                float s = (j1 - j2) * 0.55f + j3 * 3.2f * (0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 31f * t))
                          + Mathf.Sin(2f * Mathf.PI * 62f * t) * 0.16f;
                jet[i] = (float)System.Math.Tanh(s) * (0.5f + 0.5f * edge);
            }
            _nitro = Loop(jet, "nitro");

            // включение: хлопок и нарастающий свист
            var go1 = new float[Rate * 9 / 10];
            float g1 = 0f, g2 = 0f;
            for (int i = 0; i < go1.Length; i++)
            {
                float t = i / (float)Rate, w = (float)rnd.NextDouble() * 2f - 1f;
                g1 += (w - g1) * Mathf.Lerp(0.08f, 0.6f, Mathf.Clamp01(t / 0.25f));
                g2 += (g1 - g2) * 0.05f;
                go1[i] = (float)System.Math.Tanh(Mathf.Sin(2f * Mathf.PI * (78f - 45f * t) * t) * Mathf.Exp(-t * 8f) * 1.3f
                    + (g1 - g2) * 1.5f * Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 4.2f)) * 0.85f * Mathf.Min(1f, (go1.Length - i) / 2000f);
            }
            _nitroGo = Clip("nitroGo", go1);

            // выключение: два быстрых хлопка в трубе
            var pop = new float[Rate / 2];
            float p1 = 0f;
            for (int i = 0; i < pop.Length; i++)
            {
                float t = i / (float)Rate, u = t - 0.085f;
                p1 += ((float)rnd.NextDouble() * 2f - 1f - p1) * 0.3f;
                float env = Mathf.Exp(-t * 45f) + (u > 0f ? Mathf.Exp(-u * 38f) * 0.8f : 0f);
                pop[i] = (float)System.Math.Tanh((p1 * 3f + Mathf.Sin(2f * Mathf.PI * 105f * t) * 0.8f) * env) * 0.8f;
            }
            _nitroPop = Clip("nitroPop", pop);

            // визг шин: узкая полоса шума вокруг 1 кГц плюс дрожащий тон
            var tyre = new float[Rate];
            float b1 = 0f, b2 = 0f, ph = 0f;
            for (int i = 0; i < tyre.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 2f * Mathf.Sin(Mathf.PI * 1050f / Rate);
                float x = (float)rnd.NextDouble() * 2f - 1f;
                b2 += f * b1;
                b1 += f * (x * 0.35f - b2 - 0.12f * b1);
                ph += 2f * Mathf.PI * (930f + 35f * Mathf.Sin(2f * Mathf.PI * 9f * t) + 20f * Mathf.Sin(2f * Mathf.PI * 23f * t)) / Rate;
                float edge = Mathf.Min(1f, Mathf.Min(i, tyre.Length - 1 - i) / 900f);
                tyre[i] = (float)System.Math.Tanh(b1 * 0.8f + Mathf.Sin(ph) * 0.22f + Mathf.Sin(ph * 2.01f) * 0.08f) * 0.6f * (0.35f + 0.65f * edge);
            }
            _tyres = other.AddComponent<AudioSource>();
            var tc = AudioClip.Create("tyres", tyre.Length, 1, Rate, false);
            tc.SetData(tyre, 0);
            _tyres.clip = tc;
            _tyres.loop = true;
            _tyres.volume = 0f;
            _tyres.spatialBlend = 0f;
            _tyres.Play();
        }

        AudioSource Loop(float[] data, string n)
        {
            var c = AudioClip.Create(n, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = c;
            s.loop = true;
            s.volume = 0f;
            s.spatialBlend = 0f;
            s.Play();
            return s;
        }

        static AudioClip Clip(string n, float[] data)
        {
            var c = AudioClip.Create(n, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static void Shot(AudioSource s, AudioClip c, float v) => s.PlayOneShot(c, Mathf.Min(1f, v * GameVolume.Sfx));

        public void NitroStart() => Shot(_hits, _nitroGo, 0.75f - 0.2f * _inside);
        public void NitroStop() => Shot(_hits, _nitroPop, 0.6f - 0.15f * _inside);

        public void Tick() => Shot(_ui, _tick, 0.5f);
        public void Ui(float power) => Shot(_ui, _tick, 0.28f * power);
        public void Slam() => Shot(_ui, _slam, 0.8f);
        /// <summary>Звук приза: 0 — обычный, 1 — эпический, 2 — легендарный.</summary>
        public void Fanfare(int level) => Shot(_ui, _fanfare[level], level == 2 ? 0.75f : 0.55f);

        public void Hit(float loud)
        {
            _hits.pitch = Random.Range(0.85f, 1.15f);
            Shot(_hits, _hit, Mathf.Clamp01(loud) * 0.8f * (1f - 0.45f * _inside));
            if (_inside > 0.5f) Shot(_hits, _thud, Mathf.Clamp01(0.35f + loud) * 0.9f);
        }

        void Update()
        {
            var p = PlayerCarController.I;
            var gm = GameManager.I;
            bool on = p != null && gm != null && (gm.State == GameState.Racing || gm.State == GameState.Countdown);
            float k = Time.unscaledDeltaTime * 6f;
            GameInput.TickRumble(gm == null || gm.State == GameState.Paused || gm.State == GameState.Title);
            _inside = Mathf.MoveTowards(_inside, CameraFollow.I != null && CameraFollow.I.Inside ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            _muffle.cutoffFrequency = Mathf.Lerp(22000f, 1500f, Mathf.Sqrt(_inside));
            _muffle.enabled = _inside > 0.01f;
            if (!on)
            {
                _engine.volume = Mathf.MoveTowards(_engine.volume, 0f, k);
                _wind.volume = Mathf.MoveTowards(_wind.volume, 0f, k);
                _tyres.volume = Mathf.MoveTowards(_tyres.volume, 0f, k);
                _nitro.volume = Mathf.MoveTowards(_nitro.volume, 0f, k);
                return;
            }
            float kmh = p.SpeedKmh;
            // высота звука идёт за стрелкой тахометра
            float pitch = Mathf.Lerp(0.62f, 2.05f, p.Rpm / 8.4f) + (p.NitroActive ? 0.2f : 0f);
            _engine.pitch = Mathf.Lerp(_engine.pitch, pitch * (1f - 0.07f * _inside), k * 2.5f);
            if (p.Gear != _gear)
            {
                _gear = p.Gear;
                _hits.pitch = Random.Range(0.95f, 1.05f);
                if (gm.State == GameState.Racing) Shot(_hits, _click, 0.12f + 0.38f * _inside);
            }
            _nitro.volume = Mathf.MoveTowards(_nitro.volume, p.NitroActive ? 0.3f * GameVolume.Sfx : 0f, Time.unscaledDeltaTime * 2.2f);
            _nitro.pitch = Mathf.Lerp(0.85f, 1.2f, Mathf.InverseLerp(120f, 360f, kmh));
            // визг: тормоз в пол или резкая перекладка на скорости
            float squeal = Mathf.Max(GameInput.Brake > 0.5f && kmh > 12f ? Mathf.Clamp01(kmh / 90f) : 0f, Mathf.InverseLerp(10.5f, 14f, Mathf.Abs(p.LateralVelocity)) * 0.45f);
            if (gm.State != GameState.Racing) squeal = 0f;
            _tyres.volume = Mathf.MoveTowards(_tyres.volume, squeal * Mathf.Lerp(0.3f, 0.17f, _inside) * GameVolume.Sfx, Time.unscaledDeltaTime * 1.8f);
            _tyres.pitch = Mathf.Lerp(0.82f, 1.12f, Mathf.Clamp01(kmh / 200f));
            _engine.volume = Mathf.Lerp(_engine.volume, (0.09f + 0.09f * GameInput.Throttle) * (1f + 0.35f * _inside) * GameVolume.Sfx, k);
            _wind.volume = Mathf.Lerp(_wind.volume, Mathf.Clamp01(kmh / 280f) * Mathf.Lerp(0.35f, 0.16f, _inside) * GameVolume.Sfx, k);
        }
    }
}
