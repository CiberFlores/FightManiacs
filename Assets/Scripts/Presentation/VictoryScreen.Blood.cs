using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Sangre de la pantalla de Victoria: una gran salpicadura detrás del título que estalla con su golpe de entrada,
    /// salpicaduras menores sobre placas y resultados, chorretones que bajan desde arriba y tres zarpazos junto al ganador.
    /// Con «Reducir movimiento» aparece todo quieto.
    /// </summary>
    public sealed partial class VictoryScreen
    {
        sealed class Splat { public RectTransform Rt; public Image Img; public float Delay, Scale; }
        sealed class Drip { public Image Img; public float Delay, Speed; }

        readonly List<Splat> _splats = new List<Splat>();
        readonly List<Drip> _drips = new List<Drip>();
        readonly List<Image> _claws = new List<Image>();

        static float H1(float x) => Mathf.Repeat(Mathf.Sin(x * 91.7f) * 43758.5453f, 1f);

        /// <summary>Mancha de sangre: gota principal con gotitas alrededor y bordes irregulares.</summary>
        static Sprite MakeSplat(string name, int seed)
        {
            const int n = 256;
            var blobs = new List<Vector3>();
            blobs.Add(new Vector3(128f, 128f, 46f));
            for (int i = 0; i < 9; i++)
            {
                float a = H1(seed * 13 + i) * Mathf.PI * 2f, d = 20f + H1(seed * 7 + i * 3) * 30f;
                blobs.Add(new Vector3(128f + Mathf.Cos(a) * d, 128f + Mathf.Sin(a) * d, 18f + H1(seed + i * 5) * 16f));
            }
            for (int i = 0; i < 22; i++)
            {
                float a = H1(seed * 31 + i * 7) * Mathf.PI * 2f, d = 60f + H1(seed * 17 + i) * 60f;
                blobs.Add(new Vector3(128f + Mathf.Cos(a) * d, 128f + Mathf.Sin(a) * d, 2.5f + H1(seed * 3 + i * 11) * 7f));
            }
            return Shape(name, n, (x, y) =>
            {
                float f = 0f;
                foreach (var b in blobs) { float dx = x - b.x, dy = y - b.y; f += b.z * b.z / (dx * dx + dy * dy + 1f); }
                return Mathf.Clamp01((f - 0.9f) * 4f);
            });
        }

        static Sprite MakeDrip()
        {
            const int n = 128;
            return Shape("Drip", n, (x, y) =>
            {
                float v = y / n; // 0 abajo, 1 arriba
                float w = Mathf.Lerp(4f, 11f, v) + 3f * Mathf.Sin(v * 19f);
                float bulb = Mathf.Clamp01(1f - Mathf.Abs(y - 10f) / 10f) * 7f;
                return Mathf.Clamp01(Mathf.Max(w, bulb) - Mathf.Abs(x - n * 0.5f) * 1.6f);
            });
        }

        void BuildBloodBack(RectTransform parent)
        {
            // 2026-11-24: la pantalla va sobre el escenario real; solo salpicaduras pequeñas en los bordes (nada de manchas que lo tapen).
            AddSplat(parent, MakeSplat("Splat2", 11), 1830f, 600f, 170f, 170f, new Color(0.5f, 0.01f, 0.02f, 0.55f), 0.62f);
            AddSplat(parent, MakeSplat("Splat3", 27), 70f, 880f, 190f, 190f, new Color(0.48f, 0f, 0.02f, 0.5f), 0.78f);
        }

        void BuildBloodFront(RectTransform parent)
        {
            var drip = MakeDrip();
            for (int i = 0; i < 6; i++)
            {
                float x = 1060f + i * 140f + H1(i * 3.1f) * 50f; // solo a la derecha: no cae sobre el ganador
                float len = 60f + H1(i * 7.7f) * 150f;
                var img = Img("Drip" + i, parent, drip, new Color(0.55f, 0.01f, 0.02f, 0.85f), x, -8f, 26f + H1(i) * 14f, len);
                img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Vertical; img.fillOrigin = (int)Image.OriginVertical.Top;
                img.raycastTarget = false;
                _drips.Add(new Drip { Img = img, Delay = 0.5f + H1(i * 5.3f) * 0.9f, Speed = 0.35f + H1(i * 2.2f) * 0.6f });
            }
            // Zarpazos junto al ganador.
            for (int i = 0; i < 3; i++)
            {
                var c = Img("Claw" + i, parent, null, new Color(0.75f, 0.02f, 0.03f, 0.9f), 120f + i * 46f, 300f + i * 30f, 560f, 16f - i * 3f);
                c.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -58f);
                c.type = Image.Type.Filled; c.fillMethod = Image.FillMethod.Horizontal;
                c.sprite = Shape("ClawStroke", 64, (x, y) => Mathf.Clamp01(1f - Mathf.Abs(y - 32f) / (32f * (0.25f + 0.75f * Mathf.Sin(x / 64f * Mathf.PI)))));
                c.raycastTarget = false;
                _claws.Add(c);
            }
        }

        void AddSplat(RectTransform parent, Sprite sp, float cx, float cy, float w, float h, Color col, float delay)
        {
            var img = Img("Splat" + _splats.Count, parent, sp, col, cx - w * 0.5f, cy - h * 0.5f, w, h);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition += new Vector2(w * 0.5f, -h * 0.5f);
            rt.localRotation = Quaternion.Euler(0f, 0f, H1(_splats.Count * 9.1f) * 360f);
            _splats.Add(new Splat { Rt = rt, Img = img, Delay = delay, Scale = 1f });
        }

        void AnimateBlood(float t, bool still)
        {
            if (still) t = 10f;
            foreach (var s in _splats)
            {
                float k = Mathf.Clamp01((t - s.Delay) / 0.16f);
                float pop = k >= 1f ? 1f : Mathf.Lerp(0.2f, 1.12f, Ease(k));
                if (k >= 1f && t - s.Delay < 0.4f) pop = Mathf.Lerp(1.12f, 1f, (t - s.Delay - 0.16f) / 0.24f);
                s.Rt.localScale = Vector3.one * (k <= 0f ? 0f : pop);
            }
            foreach (var d in _drips) d.Img.fillAmount = Mathf.Clamp01((t - d.Delay) * d.Speed);
            for (int i = 0; i < _claws.Count; i++) _claws[i].fillAmount = Mathf.Clamp01((t - 1.0f - i * 0.08f) / 0.12f);
        }
    }
}
