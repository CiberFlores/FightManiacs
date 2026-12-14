using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Runtime
{
    /// <summary>Lista de luchadores seleccionables.</summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Roster", fileName = "Roster")]
    public sealed class RosterAsset : ScriptableObject
    {
        public List<FighterDefinitionAsset> fighters = new List<FighterDefinitionAsset>();

        /// <summary>Animación de la selección de luchador: guardia alta provocadora en bucle (los dos se miran y se llaman con la mano).</summary>
        public AnimationClip selectTaunt;

        /// <summary>Retrato de la casilla «ALEATORIO» de la selección (2026-12-02); sin retrato no hay casilla y el azar queda solo en su botón.</summary>
        public Sprite randomPortrait;

        public int Count => fighters.Count;

        /// <summary>Luchador del índice dado; el índice da la vuelta por los dos extremos.</summary>
        public FighterDefinitionAsset Get(int index)
        {
            if (fighters.Count == 0) return null;
            return fighters[Wrap(index)];
        }

        public int Wrap(int index)
        {
            int n = fighters.Count;
            if (n == 0) return 0;
            return ((index % n) + n) % n;
        }
    }
}
