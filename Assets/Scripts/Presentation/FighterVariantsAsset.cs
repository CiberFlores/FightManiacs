using System;
using System.Collections.Generic;
using FightManiacs.Runtime;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Variantes de prueba de un luchador (piloto de los modelos de Tripo, 2026-12-01): mientras una entrada está activa, el combate
    /// usa la definición de la variante (modelo, clips y movimientos propios) en lugar de la del roster. La definición original no se
    /// toca: desactivar la entrada o borrar este asset devuelve al luchador tal cual estaba. Vive en <c>Resources/Pilots</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Fighter Variants", fileName = "FighterVariants")]
    public sealed class FighterVariantsAsset : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [Tooltip("Id del luchador del roster al que sustituye (FighterDefinitionAsset.Id).")]
            public string fighterId;
            public FighterDefinitionAsset variant;
            public bool enabled;
        }

        public List<Entry> entries = new List<Entry>();
    }

    /// <summary>Resuelve la variante activa de un luchador. Solo la usa el combate (<see cref="MatchController.FighterOf"/>).</summary>
    public static class FighterVariants
    {
        public const string ResourcePath = "Pilots/FighterVariants";
        static FighterVariantsAsset _asset;
        static bool _loaded;

        /// <summary>Las pruebas automáticas la activan para medir siempre al luchador del roster.</summary>
        public static bool Suppressed;

        /// <summary>Vuelve a leer el asset (tras editarlo desde el Editor).</summary>
        public static void Reload() { _loaded = false; _asset = null; }

        public static FighterDefinitionAsset Resolve(FighterDefinitionAsset def)
        {
            if (def == null || Suppressed) return def;
            if (!_loaded) { _asset = Resources.Load<FighterVariantsAsset>(ResourcePath); _loaded = true; }
            if (_asset == null) return def;
            string id = def.Id;
            foreach (var e in _asset.entries)
                if (e.enabled && e.variant != null && e.fighterId == id) return e.variant;
            return def;
        }

        /// <summary>True si el luchador se está viendo con una variante de prueba.</summary>
        public static bool IsActive(FighterDefinitionAsset def) => def != null && Resolve(def) != def;
    }
}
