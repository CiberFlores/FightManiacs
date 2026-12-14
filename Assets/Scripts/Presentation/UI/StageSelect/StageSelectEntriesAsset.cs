using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Orden y contenido de la rejilla de la selección de escenario (2026-11-25): los diez de la referencia del usuario en su orden,
    /// cada uno enlazado a su escenario JUGABLE (<see cref="StageProfileAsset"/>) o marcado como PENDIENTE (todavía sin modelar: se ve
    /// identificado como tal y no se puede elegir). Los escenarios del catálogo que no estén en la lista se añaden al final, así que
    /// nunca se pierde uno. Cuando un pendiente se modele, basta con enlazar su perfil en este asset
    /// (<c>Resources/UI/StageSelectEntries</c>); la interfaz no cambia.
    /// </summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/UI/Escenarios de la selección", fileName = "StageSelectEntries")]
    public sealed class StageSelectEntriesAsset : ScriptableObject
    {
        public const string ResourcePath = "UI/StageSelectEntries";

        [System.Serializable]
        public sealed class Entry
        {
            [Tooltip("Escenario jugable. Vacío = escenario PENDIENTE (marcado, no se puede elegir).")]
            public StageProfileAsset stage;
            [Tooltip("Pendiente: nombre")] public string pendingName = "";
            [TextArea(1, 3), Tooltip("Pendiente: descripción (dirección artística prevista)")] public string pendingDescription = "";
            [Tooltip("Pendiente: ambiente en pocas palabras")] public string pendingAmbience = "";
            public Color pendingAccent = new Color(1f, 0.35f, 0.1f, 1f);
            [Tooltip("Pendiente: arte promocional provisional (se marca como tal). Vacío = tarjeta «PENDIENTE».")]
            public Sprite pendingArt;

            public bool Pending => stage == null;
            public string Name => stage != null ? stage.displayName : pendingName;
        }

        public List<Entry> entries = new List<Entry>();

        public static StageSelectEntriesAsset Load() => Resources.Load<StageSelectEntriesAsset>(ResourcePath);

        /// <summary>Casilla de la rejilla: escenario jugable (índice del catálogo) o pendiente (-1, con su ficha).</summary>
        public struct Slot
        {
            public int Stage;
            public StageProfileAsset Profile;
            public Entry Pending;
            public bool IsPending => Stage < 0;
            public string Name => Profile != null ? Profile.displayName : Pending != null ? Pending.pendingName : "";
        }

        /// <summary>
        /// Casillas en el orden de pantalla: las de la lista (jugables o pendientes) y después los escenarios del catálogo que no
        /// aparezcan en ella. Sin lista, el orden del catálogo.
        /// </summary>
        public static List<Slot> BuildSlots(StageCatalogAsset catalog, StageSelectEntriesAsset list)
        {
            var slots = new List<Slot>();
            int n = catalog != null ? catalog.Count : 0;
            var used = new bool[n];
            if (list != null)
                foreach (var e in list.entries)
                {
                    if (e == null) continue;
                    int idx = -1;
                    if (e.stage != null) for (int i = 0; i < n; i++) if (catalog.Get(i) == e.stage) { idx = i; break; }
                    if (idx >= 0 && !used[idx]) { used[idx] = true; slots.Add(new Slot { Stage = idx, Profile = catalog.Get(idx) }); }
                    else if (e.stage == null && !string.IsNullOrEmpty(e.pendingName)) slots.Add(new Slot { Stage = -1, Pending = e });
                }
            for (int i = 0; i < n; i++) if (!used[i] && catalog.Get(i) != null) slots.Add(new Slot { Stage = i, Profile = catalog.Get(i) });
            return slots;
        }

        public static int[] StageIndices(List<Slot> slots)
        {
            var a = new int[slots.Count];
            for (int i = 0; i < a.Length; i++) a[i] = slots[i].Stage;
            return a;
        }
    }
}
