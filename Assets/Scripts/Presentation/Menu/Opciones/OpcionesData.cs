using System;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Composición de la pantalla de Opciones (2026-11-30) en px de 1920×1080 (origen arriba a la izquierda). La escribe
    /// <c>Fight Maniacs_Blender/01_scripts/menu/opciones_menu.py</c> en <c>Resources/UI/Opciones/OpcionesLayout.json</c> a partir de
    /// las medidas de la referencia del usuario (<c>opciones_menu.json</c>); aquí solo se lee. Las piezas repetidas (categoría,
    /// fila, valor, botón) están renderizadas en su posición canónica y se copian en cada hueco desplazándolas.
    /// </summary>
    [Serializable]
    public sealed class OpcionesData
    {
        public const string Folder = "UI/Opciones/";
        public const string Resource = Folder + "OpcionesLayout";

        public float[] size;
        public float scale = 2f;
        public PortadaData.SpriteRect[] sprites;
        public Header header;
        public Title title;
        public Cats cats;
        public Rows rows;
        public Bar bar;
        public Hint hint;
        public Dialog dialog;
        public Scroll scroll;

        [Serializable] public sealed class Header { public float[] titleAt, gearAt; public float titleSize, gearSize; }
        [Serializable] public sealed class Title { public float[] iconAt, textAt; public float iconSize, textSize; }
        [Serializable] public sealed class Cats { public float[] canon, hit; public float firstY, pitch, iconX, iconSize, labelX, labelSize; public int count; }
        [Serializable]
        public sealed class Rows
        {
            public float[] canon, hit, valueHit;
            public float firstY, pitch, iconX, iconSize, titleX, titleDy, titleSize, descDy, descSize, valueCx, valueW, valueSize, arrowL, arrowR, arrowSize, resetIconX, resetTextX, resetSize, trackW, trackDy, infoSize, infoW;
            public int visible;
        }
        [Serializable] public sealed class Bar { public float[] rect; public float glyph, font, spacing; }
        [Serializable] public sealed class Hint { public float[] rect; public float size; }
        [Serializable] public sealed class Scroll { public float[] rect; }
        [Serializable] public sealed class Dialog { public float[] titleAt, body, buttons; public float titleSize, bodySize, buttonScale, buttonSize; }

        public static OpcionesData Load()
        {
            var ta = Resources.Load<TextAsset>(Resource);
            if (ta == null) return null;
            try { return JsonUtility.FromJson<OpcionesData>(ta.text); }
            catch (Exception e) { Debug.LogWarning("[Opciones] OpcionesLayout.json no se pudo leer: " + e.Message); return null; }
        }

        public PortadaData.SpriteRect Find(string name)
        {
            if (sprites == null) return null;
            foreach (var s in sprites) if (s.name == name) return s;
            return null;
        }

        public static Vector2 At(float[] a, int i = 0) => PortadaData.At(a, i);
    }
}
