using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    // Dibuja una ilustración de la lámina original dejando el texto y el foco en la UI.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FmIllustration : MaskableGraphic
    {
        Texture _sheet;
        Vector2[] _points;
        Vector2 _sheetSize;
        public override Texture mainTexture => _sheet != null ? _sheet : base.mainTexture;

        static readonly Vector2[] Trophy =
        {
            new(40, 80), new(51, 41), new(99, 29), new(175, 22), new(196, 40),
            new(192, 99), new(185, 165), new(173, 193), new(63, 197), new(37, 166)
        };
        static readonly Vector2[] GhostChest =
        {
            new(248, 307), new(286, 265), new(298, 225), new(320, 208), new(344, 213),
            new(369, 237), new(430, 246), new(433, 381), new(418, 405), new(277, 400),
            new(272, 344), new(254, 332)
        };
        static readonly Vector2[] GhostHeader =
        {
            new(0, 0), new(620, 0), new(596, 27), new(548, 66), new(565, 106),
            new(549, 148), new(83, 150), new(64, 125), new(75, 85), new(39, 52)
        };

        public static bool Card(Transform parent, bool trophy)
        {
            return Add(parent, trophy ? "Copa" : "EspectroYCofre", "UI/Ilustraciones/Tarjetas",
                trophy ? new Rect(1462f, 233f, 172f, 184f) : new Rect(1675f, 421f, 207f, 212f),
                new Vector2(456, 442), trophy ? Trophy : GhostChest);
        }

        public static bool Header(Transform parent) => Add(parent, "CabeceraFantasma", "UI/Ilustraciones/CabeceraFantasma",
            new Rect(494f, 0f, 932f, 217f), new Vector2(620, 190), GhostHeader);

        static bool Add(Transform parent, string name, string path, Rect bounds, Vector2 sheetSize, Vector2[] points)
        {
            var sheet = Resources.Load<Texture2D>(path);
            if (sheet == null) return false;
            var rt = FmUi.Node(parent, name, bounds.x, bounds.y, bounds.width, bounds.height);
            var art = rt.gameObject.AddComponent<FmIllustration>();
            art.raycastTarget = false;
            art._sheet = sheet;
            art._sheetSize = sheetSize;
            art._points = points;
            art.SetAllDirty();
            return true;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_points == null) return;
            Vector2 min = _points[0], max = min, center = Vector2.zero;
            foreach (var point in _points)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
                center += point;
            }
            center /= _points.Length;
            var bounds = rectTransform.rect;
            void Vertex(Vector2 p, Color tint)
            {
                float x = Mathf.Lerp(bounds.xMin, bounds.xMax, Mathf.InverseLerp(min.x, max.x, p.x));
                float y = Mathf.Lerp(bounds.yMax, bounds.yMin, Mathf.InverseLerp(min.y, max.y, p.y));
                mesh.AddVert(new Vector3(x, y), tint, new Vector2(p.x / _sheetSize.x, 1f - p.y / _sheetSize.y));
            }

            Vertex(center, color);
            var edge = color;
            edge.a = 0f;
            for (int i = 0; i < _points.Length; i++)
            {
                Vertex(Vector2.Lerp(_points[i], center, 0.09f), color);
                Vertex(_points[i], edge);
            }
            for (int i = 0; i < _points.Length; i++)
            {
                int a = 1 + 2 * i, b = 1 + 2 * ((i + 1) % _points.Length);
                mesh.AddTriangle(0, a, b);
                mesh.AddTriangle(a, a + 1, b + 1);
                mesh.AddTriangle(a, b + 1, b);
            }
        }
    }
}