using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Runtime
{
    /// <summary>Parámetros de un personaje (locomoción, hurtboxes y ataques), editables en el Inspector. Se convierten a datos puros para la simulación.</summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Fighter Stats", fileName = "FighterStats")]
    public sealed class FighterStatsAsset : ScriptableObject
    {
        [Header("Locomoción")]
        [Min(1), Tooltip("mm por tick (60 ticks/s). 36 = 2,16 m/s")]
        public int walkForwardSpeed = 36;
        [Min(1), Tooltip("mm por tick. 28 = 1,68 m/s")]
        public int walkBackSpeed = 28;
        [Min(1), Tooltip("mm por tick. 24 = 1,44 m/s")]
        public int sidestepSpeed = 24;
        [Min(1), Tooltip("Radio de colisión en mm")]
        public int radius = 300;

        [Header("Hurtboxes (mm)")]
        public int headY = 1600;
        public int headRadius = 130;
        public int torsoY = 1150;
        public int torsoRadius = 220;
        public int legsY = 500;
        public int legsRadius = 200;

        [Header("Ataques (vacío = sin ataque en ese botón)")]
        public MoveDataAsset button1Move;
        public MoveDataAsset button2Move;
        public MoveDataAsset button3Move;
        public MoveDataAsset button4Move;

        [Header("Especiales (comando de movimiento + botón; vacío = sin especial)")]
        public MoveDataAsset special1Move;
        public MoveDataAsset special2Move;
        public MoveDataAsset special3Move;

        [Header("Variantes direccionales (hasta 16; cada una con su dirección y botón)")]
        public MoveDataAsset[] variantMoves;

        public FighterStats ToStats() => new FighterStats
        {
            WalkForwardSpeed = walkForwardSpeed,
            WalkBackSpeed = walkBackSpeed,
            SidestepSpeed = sidestepSpeed,
            Radius = radius,
            Head = new HurtSphere { OffsetY = headY, Radius = headRadius },
            Torso = new HurtSphere { OffsetY = torsoY, Radius = torsoRadius },
            Legs = new HurtSphere { OffsetY = legsY, Radius = legsRadius },
            Moves = new MoveSet
            {
                Button1 = ToMove(button1Move),
                Button2 = ToMove(button2Move),
                Button3 = ToMove(button3Move),
                Button4 = ToMove(button4Move),
                Special1 = ToMove(special1Move),
                Special2 = ToMove(special2Move),
                Special3 = ToMove(special3Move),
                Variants = ToVariants(variantMoves),
            },
        };

        static MoveData ToMove(MoveDataAsset asset) => asset != null ? asset.ToMove() : default;

        static MoveData[] ToVariants(MoveDataAsset[] assets)
        {
            if (assets == null || assets.Length == 0) return null;
            int n = Mathf.Min(assets.Length, MoveSet.MaxVariants);
            var result = new MoveData[n];
            for (int i = 0; i < n; i++) result[i] = ToMove(assets[i]);
            return result;
        }
    }
}
