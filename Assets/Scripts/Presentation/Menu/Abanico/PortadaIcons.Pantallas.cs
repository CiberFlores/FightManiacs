using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Iconos de las pantallas Fantasma, Carga, Pausa, Victoria y Galería (2026-11-30), en el mismo sistema de campos de distancia
    /// que los de la portada (caja de 100×100, y hacia abajo, blancos para teñirlos). Arte propio.
    /// </summary>
    public static partial class PortadaIcons
    {
        public static readonly string[] KindsPantallas = { "picture", "power", "hanger", "fist", "kick", "bars", "heart", "chevrons2", "info",
            "clipboard", "keyboard", "home", "dpad", "mouse", "stopwatch", "burst", "coins", "crest", "badge", "check", "brain", "skullicon" };

        static float DistPantallas(string kind, Vector2 p)
        {
            switch (kind)
            {
                case "picture": // cuadro con montañas y sol (Galería)
                {
                    float d = Ring(Box(p, V(50, 50), V(40, 32), 4f), 7f);
                    d = Union(d, Union(Poly(p, V(18, 74), V(42, 44), V(64, 74)), Poly(p, V(52, 74), V(70, 54), V(84, 74))));
                    d = Union(d, Circle(p, V(68, 34), 7f));
                    return d;
                }
                case "power":
                {
                    float arc = Cut(Ring(Circle(p, V(50, 54), 30f), 9f), Wedge(p, V(50, 54), -125f, -55f));
                    return Union(arc, Capsule(p, V(50, 14), V(50, 50), 5f));
                }
                case "hanger":
                {
                    float d = Union(Capsule(p, V(50, 38), V(10, 70), 4f), Capsule(p, V(50, 38), V(90, 70), 4f));
                    d = Union(d, Capsule(p, V(10, 72), V(90, 72), 4f));
                    d = Union(d, Cut(Ring(Circle(p, V(50, 24), 10f), 6f), Poly(p, V(50, 24), V(30, 40), V(50, 40))));
                    return d;
                }
                case "fist":
                {
                    float d = Box(p, V(50, 56), V(28, 22), 9f);
                    for (int i = 0; i < 4; i++) d = Union(d, Box(p, V(30 + i * 13.5f, 32), V(6.5f, 10), 5f));
                    d = Union(d, Box(p, V(26, 62), V(10, 14), 6f));
                    d = Cut(d, Capsule(p, V(36, 58), V(66, 58), 2.2f));
                    return Union(d, Box(p, V(50, 86), V(18, 6), 2f));
                }
                case "kick": // luchador en patada lateral
                {
                    float d = Circle(p, V(30, 18), 9f);
                    d = Union(d, Capsule(p, V(32, 30), V(40, 54), 7f));
                    d = Union(d, Capsule(p, V(40, 54), V(88, 40), 6f));
                    d = Union(d, Capsule(p, V(40, 54), V(30, 74), 6f));
                    d = Union(d, Capsule(p, V(30, 74), V(34, 92), 5.5f));
                    d = Union(d, Capsule(p, V(34, 34), V(14, 44), 4.5f));
                    d = Union(d, Capsule(p, V(36, 34), V(56, 26), 4.5f));
                    return d;
                }
                case "bars":
                {
                    float d = Box(p, V(22, 70), V(9, 16), 1.5f);
                    d = Union(d, Box(p, V(50, 58), V(9, 28), 1.5f));
                    return Union(d, Box(p, V(78, 44), V(9, 42), 1.5f));
                }
                case "heart":
                {
                    float d = Union(Circle(p, V(34, 38), 18f), Circle(p, V(66, 38), 18f));
                    d = Union(d, Poly(p, V(17, 46), V(83, 46), V(50, 86)));
                    // grieta en zigzag (la de la referencia): se recorta del corazón
                    float crack = Union(Capsule(p, V(50, 30), V(42, 46), 2.4f), Union(Capsule(p, V(42, 46), V(56, 58), 2.4f), Capsule(p, V(56, 58), V(48, 74), 2.4f)));
                    return Cut(d, crack);
                }
                case "chevrons2":
                    return Union(Union(Capsule(p, V(16, 20), V(44, 50), 7f), Capsule(p, V(44, 50), V(16, 80), 7f)),
                                 Union(Capsule(p, V(50, 20), V(78, 50), 7f), Capsule(p, V(78, 50), V(50, 80), 7f)));
                case "info":
                {
                    float d = Ring(Circle(p, V(50, 50), 40f), 7f);
                    d = Union(d, Circle(p, V(50, 28), 6f));
                    return Union(d, Box(p, V(50, 60), V(5.5f, 17), 2f));
                }
                case "clipboard":
                {
                    float d = Ring(Box(p, V(50, 56), V(28, 36), 4f), 7f);
                    d = Union(d, Box(p, V(50, 18), V(14, 7), 3f));
                    for (int i = 0; i < 3; i++) d = Union(d, Capsule(p, V(36, 44 + i * 15), V(64, 44 + i * 15), 3.5f));
                    return d;
                }
                case "keyboard":
                {
                    float d = Ring(Box(p, V(50, 52), V(44, 26), 4f), 6f);
                    for (int r = 0; r < 2; r++) for (int c = 0; c < 6; c++) d = Union(d, Box(p, V(17 + c * 13.2f, 40 + r * 12), V(4.5f, 3.8f), 1f));
                    return Union(d, Box(p, V(50, 66), V(24, 3.8f), 1f));
                }
                case "home":
                {
                    float roof = Poly(p, V(50, 10), V(94, 50), V(6, 50));
                    float body = Box(p, V(50, 66), V(30, 24));
                    return Cut(Union(roof, body), Box(p, V(50, 76), V(9, 15)));
                }
                case "dpad":
                    return Union(Box(p, V(50, 50), V(14, 42), 3f), Box(p, V(50, 50), V(42, 14), 3f));
                case "mouse":
                {
                    float d = Ring(Ellipse(p, V(50, 52), 28f, 40f), 7f);
                    return Union(d, Capsule(p, V(50, 18), V(50, 38), 3.5f));
                }
                case "stopwatch":
                {
                    float d = Ring(Circle(p, V(50, 56), 34f), 7f);
                    d = Union(d, Box(p, V(50, 14), V(10, 5), 2f));
                    d = Union(d, Capsule(p, V(50, 56), V(50, 36), 4f));
                    d = Union(d, Capsule(p, V(50, 56), V(64, 64), 4f));
                    return Union(d, Capsule(p, V(76, 26), V(82, 20), 4f));
                }
                case "burst":
                {
                    float d = Circle(p, V(50, 50), 18f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f, r = i % 2 == 0 ? 44f : 34f;
                        var tip = V(50 + Mathf.Cos(a) * r, 50 + Mathf.Sin(a) * r);
                        var nrm = V(-Mathf.Sin(a), Mathf.Cos(a)) * 9f;
                        d = Union(d, Poly(p, V(50, 50) + nrm, tip, V(50, 50) - nrm));
                    }
                    return d;
                }
                case "coins":
                {
                    float d = float.MaxValue;
                    for (int i = 0; i < 4; i++) d = Union(d, Ring(Ellipse(p, V(50, 76 - i * 15), 32f, 11f), 6f));
                    return Union(d, Ellipse(p, V(50, 31), 32f, 11f));
                }
                case "crest": // emblema de escudo con alas
                {
                    float d = Poly(p, V(50, 8), V(78, 24), V(72, 62), V(50, 90), V(28, 62), V(22, 24));
                    d = Cut(d, Poly(p, V(50, 22), V(64, 30), V(60, 56), V(50, 72), V(40, 56), V(36, 30)));
                    d = Union(d, Poly(p, V(50, 30), V(56, 46), V(50, 62), V(44, 46)));
                    return d;
                }
                case "badge": // placa ornamental (recompensa «Placa»)
                {
                    float d = Ring(Box(p, V(50, 50), V(36, 22), 6f), 6f);
                    d = Union(d, Poly(p, V(14, 40), V(2, 50), V(14, 60)));
                    d = Union(d, Poly(p, V(86, 40), V(98, 50), V(86, 60)));
                    return Union(d, Star4(p, V(50, 50), 13f));
                }
                case "check":
                    return Union(Capsule(p, V(16, 52), V(40, 76), 8f), Capsule(p, V(40, 76), V(86, 24), 8f));
                case "brain":
                {
                    float d = Union(Union(Circle(p, V(36, 40), 20f), Circle(p, V(62, 38), 22f)), Union(Circle(p, V(30, 60), 16f), Circle(p, V(64, 62), 18f)));
                    d = Cut(d, Capsule(p, V(48, 22), V(48, 78), 2.2f));
                    return Union(d, Box(p, V(56, 84), V(8, 8), 2f));
                }
                case "skullicon":
                {
                    float d = Union(Circle(p, V(50, 42), 32f), Box(p, V(50, 74), V(18, 12), 4f));
                    d = Cut(d, Circle(p, V(38, 44), 9f)); d = Cut(d, Circle(p, V(62, 44), 9f));
                    d = Cut(d, Poly(p, V(50, 56), V(56, 66), V(44, 66)));
                    for (int i = 0; i < 3; i++) d = Cut(d, Box(p, V(40 + i * 10, 82), V(1.6f, 6)));
                    return d;
                }
            }
            return 1e3f;
        }
    }
}
