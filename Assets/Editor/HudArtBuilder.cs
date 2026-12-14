using System.IO;
using FightManiacs.Presentation;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Exporta el arte del HUD (generado por <see cref="HudArt"/>) a PNG en <c>Assets/Resources/Hud</c> con ajustes de sprite. El HUD
    /// carga esos PNG en ejecución; para sustituir una pieza basta con reemplazar su PNG por uno con el mismo nombre y tamaño relativo.
    /// Solo escribe archivos propios del HUD (Hud_*.png); nunca toca otros assets.
    /// </summary>
    public static class HudArtBuilder
    {
        public const string Folder = "Assets/Resources/Hud";

        [MenuItem("Fight Maniacs/Build HUD Art (PNG)")]
        static void BuildFromMenu() => Debug.Log(Build(true));

        public static string Build(bool overwrite, string prefix = null)
        {
            Directory.CreateDirectory(Folder);
            int written = 0, kept = 0;
            foreach (var name in HudArt.Names)
            {
                if (prefix != null && !name.StartsWith(prefix, System.StringComparison.Ordinal)) continue;
                string path = Folder + "/Hud_" + name + ".png";
                if (File.Exists(path) && !overwrite) { kept++; continue; }

                var tex = HudArt.Generate(name);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
                written++;
            }
            AssetDatabase.SaveAssets();
            return "Arte del HUD: " + written + " PNG escritos, " + kept + " conservados en " + Folder;
        }
    }
}
