using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Kit de animación y efectos para pantallas de menú (2026-11-18), reutilizable y sin dependencias: entradas escalonadas
    /// de grupos (deslizamiento con rebote + fundido), golpe de escala, brasas que suben, humo que deriva, destellos que
    /// recorren un marco, y barrido de luz por toda la pantalla. Todo con uGUI y el sprite suave procedural; respeta
    /// <see cref="HudPreferences.Motion"/> (apagado = estado final sin movimiento). Se avanza con <see cref="Tick"/>.
    /// </summary>
    public sealed class MenuFx
    {
        sealed class Entry { public RectTransform Rt; public CanvasGroup Cg; public Vector2 Base, From; public float Delay, Dur, ScaleFrom; }
        sealed class Mote { public RectTransform Rt; public Image Img; public Vector2 Vel; public float Life, Max, Size; public bool Smoke; }
        sealed class Shine { public RectTransform Rt; public float Width, Period, Phase; public System.Func<bool> Active; }

        readonly List<Entry> _entries = new List<Entry>();
        readonly List<Mote> _motes = new List<Mote>();
        readonly List<Shine> _shines = new List<Shine>();
        readonly System.Random _rnd = new System.Random(7);
        float _t = 99f, _clock;
        RectTransform _area;
        Vector2 _areaSize;
        Image _sweep;
        float _sweepT = 99f;
        Color _emberColor = new Color(1f, 0.4f, 0.12f);

        public float IntroTime => _t;
        /// <summary>Opacidad máxima del humo (0,16 por defecto; más alta sobre fondos oscuros).</summary>
        public float SmokeAlpha = 0.16f;
        bool Motion => HudPreferences.Motion != HudMotionLevel.Off;

        /// <summary>Un grupo entra desde <paramref name="offset"/> (px) con fundido, tras <paramref name="delay"/> s.</summary>
        public void Enter(RectTransform rt, Vector2 offset, float delay, float dur = 0.45f, float scaleFrom = 1f)
        {
            if (rt == null) return;
            // Sin «??»: GetComponent devuelve un nulo falso de Unity que «??» no detecta.
            var cg = rt.GetComponent<CanvasGroup>();
            if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
            _entries.Add(new Entry { Rt = rt, Cg = cg, Base = rt.anchoredPosition, From = offset, Delay = delay, Dur = dur, ScaleFrom = scaleFrom });
        }

        /// <summary>Reinicia las entradas (al abrir la pantalla).</summary>
        public void Play() { _t = 0f; Apply(); }

        /// <summary>Barrido de luz que cruza la pantalla (cambio de selección importante).</summary>
        public void Sweep() { _sweepT = 0f; }

        /// <summary>Capa de partículas: <paramref name="embers"/> brasas que suben y <paramref name="smoke"/> nubes de humo.</summary>
        public void Particles(RectTransform parent, Vector2 size, int embers, int smoke, Color ember)
        {
            _area = parent; _areaSize = size; _emberColor = ember;
            var soft = CineFilm.Soft();
            for (int i = 0; i < smoke; i++) _motes.Add(Spawn(parent, soft, true, true));
            for (int i = 0; i < embers; i++) _motes.Add(Spawn(parent, soft, false, true));
            _sweep = UiKit.MakeImage("Sweep", parent, new Color(1f, 0.85f, 0.75f, 0f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(260f, size.y * 1.6f));
            _sweep.sprite = soft;
            _sweep.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        }

        Mote Spawn(RectTransform parent, Sprite soft, bool smoke, bool anywhere)
        {
            var img = UiKit.MakeImage(smoke ? "Smoke" : "Ember", parent, Color.clear, new Vector2(0f, 0f), Vector2.zero, Vector2.one);
            img.sprite = soft;
            var m = new Mote { Rt = img.rectTransform, Img = img, Smoke = smoke };
            Reset(m, anywhere);
            return m;
        }

        void Reset(Mote m, bool anywhere)
        {
            float r() => (float)_rnd.NextDouble();
            m.Size = m.Smoke ? 320f + r() * 460f : 7f + r() * 15f;
            m.Max = m.Smoke ? 9f + r() * 8f : 2.5f + r() * 3.5f;
            m.Life = anywhere ? r() * m.Max : 0f;
            float x = r() * _areaSize.x, y = anywhere ? r() * _areaSize.y : -20f;
            m.Rt.anchoredPosition = new Vector2(x, y);
            m.Rt.sizeDelta = new Vector2(m.Size, m.Size * (m.Smoke ? 0.55f : 1f));
            m.Vel = m.Smoke ? new Vector2(10f + r() * 25f, 4f + r() * 10f) : new Vector2(-15f + r() * 30f, 60f + r() * 120f);
        }

        /// <summary>Destello que recorre un marco (el marco necesita <see cref="RectMask2D"/>); solo mientras <paramref name="active"/>.</summary>
        public void AddShine(RectTransform frame, System.Func<bool> active, float period = 1.6f)
        {
            if (frame.GetComponent<RectMask2D>() == null) frame.gameObject.AddComponent<RectMask2D>();
            var img = UiKit.MakeImage("Shine", frame, new Color(1f, 1f, 1f, 0f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(46f, frame.rect.height * 2f + 60f));
            img.sprite = CineFilm.Soft();
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -22f);
            _shines.Add(new Shine { Rt = img.rectTransform, Width = frame.rect.width, Period = period, Phase = (float)_rnd.NextDouble(), Active = active });
        }

        public void Tick(float dt)
        {
            _clock += dt;
            _t += dt;
            Apply();
            bool motion = Motion;
            foreach (var m in _motes)
            {
                if (!motion) { m.Img.color = Color.clear; continue; }
                m.Life += dt;
                if (m.Life >= m.Max) Reset(m, false);
                var p = m.Rt.anchoredPosition + m.Vel * dt;
                if (!m.Smoke) p.x += Mathf.Sin(_clock * 2f + m.Size) * 12f * dt;
                if (p.x > _areaSize.x + m.Size) p.x = -m.Size;
                m.Rt.anchoredPosition = p;
                float k = m.Life / m.Max, fade = Mathf.Clamp01(k * 5f) * Mathf.Clamp01((1f - k) * 3f);
                m.Img.color = m.Smoke
                    ? new Color(0.42f, 0.34f, 0.36f, SmokeAlpha * fade)
                    : new Color(_emberColor.r, _emberColor.g, _emberColor.b, fade * (0.55f + 0.45f * Mathf.Sin(_clock * 13f + m.Size)));
            }
            foreach (var s in _shines)
            {
                bool on = motion && s.Active();
                if (!on) { s.Rt.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f); continue; }
                float k = Mathf.Repeat(_clock / s.Period + s.Phase, 1f);
                s.Rt.anchoredPosition = new Vector2(Mathf.Lerp(-60f, s.Width + 60f, k), 0f);
                s.Rt.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.35f * Mathf.Sin(k * Mathf.PI));
            }
            if (_sweep != null)
            {
                _sweepT += dt;
                float k = Mathf.Clamp01(_sweepT / 0.55f);
                _sweep.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-300f, _areaSize.x + 300f, k), 0f);
                _sweep.color = new Color(1f, 0.6f, 0.45f, motion && k < 1f ? 0.28f * Mathf.Sin(k * Mathf.PI) : 0f);
            }
        }

        void Apply()
        {
            bool motion = Motion;
            foreach (var e in _entries)
            {
                float k = motion ? Mathf.Clamp01((_t - e.Delay) / e.Dur) : 1f;
                float back = BackOut(k);
                e.Rt.anchoredPosition = e.Base + e.From * (1f - back);
                e.Cg.alpha = Mathf.Clamp01(k * 2.2f);
                if (e.ScaleFrom != 1f) e.Rt.localScale = Vector3.one * Mathf.Lerp(e.ScaleFrom, 1f, back);
            }
        }

        /// <summary>Curva con rebote al final (entrada contundente).</summary>
        public static float BackOut(float k)
        {
            const float c = 1.70158f;
            float x = k - 1f;
            return 1f + (c + 1f) * x * x * x + c * x * x;
        }
    }
}
