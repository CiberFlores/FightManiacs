using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Estilos tipográficos del sistema visual.</summary>
    public enum FmFont
    {
        /// <summary>Títulos y nombres grandes (cursiva negra).</summary>
        Title,
        /// <summary>Tarjetas, botones y nombres de escenario (cursiva extranegrita).</summary>
        Heavy,
        /// <summary>Etiquetas destacadas (cursiva negrita).</summary>
        Bold,
        /// <summary>Rótulos y barra de controles (cursiva seminegrita).</summary>
        Label,
        /// <summary>Descripciones (media).</summary>
        Body,
        /// <summary>Descripciones de ambiente (media cursiva).</summary>
        BodyItalic,
        /// <summary>Cifras: duraciones, contadores (seminegrita recta).</summary>
        Number,
    }

    /// <summary>Efectos de texto (materiales compartidos por fuente y combinación).</summary>
    [System.Flags]
    public enum FmTextFx { None = 0, Shadow = 1, Outline = 2, Glow = 4 }

    /// <summary>
    /// Tipografías de la interfaz (2026-11-25): Barlow Condensed (SIL Open Font License 1.1, Google Fonts; licencia junto a los TTF
    /// en <c>Assets/Art/UI/Fonts/BarlowCondensed</c>) convertida a Font Assets de TextMeshPro en <c>Resources/UI/Fonts</c> con
    /// tildes, ñ, ü y signos de apertura precargados (modo dinámico para cualquier otro carácter). Sin esos assets se usa la
    /// fuente por defecto de TMP, nunca una fuente del sistema operativo.
    /// </summary>
    public static class FmFonts
    {
        public const string Folder = "UI/Fonts/";

        /// <summary>Caracteres que se precargan en los atlas (español completo, cifras y signos de la interfaz).</summary>
        public const string Charset =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "¡¿ÁÉÍÓÚÜÑáéíóúüñÀÈÌÒÙàèìòùÂÊÎÔÛâêîôûÄËÏÖäëïöÇçºª·«»–—…‘’“”€×";

        static readonly string[] Files =
        {
            "BarlowCondensed-BlackItalic SDF", "BarlowCondensed-ExtraBoldItalic SDF", "BarlowCondensed-BoldItalic SDF",
            "BarlowCondensed-SemiBoldItalic SDF", "BarlowCondensed-Medium SDF", "BarlowCondensed-MediumItalic SDF",
            "BarlowCondensed-SemiBold SDF",
        };

        /// <summary>Archivo TTF de cada estilo (en <c>Assets/Art/UI/Fonts/BarlowCondensed</c>).</summary>
        public static readonly string[] SourceFiles =
        {
            "BarlowCondensed-BlackItalic.ttf", "BarlowCondensed-ExtraBoldItalic.ttf", "BarlowCondensed-BoldItalic.ttf",
            "BarlowCondensed-SemiBoldItalic.ttf", "BarlowCondensed-Medium.ttf", "BarlowCondensed-MediumItalic.ttf",
            "BarlowCondensed-SemiBold.ttf",
        };

        static readonly TMP_FontAsset[] Cache = new TMP_FontAsset[Files.Length];
        static readonly bool[] Missing = new bool[Files.Length];
        static readonly Dictionary<int, Material> Materials = new Dictionary<int, Material>();

        public static int Count => Files.Length;
        public static string AssetName(FmFont f) => Files[(int)f];

        /// <summary>Font Asset del estilo (o el de TMP por defecto si aún no se ha generado).</summary>
        public static TMP_FontAsset Get(FmFont f)
        {
            int i = (int)f;
            if (Cache[i] != null) return Cache[i];
            var a = Missing[i] ? null : Resources.Load<TMP_FontAsset>(Folder + Files[i]);
            if (a == null) { Missing[i] = true; a = TMP_Settings.defaultFontAsset; }
            Cache[i] = a;
            return a;
        }

        /// <summary>True si el estilo usa su propia fuente (Barlow Condensed) y no la de respaldo.</summary>
        public static bool Installed(FmFont f) => Get(f) != null && !Missing[(int)f];

        /// <summary>Material compartido con sombra, contorno o brillo para una fuente (se crea una vez).</summary>
        public static Material Material(FmFont f, FmTextFx fx)
        {
            var font = Get(f);
            if (font == null || fx == FmTextFx.None) return font != null ? font.material : null;
            int key = ((int)f << 4) | (int)fx;
            if (Materials.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(font.material) { name = font.name + " " + fx, hideFlags = HideFlags.DontSave };
            if ((fx & FmTextFx.Outline) != 0)
            {
                m.EnableKeyword("OUTLINE_ON");
                m.SetFloat("_OutlineWidth", 0.11f);
                m.SetColor("_OutlineColor", new Color(0.02f, 0.01f, 0.01f, 1f));
                m.SetFloat("_FaceDilate", 0.025f);
            }
            if ((fx & FmTextFx.Shadow) != 0)
            {
                m.EnableKeyword("UNDERLAY_ON");
                m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.82f));
                m.SetFloat("_UnderlayOffsetX", 0.55f);
                m.SetFloat("_UnderlayOffsetY", -0.65f);
                m.SetFloat("_UnderlayDilate", 0.15f);
                m.SetFloat("_UnderlaySoftness", 0.35f);
            }
            if ((fx & FmTextFx.Glow) != 0)
            {
                m.EnableKeyword("GLOW_ON");
                m.SetColor("_GlowColor", new Color(1f, 0.15f, 0.08f, 0.55f));
                m.SetFloat("_GlowOffset", 0.1f);
                m.SetFloat("_GlowInner", 0.05f);
                m.SetFloat("_GlowOuter", 0.35f);
                m.SetFloat("_GlowPower", 0.6f);
            }
            Materials[key] = m;
            return m;
        }

        /// <summary>Solo pruebas: vuelve a buscar los assets (por ejemplo, tras generarlos).</summary>
        public static void ResetCache()
        {
            for (int i = 0; i < Cache.Length; i++) { Cache[i] = null; Missing[i] = false; }
            Materials.Clear();
        }
    }
}
