using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Ajustes de importación de las capas de la portada abanico (2026-11-29, <c>Assets/Resources/UI/Portada/</c>), que vienen
    /// de Blender al doble de resolución: sprite único sin recorte, compresión de alta calidad (BC7), mipmaps para que a 1080p
    /// la reducción 2:1 quede limpia, y alfa como transparencia. Los halos (<c>*_glow</c>) son suaves: compresión normal.
    /// Las capas de la pantalla de Opciones (2026-11-30, <c>Assets/Resources/UI/Opciones/</c>) y las del HUD de combate
    /// (2026-11-30, <c>Assets/Resources/UI/HudCombate/</c>) vienen del mismo proceso, igual que las de las pantallas Fantasma, Carga,
    /// Pausa, Victoria y Galería con sus fondos y los renders de los luchadores (2026-11-30, <c>Assets/Resources/UI/Pantallas/</c>).
    /// </summary>
    public sealed class PortadaArtImporter : AssetPostprocessor
    {
        static readonly string[] Folders = { "Assets/Resources/UI/Portada/", "Assets/Resources/UI/Opciones/", "Assets/Resources/UI/HudCombate/", "Assets/Resources/UI/Pantallas/" };

        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (System.Array.FindIndex(Folders, f => p.StartsWith(f)) < 0) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            // Imagen rellenada a múltiplos de 4 (PadAll): el sprite conserva su recuadro original dentro de la textura.
            bool padded = TryOriginalSize(ti.userData, out int ow, out int oh);
            ti.spriteImportMode = padded ? SpriteImportMode.Multiple : SpriteImportMode.Single;
#pragma warning disable 618
            if (padded)
                ti.spritesheet = new[] { new SpriteMetaData { name = System.IO.Path.GetFileNameWithoutExtension(assetPath), rect = new Rect(0f, 0f, ow, oh), alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f) } };
#pragma warning restore 618
            // 2026-12-04: sin mipmaps. Estas imágenes no son potencia de dos y Unity NO comprime una textura NPOT con mipmaps:
            // se quedaban en RGBA32 (3840×2160 = 86 MB cada una; 2,3 GB de texturas en combate, medido). Sin mipmaps sí se
            // comprimen en BC7 y siguen al doble de 1080p (la reducción a la mitad exacta no necesita mipmaps).
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 4096;
            bool glow = assetPath.EndsWith("_glow.png");
            ti.textureCompression = glow ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedHQ;
            var s = ti.GetDefaultPlatformTextureSettings();
            s.maxTextureSize = 4096;
            ti.SetPlatformTextureSettings(s);
            var ts = new TextureImporterSettings();
            ti.ReadTextureSettings(ts);
            ts.spriteMeshType = SpriteMeshType.FullRect;
            ts.spritePixelsPerUnit = 100f;
            ti.SetTextureSettings(ts);
        }

        public const string RectKey = "fm.rect=";

        static bool TryOriginalSize(string userData, out int w, out int h)
        {
            w = h = 0;
            if (string.IsNullOrEmpty(userData)) return false;
            int i = userData.IndexOf(RectKey);
            if (i < 0) return false;
            var parts = userData.Substring(i + RectKey.Length).Split(';')[0].Split(',');
            return parts.Length == 2 && int.TryParse(parts[0], out w) && int.TryParse(parts[1], out h) && w > 0 && h > 0;
        }

        /// <summary>
        /// Rellena a múltiplos de 4 las imágenes de interfaz que no lo son (Direct3D no admite BC7 en otro tamaño y se quedaban
        /// sin comprimir). Repite el píxel del borde en el relleno (derecha y arriba), así que nada cambia al dibujar: el sprite
        /// sigue con su recuadro original, guardado en <c>userData</c>. Hay que volver a ejecutarlo tras regenerar arte en Blender.
        /// </summary>
        [MenuItem("Fight Maniacs/Arte/Ajustar interfaz a múltiplos de 4")]
        public static void PadAllMenu() => Debug.Log(PadAll());

        public static string PadAll()
        {
            int done = 0, skipped = 0; long before = 0, after = 0;
            var roots = new System.Collections.Generic.List<string>();
            foreach (var f in Folders) roots.Add(f.TrimEnd('/'));
            var changed = new System.Collections.Generic.List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", roots.ToArray()))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) continue;
                var bytes = System.IO.File.ReadAllBytes(path);
                if (bytes.Length < 26) continue;
                int w = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19], h = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
                if (w % 4 == 0 && h % 4 == 0) { skipped++; continue; }
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null || TryOriginalSize(ti.userData, out _, out _)) { skipped++; continue; }
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!src.LoadImage(bytes, false) || src.width != w || src.height != h) { Object.DestroyImmediate(src); skipped++; continue; }
                int W = (w + 3) / 4 * 4, H = (h + 3) / 4 * 4;
                var px = src.GetPixels32(); var o = new Color32[W * H];
                for (int y = 0; y < H; y++)
                {
                    int sy = Mathf.Min(y, h - 1) * w, dy = y * W;
                    for (int x = 0; x < W; x++) o[dy + x] = px[sy + Mathf.Min(x, w - 1)];
                }
                var dst = new Texture2D(W, H, TextureFormat.RGBA32, false);
                dst.SetPixels32(o);
                System.IO.File.WriteAllBytes(path, dst.EncodeToPNG());
                Object.DestroyImmediate(src); Object.DestroyImmediate(dst);
                ti.userData = RectKey + w + "," + h;
                EditorUtility.SetDirty(ti);
                AssetDatabase.WriteImportSettingsIfDirty(path);
                changed.Add(path); before += (long)w * h * 4; after += (long)W * H;
                done++;
            }
            AssetDatabase.Refresh();
            foreach (var path in changed) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return "rellenadas " + done + ", sin tocar " + skipped + "; " + (before / 1048576f).ToString("0") + " MB sin comprimir -> " + (after / 1048576f).ToString("0") + " MB en BC7";
        }

        /// <summary>Reimporta todo el arte de interfaz con los ajustes actuales (tras cambiar esta clase).</summary>
        public static string ReimportAll()
        {
            var roots = new System.Collections.Generic.List<string>();
            foreach (var f in Folders) roots.Add(f.TrimEnd('/'));
            int n = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", roots.ToArray()))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) continue;
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); n++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            return "reimportadas " + n;
        }
    }
}
