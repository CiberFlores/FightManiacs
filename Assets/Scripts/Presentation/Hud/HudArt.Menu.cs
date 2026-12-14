using System;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Arte del menú principal (misma técnica de metal con bisel y neón rojo que el HUD): botones angulares, panel de información,
    /// placa del logo, etiqueta de estado e iconos de modo en blanco (se tiñen con el color de la Image). Se exporta con
    /// <c>HudArtBuilder</c> a <c>Resources/Hud/Hud_Menu*.png</c> y se puede sustituir por arte definitivo con el mismo nombre.
    /// </summary>
    public static partial class HudArt
    {
        public const int MenuButtonW = 640, MenuButtonH = 80;
        public const int MenuPanelW = 1024, MenuPanelH = 256, MenuTallH = 768;
        public const int MenuLogoW = 900, MenuLogoH = 220;
        public const int MenuTagW = 256, MenuTagH = 56;
        public const int MenuIconSize = 96;

        /// <summary>Ids de modo con icono propio (el sprite se llama <c>MenuIcon_&lt;id&gt;</c>).</summary>
        public static readonly string[] MenuIconIds =
            { "arcade", "versus", "cpu", "training", "online", "ranked", "ghost", "tournament", "gallery", "options", "quit" };

        static Texture2D GenerateMenu(string name)
        {
            switch (name)
            {
                case "MenuButton": return MenuButtonTex(false);
                case "MenuButtonHot": return MenuButtonTex(true);
                case "MenuPanel": return MenuPanelTex(MenuPanelH);
                case "MenuPanelTall": return MenuPanelTex(MenuTallH);
                case "MenuLogo": return MenuLogoTex();
                case "MenuTag": return MenuTagTex();
            }
            if (name.StartsWith("MenuIcon_", StringComparison.Ordinal)) return MenuIconTex(name.Substring(9));
            return null;
        }

        static Vector2[] MenuButtonPoly() => new[]
        {
            new Vector2(34, 8), new Vector2(MenuButtonW - 8, 8), new Vector2(MenuButtonW - 8, 40),
            new Vector2(MenuButtonW - 42, MenuButtonH - 8), new Vector2(8, MenuButtonH - 8), new Vector2(8, 40),
        };

        /// <summary>Margen horizontal del interior del botón (bisel + ranura + neón), en píxeles de textura.</summary>
        public const float MenuButtonInset = 8f + 7f + 2f + 3f;

        static Texture2D MenuButtonTex(bool hot)
        {
            return RenderPlate(new PlateSpec
            {
                W = MenuButtonW, H = MenuButtonH, Poly = MenuButtonPoly(), Bevel = 7f, Groove = 2f, NeonStrength = hot ? 1f : 0.55f, NeonGlow = hot ? 6f : 3.5f,
                OpaqueInterior = true,
                Interior = (x, y, dn) =>
                {
                    float t = x / (float)MenuButtonW;
                    float v = Mathf.Lerp(1f, 0.55f, (y - 10f) / MenuButtonH);
                    if (!hot) return new Color(0.035f * v + 0.01f, 0.04f * v + 0.01f, 0.055f * v + 0.012f, 0.9f);
                    float k = Mathf.Lerp(0.78f, 0.12f, Mathf.SmoothStep(0f, 1f, t));
                    return new Color(0.62f * k * v + 0.03f, 0.04f * k * v + 0.01f, 0.05f * k * v + 0.012f, 0.96f);
                },
                Decor = (px, w, h) =>
                {
                    Paint(px, w, h, new[] { new Vector2(16, 18), new Vector2(16, 40), new Vector2(34, 18) }, (x, y) => hot ? Color.white * 0.9f : RedGlow * 0.7f);
                    Rivet(px, w, h, MenuButtonW - 20, 20, 3f);
                },
            });
        }

        static Vector2[] MenuPanelPoly(int ph) => new[]
        {
            new Vector2(10, 10), new Vector2(10, ph - 60), new Vector2(60, ph - 10),
            new Vector2(MenuPanelW - 10, ph - 10), new Vector2(MenuPanelW - 10, 60), new Vector2(MenuPanelW - 60, 10),
        };

        static Texture2D MenuPanelTex(int ph)
        {
            return RenderPlate(new PlateSpec
            {
                W = MenuPanelW, H = ph, Poly = MenuPanelPoly(ph), Bevel = 14f, Groove = 3f, NeonStrength = 0.9f, NeonGlow = 8f, OpaqueInterior = true,
                Interior = (x, y, dn) => new Color(0.02f, 0.022f, 0.03f, 0.88f + 0.08f * (y / (float)ph)),
                Decor = (px, w, h) =>
                {
                    Paint(px, w, h, new[] { new Vector2(22, 22), new Vector2(22, 70), new Vector2(40, 70), new Vector2(40, 40), new Vector2(70, 40), new Vector2(70, 22) }, (x, y) => RedGlow * 0.85f);
                    Rivet(px, w, h, 40, ph - 48, 5f); Rivet(px, w, h, MenuPanelW - 40, 40, 5f);
                },
            });
        }

        static Texture2D MenuLogoTex()
        {
            int w = MenuLogoW, h = MenuLogoH;
            var poly = new[]
            {
                new Vector2(10, 40), new Vector2(40, 10), new Vector2(w - 10, 10), new Vector2(w - 10, h - 40), new Vector2(w - 40, h - 10), new Vector2(10, h - 10),
            };
            return RenderPlate(new PlateSpec
            {
                W = w, H = h, Poly = poly, Bevel = 16f, Groove = 4f, NeonStrength = 1f, NeonGlow = 9f, OpaqueInterior = true,
                Interior = (x, y, dn) => new Color(0.015f, 0.016f, 0.022f, 0.86f),
                Decor = (px, hw, hh) =>
                {
                    Paint(px, hw, hh, new[] { new Vector2(40, 28), new Vector2(w - 150, 28), new Vector2(w - 120, 38), new Vector2(40, 38) }, (x, y) => RedGlow);
                    Rivet(px, hw, hh, 30, h - 30, 5f); Rivet(px, hw, hh, w - 30, 30, 5f);
                },
            });
        }

        static Texture2D MenuTagTex()
        {
            int w = MenuTagW, h = MenuTagH;
            var poly = new[] { new Vector2(14, 6), new Vector2(w - 6, 6), new Vector2(w - 6, h - 20), new Vector2(w - 20, h - 6), new Vector2(6, h - 6), new Vector2(6, 20) };
            return RenderPlate(new PlateSpec
            {
                W = w, H = h, Poly = poly, Bevel = 5f, Groove = 1.5f, NeonStrength = 0.5f, NeonGlow = 3f, OpaqueInterior = true,
                Interior = (x, y, dn) => new Color(0.9f, 0.9f, 0.9f, 1f),
            });
        }

        // ---------- Iconos (glifos blancos por distancia con signo) ----------

        sealed class Glyph
        {
            readonly int _n;
            public readonly float[] A;

            public Glyph(int n) { _n = n; A = new float[n * n]; }

            public void Add(Func<Vector2, float> dist)
            {
                for (int y = 0; y < _n; y++)
                    for (int x = 0; x < _n; x++)
                        A[y * _n + x] = Mathf.Max(A[y * _n + x], Coverage(dist(new Vector2(x + 0.5f, y + 0.5f))));
            }

            public void Sub(Func<Vector2, float> dist)
            {
                for (int y = 0; y < _n; y++)
                    for (int x = 0; x < _n; x++)
                        A[y * _n + x] *= 1f - Coverage(dist(new Vector2(x + 0.5f, y + 0.5f)));
            }

            public Texture2D ToTexture()
            {
                var tex = NewTexture(_n, _n);
                var px = new Color32[_n * _n];
                for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, A[i]);
                tex.SetPixels32(px);
                tex.Apply(false);
                return tex;
            }
        }

        static float SegD(Vector2 p, Vector2 a, Vector2 b, float w)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude - w;
        }

        static float RingD(Vector2 p, Vector2 c, float r, float w) => Mathf.Abs((p - c).magnitude - r) - w;
        static float DiscD(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        static float BoxD(Vector2 p, Vector2 c, float h) => Mathf.Max(Mathf.Abs(p.x - c.x) - h, Mathf.Abs(p.y - c.y) - h);

        static Texture2D MenuIconTex(string id)
        {
            var g = new Glyph(MenuIconSize);
            var c = new Vector2(48f, 48f);
            switch (id)
            {
                case "arcade":
                    for (int k = 0; k < 3; k++)
                    {
                        float x0 = 16f + k * 22f;
                        g.Add(p => Mathf.Min(SegD(p, new Vector2(x0, 72f), new Vector2(x0 + 18f, 48f), 4.5f), SegD(p, new Vector2(x0 + 18f, 48f), new Vector2(x0, 24f), 4.5f)));
                    }
                    break;
                case "versus":
                    g.Add(p => PolyDist(p, new[] { new Vector2(10, 22), new Vector2(10, 74), new Vector2(44, 48) }));
                    g.Add(p => PolyDist(p, new[] { new Vector2(86, 22), new Vector2(86, 74), new Vector2(52, 48) }));
                    break;
                case "cpu":
                    g.Add(p => Mathf.Abs(BoxD(p, c, 22f)) - 4f);
                    g.Add(p => BoxD(p, c, 9f));
                    for (int i = -1; i <= 1; i++)
                    {
                        float o = i * 13f;
                        g.Add(p => SegD(p, new Vector2(48 + o, 72), new Vector2(48 + o, 86), 2.5f));
                        g.Add(p => SegD(p, new Vector2(48 + o, 24), new Vector2(48 + o, 10), 2.5f));
                        g.Add(p => SegD(p, new Vector2(72, 48 + o), new Vector2(86, 48 + o), 2.5f));
                        g.Add(p => SegD(p, new Vector2(24, 48 + o), new Vector2(10, 48 + o), 2.5f));
                    }
                    break;
                case "training":
                    g.Add(p => RingD(p, c, 34f, 2.8f));
                    g.Add(p => RingD(p, c, 20f, 2.8f));
                    g.Add(p => DiscD(p, c, 6f));
                    g.Add(p => SegD(p, new Vector2(48, 4), new Vector2(48, 20), 2.2f));
                    g.Add(p => SegD(p, new Vector2(48, 92), new Vector2(48, 76), 2.2f));
                    g.Add(p => SegD(p, new Vector2(4, 48), new Vector2(20, 48), 2.2f));
                    g.Add(p => SegD(p, new Vector2(92, 48), new Vector2(76, 48), 2.2f));
                    break;
                case "online":
                    g.Add(p => RingD(p, c, 36f, 3.2f));
                    g.Add(p => RingD(new Vector2((p.x - 48f) * 36f / 15f + 48f, p.y), c, 36f, 3.2f) * 0.42f);
                    g.Add(p => SegD(p, new Vector2(12, 48), new Vector2(84, 48), 2.2f));
                    g.Add(p => SegD(p, new Vector2(18, 70), new Vector2(78, 70), 2.2f));
                    g.Add(p => SegD(p, new Vector2(18, 26), new Vector2(78, 26), 2.2f));
                    break;
                case "ranked":
                    g.Add(p => PolyDist(p, new[] { new Vector2(48, 88), new Vector2(12, 74), new Vector2(12, 46), new Vector2(48, 8), new Vector2(84, 46), new Vector2(84, 74) }));
                    g.Sub(p => Mathf.Min(SegD(p, new Vector2(28, 52), new Vector2(48, 38), 4f), SegD(p, new Vector2(48, 38), new Vector2(68, 52), 4f)));
                    g.Sub(p => Mathf.Min(SegD(p, new Vector2(28, 68), new Vector2(48, 54), 4f), SegD(p, new Vector2(48, 54), new Vector2(68, 68), 4f)));
                    break;
                case "ghost":
                {
                    var pts = new System.Collections.Generic.List<Vector2>();
                    for (int i = 0; i <= 14; i++) { float a = Mathf.PI * i / 14f; pts.Add(new Vector2(48 + Mathf.Cos(a) * 32f, 56 + Mathf.Sin(a) * 32f)); }
                    pts.Add(new Vector2(16, 12)); pts.Add(new Vector2(27, 24)); pts.Add(new Vector2(38, 12)); pts.Add(new Vector2(48, 24));
                    pts.Add(new Vector2(58, 12)); pts.Add(new Vector2(69, 24)); pts.Add(new Vector2(80, 12));
                    var poly = pts.ToArray();
                    g.Add(p => PolyDist(p, poly));
                    g.Sub(p => DiscD(p, new Vector2(37, 58), 5.5f));
                    g.Sub(p => DiscD(p, new Vector2(59, 58), 5.5f));
                    break;
                }
                case "tournament":
                    g.Add(p => PolyDist(p, new[] { new Vector2(24, 84), new Vector2(72, 84), new Vector2(68, 54), new Vector2(57, 40), new Vector2(39, 40), new Vector2(28, 54) }));
                    g.Add(p => PolyDist(p, new[] { new Vector2(43, 42), new Vector2(53, 42), new Vector2(53, 22), new Vector2(43, 22) }));
                    g.Add(p => PolyDist(p, new[] { new Vector2(28, 22), new Vector2(68, 22), new Vector2(68, 10), new Vector2(28, 10) }));
                    g.Add(p => RingD(p, new Vector2(20, 66), 9f, 2.8f));
                    g.Add(p => RingD(p, new Vector2(76, 66), 9f, 2.8f));
                    break;
                case "gallery":
                    g.Add(p => Mathf.Abs(BoxD(p, c, 36f)) - 3.6f);
                    g.Add(p => PolyDist(p, new[] { new Vector2(22, 24), new Vector2(40, 54), new Vector2(50, 40), new Vector2(58, 54), new Vector2(74, 24) }));
                    g.Add(p => DiscD(p, new Vector2(64, 68), 6f));
                    break;
                case "options":
                    g.Add(p => DiscD(p, c, 27f));
                    for (int i = 0; i < 8; i++)
                    {
                        var dir = new Vector2(Mathf.Cos(i * Mathf.PI / 4f), Mathf.Sin(i * Mathf.PI / 4f));
                        g.Add(p => SegD(p, c + dir * 26f, c + dir * 38f, 6f));
                    }
                    g.Sub(p => DiscD(p, c, 11f));
                    break;
                case "quit":
                    g.Add(p =>
                    {
                        float ang = Mathf.Atan2(p.y - 48f, p.x - 48f) * Mathf.Rad2Deg;
                        return Mathf.Abs(ang - 90f) < 36f ? 1000f : RingD(p, c, 31f, 4.5f);
                    });
                    g.Add(p => SegD(p, new Vector2(48, 50), new Vector2(48, 84), 4.5f));
                    break;
                default:
                    return null;
            }
            return g.ToTexture();
        }
    }
}
