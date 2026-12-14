using System;
using System.Collections.Generic;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Consejos de la pantalla de carga. Solo deben describir mecánicas que existen.</summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Tip Catalog", fileName = "TipCatalog")]
    public sealed class TipCatalogAsset : ScriptableObject
    {
        public List<TipEntry> tips = new List<TipEntry>();

        public static TipCatalogAsset Load() => Resources.Load<TipCatalogAsset>("Stages/TipCatalog");
    }

}
