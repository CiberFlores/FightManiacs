using System;
using System.Collections.Generic;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Lista de escenarios disponibles (el menú y la carga la leen de aquí; el índice es el de <see cref="MatchSetup.Stage"/>).</summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Stage Catalog", fileName = "StageCatalog")]
    public sealed class StageCatalogAsset : ScriptableObject
    {
        public List<StageProfileAsset> stages = new List<StageProfileAsset>();

        public int Count => stages.Count;

        public StageProfileAsset Get(int index)
            => stages.Count == 0 ? null : stages[((index % stages.Count) + stages.Count) % stages.Count];

        public static StageCatalogAsset Load() => Resources.Load<StageCatalogAsset>("Stages/StageCatalog");
    }

}
