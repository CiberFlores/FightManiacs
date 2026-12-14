using System.Collections.Generic;
using FightManiacs.Presentation;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Crea (o actualiza) los perfiles base del juego como perfiles de la misma escena de combate: cada uno con su cielo, luz,
    /// niebla, suelo, decorado y partículas (los aplica <see cref="StageDresser"/>). Aditivo y repetible.
    /// </summary>
    public static class StageBuilder
    {
        const string Dir = "Assets/Data/Stages";
        const string CatalogPath = "Assets/Resources/Stages/StageCatalog.asset";

        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        sealed class S
        {
            public string id, name, desc, amb, style, particles = "ninguna";
            public string top, hor, bot, sil, glow, floor, floorEm = "#000000", ring, light, amb2, fog, props, propsEm = "#000000";
            public float li = 1.1f, fogD = 0.015f, pitch = 48f, yaw = -30f;
        }

        static readonly S[] Stages =
        {
            new S { id = "ring", name = "Ring de Barrio", desc = "Cuerdas gastadas, focos blancos y el barrio entero mirando desde las gradas.", amb = "Focos · lona · gradas",
                style = "ring", particles = "polvo", top = "#05060A", hor = "#1A2236", bot = "#070709", sil = "#040508", glow = "#E0E8FF", floor = "#2A4A8A", ring = "#D02020",
                light = "#FFFFFF", li = 1.3f, amb2 = "#3A4050", fog = "#080A12", fogD = 0.018f, props = "#202228", pitch = 70f },
        };

        [MenuItem("Fight Maniacs/Build Base Stages")]
        public static void Menu() => Debug.Log(Run());

        public static string Run()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Data", "Stages");
            var catalog = AssetDatabase.LoadAssetAtPath<StageCatalogAsset>(CatalogPath);
            if (catalog == null) return "Falta " + CatalogPath;
            var list = new List<StageProfileAsset>();
            foreach (var s in Stages)
            {
                string path = Dir + "/" + s.id + ".asset";
                var p = AssetDatabase.LoadAssetAtPath<StageProfileAsset>(path);
                if (s.id == "ring" && p != null) { list.Add(p); continue; } // El Ring lo mantiene RingBuilder.
                if (p == null) { p = ScriptableObject.CreateInstance<StageProfileAsset>(); AssetDatabase.CreateAsset(p, path); }
                p.stageId = s.id; p.displayName = s.name; p.description = s.desc; p.ambience = s.amb; p.sceneName = "TestArena";
                p.style = s.style; p.particles = s.particles;
                p.skyTop = C(s.top); p.skyHorizon = C(s.hor); p.skyBottom = C(s.bot); p.silhouette = C(s.sil); p.glow = C(s.glow);
                p.floor = C(s.floor); p.floorEmission = C(s.floorEm); p.ring = C(s.ring); p.light = C(s.light); p.lightIntensity = s.li;
                p.lightAngles = new Vector2(s.pitch, s.yaw); p.ambient = C(s.amb2); p.fog = C(s.fog); p.fogDensity = s.fogD;
                p.props = C(s.props); p.propsEmission = C(s.propsEm); p.accent = C(s.glow);
                var prev = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Stages/Previews/" + s.id + ".png");
                if (prev != null) p.preview = prev;
                EditorUtility.SetDirty(p);
                list.Add(p);
            }
            // Los escenarios de autor se registran desde su propio constructor.
            foreach (var profile in catalog.stages)
                if (profile != null && !list.Contains(profile)) list.Add(profile);
            catalog.stages = list;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return "escenarios: " + list.Count;
        }

        /// <summary>Importa como sprites las vistas previas capturadas en Play y las asigna a cada escenario.</summary>
        public static string AssignPreviews()
        {
            int n = 0;
            foreach (var s in Stages)
            {
                string path = "Assets/Art/Stages/Previews/" + s.id + ".png";
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false;
                ti.maxTextureSize = 1024; ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
                n++;
            }
            return Run() + " · vistas previas: " + n;
        }
    }
}
