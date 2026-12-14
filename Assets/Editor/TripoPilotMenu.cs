using FightManiacs.Presentation;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Modelos de Tripo. Desde el 2026-12-02 Ling Fong usa en el roster el modelo de Tripo (sustitución aprobada); esta casilla
    /// vuelve a poner <b>en combate</b> la definición anterior (<c>LingFongHP</c>, <c>HanaClips</c>) guardada en
    /// <c>Assets/Data/Pilots/LingFongTripo/LingFongAnterior.asset</c>. Solo cambia <c>Resources/Pilots/FighterVariants</c>.
    /// </summary>
    public static class TripoPilotMenu
    {
        const string AssetPath = "Assets/Resources/Pilots/FighterVariants.asset";
        const string Item = "Fight Maniacs/Piloto Tripo/Ling Fong: volver al modelo anterior (solo combate)";

        static FighterVariantsAsset Load() => AssetDatabase.LoadAssetAtPath<FighterVariantsAsset>(AssetPath);

        public static bool IsOn(string fighterId)
        {
            var a = Load(); if (a == null) return false;
            foreach (var e in a.entries) if (e.fighterId == fighterId) return e.enabled && e.variant != null;
            return false;
        }

        public static bool Set(string fighterId, bool on)
        {
            var a = Load(); if (a == null) return false;
            for (int i = 0; i < a.entries.Count; i++)
            {
                if (a.entries[i].fighterId != fighterId) continue;
                var e = a.entries[i]; e.enabled = on; a.entries[i] = e;
                EditorUtility.SetDirty(a); AssetDatabase.SaveAssets(); FighterVariants.Reload();
                return true;
            }
            return false;
        }

        [MenuItem(Item)]
        static void Toggle()
        {
            bool on = !IsOn("hana");
            if (!Set("hana", on)) { Debug.LogWarning("[Piloto Tripo] No existe la definición anterior de Ling Fong en " + AssetPath); return; }
            Debug.Log("[Piloto Tripo] Ling Fong en combate: " + (on ? "MODELO ANTERIOR (LingFongHP)" : "modelo de Tripo (el del roster)") +
                      ". Se aplica al empezar el siguiente combate.");
        }

        [MenuItem(Item, true)]
        static bool ToggleValidate() { Menu.SetChecked(Item, IsOn("hana")); return Load() != null; }
    }
}
